using System;
using Ledgefall.Simulation;

namespace Ledgefall.Client
{
    /// <summary>Frames all living fighters, with smoothing and impact shake. Works in world units (1000 sim units = 1).</summary>
    public sealed class Camera
    {
        public float X, Y = 2.5f, Scale = 62;
        private float _shake;
        private bool _placed;
        public float ShakeX { get; private set; }
        public float ShakeY { get; private set; }

        public void Shake(float amount) => _shake = Math.Min(38, Math.Max(_shake, amount));

        public void Update(World w, float time, bool shakeAllowed)
        {
            float x1 = 99, x2 = -99, y1 = 99, y2 = -99;
            foreach (var f in w.Fighters)
            {
                if (!f.Alive) continue;
                // Fighters far outside stop pulling the view.
                float fx = Clamp(f.X / 1000f, w.Stage.BlastLeft / 1000f * 0.78f, w.Stage.BlastRight / 1000f * 0.78f);
                float fy = Clamp(f.Y / 1000f, w.Stage.BlastBottom / 1000f * 0.55f, w.Stage.BlastTop / 1000f * 0.75f);
                x1 = Math.Min(x1, fx); x2 = Math.Max(x2, fx); y1 = Math.Min(y1, fy); y2 = Math.Max(y2, fy + f.Def.Height / 1000f);
            }
            if (x1 > x2) { x1 = -5; x2 = 5; y1 = 0; y2 = 4; }
            float width = Math.Max(x2 - x1 + 9f, 15.5f), height = Math.Max(y2 - y1 + 6.2f, 9.2f);
            float scale = Clamp(Math.Min(DrawList.Width / width, DrawList.Height / height), 43, 112);
            float tx = (x1 + x2) / 2 * 0.88f, ty = (y1 + y2) / 2 * 0.85f + 0.1f;
            float k = _placed ? 0.075f : 1;
            _placed = true;
            X += (tx - X) * k;
            Y += (ty - Y) * k;
            Scale += (scale - Scale) * k * 0.8f;
            _shake *= 0.86f;
            if (_shake < 0.4f || !shakeAllowed) { _shake = shakeAllowed ? 0 : _shake; ShakeX = ShakeY = 0; }
            else { ShakeX = (float)Math.Sin(time * 91) * _shake; ShakeY = (float)Math.Cos(time * 113) * _shake; }
        }

        private static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
        public float SX(float worldX) => (worldX - X) * Scale + ShakeX;
        public float SY(float worldY) => (worldY - Y) * Scale + ShakeY;
        /// <summary>A point in the world, with depth, ready for solid shapes.</summary>
        public V3 P(float worldX, float worldY, float worldZ = 0) => new V3(SX(worldX), SY(worldY), worldZ * Scale);
        /// <summary>Screen position of a background layer. depth 0 moves with the stage, 1 stays put.</summary>
        public float PX(float x, float depth) => x - X * Scale * (1 - depth) * 0.5f + ShakeX * (1 - depth);
        public float PY(float y, float depth) => y - (Y - 3) * Scale * (1 - depth) * 0.5f + ShakeY * (1 - depth);
    }
}
