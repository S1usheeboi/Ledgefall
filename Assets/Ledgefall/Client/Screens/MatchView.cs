using System;
using System.Collections.Generic;
using Ledgefall.Simulation;

namespace Ledgefall.Client
{
    /// <summary>
    /// Turns a World into pictures and sound. Reads the simulation and never writes to it.
    /// </summary>
    public sealed class MatchView
    {
        private sealed class Actor { public Pose Pose; public float Flash, Shown, Pop, Turn = 36; public int Def = -1; }

        private readonly App _app;
        private readonly Camera _camera = new Camera();
        private readonly Effects _fx = new Effects();
        private readonly Actor[] _actors = new Actor[MatchConfig.TotalSlots];
        private string _banner = "";
        private int _bannerTime;
        private float _time;
        public bool ShowHitboxes, ShowTraining;
        public string[] Names = new string[MatchConfig.TotalSlots];

        public MatchView(App app) { _app = app; for (int i = 0; i < _actors.Length; i++) _actors[i] = new Actor(); }

        public void Banner(string text, int frames = 80) { _banner = text; _bannerTime = frames; }
        public static Col ColorOf(World w, Fighter f) => f.Slot >= MatchConfig.PlayerSlots ? Col.Hex(0x9A6BC8) : w.Config.IsCoop ? Theme.Players[f.Slot] : Theme.Team(f.Team);

        public void Update(World w, List<SimEvent> events)
        {
            _time += 1 / 60f;
            foreach (var e in events) React(w, e);
            if (w.Phase == Phase.Intro && w.PhaseFrame % 50 == 1) { Banner((3 - w.PhaseFrame / 50).ToString(), 48); _app.Sound(Sfx.Count); }
            _camera.Update(w, _time, _app.Save.ScreenShake);
            _fx.Update();
            if (_bannerTime > 0) _bannerTime--;
            foreach (var f in w.Fighters)
            {
                if (!f.Active) continue;
                var a = _actors[f.Slot];
                var target = Pose.For(f, _time, out float snap);
                if (a.Def != f.DefId) { a.Def = f.DefId; a.Pose = target; a.Shown = 0; }
                // Rotation snaps when a spin ends, otherwise fighters would unwind.
                if (Math.Abs(target.Spin - a.Pose.Spin) > 120) a.Pose.Spin = target.Spin;
                if (f.Hitlag == 0 || f.State == FState.Hitstun) a.Pose = Pose.Blend(a.Pose, target, snap);
                // Fighters face the player a little while idle, and turn side-on to strike so reach reads true.
                float turn = f.State == FState.Attack ? 14 : f.State == FState.Hitstun || f.State == FState.Ledge || f.State == FState.Knockdown ? 24 : f.State == FState.Taunt ? 62 : 36;
                a.Turn += (turn - a.Turn) * 0.25f;
                a.Flash *= 0.78f;
                a.Pop *= 0.86f;
                a.Shown += (f.Damage / 10f - a.Shown) * 0.35f;
                if (f.State == FState.Hitstun && f.Hitlag == 0 && f.Hitstun > 14 && w.Frame % 2 == 0)
                    _fx.Trail(f.X / 1000f, f.Y / 1000f + f.Def.Height / 2000f, f.Hitstun > 38 ? 0.42f : 0.26f, f.Hitstun > 38 ? ColorOf(w, f).Light(0.35f) : Theme.Cloth.Fade(0.8f));
            }
        }

