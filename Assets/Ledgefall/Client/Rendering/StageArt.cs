using System;
using Ledgefall.Simulation;

namespace Ledgefall.Client
{
    /// <summary>Backdrops and platforms. Each stage has its own hour of the day and skyline.</summary>
    public static class StageArt
    {
        private sealed class Look { public Col Top, Low, Far, Near, Body, Edge, Trim, Sun; }

        private static readonly Look[] Looks =
        {
            // Terrace: late afternoon
            new Look { Top = Col.Hex(0x3C8FC2), Low = Col.Hex(0xFFE3B0), Far = Col.Hex(0x8FC1CF), Near = Col.Hex(0x5E9AAE), Body = Col.Hex(0x7A5443), Edge = Col.Hex(0x74B85A), Trim = Col.Hex(0x4E3529), Sun = Col.Hex(0xFFF3C9) },
            // Flatiron: red dusk
            new Look { Top = Col.Hex(0x5A2A57), Low = Col.Hex(0xFF9A5A), Far = Col.Hex(0x8C3F5E), Near = Col.Hex(0x5C2B4B), Body = Col.Hex(0x3C4456), Edge = Col.Hex(0xC9D2DC), Trim = Col.Hex(0x262C3A), Sun = Col.Hex(0xFFD08A) },
            // Driftyard: overcast morning
            new Look { Top = Col.Hex(0x4F7F86), Low = Col.Hex(0xD9E8DC), Far = Col.Hex(0x93B5B2), Near = Col.Hex(0x5F8B8C), Body = Col.Hex(0xA4472F), Edge = Col.Hex(0xF0B23C), Trim = Col.Hex(0x6E2C1E), Sun = Col.Hex(0xFFFFFF) },
            // Twin Spires: night
            new Look { Top = Col.Hex(0x0B1233), Low = Col.Hex(0x3F4F96), Far = Col.Hex(0x2A3570), Near = Col.Hex(0x1B2350), Body = Col.Hex(0x59618C), Edge = Col.Hex(0xA9C0F0), Trim = Col.Hex(0x353B60), Sun = Col.Hex(0xE8EEFF) },
            // Grid Room
            new Look { Top = Col.Hex(0x0D3440), Low = Col.Hex(0x1A5364), Far = Col.Hex(0x206074), Near = Col.Hex(0x206074), Body = Col.Hex(0x123F4C), Edge = Col.Hex(0xF6F4EC), Trim = Col.Hex(0x0B2A34), Sun = Col.Hex(0x1A5364) }
        };

        private const float Front = -1.7f, Back = 2.9f; // How far solid ground reaches toward and away from the player.

