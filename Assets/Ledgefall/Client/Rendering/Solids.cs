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
    /// <para>Calls only note down what to make, with its place in the buffers already known. <see cref="Build"/> then makes
    /// everything on several processor cores. The inner loops use plain numbers because Unity's script engine is slow
    /// with small structs.</para>
    /// </summary>
    public sealed partial class DrawList
    {
        public const float Focal = 1500;
        private const float Near = 900, Horizon = 300, Nearest = -Near * 0.9f;
        public Vert[] Verts = new Vert[32768];
        public int[] Indices = new int[131072];
        public int VertCount, IndexCount;

        private enum Kind { Ball, Loft, Block, Cone, Hoop }
        private struct Prim
        {
            public Kind Kind;
            public V3 A, B, U, V, W;
            public float U1, W1, U2, W2, Cap1, Cap2;
            public int Sides, Rings, VertAt, IndexAt, Base;
            public bool Faceted;
            public Col Color;
            public float Glow, Gloss, ViewX, ViewY, X1, X2, Y1, Y2;
        }
        private Prim[] _prims = new Prim[2048];
        private int _count, _first;
        private float _vx, _vy = Horizon, _glow, _gloss = 0.25f;
        private float _x1 = -1e9f, _x2 = 1e9f, _y1 = -1e9f, _y2 = 1e9f;

        /// <summary>The point that distant things shrink toward. The default suits whole scenes; portraits use their own centre.</summary>
        public void View(float x = 0, float y = Horizon) { _vx = x; _vy = y; }
        /// <summary>Surface of the following solids. Glow 1 ignores light; gloss adds a highlight.</summary>
        public void Surface(float glow = 0, float gloss = 0.25f) { _glow = glow; _gloss = gloss; }
        /// <summary>Keeps the following solids inside a rectangle, such as a portrait tile. No arguments lifts the limit.</summary>
        public void Clip() { _x1 = _y1 = -1e9f; _x2 = _y2 = 1e9f; }
        public void Clip(float x, float y, float w, float h) { _x1 = x - w / 2; _x2 = x + w / 2; _y1 = y - h / 2; _y2 = y + h / 2; }
        /// <summary>Roundness of the following solids. Scenery far away gets by with less.</summary>
        public float Detail = 1;
        private int Sides(float r) => Math.Max(6, Math.Min(32, (int)((6 + r * 0.26f) * Detail)));

        /// <summary>Where a point in space lands on the flat screen.</summary>
        public void Project(V3 p, out float x, out float y)
        {
            float f = Focal / (Focal + Math.Max(Nearest, p.Z));
            x = _vx + (p.X - _vx) * f;
            y = _vy + (p.Y - _vy) * f;
        }

        /// <summary>Notes down one solid. Anything wholly outside the screen is dropped here.</summary>
        private bool Open(Kind kind, V3 centre, float radius, Col c, int verts, int indices)
        {
            Project(centre, out float x, out float y);
            float r = radius * Focal / (Focal + Math.Max(Nearest, centre.Z - radius)) * 1.1f;
            if (x + r < -Width / 2 - 20 || x - r > Width / 2 + 20 || y + r < -Height / 2 - 20 || y - r > Height / 2 + 20) return false;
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
            if (_count == _prims.Length) Array.Resize(ref _prims, _count * 2);
            ref var p = ref _prims[_count++];
            p.Kind = kind; p.Color = c; p.Glow = _glow; p.Gloss = _gloss; p.ViewX = _vx; p.ViewY = _vy;
            p.X1 = _x1; p.X2 = _x2; p.Y1 = _y1; p.Y2 = _y2;
            p.VertAt = VertCount; p.IndexAt = IndexCount; p.Base = VertCount - _first;
            VertCount += verts;
            IndexCount += indices;
            return true;
        }

        private static float Max3(float a, float b, float c) => Math.Max(a, Math.Max(b, c));

        /// <summary>Ellipsoid. U, V and W are its three half-axes.</summary>
        public void Ball(V3 at, V3 u, V3 v, V3 w, Col c)
        {
            float r = Max3(u.Length, v.Length, w.Length);
            int sides = Sides(r), rings = sides / 2 + 1;
            if (!Open(Kind.Ball, at, r, c, sides * rings, (rings - 1) * sides * 6)) return;
            ref var p = ref _prims[_count - 1];
            p.A = at; p.U = u; p.V = v; p.W = w; p.Sides = sides; p.Rings = rings;
        }

        public void Ball(V3 at, float r, Col c) => Ball(at, new V3(r, 0), new V3(0, r), new V3(0, 0, r), c);

        /// <summary>
        /// A rounded column from a to b whose cross-section may be oval and may taper. U and W are unit directions across it,
        /// each with a radius at both ends. Caps give how far the ends bulge; 0 is flat.
        /// </summary>
        public void Loft(V3 a, V3 b, V3 u, V3 w, float u1, float w1, float u2, float w2, float cap1, float cap2, Col c)
        {
            float r = Math.Max(Math.Max(u1, w1), Math.Max(u2, w2));
            int sides = Sides(r), cap = sides >= 14 ? 4 : 3;
            if (!Open(Kind.Loft, (a + b) * 0.5f, (b - a).Length * 0.5f + r, c, cap * 2 * sides, (cap * 2 - 1) * sides * 6)) return;
            ref var p = ref _prims[_count - 1];
            p.A = a; p.B = b; p.U = u; p.W = w; p.U1 = Math.Max(0.01f, u1); p.W1 = Math.Max(0.01f, w1); p.U2 = Math.Max(0.01f, u2); p.W2 = Math.Max(0.01f, w2);
            p.Cap1 = cap1; p.Cap2 = cap2; p.Sides = sides; p.Rings = cap;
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
            if (!Open(Kind.Block, at, u.Length + v.Length + w.Length, c, 24, 132)) return;
            ref var p = ref _prims[_count - 1];
            p.A = at; p.U = u; p.V = v; p.W = w; p.Cap1 = bevel;
        }

        public void Block(V3 at, float w, float h, float depth, Col c, float bevel = 3) => Block(at, new V3(w / 2, 0), new V3(0, h / 2), new V3(0, 0, depth / 2), c, bevel);

        /// <summary>Spike from an oval base to a point. Few sides give a faceted crystal or roof.</summary>
        public void Cone(V3 foot, V3 tip, V3 u, V3 w, Col c, int sides = 0)
        {
            bool faceted = sides > 0;
            float r = Math.Max(u.Length, w.Length);
            if (!faceted) sides = Sides(r);
            if (!Open(Kind.Cone, (foot + tip) * 0.5f, (tip - foot).Length * 0.5f + r, c, sides * 4, sides * 6)) return;
            ref var p = ref _prims[_count - 1];
            p.A = foot; p.B = tip; p.U = u; p.W = w; p.Sides = sides; p.Faceted = faceted;
        }

        public void Cone(V3 foot, V3 tip, float r, Col c, int sides = 0) { Across(tip - foot, out V3 u, out V3 w); Cone(foot, tip, u * r, w * r, c, sides); }

        /// <summary>Ring. U and V are radius directions of the circle, r the thickness.</summary>
        public void Hoop(V3 at, V3 u, V3 v, float r, Col c)
        {
            float size = Math.Max(u.Length, v.Length);
            int sides = Math.Max(9, Math.Min(28, 9 + (int)(size * 0.22f)));
            const int tube = 5;
            if (!Open(Kind.Hoop, at, size + r, c, sides * tube, sides * tube * 6)) return;
            ref var p = ref _prims[_count - 1];
            p.A = at; p.U = u; p.V = v; p.U1 = r; p.Sides = sides; p.Rings = tube;
        }

        // ---- Making the meshes ----

        private static readonly int Workers = Math.Max(1, Math.Min(6, Environment.ProcessorCount - 1));
        private readonly int[] _split = new int[Workers + 1];
        private Action<int> _work;

        /// <summary>Fills the buffers for everything noted down since <see cref="Clear"/>. Call once, before drawing.</summary>
        public void Build()
        {
            if (Verts.Length < VertCount) Verts = new Vert[VertCount * 3 / 2];
            if (Indices.Length < IndexCount) Indices = new int[IndexCount * 3 / 2];
            if (Workers == 1 || VertCount < 4000) { for (int i = 0; i < _count; i++) Make(ref _prims[i]); _count = 0; return; }
            // Even shares of corners, not of shapes.
            int at = 0;
            for (int w = 1; w < Workers; w++) { int goal = (int)((long)VertCount * w / Workers); while (at < _count && _prims[at].VertAt < goal) at++; _split[w] = at; }
            _split[Workers] = _count;
            if (_work == null) _work = w => { for (int i = _split[w]; i < _split[w + 1]; i++) Make(ref _prims[i]); };
            System.Threading.Tasks.Parallel.For(0, Workers, _work);
            _count = 0;
        }

        private void Make(ref Prim p)
        {
            switch (p.Kind)
            {
                case Kind.Ball: MakeBall(ref p); break;
                case Kind.Loft: MakeLoft(ref p); break;
                case Kind.Block: MakeBlock(ref p); break;
                case Kind.Cone: MakeCone(ref p); break;
                default: MakeHoop(ref p); break;
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        private static void Put(ref Vert v, ref Prim p, float x, float y, float z, float nx, float ny, float nz)
        {
            float f = Focal / (Focal + (z < Nearest ? Nearest : z));
            x = p.ViewX + (x - p.ViewX) * f;
            y = p.ViewY + (y - p.ViewY) * f;
            v.X = x < p.X1 ? p.X1 : x > p.X2 ? p.X2 : x;
            v.Y = y < p.Y1 ? p.Y1 : y > p.Y2 ? p.Y2 : y;
            z += Near;
            if (z < 0) z = 0;
            v.Z = z / (z + 1600);
            float l = nx * nx + ny * ny + nz * nz;
            l = l < 1e-18f ? 0 : 1 / (float)Math.Sqrt(l);
            v.NX = nx * l; v.NY = ny * l; v.NZ = nz * l;
            v.R = p.Color.R; v.G = p.Color.G; v.B = p.Color.B; v.A = p.Color.A;
            v.Glow = p.Glow; v.Gloss = p.Gloss;
        }

        private static readonly float[][] Sines = new float[33][], Cosines = new float[33][];
        static DrawList()
        {
            for (int n = 3; n <= 32; n++)
            {
                Sines[n] = new float[n]; Cosines[n] = new float[n];
                for (int i = 0; i < n; i++) { Sines[n][i] = (float)Math.Sin(i * 2 * Math.PI / n); Cosines[n][i] = (float)Math.Cos(i * 2 * Math.PI / n); }
            }
        }

        private void Stitch(ref Prim p, int rings, int sides)
        {
            var ix = Indices;
            int at = p.IndexAt;
            for (int k = 0; k + 1 < rings; k++)
                for (int i = 0, a = p.Base + k * sides; i < sides; i++)
                {
                    int j = i + 1 == sides ? 0 : i + 1;
                    ix[at] = a + i; ix[at + 1] = a + j; ix[at + 2] = a + j + sides;
                    ix[at + 3] = a + i; ix[at + 4] = a + j + sides; ix[at + 5] = a + i + sides;
                    at += 6;
                }
        }

        private static float Square(V3 v) => Math.Max(1e-6f, v.X * v.X + v.Y * v.Y + v.Z * v.Z);

        private void MakeBall(ref Prim p)
        {
            var verts = Verts;
            int sides = p.Sides, rings = p.Rings, at = p.VertAt;
            float[] sin = Sines[sides], cos = Cosines[sides];
            float ux = p.U.X, uy = p.U.Y, uz = p.U.Z, wx = p.W.X, wy = p.W.Y, wz = p.W.Z;
            float iu = 1 / Square(p.U), iv = 1 / Square(p.V), iw = 1 / Square(p.W);
            for (int k = 0; k < rings; k++)
            {
                double phi = Math.PI * k / (rings - 1) - Math.PI / 2;
                float cp = (float)Math.Cos(phi), sp = (float)Math.Sin(phi), vx = p.V.X * sp, vy = p.V.Y * sp, vz = p.V.Z * sp;
                float bx = p.A.X + vx, by = p.A.Y + vy, bz = p.A.Z + vz;
                vx *= iv; vy *= iv; vz *= iv;
                for (int i = 0; i < sides; i++)
                {
                    float c = cos[i] * cp, s = sin[i] * cp, cu = c * iu, sw = s * iw;
                    Put(ref verts[at++], ref p, bx + ux * c + wx * s, by + uy * c + wy * s, bz + uz * c + wz * s, ux * cu + wx * sw + vx, uy * cu + wy * sw + vy, uz * cu + wz * sw + vz);
                }
            }
            Stitch(ref p, rings, sides);
        }

        private void MakeLoft(ref Prim p)
        {
            var verts = Verts;
            int sides = p.Sides, capRings = p.Rings, at = p.VertAt;
            float[] sin = Sines[sides], cos = Cosines[sides];
            float tx = p.B.X - p.A.X, ty = p.B.Y - p.A.Y, tz = p.B.Z - p.A.Z, len = Math.Max(0.01f, (float)Math.Sqrt(tx * tx + ty * ty + tz * tz));
            tx /= len; ty /= len; tz /= len;
            float slope = (p.U1 - p.U2 + p.W1 - p.W2) * 0.5f / len;
            for (int end = 0; end < 2; end++)
            {
                V3 o = end == 0 ? p.A : p.B;
                float ru = end == 0 ? p.U1 : p.U2, rw = end == 0 ? p.W1 : p.W2, cap = end == 0 ? p.Cap1 : p.Cap2, sign = end == 0 ? -1 : 1;
                for (int k = 0; k < capRings; k++)
                {
                    int q = end == 0 ? k : capRings - 1 - k; // 0 is the pole, the last is where the side begins.
                    bool side = q == capRings - 1;
                    float s, up, tip, nu, nw;
                    if (cap > 0) { double phi = Math.PI / 2 * q / (capRings - 1); s = (float)Math.Sin(phi); up = (float)Math.Cos(phi); tip = sign * up / cap; nu = s / ru; nw = s / rw; }
                    else { s = q == 0 ? 0 : 1; up = 0; tip = sign; nu = nw = 0; }
                    if (side) { nu = 1 / ru; nw = 1 / rw; tip = slope / Math.Max(ru, rw); }
                    float push = sign * Math.Max(0, cap) * up, ox = o.X + tx * push, oy = o.Y + ty * push, oz = o.Z + tz * push, su = s * ru, sw = s * rw;
                    for (int i = 0; i < sides; i++)
                    {
                        float c = cos[i], d = sin[i], a = c * su, b = d * sw, na = c * nu, nb = d * nw;
                        Put(ref verts[at++], ref p, ox + p.U.X * a + p.W.X * b, oy + p.U.Y * a + p.W.Y * b, oz + p.U.Z * a + p.W.Z * b,
                            p.U.X * na + p.W.X * nb + tx * tip, p.U.Y * na + p.W.Y * nb + ty * tip, p.U.Z * na + p.W.Z * nb + tz * tip);
                    }
                }
            }
            Stitch(ref p, capRings * 2, sides);
        }

        private static readonly int[] BlockIndices = BuildBlockIndices();
        private static int[] BuildBlockIndices()
        {
            // Vertex index = corner * 3 + axis of the face it belongs to. Bits of corner pick the sign on each axis.
            var list = new System.Collections.Generic.List<int>();
            void Quad(int a, int b, int c, int d) { list.AddRange(new[] { a, b, c, a, c, d }); }
            for (int f = 0; f < 3; f++)
            {
                int a = 1 << (f + 1) % 3, b = 1 << (f + 2) % 3, g = (f + 1) % 3, k = (f + 2) % 3;
                for (int side = 0; side < 2; side++) { int o = side << f; Quad(o * 3 + f, (o | a) * 3 + f, (o | a | b) * 3 + f, (o | b) * 3 + f); }
                // Edges that run along axis f join the two other faces.
                for (int e = 0; e < 4; e++) { int o = ((e & 1) << g) | ((e >> 1) << k), q = o | 1 << f; Quad(o * 3 + g, q * 3 + g, q * 3 + k, o * 3 + k); }
            }
            for (int corner = 0; corner < 8; corner++) { list.Add(corner * 3); list.Add(corner * 3 + 1); list.Add(corner * 3 + 2); }
            return list.ToArray();
        }

        private void MakeBlock(ref Prim p)
        {
            float bevel = p.Cap1;
            float iu = Math.Max(0.2f, 1 - bevel / Math.Max(0.001f, p.U.Length)), iv = Math.Max(0.2f, 1 - bevel / Math.Max(0.001f, p.V.Length)), iw = Math.Max(0.2f, 1 - bevel / Math.Max(0.001f, p.W.Length));
            int at = p.VertAt;
            for (int corner = 0; corner < 8; corner++)
            {
                float su = (corner & 1) == 0 ? -1 : 1, sv = (corner & 2) == 0 ? -1 : 1, sw = (corner & 4) == 0 ? -1 : 1;
                for (int f = 0; f < 3; f++)
                {
                    float a = f == 0 ? su : su * iu, b = f == 1 ? sv : sv * iv, c = f == 2 ? sw : sw * iw;
                    V3 n = f == 0 ? p.U : f == 1 ? p.V : p.W;
                    float s = f == 0 ? su : f == 1 ? sv : sw;
                    Put(ref Verts[at++], ref p, p.A.X + p.U.X * a + p.V.X * b + p.W.X * c, p.A.Y + p.U.Y * a + p.V.Y * b + p.W.Y * c, p.A.Z + p.U.Z * a + p.V.Z * b + p.W.Z * c, n.X * s, n.Y * s, n.Z * s);
                }
            }
            for (int i = 0; i < BlockIndices.Length; i++) Indices[p.IndexAt + i] = p.Base + BlockIndices[i];
        }

        private void MakeCone(ref Prim p)
        {
            int sides = p.Sides, at = p.VertAt, ix = p.IndexAt;
            float[] sin = Sines[sides], cos = Cosines[sides];
            V3 axis = p.B - p.A;
            float lean = Math.Max(p.U.Length, p.W.Length) / Math.Max(0.01f, axis.Length);
            V3 up = axis.Unit * lean;
            for (int i = 0; i < sides; i++)
            {
                int j = i + 1 == sides ? 0 : i + 1, s = p.Base + i * 4;
                V3 ra = p.U * cos[i] + p.W * sin[i], rb = p.U * cos[j] + p.W * sin[j], a = p.A + ra, b = p.A + rb;
                V3 flat = V3.Cross(b - a, p.B - a);
                if (V3.Dot(flat, ra + rb) < 0) flat = flat * -1;
                V3 na = p.Faceted ? flat : ra.Unit + up, nb = p.Faceted ? flat : rb.Unit + up;
                Put(ref Verts[at++], ref p, a.X, a.Y, a.Z, na.X, na.Y, na.Z);
                Put(ref Verts[at++], ref p, b.X, b.Y, b.Z, nb.X, nb.Y, nb.Z);
                Put(ref Verts[at++], ref p, p.B.X, p.B.Y, p.B.Z, flat.X, flat.Y, flat.Z);
                Put(ref Verts[at++], ref p, p.A.X, p.A.Y, p.A.Z, -axis.X, -axis.Y, -axis.Z);
                Indices[ix++] = s; Indices[ix++] = s + 1; Indices[ix++] = s + 2;
                Indices[ix++] = s; Indices[ix++] = s + 1; Indices[ix++] = s + 3;
            }
        }

        private void MakeHoop(ref Prim p)
        {
            int sides = p.Sides, tube = p.Rings, at = p.VertAt, ix = p.IndexAt;
            float[] sin = Sines[sides], cos = Cosines[sides], ts = Sines[tube], tc = Cosines[tube];
            V3 axis = V3.Cross(p.U, p.V).Unit;
            float r = p.U1;
            for (int i = 0; i < sides; i++)
            {
                V3 o = p.U * cos[i] + p.V * sin[i], dir = o.Unit;
                float cx = p.A.X + o.X, cy = p.A.Y + o.Y, cz = p.A.Z + o.Z;
                for (int k = 0; k < tube; k++)
                {
                    float nx = dir.X * tc[k] + axis.X * ts[k], ny = dir.Y * tc[k] + axis.Y * ts[k], nz = dir.Z * tc[k] + axis.Z * ts[k];
                    Put(ref Verts[at++], ref p, cx + nx * r, cy + ny * r, cz + nz * r, nx, ny, nz);
                }
            }
            for (int i = 0; i < sides; i++)
                for (int k = 0; k < tube; k++)
                {
                    int a = p.Base + i * tube, b = p.Base + (i + 1) % sides * tube, n = (k + 1) % tube;
                    Indices[ix++] = a + k; Indices[ix++] = a + n; Indices[ix++] = b + n;
                    Indices[ix++] = a + k; Indices[ix++] = b + n; Indices[ix++] = b + k;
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
