using System;

namespace Ledgefall.Simulation
{
    public sealed partial class World
    {
        private const int BufferFrames = 6, ShortHopSpeed = 215, LedgeHangFrames = 300, TechWindow = 18;

        public int PlatformTop(int i) => Stage.Platforms[i].Top + Stage.Platforms[i].OffsetY(Frame);
        public int PlatformX1(int i) => Stage.Platforms[i].X1 + Stage.Platforms[i].OffsetX(Frame);
        public int PlatformX2(int i) => Stage.Platforms[i].X2 + Stage.Platforms[i].OffsetX(Frame);

        private int FindFloor(int x, int y)
        {
            for (int i = 0; i < Stage.Platforms.Count; i++)
                if (x >= PlatformX1(i) && x <= PlatformX2(i) && Math.Abs(y - PlatformTop(i)) < 50) return i;
            return -1;
        }

        private void CarryPlatforms()
        {
            foreach (var f in Fighters)
            {
                if (!f.Active || !f.Grounded) continue;
                var p = Stage.Platforms[f.OnPlatform];
                f.X += p.OffsetX(Frame) - p.OffsetX(Frame - 1);
                f.Y = PlatformTop(f.OnPlatform);
            }
        }

        private void StepFighter(Fighter f, InputFrame input)
        {
            if (f.State == FState.Out) return;
            var pressed = input.Buttons & ~f.Prev.Buttons;
            if (pressed != 0)
            {
                f.BufferButtons = (int)pressed;
                f.BufferTimer = BufferFrames;
            }
            else if (f.BufferTimer > 0 && --f.BufferTimer == 0) f.BufferButtons = 0;

            if (f.LastHitTimer > 0 && --f.LastHitTimer == 0) f.LastHitBy = -1;

            if (f.State == FState.Dead)
            {
                if (--f.RespawnTimer <= 0) Respawn(f);
                f.Prev = input;
                return;
            }

            if (f.State == FState.Hitstun && (pressed & Buttons.Shield) != 0 && f.TechTimer == 0) f.TechTimer = TechWindow;

            if (f.Hitlag > 0)
            {
                if (--f.Hitlag == 0 && f.LaunchSpeed > 0) Launch(f, input);
                f.Prev = input;
                return;
            }

            if (f.Invuln > 0) f.Invuln--;
            if (f.LedgeCooldown > 0) f.LedgeCooldown--;
            if (f.DropThrough > 0) f.DropThrough--;
            if (f.TechTimer > 0) f.TechTimer--;
            if (f.State != FState.Shield && f.State != FState.ShieldStun && f.ShieldHp < Fighter.MaxShield) f.ShieldHp = Math.Min(Fighter.MaxShield, f.ShieldHp + 2);

            f.StateFrame++;
            UpdateState(f, input);
            if (f.State != FState.Ledge && f.State != FState.LedgeClimb && f.State != FState.Respawn) Integrate(f, input);
            f.Prev = input;
        }

        private static bool Take(Fighter f, Buttons b)
        {
            if (f.BufferTimer <= 0 || (f.BufferButtons & (int)b) == 0) return false;
            f.BufferButtons = 0;
            f.BufferTimer = 0;
            return true;
        }

        private static bool FlickedDown(Fighter f, InputFrame i) => i.Y < -70 && f.Prev.Y >= -70 && -i.Y >= Math.Abs((int)i.X);
        private static bool FlickedSide(Fighter f, InputFrame i) => Math.Abs((int)i.X) > 70 && Math.Abs((int)f.Prev.X) <= 70;

