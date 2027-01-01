using System;
using Ledgefall.Simulation;

namespace Ledgefall.Client
{
    /// <summary>Sculpts a posed fighter from solid shapes. Everyone shares a skeleton; each build adds its own silhouette.</summary>
    public static class FighterArt
    {
        /// <summary>
        /// Turns body space into the scene. Body space is measured in fighter heights: X forward, Y up from the feet,
        /// Z to the far side. <see cref="Frame"/> moves the origin to a body part, so a hat can be built around the head.
        /// </summary>
        private sealed class Rig
        {
            public DrawList D;
            public float X, Y, H, Dir, Sin, Cos, PivotY, TurnSin, TurnCos;
            private float _ox, _oy, _oz, _s, _c = 1, _ys, _yc = 1;

            public void Frame(float x = 0, float y = 0, float z = 0, float deg = 0, float turn = 0) { _ox = x; _oy = y; _oz = z; _s = S(deg); _c = C(deg); _ys = S(turn); _yc = C(turn); }

            public V3 Vec(float x, float y, float z)
            {
                float a = x * _yc + z * _ys, b = z * _yc - x * _ys; // Own turn
                float bx = a * _c - y * _s, by = a * _s + y * _c;
                float rx = bx * Cos - by * Sin, ry = bx * Sin + by * Cos;
                return new V3((rx * TurnCos + b * TurnSin) * H * Dir, ry * H, (b * TurnCos - rx * TurnSin) * H);
            }

            public V3 At(float x, float y, float z)
            {
                float a = x * _yc + z * _ys, b = z * _yc - x * _ys;
                float bx = a * _c - y * _s + _ox, by = a * _s + y * _c + _oy - PivotY;
                b += _oz;
                float rx = bx * Cos - by * Sin, ry = bx * Sin + by * Cos;
                return new V3(X + (rx * TurnCos + b * TurnSin) * H * Dir, Y + (ry + PivotY) * H, (b * TurnCos - rx * TurnSin) * H);
            }

            public void Limb(float x1, float y1, float z1, float x2, float y2, float z2, float r1, float r2, Col c) => D.Tube(At(x1, y1, z1), At(x2, y2, z2), r1 * H, r2 * H, c);
            public void Drum(float x1, float y1, float z1, float x2, float y2, float z2, float r1, float r2, Col c) => D.Drum(At(x1, y1, z1), At(x2, y2, z2), r1 * H, r2 * H, c);
            public void Ball(float x, float y, float z, float r, Col c) => D.Ball(At(x, y, z), r * H, c);
            public void Egg(float x, float y, float z, float rx, float ry, float rz, Col c, float deg = 0) => D.Ball(At(x, y, z), Vec(C(deg) * rx, S(deg) * rx, 0), Vec(-S(deg) * ry, C(deg) * ry, 0), Vec(0, 0, rz), c);
            public void Box(float x, float y, float z, float w, float h, float d, Col c, float deg = 0, float bevel = 0.012f) => D.Block(At(x, y, z), Vec(C(deg) * w / 2, S(deg) * w / 2, 0), Vec(-S(deg) * h / 2, C(deg) * h / 2, 0), Vec(0, 0, d / 2), c, bevel * H);
            public void Spike(float x1, float y1, float z1, float x2, float y2, float z2, float r, Col c, int sides = 0) => D.Cone(At(x1, y1, z1), At(x2, y2, z2), r * H, c, sides);
            /// <summary>Oval column along Y of the current frame. Radii are front-to-back, then side-to-side.</summary>
            public void Trunk(float y1, float y2, float x1, float z1, float x2, float z2, float cap1, float cap2, Col c, float shift = 0) => D.Loft(At(shift, y1, 0), At(shift, y2, 0), Vec(1, 0, 0).Unit, Vec(0, 0, 1).Unit, x1 * H, z1 * H, x2 * H, z2 * H, cap1 * H, cap2 * H, c);
            /// <summary>Flat ring around Y of the current frame.</summary>
            public void Hoop(float x, float y, float z, float rx, float rz, float r, Col c) => D.Hoop(At(x, y, z), Vec(rx, 0, 0), Vec(0, 0, rz), r * H, c);
            /// <summary>Upright ring facing forward, or sideways like a wheel.</summary>
            public void Wheel(float x, float y, float z, float radius, float r, Col c, bool side = true) => D.Hoop(At(x, y, z), side ? Vec(radius, 0, 0) : Vec(0, 0, radius), Vec(0, radius, 0), r * H, c);
        }

        private static readonly Rig Shared = new Rig();
        private static float Rad(float deg) => deg * (float)Math.PI / 180;
        private static float S(float deg) => (float)Math.Sin(Rad(deg));
        private static float C(float deg) => (float)Math.Cos(Rad(deg));
        private static float Wave(float t) => (float)Math.Sin(t);

