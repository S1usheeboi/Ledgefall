using System;
using System.Collections.Generic;

namespace Ledgefall.Client
{
    public enum Shape { Rect, Circle, Ring, Triangle, Glow, Fade, Mesh, Text }
    public enum Align { Left, Center, Right }

    public struct Col
    {
        public float R, G, B, A;
        public Col(float r, float g, float b, float a = 1) { R = r; G = g; B = b; A = a; }
        public static Col Hex(uint rgb, float a = 1) => new Col((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, a);
        public Col Fade(float a) => new Col(R, G, B, A * a);
        public Col Mix(Col o, float t) => new Col(R + (o.R - R) * t, G + (o.G - G) * t, B + (o.B - B) * t, A + (o.A - A) * t);
        public Col Dark(float t) => Mix(new Col(0.04f, 0.09f, 0.13f, A), t);
        public Col Light(float t) => Mix(new Col(1, 1, 1, A), t);
    }

    public struct DrawCmd
    {
        public Shape Shape;
        public float X, Y, W, H, Rotation;
        public Col Color;
        public string Text;
        public Align Align;
        public bool Bold;
        /// <summary>For meshes: the part of <see cref="DrawList.Verts"/> and <see cref="DrawList.Indices"/> to draw. Indices count from VertStart.</summary>
        public int VertStart, VertCount, IndexStart, IndexCount;
    }

    /// <summary>
    /// Everything on screen, in back-to-front order. Coordinates are a virtual 1920x1080 screen with the origin in
    /// the centre and Y up. The engine only has to draw these flat shapes and lit meshes, so the whole look of the game lives in
    /// plain C# and can be rendered in tests.
    /// </summary>
    public sealed partial class DrawList
    {
        public const float Width = 1920, Height = 1080;
        public readonly List<DrawCmd> Commands = new List<DrawCmd>(1024);
        public void Clear() { Commands.Clear(); VertCount = IndexCount = _count = 0; View(); Surface(); Detail = 1; Clip(); }

        private void Add(Shape s, float x, float y, float w, float h, float rot, Col c) =>
            Commands.Add(new DrawCmd { Shape = s, X = x, Y = y, W = w, H = h, Rotation = rot, Color = c });

        public void Rect(float x, float y, float w, float h, Col c, float rot = 0) => Add(Shape.Rect, x, y, w, h, rot, c);
        public void Circle(float x, float y, float r, Col c) => Add(Shape.Circle, x, y, r * 2, r * 2, 0, c);
        public void Ellipse(float x, float y, float w, float h, Col c, float rot = 0) => Add(Shape.Circle, x, y, w, h, rot, c);
        public void Ring(float x, float y, float r, Col c) => Add(Shape.Ring, x, y, r * 2, r * 2, 0, c);
        /// <summary>Isosceles triangle, pointing up before rotation, centred on its bounding box.</summary>
        public void Triangle(float x, float y, float w, float h, Col c, float rot = 0) => Add(Shape.Triangle, x, y, w, h, rot, c);
        public void Glow(float x, float y, float r, Col c) => Add(Shape.Glow, x, y, r * 2, r * 2, 0, c);
        /// <summary>Solid at the bottom, clear at the top. Rotate by 180 for the reverse.</summary>
        public void Fade(float x, float y, float w, float h, Col c, float rot = 0) => Add(Shape.Fade, x, y, w, h, rot, c);

        public void Capsule(float x1, float y1, float x2, float y2, float r, Col c)
        {
            float dx = x2 - x1, dy = y2 - y1, len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len > 0.5f) Rect((x1 + x2) / 2, (y1 + y2) / 2, len, r * 2, c, (float)(Math.Atan2(dy, dx) * 180 / Math.PI));
            Circle(x1, y1, r, c);
            Circle(x2, y2, r, c);
        }

        public void Line(float x1, float y1, float x2, float y2, float width, Col c)
        {
            float dx = x2 - x1, dy = y2 - y1;
            Rect((x1 + x2) / 2, (y1 + y2) / 2, (float)Math.Sqrt(dx * dx + dy * dy), width, c, (float)(Math.Atan2(dy, dx) * 180 / Math.PI));
        }

        /// <summary>Text centred vertically on y. Size is cap-to-descender height in virtual pixels.</summary>
        public void Text(string text, float x, float y, float size, Col c, Align align = Align.Center, bool bold = true)
        {
            if (string.IsNullOrEmpty(text)) return;
            Commands.Add(new DrawCmd { Shape = Shape.Text, X = x, Y = y, H = size, Color = c, Text = text, Align = align, Bold = bold });
        }
    }

    /// <summary>The interface palette, borrowed from maritime signal flags.</summary>
    public static class Theme
    {
        public static readonly Col Deep = Col.Hex(0x0B2F3A), Panel = Col.Hex(0x13495A), PanelLit = Col.Hex(0x1C6378);
        public static readonly Col Cloth = Col.Hex(0xF6F4EC), Muted = Col.Hex(0xA9C6CC), Ink = Col.Hex(0x08212A);
        public static readonly Col Yellow = Col.Hex(0xFFC629), Red = Col.Hex(0xE8412F), Blue = Col.Hex(0x2F7BE0), Green = Col.Hex(0x35B36B);
        public static readonly Col[] Players = { Red, Blue, Yellow, Green };
        public static Col Team(int team) => team >= 0 && team < 4 ? Players[team] : Col.Hex(0x8A6FB0);
    }
}