        public static void Background(DrawList d, int stage, Camera cam, float time)
        {
            var k = Looks[stage];
            d.Rect(0, 0, DrawList.Width + 80, DrawList.Height + 80, k.Top);
            d.Fade(0, -60, DrawList.Width + 80, DrawList.Height + 40, k.Low);
            if (stage == 4) { Hall(d, cam, k); return; }

            float sx = cam.PX(stage == 3 ? 520 : -430, 0.95f), sy = cam.PY(stage == 1 ? 130 : 300, 0.95f);
            if (stage == 3)
                for (int i = 0; i < 46; i++) // Fixed stars, gently twinkling.
                {
                    float x = (i * 379 % 1920) - 960, y = (i * 211 % 500) + 20;
                    d.Circle(cam.PX(x, 0.97f), cam.PY(y, 0.97f), 1.6f + i % 3, k.Sun.Fade(0.45f + 0.35f * (float)Math.Sin(time * 1.5f + i)));
                }
            d.Glow(sx, sy, stage == 1 ? 560 : 360, k.Sun.Fade(0.6f));
            d.Circle(sx, sy, stage == 1 ? 150 : 74, k.Sun);
            if (stage == 3) { d.Circle(sx - 24, sy + 18, 13, k.Sun.Dark(0.12f)); d.Circle(sx + 20, sy - 14, 18, k.Sun.Dark(0.09f)); d.Circle(sx + 12, sy + 30, 8, k.Sun.Dark(0.1f)); }

            // Scenery has a low horizon of its own, which leaves room for sky.
            d.View(0, 30);
            d.Detail = 0.6f;
            d.Surface(0, 0.05f);
            Col Air(Col c, float z) => c.Mix(k.Low.Mix(k.Top, 0.25f), Math.Min(0.82f, z / 75f));
            void Cloud(float x, float y, float z, float s, Col c)
            {
                d.Surface(stage == 3 ? 0.25f : 0.55f, 0);
                for (int i = 0; i < 4; i++) { float q = (i - 1.4f) * 1.5f * s, r = s * (i == 1 ? 1.25f : i == 2 ? 1.05f : 0.75f); d.Ball(cam.P(x + q, y + (i == 1 ? 0.5f * s : 0), z + i % 2 * s), new V3(r * 1.35f * cam.Scale, 0), new V3(0, r * 0.72f * cam.Scale), new V3(0, 0, r * cam.Scale), Air(c, z * 0.8f)); }
                d.Surface(0, 0.05f);
            }
            var puff = stage == 3 ? k.Top.Mix(k.Low, 0.6f) : stage == 1 ? k.Low.Mix(k.Top, 0.25f) : Theme.Cloth;
            for (int i = 0; i < 6; i++) Cloud(Wrap(i * 17 + time * (0.25f + i % 3 * 0.1f), 96) - 48, 12 + i * 7 % 5 * 2.2f, 40 + i * 13 % 17, 2.2f + i % 3 * 0.7f, puff);
            for (int i = 0; i < 15; i++) Scenery(d, cam, stage, k, i, time, Air);
            if (stage != 2 && stage != 1)
                for (int row = 0; row < 4; row++) // A sea of cloud, far to near.
                    for (int i = 0; i < 8; i++)
                    {
                        float z = 46 - row * 12, w = 30 + z * 1.15f;
                        Cloud(Wrap(i * w / 4 + row * 3.3f + time * (0.3f + row * 0.12f), w * 2) - w, -11.5f - row * 0.9f + (i * 5 + row) % 3 * 0.6f, z, 2.4f + z * 0.03f, puff);
                    }
            d.Detail = 1;
            d.Surface();
            d.View();
        }

        private static float Wrap(float v, float m) => v - m * (float)Math.Floor(v / m);