        /// <param name="height">Fighter height in virtual pixels.</param>
        /// <param name="flash">0..1 white-out, used on impact.</param>
        /// <param name="turn">Degrees turned toward the player. 0 is a pure side view.</param>
        /// <param name="dim">0..1 toward a dark silhouette, for fighters not owned yet.</param>
        /// <param name="scene">True inside a stage. Portraits get a viewpoint of their own, so they never look skewed.</param>
        public static void Draw(DrawList d, int fighter, int palette, Pose p, float x, float y, float height, int facing, float time, float flash = 0, float sway = 0, float turn = 36, float dim = 0, bool scene = false)
        {
            var skin = Skin.For(fighter);
            var pal = skin.Colors(palette);
            Col Tint(Col c) => c.Mix(Theme.Ink, dim).Mix(new Col(1, 1, 1, 1), flash);
            Col main = Tint(pal[0]), second = Tint(pal[1]), accent = Tint(pal[2]), flesh = Tint(pal[3]), ink = Tint(Theme.Ink), white = Tint(Theme.Cloth), steel = Tint(Col.Hex(0xC9D6E0)), wood = Tint(Col.Hex(0x8A5A33));
            float shine = (1 - flash) * (1 - dim), lit = Math.Max(flash * 0.8f, 0);
            if (!scene) d.View(x, y + height * 0.85f);
            d.Surface(lit);
            void Glowing(float g = 0.85f) => d.Surface(Math.Max(lit, g * (1 - dim)), 0.2f);
            void Glossy(float g = 0.9f) => d.Surface(lit, g * shine);
            void Plain() => d.Surface(lit, 0.18f * shine);

            var r = Shared;
            r.D = d; r.X = x; r.Y = y - p.Drop * height; r.H = height; r.Dir = facing >= 0 ? 1 : -1;
            r.PivotY = Math.Abs(p.Spin) > 80 && Math.Abs(p.Spin) < 95 ? 0.12f : 0.5f;
            r.Sin = S(p.Spin); r.Cos = C(p.Spin); r.TurnSin = S(turn); r.TurnCos = C(turn);
            r.Frame();
            Plain();
            if (skin.Build == Build.Drone) { DrawDrone(r, p, main, second, accent, white, time, Glowing, Plain); d.Surface(); if (!scene) d.View(); return; }

            bool robe = skin.Build == Build.Moth || skin.Build == Build.Keeper || skin.Build == Build.Warden;
            float hipY = skin.LegL + 0.03f, upX = S(p.Lean), upY = C(p.Lean), torso = skin.TorsoH;
            float chest = skin.TorsoW * 0.6f, waist = chest * skin.Taper, deep = skin.TorsoW * 0.44f;
            float shX = upX * torso * 0.86f, shY = hipY + upY * torso * 0.86f, shZ = chest + skin.Limb * 0.35f;
            float neckX = upX * torso, neckY = hipY + upY * torso;
            float headX = neckX + S(p.Lean * 0.4f - p.Head) * skin.HeadR * 0.9f, headY = neckY + skin.HeadR * 0.85f;
            float armU = skin.ArmL * 0.5f, armLo = skin.ArmL * 0.5f, legU = skin.LegL * 0.52f, legLo = skin.LegL * 0.5f;
            float face = (30 - turn * 0.35f) * Math.Min(1, turn / 20f); // Faces look a little further toward the player than bodies do.

            void Torso() => r.Frame(0, hipY, 0, -p.Lean);
            void Head() => r.Frame(headX, headY, 0, (p.Head - p.Lean * 0.4f) * 0.7f, face);

            void Leg(bool front, Col thigh, Col shin, Col boot, float fat = 1)
            {
                float hip = front ? p.LegF : p.LegB, knee = front ? p.KneeF : p.KneeB, z = waist * (front ? -0.55f : 0.55f);
                float kx = S(hip) * legU, ky = hipY - C(hip) * legU, a = hip + knee, fx = kx + S(a) * legLo, fy = ky - C(a) * legLo;
                r.Frame();
                r.Limb(0, hipY, z, kx, ky, z, skin.Limb * 1.45f * fat, skin.Limb * 1.0f * fat, thigh);
                r.Limb(kx, ky, z, fx, fy, z, skin.Limb * 1.22f * fat, skin.Limb * 0.85f * fat, shin);
                r.Limb(fx - C(a) * skin.Foot * 0.25f, fy - S(a) * skin.Foot * 0.25f, z, fx + C(a) * skin.Foot, fy + S(a) * skin.Foot, z, skin.Foot * 0.68f, skin.Foot * 0.56f, boot);
            }

            // Leaves the frame at the hand, with Y pointing along the forearm.
            void Arm(bool front, Col upper, Col lower, Col hand, out float hx, out float hy, float fat = 1)
            {
                float a = (front ? p.ArmF : p.ArmB) + p.Lean * 0.35f, g = a + (front ? p.ElbowF : p.ElbowB), z = front ? -shZ : shZ;
                float ex = shX + S(a) * armU, ey = shY - C(a) * armU;
                hx = ex + S(g) * armLo;
                hy = ey - C(g) * armLo;
                r.Frame();
                r.Limb(shX, shY, z, ex, ey, z, skin.Limb * 1.25f * fat, skin.Limb * 0.9f * fat, upper);
                r.Limb(ex, ey, z, hx, hy, z, skin.Limb * 1.07f * fat, skin.Limb * 0.82f * fat, lower);
                r.Ball(hx, hy, z, skin.Hand, hand);
                r.Frame(hx, hy, z, g + 180);
            }

            // A tool held in the front hand. Y runs toward its tip.
            void Hold(float hx, float hy, float extra = 0) => r.Frame(hx, hy, -shZ, p.Weapon + p.Lean * 0.35f + 180 + extra);

            void Eyes(float size = 1, float forward = 0.86f, Col? tint = null)
            {
                float q = skin.HeadR;
                foreach (int side in new[] { -1, 1 })
                {
                    Glossy();
                    r.Egg(q * forward, q * 0.02f, side * q * 0.38f, q * 0.13f * size, q * 0.24f * size, q * 0.15f * size, tint ?? ink);
                    Glowing(1);
                    r.Ball(q * (forward + 0.11f * size), q * 0.12f, side * q * 0.36f, q * 0.055f * size, white);
                }
                Plain();
            }

            void Trunk(Col c, float fat = 1) { Torso(); r.Trunk(0.01f, torso * 0.84f, deep * 0.9f * fat, waist * fat, deep * fat, chest * fat, 0.05f, 0.07f, c); }
            void Belt(Col c, Col buckle) { Torso(); r.Trunk(0.015f, 0.05f, deep * 1.08f, waist * 1.16f, deep * 1.08f, waist * 1.16f, 0.008f, 0.008f, c); Glossy(); r.Box(deep * 1.08f, 0.033f, 0, 0.025f, 0.05f, 0.06f, buckle); Plain(); }
            void Neck(Col c) { r.Frame(); r.Limb(shX, shY, 0, headX, headY, 0, skin.Limb * 1.1f, skin.Limb, c); }

            float fx1, fy1, q0 = skin.HeadR;
            switch (skin.Build)
            {
                case Build.Duelist:
                {
                    Trunk(main); Neck(flesh);
                    Torso();
                    r.Trunk(-0.2f, 0.03f, deep * 1.9f, waist * 1.75f, deep * 0.95f, waist * 1.02f, 0, 0.01f, main.Mix(second, 0.2f), -0.05f); // Coat tails
                    foreach (int side in new[] { -1, 1 }) { r.Egg(0, torso * 0.9f, side * chest, 0.055f, 0.03f, 0.05f, accent); r.Ball(deep * 0.96f, torso * 0.5f, side * 0.035f, 0.013f, accent); r.Ball(deep * 0.94f, torso * 0.3f, side * 0.035f, 0.013f, accent); }
                    Belt(second, accent);
                    r.Frame();
                    float sx = neckX - 0.02f, sy = neckY - 0.01f;
                    r.Hoop(neckX, neckY - 0.01f, 0, 0.055f, 0.06f, 0.028f, accent);
                    for (int i = 0; i < 7; i++) // Scarf streams behind, reacting to speed.
                    {
                        float nx = sx - 0.055f - sway * 0.01f, ny = sy - 0.018f + Wave(time * 9 - i * 0.8f) * 0.011f * (i + 1);
                        r.Limb(sx, sy, 0.02f + i * 0.006f, nx, ny, 0.026f + i * 0.006f, 0.032f - i * 0.002f, 0.03f - i * 0.002f, accent);
                        sx = nx; sy = ny;
                    }
                    Head();
                    r.Egg(0, 0, 0, q0 * 0.94f, q0, q0 * 0.9f, flesh);
                    r.Egg(-q0 * 0.28f, q0 * 0.3f, 0, q0 * 0.98f, q0 * 0.88f, q0 * 1.02f, second, -12);
                    for (int i = 0; i < 4; i++) r.Spike(q0 * (0.25f - i * 0.3f), q0 * 0.85f, (i - 1.5f) * 0.03f, q0 * (0.95f - i * 0.75f), q0 * (1.05f + 0.16f * i), (i - 1.5f) * 0.05f, 0.045f, second);
                    for (int i = 0; i < 4; i++) r.Limb(-q0 * (0.9f + i * 0.32f), q0 * (0.35f - i * 0.25f), 0, -q0 * (1.2f + i * 0.32f), q0 * (0.1f - i * 0.25f) + Wave(time * 5 - i) * 0.01f, 0, 0.04f - i * 0.007f, 0.034f - i * 0.007f, second);
                    Eyes();
                    Arm(false, main.Dark(0.1f), second, flesh, out _, out _);
                    Arm(true, main.Light(0.08f), second, flesh, out fx1, out fy1);
                    Leg(false, second, second, main.Dark(0.3f)); Leg(true, second.Light(0.06f), second.Light(0.06f), main.Dark(0.25f));
                    Hold(fx1, fy1);
                    Glossy(1.4f);
                    r.Limb(0, -0.06f, 0, 0, 0.04f, 0, 0.016f, 0.016f, second);
                    r.Hoop(0, 0.045f, 0, 0.05f, 0.05f, 0.014f, accent);
                    d.Loft(r.At(0, 0.06f, 0), r.At(0.015f, 0.56f, 0), r.Vec(1, 0, 0).Unit, r.Vec(0, 0, 1).Unit, 0.024f * height, 0.008f * height, 0.016f * height, 0.006f * height, 0, 0.05f * height, steel);
                    Glowing(0.8f);
                    r.Limb(0, 0.1f, 0, 0.012f, 0.52f, 0, 0.0095f, 0.0085f, Tint(Col.Hex(0x7FE6F5)));
                    break;
                }
                case Build.Golem:
                case Build.Hauler:
                {
                    bool golem = skin.Build == Build.Golem;
                    Torso();
                    r.Box(0, torso * 0.56f, 0, deep * 2.1f, torso * 0.72f, chest * 2.1f, main, 0, 0.035f);
                    r.Box(0, torso * 0.1f, 0, deep * 1.6f, torso * 0.3f, waist * 1.8f, second, 0, 0.03f);
                    foreach (int side in new[] { -1, 1 }) r.Box(0, torso * 0.9f, side * chest * 1.02f, 0.2f, 0.15f, 0.16f, main.Light(0.1f), side * 6, 0.04f);
                    if (golem)
                    {
                        r.Box(deep * 0.98f, torso * 0.55f, 0, 0.06f, 0.18f, 0.18f, second, 0, 0.02f);
                        Glowing();
                        d.Block(r.At(deep * 1.08f, torso * 0.55f, 0), r.Vec(0.03f, 0, 0), r.Vec(0, 0.05f, 0.05f), r.Vec(0, -0.05f, 0.05f), accent, 2);
                        d.Surface(Math.Max(lit, 0.35f), 1.2f * shine);
                        for (int i = 0; i < 5; i++) { float z = (i - 2) * 0.09f, l = 0.2f + (i * 7 % 3) * 0.05f; r.Spike(-deep * 0.7f, torso * 0.72f, z, -deep * 0.7f - l * 0.7f, torso * 0.72f + l, z * 1.5f, 0.055f, accent.Light(i % 2 * 0.25f), 5); }
                        Plain();
                    }
                    else
                    {
                        for (int i = 0; i < 3; i++) r.Box(0, torso * (0.34f + i * 0.2f), 0, deep * 2.14f, 0.035f, chest * 2.14f, i == 1 ? accent : second);
                        r.Drum(-deep * 1.1f, torso * 0.7f, -0.07f, -deep * 1.1f, torso * 1.35f, -0.07f, 0.035f, 0.03f, second); r.Drum(-deep * 1.1f, torso * 0.7f, 0.07f, -deep * 1.1f, torso * 1.25f, 0.07f, 0.035f, 0.03f, second);
                    }
                    Head();
                    r.Box(0.01f, 0, 0, q0 * 1.9f, q0 * 1.7f, q0 * 1.9f, main.Light(0.12f), 0, 0.03f);
                    r.Box(0.02f, q0 * 0.65f, 0, q0 * 2.1f, q0 * 0.5f, q0 * 2.05f, second, 0, 0.02f);
                    Glowing(1);
                    foreach (int side in new[] { -1, 1 }) r.Box(q0 * 1f, 0.005f, side * q0 * 0.45f, 0.02f, 0.032f, q0 * 0.5f, accent.Light(0.35f));
                    Plain();
                    foreach (bool front in new[] { false, true })
                    {
                        var fist = golem ? main.Light(0.14f) : accent;
                        Arm(front, second, main, fist, out _, out _);
                        r.Box(0, 0.01f, 0, 0.25f, 0.25f, 0.25f, fist, 0, 0.04f);
                        r.Box(0, -0.1f, 0, 0.15f, 0.07f, 0.15f, second, 0, 0.02f);
                        Leg(front, second, main.Dark(0.1f), second.Dark(0.1f));
                    }
                    break;
                }
                case Build.Spark:
                {
                    Trunk(second);
                    Glowing(0.7f);
                    d.Cone(r.At(deep * 0.9f, torso * 0.42f, 0), r.At(deep * 1.05f, torso * 0.1f, 0.02f), r.Vec(0.02f, 0, 0), r.Vec(0, 0, 0.045f), main); d.Cone(r.At(deep * 0.95f, torso * 0.38f, 0), r.At(deep * 1.02f, torso * 0.72f, -0.02f), r.Vec(0.02f, 0, 0), r.Vec(0, 0, 0.045f), main);
                    Plain();
                    Belt(main, accent);
                    Head();
                    r.Egg(0, 0, 0, q0 * 0.95f, q0 * 0.92f, q0 * 0.95f, flesh);
                    r.Egg(-q0 * 0.22f, q0 * 0.25f, 0, q0 * 0.95f, q0 * 0.85f, q0 * 1.02f, main);
                    float buzz = Wave(time * 14) * 0.012f;
                    for (int i = 0; i < 9; i++) { float a = -35 + i * 24, z = (i % 3 - 1) * q0 * 0.5f, l = q0 * (1.75f + 0.28f * (i % 2)); r.Spike(-S(a) * q0 * 0.5f, C(a) * q0 * 0.62f, z, -S(a) * l + buzz, C(a) * l, z * 1.9f, q0 * 0.42f, main.Light(i % 2 * 0.3f)); }
                    r.Hoop(0, q0 * 0.38f, 0, q0 * 0.98f, q0 * 1.02f, 0.022f, second);
                    foreach (int side in new[] { -1, 1 })
                    {
                        r.Wheel(q0 * 0.88f, q0 * 0.44f, side * q0 * 0.38f, q0 * 0.28f, 0.014f, second, false);
                        Glowing(0.6f); r.Egg(q0 * 0.88f, q0 * 0.44f, side * q0 * 0.38f, 0.025f, q0 * 0.26f, q0 * 0.26f, accent); Plain();
                    }
                    r.Frame(headX, headY - q0 * 0.22f, 0, (p.Head - p.Lean * 0.4f) * 0.7f, face);
                    Eyes(1.1f, 0.84f);
                    r.Egg(q0 * 0.84f, -q0 * 0.3f, 0, 0.012f, 0.016f, 0.035f, ink);
                    Arm(false, second, second, main, out _, out _); Arm(true, second.Light(0.1f), second.Light(0.1f), main, out _, out _);
                    r.Hoop(0, -0.05f, 0, 0.055f, 0.055f, 0.018f, accent);
                    Leg(false, second, second, main.Dark(0.1f)); Leg(true, second.Light(0.1f), second.Light(0.1f), main);
                    break;
                }
                case Build.Keeper:
                {
                    Leg(false, second.Dark(0.2f), second.Dark(0.2f), second.Dark(0.4f)); Leg(true, second.Dark(0.1f), second.Dark(0.1f), second.Dark(0.35f));
                    Torso();
                    float flare = Wave(time * 3) * 0.01f - sway * 0.012f;
                    r.Trunk(-0.24f, torso * 0.9f, 0.19f, 0.21f, 0.07f, 0.1f, 0, 0.05f, main, flare * 0.5f);
                    r.Hoop(flare * 0.5f, -0.235f, 0, 0.188f, 0.208f, 0.014f, accent);
                    r.Trunk(torso * 0.6f, torso * 0.86f, 0.13f, 0.17f, 0.07f, 0.1f, 0.01f, 0.03f, main.Dark(0.12f));
                    for (int i = 0; i < 3; i++) { Glossy(); r.Ball(0.135f - i * 0.01f + 0.055f * (2 - i) * 0.3f, torso * (0.02f + i * 0.2f), 0, 0.014f, accent); Plain(); }
                    Neck(flesh);
                    Head();
                    r.Egg(0, 0, 0, q0 * 0.95f, q0, q0 * 0.92f, flesh);
                    r.Egg(-q0 * 0.3f, -q0 * 0.05f, 0, q0 * 0.85f, q0 * 1.1f, q0 * 1.04f, Tint(Col.Hex(0xE9E4D4))); // White hair
                    r.Egg(-q0 * 0.25f, q0 * 0.5f, 0, q0 * 1.9f, q0 * 0.16f, q0 * 1.6f, main.Dark(0.1f), 8); // Sou'wester
                    r.Egg(-q0 * 0.05f, q0 * 0.6f, 0, q0 * 1.05f, q0 * 0.85f, q0 * 1.02f, main.Light(0.06f));
                    r.Hoop(-q0 * 0.05f, q0 * 0.62f, 0, q0 * 1.04f, q0 * 1.02f, 0.014f, accent);
                    Eyes();
                    Arm(false, main.Dark(0.1f), main.Dark(0.1f), flesh, out _, out _, 1.15f);
                    Arm(true, main.Light(0.08f), main.Light(0.08f), flesh, out fx1, out fy1, 1.15f);
                    Hold(fx1, fy1);
                    r.Limb(0, -0.34f, 0, 0, 0.42f, 0, 0.018f, 0.018f, wood);
                    Glossy();
                    r.Drum(0, 0.41f, 0, 0, 0.44f, 0, 0.065f, 0.065f, second); r.Spike(0, 0.56f, 0, 0, 0.64f, 0, 0.075f, second, 6);
                    for (int i = 0; i < 4; i++) { float a = i * 90 + 45; r.Limb(S(a) * 0.055f, 0.44f, C(a) * 0.055f, S(a) * 0.055f, 0.56f, C(a) * 0.055f, 0.008f, 0.008f, second); }
                    Glowing(1);
                    r.Egg(0, 0.5f, 0, 0.042f, 0.052f, 0.042f, accent.Light(0.45f));
                    break;
                }
                case Build.Kite:
                {
                    Torso();
                    r.Egg(0, torso * 0.42f, 0, deep * 1.25f, torso * 0.62f, chest * 1.05f, main);
                    r.Egg(deep * 0.35f, torso * 0.36f, 0, deep * 1.05f, torso * 0.5f, chest * 0.85f, second.Light(0.35f));
                    for (int i = 0; i < 5; i++) { float z = (i - 2) * 0.045f; r.Egg(-deep - 0.1f, 0.0f - Math.Abs(i - 2) * 0.012f, z, 0.15f, 0.018f, 0.04f, i == 2 ? accent : second, 18 + p.Lean * 0.4f + Wave(time * 4 + i) * 4); }
                    for (int i = 0; i < 7; i++) { float a = i * 51.4f; r.Egg(S(a) * deep * 0.9f, torso * 0.93f, C(a) * chest * 0.75f, 0.04f, 0.05f, 0.04f, main.Light(0.1f)); }
                    Head();
                    r.Ball(0, 0, 0, q0, main);
                    r.Egg(q0 * 0.4f, -q0 * 0.2f, 0, q0 * 0.7f, q0 * 0.7f, q0 * 0.8f, main.Light(0.2f));
                    d.Cone(r.At(q0 * 0.78f, -q0 * 0.08f, 0), r.At(q0 * 1.85f, -q0 * 0.42f, 0), r.Vec(0, q0 * 0.32f, 0), r.Vec(0, 0, q0 * 0.3f), flesh);
                    for (int i = 0; i < 4; i++) r.Egg(-q0 * (0.35f + i * 0.2f), q0 * (1.05f + i * 0.05f), (i - 1.5f) * 0.02f, 0.032f, 0.1f, 0.018f, i % 2 == 0 ? accent : second, 28 + i * 20);
                    Eyes(1.35f, 0.78f);
                    void Wing(bool front, Col a, Col b)
                    {
                        float side = front ? -1 : 1, z = side * chest * 0.9f, ang = (front ? p.ArmF : p.ArmB) + p.Lean * 0.35f, g = ang + (front ? p.ElbowF : p.ElbowB);
                        float ex = shX + S(ang) * armU, ey = shY - C(ang) * armU, hx = ex + S(g) * armLo * 1.25f, hy = ey - C(g) * armLo * 1.25f;
                        r.Frame();
                        r.Limb(shX, shY, z, ex, ey, z * 1.3f, 0.05f, 0.042f, a); r.Limb(ex, ey, z * 1.3f, hx, hy, z * 1.4f, 0.042f, 0.025f, a);
                        for (int i = 0; i < 7; i++) // Feathers fan off the arm and trail it.
                        {
                            float t = 0.15f + i * 0.14f, lower = Math.Max(0, t - 0.5f) * 2, upper = Math.Min(1, t * 2), bx = shX + (ex - shX) * upper + (hx - ex) * lower, by = shY + (ey - shY) * upper + (hy - ey) * lower;
                            float deg = g - 180 + 72 - i * 10, l = 0.13f + i * 0.012f;
                            r.Egg(bx - S(deg + 180) * l * 0.85f, by + C(deg + 180) * l * 0.85f, z * 1.35f + side * 0.008f * (i % 2), 0.036f, l, 0.012f, i % 2 == 0 ? b : b.Light(0.22f), deg + 180);
                        }
                    }
                    Wing(false, main.Dark(0.12f), second.Dark(0.12f)); Wing(true, main, second);
                    Leg(false, second, flesh, flesh, 0.8f); Leg(true, second, flesh, flesh, 0.8f);
                    break;
                }
                case Build.Champion:
                {
                    Trunk(flesh);
                    foreach (int side in new[] { -1, 1 }) r.Egg(deep * 0.55f, torso * 0.66f, side * chest * 0.42f, 0.07f, 0.07f, chest * 0.44f, flesh.Light(0.05f));
                    for (int i = 0; i < 3; i++) foreach (int side in new[] { -1, 1 }) r.Egg(deep * 0.8f, torso * (0.44f - i * 0.12f), side * 0.035f, 0.025f, 0.022f, 0.032f, flesh.Light(0.04f));
                    r.Trunk(-0.03f, 0.03f, deep * 1.02f, waist * 1.06f, deep, waist * 1.04f, 0.04f, 0.01f, main);
                    Glossy(1.3f);
                    r.Trunk(0.04f, 0.1f, deep * 1.16f, waist * 1.24f, deep * 1.16f, waist * 1.24f, 0.008f, 0.008f, accent.Dark(0.25f));
                    d.Ball(r.At(deep * 1.18f, 0.07f, 0), r.Vec(0.02f, 0, 0), r.Vec(0, 0.055f, 0), r.Vec(0, 0, 0.075f), accent);
                    Plain();
                    Neck(flesh);
                    Head();
                    r.Egg(0, 0, 0, q0 * 0.96f, q0 * 1.05f, q0 * 0.95f, second);
                    r.Egg(q0 * 0.5f, -q0 * 0.5f, 0, q0 * 0.46f, q0 * 0.38f, q0 * 0.5f, flesh);
                    foreach (int side in new[] { -1, 1 }) { r.Egg(q0 * 0.72f, q0 * 0.08f, side * q0 * 0.42f, q0 * 0.22f, q0 * 0.38f, q0 * 0.34f, accent, 20); r.Spike(q0 * 0.1f, q0 * 0.75f, side * q0 * 0.55f, -q0 * 0.1f, q0 * 1.5f, side * q0 * 0.95f, q0 * 0.26f, accent); }
                    Eyes(0.95f, 0.92f);
                    for (int i = 0; i < 2; i++) r.Limb(-q0 * 0.9f, 0, (i - 0.5f) * 0.03f, -q0 * 1.7f - sway * 0.02f, -q0 * 0.5f + Wave(time * 7 + i) * 0.02f, (i - 0.5f) * 0.08f, 0.018f, 0.012f, second);
                    Arm(false, flesh, flesh, second, out _, out _, 1.15f); r.Trunk(-0.11f, -0.04f, 0.072f, 0.072f, 0.078f, 0.078f, 0.01f, 0.01f, main);
                    Arm(true, flesh, flesh, second, out _, out _, 1.15f); r.Trunk(-0.11f, -0.04f, 0.072f, 0.072f, 0.078f, 0.078f, 0.01f, 0.01f, main);
                    Leg(false, main, second, second.Dark(0.2f)); Leg(true, main.Light(0.06f), second, second.Dark(0.15f));
                    break;
                }
                case Build.Harpooner:
                {
                    Trunk(main); Neck(flesh);
                    Torso();
                    r.Trunk(-0.13f, 0.03f, deep * 1.5f, waist * 1.5f, deep, waist, 0, 0.01f, main);
                    r.Box(deep * 0.8f, torso * 0.45f, 0, 0.06f, torso * 0.7f, 0.07f, second);
                    Glossy(); for (int i = 0; i < 3; i++) foreach (int side in new[] { -1, 1 }) r.Ball(deep * 1.02f, torso * (0.22f + i * 0.22f), side * 0.05f, 0.014f, accent); Plain();
                    Belt(wood, accent);
                    Torso();
                    for (int i = 0; i < 3; i++) r.Wheel(-0.03f, -0.03f, -waist * 1.35f - i * 0.018f, 0.07f - i * 0.004f, 0.014f, Tint(Col.Hex(0xD9C08A))); // Rope
                    Head();
                    r.Egg(0, 0, 0, q0 * 0.94f, q0, q0 * 0.9f, flesh);
                    r.Egg(-q0 * 0.3f, q0 * 0.1f, 0, q0 * 0.88f, q0 * 0.95f, q0 * 1f, accent.Dark(0.1f));
                    for (int i = 0; i < 6; i++) r.Ball(-q0 * (1f + i * 0.1f), -q0 * (0.1f + i * 0.38f), 0.02f, 0.034f - i * 0.003f, accent.Dark(0.1f + 0.1f * (i % 2))); // Braid
                    r.Trunk(q0 * 0.45f, q0 * 1.15f, q0 * 0.98f, q0 * 0.98f, q0 * 1.15f, q0 * 1.15f, 0.005f, 0.02f, main);
                    r.Trunk(q0 * 0.42f, q0 * 0.62f, q0 * 1.02f, q0 * 1.02f, q0 * 1.02f, q0 * 1.02f, 0.005f, 0.005f, second);
                    r.Egg(q0 * 0.95f, q0 * 0.5f, 0, q0 * 0.5f, q0 * 0.08f, q0 * 0.7f, ink, -10);
                    Glossy(); r.Ball(q0 * 1.06f, q0 * 0.85f, 0, 0.022f, accent); Plain();
                    Eyes();
                    Arm(false, main.Dark(0.08f), main.Dark(0.08f), second, out _, out _); Arm(true, main.Light(0.06f), main.Light(0.06f), second, out fx1, out fy1);
                    Leg(false, second.Dark(0.1f), wood, wood.Dark(0.3f)); Leg(true, second, wood, wood.Dark(0.25f));
                    Hold(fx1, fy1);
                    r.Limb(0, -0.42f, 0, 0, 0.52f, 0, 0.016f, 0.018f, wood);
                    for (int i = 0; i < 3; i++) r.Hoop(0, 0.4f + i * 0.028f, 0, 0.02f, 0.02f, 0.01f, accent);
                    Glossy(1.4f);
                    d.Cone(r.At(0, 0.52f, 0), r.At(0, 0.8f, 0), r.Vec(0.05f, 0, 0), r.Vec(0, 0, 0.018f), steel, 4);
                    foreach (int side in new[] { -1, 1 }) r.Spike(side * 0.03f, 0.56f, 0, side * 0.1f, 0.46f, 0, 0.02f, steel, 4);
                    break;
                }
                case Build.Beekeeper:
                {
                    Torso();
                    r.Egg(0, torso * 0.42f, 0, deep * 1.25f, torso * 0.66f, chest * 1.08f, main);
                    r.Egg(deep * 0.55f, torso * 0.3f, 0, deep * 0.78f, torso * 0.46f, chest * 0.7f, second); // Apron
                    r.Hoop(0, torso * 0.28f, 0, deep * 1.24f, chest * 1.08f, 0.018f, second.Dark(0.25f));
                    for (int i = 0; i < 3; i++) { float a = -60 + i * 42; Glossy(1.2f); r.Drum(C(a) * deep * 1.3f, 0.02f, S(a) * chest * 1.12f, C(a) * deep * 1.3f, 0.09f, S(a) * chest * 1.12f, 0.035f, 0.035f, accent); Plain(); r.Drum(C(a) * deep * 1.3f, 0.09f, S(a) * chest * 1.12f, C(a) * deep * 1.3f, 0.105f, S(a) * chest * 1.12f, 0.038f, 0.038f, wood); }
                    Head();
                    r.Ball(0, 0, 0, q0 * 0.86f, flesh);
                    r.Egg(q0 * 0.72f, -q0 * 0.36f, 0, q0 * 0.3f, q0 * 0.24f, q0 * 0.55f, Tint(Col.Hex(0xF6F4EC))); // Moustache
                    r.Ball(q0 * 0.9f, -q0 * 0.1f, 0, q0 * 0.17f, flesh.Mix(accent, 0.25f));
                    Eyes(1, 0.76f);
                    r.Egg(0, q0 * 0.62f, 0, q0 * 1.95f, q0 * 0.13f, q0 * 1.95f, main.Dark(0.08f));
                    r.Trunk(q0 * 0.62f, q0 * 1.15f, q0 * 0.95f, q0 * 0.95f, q0 * 0.78f, q0 * 0.78f, 0.01f, 0.04f, main.Dark(0.08f));
                    r.Hoop(0, q0 * 0.72f, 0, q0 * 0.95f, q0 * 0.95f, 0.018f, accent);
                    for (int i = 0; i < 12; i++) { float a = i * 30; r.Limb(C(a) * q0 * 1.75f, q0 * 0.6f, S(a) * q0 * 1.75f, C(a) * q0 * 1.15f, -q0 * 1.05f, S(a) * q0 * 1.15f, 0.0055f, 0.0055f, second.Light(0.3f)); } // Veil
                    r.Hoop(0, -q0 * 1.05f, 0, q0 * 1.15f, q0 * 1.15f, 0.014f, second);
                    Arm(false, main.Dark(0.08f), main.Dark(0.08f), second, out _, out _); Arm(true, main, main, second, out fx1, out fy1);
                    Leg(false, main.Dark(0.12f), main.Dark(0.12f), second.Dark(0.3f)); Leg(true, main.Dark(0.04f), main.Dark(0.04f), second.Dark(0.25f));
                    Hold(fx1, fy1);
                    Glossy(1.1f); r.Drum(0, 0.03f, 0, 0, 0.17f, 0, 0.06f, 0.055f, steel.Dark(0.2f)); r.Spike(0, 0.17f, 0, 0.05f, 0.27f, 0, 0.055f, steel.Dark(0.3f)); Plain(); // Smoker
                    r.Frame();
                    for (int i = 0; i < 4; i++) Bee(r, S(time * 130 + i * 90) * 0.42f, 0.75f + 0.12f * Wave(time * 3 + i * 2), C(time * 130 + i * 90) * 0.3f, 0.032f, Tint(Col.Hex(0xFFC21A)), ink, white, time);
                    break;
                }
                case Build.Skater:
                {
                    Trunk(main); Neck(flesh);
                    Torso();
                    r.Trunk(torso * 0.38f, torso * 0.52f, deep * 1.02f, chest * 0.98f, deep * 1.03f, chest * 1.01f, 0.004f, 0.004f, second);
                    Glowing(0.7f); r.Egg(deep * 0.95f, torso * 0.64f, 0, 0.015f, 0.035f, 0.035f, accent); Plain();
                    r.Trunk(-0.05f, 0.04f, deep * 1.1f, waist * 1.15f, deep, waist * 1.05f, 0.01f, 0.01f, second);
                    Head();
                    r.Egg(0, 0, 0, q0 * 0.86f, q0 * 0.92f, q0 * 0.84f, flesh);
                    Glossy(1.3f); r.Egg(-q0 * 0.12f, q0 * 0.22f, 0, q0 * 1.02f, q0 * 0.9f, q0 * 1f, main); r.Egg(-q0 * 0.1f, q0 * 0.5f, 0, q0 * 0.98f, q0 * 0.72f, q0 * 0.24f, second);
                    Glowing(0.45f); r.Trunk(q0 * 0.02f, q0 * 0.3f, q0 * 1.06f, q0 * 1.02f, q0 * 1.04f, q0 * 1.0f, 0.004f, 0.004f, accent); Plain();
                    r.Frame();
                    Glowing(0.75f);
                    float cx = headX - q0 * 0.85f, cy = headY + q0 * 0.1f; // Comet tail
                    for (int i = 0; i < 8; i++) { float nx = cx - 0.05f - Math.Max(0, sway) * 0.018f, ny = cy + 0.006f + Wave(time * 8 - i * 0.7f) * 0.008f * i - 0.012f; r.Limb(cx, cy, 0, nx, ny, 0, 0.055f - i * 0.006f, 0.049f - i * 0.006f, accent.Mix(white, 0.5f - i * 0.06f)); cx = nx; cy = ny; }
                    Plain();
                    Arm(false, main.Dark(0.1f), flesh, second, out _, out _); r.Trunk(-0.12f, -0.05f, 0.05f, 0.05f, 0.05f, 0.05f, 0.01f, 0.01f, accent);
                    Arm(true, main, flesh, second, out _, out _); r.Trunk(-0.12f, -0.05f, 0.05f, 0.05f, 0.05f, 0.05f, 0.01f, 0.01f, accent);
                    foreach (bool front in new[] { false, true })
                    {
                        Leg(front, second, main, second);
                        float hip = front ? p.LegF : p.LegB, a = hip + (front ? p.KneeF : p.KneeB), z = waist * (front ? -0.55f : 0.55f);
                        float fx = S(hip) * legU + S(a) * legLo, fy = hipY - C(hip) * legU - C(a) * legLo;
                        r.Frame(fx, fy, z, a);
                        for (int i = 0; i < 2; i++) { Glowing(0.5f); r.Wheel(-0.02f + i * 0.085f, -0.055f, 0, 0.022f, 0.016f, accent); Plain(); }
                        r.Ball(-0.01f, legLo, 0, skin.Limb * 1.35f, accent);
                    }
                    break;
                }
                case Build.Knight:
                {
                    Glossy(1.2f);
                    Torso(); r.Trunk(0.02f, torso * 0.84f, deep * 0.95f, waist, deep * 1.15f, chest, 0.03f, 0.06f, main);
                    Plain();
                    r.Box(deep * 0.95f, torso * 0.3f, 0, 0.05f, torso * 0.95f, 0.13f, second, 2); r.Box(deep * 0.75f, -0.1f, 0, 0.03f, 0.18f, 0.13f, second, -6 - p.Lean * 0.3f); r.Box(-deep * 0.75f, -0.1f, 0, 0.03f, 0.18f, 0.16f, second, 8);
                    foreach (int k in new[] { 0, 1, 2 }) r.Egg(deep * 1.2f, torso * 0.5f + C(k * 120) * 0.03f, S(k * 120) * 0.03f, 0.014f, 0.024f, 0.024f, accent);
                    Glossy(1.2f);
                    foreach (int side in new[] { -1, 1 }) for (int i = 0; i < 2; i++) r.Egg(0, torso * (0.95f - i * 0.1f), side * chest * (1.05f + i * 0.08f), 0.085f, 0.05f, 0.075f, i == 0 ? main.Light(0.1f) : main.Dark(0.08f));
                    r.Trunk(-0.03f, 0.03f, deep * 1.05f, waist * 1.12f, deep, waist * 1.02f, 0.005f, 0.005f, main.Dark(0.2f));
                    Head();
                    r.Egg(0, 0, 0, q0 * 1f, q0 * 1.1f, q0 * 0.95f, main.Light(0.05f));
                    d.Cone(r.At(q0 * 0.55f, -q0 * 0.1f, 0), r.At(q0 * 1.45f, -q0 * 0.3f, 0), r.Vec(0, q0 * 0.62f, 0), r.Vec(0, 0, q0 * 0.66f), main);
                    Plain();
                    r.Box(q0 * 0.84f, q0 * 0.2f, 0, q0 * 0.4f, q0 * 0.14f, q0 * 1.3f, ink);
                    Glowing(1); foreach (int side in new[] { -1, 1 }) r.Ball(q0 * 1.03f, q0 * 0.2f, side * q0 * 0.32f, q0 * 0.085f, Tint(Col.Hex(0xFFE9A8))); Plain();
                    r.Ball(-q0 * 0.1f, q0 * 1.1f, 0, 0.04f, second);
                    for (int i = 0; i < 9; i++) { float a = -60 + i * 15; r.Spike(-q0 * 0.1f, q0 * 1.15f, 0, -q0 * 0.1f - S(a) * 0.13f - 0.03f, q0 * 1.15f + C(a) * 0.15f, (i % 3 - 1) * 0.06f, 0.022f, accent.Light(i % 2 * 0.2f)); } // Thistle plume
                    Glossy(1.1f);
                    Arm(false, main.Dark(0.1f), main.Dark(0.1f), main.Dark(0.2f), out _, out _);
                    Plain();
                    r.Egg(0.03f, -0.03f, 0.05f, 0.15f, 0.22f, 0.03f, second); r.Egg(0.03f, -0.03f, 0.075f, 0.02f, 0.2f, 0.015f, second.Light(0.3f)); // Leaf shield
                    Glossy(1.1f);
                    Arm(true, main.Light(0.05f), main, main.Dark(0.2f), out fx1, out fy1);
                    Leg(false, main.Dark(0.25f), main.Dark(0.12f), main.Dark(0.2f)); Leg(true, main.Dark(0.18f), main, main.Dark(0.1f));
                    Hold(fx1, fy1);
                    r.Spike(0, 0.03f, 0, 0, 0.1f, 0, 0.001f, main); r.Drum(0, 0.03f, 0, 0, 0.07f, 0, 0.03f, 0.075f, accent);
                    r.Limb(0, -0.16f, 0, 0, 0.03f, 0, 0.018f, 0.018f, wood); r.Spike(0, 0.07f, 0, 0, 0.72f, 0, 0.045f, second.Light(0.25f));
                    for (int i = 0; i < 4; i++) { float t = 0.16f + i * 0.12f; r.Hoop(0, t, 0, 0.045f * (1 - t / 0.75f) + 0.008f, 0.045f * (1 - t / 0.75f) + 0.008f, 0.009f, accent); }
                    break;
                }
                case Build.Moth:
                {
                    Torso();
                    float drift = Wave(time * 2.2f) * 0.02f - sway * 0.02f;
                    r.Trunk(-0.3f, 0.06f, 0.15f, 0.16f, deep, waist, 0, 0.01f, second, drift * 0.5f);
                    r.Trunk(-0.36f, 0.0f, 0.12f, 0.12f, deep * 0.9f, waist * 0.9f, 0.01f, 0.01f, second.Dark(0.3f), drift);
                    for (int i = 0; i < 8; i++) { float a = i * 45 + 20; r.Ball(C(a) * 0.15f + drift * 0.5f, -0.295f, S(a) * 0.16f, 0.022f, accent); }
                    Trunk(second.Light(0.1f));
                    Torso();
                    for (int i = 0; i < 9; i++) { float a = i * 40; r.Ball(C(a) * deep * 0.95f, torso * 0.86f, S(a) * chest * 0.95f, 0.048f, main); }
                    float flap = 22 + 16 * Wave(time * 6) + Math.Abs(sway) * 2;
                    foreach (int side in new[] { -1, 1 }) // Wings
                    {
                        V3 root = r.At(-deep * 0.9f, torso * 0.68f, side * 0.03f);
                        for (int k = 0; k < 2; k++)
                        {
                            float rise = k == 0 ? 34 : -34, len = k == 0 ? 0.34f : 0.23f, wide = k == 0 ? 0.15f : 0.12f;
                            float ox = -S(flap + 28) * C(rise), oy = S(rise), oz = C(flap + 28) * C(rise) * side;
                            V3 along = r.Vec(ox, oy, oz), across = r.Vec(ox * -S(rise) / Math.Max(0.1f, C(rise)), C(rise), oz * -S(rise) / Math.Max(0.1f, C(rise))), thin = V3.Cross(along, across).Unit * (0.01f * height);
                            V3 mid = root + along * (len * 0.92f);
                            d.Ball(mid, along * len, across * wide, thin, main);
                            d.Ball(mid + along * (len * 0.45f), along * (len * 0.5f), across * (wide * 0.72f), thin * 1.35f, second);
                            Glowing(0.6f); d.Ball(mid + along * (len * 0.4f), along * (wide * 0.36f), across * (wide * 0.36f), thin * 1.9f, accent); Plain();
                        }
                    }
                    Head();
                    r.Ball(0, 0, 0, q0, main);
                    r.Egg(q0 * 0.4f, -q0 * 0.1f, 0, q0 * 0.68f, q0 * 0.72f, q0 * 0.78f, flesh);
                    Glowing(1); foreach (int side in new[] { -1, 1 }) r.Egg(q0 * 1f, 0, side * q0 * 0.36f, q0 * 0.12f, q0 * 0.26f, q0 * 0.19f, accent); Plain();
                    foreach (int side in new[] { -1, 1 }) for (int i = 0; i < 6; i++) { float a = 12 + i * 11; r.Limb(S(a) * 0.28f - 0.02f, q0 * 0.7f + C(a) * 0.1f * i * 0.4f, side * (0.05f + i * 0.02f), S(a + 11) * 0.28f - 0.02f, q0 * 0.7f + C(a + 11) * 0.1f * (i + 1) * 0.4f, side * (0.07f + i * 0.02f), 0.011f, 0.011f, main.Dark(0.2f)); r.Limb(S(a) * 0.28f - 0.02f, q0 * 0.7f + C(a) * 0.1f * i * 0.4f, side * (0.05f + i * 0.02f), S(a) * 0.28f - 0.06f, q0 * 0.7f + C(a) * 0.1f * i * 0.4f + 0.045f, side * (0.06f + i * 0.022f), 0.008f, 0.005f, main.Dark(0.1f)); }
                    Arm(false, second, second, flesh, out _, out _); Arm(true, second.Light(0.08f), second.Light(0.08f), flesh, out fx1, out fy1);
                    Hold(fx1, fy1); Glowing(1); r.Ball(0, 0.1f, 0, 0.045f + 0.005f * Wave(time * 7), accent.Light(0.4f)); Plain(); r.Hoop(0, 0.1f, 0, 0.062f, 0.062f, 0.008f, second);
                    break;
                }
                case Build.Drummer:
                {
                    Trunk(flesh); Neck(flesh);
                    Torso();
                    r.Trunk(-0.2f, torso * 0.3f, 0.15f, 0.17f, deep * 1.06f, waist * 1.1f, 0, 0.01f, main, sway * -0.01f);
                    d.Loft(r.At(0.01f, torso * 0.12f, chest * 0.5f), r.At(0.01f, torso * 0.93f, -chest * 0.55f), r.Vec(1, 0, 0).Unit, r.Vec(0, 0.35f, 1).Unit, deep * 1.1f * height, chest * 0.6f * height, deep * 1.08f * height, chest * 0.38f * height, 0.02f * height, 0.02f * height, main);
                    r.Trunk(torso * 0.2f, torso * 0.32f, deep * 1.1f, waist * 1.14f, deep * 1.1f, waist * 1.14f, 0.006f, 0.006f, second);
                    for (int i = 0; i < 12; i++) { float a = i * 30; r.Ball(0.02f + C(a) * deep * 1f, torso * 0.9f - C(a) * 0.05f, S(a) * chest * 0.72f, 0.026f, accent); }
                    // The great drum rides on his back.
                    r.Drum(-deep * 1.0f, torso * 0.62f, 0, -deep * 1.0f - 0.16f, torso * 0.62f, 0, 0.17f, 0.17f, second);
                    r.Drum(-deep * 1.0f - 0.16f, torso * 0.62f, 0, -deep * 1.0f - 0.175f, torso * 0.62f, 0, 0.155f, 0.155f, white);
                    foreach (float u in new[] { 0.02f, 0.14f }) r.Wheel(-deep - u, torso * 0.62f, 0, 0.172f, 0.016f, accent, false);
                    Head();
                    r.Egg(0, 0, 0, q0 * 0.95f, q0, q0 * 0.92f, flesh);
                    r.Egg(-q0 * 0.5f, q0 * 1.05f, 0, 0.045f, 0.05f, 0.045f, ink); r.Hoop(-q0 * 0.45f, q0 * 0.86f, 0, 0.035f, 0.035f, 0.01f, accent);
                    r.Hoop(0, q0 * 0.42f, 0, q0 * 0.9f, q0 * 0.88f, 0.014f, main);
                    foreach (int side in new[] { -1, 1 }) { r.Ball(0, -q0 * 0.1f, side * q0 * 0.92f, q0 * 0.2f, flesh); r.Egg(q0 * 0.86f, q0 * 0.34f, side * q0 * 0.38f, 0.02f, 0.012f, 0.03f, ink); }
                    r.Spike(q0 * 0.66f, -q0 * 0.72f, 0, q0 * 0.8f, -q0 * 1.5f, 0, 0.04f, ink);
                    Eyes(0.9f);
                    foreach (bool front in new[] { false, true })
                    {
                        Arm(front, flesh, flesh, flesh, out _, out _, 1.2f);
                        r.Trunk(-0.13f, -0.04f, 0.07f, 0.07f, 0.074f, 0.074f, 0.006f, 0.006f, accent.Light(0.3f));
                        r.Limb(0, 0.02f, -0.03f, 0, 0.02f, 0.03f, 0.055f, 0.055f, flesh.Light(0.08f));
                        Leg(front, main.Dark(0.1f), flesh, second, 1.1f);
                    }
                    break;
                }
                case Build.Badger:
                {
                    Torso();
                    r.Egg(0, torso * 0.45f, 0, deep * 1.2f, torso * 0.68f, chest * 1.08f, main);
                    r.Egg(deep * 0.5f, torso * 0.4f, 0, deep * 0.85f, torso * 0.54f, chest * 0.75f, flesh);
                    r.Limb(-deep * 1f, 0.02f, 0, -deep * 1.5f - 0.05f, -0.02f + Wave(time * 4) * 0.015f, 0, 0.06f, 0.035f, second);
                    r.Trunk(torso * 0.02f, torso * 0.14f, deep * 1.15f, chest * 1.05f, deep * 1.2f, chest * 1.08f, 0.006f, 0.006f, wood);
                    d.Loft(r.At(0.01f, torso * 0.1f, chest * 0.7f), r.At(0.01f, torso * 0.92f, -chest * 0.5f), r.Vec(1, 0, 0).Unit, r.Vec(0, 0.4f, 1).Unit, deep * 1.22f * height, 0.03f * height, deep * 1.05f * height, 0.03f * height, 0.01f * height, 0.01f * height, wood.Dark(0.15f));
                    Head();
                    r.Egg(0, 0, 0, q0 * 1f, q0 * 0.92f, q0 * 0.98f, flesh);
                    r.Limb(q0 * 0.55f, -q0 * 0.22f, 0, q0 * 1.25f, -q0 * 0.34f, 0, q0 * 0.5f, q0 * 0.3f, flesh);
                    Glossy(); r.Ball(q0 * 1.52f, -q0 * 0.24f, 0, q0 * 0.17f, ink); Plain();
                    foreach (int side in new[] { -1, 1 })
                    {
                        r.Egg(q0 * 0.35f, q0 * 0.1f, side * q0 * 0.46f, q0 * 0.82f, q0 * 0.66f, q0 * 0.34f, second, -12); // Face stripes
                        r.Egg(-q0 * 0.2f, q0 * 0.78f, side * q0 * 0.72f, q0 * 0.2f, q0 * 0.28f, q0 * 0.24f, second);
                    }
                    Glossy(1.2f); r.Egg(-q0 * 0.1f, q0 * 0.62f, 0, q0 * 0.92f, q0 * 0.52f, q0 * 0.8f, accent); r.Drum(q0 * 0.62f, q0 * 0.86f, 0, q0 * 0.92f, q0 * 0.86f, 0, q0 * 0.26f, q0 * 0.3f, steel.Dark(0.3f));
                    Glowing(1); r.Egg(q0 * 0.93f, q0 * 0.86f, 0, 0.012f, q0 * 0.25f, q0 * 0.25f, Tint(Col.Hex(0xFFF6C8))); Plain();
                    foreach (int side in new[] { -1, 1 }) { Glossy(); r.Ball(q0 * 1.02f, q0 * 0.2f, side * q0 * 0.47f, q0 * 0.15f, white); r.Ball(q0 * 1.12f, q0 * 0.2f, side * q0 * 0.45f, q0 * 0.09f, ink); Plain(); }
                    foreach (bool front in new[] { false, true })
                    {
                        Arm(front, main, second, second, out _, out _, 1.1f);
                        Glossy(1.2f); for (int i = -1; i <= 1; i++) r.Spike(i * 0.045f, 0.03f, 0, i * 0.065f + 0.04f, 0.2f, 0, 0.026f, white); Plain();
                        Leg(front, main, second, second.Dark(0.1f), 1.05f);
                    }
                    break;
                }
                case Build.Sculptor:
                {
                    Trunk(main, 1.05f);
                    Torso();
                    r.Trunk(-0.1f, 0.05f, deep * 1.3f, waist * 1.22f, deep * 1.05f, waist * 1.06f, 0.02f, 0.01f, main);
                    for (int i = 0; i < 10; i++) { float a = i * 36; r.Ball(C(a) * deep * 1.26f, -0.1f, S(a) * waist * 1.2f, 0.03f, second); }
                    for (int i = 0; i < 9; i++) { float a = i * 40; r.Ball(C(a) * deep * 0.95f, torso * 0.92f, S(a) * chest * 0.8f, 0.05f, second); }
                    r.Box(deep * 1.02f, torso * 0.4f, 0, 0.03f, torso * 0.62f, 0.035f, second);
                    Belt(wood, steel);
                    Head();
                    r.Egg(q0 * 0.12f, 0, 0, q0 * 0.84f, q0 * 0.92f, q0 * 0.84f, flesh);
                    r.Egg(-q0 * 0.2f, q0 * 0.1f, 0, q0 * 0.98f, q0 * 1.05f, q0 * 1.04f, main);
                    for (int i = 0; i < 11; i++) { float a = i * 360f / 11; r.Ball(q0 * 0.36f, C(a) * q0 * 0.95f, S(a) * q0 * 0.95f, 0.033f, second); }
                    r.Ball(q0 * 0.94f, -q0 * 0.14f, 0, q0 * 0.13f, Tint(Col.Hex(0xE8806A)));
                    foreach (int side in new[] { -1, 1 }) { r.Wheel(q0 * 0.72f, q0 * 0.52f, side * q0 * 0.32f, q0 * 0.24f, 0.012f, wood, false); Glowing(0.4f); r.Egg(q0 * 0.72f, q0 * 0.52f, side * q0 * 0.32f, 0.014f, q0 * 0.22f, q0 * 0.22f, accent); Plain(); }
                    r.Frame(headX, headY - q0 * 0.12f, 0, (p.Head - p.Lean * 0.4f) * 0.7f, face); Eyes(0.9f, 0.9f);
                    Arm(false, main.Dark(0.1f), main.Dark(0.1f), wood, out _, out _, 1.15f); Arm(true, main.Light(0.05f), main.Light(0.05f), wood, out fx1, out fy1, 1.15f);
                    Leg(false, second.Dark(0.3f), second.Dark(0.2f), wood.Dark(0.2f)); Leg(true, second.Dark(0.22f), second.Dark(0.12f), wood);
                    Hold(fx1, fy1);
                    r.Limb(0, -0.14f, 0, 0, 0.42f, 0, 0.018f, 0.018f, wood);
                    d.Surface(Math.Max(lit, 0.28f), 1.6f * shine); // Ice
                    r.Box(0, 0.47f, 0, 0.3f, 0.17f, 0.16f, accent, 0, 0.03f);
                    r.Spike(0.15f, 0.47f, 0, 0.27f, 0.47f, 0, 0.07f, accent.Light(0.4f), 4); r.Spike(-0.05f, 0.55f, 0.03f, -0.09f, 0.67f, 0.05f, 0.04f, accent.Light(0.5f), 5); r.Spike(0.05f, 0.55f, -0.03f, 0.06f, 0.64f, -0.05f, 0.035f, accent.Light(0.3f), 5);
                    break;
                }
                case Build.Robot:
                {
                    Glossy(1.1f);
                    Torso();
                    r.Trunk(0.02f, torso * 0.86f, deep * 1f, waist * 0.95f, deep * 1.12f, chest * 0.98f, 0.05f, 0.09f, main);
                    foreach (float t in new[] { 0.16f, 0.78f }) r.Trunk(torso * t, torso * t + 0.03f, deep * 1.14f, chest * 1.02f, deep * 1.14f, chest * 1.02f, 0.004f, 0.004f, second);
                    r.Drum(deep * 0.95f, torso * 0.47f, 0, deep * 1.16f, torso * 0.47f, 0, 0.085f, 0.08f, second);
                    Glowing(0.9f); r.Egg(deep * 1.17f, torso * 0.47f, 0, 0.012f, 0.06f, 0.06f, accent); Glossy(1.1f);
                    for (int i = 0; i < 8; i++) { float a = i * 45; r.Ball(deep * 1.16f, torso * 0.47f + C(a) * 0.075f, S(a) * 0.075f, 0.01f, flesh); }
                    r.Limb(-deep * 1.1f, torso * 0.5f, 0, -deep * 1.1f - 0.12f, torso * 0.5f, 0, 0.02f, 0.02f, flesh); // Winding key
                    float wind = time * 120;
                    foreach (int side in new[] { -1, 1 }) d.Hoop(r.At(-deep * 1.1f - 0.13f, torso * 0.5f + C(wind) * 0.06f * side, S(wind) * 0.06f * side), r.Vec(0, C(wind) * 0.05f, S(wind) * 0.05f), r.Vec(0.035f, 0, 0), 0.014f * height, second);
                    r.Frame(); r.Limb(shX, shY, 0, headX, headY, 0, 0.05f, 0.05f, flesh);
                    Head();
                    r.Trunk(-q0 * 0.7f, q0 * 0.15f, q0 * 0.95f, q0 * 0.95f, q0 * 0.98f, q0 * 0.98f, 0.01f, q0 * 0.8f, second);
                    r.Hoop(0, -q0 * 0.05f, 0, q0 * 0.98f, q0 * 0.98f, 0.016f, main);
                    r.Wheel(q0 * 0.92f, q0 * 0.12f, 0, q0 * 0.42f, 0.02f, main, false);
                    Plain(); r.Egg(q0 * 0.86f, q0 * 0.12f, 0, q0 * 0.2f, q0 * 0.4f, q0 * 0.4f, ink);
                    Glowing(1); r.Egg(q0 * 1.02f, q0 * 0.12f, 0, q0 * 0.1f, q0 * 0.24f, q0 * 0.24f, accent); Glossy(1.1f);
                    r.Limb(0, q0 * 0.9f, 0, -0.02f, q0 * 1.5f, 0, 0.01f, 0.01f, flesh); Glowing(0.5f + 0.5f * Wave(time * 6)); r.Ball(-0.02f, q0 * 1.58f, 0, 0.028f, accent); Glossy(1.1f);
                    foreach (bool front in new[] { false, true })
                    {
                        float a = (front ? p.ArmF : p.ArmB) + p.Lean * 0.35f, g = a + (front ? p.ElbowF : p.ElbowB), z = front ? -shZ - 0.02f : shZ + 0.02f;
                        float ex = shX + S(a) * armU, ey = shY - C(a) * armU, hx = ex + S(g) * armLo, hy = ey - C(g) * armLo;
                        r.Frame(); r.Ball(shX, shY, z, 0.075f, second); r.Ball(ex, ey, z, 0.045f, flesh);
                        r.Limb(shX, shY, z, hx * 0.5f + ex * 0.5f, hy * 0.5f + ey * 0.5f, z, 0.02f, 0.02f, flesh.Dark(0.3f));
                        r.Frame(shX, shY, z, a + 180); for (int i = 1; i < 5; i++) r.Hoop(0, armU * i / 5f, 0, 0.038f, 0.038f, 0.013f, flesh); // Springs
                        r.Frame(ex, ey, z, g + 180); for (int i = 1; i < 4; i++) r.Hoop(0, armLo * i / 5f, 0, 0.038f, 0.038f, 0.013f, flesh);
                        r.Frame(hx, hy, z, g + 180); r.Drum(0, -0.1f, 0, 0, -0.03f, 0, 0.06f, 0.085f, second); r.Egg(0, 0.03f, 0, 0.1f, 0.09f, 0.095f, main); for (int i = -1; i <= 1; i++) r.Ball(i * 0.055f, 0.1f, 0, 0.04f, main.Light(0.08f));
                        Leg(front, flesh, second, main);
                    }
                    break;
                }
                case Build.Inker:
                {
                    Leg(false, second.Dark(0.5f), second.Dark(0.5f), ink); Leg(true, second.Dark(0.42f), second.Dark(0.42f), ink);
                    Trunk(main); Neck(flesh);
                    Torso();
                    r.Trunk(-0.28f, 0.05f, 0.16f, 0.17f, deep, waist, 0, 0.01f, main, -0.015f - sway * 0.01f);
                    r.Box(0.1f, -0.1f, 0, 0.02f, 0.36f, 0.07f, second, 16);
                    r.Trunk(torso * 0.8f, torso * 0.93f, deep * 1.05f, chest * 0.85f, deep * 1.25f, chest * 0.9f, 0, 0, second);
                    Belt(wood, accent);
                    Torso();
                    for (int i = 0; i < 2; i++) { float z = i == 0 ? -waist * 1.15f : waist * 1.15f; Glossy(1.4f); r.Egg(0.03f, -0.03f, z, 0.04f, 0.045f, 0.04f, accent); Plain(); r.Drum(0.03f, 0.005f, z, 0.03f, 0.04f, z, 0.018f, 0.02f, wood); }
                    Head();
                    r.Egg(0, 0, 0, q0 * 0.94f, q0, q0 * 0.9f, flesh);
                    r.Egg(-q0 * 0.3f, q0 * 0.12f, 0, q0 * 0.86f, q0 * 0.95f, q0 * 1.02f, second.Dark(0.55f));
                    r.Egg(-q0 * 0.25f, q0 * 0.78f, 0.01f, q0 * 1.35f, q0 * 0.42f, q0 * 1.25f, main.Light(0.08f), 14); r.Hoop(q0 * 0.02f, q0 * 0.55f, 0, q0 * 0.9f, q0 * 0.9f, 0.016f, accent); r.Ball(-q0 * 0.38f, q0 * 1.24f, 0, 0.018f, accent); // Beret
                    foreach (int side in new[] { -1, 1 }) r.Wheel(q0 * 0.94f, q0 * 0.02f, side * q0 * 0.4f, q0 * 0.3f, 0.008f, accent, false);
                    Eyes(0.85f);
                    r.Spike(q0 * 0.72f, -q0 * 0.75f, 0, q0 * 0.95f, -q0 * 1.3f, 0, 0.03f, second.Dark(0.55f));
                    Arm(false, main.Dark(0.1f), main.Dark(0.1f), flesh, out _, out _, 1.2f); Arm(true, main.Light(0.06f), main.Light(0.06f), flesh, out fx1, out fy1, 1.2f);
                    Hold(fx1, fy1); // A quill taller than most people's swords
                    Glossy(1.2f); r.Spike(0, 0.08f, 0, 0.01f, 0.62f, 0, 0.018f, accent.Dark(0.1f)); Plain();
                    r.Limb(0, -0.46f, 0, 0, 0.1f, 0, 0.009f, 0.013f, second);
                    for (int i = 0; i < 9; i++) foreach (int side in new[] { -1, 1 }) r.Egg(side * 0.035f, -0.48f + i * 0.045f, side * 0.004f, 0.014f, 0.055f - Math.Abs(i - 4) * 0.004f, 0.008f, i % 3 == 0 ? accent : second, side * 32 + 180);
                    break;
                }
                case Build.Warden:
                {
                    Torso();
                    for (int i = 0; i < 9; i++) { float a = i * 40; r.Spike(C(a) * 0.17f, 0.02f, S(a) * 0.19f, C(a) * 0.25f, -0.36f + Wave(time * 2.4f + i) * 0.02f, S(a) * 0.26f, 0.08f, i % 2 == 0 ? main : second, 4); }
                    r.Trunk(0, torso * 0.9f, 0.2f, 0.22f, 0.12f, 0.19f, 0.02f, 0.06f, main);
                    foreach (int side in new[] { -1, 1 }) { r.Egg(0, torso * 0.92f, side * 0.2f, 0.13f, 0.08f, 0.1f, second); for (int i = 0; i < 3; i++) r.Spike(0, torso * 0.94f, side * (0.18f + i * 0.04f), (i - 1) * 0.06f - 0.03f, torso * 1.2f, side * (0.24f + i * 0.06f), 0.03f, flesh); }
                    Glowing(0.9f); d.Ball(r.At(0.17f, torso * 0.5f, 0), r.Vec(0.02f, 0, 0), r.Vec(0, 0.07f + 0.008f * Wave(time * 3), 0), r.Vec(0, 0, 0.035f), accent);
                    Head();
                    r.Hoop(-0.04f, 0.14f, 0, 0.17f, 0.17f, 0.012f, accent); for (int i = 0; i < 8; i++) { float a = i * 45 + time * 40; r.Ball(-0.04f + C(a) * 0.17f, 0.14f, S(a) * 0.17f, 0.02f, accent); }
                    Plain();
                    r.Egg(-q0 * 0.1f, q0 * 0.1f, 0, q0 * 1.3f, q0 * 1.45f, q0 * 1.25f, main); r.Spike(-q0 * 0.3f, q0 * 1f, 0, -q0 * 1f, q0 * 2.2f, 0, q0 * 0.8f, main);
                    r.Egg(q0 * 0.5f, -q0 * 0.05f, 0, q0 * 0.8f, q0 * 1f, q0 * 0.85f, second.Dark(0.4f));
                    Glowing(1); foreach (int side in new[] { -1, 1 }) r.Egg(q0 * 1.24f, q0 * 0.05f, side * q0 * 0.36f, 0.015f, 0.026f, 0.022f, accent.Light(0.4f)); Plain();
                    foreach (bool front in new[] { false, true }) { Arm(front, main, second, flesh, out _, out _, 1.3f); for (int i = -1; i <= 1; i++) r.Spike(i * 0.045f, 0.04f, 0, i * 0.06f + 0.03f, 0.18f, 0, 0.024f, flesh.Light(0.2f)); Leg(front, second, second, second); }
                    break;
                }
            }
            if (robe) r.Frame();
            d.Surface();
            if (!scene) d.View();
        }

