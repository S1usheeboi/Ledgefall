using System;
using Ledgefall.Simulation;

namespace Ledgefall.Client
{
    /// <summary>
    /// Joint angles in degrees. 0 hangs straight down, positive swings forward. Poses are blended every frame,
    /// so a handful of key poses gives continuous motion for every state.
    /// </summary>
    public struct Pose
    {
        public float Lean, Head, ArmF, ElbowF, ArmB, ElbowB, LegF, KneeF, LegB, KneeB, Weapon, Drop, Spin;

        public Pose(float lean, float head, float armF, float elbowF, float armB, float elbowB, float legF, float kneeF, float legB, float kneeB, float weapon = 60, float drop = 0, float spin = 0)
        {
            Lean = lean; Head = head; ArmF = armF; ElbowF = elbowF; ArmB = armB; ElbowB = elbowB;
            LegF = legF; KneeF = kneeF; LegB = legB; KneeB = kneeB; Weapon = weapon; Drop = drop; Spin = spin;
        }

        public static Pose Blend(Pose a, Pose b, float t)
        {
            float L(float x, float y) => x + (y - x) * t;
            return new Pose(L(a.Lean, b.Lean), L(a.Head, b.Head), L(a.ArmF, b.ArmF), L(a.ElbowF, b.ElbowF), L(a.ArmB, b.ArmB), L(a.ElbowB, b.ElbowB),
                L(a.LegF, b.LegF), L(a.KneeF, b.KneeF), L(a.LegB, b.LegB), L(a.KneeB, b.KneeB), L(a.Weapon, b.Weapon), L(a.Drop, b.Drop), L(a.Spin, b.Spin));
        }

        private static float Sin(float radians) => (float)Math.Sin(radians);

        /// <summary>Target pose for the fighter's current state. <paramref name="snap"/> is how fast to blend toward it.</summary>
        public static Pose For(Fighter f, float time, out float snap)
        {
            snap = 0.3f;
            float t = f.StateFrame;
            switch (f.State)
            {
                case FState.Ground:
                {
                    float speed = Math.Abs(f.VX) / (float)f.Def.RunSpeed;
                    if (f.Prev.Y < -50) return new Pose(28, -10, 40, 70, 10, 60, 62, -95, -20, -85, 70, 0.17f);
                    if (speed < 0.1f)
                    {
                        float breathe = Sin(time * 2.6f + f.Slot);
                        return new Pose(7 + breathe, -2, 32 + breathe * 4, 62, -14 - breathe * 4, 58, 20, -18, -18, -14, 62, 0.012f + breathe * 0.008f);
                    }
                    // The stride follows distance travelled, so feet do not skate.
                    float c = f.X * f.Facing / (float)f.Def.Height * 3.6f;
                    snap = 0.55f;
                    float s = Sin(c), k = Sin(c + 1.2f), swing = 26 + 28 * speed;
                    return new Pose(8 + 14 * speed, -6, -s * 46 + 12, 70, s * 46 + 6, 70, s * swing, -22 - 40 * Math.Max(0, -k), -s * swing, -22 - 40 * Math.Max(0, k), 40, 0.02f + 0.02f * Math.Abs(s));
                }
                case FState.JumpSquat: snap = 0.7f; return new Pose(24, 0, -30, 40, -45, 40, 55, -90, 12, -80, 40, 0.13f);
                case FState.Air:
                    return f.VY > 0
                        ? new Pose(6, 8, 95, 30, -60, 30, 48, -72, -22, -30, 70)
                        : new Pose(-3, -8, 125, 25, -100, 25, 22, -30, -26, -22, 90);
                case FState.Attack: return Attack(f, out snap);
                case FState.Hitstun:
                    snap = 0.5f;
                    float tumble = f.Hitstun > 22 ? t * -13f : 0;
                    return new Pose(-34, -28, 105 + Sin(t) * 10, 20, 70, 25, 52, -34, 18, -24, 100, 0, tumble);
                case FState.Shield: case FState.ShieldStun: snap = 0.6f; return new Pose(16, 6, 70, 95, 50, 100, 34, -52, -22, -40, 100, 0.06f);
                case FState.ShieldBreak: return new Pose(-6 + Sin(time * 7) * 10, Sin(time * 7) * 22, 8, 12, -8, 12, 14, -20, -12, -20, 20, 0.05f);
                case FState.Roll: snap = 0.6f; return new Pose(50, 30, 60, 100, 50, 100, 90, -125, 70, -125, 60, 0.3f, Math.Min(1, t / 20f) * -360 * (f.VX * f.Facing > 0 ? 1 : -1));
                case FState.SpotDodge: snap = 0.5f; return new Pose(-24, -10, -20, 60, -40, 50, 30, -20, -30, -30, 60, 0.03f);
                case FState.AirDodge: snap = 0.5f; return new Pose(30, 10, 50, 110, 40, 110, 80, -110, 50, -110, 60, 0, t * -10);
                case FState.Ledge: snap = 0.6f; return new Pose(-6, 16, 168, 8, 160, 12, 14, -30 + Sin(time * 3) * 8, -8, -24, 170);
                case FState.LedgeClimb: return new Pose(34, 0, 120 - t * 4, 30, 90, 40, 80, -100, 0, -50, 90);
                case FState.Helpless: return new Pose(14, 24, 140, 20, 125, 20, 20, -40, -10, -50, 40);
                case FState.Landing: snap = 0.6f; return new Pose(26, 0, 10, 40, -40, 40, 58, -92, 6, -78, 50, 0.13f);
                case FState.Knockdown: snap = 0.5f; return new Pose(0, 0, 80, 10, -70, 10, 12, -16, -8, -10, 40, 0, 88);
                case FState.GetUp: return new Pose(30, 0, 30, 50, 10, 50, 60, -95, -10, -80, 50, 0.15f);
                case FState.Taunt: return new Pose(-8, -8, 172, 6 + Sin(time * 9) * 14, -36, 96, 12, -6, -18, -4, 176);
                default: return new Pose(4, 0, 24, 50, -10, 50, 12, -12, -12, -10);
            }
        }

