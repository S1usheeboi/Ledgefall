using System;

namespace Ledgefall.Simulation
{
    public sealed partial class World
    {
        private const int RespawnDelay = 60, WaveDelay = 120;

        private void CheckBlastZones()
        {
            foreach (var f in Fighters)
            {
                if (!f.Alive || f.State == FState.Respawn) continue;
                bool outTop = f.Y > Stage.BlastTop && f.State == FState.Hitstun; // Jumping high is never fatal.
                if (f.X < Stage.BlastLeft || f.X > Stage.BlastRight || f.Y < Stage.BlastBottom || outTop) Knockout(f);
            }
        }

        private void Knockout(Fighter f)
        {
            int x = SimMath.Clamp(f.X, Stage.BlastLeft, Stage.BlastRight), y = SimMath.Clamp(f.Y, Stage.BlastBottom, Stage.BlastTop);
            int by = f.LastHitBy;
            Emit(SimEventType.Ko, f.Slot, by, x, y);
            f.Falls++;
            if (by >= 0 && Fighters[by].Active && Fighters[by].Team != f.Team) Fighters[by].Kos++;
            if (Config.IsCoop && f.Slot >= MatchConfig.PlayerSlots) Score += Content.Fighters[f.DefId].Weight;

            f.VX = f.VY = f.Hitlag = f.Hitstun = f.LaunchSpeed = f.Invuln = 0;
            f.LastHitBy = -1;
            f.LastHitTimer = f.ComboHits = f.ComboDamage = 0;
            f.OnPlatform = -1;
            bool endless = Config.Mode == MatchMode.Training || Config.Mode == MatchMode.Timed && !SuddenDeath;
            if (!endless) f.Stocks--;
            if (endless || f.Stocks > 0)
            {
                f.RespawnTimer = RespawnDelay;
                f.Set(FState.Dead);
            }
            else f.Set(FState.Out);
        }

        private void Respawn(Fighter f)
        {
            f.X = f.Slot < MatchConfig.PlayerSlots ? Stage.SpawnX[f.Slot] / 2 : 0;
            f.Y = 6500;
            f.VX = f.VY = 0;
            f.Damage = SuddenDeath ? 1500 : 0;
            f.ShieldHp = Fighter.MaxShield;
            f.Facing = f.X > 0 ? -1 : 1;
            f.LedgeGrabs = 0;
            f.BufferTimer = f.BufferButtons = 0;
            f.RefreshAirOptions();
            f.Set(FState.Respawn);
            Emit(SimEventType.Respawn, f);
        }

        private void StepRules()
        {
            switch (Config.Mode)
            {
                case MatchMode.Training: return;
                case MatchMode.Stock:
                    if (TimeLeft > 0) TimeLeft--;
                    if (CheckLastTeam()) return;
                    if (TimeLeft == 0) FinishByScore(f => f.Stocks * 100000 - f.Damage);
                    return;
                case MatchMode.Timed:
                    if (SuddenDeath) { CheckLastTeam(); return; }
                    if (TimeLeft > 0) TimeLeft--;
                    if (TimeLeft == 0) FinishByScore(f => (f.Kos - f.Falls) * 100000);
                    return;
                default:
                    if (Config.Mode == MatchMode.Challenge && TimeLeft > 0) TimeLeft--;
                    StepWaves();
                    return;
            }
        }

        private bool CheckLastTeam()
        {
            int team = -1, teams = 0;
            foreach (var f in Fighters)
            {
                if (!f.Active || f.State == FState.Out || f.Team == team) continue;
                team = f.Team;
                teams++;
            }
            if (teams > 1) return false;
            Finish(teams == 1 ? team : -1);
            return true;
        }

        /// <summary>Best team total wins. A tie sends the tied teams to sudden death.</summary>
        private void FinishByScore(Func<Fighter, int> value)
        {
            var totals = new long[MatchConfig.EnemyTeam + 1];
            var present = new bool[totals.Length];
            foreach (var f in Fighters)
            {
                if (!f.Active || f.State == FState.Out && Config.Mode == MatchMode.Stock) continue;
                totals[f.Team] += value(f);
                present[f.Team] = true;
            }
            long best = long.MinValue;
            int winner = -1, count = 0;
            for (int t = 0; t < totals.Length; t++)
            {
                if (!present[t]) continue;
                if (totals[t] > best) { best = totals[t]; winner = t; count = 1; }
                else if (totals[t] == best) count++;
            }
            if (count <= 1) { Finish(winner); return; }

            SuddenDeath = true;
            Emit(SimEventType.SuddenDeath, -1);
            foreach (var p in Projectiles) p.Active = false;
            foreach (var f in Fighters)
            {
                if (!f.Active) continue;
                if (totals[f.Team] != best || !present[f.Team]) { f.Stocks = 0; f.Set(FState.Out); continue; }
                f.Stocks = 1;
                f.Hitlag = f.LaunchSpeed = 0;
                f.OnPlatform = -1;
                Respawn(f);
            }
            TimeLeft = -1; // Untimed from here.
        }

