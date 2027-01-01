using System;

namespace Ledgefall.Simulation
{
    /// <summary>
    /// Computer opponents. Runs inside the simulation with the match's own random numbers, so AI fighters
    /// need no network traffic: every client computes the same decisions.
    /// </summary>
    public sealed partial class World
    {
        private InputFrame DummyInput(Fighter f)
        {
            switch (Config.Dummy)
            {
                case DummyBehavior.Jump: return new InputFrame(0, 0, Frame % 70 < 8 ? Buttons.Jump : Buttons.None);
                case DummyBehavior.Shield: return new InputFrame(0, 0, f.ShieldHp > 250 ? Buttons.Shield : Buttons.None);
                case DummyBehavior.Fight: return AiInput(f);
                default: return OffStage(f) ? Recover(f) : default;
            }
        }

        private InputFrame AiInput(Fighter f)
        {
            if (!f.Alive) return default;
            if (f.State == FState.Hitstun)
            {
                // Bend launches back toward the stage; higher levels tech more often.
                bool tech = f.VY < 0 && Frame % 6 == 0 && Random(12) < f.CpuLevel;
                return new InputFrame(-SimMath.Sign(f.X) * 100, 0, tech ? Buttons.Shield : Buttons.None);
            }
            if (f.State == FState.Ledge)
            {
                if (f.StateFrame < 12 + (9 - f.CpuLevel) * 4) return default;
                return Random(3) == 0 ? new InputFrame(0, 0, Buttons.Jump) : new InputFrame(0, 100, Buttons.None);
            }
            if (OffStage(f)) return Recover(f);

            var target = NearestEnemy(f);
            if (target == null) return new InputFrame(Math.Abs(f.X) > 1500 && !OverGap(f.X) ? -SimMath.Sign(f.X) * 40 : 0, 0, Buttons.None);

            // Hold a decision for a while: this is the AI's reaction time.
            if (--f.AiTimer > 0)
            {
                var held = new InputFrame(f.AiX, f.AiY, (Buttons)f.AiButtons);
                if ((f.AiButtons & (int)(Buttons.Shield | Buttons.Heavy)) == 0) f.AiButtons = 0; // Tap, do not hold.
                return KeepOnStage(f, held);
            }
            Decide(f, target);
            return KeepOnStage(f, new InputFrame(f.AiX, f.AiY, (Buttons)f.AiButtons));
        }

        private void Plan(Fighter f, int frames, int x, int y, Buttons b = Buttons.None)
        {
            f.AiTimer = frames;
            f.AiX = x;
            f.AiY = y;
            f.AiButtons = (int)b;
        }

        private void Decide(Fighter f, Fighter t)
        {
            int level = f.CpuLevel;
            int dx = t.X - f.X, dy = t.Y - f.Y, dist = Math.Abs(dx), dir = dx >= 0 ? 1 : -1;
            int think = 3 + (9 - level) * 3;
            // Swing only from where this fighter's quickest attack can connect; long and short arms differ.
            var poke = f.Def[MoveSlot.Jab].Hitboxes[0];
            int reach = poke.X + poke.Radius + t.Def.HalfWidth * 6 / 10;

            bool threatened = t.State == FState.Attack && t.StateFrame <= t.MoveDef.LastActive && dist < 2600 && Math.Abs(dy) < 2200;
            if (threatened && f.Grounded && Random(12) < level)
            {
                if (Random(4) == 0) Plan(f, 4, 0, 0, Buttons.Shield); // The next plan may roll out of it.
                else Plan(f, 14, 0, 0, Buttons.Shield);
                return;
            }
            if (f.State == FState.Shield)
            {
                if (dist < reach && Random(3) != 0) Plan(f, 4, 0, 0, Buttons.Shield | Buttons.Grab);
                else Plan(f, 4, -dir * 100, 0, Buttons.Shield);
                return;
            }

            bool vulnerable = t.Invuln == 0 && t.State != FState.Respawn;
            bool idles = Random(14) >= level + 5;
            if (!idles && vulnerable && dist < reach && dy > -900 && dy < t.Def.Height + 1100)
            {
                bool finish = t.Damage > 850 - t.Def.Weight || t.State == FState.ShieldBreak;
                bool blocking = t.State == FState.Shield;
                if (f.Grounded)
                {
                    if (blocking && level > 2) Plan(f, think, dir * 30, 0, Buttons.Grab);
                    else if (dy > 1200) Plan(f, think + 4, 0, 100, finish ? Buttons.Heavy : Buttons.Light);
                    else if (finish && Random(3) != 0) Plan(f, think + 6, Random(5) == 0 ? 0 : dir * 100, 0, Buttons.Heavy);
                    else
                    {
                        int r = Random(10);
                        if (r < 3) Plan(f, think, 0, 0, Buttons.Light);
                        else if (r < 6) Plan(f, think, dir * 80, 0, Buttons.Light);
                        else if (r < 7) Plan(f, think, 0, -100, Buttons.Light);
                        else if (r < 8) Plan(f, think, dir * 30, 0, Buttons.Grab);
                        else if (r < 9) Plan(f, think, dir * 100, 0, Buttons.Special);
                        else Plan(f, 6, dir * 60, 0, Buttons.Jump);
                    }
                    if (dir != f.Facing && f.AiX == 0) f.AiX = dir * 30; // Turn around first.
                }
                else
                {
                    if (dy < -1000) Plan(f, think, 0, -100, Buttons.Light);
                    else if (dy > 1000) Plan(f, think, 0, 100, Buttons.Light);
                    else Plan(f, think, Random(3) == 0 ? 0 : dir * 100, 0, Buttons.Light);
                }
                return;
            }

            // Shoot from range, if this fighter's neutral special is a projectile.
            var special = f.Def[MoveSlot.NeutralSpecial];
            if (f.Grounded && special.ProjectileId >= 0 && dist > 3500 && dist < ShotRange(special) && Math.Abs(dy) < 1500 && vulnerable && Random(45) < level)
            {
                if (dir == f.Facing) Plan(f, think + 10, 0, 0, Buttons.Special);
                else Plan(f, 3, dir * 40, 0);
                return;
            }

            if (idles) { Plan(f, think, Random(3) == 0 ? -dir * 70 : 0, 0); return; }
            if (!vulnerable && dist < 3000) { Plan(f, 10, -dir * 90, 0); return; }

            // Close the gap: run, jump up to platforms, drop through them, leap over holes.
            if (dy > 1700 && dist < 3500 && (f.Grounded || f.JumpsLeft > 0 && f.VY < 40)) { Plan(f, 9, dir * 80, 0, Buttons.Jump); return; }
            if (dy < -1500 && f.Grounded && !Stage.Platforms[f.OnPlatform].Solid) { Plan(f, 3, 0, f.Prev.Y < -70 ? 0 : -100); return; }
            if (f.Grounded && OverGap(f.X + dir * 1500) && Math.Abs(t.X) < Math.Abs(f.X + dir * 1500) + 8000) { Plan(f, 14, dir * 100, 0, Buttons.Jump); return; }
            Plan(f, f.Grounded ? 4 : 6, dir * 100, 0, f.Grounded && Random(30) < 2 ? Buttons.Jump : Buttons.None);
        }

