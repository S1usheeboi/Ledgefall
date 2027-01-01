using System;
using System.Collections.Generic;
using System.Linq;
using Ledgefall.Simulation;

namespace Ledgefall.Client
{
    public enum SetupKind { Versus, Coop, Solo, Training, Tutorial }

    public sealed class Seat { public int Device = -1, Fighter, Palette, Team; public bool Ready; }

    /// <summary>Choices collected across the menus before a local match.</summary>
    public sealed class MatchSetup
    {
        public SetupKind Kind;
        public MatchConfig Rules = new MatchConfig();
        public Seat[] Seats = new Seat[MatchConfig.PlayerSlots];
        public int Cpus, CpuLevel = 4, Stage;
        public bool Teams;

        public bool OnePlayer => Kind == SetupKind.Solo || Kind == SetupKind.Training || Kind == SetupKind.Tutorial;
        public int Players => Seats.Count(s => s != null);

        public MatchConfig Build(Random random)
        {
            var c = MatchConfig.FromBytes(Rules.ToBytes());
            c.Stage = Stage;
            c.Seed = (uint)random.Next(1, int.MaxValue);
            c.Slots = new SlotConfig[MatchConfig.PlayerSlots];
            if (Kind == SetupKind.Training || Kind == SetupKind.Tutorial) c.Mode = MatchMode.Training;
            bool teamBattle = Kind == SetupKind.Coop && !c.IsCoop;
            for (int i = 0; i < Seats.Length; i++)
                if (Seats[i] != null) c.Slots[i] = new SlotConfig { Active = true, Fighter = Seats[i].Fighter, Palette = Seats[i].Palette, Team = teamBattle ? 0 : Teams ? Seats[i].Team : i };
            int left = c.IsCoop ? 0 : Cpus;
            for (int i = 0; i < Seats.Length && left > 0; i++)
            {
                if (c.Slots[i].Active) continue;
                c.Slots[i] = new SlotConfig { Active = true, Cpu = true, Fighter = random.Next(Content.PlayableCount), Palette = i, CpuLevel = CpuLevel, Team = teamBattle ? 1 : Teams ? i % 2 : i };
                left--;
            }
            return c;
        }

        /// <summary>Why the match cannot start yet, or null.</summary>
        public string Problem()
        {
            if (Players == 0) return "Press a button to join.";
            if (Seats.Any(s => s != null && !s.Ready)) return "";
            if (OnePlayer || Rules.IsCoop || Kind == SetupKind.Coop) return null;
            if (Players + Cpus < 2) return "Waiting for a second player.";
            if (Teams && Cpus == 0 && Seats.Where(s => s != null).Select(s => s.Team).Distinct().Count() < 2) return "Everyone is on the same team.";
            return null;
        }
    }

    public sealed class CharacterScreen : Screen
    {
        private readonly MatchSetup _s;
        public CharacterScreen(MatchSetup s) { _s = s; }
        public override void Enter()
        {
            if (!_s.OnePlayer) return;
            // Someone who got here with the mouse has not used a device yet.
            int device = App.Input.LastDevice;
            if (!App.Input.Connected(device) && App.Input.Devices.Count > 0) device = App.Input.Devices[0].Id;
            Join(device);
        }
        public override void Resume() { foreach (var s in _s.Seats) if (s != null) s.Ready = false; }

        private Seat Join(int device)
        {
            if (_s.OnePlayer && _s.Players > 0) return null;
            int i = Array.IndexOf(_s.Seats, null);
            if (i < 0) return null;
            App.Sound(Sfx.Respawn);
            return _s.Seats[i] = new Seat { Device = device, Fighter = i, Team = i % 2, Palette = 0 };
        }

        private bool Taken(Seat me) => _s.Seats.Any(o => o != null && o != me && o.Fighter == me.Fighter && o.Palette == me.Palette);
        private void FixPalette(Seat s, int by) { for (int i = 0; i < 4; i++) { s.Palette = (s.Palette + by + 4) % 4; if (!Taken(s)) return; } }

