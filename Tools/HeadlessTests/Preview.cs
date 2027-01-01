using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Ledgefall.Client;
using Ledgefall.Simulation;
using Ledgefall.Tests;

/// <summary>Plays through the real screens and writes their draw lists for Tools/render_preview.py.</summary>
internal static class Preview
{
    private static string _folder = "";
    /// <summary>Pixels per virtual pixel for meshes. Must match SS * scale in render_preview.py.</summary>
    public static float Scale = 2;

    public static void Dump(DrawList d, string name)
    {
        var sb = new StringBuilder();
        string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        int mesh = 0;
        foreach (var c in d.Commands)
        {
            if (c.Shape == Shape.Mesh)
            {
                string file = name + "-" + mesh++ + ".rgba";
                sb.Append("Mesh\t" + string.Join("\t", Raster.Write(d, c, Path.Combine(_folder, file), Scale)) + "\t" + file + "\n");
                continue;
            }
            sb.Append(string.Join("\t", c.Shape, F(c.X), F(c.Y), F(c.W), F(c.H), F(c.Rotation), F(c.Color.R), F(c.Color.G), F(c.Color.B), F(c.Color.A), c.Align, c.Bold ? 1 : 0, c.Text ?? "")).Append('\n');
        }
        File.WriteAllText(Path.Combine(_folder, name + ".tsv"), sb.ToString());
    }

    private static MatchSetup Setup(MatchMode mode, int stage, int players, int cpus, params int[] fighters)
    {
        var s = new MatchSetup { Stage = stage, Cpus = cpus, CpuLevel = 9, Kind = mode == MatchMode.Survival || mode == MatchMode.Challenge ? SetupKind.Coop : SetupKind.Versus };
        s.Rules.Mode = mode;
        for (int i = 0; i < players; i++) s.Seats[i] = new Seat { Device = 10 + i, Fighter = fighters[i], Team = i };
        return s;
    }

    /// <summary>Lets the AI play every seat, so previews show real fights.</summary>
    private static MatchScreen Watch(AppDriver a, MatchSetup s)
    {
        var m = new MatchScreen(s);
        a.App.Push(m);
        foreach (var f in m.World.Fighters) if (f.Active) { f.Cpu = true; f.CpuLevel = 9; }
        return m;
    }