        /// <summary>Head and shoulders for a square tile.</summary>
        public static void Bust(DrawList d, int fighter, float x, float y, float size, float time, float dim = 0, int palette = 0)
        {
            var skin = Skin.For(fighter);
            float tall = size * 1.55f * (float)Math.Sqrt(0.13f / skin.HeadR);
            float centre = skin.LegL + 0.03f + skin.TorsoH * 0.78f;
            var pose = new Pose(4, 0, 14, 30, -14, 30, 10, -10, -10, -10, 190);
            d.Clip(x, y, size, size);
            Draw(d, fighter, palette, pose, x - size * 0.02f, y - centre * tall, tall, 1, time, 0, 0, 52, dim);
            d.Clip();
        }

        private static void Bee(Rig r, float x, float y, float z, float s, Col yellow, Col ink, Col white, float time)
        {
            r.Egg(x, y, z, s * 1.25f, s, s, yellow);
            r.Egg(x - s * 0.3f, y, z, s * 0.28f, s * 1.04f, s * 1.04f, ink); r.Egg(x + s * 0.45f, y, z, s * 0.24f, s * 0.97f, s * 0.97f, ink);
            float f = (float)Math.Sin(time * 50 + x * 9) * 20;
            r.Egg(x, y + s * 1.2f, z - s * 0.7f, s * 0.5f, s * 0.14f, s * 0.9f, white, f); r.Egg(x, y + s * 1.2f, z + s * 0.7f, s * 0.5f, s * 0.14f, s * 0.9f, white, f);
        }