        private void React(World w, SimEvent e)
        {
            float x = e.X / 1000f, y = e.Y / 1000f;
            switch (e.Type)
            {
                case SimEventType.Hit:
                    float p = Math.Min(1, e.Power / 620f);
                    _fx.Hit(x, y, p, e.Angle, e.Other >= 0 ? ColorOf(w, w.Fighters[e.Other]) : Theme.Yellow);
                    _camera.Shake(p * p * 34);
                    _actors[e.Slot].Flash = 1;
                    _actors[e.Slot].Pop = 1;
                    _app.Sound(p > 0.68f ? Sfx.HitHeavy : p > 0.33f ? Sfx.HitMedium : Sfx.HitLight, 0.6f + p * 0.4f, 1.08f - p * 0.16f);
                    break;
                case SimEventType.ArmorHit: _fx.Block(x, y); _actors[e.Slot].Flash = 0.6f; _app.Sound(Sfx.HitLight, 0.7f, 0.7f); break;
                case SimEventType.Block: _fx.Block(x, y); _app.Sound(Sfx.Block); break;
                case SimEventType.Parry: _fx.Parry(x, y); _app.Sound(Sfx.Parry); break;
                case SimEventType.Counter: _fx.Parry(x, y); _app.Sound(Sfx.Parry, 1, 0.8f); break;
                case SimEventType.ShieldBreak: _fx.Parry(x, y + 1); _camera.Shake(18); _app.Sound(Sfx.ShieldBreak); break;
                case SimEventType.Jump: _fx.Dust(x, y, 5); _app.Sound(Sfx.Jump, 0.6f); break;
                case SimEventType.DoubleJump: _fx.Puff(x, y); _app.Sound(Sfx.DoubleJump, 0.6f); break;
                case SimEventType.Land: if (e.Power > 120) { _fx.Dust(x, y, 3 + e.Power / 70); _app.Sound(Sfx.Land, 0.6f); } break;
                case SimEventType.Swing: if (e.Power >= 5) _app.Sound(Sfx.Swing, 0.5f, 1.3f - Math.Min(0.6f, e.Power / 30f)); break;
                case SimEventType.Dodge: _app.Sound(Sfx.Dodge, 0.6f); break;
                case SimEventType.Shoot: _app.Sound(Sfx.Shoot, 0.7f); break;
                case SimEventType.Teleport: _fx.Flash(x, y + 0.7f, 1.8f, Col.Hex(0x4DE1FF)); _app.Sound(Sfx.Teleport, 0.7f); break;
                case SimEventType.LedgeGrab: _app.Sound(Sfx.Ledge, 0.7f); break;
                case SimEventType.Tech: _fx.Puff(x, y + 0.4f); _app.Sound(Sfx.Dodge, 0.8f, 1.3f); break;
                case SimEventType.Ko:
                    _fx.Knockout(x, y, ColorOf(w, w.Fighters[e.Slot]));
                    _camera.Shake(38);
                    _app.Sound(Sfx.Ko);
                    break;
                case SimEventType.Respawn: _app.Sound(Sfx.Respawn, 0.7f); break;
                case SimEventType.Go: Banner("GO!", 45); _app.Sound(Sfx.Go); break;
                case SimEventType.WaveStart: Banner("WAVE " + e.Power); _app.Sound(Sfx.Wave); break;
                case SimEventType.WaveClear: Banner("WAVE CLEAR"); _app.Sound(Sfx.Finish, 0.7f); break;
                case SimEventType.SuddenDeath: Banner("SUDDEN DEATH", 120); _app.Sound(Sfx.Go, 1, 0.6f); break;
            }
        }

        public void Draw(DrawList d, World w)
        {
            StageArt.Background(d, w.Config.Stage, _camera, _time);
            StageArt.Platforms(d, w, _camera);
            foreach (var f in w.Fighters) if (f.Alive) { StageArt.Shadow(d, w, _camera, f); DrawBehind(d, w, f); }
            foreach (var p in w.Projectiles) if (p.Active) DrawProjectile(d, p, true);
            d.View();
            foreach (var f in w.Fighters) if (f.Alive) DrawFighter(d, w, f);
            foreach (var p in w.Projectiles) if (p.Active) DrawProjectile(d, p, false);
            foreach (var f in w.Fighters) if (f.Alive) DrawShield(d, w, f);
            _fx.Draw(d, _camera);
            if (ShowHitboxes) DrawBoxes(d, w);
            foreach (var f in w.Fighters) if (f.Alive) DrawTag(d, w, f);
            DrawHud(d, w);
            if (_bannerTime > 0)
            {
                float s = 1 + Math.Max(0, _bannerTime - 38) * 0.02f, a = Math.Min(1, _bannerTime / 12f);
                d.Rect(0, 150, 1960, 170, Theme.Ink.Fade(0.72f * a));
                d.Rect(0, 238, 1960, 8, Theme.Yellow.Fade(a)); d.Rect(0, 62, 1960, 8, Theme.Red.Fade(a));
                d.Text(_banner, 0, 150, 124 * s, Theme.Cloth.Fade(a));
            }
        }

        private void Place(Fighter f, out float x, out float y, out float h) { x = _camera.SX(f.X / 1000f); y = _camera.SY(f.Y / 1000f); h = f.Def.Height / 1000f * _camera.Scale; }

        /// <summary>Flat effects that belong behind the fighters.</summary>
        private void DrawBehind(DrawList d, World w, Fighter f)
        {
            if (f.State != FState.Attack) return;
            Place(f, out float x, out float y, out float h);
            var m = f.MoveDef;
            if (m.ChargeFrame > 0 && f.Charge > 0 && f.StateFrame <= m.ChargeFrame + 1) { float c = f.Charge / 60f; d.Glow(x, y + h * 0.5f, h * (0.7f + c * 0.5f), Theme.Yellow.Fade(0.35f + 0.35f * c * (0.6f + 0.4f * (float)Math.Sin(_time * 40)))); }
            DrawSwing(d, f, m, _camera.Scale);
        }