        private void UpdateState(Fighter f, InputFrame input)
        {
            var d = f.Def;
            switch (f.State)
            {
                case FState.Ground: UpdateGround(f, input); break;

                case FState.JumpSquat:
                    if (f.StateFrame >= 4)
                    {
                        // Releasing the button before take-off gives a short hop.
                        f.VY = input.Has(Buttons.Jump) ? d.JumpSpeed : ShortHopSpeed;
                        f.VX = input.X * d.AirSpeed / 100;
                        LeaveGround(f);
                        f.Set(FState.Air);
                        Emit(SimEventType.Jump, f);
                    }
                    break;

                case FState.Air: UpdateAir(f, input); break;

                case FState.Attack: UpdateAttack(f, input); break;

                case FState.Hitstun:
                    if (--f.Hitstun <= 0)
                    {
                        f.Set(f.Grounded ? FState.Ground : FState.Air);
                        f.ComboHits = f.ComboDamage = 0;
                    }
                    break;

                case FState.Shield:
                    f.VX = SimMath.Approach(f.VX, 0, 14);
                    f.ShieldHp -= 3;
                    if (f.ShieldHp <= 0) { BreakShield(f); break; }
                    if (FlickedSide(f, input)) { f.Facing = -SimMath.Sign(input.X); f.VX = SimMath.Sign(input.X) * 210; f.Set(FState.Roll, 28); Emit(SimEventType.Dodge, f); break; }
                    if (FlickedDown(f, input)) { f.VX = 0; f.Set(FState.SpotDodge, 24); Emit(SimEventType.Dodge, f); break; }
                    if (Take(f, Buttons.Jump)) { f.Set(FState.JumpSquat); break; }
                    if (Take(f, Buttons.Grab | Buttons.Light)) { StartMove(f, MoveSlot.Grab); break; }
                    if (!input.Has(Buttons.Shield) && f.StateFrame > 5) f.Set(FState.Landing, 5);
                    break;

                case FState.ShieldStun:
                    f.VX = SimMath.Approach(f.VX, 0, 8);
                    if (f.StateFrame >= f.StateLength)
                    {
                        f.Set(FState.Shield);
                        f.StateFrame = 10; // Too late to count as a fresh, parrying shield.
                    }
                    break;

                case FState.ShieldBreak:
                    f.VX = SimMath.Approach(f.VX, 0, 14);
                    if (input.Buttons != f.Prev.Buttons) f.StateFrame += 2; // Mash to recover sooner.
                    if (f.StateFrame >= f.StateLength) { f.ShieldHp = Fighter.MaxShield / 2; f.Set(FState.Ground); }
                    break;

                case FState.Roll:
                    if (f.StateFrame == 3) f.Invuln = 14;
                    if (f.StateFrame > 18) f.VX = SimMath.Approach(f.VX, 0, 25);
                    if (f.StateFrame >= f.StateLength) f.Set(FState.Ground);
                    break;

                case FState.SpotDodge:
                    if (f.StateFrame == 2) f.Invuln = 15;
                    f.VX = 0;
                    if (f.StateFrame >= f.StateLength) f.Set(FState.Ground);
                    break;

                case FState.AirDodge:
                    if (f.StateFrame == 2) f.Invuln = 20;
                    if (f.StateFrame > 12) { f.VX = f.VX * 90 / 100; f.VY = f.VY * 90 / 100; }
                    if (f.Grounded) f.Set(FState.Landing, 12);
                    else if (f.StateFrame >= f.StateLength) f.Set(FState.Air);
                    break;

                case FState.Ledge: UpdateLedge(f, input); break;

                case FState.LedgeClimb:
                {
                    int edge = LedgeX(f.LedgePlatform, f.LedgeSide), top = PlatformTop(f.LedgePlatform);
                    int t = f.StateFrame;
                    f.Y = t < 12 ? f.Y + (top - f.Y) * t / 12 : top;
                    if (t >= 10) f.X = SimMath.Approach(f.X, edge - f.LedgeSide * 900, 140);
                    if (t >= f.StateLength)
                    {
                        f.Y = top;
                        f.X = edge - f.LedgeSide * 900;
                        f.OnPlatform = f.LedgePlatform;
                        f.RefreshAirOptions();
                        f.Set(FState.Ground);
                    }
                    break;
                }

                case FState.Helpless:
                    if (f.Grounded) f.Set(FState.Landing, 18);
                    break;

                case FState.Landing:
                    f.VX = SimMath.Approach(f.VX, 0, 14);
                    if (f.StateFrame >= f.StateLength) f.Set(FState.Ground);
                    break;

                case FState.Knockdown:
                    f.VX = SimMath.Approach(f.VX, 0, 10);
                    if (f.StateFrame >= 24 && (input.Buttons != 0 || Math.Abs((int)input.X) > 60 || input.Y > 60 || f.StateFrame >= 70))
                    {
                        f.BufferTimer = 0;
                        f.Invuln = 18;
                        if (Math.Abs((int)input.X) > 60) { f.VX = SimMath.Sign(input.X) * 190; f.Set(FState.Roll, 28); }
                        else f.Set(FState.GetUp, 20);
                    }
                    break;

                case FState.GetUp:
                    f.VX = SimMath.Approach(f.VX, 0, 14);
                    if (f.StateFrame >= f.StateLength) f.Set(FState.Ground);
                    break;

                case FState.Respawn:
                    if (f.StateFrame > 25 && (f.StateFrame > 180 || input.Buttons != 0 || Math.Abs((int)input.X) > 50 || input.Y < -50))
                    {
                        f.Invuln = 120;
                        f.Set(FState.Air);
                        f.RefreshAirOptions();
                    }
                    break;

                case FState.Taunt:
                    f.VX = SimMath.Approach(f.VX, 0, 14);
                    if (f.StateFrame >= f.StateLength || f.BufferTimer > 0) f.Set(FState.Ground);
                    break;
            }
        }

