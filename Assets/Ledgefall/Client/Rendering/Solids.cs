using System;

namespace Ledgefall.Client
{
    /// <summary>A point or direction in virtual pixels. X right, Y up, Z away from the player. Z = 0 is the plane the fight happens on.</summary>
    public struct V3
    {
        public float X, Y, Z;
        public V3(float x, float y, float z = 0) { X = x; Y = y; Z = z; }
        public static V3 operator +(V3 a, V3 b) => new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static V3 operator -(V3 a, V3 b) => new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static V3 operator *(V3 a, float s) => new V3(a.X * s, a.Y * s, a.Z * s);
        public static float Dot(V3 a, V3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        public static V3 Cross(V3 a, V3 b) => new V3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        public float Length => (float)Math.Sqrt(X * X + Y * Y + Z * Z);
        public V3 Unit { get { float l = Length; return l < 1e-6f ? new V3(0, 1, 0) : this * (1 / l); } }
    }

    /// <summary>One mesh corner. The layout is read directly by the graphics card: position, normal, colour, glow and gloss.</summary>
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    public struct Vert { public float X, Y, Z, NX, NY, NZ, R, G, B, A, Glow, Gloss; }

    /// <summary>
    /// Solid, lit shapes. Consecutive solids join into one mesh command, hide each other correctly by depth, and take
    /// their place in the back-to-front order like any flat shape. Perspective is applied here, leaving Z = 0 exactly
    /// where flat shapes are, so the picture always matches the hitboxes.
    /// </summary>
    public sealed partial class DrawList
    {
        public const float Focal = 1500;
        private const float Near = 900, Horizon = 300;
        public Vert[] Verts = new Vert[16384];
        public int[] Indices = new int[65536];
        public int VertCount, IndexCount;
        private int _first;
        private float _vx, _vy = Horizon;
        private Col _c;
        private float _glow, _gloss = 0.25f;

        /// <summary>The point that distant things shrink toward. The default suits whole scenes; portraits use their own centre.</summary>
        public void View(float x = 0, float y = Horizon) { _vx = x; _vy = y; }

        /// <summary>Surface of the following solids. Glow 1 ignores light; gloss adds a highlight.</summary>
        public void Surface(float glow = 0, float gloss = 0.25f) { _glow = glow; _gloss = gloss; }

        /// <summary>Where a point in space lands on the flat screen.</summary>
        public void Project(V3 p, out float x, out float y)
        {
            float f = Focal / (Focal + Math.Max(-Near * 0.9f, p.Z));
            x = _vx + (p.X - _vx) * f;
            y = _vy + (p.Y - _vy) * f;
        }

        private void Open(Col c, int verts, int indices)
        {
            _c = c;
            int n = Commands.Count;
            if (n == 0 || Commands[n - 1].Shape != Shape.Mesh)
            {
                _first = VertCount;
                Commands.Add(new DrawCmd { Shape = Shape.Mesh, Color = new Col(1, 1, 1), VertStart = VertCount, IndexStart = IndexCount });
                n++;
            }
            var cmd = Commands[n - 1];
            cmd.VertCount += verts;
            cmd.IndexCount += indices;
            Commands[n - 1] = cmd;
            if (VertCount + verts > Verts.Length) Array.Resize(ref Verts, Math.Max(Verts.Length * 2, VertCount + verts));
            if (IndexCount + indices > Indices.Length) Array.Resize(ref Indices, Math.Max(Indices.Length * 2, IndexCount + indices));
        }

        private int Next => VertCount - _first;

        private float _x1 = -1e9f, _x2 = 1e9f, _y1 = -1e9f, _y2 = 1e9f;
        /// <summary>Keeps the following solids inside a rectangle, such as a portrait tile. No arguments lifts the limit.</summary>
        public void Clip() { _x1 = _y1 = -1e9f; _x2 = _y2 = 1e9f; }
        public void Clip(float x, float y, float w, float h) { _x1 = x - w / 2; _x2 = x + w / 2; _y1 = y - h / 2; _y2 = y + h / 2; }

