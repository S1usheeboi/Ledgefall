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

        public static void Background(DrawList d, int stage, Camera cam, float time)
        {
            var k = Looks[stage];
            d.Rect(0, 0, DrawList.Width + 80, DrawList.Height + 80, k.Top);
            d.Fade(0, -60, DrawList.Width + 80, DrawList.Height + 40, k.Low);
            if (stage == 4) { Grid(d, cam, k); return; }

            float sx = cam.PX(stage == 3 ? 520 : -430, 0.95f), sy = cam.PY(stage == 1 ? 10 : 250, 0.95f);
            d.Glow(sx, sy, stage == 1 ? 520 : 330, k.Sun.Fade(0.55f));
            d.Circle(sx, sy, stage == 1 ? 170 : 78, k.Sun);
            if (stage == 3)
            {
                d.Circle(sx + 26, sy + 14, 70, k.Top.Mix(k.Low, 0.18f));
                for (int i = 0; i < 46; i++) // Fixed stars, gently twinkling.
                {
                    float x = (i * 379 % 1920) - 960, y = (i * 211 % 620) - 90;
                    d.Circle(cam.PX(x, 0.97f), cam.PY(y, 0.97f), 1.6f + i % 3, k.Sun.Fade(0.45f + 0.35f * (float)Math.Sin(time * 1.5f + i)));
                }
            }
            for (int i = 0; i < 7; i++) Cloud(d, cam.PX(Wrap(i * 417 + time * (5 + i % 3 * 3), 2500) - 1250, 0.86f), cam.PY(330 - i * 67 % 300, 0.86f), 0.7f + i % 3 * 0.25f, k.Top.Mix(k.Low, stage == 3 ? 0.35f : 0.62f).Light(stage == 3 ? 0.04f : 0.3f));

            for (int layer = 0; layer < 2; layer++)
            {
                float depth = layer == 0 ? 0.78f : 0.6f;
                var c = layer == 0 ? k.Far : k.Near;
                for (int i = 0; i < 9; i++)
                {
                    float x = cam.PX(-1160 + i * 290 + layer * 130, depth), b = cam.PY(-560, depth);
                    float h = 300 + (i * 97 + layer * 53) % 230 - layer * 120;
                    Skyline(d, stage, x, b, h, i, c, layer, k, time);
                }
            }
            for (int i = 0; i < 8; i++) Cloud(d, cam.PX(Wrap(i * 353 + time * (12 + i % 2 * 6), 2600) - 1300, 0.45f), cam.PY(-500 + i % 3 * 26, 0.45f), 1.7f, stage == 3 ? k.Top.Mix(k.Low, 0.7f) : k.Low.Light(0.45f));
        }

        private static float Wrap(float v, float m) => v - m * (float)Math.Floor(v / m);

        private static void Cloud(DrawList d, float x, float y, float s, Col c)
        {
            // Always opaque: translucent puffs would show where they overlap.
            d.Ellipse(x, y, 330 * s, 62 * s, c);
            d.Ellipse(x - 50 * s, y + 24 * s, 150 * s, 74 * s, c);
            d.Ellipse(x + 48 * s, y + 32 * s, 170 * s, 98 * s, c);
        }

        private static void Skyline(DrawList d, int stage, float x, float baseY, float h, int i, Col c, int layer, Look k, float time)
        {
            float top = baseY + h;
            if (stage != 0) d.Rect(x, baseY - 390, stage == 1 ? 170 : stage == 2 ? 200 : 90, 800, c); // Foundations, for when the camera looks low.
            switch (stage)
            {
                case 0: // Floating terraces with windmills
                    d.Ellipse(x, top - 40, 250, 90, c);
                    d.Triangle(x, top - 130, 210, 190, c, 180);
                    if (i % 3 == 1) { d.Rect(x, top + 50, 22, 140, c); for (int b = 0; b < 2; b++) d.Rect(x, top + 118, 150, 12, c.Light(0.15f), i * 20 + b * 90 + time * 14); }
                    else d.Triangle(x - 30, top + 40, 110, 120, c);
                    break;
                case 1: // Factory chimneys
                    d.Rect(x, baseY + h / 2, 170, h, c);
                    d.Rect(x - 45, top + 50, 34, 130, c);
                    if (i % 2 == 0) d.Rect(x + 40, top + 30, 26, 90, c);
                    if (layer == 1) for (int w = 0; w < 3; w++) d.Rect(x - 45 + w * 45, top - 45, 18, 24, k.Sun.Fade(0.5f));
                    break;
                case 2: // Harbour cranes
                    d.Rect(x, baseY + h / 2 - 30, 200, h - 100, c);
                    d.Rect(x, top + 10, 20, 260, c);
                    d.Rect(x + 70, top + 120, 270, 16, c);
                    d.Line(x, top + 175, x + 195, top + 126, 6, c);
                    d.Line(x + 170, top + 120, x + 170, top + 40, 5, c);
                    break;
                default: // Night spires
                    d.Rect(x, baseY + h / 2, 90, h, c);
                    d.Triangle(x, top + 80, 110, 170, c);
                    if (layer == 1) { d.Circle(x, top - 30, 9, Theme.Yellow.Fade(0.9f)); d.Glow(x, top - 30, 40, Theme.Yellow.Fade(0.35f)); }
                    break;
            }
        }

        private static void Grid(DrawList d, Camera cam, Look k)
        {
            for (int x = -24; x <= 24; x++) d.Rect(cam.SX(x), 0, x % 5 == 0 ? 3 : 1, DrawList.Height + 60, k.Far.Light(x % 5 == 0 ? 0.25f : 0));
            for (int y = -10; y <= 18; y++) d.Rect(0, cam.SY(y), DrawList.Width + 60, y % 5 == 0 ? 3 : 1, k.Far.Light(y % 5 == 0 ? 0.25f : 0));
        }

        public static void Platforms(DrawList d, World w, Camera cam)
        {
            int stage = w.Config.Stage;
            var k = Looks[stage];
            float s = cam.Scale;
            for (int i = 0; i < w.Stage.Platforms.Count; i++)
            {
                var p = w.Stage.Platforms[i];
                float x1 = cam.SX(w.PlatformX1(i) / 1000f), x2 = cam.SX(w.PlatformX2(i) / 1000f), top = cam.SY(w.PlatformTop(i) / 1000f);
                float cx = (x1 + x2) / 2, width = x2 - x1;
                if (!p.Solid)
                {
                    float t = 0.24f * s;
                    if (p.Period > 0 && stage == 2) // Crane cables
                        foreach (float side in new[] { -0.42f, 0.42f }) d.Line(cx + width * side, top, cx + width * side * 0.2f, top + 14 * s, 0.05f * s, k.Trim);
                    d.Rect(cx, top - t / 2, width, t, k.Trim);
                    d.Rect(cx, top - t * 0.28f, width, t * 0.56f, k.Edge);
                    for (int b = -1; b <= 1; b += 2) d.Triangle(cx + b * width * 0.36f, top - t - 0.13f * s, 0.5f * s, 0.26f * s, k.Trim, 180);
                    continue;
                }
                float bottom = cam.SY(p.Bottom / 1000f), h = top - bottom;
                bool tower = p.Bottom < -5000;
                if (stage == 0) // Floating island: rock tapers away underneath.
                {
                    d.Triangle(cx - width * 0.2f, bottom - 1.0f * s, width * 0.5f, 2.6f * s, k.Trim, 180);
                    d.Triangle(cx + width * 0.22f, bottom - 0.6f * s, width * 0.42f, 1.8f * s, k.Trim, 180);
                }
                d.Rect(cx, (top + bottom) / 2, width, h, k.Body);
                d.Rect(cx, bottom + h * 0.16f, width, h * 0.32f, k.Trim);
                int n = Math.Max(2, (int)(width / s / 1.6f));
                for (int b = 0; b < n; b++) // Rivets, stones or windows, depending on the place.
                {
                    float bx = x1 + (b + 0.5f) * width / n;
                    if (tower) { for (int r = 0; r < 3; r++) d.Rect(bx, top - (1.1f + r * 1.5f) * s, 0.32f * s, 0.6f * s, (b * 7 + r * 3) % 4 == 0 ? Theme.Yellow : k.Trim); }
                    else if (stage == 0) d.Ellipse(bx + (b * 37 % 5 - 2) * 0.12f * s, top - (0.8f + b * 53 % 7 * 0.11f) * s, 0.75f * s, 0.34f * s, k.Body.Light(0.12f));
                    else if (stage == 4) d.Text((-(n / 2) + b).ToString(), bx, top - 0.75f * s, 0.4f * s, k.Edge.Fade(0.35f));
                    else { d.Circle(bx, top - 0.62f * s, 0.075f * s, k.Trim); if (stage == 2) d.Rect(x1 + b * width / n, (top + bottom) / 2, 0.06f * s, h, k.Trim); }
                }
                d.Rect(cx, top - 0.15f * s, width + 0.1f * s, 0.3f * s, k.Edge);
                d.Rect(cx, top - 0.04f * s, width + 0.1f * s, 0.08f * s, k.Edge.Light(0.45f));
                if (stage == 0) for (int b = 0; b < n * 2; b++) d.Triangle(x1 + (b + 0.5f) * width / (n * 2), top - 0.36f * s, 0.42f * s, 0.22f * s, k.Edge, 180);
            }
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