        public override void Tick()
        {
            // A seat whose controller was unplugged waits for any new device to claim it.
            foreach (var n in App.Input.Navs.ToArray())
            {
                var seat = Array.Find(_s.Seats, s => s != null && s.Device == n.Device);
                if (seat == null && (n.Accept || n.Start))
                {
                    var orphan = _s.OnePlayer ? _s.Seats.FirstOrDefault(s => s != null) : Array.Find(_s.Seats, s => s != null && !App.Input.Connected(s.Device));
                    if (orphan != null) { orphan.Device = n.Device; continue; }
                    seat = Join(n.Device);
                    if (seat != null && Taken(seat)) FixPalette(seat, 1);
                    continue;
                }
                if (n.Back)
                {
                    if (seat == null || !seat.Ready && _s.Players <= 1) { App.Sound(Sfx.Back); App.Pop(); return; }
                    if (seat.Ready) seat.Ready = false; else _s.Seats[Array.IndexOf(_s.Seats, seat)] = null;
                    App.Sound(Sfx.Back);
                    continue;
                }
                if (seat == null) continue;
                if (seat.Ready) { if ((n.Accept || n.Start) && _s.Problem() == null) { Go(); return; } continue; }
                if (n.X != 0) seat.Fighter = (seat.Fighter + n.X + Content.PlayableCount) % Content.PlayableCount;
                if (n.Y != 0) seat.Fighter = (seat.Fighter + Columns) % Content.PlayableCount;
                if (n.X != 0 || n.Y != 0) { App.Sound(Sfx.Move); if (Taken(seat)) FixPalette(seat, 1); }
                if (n.PrevTab) FixPalette(seat, -1);
                if (n.NextTab || n.Alt) FixPalette(seat, 1);
                if (n.Alt2 && _s.Teams) seat.Team = (seat.Team + 1) % 4;
                if ((n.Accept || n.Start) && !Wallet.Owns(App.Save, seat.Fighter)) { Locked(seat.Fighter); continue; }
                if (n.Accept || n.Start)
                {
                    seat.Ready = true;
                    App.Sound(Sfx.Select);
                    if (_s.OnePlayer) { Go(); return; }
                }
            }
            if (App.Pointer.Clicked)
            {
                var mine = _s.Seats.FirstOrDefault(s => s != null && App.Input.Find(s.Device)?.Kind == DeviceKind.KeysLeft) ?? (_s.OnePlayer ? _s.Seats[0] : null);
                var keys = App.Input.Devices.Find(x => x.Kind == DeviceKind.KeysLeft);
                if (mine == null && keys != null) mine = Join(keys.Id); // The mouse belongs to the left-hand keyboard player.
                for (int i = 0; i < Content.PlayableCount && mine != null; i++)
                {
                    Card(i, out float x, out float y);
                    if (Math.Abs(App.Pointer.X - x) < 112 && Math.Abs(App.Pointer.Y - y) < 135) { if (!Wallet.Owns(App.Save, i)) { mine.Ready = false; mine.Fighter = i; Locked(i); return; } mine.Fighter = i; if (Taken(mine)) FixPalette(mine, 1); mine.Ready = true; App.Sound(Sfx.Select); if (_s.OnePlayer) { Go(); return; } }
                }
            }
        }

        private void Go()
        {
            App.Sound(Sfx.Finish, 0.6f);
            if (_s.Kind == SetupKind.Training || _s.Kind == SetupKind.Tutorial) App.Push(new MatchScreen(_s));
            else App.Push(new StageScreen(_s));
        }

        private void Locked(int i)
        {
            App.Sound(Sfx.Back);
            App.Toast(Content.Fighters[i].Name + " costs " + Content.Fighters[i].Price + " points in the Fighter Hub. You have " + App.Save.Points + ".");
        }

        private const int Columns = 8;
        private static void Card(int i, out float x, out float y) { x = -822 + i % Columns * 235; y = 302 - i / Columns * 284; }

