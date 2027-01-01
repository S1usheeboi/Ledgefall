using System.Collections.Generic;
using Ledgefall.Client;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ledgefall.UnityHost
{
    /// <summary>Draws a DrawList with pooled sprites, text and lit meshes. 100 virtual pixels = 1 Unity unit.
    /// Each mesh gets its own slice of depth in front of everything drawn before it, so the list's order always holds
    /// while the solids inside one mesh hide each other properly.</summary>
    public sealed class ShapeRenderer
    {
        private const float Px = 0.01f;
        private readonly Transform _root;
        private readonly Sprite[] _shapes = new Sprite[(int)Shape.Mesh];
        private readonly List<SpriteRenderer> _sprites = new List<SpriteRenderer>();
        private readonly List<TextMesh> _texts = new List<TextMesh>();
        private readonly List<MeshRenderer> _textRenderers = new List<MeshRenderer>();
        private readonly List<Mesh> _meshes = new List<Mesh>();
        private readonly List<MeshRenderer> _meshRenderers = new List<MeshRenderer>();
        private readonly Material _solid;
        private int _shownMeshes;
        private const float NearZ = -5, FarZ = 85; // Flat shapes sit at NearZ, solids behind them.
        private const MeshUpdateFlags Quick = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontResetBoneBounds | MeshUpdateFlags.DontNotifyMeshUsers;
        private static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2)
        };
        private readonly Font _font;
        private int _shownSprites, _shownTexts;
        private float _pixels = 1;
        private static readonly int[] GlyphSizes = { 12, 16, 20, 24, 32, 40, 48, 64, 80, 96, 128, 160, 200, 256 };

        public ShapeRenderer(Transform root)
        {
            _root = root;
            var shader = Resources.Load<Shader>("LedgefallSolid");
            if (shader == null || !shader.isSupported) { Debug.LogError("The solid shader is missing; using flat colours."); shader = Shader.Find("Sprites/Default"); }
            _solid = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            const int n = 256;
            _shapes[(int)Shape.Rect] = Make(4, (x, y) => 1);
            _shapes[(int)Shape.Circle] = Make(n, (x, y) => Edge(0.5f - Mathf.Sqrt(x * x + y * y), n));
            _shapes[(int)Shape.Ring] = Make(n, (x, y) => { float r = Mathf.Sqrt(x * x + y * y); return Mathf.Min(Edge(0.5f - r, n), Edge(r - 0.43f, n)); });
            _shapes[(int)Shape.Triangle] = Make(n, (x, y) => Edge(((0.5f - y) * 0.5f - Mathf.Abs(x)) * 0.894f, n));
            _shapes[(int)Shape.Glow] = Make(128, (x, y) => { float v = Mathf.Max(0, 1 - 2 * Mathf.Sqrt(x * x + y * y)); return v * v; });
            _shapes[(int)Shape.Fade] = Make(128, (x, y) => 0.5f - y);
        }

        private static float Edge(float distance, int size) => Mathf.Clamp01(distance * size);

        private static Sprite Make(int size, System.Func<float, float, float> alpha)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, size > 4) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(alpha((x + 0.5f) / size - 0.5f, (y + 0.5f) / size - 0.5f))));
            t.SetPixels32(pixels);
            t.Apply(true, true);
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size, 0, SpriteMeshType.FullRect);
        }

        /// <param name="pixels">Real screen pixels per virtual pixel, used to pick glyph sizes.</param>
        public void Draw(DrawList list, float pixels)
        {
            _pixels = pixels;
            int sprites = 0, texts = 0, meshes = 0, total = 0;
            var commands = list.Commands;
            for (int i = 0; i < commands.Count; i++) if (commands[i].Shape == Shape.Mesh) total++;
            for (int i = 0; i < commands.Count; i++)
            {
                var c = commands[i];
                if (c.Color.A <= 0.003f) continue;
                if (c.Shape == Shape.Text) DrawText(c, texts++, i);
                else if (c.Shape == Shape.Mesh) { DrawMesh(list, c, meshes, total, i); meshes++; }
                else DrawShape(c, sprites++, i);
            }
            for (int i = sprites; i < _shownSprites; i++) _sprites[i].enabled = false;
            for (int i = texts; i < _shownTexts; i++) _textRenderers[i].enabled = false;
            _shownSprites = sprites;
            _shownTexts = texts;
            for (int i = meshes; i < _shownMeshes; i++) _meshRenderers[i].enabled = false;
            _shownMeshes = meshes;
        }

        private void DrawShape(in DrawCmd c, int index, int order)
        {
            if (index == _sprites.Count)
            {
                var go = new GameObject("Shape");
                go.transform.SetParent(_root, false);
                _sprites.Add(go.AddComponent<SpriteRenderer>());
            }
            var r = _sprites[index];
            float w = c.W * Px, h = c.H * Px;
            r.sprite = _shapes[(int)c.Shape];
            r.color = new Color(c.Color.R, c.Color.G, c.Color.B, c.Color.A);
            r.sortingOrder = order;
            r.enabled = true;
            var t = r.transform;
            t.localPosition = new Vector3(c.X * Px, c.Y * Px, NearZ);
            t.localRotation = Quaternion.Euler(0, 0, c.Rotation);
            t.localScale = new Vector3(w, h, 1);
        }

        private void DrawMesh(DrawList list, in DrawCmd c, int index, int total, int order)
        {
            if (index == _meshes.Count)
            {
                var go = new GameObject("Solids");
                go.transform.SetParent(_root, false);
                var made = new Mesh { hideFlags = HideFlags.HideAndDontSave, indexFormat = IndexFormat.UInt32, bounds = new Bounds(Vector3.zero, new Vector3(100000, 100000, 1000)) };
                made.MarkDynamic();
                go.AddComponent<MeshFilter>().sharedMesh = made;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _solid;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                _meshes.Add(made);
                _meshRenderers.Add(mr);
            }
            var mesh = _meshes[index];
            // Buffers only grow, which avoids reallocating them every frame.
            if (mesh.vertexCount < c.VertCount) mesh.SetVertexBufferParams(Mathf.NextPowerOfTwo(c.VertCount), Layout);
            mesh.SetVertexBufferData(list.Verts, c.VertStart, 0, c.VertCount, 0, Quick);
            if (!_room.TryGetValue(index, out int room) || room < c.IndexCount) { _room[index] = Mathf.NextPowerOfTwo(c.IndexCount); mesh.SetIndexBufferParams(_room[index], IndexFormat.UInt32); }
            mesh.SetIndexBufferData(list.Indices, c.IndexStart, 0, c.IndexCount, Quick);
            mesh.subMeshCount = 1;
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, c.IndexCount), Quick);
            float slice = (FarZ - NearZ - 2) / Mathf.Max(1, total);
            var r = _meshRenderers[index];
            r.sortingOrder = order;
            r.enabled = true;
            r.transform.localPosition = new Vector3(0, 0, FarZ - (index + 1) * slice);
            r.transform.localScale = new Vector3(Px, Px, slice * 0.98f);
        }
        private readonly Dictionary<int, int> _room = new Dictionary<int, int>();

        private void DrawText(in DrawCmd c, int index, int order)
        {
            if (index == _texts.Count)
            {
                var go = new GameObject("Text");
                go.transform.SetParent(_root, false);
                var made = go.AddComponent<TextMesh>();
                made.font = _font;
                made.richText = false;
                var mr = go.GetComponent<MeshRenderer>();
                mr.sharedMaterial = _font.material;
                _texts.Add(made);
                _textRenderers.Add(mr);
            }
            var t = _texts[index];
            // Rasterise close to the size it appears on screen; shrinking big glyphs makes small text ragged.
            float want = c.H * 0.9f * _pixels;
            int glyph = GlyphSizes[GlyphSizes.Length - 1];
            foreach (int g in GlyphSizes) if (g >= want) { glyph = g; break; }
            t.fontSize = glyph;
            t.characterSize = c.H * 0.9f * Px * 10 / glyph;
            t.fontStyle = c.Bold ? FontStyle.Bold : FontStyle.Normal;
            t.anchor = c.Align == Align.Left ? TextAnchor.MiddleLeft : c.Align == Align.Right ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter;
            t.color = new Color(c.Color.R, c.Color.G, c.Color.B, c.Color.A);
            if (t.text != c.Text) t.text = c.Text;
            t.transform.localPosition = new Vector3(c.X * Px, c.Y * Px, NearZ);
            _textRenderers[index].sortingOrder = order;
            _textRenderers[index].enabled = true;
        }
    }
}