        private void DrawFighter(DrawList d, World w, Fighter f)
        {
            var a = _actors[f.Slot];
            Place(f, out float x, out float y, out float h);
            float s = _camera.Scale;
            var color = ColorOf(w, f);
            if (f.State == FState.Respawn) { d.Surface(0.5f); d.Drum(new V3(x, y - 0.3f * s), new V3(x, y), 0.8f * s, 1.15f * s, color); d.Surface(0.9f); d.Hoop(new V3(x, y), new V3(1.15f * s, 0), new V3(0, 0, 1.15f * s), 0.06f * s, Theme.Cloth); d.Surface(); }
            if (f.Hitlag > 0 && f.State == FState.Hitstun) x += (w.Frame % 2 == 0 ? 1 : -1) * Math.Min(9, f.LaunchSpeed / 45f);
            bool blink = f.Invuln > 0 && w.Frame / 3 % 2 == 0 && f.State != FState.Respawn;
            float flash = Math.Max(a.Flash * 0.85f, blink ? 0.45f : 0);
            FighterArt.Draw(d, f.DefId, f.Palette, a.Pose, x, y, h, f.Facing, _time + f.Slot, flash, f.VX * f.Facing / 40f, a.Turn, 0, true);
            if (f.State == FState.ShieldBreak)
                for (int i = 0; i < 3; i++) { float o = _time * 5 + i * 2.1f; d.Surface(0.8f); d.Ball(new V3(x + (float)Math.Cos(o) * h * 0.25f, y + h * 1.12f, (float)Math.Sin(o) * h * 0.25f), 0.11f * s, Theme.Yellow); d.Surface(); }
        }

        private void DrawShield(DrawList d, World w, Fighter f)
        {
            if (f.State != FState.Shield && f.State != FState.ShieldStun) return;
            Place(f, out float x, out float y, out float h);
            float r = h * (0.32f + 0.32f * f.ShieldHp / Fighter.MaxShield);
            var color = ColorOf(w, f);
            d.Glow(x, y + h * 0.5f, r * 1.25f, color.Light(0.5f).Fade(0.35f));
            d.Circle(x, y + h * 0.5f, r, color.Light(0.25f).Fade(f.State == FState.ShieldStun ? 0.66f : 0.38f));
            d.Ring(x, y + h * 0.5f, r, Theme.Cloth.Fade(0.75f));
            d.Glow(x - r * 0.38f, y + h * 0.5f + r * 0.45f, r * 0.34f, Theme.Cloth.Fade(0.85f));
        }

        // A tapered crescent that sweeps with the weapon.
        private static readonly Col SwingColor = new Col(1, 1, 1, 0.85f);
        private void DrawSwing(DrawList d, Fighter f, MoveDef m, float s)
        {
            float from, to;
            switch (m.Anim)
            {
                case MoveAnim.SlashSide: from = 115; to = -35; break;
                case MoveAnim.SlashUp: from = -10; to = 185; break;
                case MoveAnim.SlashDown: from = 80; to = -75; break;
                case MoveAnim.Slam: from = 120; to = -50; break;
                case MoveAnim.Spin: from = 0; to = -360; break;
                default: return;
            }
            if (m.Hitboxes.Count == 0) return;
            float t = (f.StateFrame - m.FirstActive + 2) / 7f;
            if (t <= 0 || t > 1.9f) return;
            var hb = m.Hitboxes[0];
            float cy = f.Y / 1000f + f.Def.Height / 1000f * 0.55f, cx = f.X / 1000f;
            float reach = Math.Max(Math.Abs(hb.X), Math.Abs(hb.Y - f.Def.Height * 0.55f)) / 1000f + hb.Radius / 1000f * 0.75f;
            float head = Math.Min(1, t), tail = Math.Max(0, t - 0.75f);
            const int n = 14;
            for (int i = 0; i < n; i++)
            {
                float q = tail + (head - tail) * (i + 0.5f) / n, a = (from + (to - from) * q) * (float)Math.PI / 180;
                float width = reach * 0.34f * i / n * (1 - tail * 0.8f), seg = reach * Math.Abs(to - from) * (float)Math.PI / 180 * (head - tail) / n;
                float r = reach - width * 0.5f;
                d.Rect(_camera.SX(cx + (float)Math.Cos(a) * r * f.Facing), _camera.SY(cy + (float)Math.Sin(a) * r), Math.Max(1, width * s), seg * s * 1.12f, i > n * 0.6f ? SwingColor : Skin.For(f.DefId).Colors(f.Palette)[2].Light(0.35f).Fade(0.8f), f.Facing > 0 ? a * 57.29578f : 180 - a * 57.29578f);
            }
        }

