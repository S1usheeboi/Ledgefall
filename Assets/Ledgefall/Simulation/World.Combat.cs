using System;
using System.Collections.Generic;

namespace Ledgefall.Simulation
{
    public sealed partial class World
    {
        private const int MaxCharge = 60, ParryWindow = 4, GrowthScale = 175;

        private struct PendingHit
        {
            public Fighter Attacker, Target;
            public int Damage, Angle, Base, Growth, Direction, X, Y;
            public bool Unblockable, FromProjectile;
        }

        private readonly List<PendingHit> _hits = new List<PendingHit>();

        private bool TryAttack(Fighter f, InputFrame input)
        {
            bool light = Take(f, Buttons.Light), heavy = !light && Take(f, Buttons.Heavy), special = !light && !heavy && Take(f, Buttons.Special);
            if (!light && !heavy && !special) return false;

            int ax = Math.Abs((int)input.X), ay = Math.Abs((int)input.Y);
            bool up = input.Y > 45 && ay >= ax, down = input.Y < -45 && ay >= ax, side = !up && !down && ax > 35;
            MoveSlot slot;
            if (special)
            {
                slot = up ? MoveSlot.UpSpecial : down ? MoveSlot.DownSpecial : side ? MoveSlot.SideSpecial : MoveSlot.NeutralSpecial;
                bool used = slot == MoveSlot.UpSpecial ? f.UpUsed : slot == MoveSlot.SideSpecial ? f.SideUsed : slot == MoveSlot.DownSpecial && f.DownUsed;
                if (!f.Grounded && used && f.Def[slot].OncePerAir) return false;
                if (ax > 35) f.Facing = SimMath.Sign(input.X);
                if (slot == MoveSlot.UpSpecial) f.UpUsed = true;
                else if (slot == MoveSlot.SideSpecial) f.SideUsed = true;
                else if (slot == MoveSlot.DownSpecial) f.DownUsed = true;
            }
            else if (f.Grounded)
            {
                if (side) f.Facing = SimMath.Sign(input.X);
                if (light) slot = up ? MoveSlot.UpLight : down ? MoveSlot.DownLight : side ? MoveSlot.SideLight : MoveSlot.Jab;
                else slot = up ? MoveSlot.UpHeavy : down ? MoveSlot.DownHeavy : MoveSlot.SideHeavy;
            }
            else
            {
                slot = up ? MoveSlot.UpAir : down ? MoveSlot.DownAir
                    : side ? (SimMath.Sign(input.X) == f.Facing ? MoveSlot.ForwardAir : MoveSlot.BackAir)
                    : heavy ? MoveSlot.ForwardAir : MoveSlot.NeutralAir;
            }
            StartMove(f, slot);
            return true;
        }

        private void StartMove(Fighter f, MoveSlot slot)
        {
            f.Move = (int)slot;
            f.Charge = 0;
            f.HitMask = 0;
            f.Set(FState.Attack);
        }

        private void UpdateAttack(Fighter f, InputFrame input)
        {
            var m = f.MoveDef;
            if (m.ChargeFrame > 0 && f.StateFrame == m.ChargeFrame + 1 && f.Charge < MaxCharge && input.Has(Buttons.Heavy))
            {
                f.Charge++;
                f.StateFrame--;
            }

            if (f.Grounded) f.VX = SimMath.Approach(f.VX, 0, m.Motions.Count > 0 ? 6 : 11);
            if (f.StateFrame == m.FirstActive && f.Charge < MaxCharge + 1) Emit(SimEventType.Swing, f, m.Hitboxes.Count > 0 ? m.Hitboxes[0].Damage : 0);

            foreach (var motion in m.Motions)
            {
                if (motion.Frame != f.StateFrame) continue;
                f.VX = motion.VX * f.Facing;
                if (motion.VY > 0) { f.VY = motion.VY; LeaveGround(f); f.FastFalling = false; }
                else if (!f.Grounded) { f.VY = motion.VY; f.FastFalling = false; }
            }

            if (m.TeleportFrame > 0 && f.StateFrame == m.TeleportFrame) Teleport(f, input, m.TeleportDistance);
            if (m.FloatStart > 0 && m.Motions.Count == 0 && f.StateFrame >= m.FloatStart && f.StateFrame <= m.FloatEnd && !f.Grounded) f.VX = f.VY = 0;
            if (m.ProjectileFrame > 0 && f.StateFrame == m.ProjectileFrame) Shoot(f, m);

            if (f.StateFrame < m.Total) return;
            if (f.Grounded) f.Set(FState.Ground);
            else f.Set(m.Helpless ? FState.Helpless : FState.Air);
        }

