using System;
using System.Collections.Generic;
using Ledgefall.Simulation;

namespace Ledgefall.Client
{
    public sealed class TitleScreen : ListScreen
    {
        private bool _offered;
        protected override float TopY => 60;
        protected override float RowW => 700;

        public override void Enter()
        {
            Add("PLAY", () => App.Push(new PlayScreen()), "Fight, team up or practise.");
            Add("FIGHTER HUB", () => App.Push(new HubScreen()), "Recruit new fighters with the points you win.").Value = () => App.Save.Points + " pts";
            Add("SETTINGS", () => App.Push(new SettingsScreen()), "Controls, sound, graphics and updates.");
            Add("CREDITS", () => App.Push(new CreditsScreen()), "");
            Add("QUIT", () => App.Platform.Quit(), "");
            App.PlayMusic(Music.Menu);
        }

        public override void Resume() => App.PlayMusic(Music.Menu);
        protected override void Cancel() { }

        public override void Tick()
        {
            if (!_offered && App.Updates.State == UpdateState.Available && App.Updates.LatestVersion != App.Save.SkippedVersion)
            {
                _offered = true;
                App.Push(new UpdateScreen());
                return;
            }
            base.Tick();
        }

        public override void Draw(DrawList d)
        {
            float t = App.Time;
            var cam = new Camera { X = (float)Math.Sin(t * 0.12f) * 1.4f, Y = 2.6f, Scale = 92 };
            StageArt.Background(d, 0, cam, t);
            // A fighter from the roster stands guard, changing every few seconds.
            int who = (int)(t / 5) % Content.PlayableCount;
            var f = new Fighter(0) { DefId = who, State = FState.Ground, OnPlatform = 0 };
            var pose = t % 5 > 3.6f ? Taunt(f, t) : Pose.For(f, t, out _);
            d.View(470, 60);
            d.Surface(0, 0.12f);
            d.Block(new V3(470, -450, 40), 820, 210, 420, Col.Hex(0x7A5443), 18); d.Block(new V3(470, -350, 40), 850, 42, 450, Col.Hex(0x74B85A), 12);
            for (int i = 0; i < 24; i++) d.Cone(new V3(63 + i * 35.4f, -364, -186), new V3(63 + i * 35.4f, -398 - i * 7 % 3 * 9, -184), new V3(19, 0), new V3(0, 0, 6), Col.Hex(0x74B85A).Dark(i % 2 * 0.06f));
            d.Surface(); d.View();
            d.Ellipse(450, -327, 300, 44, Theme.Ink.Fade(0.3f));
            FighterArt.Draw(d, who, 0, pose, 440, -326, 250 + Content.Fighters[who].Height * 0.17f, -1, t);
            d.Rect(-560, 0, 860, 1120, Theme.Deep.Fade(0.94f));
            d.Rect(-124, 0, 12, 1120, Theme.Yellow);
            d.Text("LEDGEFALL", -864, 330, 132, Theme.Cloth, Align.Left);
            for (int i = 0; i < Content.PlayableCount; i++) FighterArt.Flag(d, i, 0, -843 + i * 43, 222, 34);
            DrawList_(d);
            d.Rect(470, -425, 620, 112, Theme.Ink.Fade(0.82f));
            d.Text(Content.Fighters[who].Name, 470, -404, 54, Theme.Cloth);
            d.Text(Content.Fighters[who].Title, 470, -452, 28, Theme.Cloth, Align.Center, false);
            Ui.Hint(d, Items[Index].Hint);
            Ui.Footer(d, App, App.Input.MenuPrompt("accept") + "  Select");
        }

        private static Pose Taunt(Fighter f, float t) { f.State = FState.Taunt; return Pose.For(f, t, out _); }
    }

    public sealed class PlayScreen : ListScreen
    {
        protected override string Title => "PLAY";
        public override void Enter()
        {
            Add("LOCAL VERSUS", () => App.Push(new RulesScreen(new MatchSetup { Kind = SetupKind.Versus, Cpus = 1 })), "Up to four players on this PC, with CPU fighters if you want them.");
            Add("LOCAL CO-OP", () => App.Push(new CoopScreen(false)), "Work together against waves and challenges.");
            Add("ONLINE", () => App.Push(new OnlineScreen()), "Quick matches, private rooms and online co-op.");
            Add("SOLO CHALLENGES", () => App.Push(new CoopScreen(true)), "The same survival and challenges, on your own.");
            Add("TRAINING", () => App.Push(new CharacterScreen(new MatchSetup { Kind = SetupKind.Training, Cpus = 1, Stage = Content.Stages.Count - 1 })), "Practise on a partner that stands, jumps, shields or fights.");
            Add("TUTORIAL", () => App.Push(new CharacterScreen(new MatchSetup { Kind = SetupKind.Tutorial, Cpus = 1, Stage = Content.Stages.Count - 1 })), "Learn the basics, then the special moves of any fighter.");
        }
    }