        /// <param name="behind">True for the pass of soft glows, false for the pass of solid shapes.</param>
        private void DrawProjectile(DrawList d, Projectile p, bool behind)
        {
            var def = p.Def;
            float s = _camera.Scale, x = _camera.SX(p.X / 1000f), y = _camera.SY(p.Y / 1000f), r = def.Radius / 1000f * s, dir = p.VX >= 0 ? 1 : -1, t = _time;
            if (behind)
            {
                string halo = def.Name;
                var c = halo == "Spark" ? Col.Hex(0x4DE1FF) : halo == "Lantern Buoy" || halo == "Lamplight" ? Col.Hex(0xFFD98A) : halo == "Comet" ? Col.Hex(0x4DF0E0) : halo == "Warden Bolt" ? Col.Hex(0x9BFFD6) : halo == "Rocket Fist" ? Col.Hex(0xFF9B3D) : halo == "Glyph" ? Col.Hex(0x3CC6B8) : halo == "Beat" ? Theme.Yellow : new Col();
                if (c.A > 0) d.Glow(x, y, r * 2.4f, c.Fade(0.6f));
                return;
            }
            V3 at = new V3(x, y);
            V3 Off(float ox, float oy, float oz = 0) => new V3(x + ox * r * dir, y + oy * r, oz * r);
            float Sin(float a) => (float)Math.Sin(a);
            float Cos(float a) => (float)Math.Cos(a);
            void Egg(V3 c, float rx, float ry, float rz, Col col) => d.Ball(c, new V3(rx * r, 0), new V3(0, ry * r), new V3(0, 0, rz * r), col);
            switch (def.Name)
            {
                case "Gust Bolt": d.Surface(0.5f); for (int i = 0; i < 4; i++) d.Hoop(Off(-i * 0.5f, Sin(t * 20 + i) * 0.1f), new V3(0, r * (0.75f - i * 0.13f)), new V3(0, 0, r * (0.75f - i * 0.13f)), r * 0.12f, i % 2 == 0 ? Theme.Cloth : Col.Hex(0xA8E6EF)); d.Cone(Off(0.1f, 0), Off(1, 0), r * 0.45f, Theme.Cloth); break;
                case "Boulder": case "Clod":
                {
                    bool big = def.Name == "Boulder";
                    float a = -t * 7 * dir; var stone = big ? Col.Hex(0x8A8F98) : Col.Hex(0x8B5E3C);
                    for (int i = 0; i < 2; i++) { float q = a + i * 0.8f; d.Block(at, new V3(Cos(q) * r * 0.68f, Sin(q) * r * 0.68f), new V3(-Sin(q) * r * 0.68f, Cos(q) * r * 0.68f), new V3(0, 0, r * 0.68f), i == 0 ? stone : stone.Dark(0.14f), r * 0.25f); }
                    if (big) { d.Surface(0.8f); for (int i = 0; i < 3; i++) { float q = a + i * 2.1f; d.Ball(new V3(x + Cos(q) * r * 0.55f, y + Sin(q) * r * 0.55f, -r * 0.55f), r * 0.16f, Col.Hex(0x37D3C4)); } }
                    else for (int i = 0; i < 3; i++) Egg(Off(-0.9f - i * 0.4f, Sin(t * 15 + i * 2) * 0.35f), 0.16f, 0.16f, 0.16f, stone.Light(0.1f));
                    break;
                }
                case "Shockwave": for (int i = -2; i <= 2; i++) d.Cone(Off(i * 0.45f, -0.85f, i % 2 * 0.4f), Off(i * 0.5f, 0.2f + 0.9f / (1 + Math.Abs(i)) + Sin(t * 30 + i) * 0.1f, i % 2 * 0.4f), r * 0.36f, i % 2 == 0 ? Col.Hex(0xD9C9A8) : Col.Hex(0x9A7B57), 5); break;
                case "Spark": d.Surface(1); d.Ball(at, r * 0.7f, Theme.Cloth); for (int i = 0; i < 5; i++) { float a = t * 25 + i * 1.256f; d.Cone(at, new V3(x + Cos(a) * r * 1.5f, y + Sin(a) * r * 1.5f, Sin(a * 2) * r * 0.6f), r * 0.3f, i % 2 == 0 ? Theme.Yellow : Col.Hex(0x4DE1FF)); } break;
                case "Tide Orb": d.Surface(0.25f, 1.6f); d.Ball(at, r * (1 + 0.04f * Sin(t * 8)), Col.Hex(0x4FAEE3)); for (int i = 0; i < 2; i++) d.Hoop(at, new V3(Cos(t * 3 + i * 1.6f) * r * 1.1f, 0, Sin(t * 3 + i * 1.6f) * r * 1.1f), new V3(0, r * 1.1f), r * 0.07f, Theme.Cloth); break;
                case "Riptide": d.Surface(0.2f, 1.3f); for (int i = 0; i < 5; i++) Egg(Off(-i * 0.5f, -0.35f + Sin(t * 14 + i) * 0.1f), 0.8f - i * 0.11f, 0.85f - i * 0.12f, 1.1f - i * 0.1f, i % 2 == 0 ? Col.Hex(0x3E9BD8) : Col.Hex(0x9BE0F5)); d.Cone(Off(0.1f, 0.3f), Off(1f, 0.55f), new V3(0, r * 0.35f), new V3(0, 0, r * 0.9f), Theme.Cloth); break;
                case "Lantern Buoy": { float bob = Sin(t * 4) * 0.1f; d.Drum(Off(0, -0.85f + bob), Off(0, -0.1f + bob), r * 0.72f, r * 0.45f, Theme.Red); d.Hoop(Off(0, -0.6f + bob), new V3(r * 0.66f, 0), new V3(0, 0, r * 0.66f), r * 0.09f, Theme.Cloth); d.Surface(1); Egg(Off(0, 0.22f + bob), 0.34f, 0.4f, 0.34f, Col.Hex(0xFFE9B0)); d.Surface(); d.Cone(Off(0, 0.52f + bob), Off(0, 0.95f + bob), r * 0.5f, Theme.Ink); break; }
                case "Feather": case "Ice Shard":
                {
                    bool ice = def.Name == "Ice Shard"; float a = (float)Math.Atan2(p.VY, Math.Abs(p.VX) + 1); var tip = Off(Cos(a) * 1.5f, Sin(a) * 1.5f); var tail = Off(-Cos(a) * 1.5f, -Sin(a) * 1.5f);
                    if (ice) { d.Surface(0.35f, 1.6f); d.Cone(at, tip, r * 0.5f, Col.Hex(0xBFF3FF), 5); d.Cone(at, tail, r * 0.5f, Col.Hex(0x8ADCF5), 5); }
                    else { d.Loft(tail, tip, new V3(-Sin(a) * dir, Cos(a)), new V3(0, 0, 1), r * 0.4f, r * 0.1f, r * 0.24f, r * 0.08f, r * 0.2f, r * 0.5f, Theme.Cloth); d.Tube(tail, tip, r * 0.09f, r * 0.05f, Col.Hex(0xF27B35)); }
                    break;
                }
                case "Chain Hook": d.Surface(0, 1.3f); for (int i = 1; i < 8; i++) d.Hoop(Off(-i * 0.7f, 0), new V3(r * 0.42f, 0), i % 2 == 0 ? new V3(0, r * 0.28f) : new V3(0, 0, r * 0.28f), r * 0.11f, Col.Hex(0xC9D2DC)); d.Cone(Off(0, 0), Off(1.1f, 0), r * 0.5f, Col.Hex(0xF9E04B), 4); foreach (int side in new[] { -1, 1 }) d.Cone(Off(0.4f, side * 0.25f), Off(-0.4f, side * 0.95f), r * 0.22f, Col.Hex(0xF9E04B), 4); break;
                case "Harpoon": { float a = (float)Math.Atan2(p.VY, Math.Abs(p.VX) + 1); d.Tube(Off(-Cos(a) * 3.4f, -Sin(a) * 3.4f), Off(Cos(a) * 0.5f, Sin(a) * 0.5f), r * 0.16f, r * 0.16f, Col.Hex(0x8A5A33)); d.Surface(0, 1.4f); d.Cone(Off(Cos(a) * 0.4f, Sin(a) * 0.4f), Off(Cos(a) * 1.9f, Sin(a) * 1.9f), r * 0.42f, Col.Hex(0xC9D6E0), 4); break; }
                case "Swarm": for (int i = 0; i < 9; i++) { float a = t * (5 + i % 3) + i * 2.4f; var c = Off(Cos(a) * 0.8f, Sin(a * 1.3f) * 0.65f, Sin(a) * 0.8f); Egg(c, 0.21f, 0.16f, 0.16f, Col.Hex(0xFFC21A)); Egg(c, 0.07f, 0.17f, 0.17f, Theme.Ink); Egg(c + new V3(0, r * 0.18f), 0.08f, 0.03f, 0.24f, Theme.Cloth); } break;
                case "Hive": { float a = -t * 9 * dir; for (int i = 0; i < 5; i++) { float q = (i - 2) * 0.36f, e = 0.95f - Math.Abs(i - 2) * 0.2f; d.Ball(new V3(x - Sin(a) * q * r, y + Cos(a) * q * r), new V3(Cos(a) * e * r, Sin(a) * e * r), new V3(-Sin(a) * 0.26f * r, Cos(a) * 0.26f * r), new V3(0, 0, e * r), i % 2 == 0 ? Col.Hex(0xE8A52E) : Col.Hex(0xC98420)); } d.Ball(new V3(x + Cos(a) * r * 0.2f, y + Sin(a) * r * 0.2f, -r * 0.85f), r * 0.24f, Theme.Ink); break; }
                case "Comet": d.Surface(0.9f); d.Ball(at, r * 0.75f, Theme.Cloth); for (int i = 1; i < 7; i++) d.Ball(Off(-i * 0.55f, Sin(t * 22 - i) * 0.1f * i), r * (0.7f - i * 0.09f), Col.Hex(0x4DF0E0).Mix(Col.Hex(0x6C3FD1), i / 7f)); break;
                case "Beat": d.Surface(0.8f); for (int i = 0; i < 3; i++) { float q = (0.5f + i * 0.3f) * (1 + 0.1f * Sin(t * 30)); d.Hoop(Off(-i * 0.45f, 0), new V3(0, r * q), new V3(0, 0, r * q), r * 0.1f, i == 0 ? Theme.Cloth : Theme.Yellow); } break;
                case "Frost Spikes": d.Surface(0.3f, 1.6f); for (int i = -2; i <= 2; i++) d.Cone(Off(i * 0.42f, -0.8f, (i & 1) * 0.5f - 0.2f), Off(i * 0.6f + 0.2f, 0.35f + (i * 7 & 3) * 0.28f, (i & 1) * 0.5f - 0.2f), r * 0.32f, i % 2 == 0 ? Col.Hex(0xBFF3FF) : Col.Hex(0x7CCBEF), 5); break;
                case "Ink Blot": d.Surface(0.05f, 1.6f); d.Ball(at, r * 0.8f, Col.Hex(0x22264F)); for (int i = 0; i < 5; i++) { float a = i * 1.256f + t * 6; d.Ball(Off(Cos(a) * 0.75f - 0.2f, Sin(a) * 0.75f, Sin(a * 2) * 0.4f), r * (0.3f - i * 0.03f), i % 2 == 0 ? Col.Hex(0x22264F) : Col.Hex(0x3CC6B8)); } break;
                case "Glyph": { d.Surface(0.9f); float a = t * 2, e = Math.Min(1, (def.Life - p.Life) / 12f); foreach (float q in new[] { 0.95f, 0.6f }) d.Hoop(at, new V3(r * q * e, 0, 0), new V3(0, r * q * e * 0.94f, r * q * e * 0.34f), r * 0.06f, Col.Hex(0x3CC6B8)); for (int i = 0; i < 6; i++) { float b = a + i * 1.047f; d.Ball(new V3(x + Cos(b) * r * 0.95f * e, y + Sin(b) * r * 0.9f * e, Sin(b) * r * 0.32f * e), r * 0.13f, Theme.Cloth); } d.Cone(Off(0, -0.35f), Off(0, 0.42f), r * 0.2f, Col.Hex(0x3CC6B8), 4); break; }
                case "Burr": d.Ball(at, r * 0.55f, Col.Hex(0x7B3F99)); for (int i = 0; i < 10; i++) { float a = i * 2.4f + t * 5, v = (i - 4.5f) / 5f, q = (float)Math.Sqrt(1 - v * v); d.Cone(at, new V3(x + Cos(a) * q * r * 1.15f, y + v * r * 1.15f, Sin(a) * q * r * 1.15f), r * 0.16f, i % 2 == 0 ? Col.Hex(0xB15BD1) : Col.Hex(0x3E7D4B)); } break;
                case "Rocket Fist": d.Surface(0, 1.1f); Egg(Off(0.1f, 0), 0.85f, 0.72f, 0.72f, Col.Hex(0xD65A3A)); for (int i = -1; i <= 1; i++) Egg(Off(0.72f, i * 0.42f, -0.2f), 0.32f, 0.24f, 0.4f, Col.Hex(0xE37357)); d.Drum(Off(-0.55f, 0), Off(-1.1f, 0), r * 0.55f, r * 0.68f, Col.Hex(0xC9D2DC)); d.Surface(1); d.Cone(Off(-1.1f, 0), Off(-2.1f - 0.3f * Sin(t * 50), 0), r * 0.5f, Col.Hex(0xFF9B3D)); d.Cone(Off(-1.1f, 0), Off(-1.6f, 0), r * 0.3f, Col.Hex(0xFFF2A8)); break;
                case "Loose Bolt": { float a = t * 14; d.Surface(0, 1.3f); V3 ax = new V3(Cos(a) * r, Sin(a) * r); d.Tube(at - ax * 0.9f, at + ax * 0.5f, r * 0.3f, r * 0.3f, Col.Hex(0xC9D2DC)); d.Drum(at + ax * 0.5f, at + ax, r * 0.66f, r * 0.66f, Col.Hex(0x9AA7B4)); break; }
                case "Lamplight": d.Surface(1); d.Ball(at, r * (0.62f + 0.06f * Sin(t * 11)), Col.Hex(0xFFF0B8)); d.Surface(0.3f); foreach (int side in new[] { -1, 1 }) { float a = Sin(t * 22) * 0.7f; d.Ball(new V3(x - r * 0.1f, y + Sin(a + 0.5f) * r * 0.6f, side * Cos(a) * r * 0.7f), new V3(r * 0.5f, 0), new V3(0, Sin(a + 0.5f) * r * 0.6f, side * Cos(a) * r * 0.6f), new V3(0, r * 0.06f, r * 0.04f), Col.Hex(0xEDE3D0)); } break;
                default: d.Surface(0.9f); d.Ball(at, r * 0.75f, Col.Hex(0x9BFFD6)); for (int i = 0; i < 3; i++) { float a = t * 9 + i * 2.1f; d.Ball(new V3(x + Cos(a) * r, y + Sin(a) * r * 0.5f, Sin(a) * r), r * 0.22f, Theme.Cloth); } break;
            }
            d.Surface();
        }