        /// <summary>How far a projectile gets before it fades or falls to the height it was thrown from.</summary>
        private static int ShotRange(MoveDef m)
        {
            var p = Content.Projectiles[m.ProjectileId];
            int life = p.Gravity > 0 ? Math.Min(p.Life, 2 * p.SpeedY / p.Gravity + 14) : p.Life;
            return p.SpawnX + p.SpeedX * life + p.Radius;
        }

        private Fighter NearestEnemy(Fighter f)
        {
            Fighter best = null;
            int bestDist = int.MaxValue;
            foreach (var o in Fighters)
            {
                if (!o.Alive || o.Team == f.Team || o.Slot == f.Slot) continue;
                int d = Math.Abs(o.X - f.X) + Math.Abs(o.Y - f.Y);
                if (d < bestDist) { bestDist = d; best = o; }
            }
            return best;
        }

        /// <summary>True when there is no solid ground anywhere below this column.</summary>
        private bool OverGap(int x)
        {
            for (int i = 0; i < Stage.Platforms.Count; i++)
                if (Stage.Platforms[i].Solid && x >= PlatformX1(i) && x <= PlatformX2(i)) return false;
            return true;
        }

        private bool OffStage(Fighter f)
        {
            if (f.Grounded) return false;
            if (!OverGap(f.X)) return false;
            for (int i = 0; i < Stage.Platforms.Count; i++)
                if (f.X >= PlatformX1(i) && f.X <= PlatformX2(i) && f.Y >= PlatformTop(i) && f.Y > 0) return false;
            return true;
        }

        private InputFrame KeepOnStage(Fighter f, InputFrame i)
        {
            if (f.Grounded && i.X != 0 && f.State == FState.Ground && !i.Has(Buttons.Jump) && OverGap(f.X + SimMath.Sign(i.X) * 700)
                && Stage.Platforms[f.OnPlatform].Solid) i.X = 0;
            return i;
        }

        private InputFrame Recover(Fighter f)
        {
            // Aim for the closest solid edge.
            int goal = 0, best = int.MaxValue;
            for (int i = 0; i < Stage.Platforms.Count; i++)
            {
                if (!Stage.Platforms[i].Solid) continue;
                int near = SimMath.Clamp(f.X, PlatformX1(i) + 500, PlatformX2(i) - 500);
                if (Math.Abs(near - f.X) < best) { best = Math.Abs(near - f.X); goal = near; }
            }
            int dir = goal >= f.X ? 1 : -1;
            bool tap = Frame % 2 == 0;
            int hands = f.Y + f.Def.Height * 9 / 10;
            if (f.State != FState.Air || !tap) return new InputFrame(dir * 100, f.State == FState.Attack ? 60 : 0, Buttons.None);
            if (hands < 900 && f.VY < 0 && f.JumpsLeft > 0) return new InputFrame(dir * 100, 0, Buttons.Jump);
            if (hands < -400 && f.VY < 0 && !f.UpUsed) return new InputFrame(dir * 60, 100, Buttons.Special);
            if (best > 6000 && f.VY < 0 && !f.SideUsed && f.CpuLevel > 3) return new InputFrame(dir * 100, 0, Buttons.Special);
            return new InputFrame(dir * 100, 0, Buttons.None);
        }
    }
}