        private static void Scenery(DrawList d, Camera cam, int stage, Look k, int i, float time, Func<Col, float, Col> air)
        {
            float z = 52 - i * 2.6f, spread = 17 + z * 0.95f, x = (i * 0.618034f % 1 * 2 - 1) * spread, s = cam.Scale;
            void Box(float bx, float by, float bz, float w, float h, float dep, Col c, float bevel = 2) => d.Block(cam.P(bx, by, bz), w * s, h * s, dep * s, air(c, bz), bevel);
            switch (stage)
            {
                case 0: // Floating islands with windmills and pines
                {
                    float y = -6.5f + i * 7 % 6 * 1.25f + (float)Math.Sin(time * 0.5f + i) * 0.25f, r = 2.3f + i % 3 * 0.8f;
                    d.Cone(cam.P(x, y, z), cam.P(x + 0.4f, y - r * 1.7f, z), new V3(r * 0.95f * s, 0), new V3(0, 0, r * 0.95f * s), air(k.Body, z), 7);
                    d.Ball(cam.P(x, y, z), new V3(r * s, 0), new V3(0, r * 0.26f * s), new V3(0, 0, r * s), air(k.Edge, z));
                    if (i % 3 == 1)
                    {
                        d.Drum(cam.P(x, y, z), cam.P(x, y + 3.4f, z), 0.72f * s, 0.46f * s, air(Theme.Cloth, z));
                        d.Cone(cam.P(x, y + 3.35f, z), cam.P(x, y + 4.5f, z), 0.68f * s, air(Theme.Red.Dark(0.15f), z));
                        for (int b = 0; b < 4; b++)
                        {
                            double a = time * 0.55 + i + b * Math.PI / 2; float c = (float)Math.Cos(a), q = (float)Math.Sin(a);
                            d.Block(cam.P(x + c * 1.35f, y + 3.3f + q * 1.35f, z - 0.8f), new V3(c * 1.2f * s, q * 1.2f * s), new V3(-q * 0.24f * s, c * 0.24f * s), new V3(0, 0, 0.05f * s), air(Theme.Cloth.Mix(k.Body, 0.2f), z), 1);
                        }
                    }
                    else for (int t = 0; t < 3; t++) { float tx = x + (t - 1) * r * 0.5f; d.Cone(cam.P(tx, y + 0.1f, z + t % 2), cam.P(tx, y + 1.9f + t % 2 * 0.7f, z + t % 2), 0.55f * s, air(k.Edge.Dark(0.35f), z)); }
                    break;
                }
                case 1: // Foundry blocks against the sunset
                {
                    if (i == 0) for (int u = 0; u < 9; u++) Box(0, -13.5f, 56 - u * 6.5f, 190, 1, 6.5f, k.Near.Mix(k.Far, 0.3f), 8); // Yard
                    float h = 9 + i * 5 % 7 * 1.6f, w = 3.4f + i % 3, y = -17 + h / 2 + z * 0.06f;
                    var c = k.Far.Mix(k.Near, i / 15f);
                    Box(x, y, z, w, h, 4, c);
                    Box(x, y + h / 2, z, w + 0.4f, 0.4f, 4.4f, c.Light(0.1f));
                    for (int t = 0; t < 1 + i % 2; t++) { float cx = x - w * 0.25f + t * w * 0.5f; d.Drum(cam.P(cx, y + h / 2, z), cam.P(cx, y + h / 2 + 3.4f - t, z), 0.5f * s, 0.38f * s, air(c.Dark(0.12f), z)); d.Surface(0.3f, 0); for (int p = 0; p < 3; p++) { float u = Wrap(time * 0.25f + p / 3f + i * 0.13f, 1); d.Ball(cam.P(cx + u * 2.4f, y + h / 2 + 3.6f - t + u * 3.4f, z), (0.35f + u * 0.9f) * s, air(k.Low.Mix(k.Top, 0.45f), z)); } d.Surface(0, 0.05f); }
                    d.Surface(0.9f, 0);
                    for (int q = 0; q < 6; q++) if ((q * 5 + i) % 3 != 0) Box(x + (q % 3 - 1) * w * 0.28f, y + h * 0.3f - q / 3 * 1.3f, z - 2.02f, w * 0.14f, 0.55f, 0.06f, k.Sun, 0);
                    d.Surface(0, 0.05f);
                    break;
                }
                case 2: // Harbour: water, container stacks and cranes
                {
                    if (i == 0) { d.Surface(0.1f, 0.9f); for (int w = 0; w < 9; w++) Box(0, -11.4f - w * 0.02f, 56 - w * 6.5f, 190, 1, 6.5f, k.Near.Mix(Col.Hex(0x3E7C86), 0.5f).Light(w % 2 * 0.05f), 8); d.Surface(0, 0.05f); }
                    if (i % 3 == 0)
                    {
                        float top = 3.5f + i % 2 * 2;
                        var c = air(Theme.Red.Mix(k.Far, 0.35f), z);
                        foreach (float side in new[] { -1.3f, 1.3f }) { d.Tube(cam.P(x + side, -11, z), cam.P(x + side * 0.7f, top, z), 0.22f * s, 0.2f * s, c); d.Tube(cam.P(x + side, -11, z + 2), cam.P(x + side * 0.7f, top, z + 2), 0.22f * s, 0.2f * s, c); }
                        Box(x + 2, top, z + 1, 11, 0.5f, 1.2f, Theme.Red.Mix(k.Far, 0.35f));
                        float load = top - 3 - 1.6f * (float)Math.Sin(time * 0.4f + i);
                        d.Tube(cam.P(x + 5.5f, top, z + 1), cam.P(x + 5.5f, load, z + 1), 0.06f * s, 0.06f * s, air(k.Trim, z));
                        Box(x + 5.5f, load - 0.6f, z + 1, 2.6f, 1.2f, 1.3f, Theme.Yellow.Mix(k.Far, 0.3f));
                    }
                    else for (int q = 0; q < 5; q++) Box(x + (q % 2 - 0.5f) * 3.2f, -10 + q / 2 * 1.45f + 0.7f, z + q % 2 * 0.3f, 3f, 1.35f, 1.5f, (q + i) % 3 == 0 ? Col.Hex(0xC4572F) : (q + i) % 3 == 1 ? Col.Hex(0x3D7F86) : Col.Hex(0xD9A441));
                    break;
                }
                default: // Night spires with lit windows
                {
                    float h = 12 + i * 5 % 8 * 1.5f, w = 2f + i % 3 * 0.5f, y = -16 + h / 2;
                    var c = k.Far.Mix(k.Near, i / 15f).Light(0.08f);
                    Box(x, y, z, w, h, w, c);
                    Box(x, y + h / 2, z, w + 0.5f, 0.4f, w + 0.5f, c.Light(0.15f));
                    d.Cone(cam.P(x, y + h / 2 + 0.2f, z), cam.P(x, y + h / 2 + 4.2f, z), new V3(w * 0.62f * s, 0, w * 0.62f * s), new V3(-w * 0.62f * s, 0, w * 0.62f * s), air(c.Dark(0.1f), z * 0.7f), 4);
                    d.Surface(1, 0);
                    for (int q = 0; q < 8; q++) if ((q * 7 + i * 3) % 4 != 0) d.Block(cam.P(x + (q % 2 - 0.5f) * w * 0.45f, y + h * 0.42f - q / 2 * 1.5f, z - w / 2 - 0.03f), w * 0.2f * s, 0.6f * s, 0.05f * s, Theme.Yellow.Mix(k.Far, z / 90f), 0);
                    d.Surface(0, 0.05f);
                    break;
                }
            }
        }