    public sealed class CoopScreen : ListScreen
    {
        private readonly bool _solo;
        public CoopScreen(bool solo) { _solo = solo; }
        protected override string Title => _solo ? "SOLO CHALLENGES" : "LOCAL CO-OP";
        protected override string Subtitle => _solo ? "Best survival wave: " + App.Save.BestWaveSolo : "Best survival wave together: " + App.Save.BestWaveCoop;

        public override void Enter()
        {
            Add("SURVIVAL", () => Go(MatchMode.Survival, 0), "Endless waves. A boss arrives every fifth one.");
            if (!_solo) Add("TEAM BATTLE", () => { var s = new MatchSetup { Kind = SetupKind.Coop, Cpus = 2, CpuLevel = 5 }; s.Rules.Mode = MatchMode.Stock; App.Push(new CharacterScreen(s)); }, "Your side against a team of two CPU fighters.");
            for (int i = 0; i < Content.Challenges.Count; i++)
            {
                int n = i;
                Add(Content.Challenges[i].Name, () => Go(MatchMode.Challenge, n), Content.Challenges[i].Blurb).Value = () => App.Save.Cleared.Contains((_solo ? "solo" : "coop") + n) ? "Cleared" : "";
            }
        }

        private void Go(MatchMode mode, int challenge)
        {
            var s = new MatchSetup { Kind = _solo ? SetupKind.Solo : SetupKind.Coop };
            s.Rules.Mode = mode;
            s.Rules.Challenge = challenge;
            App.Push(new CharacterScreen(s));
        }
    }

    public sealed class RulesScreen : ListScreen
    {
        private readonly MatchSetup _s;
        private readonly Action _done;
        public RulesScreen(MatchSetup s, Action done = null) { _s = s; _done = done; }
        protected override string Title => "MATCH RULES";

        public override void Enter()
        {
            Add(_done == null ? "CHOOSE FIGHTERS" : "DONE", () => { if (_done != null) { App.Pop(); _done(); } else App.Push(new CharacterScreen(_s)); });
            AddRules(Items, _s, _done != null);
        }

        protected override void Cancel() { base.Cancel(); _done?.Invoke(); }

        public static void AddRules(List<MenuItem> items, MatchSetup s, bool online)
        {
            var r = s.Rules;
            void Row(string label, Func<string> v, Action<int> c, string hint, Func<bool> on = null) => items.Add(new MenuItem { Label = label, Value = v, Change = c, Hint = hint, Enabled = on ?? (() => true) });
            if (online)
            {
                Row("Game", () => r.Mode == MatchMode.Survival ? "Co-op survival" : r.Mode == MatchMode.Challenge ? "Co-op challenge" : r.Mode == MatchMode.Timed ? "Timed" : "Stock",
                    d => { var order = new[] { MatchMode.Stock, MatchMode.Timed, MatchMode.Survival, MatchMode.Challenge }; r.Mode = order[(Array.IndexOf(order, r.Mode) + d + 4) % 4]; }, "Fight each other, or team up.");
                Row("Challenge", () => Content.Challenges[r.Challenge].Name, d => r.Challenge = Cycle(r.Challenge, d, 0, Content.Challenges.Count - 1), "", () => r.Mode == MatchMode.Challenge);
                Row("Stage", () => Content.Stages[r.Stage].Name, d => r.Stage = Cycle(r.Stage, d, 0, Content.Stages.Count - 2), "");
            }
            else Row("Mode", () => r.Mode == MatchMode.Timed ? "Timed" : "Stock", _ => r.Mode = r.Mode == MatchMode.Timed ? MatchMode.Stock : MatchMode.Timed, "Stock: last one standing. Timed: most knockouts when the clock runs out.");
            Row("Stocks", () => r.Stocks.ToString(), d => r.Stocks = Cycle(r.Stocks, d, 1, 9), "Lives per fighter.", () => r.Mode == MatchMode.Stock || r.Mode == MatchMode.Survival);
            Row("Time limit", () => r.TimeFrames / 3600 + " min", d => r.TimeFrames = Cycle(r.TimeFrames / 3600, d, 1, 15) * 3600, "", () => r.Mode == MatchMode.Stock || r.Mode == MatchMode.Timed);
            Row("Launch power", () => r.LaunchRate + "%", d => r.LaunchRate = Cycle(r.LaunchRate / 10, d, 5, 20) * 10, "How far every hit sends you. 100% is standard.");
            Row("Teams", () => s.Teams ? "On" : "Off", _ => s.Teams = !s.Teams, "Pick team colours on the fighter screen.", () => !r.IsCoop);
            Row("Friendly fire", () => r.FriendlyFire ? "On" : "Off", _ => r.FriendlyFire = !r.FriendlyFire, "Whether teammates can hit each other.", () => s.Teams && !r.IsCoop);
            if (!online) Row("CPU fighters", () => s.Cpus.ToString(), d => s.Cpus = Cycle(s.Cpus, d, 0, 3), "They fill seats no player has taken.");
            Row("CPU level", () => online && s.CpuLevel == 0 ? "No CPUs" : s.CpuLevel.ToString(), d => s.CpuLevel = Cycle(s.CpuLevel, d, online ? 0 : 1, 9), online ? "CPUs fill empty seats when the match starts." : "1 is gentle, 9 is ruthless.", () => online || s.Cpus > 0);
        }