        private void Teleport(Fighter f, InputFrame input, int distance)
        {
            Emit(SimEventType.Teleport, f);
            int ax = Math.Abs((int)input.X), ay = Math.Abs((int)input.Y);
            int moveX = 0, moveY = distance; // Neutral stick goes straight up.
            if (ax + ay >= 30)
            {
                // Octagonal length keeps diagonals about as long as cardinals without a square root.
                int len = Math.Max(ax, ay) + Math.Min(ax, ay) * 414 / 1000;
                moveX = distance * input.X / len;
                moveY = distance * input.Y / len;
            }
            LeaveGround(f);
            f.VX = f.VY = 0;
            // Travel in small steps so solid ground is never skipped.
            const int steps = 16;
            for (int s = 0; s < steps && !f.Grounded; s++)
            {
                int ox = f.X, oy = f.Y;
                f.X += moveX / steps;
                f.Y += moveY / steps;
                int vy = f.VY;
                f.VY = moveY / steps;
                CollideAir(f, input, ox, oy);
                f.VY = vy;
                if (f.State != FState.Attack) return;
            }
            Emit(SimEventType.Teleport, f);
        }

        private void Shoot(Fighter f, MoveDef m)
        {
            var d = Content.Projectiles[m.ProjectileId];
            for (int n = 0; n < m.ProjectileCount; n++)
            {
                Projectile slot = null;
                foreach (var p in Projectiles) if (!p.Active) { slot = p; break; }
                if (slot == null) return;
                // Pairs of ground waves run both ways; fans of flying shots spread vertically.
                int dir = d.Ground && m.ProjectileCount == 2 && n == 1 ? -f.Facing : f.Facing;
                int spread = d.Ground || m.ProjectileCount == 1 ? 0 : (n - (m.ProjectileCount - 1) / 2) * 75;
                slot.Active = true;
                slot.DefId = m.ProjectileId;
                slot.Owner = f.Slot;
                slot.Team = f.Team;
                slot.X = f.X + dir * d.SpawnX;
                slot.Y = f.Y + d.SpawnY;
                slot.VX = dir * d.SpeedX;
                slot.VY = d.SpeedY + spread;
                slot.Life = d.Life;
                slot.HitMask = 0;
            }
            Emit(SimEventType.Shoot, f);
        }

        private void StepProjectiles()
        {
            foreach (var p in Projectiles)
            {
                if (!p.Active) continue;
                var d = p.Def;
                if (--p.Life <= 0) { p.Active = false; continue; }
                int oldY = p.Y;
                p.VY -= d.Gravity;
                p.X += p.VX;
                p.Y += p.VY;
                if (d.Ground)
                {
                    bool floor = false;
                    for (int i = 0; i < Stage.Platforms.Count && !floor; i++)
                    {
                        int top = PlatformTop(i);
                        if (p.X < PlatformX1(i) || p.X > PlatformX2(i) || oldY < top || p.Y - d.SpawnY > top + 200) continue;
                        p.Y = top + d.SpawnY;
                        p.VY = 0;
                        floor = true;
                    }
                    if (!floor) p.VY -= 14;
                }
                else
                {
                    for (int i = 0; i < Stage.Platforms.Count; i++)
                    {
                        var plat = Stage.Platforms[i];
                        if (plat.Solid && p.X > PlatformX1(i) && p.X < PlatformX2(i) && p.Y < PlatformTop(i) && p.Y > plat.Bottom) p.Active = false;
                    }
                }
                if (p.X < Stage.BlastLeft || p.X > Stage.BlastRight || p.Y < Stage.BlastBottom) p.Active = false;
            }
        }

        private bool CanHit(int team, int attacker, Fighter t) =>
            t.Alive && t.Slot != attacker && (t.Team != team || Config.FriendlyFire && !Config.IsCoop) && !t.Invulnerable && t.State != FState.Respawn;

