using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Ledgefall.Simulation;

namespace Ledgefall.Netcode
{
    public enum NetState { Offline, Connecting, Online, Reconnecting }

    /// <summary>
    /// Player side of online play. Call <see cref="Update"/> once per game tick; everything happens on that call.
    /// </summary>
    public sealed class NetClient : IDisposable
    {
        private const int ReconnectWindowMs = 30000, UdpFallbackMs = 2500, ConnectTimeoutMs = 8000;

        private readonly Func<long> _now;
        private MessageChannel _channel;
        private Socket _udp;
        private IPEndPoint _server;
        private Task<Socket> _connecting;
        private long _connectStarted, _lostAt, _nextRetry, _lastPing, _lastPacketAt, _matchJoinedAt, _lastSnapshotRequest;
        private string _host = "", _name = "";
        private int _port;
        private ulong _token;
        private uint _matchId;
        private bool _tcpFallback, _gotUdp;
        private double _rtt = 60, _clockOffset;
        private bool _clockKnown;
        private readonly byte[] _buffer = new byte[2048];

        /// <summary>Developer option: adds delay and loss to match traffic so bad connections can be tested.</summary>
        public int SimulatedDelayMs, SimulatedJitterMs, SimulatedLossPercent;
        public bool BlockUdpForTesting;
        private readonly Random _random = new Random(5);
        private readonly List<(long at, byte[] data, bool incoming)> _delayed = new List<(long, byte[], bool)>();

        public NetState State { get; private set; }
        public NetError LastError { get; private set; }
        public string ErrorText { get; private set; } = "";
        public RoomInfo Room { get; private set; }
        public RollbackSession Match { get; private set; }
        public int PingMs => (int)_rtt;
        public bool UsingTcpFallback => _tcpFallback;
        /// <summary>Counts matches that ended normally, so screens can notice.</summary>
        public int MatchesFinished { get; private set; }

        public NetClient(Func<long> clock = null)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            _now = clock ?? (() => sw.ElapsedMilliseconds);
        }

        public void Connect(string host, int port, string name)
        {
            Close();
            _host = host;
            _port = port;
            _name = name;
            _token = 0;
            LastError = NetError.None;
            ErrorText = "";
            State = NetState.Connecting;
            BeginConnect();
        }

        private void BeginConnect()
        {
            _connectStarted = _now();
            string host = _host;
            int port = _port;
            _connecting = Task.Run(async () =>
            {
                var addresses = await Dns.GetHostAddressesAsync(host).ConfigureAwait(false);
                var address = Array.Find(addresses, a => a.AddressFamily == AddressFamily.InterNetwork) ?? addresses[0];
                var s = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
                await s.ConnectAsync(new IPEndPoint(address, port)).ConfigureAwait(false);
                return s;
            });
        }

        // ---- Requests ----
        public void CreateRoom(MatchConfig rules, bool isPublic, int cpuFill) =>
            Send(Msg.CreateRoom, w => { w.Write(isPublic); w.Write((byte)cpuFill); Protocol.WriteBlob(w, rules.ToBytes()); });
        public void JoinRoom(string code) => Send(Msg.JoinRoom, w => w.Write((code ?? "").Trim().ToUpperInvariant()));
        public void QuickMatch(MatchConfig rules) => Send(Msg.QuickMatch, w => Protocol.WriteBlob(w, rules.ToBytes()));
        public void LeaveRoom() { Send(Msg.LeaveRoom); Room = null; EndMatch(); }
        public void SetPick(int fighter, int palette, int team) => Send(Msg.SetPick, w => { w.Write((byte)fighter); w.Write((byte)palette); w.Write((byte)team); });
        public void SetReady(bool ready) => Send(Msg.SetReady, w => w.Write(ready));
        public void SetRules(MatchConfig rules, int cpuFill) => Send(Msg.SetRules, w => { w.Write((byte)cpuFill); Protocol.WriteBlob(w, rules.ToBytes()); });

        private void Send(Msg type, Action<BinaryWriter> body = null) => _channel?.Send(Protocol.Message(type, body));

        public void Close()
        {
            _channel?.Dispose();
            _channel = null;
            _udp?.Close();
            _udp = null;
            _connecting = null;
            Room = null;
            EndMatch();
            State = NetState.Offline;
        }

        public void Dispose() => Close();

        /// <summary>For tests and for simulating a dropped cable.</summary>
        public void DropConnection() => _channel?.Dispose();