        private static void DrawDrone(Rig r, Pose p, Col main, Col second, Col accent, Col white, float time, Action<float> glowing, Action plain)
        {
            float bob = Wave(time * 5) * 0.03f + 0.12f, spin = time * 1500;
            r.Ball(0, 0.52f + bob, 0, 0.32f, main);
            r.Hoop(0, 0.5f + bob, 0, 0.32f, 0.32f, 0.035f, second);
            r.Limb(0, 0.8f + bob, 0, 0, 0.97f + bob, 0, 0.035f, 0.03f, second);
            for (int i = 0; i < 2; i++) { float a = spin + i * 180; r.Limb(0, 0.98f + bob, 0, C(a) * 0.4f, 0.98f + bob, S(a) * 0.4f, 0.03f, 0.022f, second.Light(0.2f)); }
            foreach (int side in new[] { -1, 1 })
            {
                r.Limb(-0.08f, 0.3f + bob, side * 0.16f, -0.16f, 0.08f + bob, side * 0.2f, 0.045f, 0.035f, second);
                r.Limb(0.1f, 0.4f + bob, side * 0.28f, 0.1f + S(p.ArmF) * 0.32f, 0.4f + bob - C(p.ArmF) * 0.32f, side * 0.28f, 0.05f, 0.04f, second);
                r.Spike(0.1f + S(p.ArmF) * 0.3f, 0.4f + bob - C(p.ArmF) * 0.3f, side * 0.28f, 0.1f + S(p.ArmF) * 0.52f, 0.4f + bob - C(p.ArmF) * 0.52f, side * 0.28f, 0.075f, accent);
            }
            r.Wheel(0.28f, 0.58f + bob, 0, 0.13f, 0.03f, second, false);
            glowing(1); r.Egg(0.29f, 0.58f + bob, 0, 0.05f, 0.11f, 0.11f, accent); r.Ball(0.33f, 0.62f + bob, -0.03f, 0.025f, white); plain();
        }