        public override void Draw(DrawList d)
        {
            d.Rect(0, 0, 1960, 1120, Theme.Deep);
            d.Text("CHOOSE YOUR FIGHTER", -900, 480, 50, Theme.Cloth, Align.Left);
            for (int i = 0; i < Content.PlayableCount; i++)
            {
                Card(i, out float x, out float y);
                var skin = Skin.For(i);
                var def = Content.Fighters[i];
                bool own = Wallet.Owns(App.Save, i);
                d.Rect(x, y, 222, 270, skin.Colors(0)[0].Dark(own ? 0.5f : 0.78f));
                if (own) d.Fade(x, y - 20, 222, 230, skin.Colors(0)[0].Dark(0.1f).Fade(0.55f));
                var f = new Fighter(i) { DefId = i, OnPlatform = 0 };
                d.Clip(x, y, 222, 270);
                FighterArt.Draw(d, i, 0, Pose.For(f, App.Time, out _), x, y - 84, 66 + def.Height * 0.066f, 1, App.Time, dim: own ? 0 : 0.72f);
                d.Clip();
                d.Rect(x, y - 112, 222, 46, Theme.Ink);
                FighterArt.Flag(d, i, 0, x - 88, y - 112, 28, own ? 1 : 0.4f);
                d.Text(def.Name, x - 66, y - 111, 29, own ? Theme.Cloth : Theme.Muted, Align.Left);
                if (!own) { HubScreen.Coin(d, x + 42, y + 110, 12); d.Text(def.Price.ToString(), x + 60, y + 111, 27, Theme.Yellow, Align.Left); }
                int n = 0;
                for (int s = 0; s < 4; s++)
                {
                    if (_s.Seats[s] == null || _s.Seats[s].Fighter != i) continue;
                    var c = Theme.Players[s];
                    foreach (float side in new[] { -1f, 1f }) { d.Rect(x + side * (111 - n * 6), y, 7, 270 - n * 12, c); d.Rect(x, y + side * (135 - n * 6), 229 - n * 12, 7, c); }
                    d.Rect(x - 84 + n * 46, y + 112, 42, 32, c);
                    d.Text("P" + (s + 1), x - 84 + n * 46, y + 112, 23, s == 2 ? Theme.Ink : Theme.Cloth);
                    n++;
                }
            }
            int seats = _s.OnePlayer ? 1 : 4;
            for (int s = 0; s < seats; s++) DrawSeat(d, s, _s.OnePlayer ? 0 : -697 + s * 465);
            string problem = _s.Problem();
            if (problem == null) { d.Rect(0, -198, 1960, 72, Theme.Yellow); d.Text("READY?  PRESS " + App.Input.MenuPrompt("accept").ToUpperInvariant() + " AGAIN", 0, -198, 42, Theme.Ink); }
            Ui.Footer(d, App, App.Input.MenuPrompt("accept") + "  Join / pick", App.Input.MenuPrompt("tabs") + "  Colour", _s.Teams ? App.Input.MenuPrompt("alt2") + "  Team" : "", App.Input.MenuPrompt("back") + "  Back");
        }