        // ---- Per-tick work ----
        /// <summary>
        /// Handles traffic and, during a match, advances it. <paramref name="localInput"/> is this player's current input.
        /// </summary>
        public void Update(InputFrame localInput)
        {
            long now = _now();
            StepConnection(now);
            if (_channel == null) return;

            _channel.Poll(m => { try { Handle(m); } catch (Exception) { Fail(NetError.BadRequest, "The server sent something this game does not understand."); } });
            if (_channel == null) return;
            if (!_channel.Open) { Lost(now); return; }
            if (State != NetState.Online) return;
            if (now - _lastPing > 2000) { _lastPing = now; Send(Msg.Ping, w => w.Write((int)now)); }
            if (Match == null) return;

            ReceiveDatagrams(now);
            StepMatch(now, localInput);
        }

        private void StepConnection(long now)
        {
            if (_connecting != null)
            {
                if (_connecting.IsCompleted)
                {
                    var done = _connecting;
                    _connecting = null;
                    if (done.Status == TaskStatus.RanToCompletion) { OnConnected(done.Result); return; }
                    if (State == NetState.Connecting) Fail(NetError.None, "Could not reach the server at " + _host + ":" + _port + ".");
                    else _nextRetry = now + 1500;
                }
                else if (State == NetState.Connecting && now - _connectStarted > ConnectTimeoutMs) Fail(NetError.None, "The server did not answer.");
                return;
            }
            if (State != NetState.Reconnecting) return;
            if (now - _lostAt > ReconnectWindowMs) { Fail(NetError.SessionExpired, "Lost connection to the server."); return; }
            if (_channel == null && now >= _nextRetry) BeginConnect();
        }

        private void OnConnected(Socket tcp)
        {
            _server = (IPEndPoint)tcp.RemoteEndPoint;
            _channel = new MessageChannel(tcp);
            _udp?.Close();
            _udp = new Socket(_server.AddressFamily, SocketType.Dgram, ProtocolType.Udp) { Blocking = false };
            _udp.Connect(_server);
            Send(Msg.Hello, w => { w.Write(Protocol.Version); w.Write(Protocol.Fingerprint); w.Write(_name); w.Write(_token); });
        }

        private void Lost(long now)
        {
            _channel = null;
            if (_token == 0 || Room == null) { Fail(NetError.None, "The server closed the connection."); return; }
            if (State != NetState.Reconnecting) _lostAt = now;
            State = NetState.Reconnecting;
            _nextRetry = now + 500;
        }

        private void Fail(NetError error, string text)
        {
            Close();
            LastError = error;
            ErrorText = text;
        }

        private void Handle(byte[] data)
        {
            var r = new BinaryReader(new MemoryStream(data));
            switch ((Msg)r.ReadByte())
            {
                case Msg.Welcome:
                    _token = r.ReadUInt64();
                    bool resumed = r.ReadBoolean();
                    if (State == NetState.Reconnecting && !resumed) { Fail(NetError.SessionExpired, "The match went on without you."); return; }
                    State = NetState.Online;
                    break;
                case Msg.Error:
                    LastError = (NetError)r.ReadByte();
                    ErrorText = r.ReadString();
                    if (ErrorText.Length > 120) ErrorText = ErrorText.Substring(0, 120);
                    if (LastError == NetError.VersionMismatch || LastError == NetError.ServerFull) Fail(LastError, ErrorText);
                    break;
                case Msg.RoomState:
                    Room = RoomInfo.Read(r);
                    LastError = NetError.None;
                    ErrorText = "";
                    break;
                case Msg.LeftRoom:
                    Room = null;
                    EndMatch();
                    break;
                case Msg.MatchStart:
                    _matchId = r.ReadUInt32();
                    int slot = r.ReadByte();
                    if (slot >= MatchConfig.PlayerSlots) throw new FormatException("Impossible seat.");
                    Match = new RollbackSession(MatchConfig.FromBytes(Protocol.ReadBlob(r, 4096)), slot);
                    _matchJoinedAt = _lastPacketAt = _now();
                    _tcpFallback = _gotUdp = _clockKnown = false;
                    break;
                case Msg.Snapshot:
                    uint id = r.ReadUInt32();
                    int frame = r.ReadInt32();
                    if (Match != null && id == _matchId) Match.ApplySnapshot(frame, Protocol.ReadBlob(r, Protocol.MaxMessage));
                    break;
                case Msg.MatchEnd:
                    if (r.ReadUInt32() == _matchId) { MatchesFinished++; EndMatch(); }
                    break;
                case Msg.Pong:
                    if (Match == null) _rtt = Math.Max(1, _now() - r.ReadInt32());
                    break;
                case Msg.Datagram:
                    HandleDatagram(r.ReadBytes(Protocol.MaxDatagram), _now());
                    break;
            }
        }

        private void EndMatch()
        {
            Match = null;
            _delayed.Clear();
        }

