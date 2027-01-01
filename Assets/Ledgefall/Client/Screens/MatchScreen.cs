using System;
using System.Collections.Generic;
using System.Linq;
using Ledgefall.Netcode;
using Ledgefall.Simulation;

namespace Ledgefall.Client
{
    /// <summary>Runs one match, local or online, until its result.</summary>
    public sealed class MatchScreen : Screen
    {
        private readonly MatchSetup _setup;
        private readonly NetClient _net;
        private readonly InputFrame[] _inputs = new InputFrame[MatchConfig.PlayerSlots];
        private IMatchSession _session;
        private MatchView _view;
        private Tutorial _tutorial;
        private int _endDelay, _tutorialDone;
        private bool _wantsReset;
        private int _mySlot;

        public World World => _session.World;
        public MatchSetup Setup => _setup;
        public bool DrivesNetwork => _net != null;
        public MatchView View => _view;

        public MatchScreen(MatchSetup setup) { _setup = setup; }
        public MatchScreen(NetClient net) { _net = net; }

        public override void Enter()
        {
            _view = new MatchView(App);
            if (_net != null)
            {
                _session = _net.Match;
                _mySlot = _net.Room.YourSlot;
                for (int i = 0; i < 4; i++) if (_net.Room.Members[i].Present) _view.Names[i] = _net.Room.Members[i].Name;
            }
            else
            {
                _session = new LocalSession(_setup.Build(App.Random));
                _view.ShowTraining = _setup.Kind == SetupKind.Training;
                if (_setup.Kind == SetupKind.Tutorial) _tutorial = new Tutorial(_setup.Seats[0].Fighter, App.Input.Prompt);
            }
            var c = World.Config;
            bool boss = c.Mode == MatchMode.Challenge && Content.Challenges[c.Challenge].Waves.Any(w => w.Contains("warden"));
            App.PlayMusic(boss ? Music.Boss : Music.Battle);
        }

        public override void Tick()
        {
            if (_net != null) { TickOnline(); return; }

            for (int i = 0; i < _setup.Seats.Length; i++)
            {
                var seat = _setup.Seats[i];
                _inputs[i] = default;
                if (seat == null) continue;
                if (_setup.Players == 1)
                {
                    _inputs[i] = App.AnyDeviceInput();
                    if (_setup.OnePlayer || World.Phase == Phase.Play)
                        foreach (var d in App.Input.Devices) if (App.Input.PausePressed(d.Id)) { Pause(i); return; }
                    continue;
                }
                if (!App.Input.Connected(seat.Device))
                {
                    // Never hand the seat to another device silently: Windows often lists controllers nobody is holding.
                    App.Push(new UnpluggedScreen(this, seat, i));
                    return;
                }
                _inputs[i] = App.Input.Game(seat.Device);
                if (App.Input.PausePressed(seat.Device) && World.Phase == Phase.Play) { Pause(i); return; }
            }
            if (_wantsReset) { _wantsReset = false; World.ResetTraining(); }
            _session.Tick(_inputs);
            if (_tutorial != null) TickTutorial();
            _view.Update(World, _session.FreshEvents);
            if (World.Phase == Phase.Finished) End();
        }

        private void TickOnline()
        {
            _net.Update(App.AnyDeviceInput());
            if (_net.Match != null && _net.Match != _session) _session = _net.Match; // Rejoined after a drop.
            if (_net.Match == null && World.Phase != Phase.Finished && _net.State != NetState.Reconnecting)
            {
                // The room moved on without us, or the connection is gone for good.
                if (_net.ErrorText.Length > 0) App.Toast(_net.ErrorText);
                App.Pop();
                return;
            }
            _view.Update(World, _session.FreshEvents);
            if (_net.Match == null) _session.FreshEvents.Clear();
            if (World.Phase == Phase.Finished) { End(); return; }
            foreach (var d in App.Input.Devices)
                if (App.Input.PausePressed(d.Id)) { App.Push(new OnlinePauseScreen(this, _net)); return; }
        }