        private void DrawSeat(DrawList d, int i, float x)
        {
            var seat = _s.Seats[i];
            float w = _s.OnePlayer ? 1500 : 440;
            var c = Theme.Players[i];
            d.Rect(x, -358, w, 200, seat == null ? Theme.Panel.Fade(0.5f) : Theme.Panel);
            d.Rect(x, -254, w, 10, seat == null ? c.Fade(0.4f) : _s.Teams ? Theme.Team(seat.Team) : c);
            if (seat == null)
            {
                bool cpu = _s.Kind != SetupKind.Tutorial && !_s.Rules.IsCoop && i >= 4 - _s.Cpus && i >= _s.Players;
                d.Text(cpu ? "CPU  LEVEL " + _s.CpuLevel : "PRESS TO JOIN", x, -350, 30, Theme.Muted);
                return;
            }
            var def = Content.Fighters[seat.Fighter];
            float left = x - w / 2 + 22;
            var f = new Fighter(i) { DefId = seat.Fighter, OnPlatform = 0, State = seat.Ready ? FState.Shield : FState.Ground };
            FighterArt.Draw(d, seat.Fighter, seat.Palette, Pose.For(f, App.Time, out _), x + w / 2 - 78, -446, 60 + def.Height * 0.05f, -1, App.Time);
            d.Text(def.Name, left, -292, 42, Theme.Cloth, Align.Left);
            d.Text(def.Title, left, -334, 23, Theme.Muted, Align.Left, false);
            if (_s.OnePlayer) d.Text(def.Blurb, left, -380, 26, Theme.Cloth, Align.Left, false);
            var device = App.Input.Find(seat.Device);
            string state = device == null ? "Reconnect a controller" : seat.Ready ? "READY" : device.Name;
            d.Text(state, left, -424, seat.Ready ? 32 : 22, device == null ? Theme.Red.Light(0.3f) : seat.Ready ? Theme.Yellow : Theme.Muted, Align.Left, seat.Ready);
        }
    }

    public sealed class StageScreen : Screen
    {
        private readonly MatchSetup _s;
        private int _i;
        public StageScreen(MatchSetup s) { _s = s; }
        private int Count => Content.Stages.Count; // The last tile is Random; Grid Room stays in training.

        public override void Tick()
        {
            foreach (var n in App.Input.Navs.ToArray())
            {
                if (n.X != 0 || n.Y != 0) { _i = (_i + (n.X != 0 ? n.X : -n.Y) + Count) % Count; App.Sound(Sfx.Move); }
                if (n.Back) { App.Sound(Sfx.Back); App.Pop(); return; }
                if (n.Accept || n.Start) { Go(); return; }
            }
            if (App.Pointer.RightClicked) { App.Pop(); return; }
            if (!App.Pointer.Moved && !App.Pointer.Clicked) return;
            for (int i = 0; i < Count; i++)
            {
                if (Math.Abs(App.Pointer.X - TileX(i)) > 170 || Math.Abs(App.Pointer.Y + 330) > 100) continue;
                _i = i;
                if (App.Pointer.Clicked) { Go(); return; }
            }
        }

        private float TileX(int i) => -720 + i * 360;

        private void Go()
        {
            _s.Stage = _i == Count - 1 ? App.Random.Next(Count - 1) : _i;
            App.Sound(Sfx.Select);
            App.Replace(new MatchScreen(_s));
        }

        public override void Draw(DrawList d)
        {
            d.Rect(0, 0, 1960, 1120, Theme.Deep);
            bool random = _i == Count - 1;
            if (random) { d.Rect(0, 165, 1000, 520, Theme.Panel); d.Text("?", 0, 165, 320, Theme.Yellow); }
            else StageArt.Thumbnail(d, _i, 0, 165, 1000, 520);
            d.Text("CHOOSE A STAGE", -900, 480, 50, Theme.Cloth, Align.Left);
            d.Text(random ? "RANDOM" : Content.Stages[_i].Name, 0, -138, 44, Theme.Cloth);
            for (int i = 0; i < Count; i++)
            {
                float x = TileX(i);
                if (i == _i) d.Rect(x, -330, 344, 204, Theme.Yellow);
                if (i == Count - 1) { d.Rect(x, -330, 324, 184, Theme.Panel); d.Text("?", x, -330, 110, Theme.Cloth); }
                else StageArt.Thumbnail(d, i, x, -330, 324, 184);
            }
            d.Text(random ? "Leave it to the wind." : Content.Stages[_i].Blurb, 0, -190, 26, Theme.Muted, Align.Center, false);
            Ui.Footer(d, App, App.Input.MenuPrompt("accept") + "  Start", App.Input.MenuPrompt("back") + "  Back");
        }
    }
}