        /// <summary>The practice hall: a measured floor and back wall.</summary>
        private static void Hall(DrawList d, Camera cam, Look k)
        {
            float s = cam.Scale;
            d.Surface(0.25f, 0.1f);
            const float wall = 13, floor = -3.4f;
            d.Block(cam.P(0, 8, wall + 0.5f), 110 * s, 34 * s, s, k.Low, 0);
            d.Block(cam.P(0, floor - 0.5f, wall / 2), 110 * s, s, (wall + 10) * s, k.Low.Dark(0.25f), 0);
            d.Surface(1, 0);
            for (int x = -40; x <= 40; x++)
            {
                var c = k.Far.Light(x % 5 == 0 ? 0.3f : 0.02f); float t = (x % 5 == 0 ? 0.05f : 0.022f) * s;
                d.Block(cam.P(x, 8, wall - 0.02f), t, 34 * s, 1, c, 0);
                d.Block(cam.P(x, floor + 0.01f, wall / 2 - 1), t, 1, (wall + 6) * s, c, 0);
            }
            for (int y = -3; y <= 22; y++) d.Block(cam.P(0, y, wall - 0.03f), 100 * s, (y % 5 == 0 ? 0.05f : 0.022f) * s, 1, k.Far.Light(y % 5 == 0 ? 0.3f : 0.02f), 0);
            for (int z = -4; z < 13; z++) d.Block(cam.P(0, floor + 0.02f, z), 100 * s, 1, 0.03f * s, k.Far.Light(0.02f), 0);
            d.Surface();
        }

