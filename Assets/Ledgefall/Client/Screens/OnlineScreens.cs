using System;
using System.Linq;
using Ledgefall.Netcode;
using Ledgefall.Simulation;

namespace Ledgefall.Client
{
    public sealed class OnlineScreen : ListScreen
    {
        private Action _pending;
        private NetError _shown;
        protected override string Title => "ONLINE";
        protected override string Subtitle
        {
            get
            {
                switch (App.Net.State)
                {
                    case NetState.Online: return "Connected to " + App.Save.ServerAddress + ". Ping " + App.Net.PingMs + " ms.";
                    case NetState.Connecting: return "Connecting to " + App.Save.ServerAddress + "...";
                    default: return App.Net.ErrorText.Length > 0 ? App.Net.ErrorText : "Playing as " + App.Save.PlayerName + ".";
                }
            }
        }

        public override void Enter()
        {
            Add("QUICK MATCH", () => With(() => App.Net.QuickMatch(new MatchConfig())), "Join the next open versus room.");
            Add("QUICK CO-OP", () => With(() => App.Net.QuickMatch(new MatchConfig { Mode = MatchMode.Survival })), "Join strangers for survival.");
            Add("CREATE PRIVATE ROOM", () => With(() => App.Net.CreateRoom(new MatchConfig(), false, 0)), "You get a five-letter code to send to friends.");
            Add("JOIN WITH CODE", () => App.Push(new TextScreen("ROOM CODE", "Ask your friend for their five-letter code.", "", Protocol.CodeLength, true, code => With(() => App.Net.JoinRoom(code)))));
            Add("Server", () => App.Push(new TextScreen("SERVER ADDRESS", "A host name or IP address. Add :port if it is not " + Protocol.DefaultPort + ".", App.Save.ServerPort == Protocol.DefaultPort ? App.Save.ServerAddress : App.Save.ServerAddress + ":" + App.Save.ServerPort, 60, false, SetServer)), "Everyone who wants to meet must use the same server.").Value = () => App.Save.ServerAddress;
            Items.Add(new MenuItem { Label = "Host on this PC", Hint = "Lets people on your network join you with no other server.", Value = () => App.Platform.Hosting ? "On" : "Off", Act = ToggleHost });
        }

        private void SetServer(string text)
        {
            int colon = text.LastIndexOf(':');
            int port = Protocol.DefaultPort;
            if (colon > 0 && int.TryParse(text.Substring(colon + 1), out int p) && p > 0 && p < 65536) { port = p; text = text.Substring(0, colon); }
            if (text.Length == 0) return;
            App.Net.Close();
            App.Save.ServerAddress = text;
            App.Save.ServerPort = port;
            App.SaveNow();
        }

        private void ToggleHost()
        {
            if (App.Platform.Hosting) { App.Net.Close(); App.Platform.StopHost(); return; }
            string error = App.Platform.StartHost(Protocol.DefaultPort);
            if (error != null) { App.Toast("Could not host: " + error); return; }
            SetServer("127.0.0.1");
            App.Toast("Hosting. Others on your network use " + App.Platform.LanAddress);
        }

        private void With(Action act)
        {
            _pending = act;
            if (App.Net.State == NetState.Offline) App.Net.Connect(App.Save.ServerAddress, App.Save.ServerPort, App.Save.PlayerName);
        }

        protected override void Cancel() { App.Net.Close(); base.Cancel(); }

        public override void Tick()
        {
            if (App.Net.Room != null) { _pending = null; App.Push(new LobbyScreen()); return; }
            if (_pending != null && App.Net.State == NetState.Online) { var p = _pending; _pending = null; p(); }
            if (App.Net.State == NetState.Offline) _pending = null;
            if (App.Net.LastError != _shown) { _shown = App.Net.LastError; if (_shown != NetError.None) App.Toast(App.Net.ErrorText); }
            base.Tick();
        }
    }

    public sealed class LobbyScreen : Screen
    {
        public override void Resume() => App.PlayMusic(Music.Menu);