        private static Pose Attack(Fighter f, out float snap)
        {
            var m = f.MoveDef;
            bool windup = f.StateFrame < m.FirstActive, active = !windup && f.StateFrame <= m.LastActive;
            snap = windup ? 0.32f : active ? 0.75f : 0.16f;
            float air = f.Grounded ? 0 : 1;
            float phase = active ? (f.StateFrame - m.FirstActive) / (float)Math.Max(1, m.LastActive - m.FirstActive) : 0;
            bool back = f.Move == (int)MoveSlot.BackAir;
            switch (m.Anim)
            {
                case MoveAnim.Punch:
                    return windup ? new Pose(-16, 0, -70, 100, 50, 80, -8, -14, 26, -30, 40, 0.03f) : new Pose(26, -8, 92, 4, -50, 80, 48, -34, -36, -6, 90, 0.05f);
                case MoveAnim.Kick:
                    if (back) return windup ? new Pose(18, 0, 40, 80, 40, 80, 60, -90, 60, -100) : new Pose(42, 20, 60, 60, 70, 40, 30, -80, -98, -2, 60);
                    return windup ? new Pose(4, 0, 40, 80, -40, 70, 40, -110, -8, -24) : new Pose(-26, 0, -30, 40, -60, 40, 98, -2, -14, -30 - air * 40, 40);
                case MoveAnim.SlashSide:
                    return windup ? new Pose(-20, 4, 165, 70, 30, 60, 6, -22, -22, -14, 120, 0.03f) : new Pose(30, -8, 88 - phase * 34, 4, -60, 40, 52, -40, -40, -6, 88 - phase * 20, 0.07f);
                case MoveAnim.SlashUp:
                    return windup ? new Pose(26, 10, -10, 30, 20, 50, 46, -78, -8, -60, 30, 0.12f) : new Pose(-8, -20, 150 + phase * 45, 4, -30, 30, 16, -8, -20, -6, 170 + phase * 30, -0.02f);
                case MoveAnim.SlashDown:
                    return windup ? new Pose(-12, 0, 170, 60, 60, 60, 30, -50, -10, -40, 150) : new Pose(36, 12, 44 - phase * 40, 2, -50, 40, 44, -84, -34, -36, 30 - phase * 30, air > 0 ? 0 : 0.16f);
                case MoveAnim.Spin:
                    return new Pose(8, 0, 96, 6, -96, 6, 34, -40, -34, -40, 92, 0.04f, windup ? 20 : -Math.Min(1, (f.StateFrame - m.FirstActive) / (float)Math.Max(8, m.LastActive - m.FirstActive)) * 360);
                case MoveAnim.Cast:
                    return windup ? new Pose(-14, 6, -30, 110, -50, 90, 10, -30, -20, -20, 100, 0.05f) : new Pose(16, -6, 88, 8, 74, 24, 38, -34, -30, -10, 90, 0.03f);
                case MoveAnim.Dash:
                    return windup ? new Pose(-20, 0, -50, 90, 40, 80, 40, -80, 0, -60, 60, 0.1f) : new Pose(62, -40, 100, 8, 80, 40, 30, -30, -62, -14, 92, 0.05f);
                case MoveAnim.Rise:
                    return windup ? new Pose(28, 0, 10, 40, -30, 60, 60, -100, 10, -90, 20, 0.16f) : new Pose(-2, -16, 178, 4, -20, 50, 34, -78, -8, -12, 176);
                case MoveAnim.Slam:
                    return windup ? new Pose(-22, -10, 178, 30, 170, 30, 30, -60, -6, -50, 160) : new Pose(48, 14, 40, 6, 32, 6, 60, -96, -14, -76, 30, air > 0 ? 0 : 0.18f);
                case MoveAnim.Grab:
                    return windup ? new Pose(-10, 0, 20, 90, 10, 90, 10, -20, -14, -16) : new Pose(28, -10, 88, 6, 80, 10, 50, -40, -34, -8, 60, 0.05f);
                default: // Guard
                    return new Pose(-10, -4, 78, 96, -30, 70, 26, -30, -26, -14, 176, 0.04f);
            }
        }
    }
}