    public static void Run(string folder)
    {
        _folder = folder;
        Directory.CreateDirectory(folder);
        using (var a = new AppDriver(4))
        {
            a.Run(60); Dump(a.Draw(), "01-title");
            a.Tap(10, Code.PadSouth); a.Run(30); Dump(a.Draw(), "02-play");
            a.Tap(10, Code.PadSouth); a.Run(30); Dump(a.Draw(), "03-rules");
            a.Tap(10, Code.PadSouth); a.Run(20);
            for (int p = 0; p < 3; p++) { a.Tap(10 + p, Code.PadSouth); for (int k = 0; k < p + 1; k++) a.Tap(10 + p, Code.PadRight); }
            a.Tap(11, Code.PadSouth); a.Run(20); Dump(a.Draw(), "04-fighters");
            a.Tap(10, Code.PadSouth); a.Tap(12, Code.PadSouth); a.Tap(10, Code.PadSouth); a.Run(20); Dump(a.Draw(), "05-stages");
        }
        using (var a = new AppDriver(4)) { a.App.Push(new ControlsScreen(DeviceKind.Pad)); a.Run(20); Dump(a.Draw(), "06-controls"); }
        using (var a = new AppDriver(4))
        {
            // One posed line-up per fighter at each moment of an attack.
            for (int stage = 0; stage < 4; stage++)
            {
                var m = Watch(a, Setup(MatchMode.Stock, stage, 4, 0, stage + 1, 6 + stage, 10 + stage, 12 + stage));
                int best = 0, shot = 0;
                for (int t = 0; t < 2600 && shot < 2; t++)
                {
                    a.Run(1);
                    bool hit = m.World.Events.Any(e => e.Type == SimEventType.Hit && e.Power > 300);
                    if (hit && t > 400 + best) { a.Run(3); Dump(a.Draw(), $"1{stage}-fight{shot++}"); best = t + 300; }
                }
                a.App.Pop();
            }
            var c = Watch(a, Setup(MatchMode.Challenge, 0, 2, 0, 0, 3));
            c.World.Config.Challenge = 0;
            a.Run(700); Dump(a.Draw(), "20-coop");
            a.App.Pop();
            var boss = Setup(MatchMode.Challenge, 3, 2, 0, 1, 5); boss.Rules.Challenge = 4;
            Watch(a, boss); a.Run(620); Dump(a.Draw(), "21-warden");
            a.App.Pop();
            var tut = new MatchSetup { Kind = SetupKind.Tutorial, Cpus = 1, Stage = 4 }; tut.Seats[0] = new Seat { Device = 10, Fighter = 2 };
            a.App.Push(new MatchScreen(tut)); a.Run(220); Dump(a.Draw(), "22-tutorial");
            a.App.Pop();
            var r = Watch(a, Setup(MatchMode.Stock, 0, 3, 0, 4, 1, 2)); foreach (var f in r.World.Fighters) f.Stocks = 1;
            for (int t = 0; t < 30000 && a.App.Top is MatchScreen; t++) a.Run(1);
            a.Run(30); Dump(a.Draw(), "23-results");
        }
        using (var a = new AppDriver(1))
        {
            a.App.Save.Points = 540;
            a.App.Push(new HubScreen()); a.Run(40); Dump(a.Draw(), "07-hub");
            a.Tap(10, Code.PadRight); a.Run(80); Dump(a.Draw(), "08-hub-move");
        }
        // Pose sheets: every fighter idle, running, striking and hurt.
        for (int page = 0; page * 5 < Content.Fighters.Count; page++)
        {
            var d = new DrawList();
            d.Rect(0, 0, 1960, 1120, Theme.Panel);
            for (int i = page * 5; i < Math.Min(Content.Fighters.Count, page * 5 + 5); i++)
            {
                var poses = new (FState, MoveSlot, int)[] { (FState.Ground, 0, 0), (FState.Ground, 0, 1), (FState.Air, 0, 0), (FState.Attack, MoveSlot.SideHeavy, 0), (FState.Attack, MoveSlot.SideHeavy, 1), (FState.Attack, MoveSlot.UpLight, 1), (FState.Attack, MoveSlot.NeutralSpecial, 1), (FState.Hitstun, 0, 0), (FState.Shield, 0, 0) };
                float scale = Content.Fighters[i].Id == "warden" ? 0.05f : 0.085f, y = 360 - (i - page * 5) * 212;
                for (int k = 0; k < poses.Length; k++)
                {
                    var f = new Fighter(0) { DefId = i, State = poses[k].Item1, Move = (int)poses[k].Item2, OnPlatform = poses[k].Item1 == FState.Air ? -1 : 0, VY = 100, Hitstun = 10 };
                    if (f.State == FState.Ground && poses[k].Item3 == 1) { f.VX = f.Def.RunSpeed; f.X = 700; }
                    if (f.State == FState.Attack) f.StateFrame = poses[k].Item3 == 0 ? f.MoveDef.FirstActive - 1 : f.MoveDef.FirstActive + 1;
                    float x = -850 + k * 212;
                    d.Ellipse(x, y, 120, 18, Theme.Ink.Fade(0.4f));
                    FighterArt.Draw(d, i, 0, Pose.For(f, 1, out _), x, y, f.Def.Height * scale, 1, 1, turn: f.State == FState.Attack ? 14 : 36);
                }
                d.Text(Content.Fighters[i].Name, -945, y - 22, 22, Theme.Cloth, Align.Left);
            }
            d.Build();
            Dump(d, "3" + page + "-poses");
        }
    }

    /// <summary>A few seconds of fighting as consecutive frames, for a video.</summary>
    public static void Film(string folder, int seconds, int stage, uint seed)
    {
        _folder = folder;
        Directory.CreateDirectory(folder);
        Scale = 1;
        using var a = new AppDriver(4);
        var s = Setup(MatchMode.Stock, stage, 4, 0, 0, 1, 2, 4);
        Watch(a, s);
        a.Run(100);
        for (int i = 0; i < seconds * 30; i++) { a.Run(2); Dump(a.Draw(), i.ToString("0000")); }
    }
}