        // ---- Match traffic ----
        private void ReceiveDatagrams(long now)
        {
            while (_udp != null)
            {
                int n = _udp.Receive(_buffer, 0, _buffer.Length, SocketFlags.None, out var error);
                if (error != SocketError.Success || n <= 0) break;
                if (BlockUdpForTesting) continue;
                var copy = new byte[n];
                Buffer.BlockCopy(_buffer, 0, copy, 0, n);
                if (!Impaired) { _gotUdp = true; HandleDatagram(copy, now); }
                else if (!Dropped()) _delayed.Add((now + Delay(), copy, true));
            }
            for (int i = 0; i < _delayed.Count; i++)
            {
                if (_delayed[i].at > now) continue;
                var d = _delayed[i];
                _delayed.RemoveAt(i--);
                if (d.incoming) { _gotUdp = true; HandleDatagram(d.data, now); }
                else SendRaw(d.data);
                if (Match == null) return;
            }
            if (!_gotUdp && now - _matchJoinedAt > UdpFallbackMs) _tcpFallback = true;
        }

        private bool Impaired => SimulatedDelayMs > 0 || SimulatedLossPercent > 0 || SimulatedJitterMs > 0;
        private bool Dropped() => _random.Next(100) < SimulatedLossPercent;
        private int Delay() => SimulatedDelayMs + (SimulatedJitterMs > 0 ? _random.Next(SimulatedJitterMs) : 0);

        private void HandleDatagram(byte[] data, long now)
        {
            var p = ServerPacket.Parse(data, data.Length);
            if (p == null || Match == null || p.MatchId != _matchId) return;
            _lastPacketAt = now;
            if (p.Echo > 0)
            {
                double rtt = Math.Max(1, now - p.Echo);
                _rtt = _clockKnown ? _rtt * 0.9 + rtt * 0.1 : rtt;
                // Server frame right now, seen from our clock.
                double offset = p.ClockFrame + _rtt / 2 * World.Fps / 1000.0 - now * World.Fps / 1000.0;
                _clockOffset = _clockKnown ? _clockOffset * 0.95 + offset * 0.05 : offset;
                _clockKnown = true;
            }
            for (int i = 0; i < p.Frames.Length; i++) Match.Confirm(p.FirstFrame + i, p.Frames[i]);
            if (p.HashFrame >= 0) Match.CheckHash(p.HashFrame, p.Hash);
        }

        private void StepMatch(long now, InputFrame localInput)
        {
            if (Match.Desynced && now - _lastSnapshotRequest > 1000)
            {
                _lastSnapshotRequest = now;
                Send(Msg.NeedSnapshot);
            }
            var inputs = new InputFrame[MatchConfig.PlayerSlots];
            inputs[Match.LocalSlot] = localInput;

            // Run slightly ahead of the server so our inputs arrive just before it needs them.
            int ticks = 1;
            if (_clockKnown)
            {
                double target = now * World.Fps / 1000.0 + _clockOffset + _rtt / 2 * World.Fps / 1000.0 + 1.5 - RollbackSession.InputDelay;
                double behind = target - Match.World.Frame;
                if (behind > 30) ticks = 12;
                else if (behind > 2) ticks = 2;
                else if (behind < -1.5) ticks = 0;
            }
            var fresh = new List<SimEvent>();
            for (int i = 0; i < Math.Max(1, ticks); i++)
            {
                if (ticks == 0) break;
                Match.Tick(inputs);
                if (ticks > 1) fresh.AddRange(Match.FreshEvents);
            }
            if (ticks == 0) Match.FreshEvents.Clear();
            else if (ticks > 1) { Match.FreshEvents.Clear(); Match.FreshEvents.AddRange(fresh); }
            SendInputs(now);
        }

        private void SendInputs(long now)
        {
            int last = Match.LatestLocalFrame, first = Math.Max(Match.ConfirmedFrame + 1, last - ClientPacket.MaxInputs + 1);
            var packet = new ClientPacket { Token = _token, MatchId = _matchId, AckFrame = Match.ConfirmedFrame, SentAt = (int)now, FirstFrame = first };
            packet.Inputs = new uint[Math.Max(0, last - first + 1)];
            for (int i = 0; i < packet.Inputs.Length; i++) packet.Inputs[i] = Match.LocalInput(first + i).Pack();
            var bytes = packet.ToBytes();
            if (_tcpFallback) { Send(Msg.Datagram, w => w.Write(bytes)); return; }
            if (BlockUdpForTesting) return;
            if (!Impaired) SendRaw(bytes);
            else if (!Dropped()) _delayed.Add((now + Delay(), bytes, false));
        }

        private void SendRaw(byte[] bytes) => _udp?.Send(bytes, 0, bytes.Length, SocketFlags.None, out _);
    }
}