        private void TickTutorial()
        {
            // The partner stays healthy except during the lesson about percent.
            var partner = World.Fighters[1];
            bool percent = _tutorial.Current?.Title == "Percent";
            if (!percent && partner.State == FState.Ground && partner.Damage > 400) partner.Damage = 0;
            if (percent && partner.Damage < 900) partner.Damage = 900;
            if (_tutorial.Watch(World)) App.Sound(Sfx.Finish, 0.7f);
            if (!_tutorial.Finished) return;
            if (_tutorialDone == 0) { App.Save.Cleared.Add("tutorial." + World.Fighters[0].Def.Id); App.SaveNow(); }
            if (++_tutorialDone > 200) App.Pop();
        }

        private void End()
        {
            if (_endDelay == 0)
            {
                bool coop = World.Config.IsCoop;
                _view.Banner(coop && World.WinnerTeam != 0 ? "DEFEATED" : coop ? "CHALLENGE CLEAR" : "GAME!", 100);
                App.Sound(Sfx.Finish);
            }
            if (++_endDelay < 110) return;
            App.Replace(new ResultsScreen(World, _setup, _view.Names, RecordProgress()));
        }

        /// <summary>Saves records and points. Returns the points earned.</summary>
        private int RecordProgress()
        {
            var c = World.Config;
            int mySlot = _net == null ? -1 : _mySlot;
            bool alone = World.Fighters.Take(MatchConfig.PlayerSlots).Count(f => f.Active) == 1;
            int earned = Wallet.Reward(World, mySlot, !App.Save.Cleared.Contains((alone ? "solo" : "coop") + c.Challenge));
            Wallet.Add(App.Save, earned);
            if (!c.IsCoop) { App.SaveNow(); return earned; }
            bool solo = World.Fighters.Take(MatchConfig.PlayerSlots).Count(f => f.Active) == 1;
            if (c.Mode == MatchMode.Survival)
            {
                if (solo) App.Save.BestWaveSolo = Math.Max(App.Save.BestWaveSolo, World.Wave);
                else App.Save.BestWaveCoop = Math.Max(App.Save.BestWaveCoop, World.Wave);
            }
            else if (World.WinnerTeam == 0) App.Save.Cleared.Add((solo ? "solo" : "coop") + c.Challenge);
            App.SaveNow();
            return earned;
        }

        private void Pause(int slot) { App.Sound(Sfx.Select); App.Push(new PauseScreen(this, slot)); }
        public void ResetTraining() => _wantsReset = true;

        public override void Draw(DrawList d)
        {
            _view.Draw(d, World);
            if (_net != null)
            {
                d.Text(_net.PingMs + " ms", 935, 512, 22, _net.PingMs > 150 ? Theme.Red.Light(0.4f) : Theme.Cloth.Fade(0.8f), Align.Right, false);
                if (_net.State == NetState.Reconnecting) { d.Rect(0, 0, 1960, 120, Theme.Ink.Fade(0.9f)); d.Text("RECONNECTING...", 0, 0, 54, Theme.Yellow); }
            }
            if (_tutorial == null) return;
            d.Rect(0, 440, 1500, 150, Theme.Ink.Fade(0.9f));
            d.Rect(-741, 440, 18, 150, Theme.Yellow);
            var step = _tutorial.Current;
            d.Text(step == null ? "LESSON COMPLETE" : step.Title.ToUpperInvariant() + (step.Times > 1 ? "  " + _tutorial.Count + " / " + step.Times : ""), -705, 475, 42, Theme.Yellow, Align.Left);
            d.Text(step == null ? "You know everything " + World.Fighters[0].Def.Name + " can do. The rest is practice." : step.Text, -705, 418, 28, Theme.Cloth, Align.Left, false);
            d.Text(Math.Min(_tutorial.Index + 1, _tutorial.Steps.Count) + " / " + _tutorial.Steps.Count, 720, 475, 28, Theme.Muted, Align.Right);
        }
    }

    public sealed class PauseScreen : ListScreen
    {
        private readonly MatchScreen _match;
        private readonly int _slot;
        public PauseScreen(MatchScreen match, int slot) { _match = match; _slot = slot; }
        public override bool Overlay => true;
        protected override string Title => "PAUSED";
        protected override string Subtitle => "Paused by player " + (_slot + 1);