        public static int Cycle(int v, int d, int min, int max) { v += d; return v > max ? min : v < min ? max : v; }
    }

    public sealed class CreditsScreen : Screen
    {
        public override void Tick() { foreach (var n in App.Input.Navs) if (n.Accept || n.Back || n.Start) { App.Sound(Sfx.Back); App.Pop(); return; } if (App.Pointer.Clicked || App.Pointer.RightClicked) App.Pop(); }
        public override void Draw(DrawList d)
        {
            Ui.Backdrop(d, App.Time);
            Ui.Header(d, "CREDITS", "Free to play, free to share, free to change.");
            string[] lines = { "Game direction", "The Ledgefall project", "", "Fighters, stages, animation, music and sound", "Original to this game and generated by its own code", "", "Built with", "Unity and the Unity Input System" };
            for (int i = 0; i < lines.Length; i++) d.Text(lines[i], -856, 230 - i * 58, i == 0 || i == 3 || i == 6 ? 28 : 38, i == 0 || i == 3 || i == 6 ? Theme.Yellow : Theme.Cloth, Align.Left, !(i == 0 || i == 3 || i == 6));
            Ui.Footer(d, App, App.Input.MenuPrompt("back") + "  Back");
        }
    }

    public sealed class UpdateScreen : ListScreen
    {
        protected override string Title => App.Updates.State == UpdateState.Ready ? "READY TO INSTALL" : "UPDATE AVAILABLE";
        protected override string Subtitle => App.Updates.Message;
        protected override float TopY => 230;

        public override void Enter()
        {
            var u = App.Updates;
            Items.Add(new MenuItem
            {
                Label = u.SelfInstall ? "UPDATE" : "GET THE NEW VERSION", Hint = u.SelfInstall ? "Your settings and records are kept." : "Opens the download page. Replace the old app with the new one; your settings and records are kept.",
                Value = () => u.State == UpdateState.Downloading ? (int)(u.Progress * 100) + "%" : u.State == UpdateState.Ready ? "Restart now" : "",
                Act = () =>
                {
                    if (u.State == UpdateState.Ready) App.Platform.InstallUpdate(u);
                    else if (u.State != UpdateState.Downloading) { if (u.CanInstall) _ = u.DownloadAsync(); else App.Platform.OpenUrl(u.PageUrl); }
                }
            });
            Add("SEE RELEASE PAGE", () => App.Platform.OpenUrl(u.PageUrl));
            Add("LATER", () => App.Pop(), "Offline play always works. Online play may need the same version as everyone else.");
            Add("SKIP THIS VERSION", () => { App.Save.SkippedVersion = u.LatestVersion; App.SaveNow(); App.Pop(); });
        }

        public override void Draw(DrawList d)
        {
            base.Draw(d);
            int row = 0;
            foreach (string line in App.Updates.Notes.Split('\n'))
            {
                string text = line.Trim().TrimStart('#', '-', '*', ' ');
                if (text.Length == 0 || row > 6) continue;
                d.Text(text.Length > 78 ? text.Substring(0, 75) + "..." : text, -856, -90 - row++ * 42, 26, Theme.Muted, Align.Left, false);
            }
        }
    }
}