        private void UpdateGround(Fighter f, InputFrame input)
        {
            var d = f.Def;
            if (!f.Grounded) { f.Set(FState.Air); return; }
            if (Math.Abs((int)input.X) > 20) f.Facing = SimMath.Sign(input.X);

            if (Take(f, Buttons.Jump)) { f.Set(FState.JumpSquat); return; }
            if (Take(f, Buttons.Grab)) { StartMove(f, MoveSlot.Grab); return; }
            if (TryAttack(f, input)) return;
            if (input.Has(Buttons.Shield)) { f.Set(FState.Shield); return; }
            if (Take(f, Buttons.Taunt)) { f.Set(FState.Taunt, 60); return; }

            if (FlickedDown(f, input) && !Stage.Platforms[f.OnPlatform].Solid)
            {
                f.DropThrough = 10;
                f.VY = -60;
                LeaveGround(f);
                f.Set(FState.Air);
                return;
            }

            bool crouch = input.Y < -50 && -input.Y > Math.Abs((int)input.X); // A stick held slightly low still runs.
            int target = crouch || Math.Abs((int)input.X) <= 20 ? 0 : input.X * d.RunSpeed / 100;
            f.VX = SimMath.Approach(f.VX, target, target == 0 ? 12 : d.GroundAccel);
        }

        private void UpdateAir(Fighter f, InputFrame input)
        {
            if (f.Grounded) { f.Set(FState.Ground); return; }
            if (TryAttack(f, input)) return;
            if (Take(f, Buttons.Jump) && f.JumpsLeft > 0)
            {
                f.JumpsLeft--;
                f.FastFalling = false;
                f.VY = f.Def.DoubleJumpSpeed;
                f.VX = input.X * f.Def.AirSpeed / 100;
                Emit(SimEventType.DoubleJump, f);
                return;
            }
            if (Take(f, Buttons.Shield | Buttons.Grab) && !f.DodgeUsed)
            {
                f.DodgeUsed = true;
                int len = Math.Abs((int)input.X) + Math.Abs((int)input.Y);
                f.VX = len < 30 ? 0 : input.X * 240 / Math.Max(100, len);
                f.VY = len < 30 ? 0 : input.Y * 240 / Math.Max(100, len);
                f.Set(FState.AirDodge, 36);
                Emit(SimEventType.Dodge, f);
                return;
            }
            if (FlickedDown(f, input) && f.VY < 60) f.FastFalling = true;
        }

        private void UpdateLedge(Fighter f, InputFrame input)
        {
            int edge = LedgeX(f.LedgePlatform, f.LedgeSide);
            f.X = edge + f.LedgeSide * f.Def.HalfWidth;
            f.Y = PlatformTop(f.LedgePlatform) - f.Def.Height * 9 / 10;
            f.VX = f.VY = 0;
            if (f.StateFrame < 10) return;
            if (Take(f, Buttons.Jump))
            {
                f.VY = f.Def.JumpSpeed;
                f.VX = -f.LedgeSide * 60;
                ReleaseLedge(f);
                f.Invuln = Math.Max(f.Invuln, 8);
                Emit(SimEventType.Jump, f);
            }
            else if (input.Y > 60 || input.X * -f.LedgeSide > 60 || Take(f, Buttons.Shield | Buttons.Light | Buttons.Heavy | Buttons.Special))
            {
                f.Invuln = 24;
                f.Set(FState.LedgeClimb, 26);
            }
            else if (input.Y < -60 || input.X * f.LedgeSide > 60 || f.StateFrame > LedgeHangFrames) ReleaseLedge(f);
        }

        private static void ReleaseLedge(Fighter f)
        {
            f.LedgeCooldown = 40;
            f.Set(FState.Air);
        }

        private int LedgeX(int platform, int side) => side < 0 ? PlatformX1(platform) : PlatformX2(platform);

