using System;
using Ledgefall.Simulation;

namespace Ledgefall.Client
{
    /// <summary>Draws a posed fighter from simple shapes. Each build has its own silhouette pieces.</summary>
    public static class FighterArt
    {
        private struct Rig
        {
            public DrawList D;
            public float X, Y, H, Dir, Sin, Cos, PivotY, SpinDeg;

            /// <summary>Body space (x forward, y up from the feet, in heights) to screen.</summary>
            public void At(float lx, float ly, out float sx, out float sy)
            {
                float px = lx * H, py = (ly - PivotY) * H;
                float rx = px * Cos - py * Sin, ry = px * Sin + py * Cos;
                sx = X + rx * Dir;
                sy = Y + ry + PivotY * H;
            }

            public float Angle(float bodyDegrees) => Dir > 0 ? bodyDegrees + SpinDeg : -(bodyDegrees + SpinDeg);

            public void Limb(float x1, float y1, float x2, float y2, float r, Col c, string key = null)
            {
                At(x1, y1, out float ax, out float ay);
                At(x2, y2, out float bx, out float by);
                D.Capsule(ax, ay, bx, by, r * H, c, key);
            }

            public void Ball(float x, float y, float r, Col c, string key = null) { At(x, y, out float sx, out float sy); D.Circle(sx, sy, r * H, c, key); }
            public void Box(float x, float y, float w, float h, Col c, float deg = 0, string key = null) { At(x, y, out float sx, out float sy); D.Rect(sx, sy, w * H, h * H, c, Angle(deg), key); }
            public void Tri(float x, float y, float w, float h, Col c, float deg = 0, string key = null) { At(x, y, out float sx, out float sy); D.Triangle(sx, sy, w * H, h * H, c, Angle(deg), key); }
            public void Glow(float x, float y, float r, Col c) { At(x, y, out float sx, out float sy); D.Glow(sx, sy, r * H, c); }
        }

        private static float Rad(float deg) => deg * (float)Math.PI / 180;
        private static float S(float deg) => (float)Math.Sin(Rad(deg));
        private static float C(float deg) => (float)Math.Cos(Rad(deg));