        public override void Enter()
        {
            Add("RESUME", () => App.Pop());
            if (_match.Setup.Kind == SetupKind.Training)
            {
                var c = _match.World.Config;
                Add("RESET POSITIONS", () => { _match.ResetTraining(); App.Pop(); });
                Add("Partner", () => c.Dummy.ToString(), d => c.Dummy = (DummyBehavior)RulesScreen.Cycle((int)c.Dummy, d, 0, 3), "What the practice partner does.");
                Add("Partner level", () => _match.World.Fighters[1].CpuLevel.ToString(), d => _match.World.Fighters[1].CpuLevel = RulesScreen.Cycle(_match.World.Fighters[1].CpuLevel, d, 1, 9), "Used when the partner fights.");
                Add("Partner damage", () => _match.World.Fighters[1].Damage / 10 + "%", d => _match.World.Fighters[1].Damage = SimMath.Clamp(_match.World.Fighters[1].Damage + d * 100, 0, 3000));
                Toggle("Show hitboxes", () => _match.View.ShowHitboxes, v => _match.View.ShowHitboxes = v, "Red strikes, green can be struck, blue is protected.");
            }
            Add("CONTROLS", () => App.Push(new ControlsScreen(App.Input.Find(App.Input.LastDevice)?.Kind ?? DeviceKind.Pad)));
            Add("RESTART", () => { App.Pop(); App.Replace(new MatchScreen(_match.Setup)); });
            Add("QUIT MATCH", () => { App.Pop(); App.Pop(); });
        }

        public override void Draw(DrawList d)
        {
            d.Rect(-400, 0, 1160, 1120, Theme.Deep.Fade(0.93f));
            d.Rect(186, 0, 12, 1120, Theme.Yellow);
            Ui.Header(d, Title, Subtitle);
            DrawList_(d);
            Ui.Hint(d, Items[Index].Hint);
        }
    }

    public sealed class OnlinePauseScreen : ListScreen
    {
        private readonly MatchScreen _match;
        private readonly NetClient _net;
        public OnlinePauseScreen(MatchScreen match, NetClient net) { _match = match; _net = net; }
        public override bool Overlay => true;
        public override void Enter()
        {
            Add("BACK TO THE FIGHT", () => App.Pop());
            Add("LEAVE MATCH", () => { _net.LeaveRoom(); App.PopTo<OnlineScreen>(); });
        }
        public override void Tick()
        {
            if (_net.Match == null) { App.Pop(); return; }
            base.Tick();
        }
        public override void Draw(DrawList d)
        {
            d.Rect(-400, 0, 1160, 1120, Theme.Deep.Fade(0.85f));
            Ui.Header(d, "MENU", "Online matches keep going while this is open.");
            DrawList_(d);
        }
    }

    /// <summary>Shown when a player's controller disappears mid-match.</summary>
    public sealed class UnpluggedScreen : Screen
    {
        private readonly MatchScreen _match;
        private readonly Seat _seat;
        private readonly int _slot;
        private readonly HashSet<int> _known = new HashSet<int>();
        public UnpluggedScreen(MatchScreen match, Seat seat, int slot) { _match = match; _seat = seat; _slot = slot; }
        public override bool Overlay => true;
        public override void Enter() { foreach (var d in App.Input.Devices) _known.Add(d.Id); }

        public override void Tick()
        {
            if (App.Input.Connected(_seat.Device)) { App.Pop(); return; }
            // A wireless controller can come back under a new number. One that appears now is the missing one.
            foreach (var d in App.Input.Devices)
                if (d.Kind == DeviceKind.Pad && _known.Add(d.Id)) { _seat.Device = d.Id; App.Pop(); return; }
            foreach (var n in App.Input.Navs)
            {
                bool used = _match.Setup.Seats.Any(s => s != null && s != _seat && s.Device == n.Device);
                if (n.Accept && !used) { _seat.Device = n.Device; App.Pop(); return; }
                if (n.Back && used) { App.Pop(); App.Pop(); return; }
            }
        }

        public override void Draw(DrawList d)
        {
            d.Rect(0, 0, 1960, 330, Theme.Ink.Fade(0.93f));
            d.Rect(0, 160, 1960, 10, Theme.Players[_slot]);
            d.Text("PLAYER " + (_slot + 1) + " IS DISCONNECTED", 0, 50, 62, Theme.Cloth);
            d.Text("Plug the controller back in, or press the accept button on another device.", 0, -40, 30, Theme.Muted, Align.Center, false);
        }
    }