        private void LeaveGround(Fighter f) => f.OnPlatform = -1;

        private void Integrate(Fighter f, InputFrame input)
        {
            var d = f.Def;
            if (f.Grounded)
            {
                f.X += f.VX;
                int p = f.OnPlatform;
                int x1 = PlatformX1(p), x2 = PlatformX2(p);
                if (f.X < x1 || f.X > x2)
                {
                    bool maySlideOff = f.State == FState.Ground || f.State == FState.Hitstun || f.State == FState.Attack && f.MoveDef.Motions.Count > 0;
                    if (maySlideOff)
                    {
                        LeaveGround(f);
                        f.VY = 0;
                        if (f.State == FState.Ground) f.Set(FState.Air);
                    }
                    else
                    {
                        f.X = SimMath.Clamp(f.X, x1, x2);
                        f.VX = 0;
                    }
                }
                return;
            }

            bool floating = f.State == FState.Attack && f.MoveDef.FloatStart > 0 && f.StateFrame >= f.MoveDef.FloatStart && f.StateFrame <= f.MoveDef.FloatEnd;
            if (f.State == FState.Hitstun)
            {
                f.VX = f.VX * 975 / 1000;
                f.VY = f.VY * 975 / 1000 - 9;
                f.VY = Math.Max(f.VY, -420);
            }
            else if (f.State == FState.AirDodge && f.StateFrame < 20) { }
            else
            {
                if (!floating)
                {
                    int cap = f.FastFalling ? -d.FastFall : -d.FallSpeed;
                    if (f.FastFalling) f.VY = Math.Min(f.VY, cap);
                    else if (f.VY > cap) f.VY = Math.Max(cap, f.VY - d.Gravity);
                    else f.VY = SimMath.Approach(f.VY, cap, 12);
                    int control = f.State == FState.Helpless ? 60 : 100;
                    int target = input.X * d.AirSpeed / 100 * control / 100;
                    int accel = Math.Abs((int)input.X) > 20 ? d.AirAccel : 3;
                    if (Math.Abs((int)input.X) <= 20) target = 0;
                    f.VX = SimMath.Approach(f.VX, target, accel);
                }
            }

            int oldX = f.X, oldY = f.Y;
            f.X += f.VX;
            f.Y += f.VY;
            CollideAir(f, input, oldX, oldY);
            if (!f.Grounded) TryGrabLedge(f, input);
        }

        private void CollideAir(Fighter f, InputFrame input, int oldX, int oldY)
        {
            int hw = f.Def.HalfWidth, h = f.Def.Height;
            for (int i = 0; i < Stage.Platforms.Count; i++)
            {
                var p = Stage.Platforms[i];
                int x1 = PlatformX1(i), x2 = PlatformX2(i), top = PlatformTop(i);
                int oldTop = p.Top + p.OffsetY(Frame - 1);

                if (f.VY <= 0 && oldY >= Math.Min(oldTop, top) - 1 && f.Y <= top && f.X >= x1 && f.X <= x2)
                {
                    bool wantsThrough = !p.Solid && (f.DropThrough > 0 || input.Y < -60 && (f.State == FState.Air || f.State == FState.Helpless));
                    if (!wantsThrough) { Land(f, i, top, input); return; }
                }
                if (!p.Solid || f.Y >= top || f.Y + h <= p.Bottom) continue;

                // Side walls first, then the underside.
                if (f.X + hw > x1 && f.X - hw < x2)
                {
                    if (oldY + h <= p.Bottom + 1 && f.VY > 0)
                    {
                        f.Y = p.Bottom - h;
                        f.VY = f.State == FState.Hitstun ? -f.VY * 60 / 100 : 0;
                    }
                    else
                    {
                        bool left = oldX < (x1 + x2) / 2;
                        f.X = left ? x1 - hw : x2 + hw;
                        if (f.State == FState.Hitstun)
                        {
                            if (f.TechTimer > 0)
                            {
                                f.TechTimer = 0; f.Hitstun = 0; f.VX = f.VY = 0; f.Invuln = 14;
                                f.ComboHits = f.ComboDamage = 0;
                                f.Set(FState.Air);
                                Emit(SimEventType.Tech, f);
                            }
                            else f.VX = -f.VX * 60 / 100;
                        }
                        else f.VX = 0;
                    }
                }
            }
        }