        private void Put(V3 p, V3 n)
        {
            Project(p, out float x, out float y);
            x = Math.Max(_x1, Math.Min(_x2, x));
            y = Math.Max(_y1, Math.Min(_y2, y));
            float z = Math.Max(0, p.Z + Near);
            float l = (float)Math.Sqrt(n.X * n.X + n.Y * n.Y + n.Z * n.Z);
            l = l < 1e-9f ? 0 : 1 / l;
            ref var v = ref Verts[VertCount++];
            v.X = x; v.Y = y; v.Z = z / (z + 1600);
            v.NX = n.X * l; v.NY = n.Y * l; v.NZ = n.Z * l;
            v.R = _c.R; v.G = _c.G; v.B = _c.B; v.A = _c.A;
            v.Glow = _glow; v.Gloss = _gloss;
        }

        private void Tri(int a, int b, int c) { Indices[IndexCount++] = a; Indices[IndexCount++] = b; Indices[IndexCount++] = c; }
        private void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }

        private static readonly float[][] Sines = new float[33][], Cosines = new float[33][];
        static DrawList()
        {
            for (int n = 3; n <= 32; n++)
            {
                Sines[n] = new float[n]; Cosines[n] = new float[n];
                for (int i = 0; i < n; i++) { Sines[n][i] = (float)Math.Sin(i * 2 * Math.PI / n); Cosines[n][i] = (float)Math.Cos(i * 2 * Math.PI / n); }
            }
        }

        /// <summary>Roundness of the following solids. Scenery far away gets by with less.</summary>
        public float Detail = 1;
        private int Sides(float r) => Math.Max(6, Math.Min(32, (int)((6 + r * 0.3f) * Detail)));

        private void Stitch(int start, int rings, int sides)
        {
            for (int k = 0; k + 1 < rings; k++)
                for (int i = 0; i < sides; i++)
                {
                    int j = i + 1 == sides ? 0 : i + 1, a = start + k * sides, b = a + sides;
                    Quad(a + i, a + j, b + j, b + i);
                }
        }

        /// <summary>Ellipsoid. U, V and W are its three half-axes.</summary>
        public void Ball(V3 at, V3 u, V3 v, V3 w, Col c)
        {
            float lu = Math.Max(1e-3f, u.Length), lv = Math.Max(1e-3f, v.Length), lw = Math.Max(1e-3f, w.Length);
            int sides = Sides(Math.Max(lu, Math.Max(lv, lw))), rings = sides / 2 + 2;
            Open(c, sides * rings, (rings - 1) * sides * 6);
            V3 nu = u * (1 / (lu * lu)), nv = v * (1 / (lv * lv)), nw = w * (1 / (lw * lw));
            int start = Next;
            float[] sin = Sines[sides], cos = Cosines[sides];
            for (int k = 0; k < rings; k++)
            {
                double phi = Math.PI * k / (rings - 1) - Math.PI / 2;
                float cp = (float)Math.Cos(phi), sp = (float)Math.Sin(phi);
                for (int i = 0; i < sides; i++)
                    Put(at + u * (cos[i] * cp) + w * (sin[i] * cp) + v * sp, nu * (cos[i] * cp) + nw * (sin[i] * cp) + nv * sp);
            }
            Stitch(start, rings, sides);
        }

        public void Ball(V3 at, float r, Col c) => Ball(at, new V3(r, 0), new V3(0, r), new V3(0, 0, r), c);