        public static void Platforms(DrawList d, World w, Camera cam)
        {
            int stage = w.Config.Stage;
            var k = Looks[stage];
            float s = cam.Scale;
            d.View();
            d.Surface(0, 0.12f);
            void Box(float x, float y, float z, float bw, float h, float dep, Col c, float bevel = 0.05f) => d.Block(cam.P(x, y, z), bw * s, h * s, dep * s, c, bevel * s);
            for (int i = 0; i < w.Stage.Platforms.Count; i++)
            {
                var p = w.Stage.Platforms[i];
                float x1 = w.PlatformX1(i) / 1000f, x2 = w.PlatformX2(i) / 1000f, top = w.PlatformTop(i) / 1000f, cx = (x1 + x2) / 2, width = x2 - x1, mid = (Front + Back) / 2, deep = Back - Front;
                if (!p.Solid)
                {
                    if (p.Period > 0 && stage == 2) // Crane cables
                        foreach (float side in new[] { -0.42f, 0.42f }) foreach (float z in new[] { -0.7f, 1f }) d.Tube(cam.P(cx + width * side, top - 0.1f, z), cam.P(cx + width * side * 0.2f, top + 14, 0.2f), 0.035f * s, 0.035f * s, k.Trim);
                    Box(cx, top - 0.09f, 0.15f, width, 0.18f, 2.1f, stage == 0 ? k.Body.Light(0.25f) : k.Edge, 0.04f);
                    Box(cx, top - 0.23f, 0.15f, width - 0.25f, 0.14f, 1.8f, k.Trim, 0.03f);
                    if (stage == 0) for (int b = 1; b < (int)(width / 0.55f); b++) Box(x1 + b * 0.55f, top - 0.0f, 0.15f, 0.035f, 0.012f, 2.05f, k.Body.Dark(0.1f), 0);
                    d.Surface(stage == 3 || stage == 1 ? 1 : 0, 0.5f);
                    if (stage != 2) Box(cx, top - 0.09f, -0.91f, width * 0.9f, 0.05f, 0.03f, stage == 3 ? Col.Hex(0x9BE8FF) : stage == 1 ? k.Sun : k.Edge, 0);
                    d.Surface(0, 0.12f);
                    for (int b = -1; b <= 1; b += 2) d.Cone(cam.P(cx + b * width * 0.36f, top - 0.28f, 0.15f), cam.P(cx + b * width * 0.3f, top - 0.75f, 0.15f), 0.2f * s, k.Trim, 4);
                    continue;
                }
                float bottom = p.Bottom / 1000f, h = top - bottom;
                bool tower = p.Bottom < -5000;
                int n = Math.Max(2, (int)(width / 1.6f));
                switch (stage)
                {
                    case 0: // Floating island: rock tapers away underneath.
                        Box(cx, top - 0.75f, mid, width, 1.3f, deep, k.Body, 0.25f);
                        for (int b = 0; b < 7; b++) { float t = (b + 0.5f) / 7, len = (1 - Math.Abs(t * 2 - 1)) * 3.4f + 1.5f; d.Cone(cam.P(x1 + t * width, top - 1.2f, mid + (b % 2 - 0.5f) * 1.2f), cam.P(x1 + t * width + (b * 5 % 3 - 1) * 0.5f, top - 1.2f - len, mid), new V3(width * 0.13f * s, 0), new V3(0, 0, deep * 0.5f * s), b % 2 == 0 ? k.Trim : k.Body.Dark(0.18f), 6); }
                        Box(cx, top - 0.13f, mid, width + 0.16f, 0.26f, deep + 0.16f, k.Edge, 0.1f);
                        for (int b = 0; b < n * 3; b++) { float t = x1 + (b + 0.5f) * width / (n * 3); d.Cone(cam.P(t, top - 0.18f, Front - 0.05f), cam.P(t, top - 0.5f - b * 7 % 3 * 0.09f, Front - 0.03f), new V3(width / (n * 6) * 1.15f * s, 0), new V3(0, 0, 0.09f * s), k.Edge.Dark(b % 2 * 0.06f)); }
                        for (int b = 0; b < n; b++) { float t = x1 + (b + 0.5f) * width / n + (b * 37 % 5 - 2) * 0.12f; d.Ball(cam.P(t, top - 0.85f - b * 53 % 7 * 0.04f, Front - 0.02f), new V3(0.34f * s, 0), new V3(0, 0.17f * s), new V3(0, 0, 0.1f * s), k.Body.Light(0.16f)); }
                        for (int b = 0; b < 9; b++) { float t = x1 + 0.5f + b * (width - 1) / 8; d.Ball(cam.P(t, top + 0.12f, Back - 0.35f), (0.24f + b * 7 % 4 * 0.06f) * s, k.Edge.Dark(0.12f + b % 3 * 0.08f)); if (b % 3 == 1) { d.Ball(cam.P(t + 0.15f, top + 0.4f, Back - 0.6f), 0.07f * s, Theme.Red); d.Ball(cam.P(t - 0.15f, top + 0.33f, Back - 0.6f), 0.06f * s, Theme.Yellow); } }
                        break;
                    case 1:
                        Box(cx, (top + bottom) / 2, mid, width - 0.3f, h, deep - 0.3f, k.Body, 0.12f);
                        Box(cx, top - 0.14f, mid, width, 0.28f, deep, k.Edge, 0.05f);
                        Box(cx, bottom + 0.35f, mid, width - 0.1f, 0.35f, deep - 0.1f, k.Trim);
                        for (int b = 1; b < n; b++) Box(x1 + b * width / n, top + 0.002f, mid, 0.03f, 0.012f, deep - 0.1f, k.Edge.Dark(0.25f), 0);
                        for (int b = 0; b < n; b++) { float t = x1 + (b + 0.5f) * width / n; Box(t, top - 1.05f, Front + 0.14f, width / n * 0.72f, 0.85f, 0.1f, k.Body.Light(0.08f), 0.06f); d.Surface(1, 0); Box(t, top - 0.72f, Front + 0.07f, width / n * 0.5f, 0.07f, 0.04f, k.Sun, 0); d.Surface(0, 0.6f); d.Ball(cam.P(t - width / n * 0.28f, top - 1.3f, Front + 0.08f), 0.055f * s, k.Edge); d.Ball(cam.P(t + width / n * 0.28f, top - 1.3f, Front + 0.08f), 0.055f * s, k.Edge); d.Surface(0, 0.12f); }
                        break;
                    case 2: // Salvage barge
                        Box(cx, top - 1.1f, mid, width, 1.9f, deep, k.Body, 0.2f);
                        Box(cx, bottom + 0.1f, mid, width - 1.4f, 0.9f, deep - 0.5f, k.Trim, 0.2f);
                        Box(cx, top - 0.1f, mid, width + 0.2f, 0.2f, deep + 0.2f, k.Edge, 0.06f);
                        for (int b = 0; b < (int)(width / 0.7f); b++) Box(x1 + 0.35f + b * 0.7f, top + 0.002f, mid, 0.03f, 0.012f, deep, k.Edge.Dark(0.3f), 0);
                        for (int b = 0; b < n; b++) { float t = x1 + (b + 0.5f) * width / n; d.Hoop(cam.P(t, top - 1.05f, Front - 0.1f), new V3(0.33f * s, 0), new V3(0, 0.33f * s), 0.13f * s, k.Trim.Dark(0.3f)); Box(x1 + b * width / n, top - 1.1f, Front, 0.08f, 1.7f, 0.06f, k.Trim, 0.02f); }
                        for (int b = 0; b <= 6; b++) { float t = x1 + 0.3f + b * (width - 0.6f) / 6; d.Tube(cam.P(t, top, Back - 0.1f), cam.P(t, top + 0.75f, Back - 0.1f), 0.04f * s, 0.04f * s, k.Trim); }
                        d.Tube(cam.P(x1 + 0.3f, top + 0.72f, Back - 0.1f), cam.P(x2 - 0.3f, top + 0.72f, Back - 0.1f), 0.035f * s, 0.035f * s, Theme.Cloth);
                        break;
                    case 3: // Towers
                        Box(cx, (top + bottom) / 2 - 4, mid, width - 0.4f, h + 8, deep - 0.3f, k.Body, 0.1f);
                        Box(cx, top - 0.16f, mid, width, 0.32f, deep, k.Edge, 0.06f);
                        Box(cx, top - 0.45f, mid, width - 0.2f, 0.28f, deep - 0.1f, k.Trim);
                        for (int b = 0; b < n; b++)
                        {
                            float t = x1 + (b + 0.5f) * width / n;
                            for (int r = 0; r < 4; r++) { bool on = (b * 7 + r * 3) % 4 != 1; Box(t, top - 1.45f - r * 1.6f, Front + 0.14f, 0.56f, 0.95f, 0.06f, k.Trim, 0.05f); d.Surface(on ? 1 : 0, 0.5f); Box(t, top - 1.45f - r * 1.6f, Front + 0.1f, 0.4f, 0.78f, 0.05f, on ? Theme.Yellow : k.Trim.Dark(0.3f), 0.03f); d.Surface(0, 0.12f); }
                            Box(t, top + 0.16f, Back - 0.15f, width / n * 0.55f, 0.36f, 0.26f, k.Edge.Dark(0.12f));
                        }
                        break;
                    default:
                        Box(cx, (top + bottom) / 2, mid, width, h, deep, k.Body, 0.05f);
                        Box(cx, top - 0.06f, mid, width + 0.06f, 0.12f, deep + 0.06f, k.Far.Light(0.1f), 0.03f);
                        d.Surface(1, 0);
                        for (int b = (int)Math.Ceiling(x1); b <= x2; b++) Box(b, top + 0.003f, mid, b % 5 == 0 ? 0.07f : 0.03f, 0.01f, deep, k.Edge.Fade(1).Mix(k.Far, b % 5 == 0 ? 0 : 0.5f), 0);
                        Box(cx, top - 0.06f, Front - 0.03f, width, 0.07f, 0.02f, k.Edge, 0);
                        d.Surface(0, 0.12f);
                        break;
                }
            }
            d.Surface();
            if (stage != 4) return;
            for (int b = -9; b <= 9; b++) { d.Project(cam.P(b, -0.75f, Front), out float tx, out float ty); d.Text(Math.Abs(b).ToString(), tx, ty, 0.42f * s, k.Edge.Fade(0.6f)); }
        }