        private void Land(Fighter f, int platform, int top, InputFrame input)
        {
            int impact = -f.VY;
            f.Y = top;
            f.VY = 0;
            f.OnPlatform = platform;
            f.LedgeGrabs = 0;
            f.RefreshAirOptions();
            Emit(SimEventType.Land, f, impact);

            if (f.State == FState.Hitstun)
            {
                bool hard = f.Hitstun > 8 || impact > 180;
                if (!hard) { f.Hitstun = 0; f.ComboHits = f.ComboDamage = 0; f.Set(FState.Landing, 6); return; }
                f.Hitstun = 0;
                f.ComboHits = f.ComboDamage = 0;
                if (f.TechTimer > 0)
                {
                    f.TechTimer = 0;
                    f.Invuln = 16;
                    Emit(SimEventType.Tech, f);
                    if (Math.Abs((int)input.X) > 60) { f.VX = SimMath.Sign(input.X) * 210; f.Set(FState.Roll, 28); }
                    else { f.VX = 0; f.Set(FState.GetUp, 16); }
                }
                else
                {
                    f.VX /= 2;
                    f.Set(FState.Knockdown);
                }
            }
            else if (f.State == FState.Attack && f.Move >= (int)MoveSlot.NeutralAir && f.Move <= (int)MoveSlot.DownAir)
                f.Set(FState.Landing, f.MoveDef.LandLag);
            else if (f.State == FState.Attack && f.MoveDef.Helpless && f.StateFrame > f.MoveDef.FirstActive + 4)
                f.Set(FState.Landing, 18);
            else if (f.State == FState.Air) f.Set(FState.Landing, 3);
        }

        private void TryGrabLedge(Fighter f, InputFrame input)
        {
            if (f.LedgeCooldown > 0 || f.VY > 0 || input.Y < -50) return;
            bool recovering = f.State == FState.Attack && f.Move == (int)MoveSlot.UpSpecial && f.StateFrame > 10;
            if (f.State != FState.Air && f.State != FState.Helpless && !recovering) return;
            int hands = f.Y + f.Def.Height * 9 / 10;
            for (int i = 0; i < Stage.Platforms.Count; i++)
            {
                if (!Stage.Platforms[i].Solid) continue;
                for (int side = -1; side <= 1; side += 2)
                {
                    int out_ = (f.X - LedgeX(i, side)) * side;
                    if (out_ < 0 || out_ > f.Def.HalfWidth + 750 || Math.Abs(hands - PlatformTop(i)) > 750) continue;
                    if (LedgeTaken(i, side)) continue;
                    f.LedgePlatform = i;
                    f.LedgeSide = side;
                    f.Facing = -side;
                    f.VX = f.VY = 0;
                    f.RefreshAirOptions();
                    // Repeated grabs without touching the floor stop granting protection.
                    f.Invuln = ++f.LedgeGrabs <= 2 ? 32 : 0;
                    f.Set(FState.Ledge);
                    f.LastHitTimer = Math.Min(f.LastHitTimer, 120);
                    Emit(SimEventType.LedgeGrab, f);
                    return;
                }
            }
        }

        private bool LedgeTaken(int platform, int side)
        {
            foreach (var o in Fighters)
                if (o.Alive && o.State == FState.Ledge && o.LedgePlatform == platform && o.LedgeSide == side) return true;
            return false;
        }

        /// <summary>Grounded fighters nudge each other apart instead of standing inside one another.</summary>
        private void PushApart()
        {
            for (int i = 0; i < Fighters.Length; i++)
            {
                var a = Fighters[i];
                if (!a.Alive || !a.Grounded || a.Hitlag > 0 || a.State == FState.Roll) continue;
                for (int j = i + 1; j < Fighters.Length; j++)
                {
                    var b = Fighters[j];
                    if (!b.Alive || !b.Grounded || b.OnPlatform != a.OnPlatform || b.Hitlag > 0 || b.State == FState.Roll) continue;
                    int dx = b.X - a.X, min = (a.Def.HalfWidth + b.Def.HalfWidth) * 8 / 10;
                    if (Math.Abs(dx) >= min) continue;
                    int push = Math.Min(35, (min - Math.Abs(dx)) / 2) * (dx >= 0 ? 1 : -1);
                    int x1 = PlatformX1(a.OnPlatform), x2 = PlatformX2(a.OnPlatform);
                    a.X = SimMath.Clamp(a.X - push, x1, x2);
                    b.X = SimMath.Clamp(b.X + push, x1, x2);
                }
            }
        }
    }
}