        private void DrawTag(DrawList d, World w, Fighter f)
        {
            float s = _camera.Scale, x = _camera.SX(f.X / 1000f), y = _camera.SY((f.Y + f.Def.Height) / 1000f) + 0.5f * s;
            var c = ColorOf(w, f);
            string label = f.Slot >= MatchConfig.PlayerSlots ? f.Damage / 10 + "%" : f.Cpu ? "CPU" : "P" + (f.Slot + 1);
            // Someone outside the picture gets a marker on the edge pointing at them.
            float ex = Math.Max(-900, Math.Min(900, x)), ey = Math.Max(-300, Math.Min(480, y));
            if (Math.Abs(ex - x) > 1 || Math.Abs(ey - y) > 60)
            {
                float angle = (float)(Math.Atan2(y - ey, x - ex) * 180 / Math.PI) - 90;
                d.Circle(ex, ey, 34, Theme.Ink); d.Circle(ex, ey, 29, c); d.Text(label, ex, ey, 24, Theme.Cloth);
                d.Triangle(ex + (float)Math.Cos((angle + 90) * Math.PI / 180) * 47, ey + (float)Math.Sin((angle + 90) * Math.PI / 180) * 47, 30, 22, c, angle);
                return;
            }
            d.Triangle(x, y - 20, 22, 14, c, 180);
            d.Text(label, x + 1.5f, y + 1.5f, 26, Theme.Ink.Fade(0.8f));
            d.Text(label, x, y + 3, 26, c.Light(0.4f));
        }

