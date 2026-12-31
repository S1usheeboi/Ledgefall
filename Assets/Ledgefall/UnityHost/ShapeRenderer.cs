using System.Collections.Generic;
using Ledgefall.Client;
using UnityEngine;

namespace Ledgefall.UnityHost
{
    /// <summary>Draws a DrawList with pooled SpriteRenderers and TextMeshes. 100 virtual pixels = 1 Unity unit.</summary>
    public sealed class ShapeRenderer
    {
        private const float Px = 0.01f;
        private readonly Transform _root;
        private readonly Sprite[] _shapes = new Sprite[6];
        private readonly List<SpriteRenderer> _sprites = new List<SpriteRenderer>();
        private readonly List<TextMesh> _texts = new List<TextMesh>();
        private readonly List<MeshRenderer> _textRenderers = new List<MeshRenderer>();
        private readonly Dictionary<string, ArtPack.Part> _art;
        private readonly Font _font;
        private int _shownSprites, _shownTexts;
        private float _pixels = 1;
        private static readonly int[] GlyphSizes = { 12, 16, 20, 24, 32, 40, 48, 64, 80, 96, 128, 160, 200, 256 };

        public ShapeRenderer(Transform root, ArtPack art)
        {
            _root = root;
            _art = art != null ? art.Index() : new Dictionary<string, ArtPack.Part>();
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
            int sprites = 0, texts = 0;
            var commands = list.Commands;
            for (int i = 0; i < commands.Count; i++)
            {
                var c = commands[i];
                if (c.Color.A <= 0.003f) continue;
                if (c.Shape == Shape.Text) DrawText(c, texts++, i); else DrawShape(c, sprites++, i);
            }
            for (int i = sprites; i < _shownSprites; i++) _sprites[i].enabled = false;
            for (int i = texts; i < _shownTexts; i++) _textRenderers[i].enabled = false;
            _shownSprites = sprites;
            _shownTexts = texts;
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
            if (c.Key != null && _art.Count > 0 && _art.TryGetValue(c.Key, out var part))
            {
                r.sprite = part.sprite;
                var size = part.sprite.bounds.size;
                float scale = part.scale <= 0 ? 1 : part.scale;
                w *= scale / size.x;
                h *= scale / size.y;
                r.color = new Color(1, 1, 1, c.Color.A);
            }
            else
            {
                r.sprite = _shapes[(int)c.Shape];
                r.color = new Color(c.Color.R, c.Color.G, c.Color.B, c.Color.A);
            }
            r.sortingOrder = order;
            r.enabled = true;
            var t = r.transform;
            t.localPosition = new Vector3(c.X * Px, c.Y * Px, 0);
            t.localRotation = Quaternion.Euler(0, 0, c.Rotation);
            t.localScale = new Vector3(w, h, 1);
        }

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
            t.transform.localPosition = new Vector3(c.X * Px, c.Y * Px, 0);
            _textRenderers[index].sortingOrder = order;
            _textRenderers[index].enabled = true;
        }
    }
}