        /// <summary>
        /// A rounded column from a to b whose cross-section may be oval and may taper. U and W are unit directions across it,
        /// each with a radius at both ends. Caps give how far the ends bulge; 0 is flat.
        /// </summary>
        public void Loft(V3 a, V3 b, V3 u, V3 w, float u1, float w1, float u2, float w2, float cap1, float cap2, Col c)
        {
            V3 axis = b - a;
            float len = Math.Max(0.01f, axis.Length);
            V3 t = axis * (1 / len);
            int sides = Sides(Math.Max(Math.Max(u1, w1), Math.Max(u2, w2)));
            const int capRings = 4;
            int rings = capRings * 2;
            Open(c, rings * sides, (rings - 1) * sides * 6);
            int start = Next;
            float[] sin = Sines[sides], cos = Cosines[sides];
            float slope = (u1 - u2 + w1 - w2) * 0.5f / len;
            for (int end = 0; end < 2; end++)
            {
                V3 at = end == 0 ? a : b;
                float ru = Math.Max(0.01f, end == 0 ? u1 : u2), rw = Math.Max(0.01f, end == 0 ? w1 : w2), cap = end == 0 ? cap1 : cap2, sign = end == 0 ? -1 : 1;
                for (int k = 0; k < capRings; k++)
                {
                    int q = end == 0 ? k : capRings - 1 - k; // 0 is the pole, 3 is where the side begins.
                    float s, up; V3 tip;
                    if (cap > 0) { double phi = Math.PI / 2 * q / (capRings - 1); s = (float)Math.Sin(phi); up = (float)Math.Cos(phi); tip = t * (sign * up / cap); }
                    else { s = q == 0 ? 0 : 1; up = 0; tip = q < capRings - 1 ? t * sign * 1000 : new V3(); }
                    for (int i = 0; i < sides; i++)
                    {
                        V3 n = u * (cos[i] * s / ru) + w * (sin[i] * s / rw) + tip;
                        if (q == capRings - 1) n = u * (cos[i] / ru) + w * (sin[i] / rw) + t * (slope / Math.Max(ru, rw));
                        Put(at + u * (cos[i] * s * ru) + w * (sin[i] * s * rw) + t * (sign * cap * up), n);
                    }
                }
            }
            Stitch(start, rings, sides);
        }

        private static void Across(V3 axis, out V3 u, out V3 w)
        {
            V3 t = axis.Unit;
            u = V3.Cross(t, Math.Abs(t.Z) > 0.8f ? new V3(0, 1, 0) : new V3(0, 0, 1)).Unit;
            w = V3.Cross(t, u);
        }

        /// <summary>Round limb with its own radius at each end.</summary>
        public void Tube(V3 a, V3 b, float r1, float r2, Col c) { Across(b - a, out V3 u, out V3 w); Loft(a, b, u, w, r1, r1, r2, r2, r1, r2, c); }
        /// <summary>Flat-ended cylinder or cut cone.</summary>
        public void Drum(V3 a, V3 b, float r1, float r2, Col c) { Across(b - a, out V3 u, out V3 w); Loft(a, b, u, w, r1, r1, r2, r2, 0, 0, c); }

        /// <summary>Box with softened edges. U, V and W are half-sizes along its own axes.</summary>
        public void Block(V3 at, V3 u, V3 v, V3 w, Col c, float bevel = 3)
        {
            Open(c, 24, 132);
            int start = Next;
            V3[] h = _half;
            h[0] = u; h[1] = v; h[2] = w;
            for (int axis = 0; axis < 3; axis++)
            {
                float l = Math.Max(0.001f, h[axis].Length);
                _in[axis] = Math.Max(0.2f, 1 - bevel / l);
            }
            // Vertex index = corner * 3 + axis of the face it belongs to. Bits of corner pick the sign on each axis.
            for (int corner = 0; corner < 8; corner++)
                for (int f = 0; f < 3; f++)
                {
                    V3 p = at, n = new V3();
                    for (int axis = 0; axis < 3; axis++)
                    {
                        float s = (corner >> axis & 1) == 0 ? -1 : 1;
                        p += h[axis] * (s * (axis == f ? 1 : _in[axis]));
                        if (axis == f) n = h[axis] * s;
                    }
                    Put(p, n);
                }
            for (int f = 0; f < 3; f++)
            {
                int a = 1 << (f + 1) % 3, b = 1 << (f + 2) % 3;
                for (int side = 0; side < 2; side++) { int o = side << f; Quad(start + o * 3 + f, start + (o | a) * 3 + f, start + (o | a | b) * 3 + f, start + (o | b) * 3 + f); }
                // Edges that run along axis f join the two other faces.
                int g = (f + 1) % 3, k = (f + 2) % 3;
                for (int e = 0; e < 4; e++)
                {
                    int o = ((e & 1) << g) | ((e >> 1) << k), q = o | 1 << f;
                    Quad(start + o * 3 + g, start + q * 3 + g, start + q * 3 + k, start + o * 3 + k);
                }
            }
            for (int corner = 0; corner < 8; corner++) Tri(start + corner * 3, start + corner * 3 + 1, start + corner * 3 + 2);
        }
        private readonly V3[] _half = new V3[3];
        private readonly float[] _in = new float[3];