    public sealed class ResultsScreen : ListScreen
    {
        private readonly World _w;
        private readonly MatchSetup _setup;
        private readonly string[] _names;
        protected override float TopY => -245;
        protected override int VisibleRows => 3;
        private readonly int _earned;
        private int _ticks;
        public ResultsScreen(World w, MatchSetup setup, string[] names, int earned = 0) { _w = w; _setup = setup; _names = names; _earned = earned; }
        public override void Tick() { _ticks++; base.Tick(); }

        public override void Enter()
        {
            if (_setup != null)
            {
                Add("REMATCH", () => App.Replace(new MatchScreen(_setup)));
                Add("CHANGE FIGHTERS", () => App.Pop());
                Add("MAIN MENU", () => App.PopTo<TitleScreen>());
            }
            else
            {
                Add("BACK TO ROOM", () => App.Pop());
                Add("LEAVE ROOM", () => { App.Net.LeaveRoom(); App.PopTo<OnlineScreen>(); });
            }
            App.PlayMusic(Music.Menu);
        }

        protected override void Cancel() { App.Sound(Sfx.Back); App.Pop(); }

        public override void Draw(DrawList d)
        {
            var players = _w.Fighters.Take(MatchConfig.PlayerSlots).Where(f => f.Active).ToList();
            bool coop = _w.Config.IsCoop, won = _w.WinnerTeam >= 0 && (!coop || _w.WinnerTeam == 0);
            var winners = players.Where(f => coop ? won : f.Team == _w.WinnerTeam).ToList();
            var hue = winners.Count > 0 ? MatchView.ColorOf(_w, winners[0]) : Theme.Panel;
            d.Rect(0, 0, 1960, 1120, Theme.Deep);
            d.Rect(0, 350, 1960, 400, hue.Dark(0.1f));
            string title = coop ? (_w.Config.Mode == MatchMode.Survival ? "HELD UNTIL WAVE " + _w.Wave : won ? "CHALLENGE CLEAR" : "DEFEATED")
                : winners.Count == 0 ? "DRAW" : winners.Count > 1 ? string.Join(" & ", winners.Select(f => f.Def.Name)) + " WIN" : winners[0].Def.Name + " WINS";
            d.Text(title, -880, 440, title.Length > 22 ? 66 : 96, hue.R + hue.G > 1.5f ? Theme.Ink : Theme.Cloth, Align.Left);
            if (coop) d.Text("Score " + _w.Score, -876, 350, 44, Theme.Cloth, Align.Left);
            for (int i = 0; i < winners.Count; i++)
            {
                var f = new Fighter(i) { DefId = winners[i].DefId, State = FState.Taunt };
                FighterArt.Draw(d, f.DefId, winners[i].Palette, Pose.For(f, App.Time, out _), 720 - i * 270, 158, f.Def.Height * 0.125f, -1, App.Time);
            }
            string[] heads = { "KOs", "Falls", "Damage" };
            for (int c = 0; c < 3; c++) d.Text(heads[c], 160 + c * 260, 112, 24, Theme.Muted, Align.Right, false);
            for (int i = 0; i < players.Count; i++)
            {
                var f = players[i];
                float y = 58 - i * 66;
                d.Rect(0, y, 1760, 58, Theme.Panel);
                d.Rect(-874, y, 12, 58, MatchView.ColorOf(_w, f));
                FighterArt.Flag(d, f.DefId, f.Palette, -826, y, 40);
                d.Text((_names[f.Slot] ?? (f.Cpu ? "CPU" : "Player " + (f.Slot + 1))) + "   " + f.Def.Name, -785, y, 30, Theme.Cloth, Align.Left);
                string[] v = { f.Kos.ToString(), f.Falls.ToString(), f.DamageDealt / 10 + "%" };
                for (int c = 0; c < 3; c++) d.Text(v[c], 160 + c * 260, y, 32, Theme.Cloth, Align.Right);
            }
            DrawList_(d);
            d.Rect(660, -330, 520, 150, Theme.Ink);
            d.Rect(406, -330, 12, 150, _earned > 0 ? Theme.Yellow : Theme.Muted);
            HubScreen.Coin(d, 470, -305, 28);
            d.Text("+" + (int)(_earned * Math.Min(1f, _ticks / 50f)), 515, -303, 60, _earned > 0 ? Theme.Yellow : Theme.Muted, Align.Left);
            d.Text(App.Save.Points + " points in total", 440, -372, 27, Theme.Muted, Align.Left, false);
            Ui.Footer(d, App, App.Input.MenuPrompt("accept") + "  Select");
        }
    }
}
