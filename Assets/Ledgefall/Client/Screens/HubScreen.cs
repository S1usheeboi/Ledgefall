using System;
using System.Linq;
using Ledgefall.Simulation;

namespace Ledgefall.Client
{
    /// <summary>Look at every fighter up close, try them, and buy new ones with points from winning.</summary>
    public sealed class HubScreen : Screen
    {
        private int _i, _palette, _move, _moveTime;
        private float _turn = 36;
        private int _celebrate;
        private static readonly MoveSlot[] Show = { MoveSlot.SideHeavy, MoveSlot.UpLight, MoveSlot.NeutralSpecial, MoveSlot.SideSpecial, MoveSlot.NeutralAir, MoveSlot.DownHeavy };

        public int Selected => _i;
        private FighterDef Def => Content.Fighters[_i];
        private bool Owned => Wallet.Owns(App.Save, _i);

        public HubScreen(int start = -1) { _i = start; }
        public override void Enter() { if (_i < 0) _i = Enumerable.Range(0, Content.PlayableCount).FirstOrDefault(i => !Wallet.Owns(App.Save, i)); }
        public override void Resume() => App.PlayMusic(Music.Menu);

        private void Pick(int i) { if (i == _i) return; _i = i; _palette = _move = _moveTime = 0; App.Sound(Sfx.Move); }

        public override void Tick()
        {
            _turn = (_turn + 0.6f) % 360;
            if (_celebrate > 0) _celebrate--;
            if (++_moveTime > 110) { _moveTime = 0; _move = (_move + 1) % Show.Length; }
            int n = Content.PlayableCount, row = n / 2;
            foreach (var nav in App.Input.Navs.ToArray())
            {
                if (nav.X != 0) Pick((_i + nav.X + n) % n);
                else if (nav.Y != 0) Pick((_i + row) % n);
                else if (nav.Accept || nav.Start) { Buy(); return; }
                else if (nav.Alt) { Try(); return; }
                else if (nav.NextTab || nav.Alt2) { _palette = (_palette + 1) % 4; App.Sound(Sfx.Move); }
                else if (nav.PrevTab) { _palette = (_palette + 3) % 4; App.Sound(Sfx.Move); }
                else if (nav.Back) { App.Sound(Sfx.Back); App.Pop(); return; }
            }
            if (App.Pointer.RightClicked) { App.Sound(Sfx.Back); App.Pop(); return; }
            if (!App.Pointer.Clicked) return;
            for (int i = 0; i < n; i++) { Tile(i, out float x, out float y); if (Math.Abs(App.Pointer.X - x) < 56 && Math.Abs(App.Pointer.Y - y) < 56) { Pick(i); return; } }
            if (Math.Abs(App.Pointer.Y + 128) > 42) return;
            if (Math.Abs(App.Pointer.X - 260) < 230) Buy(); else if (Math.Abs(App.Pointer.X - 690) < 180) Try();
        }

        private void Buy()
        {
            if (Owned) { App.Toast(Def.Name + " is already on your team."); return; }
            int short_ = Def.Price - App.Save.Points;
            if (short_ > 0) { App.Sound(Sfx.Back); App.Toast("You need " + short_ + " more points. Win matches to earn them."); return; }
            App.Sound(Sfx.Select);
            int who = _i;
            App.Push(new DialogScreen("RECRUIT " + Def.Name + "?", "This uses " + Def.Price + " of your " + App.Save.Points + " points.", null,
                ("RECRUIT", () => { if (!Wallet.Buy(App.Save, who)) return; App.SaveNow(); _celebrate = 150; App.Sound(Sfx.Finish); App.Toast(Content.Fighters[who].Name + " joined your team!"); }),
                ("NOT YET", null)));
        }

        /// <summary>Training is open to everyone, so nobody has to buy a fighter blind.</summary>
        private void Try()
        {
            var s = new MatchSetup { Kind = SetupKind.Training, Cpus = 1, Stage = Content.Stages.Count - 1 };
            s.Seats[0] = new Seat { Device = App.Input.LastDevice, Fighter = _i, Palette = _palette, Ready = true };
            App.Sound(Sfx.Select);
            App.Push(new MatchScreen(s));
        }