        public void Block(V3 at, float w, float h, float depth, Col c, float bevel = 3) => Block(at, new V3(w / 2, 0), new V3(0, h / 2), new V3(0, 0, depth / 2), c, bevel);

        /// <summary>Spike from an oval base to a point. Few sides give a faceted crystal or roof.</summary>
        public void Cone(V3 foot, V3 tip, V3 u, V3 w, Col c, int sides = 0)
        {
            bool faceted = sides > 0;
            if (!faceted) sides = Sides(Math.Max(u.Length, w.Length));
            Open(c, sides * 4, sides * 6);
            float[] sin = Sines[sides], cos = Cosines[sides];
            V3 axis = tip - foot;
            float shift = faceted ? 0.5f : 0;
            for (int i = 0; i < sides; i++)
            {
                int j = i + 1 == sides ? 0 : i + 1, s = Next;
                V3 a = foot + u * cos[i] + w * sin[i], b = foot + u * cos[j] + w * sin[j];
                V3 flat = V3.Cross(b - a, tip - a);
                if (V3.Dot(flat, (a + b) * 0.5f - foot) < 0) flat = flat * -1;
                if (faceted) { Put(a, flat); Put(b, flat); Put(tip, flat); }
                else
                {
                    float lean = Math.Max(u.Length, w.Length) / Math.Max(0.01f, axis.Length);
                    V3 up = axis.Unit * lean;
                    Put(a, (a - foot).Unit + up); Put(b, (b - foot).Unit + up); Put(tip, flat);
                }
                Put(foot, axis * -1);
                Tri(s, s + 1, s + 2);
                Tri(s, s + 1, s + 3);
            }
        }

        public void Cone(V3 foot, V3 tip, float r, Col c, int sides = 0) { Across(tip - foot, out V3 u, out V3 w); Cone(foot, tip, u * r, w * r, c, sides); }

        /// <summary>Ring. U and V are radius directions of the circle, r the thickness.</summary>
        public void Hoop(V3 at, V3 u, V3 v, float r, Col c)
        {
            int sides = Math.Max(10, Math.Min(28, 10 + (int)(u.Length * 0.25f))), tube = 6;
            Open(c, sides * tube, sides * tube * 6);
            int start = Next;
            V3 axis = V3.Cross(u, v).Unit;
            for (int i = 0; i < sides; i++)
            {
                V3 o = u * Cosines[sides][i] + v * Sines[sides][i], dir = o.Unit;
                for (int k = 0; k < tube; k++) { V3 n = dir * Cosines[tube][k] + axis * Sines[tube][k]; Put(at + o + n * r, n); }
            }
            for (int i = 0; i < sides; i++)
                for (int k = 0; k < tube; k++)
                {
                    int a = start + i * tube, b = start + (i + 1) % sides * tube, n = (k + 1) % tube;
                    Quad(a + k, a + n, b + n, b + k);
                }
        }

        /// <summary>How a lit surface looks. The Unity shader does the same arithmetic per pixel; the preview tool calls this.</summary>
        public static Col Light(in Vert v)
        {
            float l = (float)Math.Sqrt(v.NX * v.NX + v.NY * v.NY + v.NZ * v.NZ), x = v.NX / l, y = v.NY / l, z = v.NZ / l;
            float d = Math.Max(0, Math.Min(1, (x * -0.424f + y * 0.707f + z * -0.566f) * 0.5f + 0.5f));
            d = d * d * (3 - 2 * d);
            float edge = 1 - Math.Max(0, Math.Min(1, -z)), rim = edge * edge * edge * (0.5f + 0.5f * y) * 0.13f;
            float h = Math.Max(0, x * -0.24f + y * 0.4f + z * -0.885f), shine = (float)Math.Pow(h, 42) * v.Gloss;
            float glow = v.Glow, add = (rim + shine) * (1 - glow);
            float R(float c, float dark, float lit) => c * (dark + (lit - dark) * d) * (1 - glow) + c * glow + add;
            return new Col(R(v.R, 0.40f, 1.10f), R(v.G, 0.46f, 1.07f), R(v.B, 0.62f, 1.00f), v.A);
        }
    }
}
