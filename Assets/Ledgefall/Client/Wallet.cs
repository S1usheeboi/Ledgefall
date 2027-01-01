using System;
using System.Linq;
using Ledgefall.Simulation;

namespace Ledgefall.Client
{
    /// <summary>
    /// Points earned by winning and the fighters bought with them. Everything stays on this PC: points cannot be bought,
    /// traded or ranked, and no fighter is stronger for costing more, so editing the save file cheats nobody else.
    /// </summary>
    public static class Wallet
    {
        public const int Most = 999999, OnlineWin = 150, FriendlyWin = 40, ChallengeClear = 120, FirstClear = 180, PerWave = 12;

        public static bool Owns(SaveData save, int fighter) => Content.Fighters[fighter].Price == 0 || save.Owned.Contains(Content.Fighters[fighter].Id);

        /// <summary>The next fighter this player may pick, going one way around the roster.</summary>
        public static int NextOwned(SaveData save, int fighter, int by)
        {
            int n = Content.PlayableCount;
            for (int i = 0; i < n; i++) { fighter = (fighter + by + n) % n; if (Owns(save, fighter)) break; }
            return fighter;
        }

        public static bool Buy(SaveData save, int fighter)
        {
            var f = Content.Fighters[fighter];
            if (Owns(save, fighter) || !f.Playable || save.Points < f.Price) return false;
            save.Points -= f.Price;
            save.Owned.Add(f.Id);
            return true;
        }

        /// <summary>Points for a finished match. Winning is the only way to earn.</summary>
        /// <param name="mySlot">The player's seat online, or -1 for a local match, where everyone at this PC shares the points.</param>
        /// <param name="firstClear">True when this challenge had not been cleared before.</param>
        public static int Reward(World w, int mySlot, bool firstClear)
        {
            var c = w.Config;
            if (w.Phase != Phase.Finished || c.Mode == MatchMode.Training) return 0;
            if (c.Mode == MatchMode.Survival) return Math.Max(0, w.Wave - 1) * PerWave;
            if (w.WinnerTeam < 0) return 0;
            if (c.Mode == MatchMode.Challenge) return w.WinnerTeam != 0 ? 0 : ChallengeClear + (firstClear ? FirstClear : 0);
            var players = w.Fighters.Take(MatchConfig.PlayerSlots).Where(f => f.Active).ToList();
            if (!players.Any(f => !f.Cpu && f.Team == w.WinnerTeam && (mySlot < 0 || f.Slot == mySlot))) return 0;
            var beaten = players.Where(f => f.Team != w.WinnerTeam).ToList();
            if (beaten.Count == 0) return 0;
            if (beaten.Any(f => f.Cpu)) return 50 + 15 * beaten.Where(f => f.Cpu).Max(f => f.CpuLevel) + 10 * (beaten.Count - 1);
            return mySlot >= 0 ? OnlineWin : FriendlyWin;
        }

        public static void Add(SaveData save, int points) => save.Points = Math.Max(0, Math.Min(Most, save.Points + points));
    }
}