        private static void Tile(int i, out float x, out float y) { int row = Content.PlayableCount / 2; x = -857 + i % row * 122; y = -262 - i / row * 122; }

        private static float Rate(float v, float low, float high) => Math.Max(0.08f, Math.Min(1, (v - low) / (high - low)));

        public override void Draw(DrawList d)
        {
            var skin = Skin.For(_i);
            var hue = skin.Colors(_palette)[0];
            d.Rect(0, 0, 1960, 1120, Theme.Deep);
            d.Rect(-520, 180, 920, 760, hue.Dark(0.55f));
            d.Fade(-520, 120, 920, 640, hue.Dark(0.2f).Fade(0.6f));
            d.Glow(-520, 220, 470, hue.Light(0.3f).Fade(0.35f + (_celebrate > 0 ? 0.3f : 0)));

            // The fighter turns on a podium and shows off a move every couple of seconds.
            var f = new Fighter(0) { DefId = _i, OnPlatform = 0 };
            if (_celebrate > 0) f.State = FState.Taunt;
            else if (_moveTime > 62)
            {
                f.State = FState.Attack; f.Move = (int)Show[_move];
                f.StateFrame = Math.Min(f.MoveDef.Total, (_moveTime - 62) * f.MoveDef.Total / 48);
            }
            float h = 205 + Def.Height * 0.15f, ground = -85;
            d.View(-520, 330);
            d.Surface(0, 0.5f);
            d.Drum(new V3(-520, ground - 46), new V3(-520, ground - 8), 250, 232, Theme.Panel);
            d.Surface(0.85f); d.Hoop(new V3(-520, ground - 8), new V3(232, 0), new V3(0, 0, 232), 6, Owned ? Theme.Yellow : Theme.Muted); d.Surface();
            d.View();
            _shown = Pose.Blend(_shown, Pose.For(f, App.Time, out float snap), snap * 0.6f);
            if (_shownFor != _i) { _shownFor = _i; _shown = Pose.For(new Fighter(0) { DefId = _i, OnPlatform = 0 }, App.Time, out _); }
            FighterArt.Draw(d, _i, _palette, _shown, -520, ground, h, 1, App.Time, 0, 0, 30 + (float)Math.Sin(_turn * Math.PI / 180) * 42);

            d.Text("FIGHTER HUB", -930, 480, 58, Theme.Cloth, Align.Left);
            d.Rect(770, 480, 340, 76, Theme.Ink); d.Rect(594, 480, 12, 76, Theme.Yellow);
            Coin(d, 640, 480, 22); d.Text(App.Save.Points.ToString("N0", System.Globalization.CultureInfo.InvariantCulture), 678, 481, 46, Theme.Yellow, Align.Left);

            const float left = 30;
            FighterArt.Flag(d, _i, _palette, left + 42, 350, 84);
            d.Text(Def.Name, left + 108, 368, 78, Theme.Cloth, Align.Left);
            d.Text(Def.Title, left + 110, 312, 30, Theme.Yellow, Align.Left, false);
            int line = 0;
            foreach (string t in Wrap(Def.Blurb, 58)) d.Text(t, left, 246 - line++ * 38, 29, Theme.Cloth, Align.Left, false);
            string[] names = { "Speed", "Power", "Weight", "Air", "Reach" };
            float power = Def[MoveSlot.SideHeavy].Hitboxes.Max(b => b.Damage), reach = Def[MoveSlot.SideLight].Hitboxes.Max(b => Math.Abs(b.X) + b.Radius);
            float[] rates = { Rate(Def.RunSpeed, 105, 210), Rate(power, 9, 22), Rate(Def.Weight, 65, 140), Rate(Def.AirSpeed * (1 + Def.AirJumps * 0.12f), 90, 180), Rate(reach, 1150, 2000) };
            for (int i = 0; i < names.Length; i++)
            {
                float y = 142 - i * 42;
                d.Text(names[i], left, y, 27, Theme.Muted, Align.Left, false);
                d.Rect(left + 400, y, 560, 16, Theme.Ink);
                d.Rect(left + 120 + rates[i] * 280, y, rates[i] * 560, 16, hue.Light(0.25f));
            }

            bool can = App.Save.Points >= Def.Price;
            d.Rect(260, -128, 460, 78, Owned ? Theme.Panel : can ? Theme.Yellow : Theme.Ink);
            if (Owned) d.Text("ON YOUR TEAM", 260, -128, 36, Theme.Cloth);
            else { var ink = can ? Theme.Ink : Theme.Muted; d.Text("RECRUIT", 52, -128, 36, ink, Align.Left); Coin(d, 370, -128, 17); d.Text(Def.Price.ToString(), 398, -127, 36, ink, Align.Left); }
            d.Rect(690, -128, 360, 78, Theme.PanelLit); d.Text("TRY IN TRAINING", 690, -128, 32, Theme.Cloth);

            for (int i = 0; i < Content.PlayableCount; i++)
            {
                Tile(i, out float x, out float y);
                bool own = Wallet.Owns(App.Save, i);
                if (i == _i) d.Rect(x, y, 118, 118, Theme.Yellow);
                d.Rect(x, y, 106, 106, Skin.For(i).Colors(0)[0].Dark(own ? 0.35f : 0.72f));
                FighterArt.Bust(d, i, x, y, 106, App.Time, own ? 0 : 0.7f);
                if (own) continue;
                d.Rect(x, y - 40, 106, 26, Theme.Ink.Fade(0.85f));
                Coin(d, x - 28, y - 40, 9); d.Text(Content.Fighters[i].Price.ToString(), x - 12, y - 40, 22, App.Save.Points >= Content.Fighters[i].Price ? Theme.Yellow : Theme.Muted, Align.Left);
            }
            int have = Enumerable.Range(0, Content.PlayableCount).Count(i => Wallet.Owns(App.Save, i));
            d.Text(have + " of " + Content.PlayableCount + " fighters", 180, -240, 32, Theme.Cloth, Align.Left);
            string[] earn = { "Beat CPU fighters", (50 + 15) + " to " + (50 + 15 * 9), "Win online", Wallet.OnlineWin.ToString(), "Clear a challenge", Wallet.ChallengeClear + ", first time " + (Wallet.ChallengeClear + Wallet.FirstClear), "Each survival wave", Wallet.PerWave.ToString() };
            for (int i = 0; i < 4; i++) { d.Text(earn[i * 2], 180, -288 - i * 36, 25, Theme.Muted, Align.Left, false); d.Text(earn[i * 2 + 1], 470, -288 - i * 36, 25, Theme.Yellow, Align.Left); }
            Ui.Footer(d, App, App.Input.MenuPrompt("accept") + "  Recruit", App.Input.MenuPrompt("alt") + "  Try", App.Input.MenuPrompt("tabs") + "  Colour", App.Input.MenuPrompt("back") + "  Back");
        }
        private Pose _shown;
        private int _shownFor = -1;

        public static void Coin(DrawList d, float x, float y, float r)
        {
            d.View(x, y);
            d.Surface(0.25f, 1.2f);
            d.Drum(new V3(x, y, r * 0.15f), new V3(x, y, -r * 0.15f), r, r, Theme.Yellow.Dark(0.12f));
            d.Cone(new V3(x, y - r * 0.5f, -r * 0.3f), new V3(x, y + r * 0.6f, -r * 0.3f), new V3(r * 0.45f, 0), new V3(0, 0, r * 0.1f), Theme.Yellow.Light(0.45f), 4);
            d.Surface();
            d.View();
        }

        private static System.Collections.Generic.IEnumerable<string> Wrap(string text, int width)
        {
            string line = "";
            foreach (string word in text.Split(' '))
            {
                if (line.Length + word.Length + 1 > width) { yield return line; line = ""; }
                line += (line.Length > 0 ? " " : "") + word;
            }
            if (line.Length > 0) yield return line;
        }
    }
}