        public override void Tick()
        {
            var room = App.Net.Room;
            if (room == null)
            {
                if (App.Net.State == NetState.Offline && App.Net.ErrorText.Length > 0) App.Toast(App.Net.ErrorText);
                App.Pop();
                return;
            }
            if (App.Net.Match != null) { App.Push(new MatchScreen(App.Net)); return; }
            var me = room.Members[room.YourSlot];
            foreach (var n in App.Input.Navs.ToArray())
            {
                if (n.Back)
                {
                    App.Sound(Sfx.Back);
                    if (me.Ready) App.Net.SetReady(false); else { App.Net.LeaveRoom(); App.Pop(); }
                    return;
                }
                if (n.Accept) { App.Sound(Sfx.Select); App.Net.SetReady(!me.Ready); return; }
                if (n.Alt2) { App.Platform.CopyText(room.Code); App.Toast("Copied room code " + room.Code); }
                if (me.Ready) continue;
                int fighter = me.Fighter, palette = me.Palette, team = me.Team;
                if (n.X != 0) fighter = (fighter + n.X + Content.PlayableCount) % Content.PlayableCount;
                if (n.NextTab) palette = (palette + 1) % 4;
                if (n.PrevTab) palette = (palette + 3) % 4;
                if (n.Y != 0) team = (team + n.Y + 4) % 4;
                if (fighter != me.Fighter || palette != me.Palette || team != me.Team)
                {
                    App.Sound(Sfx.Move);
                    me.Fighter = fighter; me.Palette = palette; me.Team = team; // Show it at once; the server confirms.
                    App.Net.SetPick(fighter, palette, team);
                }
                if ((n.Alt || n.Start) && room.Host == room.YourSlot)
                {
                    var setup = new MatchSetup { Rules = MatchConfig.FromBytes(room.Rules.ToBytes()), CpuLevel = room.CpuFill, Teams = true };
                    App.Push(new RulesScreen(setup, () => App.Net.SetRules(setup.Rules, setup.CpuLevel)));
                    return;
                }
            }
        }

        public override void Draw(DrawList d)
        {
            var room = App.Net.Room;
            d.Rect(0, 0, 1960, 1120, Theme.Deep);
            if (room == null) return;
            d.Text("ROOM", -900, 470, 40, Theme.Muted, Align.Left);
            for (int i = 0; i < room.Code.Length; i++) { d.Rect(-720 + i * 84, 465, 76, 92, i % 2 == 0 ? Theme.Yellow : Theme.Cloth); d.Text(room.Code[i].ToString(), -720 + i * 84, 465, 60, Theme.Ink); }
            var r = room.Rules;
            string mode = r.Mode == MatchMode.Survival ? "Co-op survival" : r.Mode == MatchMode.Challenge ? "Co-op: " + Content.Challenges[r.Challenge].Name : r.Mode == MatchMode.Timed ? "Timed, " + r.TimeFrames / 3600 + " minutes" : r.Stocks + " stocks, " + r.TimeFrames / 3600 + " minutes";
            d.Text(mode, 900, 488, 34, Theme.Cloth, Align.Right);
            d.Text(Content.Stages[r.Stage].Name + (room.CpuFill > 0 ? "   CPUs level " + room.CpuFill : "") + (room.Public ? "   Public" : "   Private"), 900, 440, 26, Theme.Muted, Align.Right, false);
            for (int i = 0; i < 4; i++)
            {
                float x = -697 + i * 465;
                var m = room.Members[i];
                bool me = i == room.YourSlot;
                d.Rect(x, -30, 440, 770, m.Present ? Theme.Panel : Theme.Panel.Fade(0.4f));
                d.Rect(x, 349, 440, 14, r.IsCoop ? Theme.Players[i] : Theme.Team(m.Present ? m.Team : i).Fade(m.Present ? 1 : 0.4f));
                if (!m.Present) { d.Text(room.CpuFill > 0 ? "CPU" : "OPEN SEAT", x, -30, 34, Theme.Muted); continue; }
                d.Text(m.Name + (room.Host == i ? "  (host)" : ""), x - 195, 300, 32, me ? Theme.Yellow : Theme.Cloth, Align.Left);
                var def = Content.Fighters[m.Fighter];
                var f = new Fighter(i) { DefId = m.Fighter, OnPlatform = 0, State = m.Ready ? FState.Taunt : FState.Ground };
                FighterArt.Draw(d, m.Fighter, m.Palette, Pose.For(f, App.Time, out _), x, -190, def.Height * 0.185f, i < 2 ? 1 : -1, App.Time);
                FighterArt.Flag(d, m.Fighter, m.Palette, x - 170, -250, 50);
                d.Text(def.Name, x - 130, -250, 36, Theme.Cloth, Align.Left);
                if (me && !m.Ready) { d.Triangle(x - 190, 30, 60, 34, Theme.Yellow, 90); d.Triangle(x + 190, 30, 60, 34, Theme.Yellow, -90); }
                d.Rect(x, -372, 440, 84, !m.Connected ? Theme.Red.Dark(0.3f) : m.Ready ? Theme.Yellow : Theme.Ink);
                d.Text(!m.Connected ? "RECONNECTING" : m.Ready ? "READY" : "CHOOSING", x, -372, 34, m.Ready && m.Connected ? Theme.Ink : Theme.Cloth);
            }
            bool host = room.Host == room.YourSlot;
            int present = room.Members.Count(m => m.Present);
            Ui.Hint(d, present < 2 && room.CpuFill == 0 ? "Send friends the code above. The match needs two players, or CPUs from the rules menu." : "The match starts when everyone is ready.");
            Ui.Footer(d, App, App.Input.MenuPrompt("accept") + "  Ready", "Left / Right  Fighter", "Up / Down  Team", App.Input.MenuPrompt("alt2") + "  Copy code", host ? App.Input.MenuPrompt("alt") + "  Rules" : "", App.Input.MenuPrompt("back") + "  Leave");
        }
    }
}