        /// <summary>Circle against the target's upright body box.</summary>
        public static bool Touches(int cx, int cy, int r, Fighter t)
        {
            int height = t.State == FState.Knockdown ? t.Def.Height * 4 / 10 : t.Def.Height;
            long dx = cx - SimMath.Clamp(cx, t.X - t.Def.HalfWidth, t.X + t.Def.HalfWidth);
            long dy = cy - SimMath.Clamp(cy, t.Y, t.Y + height);
            return dx * dx + dy * dy <= (long)r * r;
        }

        private void ResolveCombat()
        {
            // Collect first, apply after: two attacks landing on the same frame always trade fairly.
            _hits.Clear();
            foreach (var a in Fighters)
            {
                if (!a.Alive || a.State != FState.Attack || a.Hitlag > 0) continue;
                var m = a.MoveDef;
                foreach (var t in Fighters)
                {
                    if (!CanHit(a.Team, a.Slot, t)) continue;
                    foreach (var h in m.Hitboxes)
                    {
                        if (a.StateFrame < h.Start || a.StateFrame > h.End) continue;
                        int bit = 1 << (t.Slot + h.Group * 8);
                        if ((a.HitMask & bit) != 0) continue;
                        int hx = a.X + h.X * a.Facing, hy = a.Y + h.Y;
                        if (!Touches(hx, hy, h.Radius, t)) continue;
                        a.HitMask |= bit;
                        int dir = a.Facing;
                        if (h.X < 0 && h.Angle < 90) dir = -dir;
                        else if (h.X == 0 && t.X != a.X) dir = SimMath.Sign(t.X - a.X);
                        _hits.Add(new PendingHit
                        {
                            Attacker = a, Target = t, Damage = h.Damage * 10 * (100 + 40 * a.Charge / MaxCharge) / 100, Angle = h.Angle,
                            Base = h.Base * (100 + 15 * a.Charge / MaxCharge) / 100, Growth = h.Growth * (100 + 20 * a.Charge / MaxCharge) / 100,
                            Direction = dir, X = (hx + t.X) / 2, Y = (hy + t.Y + t.Def.Height / 2) / 2, Unblockable = m.Unblockable
                        });
                        break;
                    }
                }
            }
            foreach (var p in Projectiles)
            {
                if (!p.Active) continue;
                var d = p.Def;
                foreach (var t in Fighters)
                {
                    if (!CanHit(p.Team, p.Owner, t) || !Touches(p.X, p.Y, d.Radius, t)) continue;
                    _hits.Add(new PendingHit
                    {
                        Attacker = Fighters[p.Owner], Target = t, Damage = d.Damage * 10, Angle = d.Angle, Base = d.Base, Growth = d.Growth,
                        Direction = p.VX != 0 ? SimMath.Sign(p.VX) : t.X >= p.X ? 1 : -1, X = p.X, Y = p.Y, FromProjectile = true
                    });
                    p.Active = false;
                    break;
                }
            }
            foreach (var h in _hits) ApplyHit(h);
        }