        /// <param name="height">Fighter height in virtual pixels.</param>
        /// <param name="flash">0..1 white-out, used on impact.</param>
        public static void Draw(DrawList d, int fighter, int palette, Pose p, float x, float y, float height, int facing, float time, float flash = 0, float alpha = 1, float sway = 0)
        {
            var skin = Skin.For(fighter);
            var pal = skin.Colors(palette);
            Col Tint(Col c) => c.Mix(new Col(1, 1, 1, 1), flash).Fade(alpha);
            Col main = Tint(pal[0]), second = Tint(pal[1]), accent = Tint(pal[2]), flesh = Tint(pal[3]);
            string id = Content.Fighters[fighter].Id;
            var r = new Rig { D = d, X = x, Y = y - p.Drop * height, H = height, Dir = facing >= 0 ? 1 : -1, PivotY = Math.Abs(p.Spin) > 80 && Math.Abs(p.Spin) < 95 ? 0.12f : 0.5f, SpinDeg = p.Spin, Sin = S(p.Spin), Cos = C(p.Spin) };

            if (skin.Build == Build.Drone) { DrawDrone(r, p, main, second, accent, time); return; }

            // Hips, spine, shoulders.
            float hipY = skin.LegL + 0.03f, hipX = 0;
            float upX = S(p.Lean), upY = C(p.Lean);
            float neckX = hipX + upX * skin.TorsoH, neckY = hipY + upY * skin.TorsoH;
            float shX = hipX + upX * skin.TorsoH * 0.86f, shY = hipY + upY * skin.TorsoH * 0.86f;
            float headX = neckX + S(p.Lean * 0.4f - p.Head) * skin.HeadR * 0.9f, headY = neckY + skin.HeadR * 0.82f;
            float armU = skin.ArmL * 0.5f, armLo = skin.ArmL * 0.5f, legU = skin.LegL * 0.52f, legLo = skin.LegL * 0.5f;
            float midX = (hipX + shX) / 2, midY = (hipY + shY) / 2;
            float torsoDeg = -p.Lean;

            void Leg(float hip, float knee, Col c, Col foot, string part)
            {
                float kx = hipX + S(hip) * legU, ky = hipY - C(hip) * legU;
                float fx = kx + S(hip + knee) * legLo, fy = ky - C(hip + knee) * legLo;
                r.Limb(hipX, hipY, kx, ky, skin.Limb * 1.15f, c, id + "/thigh" + part);
                r.Limb(kx, ky, fx, fy, skin.Limb, c, id + "/shin" + part);
                r.Limb(fx, fy, fx + C(hip + knee) * skin.Foot, fy + S(hip + knee) * skin.Foot, skin.Foot * 0.62f, foot, id + "/foot" + part);
            }

            void Arm(float shoulder, float elbow, Col sleeve, Col hand, string part, out float hx, out float hy, out float deg)
            {
                float a = shoulder + p.Lean * 0.35f;
                float ex = shX + S(a) * armU, ey = shY - C(a) * armU;
                deg = a + elbow;
                hx = ex + S(deg) * armLo;
                hy = ey - C(deg) * armLo;
                r.Limb(shX, shY, ex, ey, skin.Limb, sleeve, id + "/arm" + part);
                r.Limb(ex, ey, hx, hy, skin.Limb * 0.9f, sleeve, id + "/forearm" + part);
                r.Ball(hx, hy, skin.Hand, hand, id + "/hand" + part);
            }

            float handX, handY;
            switch (skin.Build)
            {
                case Build.Duelist:
                {
                    // Scarf streams behind, reacting to speed.
                    float px = neckX - 0.02f, py = neckY - 0.01f;
                    for (int i = 0; i < 7; i++)
                    {
                        float wave = (float)Math.Sin(time * 9 - i * 0.8f) * 0.022f * (i + 1) * 0.5f;
                        float nx = px - 0.055f - sway * 0.01f, ny = py - 0.018f + wave;
                        r.Limb(px, py, nx, ny, 0.034f - i * 0.0022f, accent);
                        px = nx; py = ny;
                    }
                    Arm(p.ArmB, p.ElbowB, second, flesh, "B", out _, out _, out _);
                    Leg(p.LegB, p.KneeB, second.Mix(Tint(Theme.Ink), 0.25f), second, "B");
                    r.Tri(hipX - 0.05f - upX * 0.05f, hipY - 0.06f, 0.26f, 0.3f, main.Mix(second, 0.35f), torsoDeg * 0.5f - 14); // Coat tails
                    r.Limb(hipX, hipY + 0.02f, shX, shY - 0.02f, skin.TorsoW / 2, main, id + "/torso");
                    r.Box(midX, hipY + 0.02f, skin.TorsoW * 1.02f, 0.035f, accent, torsoDeg);
                    Leg(p.LegF, p.KneeF, second, second.Light(0.12f), "F");
                    r.Ball(headX, headY, skin.HeadR, flesh, id + "/head");
                    r.Ball(headX - 0.045f, headY + 0.045f, skin.HeadR * 0.95f, second); // Hair sweep
                    r.Ball(headX + 0.035f, headY - 0.02f, skin.HeadR * 0.8f, flesh);
                    r.Tri(headX - 0.13f, headY + 0.1f, 0.1f, 0.2f, second, 62);
                    Eye(r, headX + 0.07f, headY - 0.005f, 0.018f);
                    // Saber behind the hand.
                    FindHand(p, skin, shX, shY, armU, armLo, out handX, out handY);
                    Blade(r, handX, handY, p.Weapon + p.Lean * 0.35f, 0.58f, Tint(Theme.Cloth), accent);
                    Arm(p.ArmF, p.ElbowF, main.Light(0.12f), flesh, "F", out _, out _, out _);
                    break;
                }
                case Build.Golem:
                case Build.Hauler:
                {
                    bool golem = skin.Build == Build.Golem;
                    Arm(p.ArmB, p.ElbowB, second.Dark(0.15f), second, "B", out _, out _, out _);
                    Leg(p.LegB, p.KneeB, second.Dark(0.15f), second.Dark(0.2f), "B");
                    if (golem) { r.Tri(shX - 0.17f, shY + 0.07f, 0.13f, 0.26f, accent, 28 + torsoDeg); r.Tri(shX - 0.06f, shY + 0.12f, 0.12f, 0.24f, accent.Light(0.25f), 8 + torsoDeg); }
                    r.Box(midX, midY, skin.TorsoW, skin.TorsoH * 0.92f, main, torsoDeg, id + "/torso");
                    r.Limb(shX - 0.12f, shY, shX + 0.12f, shY - 0.02f, 0.085f, main.Light(0.1f));
                    if (golem) { r.Box(midX + 0.03f, midY + 0.01f, 0.17f, 0.17f, second, 45 + torsoDeg); r.Box(midX + 0.03f, midY + 0.01f, 0.1f, 0.1f, accent, 45 + torsoDeg); }
                    else for (int i = -1; i <= 1; i++) r.Box(midX + upX * i * 0.1f, midY + i * 0.11f, skin.TorsoW * 1.03f, 0.035f, i == 0 ? accent : second, torsoDeg);
                    Leg(p.LegF, p.KneeF, second, second.Dark(0.1f), "F");
                    r.Box(headX + 0.03f, headY - 0.02f, skin.HeadR * 2.1f, skin.HeadR * 1.8f, main.Light(0.16f), torsoDeg, id + "/head");
                    r.Box(headX + 0.07f, headY - 0.02f, skin.HeadR * 1.2f, 0.032f, accent.Light(0.3f), torsoDeg);
                    Arm(p.ArmF, p.ElbowF, main.Light(0.06f), golem ? main.Light(0.18f) : accent, "F", out _, out _, out _);
                    break;
                }
                case Build.Spark:
                {
                    Arm(p.ArmB, p.ElbowB, second, main, "B", out _, out _, out _);
                    Leg(p.LegB, p.KneeB, second.Dark(0.2f), main.Dark(0.2f), "B");
                    r.Limb(hipX, hipY + 0.03f, shX, shY - 0.03f, skin.TorsoW / 2, second, id + "/torso");
                    r.Tri(midX + 0.03f, midY, 0.07f, 0.13f, main, 160 + torsoDeg);
                    Leg(p.LegF, p.KneeF, second, main, "F");
                    // Lightning-bolt hair.
                    float jitter = (float)Math.Sin(time * 14) * 3;
                    for (int i = 0; i < 4; i++) r.Tri(headX - 0.12f + i * 0.075f, headY + 0.2f - Math.Abs(i - 1.2f) * 0.035f, 0.15f, 0.26f, i % 2 == 0 ? main : main.Light(0.35f), 46 - i * 26 + jitter);
                    r.Ball(headX, headY, skin.HeadR, flesh, id + "/head");
                    r.Limb(headX - 0.13f, headY + 0.1f, headX + 0.13f, headY + 0.1f, 0.042f, main);
                    r.Ball(headX + 0.04f, headY + 0.05f, 0.075f, second); r.Ball(headX + 0.045f, headY + 0.05f, 0.055f, accent); // Goggles
                    r.Ball(headX + 0.17f, headY + 0.045f, 0.06f, second); r.Ball(headX + 0.172f, headY + 0.045f, 0.043f, accent);
                    r.Limb(headX + 0.09f, headY - 0.1f, headX + 0.14f, headY - 0.09f, 0.012f, Tint(Theme.Ink));
                    Arm(p.ArmF, p.ElbowF, second.Light(0.15f), main, "F", out _, out _, out _);
                    break;
                }
                case Build.Keeper:
                {
                    Arm(p.ArmB, p.ElbowB, second, flesh, "B", out _, out _, out _);
                    Leg(p.LegB, p.KneeB, second.Dark(0.3f), second.Dark(0.4f), "B");
                    Leg(p.LegF, p.KneeF, second.Dark(0.15f), second.Dark(0.3f), "F");
                    float flare = (float)Math.Sin(time * 3) * 2 + sway * 1.5f;
                    r.Tri(midX - 0.02f, midY - 0.06f, 0.46f, 0.62f, main, torsoDeg - flare, id + "/torso"); // Storm cloak
                    r.Tri(midX + 0.05f, midY - 0.09f, 0.2f, 0.52f, second, torsoDeg - flare);
                    r.Ball(headX, headY, skin.HeadR, flesh, id + "/head");
                    Eye(r, headX + 0.065f, headY - 0.01f, 0.017f);
                    r.Limb(headX - 0.17f, headY + 0.07f, headX + 0.19f, headY + 0.05f, 0.024f, second); // Sou'wester brim
                    r.Tri(headX - 0.01f, headY + 0.155f, 0.24f, 0.19f, main.Light(0.08f), 4);
                    FindHand(p, skin, shX, shY, armU, armLo, out handX, out handY);
                    float wd = p.Weapon + p.Lean * 0.35f, wx = S(wd), wy = -C(wd);
                    r.Limb(handX - wx * 0.3f, handY - wy * 0.3f, handX + wx * 0.42f, handY + wy * 0.42f, 0.018f, Tint(Col.Hex(0x8A5A33)));
                    float lx = handX + wx * 0.5f, ly = handY + wy * 0.5f;
                    r.Glow(lx, ly, 0.3f + 0.03f * (float)Math.Sin(time * 5), accent.Fade(0.55f));
                    r.Box(lx, ly, 0.13f, 0.16f, second, -wd); r.Box(lx, ly, 0.09f, 0.11f, accent.Light(0.35f), -wd);
                    Arm(p.ArmF, p.ElbowF, main.Light(0.14f), flesh, "F", out _, out _, out _);
                    break;
                }
                case Build.Kite:
                {
                    void Wing(float shoulder, float elbow, Col a, Col b)
                    {
                        float ang = shoulder + p.Lean * 0.35f, ex = shX + S(ang) * armU, ey = shY - C(ang) * armU, g = ang + elbow;
                        float hx = ex + S(g) * armLo * 1.25f, hy = ey - C(g) * armLo * 1.25f;
                        for (int i = 0; i < 5; i++) // Feathers hang off the arm and trail it.
                        {
                            float t = 0.2f + i * 0.2f, fx = shX + (hx - shX) * t, fy = shY + (hy - shY) * t;
                            float deg = -(g - 74 + i * 9);
                            r.Tri(fx + S(-deg + 180) * 0.1f, fy - C(-deg + 180) * 0.1f, 0.1f, 0.25f + i * 0.02f, i % 2 == 0 ? a : b, deg);
                        }
                        r.Limb(shX, shY, ex, ey, 0.045f, a);
                        r.Limb(ex, ey, hx, hy, 0.036f, a);
                    }
                    Wing(p.ArmB, p.ElbowB, main.Dark(0.2f), second.Dark(0.2f));
                    for (int i = 0; i < 3; i++) r.Tri(hipX - 0.13f, hipY - 0.02f + i * 0.035f, 0.08f, 0.28f, i == 1 ? accent : second, 104 - i * 13 + torsoDeg * 0.5f);
                    Leg(p.LegB, p.KneeB, flesh.Dark(0.2f), flesh.Dark(0.2f), "B");
                    r.Limb(hipX, hipY + 0.05f, shX, shY - 0.02f, skin.TorsoW / 2 + 0.01f, main, id + "/torso");
                    r.Limb(hipX + 0.045f, hipY + 0.05f, shX + 0.04f, shY - 0.05f, skin.TorsoW / 3.2f, second.Light(0.3f));
                    Leg(p.LegF, p.KneeF, flesh, flesh, "F");
                    for (int i = 0; i < 3; i++) r.Tri(headX - 0.09f + i * 0.03f, headY + 0.14f, 0.07f, 0.2f, i == 1 ? second : accent, 48 - i * 18);
                    r.Ball(headX, headY, skin.HeadR, main, id + "/head");
                    r.Tri(headX + 0.17f, headY - 0.02f, 0.1f, 0.15f, flesh.Dark(0.05f), -96);
                    r.Ball(headX + 0.055f, headY + 0.03f, 0.042f, Tint(Theme.Cloth)); r.Ball(headX + 0.065f, headY + 0.03f, 0.025f, Tint(Theme.Ink));
                    Wing(p.ArmF, p.ElbowF, main.Light(0.1f), second);
                    break;
                }
                case Build.Champion:
                {
                    Arm(p.ArmB, p.ElbowB, flesh.Dark(0.15f), second.Dark(0.1f), "B", out _, out _, out _);
                    Leg(p.LegB, p.KneeB, main.Dark(0.25f), second.Dark(0.15f), "B");
                    r.Tri(midX, midY - 0.01f, skin.TorsoW * 1.25f, skin.TorsoH * 1.35f, flesh, 180 + torsoDeg, id + "/torso");
                    r.Limb(shX - 0.1f, shY - 0.01f, shX + 0.1f, shY - 0.01f, 0.075f, flesh);
                    r.Limb(hipX - 0.05f, hipY + 0.03f, hipX + 0.05f, hipY + 0.03f, 0.07f, main);
                    r.Box(hipX, hipY + 0.085f, 0.23f, 0.05f, accent, torsoDeg); r.Ball(hipX + 0.05f, hipY + 0.085f, 0.045f, accent.Light(0.4f));
                    r.Limb(shX - 0.09f, shY + 0.03f, hipX + 0.08f, hipY + 0.11f, 0.022f, second);
                    Leg(p.LegF, p.KneeF, main, second, "F");
                    r.Ball(headX, headY, skin.HeadR, second, id + "/head"); // Mask
                    r.Tri(headX + 0.045f, headY + 0.035f, 0.13f, 0.12f, accent, 180);
                    r.Ball(headX + 0.05f, headY - 0.05f, 0.055f, flesh);
                    Eye(r, headX + 0.075f, headY + 0.012f, 0.018f);
                    r.Tri(headX - 0.13f, headY - 0.01f, 0.07f, 0.15f, second, 100 + (float)Math.Sin(time * 8) * 8);
                    Arm(p.ArmF, p.ElbowF, flesh.Light(0.05f), second, "F", out _, out _, out _);
                    break;
                }
                case Build.Warden:
                {
                    r.Glow(headX, headY, 0.36f, accent.Fade(0.28f));
                    r.At(headX, headY + 0.02f, out float hsx, out float hsy);
                    d.Ring(hsx, hsy, 0.21f * height, accent.Fade(0.8f));
                    Arm(p.ArmB, p.ElbowB, second, flesh, "B", out _, out _, out _);
                    Leg(p.LegB, p.KneeB, second, second, "B");
                    Leg(p.LegF, p.KneeF, second, second, "F");
                    for (int i = -2; i <= 2; i++) r.Tri(midX + i * 0.095f, midY - 0.17f + (float)Math.Sin(time * 2.4f + i) * 0.012f, 0.15f, 0.42f, i % 2 == 0 ? main.Dark(0.15f) : second, 180 + torsoDeg - i * 4);
                    r.Tri(midX, midY + 0.04f, 0.56f, 0.62f, main, torsoDeg, id + "/torso");
                    r.Ball(headX, headY, skin.HeadR * 1.35f, main, id + "/head");
                    r.Tri(headX - 0.02f, headY + 0.13f, 0.17f, 0.18f, main, 12);
                    r.Ball(headX + 0.035f, headY - 0.01f, skin.HeadR * 0.95f, second);
                    r.Ball(headX + 0.065f, headY + 0.005f, 0.026f, accent.Light(0.4f)); r.Ball(headX + 0.01f, headY + 0.005f, 0.02f, accent);
                    Arm(p.ArmF, p.ElbowF, main.Light(0.1f), flesh.Light(0.1f), "F", out _, out _, out _);
                    break;
                }
            }
        }

