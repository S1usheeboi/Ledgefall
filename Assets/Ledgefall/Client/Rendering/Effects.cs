using System;
using System.Collections.Generic;

namespace Ledgefall.Client
{
    /// <summary>Short-lived particles in world units. Purely cosmetic, so ordinary floats and randomness are fine here.</summary>
    public sealed class Effects
    {
        private struct Bit
        {
            public Shape Shape;
            public float X, Y, VX, VY, Gravity, Size, Grow, Stretch, Rot, Spin;
            public int Age, Life;
            public Col Color;
        }

        private readonly List<Bit> _bits = new List<Bit>();
        private readonly Random _random = new Random();
        private float R(float a, float b) => a + (float)_random.NextDouble() * (b - a);

        public void Update()
        {
            for (int i = _bits.Count - 1; i >= 0; i--)
            {
                var b = _bits[i];
                if (++b.Age >= b.Life) { _bits.RemoveAt(i); continue; }
                b.X += b.VX; b.Y += b.VY; b.VX *= 0.93f; b.VY = b.VY * 0.93f - b.Gravity; b.Size += b.Grow; b.Rot += b.Spin;
                _bits[i] = b;
            }
        }

        public void Draw(DrawList d, Camera cam)
        {
            foreach (var b in _bits)
            {
                float left = 1 - b.Age / (float)b.Life, x = cam.SX(b.X), y = cam.SY(b.Y), s = b.Size * cam.Scale;
                switch (b.Shape)
                {
                    case Shape.Ring: d.Ring(x, y, s, b.Color.Fade(left)); break;
                    case Shape.Glow: d.Glow(x, y, s, b.Color.Fade(left)); break;
                    case Shape.Circle: d.Circle(x, y, s * left, b.Color); break;
                    case Shape.Triangle: d.Triangle(x, y, s * left, s * b.Stretch, b.Color, b.Rot); break;
                    default: d.Rect(x, y, s * b.Stretch, s * left, b.Color, b.Rot); break;
                }
            }
        }

        private void Add(Shape shape, float x, float y, float size, int life, Col c, float vx = 0, float vy = 0, float grow = 0, float gravity = 0, float stretch = 1, float rot = 0, float spin = 0)
        {
            if (_bits.Count < 500) _bits.Add(new Bit { Shape = shape, X = x, Y = y, Size = size, Life = life, Color = c, VX = vx, VY = vy, Grow = grow, Gravity = gravity, Stretch = stretch, Rot = rot, Spin = spin });
        }

        /// <param name="power">0..1, how hard the hit is.</param>
        public void Hit(float x, float y, float power, float angle, Col color)
        {
            Add(Shape.Glow, x, y, 0.8f + power * 2f, 9, color.Light(0.5f).Fade(0.9f));
            Add(Shape.Ring, x, y, 0.25f, 14, Theme.Cloth, grow: 0.07f + power * 0.13f);
            int spikes = 5 + (int)(power * 6);
            for (int i = 0; i < spikes; i++)
            {
                float a = angle + R(-70, 70), rad = a * (float)Math.PI / 180, v = 0.08f + power * 0.3f * R(0.5f, 1);
                Add(Shape.Triangle, x + (float)Math.Cos(rad) * 0.3f, y + (float)Math.Sin(rad) * 0.3f, 0.22f + power * 0.2f, 11 + (int)(power * 8), i % 2 == 0 ? Theme.Cloth : color, (float)Math.Cos(rad) * v, (float)Math.Sin(rad) * v, stretch: 3, rot: a - 90);
            }
            for (int i = 0; i < 4 + power * 10; i++) Add(Shape.Circle, x, y, R(0.05f, 0.13f), 22, color.Light(0.3f), R(-0.2f, 0.2f), R(-0.05f, 0.28f), gravity: 0.012f);
        }

        public void Block(float x, float y) { Add(Shape.Ring, x, y, 0.4f, 10, Theme.Blue.Light(0.5f), grow: 0.05f); for (int i = 0; i < 5; i++) Add(Shape.Rect, x, y, 0.12f, 12, Theme.Cloth, R(-0.15f, 0.15f), R(-0.1f, 0.15f), stretch: 2.4f, rot: R(0, 180)); }

        public void Parry(float x, float y)
        {
            Add(Shape.Glow, x, y, 2.6f, 14, Theme.Yellow.Fade(0.9f));
            for (int i = 0; i < 8; i++) { float a = i * 45, r = a * (float)Math.PI / 180; Add(Shape.Triangle, x + (float)Math.Cos(r) * 0.5f, y + (float)Math.Sin(r) * 0.5f, 0.3f, 16, Theme.Yellow.Light(0.4f), (float)Math.Cos(r) * 0.12f, (float)Math.Sin(r) * 0.12f, stretch: 3.4f, rot: a - 90); }
        }

        public void Dust(float x, float y, int amount) { for (int i = 0; i < amount; i++) Add(Shape.Circle, x + R(-0.3f, 0.3f), y + 0.08f, R(0.1f, 0.22f), 20, Theme.Cloth.Fade(0.75f), R(-0.07f, 0.07f), R(0.005f, 0.04f)); }
        public void Puff(float x, float y) => Add(Shape.Ring, x, y, 0.3f, 14, Theme.Cloth.Fade(0.9f), vy: -0.03f, grow: 0.05f);
        public void Trail(float x, float y, float size, Col c) => Add(Shape.Circle, x + R(-0.15f, 0.15f), y + R(-0.15f, 0.15f), size, 24, c);
        public void Flash(float x, float y, float size, Col c, int life = 12) => Add(Shape.Glow, x, y, size, life, c);

        public void Knockout(float x, float y, Col c)
        {
            // A column of light pointing back into the arena from the blast line.
            float a = (float)(Math.Atan2(3 - y, -x) * 180 / Math.PI), r = a * (float)Math.PI / 180;
            float px = (float)Math.Cos(r), py = (float)Math.Sin(r);
            for (int i = 0; i < 9; i++) Add(Shape.Rect, x + px * i * 1.6f, y + py * i * 1.6f, 2.9f - i * 0.3f, 30 - i, i % 2 == 0 ? Theme.Cloth : c, px * 0.05f, py * 0.05f, stretch: 0.62f, rot: a);
            for (int i = 0; i < 26; i++) { float q = (a + R(-38, 38)) * (float)Math.PI / 180, v = R(0.15f, 0.7f); Add(Shape.Rect, x, y, R(0.2f, 0.45f), 44, i % 3 == 0 ? Theme.Yellow : c, (float)Math.Cos(q) * v, (float)Math.Sin(q) * v, gravity: 0.004f, stretch: 1.6f, rot: R(0, 180), spin: R(-9, 9)); }
            Add(Shape.Glow, x, y, 9, 24, c.Light(0.5f));
        }
    }
}