        /// <summary>Each fighter's signal flag. The interface uses it wherever a small icon is needed.</summary>
        public static void Flag(DrawList d, int fighter, int palette, float x, float y, float size, float alpha = 1)
        {
            var skin = Skin.For(fighter);
            var pal = skin.Colors(palette);
            Col a = pal[0].Fade(alpha), b = pal[1].Fade(alpha), c = pal[2].Fade(alpha);
            float s = size, h = size / 2, q = size / 4;
            d.Rect(x, y, s, s, a);
            switch (skin.Flag)
            {
                case 0: d.Triangle(x - q, y, s, h, b, -90); d.Circle(x - s * 0.32f, y, s * 0.1f, c); break;
                case 1: d.Rect(x, y, s * 0.62f, s * 0.62f, b); d.Rect(x, y, s * 0.3f, s * 0.3f, c); break;
                case 2: d.Rect(x - q, y + q, h, h, b); d.Rect(x + q, y - q, h, h, b); d.Rect(x, y, s * 0.24f, s * 0.24f, c, 45); break;
                case 3: d.Rect(x, y + s * 0.34f, s, s * 0.32f, b); d.Rect(x, y - s * 0.34f, s, s * 0.32f, b); d.Circle(x, y, s * 0.15f, c); break;
                case 4: d.Rect(x, y, s * 0.7f, s * 0.7f, b, 45); d.Rect(x, y, s * 0.3f, s * 0.3f, c, 45); break;
                case 5: d.Rect(x, y, s * 0.24f, s, b); d.Rect(x, y, s, s * 0.24f, b); d.Rect(x, y, s * 0.24f, s * 0.24f, c); break;
                case 7: d.Rect(x, y - q, s, h, b); d.Triangle(x, y, s * 0.4f, s * 0.7f, c); break;
                case 8: d.Circle(x, y, s * 0.4f, b); d.Rect(x, y, s * 0.5f, s * 0.1f, c); d.Rect(x, y + s * 0.18f, s * 0.4f, s * 0.1f, c); d.Rect(x, y - s * 0.18f, s * 0.4f, s * 0.1f, c); break;
                case 9: d.Triangle(x + s * 0.1f, y, s * 0.6f, s * 0.8f, b, -90); d.Circle(x + s * 0.25f, y, s * 0.16f, c); break;
                case 10: d.Rect(x - s * 0.33f, y, s * 0.34f, s, b); d.Rect(x + s * 0.33f, y, s * 0.34f, s, b); d.Circle(x, y, s * 0.17f, c); break;
                case 11: d.Triangle(x - s * 0.24f, y, s * 0.8f, s * 0.48f, b, -90); d.Triangle(x + s * 0.24f, y, s * 0.8f, s * 0.48f, b, 90); d.Circle(x, y, s * 0.12f, c); break;
                case 12: d.Circle(x, y, s * 0.42f, b); d.Circle(x, y, s * 0.3f, c); d.Circle(x, y, s * 0.12f, b); break;
                case 13: d.Rect(x - s * 0.25f, y, s * 0.2f, s, b); d.Rect(x + s * 0.25f, y, s * 0.2f, s, b); d.Triangle(x, y - s * 0.25f, s * 0.3f, s * 0.3f, c); break;
                case 14: for (int i = 0; i < 3; i++) d.Rect(x, y, s * 0.12f, s * 0.84f, i == 0 ? c : b, i * 60); break;
                case 15: d.Rect(x, y, s * 0.7f, s * 0.7f, b); d.Circle(x, y, s * 0.24f, a); d.Circle(x, y, s * 0.12f, c); break;
                case 16: d.Triangle(x, y - s * 0.05f, s * 0.7f, s * 0.8f, b, 180); d.Circle(x, y + s * 0.1f, s * 0.14f, c); break;
                default: d.Rect(x, y, s * 0.55f, s * 0.55f, c); break;
            }
        }
    }
}