        private void DrawHud(DrawList d, World w)
        {
            var slots = new List<Fighter>();
            for (int i = 0; i < MatchConfig.PlayerSlots; i++) if (w.Fighters[i].Active) slots.Add(w.Fighters[i]);
            const float width = 330;
            for (int i = 0; i < slots.Count; i++)
            {
                var f = slots[i];
                float x = (i - (slots.Count - 1) / 2f) * (width + 40), y = -452;
                var c = ColorOf(w, f);
                bool gone = f.State == FState.Out;
                d.Rect(x, y, width, 118, Theme.Ink.Fade(gone ? 0.4f : 0.82f));
                d.Rect(x - width / 2 + 6, y, 12, 118, c.Fade(gone ? 0.4f : 1));
                FighterArt.Flag(d, f.DefId, f.Palette, x - width / 2 + 52, y + 22, 54, gone ? 0.3f : 1);
                string name = Names[f.Slot] ?? f.Def.Name;
                d.Text(name.Length > 11 ? name.Substring(0, 11) : name, x - width / 2 + 24, y - 38, 24, Theme.Cloth.Fade(gone ? 0.4f : 1), Align.Left);
                if (gone) continue;
                float shown = _actors[f.Slot].Shown, heat = Math.Min(1, shown / 170f), pop = 1 + _actors[f.Slot].Pop * 0.22f;
                var pc = heat < 0.4f ? Theme.Cloth.Mix(Theme.Yellow, heat / 0.4f) : Theme.Yellow.Mix(Col.Hex(0xFF3B2F), (heat - 0.4f) / 0.6f);
                d.Text((int)Math.Round(shown) + "%", x + width / 2 - 18, y + 14, 72 * pop, pc, Align.Right);
                bool scored = w.Config.Mode == MatchMode.Timed && !w.SuddenDeath;
                if (scored) d.Text((f.Kos - f.Falls).ToString("+0;-0;0"), x + width / 2 - 18, y - 40, 26, Theme.Muted, Align.Right);
                else if (w.Config.Mode != MatchMode.Training)
                {
                    if (f.Stocks > 5) d.Text("x" + f.Stocks, x + width / 2 - 18, y - 40, 26, Theme.Cloth, Align.Right);
                    else for (int k = 0; k < f.Stocks; k++) d.Rect(x + width / 2 - 28 - k * 25, y - 40, 18, 18, c, 45);
                }
            }
            if (w.Config.Mode != MatchMode.Training && w.Config.Mode != MatchMode.Survival && w.TimeLeft >= 0)
            {
                int sec = (w.TimeLeft + 59) / 60;
                bool hurry = sec <= 10 && w.Phase == Phase.Play;
                d.Rect(0, 488, 210, 66, Theme.Ink.Fade(0.8f));
                d.Text(sec / 60 + ":" + (sec % 60).ToString("00"), 0, 488, 50, hurry ? Theme.Red.Light(0.2f) : Theme.Cloth);
            }
            if (w.Config.IsCoop)
            {
                string total = w.Config.Mode == MatchMode.Challenge ? " / " + Content.Challenges[w.Config.Challenge].Waves.Length : "";
                d.Rect(-790, 488, 300, 66, Theme.Ink.Fade(0.8f));
                d.Text("WAVE " + Math.Max(1, w.Wave) + total, -790, 488, 36, Theme.Yellow);
                d.Rect(790, 488, 300, 66, Theme.Ink.Fade(0.8f));
                d.Text("SCORE " + w.Score, 790, 488, 36, Theme.Cloth);
            }
            if (!ShowTraining) return;
            var b = w.Fighters[1];
            d.Rect(-760, 415, 360, 190, Theme.Ink.Fade(0.82f));
            string[] rows = { "Combo", b.ComboHits > 0 && b.State == FState.Hitstun ? b.ComboHits + " hits, " + b.ComboDamage / 10f + "%" : "-", "Hitstun", b.State == FState.Hitstun ? b.Hitstun + " frames" : "-", "Your move", w.Fighters[0].State == FState.Attack ? w.Fighters[0].MoveDef.Name : "-", "Frame", w.Fighters[0].State == FState.Attack ? w.Fighters[0].StateFrame + " / " + w.Fighters[0].MoveDef.Total : "-" };
            for (int i = 0; i < 4; i++) { d.Text(rows[i * 2], -925, 483 - i * 44, 24, Theme.Muted, Align.Left, false); d.Text(rows[i * 2 + 1], -595, 483 - i * 44, 24, Theme.Cloth, Align.Right); }
        }

        private void DrawBoxes(DrawList d, World w)
        {
            float s = _camera.Scale;
            foreach (var f in w.Fighters)
            {
                if (!f.Alive) continue;
                float h = f.Def.Height / 1000f;
                d.Rect(_camera.SX(f.X / 1000f), _camera.SY(f.Y / 1000f + h / 2), f.Def.HalfWidth / 500f * s, h * s, (f.Invulnerable ? Theme.Blue : Theme.Green).Fade(0.35f));
                if (f.State != FState.Attack) continue;
                foreach (var hb in f.MoveDef.Hitboxes)
                    if (f.StateFrame >= hb.Start && f.StateFrame <= hb.End) d.Circle(_camera.SX((f.X + hb.X * f.Facing) / 1000f), _camera.SY((f.Y + hb.Y) / 1000f), hb.Radius / 1000f * s, Theme.Red.Fade(0.5f));
            }
            foreach (var p in w.Projectiles) if (p.Active) d.Circle(_camera.SX(p.X / 1000f), _camera.SY(p.Y / 1000f), p.Def.Radius / 1000f * s, Theme.Red.Fade(0.5f));
        }
    }
}