        private void ApplyHit(PendingHit h)
        {
            var a = h.Attacker;
            var t = h.Target;
            if (!t.Alive) return;
            int lag = SimMath.Clamp(3 + h.Damage / 28, 3, 13);

            if ((t.State == FState.Shield || t.State == FState.ShieldStun) && !h.Unblockable)
            {
                bool parry = t.State == FState.Shield && t.StateFrame <= ParryWindow;
                if (!h.FromProjectile) a.Hitlag = lag;
                if (parry)
                {
                    t.Hitlag = 2;
                    if (!h.FromProjectile) a.Hitlag = lag + 10;
                    Emit(SimEventType.Parry, t.Slot, a.Slot, h.X, h.Y, h.Damage);
                    return;
                }
                t.Hitlag = lag;
                t.ShieldHp -= h.Damage * 2;
                t.VX = h.Direction * (40 + h.Damage / 2);
                Emit(SimEventType.Block, t.Slot, a.Slot, h.X, h.Y, h.Damage);
                if (t.ShieldHp <= 0) BreakShield(t);
                else t.Set(FState.ShieldStun, 4 + h.Damage / 14);
                return;
            }

            if (t.State == FState.Attack)
            {
                var tm = t.MoveDef;
                if (tm.CounterStart > 0 && t.StateFrame >= tm.CounterStart && t.StateFrame <= tm.CounterEnd && !h.Unblockable && t.Def[MoveSlot.CounterHit] != null)
                {
                    if (!h.FromProjectile) { a.Hitlag = 16; t.Facing = a.X >= t.X ? 1 : -1; }
                    t.Hitlag = 6;
                    StartMove(t, MoveSlot.CounterHit);
                    t.Invuln = 12;
                    Emit(SimEventType.Counter, t.Slot, a.Slot, h.X, h.Y, h.Damage);
                    return;
                }
                if (tm.ArmorStart > 0 && t.StateFrame >= tm.ArmorStart && t.StateFrame <= tm.ArmorEnd && h.Damage < tm.ArmorLimit * 10 && !h.Unblockable)
                {
                    AddDamage(a, t, h.Damage);
                    t.Hitlag = lag / 2 + 1;
                    if (!h.FromProjectile) a.Hitlag = lag;
                    Emit(SimEventType.ArmorHit, t.Slot, a.Slot, h.X, h.Y, h.Damage);
                    return;
                }
            }

            AddDamage(a, t, h.Damage);
            if (t.State == FState.Hitstun && t.ComboHits > 0) { t.ComboHits++; t.ComboDamage += h.Damage; }
            else { t.ComboHits = 1; t.ComboDamage = h.Damage; }

            int speed = LaunchPower(h.Base, h.Growth, t.Damage, t.Def.Weight, Config.LaunchRate);
            t.LaunchSpeed = speed;
            t.LaunchAngle = h.Direction >= 0 ? h.Angle : 180 - h.Angle;
            t.Hitstun = SimMath.Clamp(speed / 13 + 2, 8, 70);
            t.Hitlag = lag;
            if (!h.FromProjectile) a.Hitlag = lag;
            t.TechTimer = 0;
            t.FastFalling = false;
            t.Facing = h.Direction >= 0 ? -1 : 1;
            t.JumpsLeft = Math.Max(t.JumpsLeft, 1);
            t.UpUsed = t.SideUsed = t.DownUsed = t.DodgeUsed = false;
            t.Set(FState.Hitstun);
            Emit(SimEventType.Hit, t.Slot, a.Slot, h.X, h.Y, speed, t.LaunchAngle);
        }

        /// <summary>
        /// Launch speed in milli-units per frame: base + growth x percent, scaled so heavier fighters fly less.
        /// Percent is in tenths and already includes the current hit.
        /// </summary>
        public static int LaunchPower(int kbBase, int growth, int percentTenths, int weight, int launchRate) =>
            (int)((kbBase + (long)growth * percentTenths * GrowthScale / 100000) * 200 / (100 + weight) * launchRate / 100);

        private static void AddDamage(Fighter a, Fighter t, int damage)
        {
            t.Damage = Math.Min(9990, t.Damage + damage);
            a.DamageDealt += damage;
            t.LastHitBy = a.Slot;
            t.LastHitTimer = 360;
        }

        private void Launch(Fighter f, InputFrame input)
        {
            // Directional influence: holding the stick across the launch path bends it by up to 14 degrees.
            int c = SimMath.Cos(f.LaunchAngle), s = SimMath.Sin(f.LaunchAngle);
            int across = (-s * input.X + c * input.Y) / 100;
            int angle = f.LaunchAngle + across * 14 / SimMath.TrigScale;
            f.VX = f.LaunchSpeed * SimMath.Cos(angle) / SimMath.TrigScale;
            f.VY = f.LaunchSpeed * SimMath.Sin(angle) / SimMath.TrigScale;
            f.LaunchSpeed = 0;
            if (f.Grounded)
            {
                if (f.VY < 0) f.VY = -f.VY * 80 / 100; // Spiked into the floor: bounce.
                if (f.VY > 30) LeaveGround(f);
                else f.VY = 0;
            }
        }

        private void BreakShield(Fighter f)
        {
            f.ShieldHp = 0;
            f.VX = 0;
            f.Set(FState.ShieldBreak, 200);
            Emit(SimEventType.ShieldBreak, f);
        }
    }
}