        /// <summary>A soft shadow on whatever ground lies below. It also shows jumpers where they will land.</summary>
        public static void Shadow(DrawList d, World w, Camera cam, Fighter f)
        {
            float best = -99;
            for (int i = 0; i < w.Stage.Platforms.Count; i++)
                if (f.X >= w.PlatformX1(i) && f.X <= w.PlatformX2(i) && w.PlatformTop(i) <= f.Y + 60) best = Math.Max(best, w.PlatformTop(i) / 1000f);
            if (best < -90) return;
            float high = f.Y / 1000f - best, a = Math.Max(0.12f, 0.42f - high * 0.05f), size = f.Def.HalfWidth / 1000f * (1.35f + high * 0.05f) * cam.Scale;
            float x = cam.SX(f.X / 1000f), y = cam.SY(best);
            d.Ellipse(x + high * 4, y, size * 2.3f, size * 0.52f, Theme.Ink.Fade(a * 0.5f));
            d.Ellipse(x + high * 4, y, size * 1.7f, size * 0.38f, Theme.Ink.Fade(a * 0.7f));
        }

        /// <summary>Small stage preview for the select screen.</summary>
        public static void Thumbnail(DrawList d, int stage, float x, float y, float w, float h)
        {
            var k = Looks[stage];
            d.Rect(x, y, w, h, k.Top);
            d.Fade(x, y - h * 0.05f, w, h * 0.9f, k.Low);
            if (stage != 4) d.Circle(x + w * (stage == 3 ? 0.3f : -0.28f), y + h * 0.22f, h * 0.09f, k.Sun);
            float s = w / 30f;
            foreach (var p in Content.Stages[stage].Platforms)
            {
                float cx = x + (p.X1 + p.X2) / 2000f * s, pw = (p.X2 - p.X1) / 1000f * s, top = y - h * 0.2f + p.Top / 1000f * s;
                if (p.Solid) { float ph = Math.Min(3f * s, top - (y - h / 2)); d.Rect(cx, top - ph / 2, pw, ph, k.Body); d.Rect(cx, top - 0.2f * s, pw, 0.4f * s, k.Edge); }
                else d.Rect(cx, top - 0.17f * s, pw, 0.34f * s, k.Edge);
            }
        }
    }
}