        // Finds the front hand without drawing, so weapons can be drawn behind the fingers.
        private static void FindHand(Pose p, Skin skin, float shX, float shY, float armU, float armLo, out float hx, out float hy)
        {
            float a = p.ArmF + p.Lean * 0.35f, g = a + p.ElbowF;
            hx = shX + S(a) * armU + S(g) * armLo;
            hy = shY - C(a) * armU - C(g) * armLo;
        }

        private static void Eye(Rig r, float x, float y, float size) => r.Limb(x, y - 0.012f, x, y + 0.018f, size, Theme.Ink);

        private static void Blade(Rig r, float hx, float hy, float deg, float length, Col steel, Col guard)
        {
            float x = S(deg), y = -C(deg);
            r.Limb(hx + x * 0.04f, hy + y * 0.04f, hx + x * length, hy + y * length, 0.017f, steel);
            r.Limb(hx + x * 0.2f, hy + y * 0.2f, hx + x * length * 0.96f, hy + y * length * 0.96f, 0.007f, Col.Hex(0x7FD6E8));
            r.Limb(hx + x * 0.055f - y * 0.05f, hy + y * 0.055f + x * 0.05f, hx + x * 0.055f + y * 0.05f, hy + y * 0.055f - x * 0.05f, 0.017f, guard);
        }

