using System;
using System.Collections.Generic;
using System.Net.Sockets;

namespace Ledgefall.Netcode
{
    /// <summary>Length-prefixed messages over a non-blocking TCP socket. Poll-driven, no threads.</summary>
    public sealed class MessageChannel : IDisposable
    {
        private const int MaxBacklog = 512 * 1024, MaxReadsPerPoll = 4;
        private readonly Socket _socket;
        private readonly byte[] _read = new byte[Protocol.MaxMessage + 4];
        private readonly Queue<byte[]> _out = new Queue<byte[]>();
        private int _have, _outOffset, _backlog;

        public bool Open { get; private set; } = true;

        public MessageChannel(Socket socket)
        {
            _socket = socket;
            _socket.Blocking = false;
            _socket.NoDelay = true;
        }

        public void Send(byte[] message)
        {
            if (!Open) return;
            var framed = new byte[message.Length + 4];
            framed[0] = (byte)message.Length;
            framed[1] = (byte)(message.Length >> 8);
            framed[2] = (byte)(message.Length >> 16);
            framed[3] = (byte)(message.Length >> 24);
            Buffer.BlockCopy(message, 0, framed, 4, message.Length);
            _out.Enqueue(framed);
            _backlog += framed.Length;
            if (_backlog > MaxBacklog) { Dispose(); return; } // The other side stopped reading.
            Flush();
        }

        private void Flush()
        {
            while (Open && _out.Count > 0)
            {
                var head = _out.Peek();
                int sent = _socket.Send(head, _outOffset, head.Length - _outOffset, SocketFlags.None, out var error);
                if (error == SocketError.WouldBlock) return;
                if (error != SocketError.Success) { Dispose(); return; }
                _outOffset += sent;
                _backlog -= sent;
                if (_outOffset < head.Length) return;
                _out.Dequeue();
                _outOffset = 0;
            }
        }

        /// <summary>
        /// Hands complete messages to <paramref name="handler"/>. Closes on malformed input. Reads a bounded amount per
        /// call: a peer that sends without pause must never keep the caller here.
        /// </summary>
        public void Poll(Action<byte[]> handler)
        {
            Flush();
            for (int reads = 0; Open && reads < MaxReadsPerPoll; reads++)
            {
                int n = _socket.Receive(_read, _have, _read.Length - _have, SocketFlags.None, out var error);
                if (error == SocketError.WouldBlock) return;
                if (error != SocketError.Success || n == 0) { Dispose(); return; }
                _have += n;
                int pos = 0;
                while (Open && _have - pos >= 4)
                {
                    int len = _read[pos] | _read[pos + 1] << 8 | _read[pos + 2] << 16 | _read[pos + 3] << 24;
                    if (len <= 0 || len > Protocol.MaxMessage) { Dispose(); return; }
                    if (_have - pos - 4 < len) break;
                    var msg = new byte[len];
                    Buffer.BlockCopy(_read, pos + 4, msg, 0, len);
                    pos += 4 + len;
                    handler(msg);
                }
                if (pos > 0)
                {
                    _have -= pos;
                    Buffer.BlockCopy(_read, pos, _read, 0, _have);
                }
            }
        }

        public void Dispose()
        {
            if (!Open) return;
            Open = false;
            try { _socket.Shutdown(SocketShutdown.Both); } catch (SocketException) { }
            _socket.Close();
        }
    }
}