        private void Finish(int winner)
        {
            WinnerTeam = winner;
            Phase = Phase.Finished;
            PhaseFrame = 0;
        }

        private void StepWaves()
        {
            bool playersLeft = false, enemiesLeft = false;
            foreach (var f in Fighters)
            {
                if (!f.Active || f.State == FState.Out) continue;
                if (f.Slot < MatchConfig.PlayerSlots) playersLeft = true;
                else enemiesLeft = true;
            }
            if (!playersLeft || Config.Mode == MatchMode.Challenge && TimeLeft == 0) { Finish(MatchConfig.EnemyTeam); return; }
            if (enemiesLeft) return;

            if (WaveTimer == 0)
            {
                if (Wave > 0)
                {
                    Emit(SimEventType.WaveClear, -1, -1, 0, 0, Wave);
                    if (Config.Mode == MatchMode.Challenge && Wave >= Content.Challenges[Config.Challenge].Waves.Length) { Finish(0); return; }
                    foreach (var f in Fighters) // A short breather: clear a quarter of everyone's damage.
                        if (f.Active && f.Slot < MatchConfig.PlayerSlots) f.Damage = f.Damage * 3 / 4;
                }
                WaveTimer = WaveDelay;
                return;
            }
            if (--WaveTimer > 0) return;
            Wave++;
            SpawnWave();
            Emit(SimEventType.WaveStart, -1, -1, 0, 0, Wave);
        }

        private void SpawnWave()
        {
            int players = 0;
            for (int i = 0; i < MatchConfig.PlayerSlots; i++) if (Fighters[i].Active) players++;

            if (Config.Mode == MatchMode.Challenge)
            {
                var ids = Content.Challenges[Config.Challenge].Waves[Wave - 1];
                int level = SimMath.Clamp(3 + players + Wave, 3, 8);
                for (int i = 0; i < ids.Length && i < 4; i++) SpawnEnemy(i, Content.FighterIndex(ids[i]), level);
                return;
            }

            int drone = Content.FighterIndex("drone"), brute = Content.FighterIndex("brute"), warden = Content.FighterIndex("warden");
            int lvl = SimMath.Clamp(1 + Wave / 2 + players / 2, 1, 9);
            if (Wave % 5 == 0)
            {
                SpawnEnemy(0, warden, lvl);
                for (int i = 1; i < Math.Min(4, Wave / 5); i++) SpawnEnemy(i, drone, lvl);
                return;
            }
            int count = SimMath.Clamp(1 + players / 2 + Wave / 3, 1, 4);
            for (int i = 0; i < count; i++)
            {
                int roll = Random(100);
                int def = roll < 25 + Wave * 3 && Wave > 1 ? (roll % 3 == 0 && Wave > 3 ? Random(Content.PlayableCount) : brute) : drone;
                SpawnEnemy(i, def, lvl);
            }
        }

        private void SpawnEnemy(int index, int def, int level)
        {
            int slot = MatchConfig.PlayerSlots + index;
            var f = Fighters[slot] = new Fighter(slot)
            {
                Active = true, Cpu = true, DefId = def, Team = MatchConfig.EnemyTeam, CpuLevel = level, Stocks = 1, Palette = 3
            };
            f.X = Stage.SpawnX[index];
            f.Y = 8000 + index * 900;
            f.Facing = f.X > 0 ? -1 : 1;
            f.RefreshAirOptions();
            f.Set(FState.Air);
            f.Invuln = 45;
        }

        /// <summary>Puts every fighter back on their mark. Used by the training menu.</summary>
        public void ResetTraining()
        {
            foreach (var p in Projectiles) p.Active = false;
            for (int i = 0; i < MatchConfig.PlayerSlots; i++)
            {
                var old = Fighters[i];
                if (!old.Active) continue;
                var f = Fighters[i] = new Fighter(i) { Active = true, Cpu = old.Cpu, DefId = old.DefId, Team = old.Team, CpuLevel = old.CpuLevel, Palette = old.Palette, Stocks = 1 };
                f.X = i == 0 ? -2000 : 2000;
                f.Facing = i == 0 ? 1 : -1;
                f.OnPlatform = FindFloor(f.X, 0);
                f.RefreshAirOptions();
            }
        }
    }
}