        private static void DrawDrone(Rig r, Pose p, Col main, Col second, Col accent, float time)
        {
            float bob = (float)Math.Sin(time * 5) * 0.03f + 0.12f, tilt = p.Lean * 0.6f;
            float blur = (float)Math.Sin(time * 60);
            r.Limb(0, 0.8f + bob, 0, 0.95f + bob, 0.03f, second);
            r.Box(0, 0.98f + bob, 0.75f * (0.6f + 0.4f * Math.Abs(blur)), 0.045f, second.Fade(0.8f), -tilt);
            r.Limb(-0.24f, 0.34f + bob, -0.34f, 0.12f + bob, 0.04f, second);
            r.Limb(0.24f, 0.34f + bob, 0.24f + S(p.ArmF) * 0.3f, 0.34f + bob - C(p.ArmF) * 0.3f, 0.045f, second);
            r.Tri(0.24f + S(p.ArmF) * 0.36f, 0.34f + bob - C(p.ArmF) * 0.36f, 0.14f, 0.2f, accent, -p.ArmF + 180);
            r.Ball(0, 0.52f + bob, 0.33f, main);
            r.Limb(-0.29f, 0.48f + bob, 0.29f, 0.48f + bob, 0.05f, second);
            r.Ball(0.12f, 0.58f + bob, 0.13f, second);
            r.Glow(0.14f, 0.58f + bob, 0.2f, accent.Fade(0.6f));
            r.Ball(0.14f, 0.58f + bob, 0.085f, accent);
            r.Ball(0.17f, 0.61f + bob, 0.03f, Theme.Cloth);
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
                default: d.Rect(x, y, s * 0.55f, s * 0.55f, c); break;
            }
        }
    }
}
