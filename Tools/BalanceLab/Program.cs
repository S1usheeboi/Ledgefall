using System;
using System.Linq;
using Ledgefall.Simulation;

// Plays AI-vs-AI matches for every fighter pairing and prints win rates. Usage: dotnet run -c Release [matches] [level]
int matches = args.Length > 0 ? int.Parse(args[0]) : 6, level = args.Length > 1 ? int.Parse(args[1]) : 7;
int n = Content.PlayableCount;
var wins = new int[n]; var played = new int[n]; long frames = 0, koPercent = 0; int kos = 0, credited = 0, unfinished = 0, total = 0;
var timer = System.Diagnostics.Stopwatch.StartNew();
for (int a = 0; a < n; a++)
for (int b = 0; b < n; b++)
{
    if (a == b) continue;
    for (int m = 0; m < matches; m++)
    {
        var c = new MatchConfig { Stage = m % 4, Seed = (uint)(1 + a * 1000 + b * 100 + m) };
        c.Slots[0] = new SlotConfig { Active = true, Cpu = true, Fighter = a, Team = 0, CpuLevel = level };
        c.Slots[1] = new SlotConfig { Active = true, Cpu = true, Fighter = b, Team = 1, CpuLevel = level };
        var w = new World(c);
        var last = new int[8];
        while (w.Phase != Phase.Finished && w.Frame < 60 * 60 * 9)
        {
            foreach (var f in w.Fighters) if (f.Active && f.Damage > 0) last[f.Slot] = f.Damage;
            w.Step(null);
            foreach (var e in w.Events) if (e.Type == SimEventType.Ko) { kos++; koPercent += last[e.Slot] / 10; if (e.Other >= 0) credited++; }
        }
        total++; frames += w.Frame; played[a]++; played[b]++;
        if (w.WinnerTeam == 0) wins[a]++; else if (w.WinnerTeam == 1) wins[b]++; else unfinished++;
    }
}
for (int i = 0; i < n; i++) Console.WriteLine($"{Content.Fighters[i].Name,-8} {100.0 * wins[i] / played[i],5:0.0}%  ({played[i]} matches)");
Console.WriteLine($"average match {frames / total / 60}s, average KO at {koPercent / Math.Max(1, kos)}%, {100 * credited / Math.Max(1, kos)}% of KOs credited, {unfinished} undecided of {total}");
Console.WriteLine($"{frames / timer.Elapsed.TotalSeconds:0} frames simulated per second");
