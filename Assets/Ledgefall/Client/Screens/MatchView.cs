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
        private sealed class Actor { public Pose Pose; public float Flash, Shown, Pop; public int Def = -1; }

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
            foreach (var f in w.Fighters) if (f.Alive) DrawFighter(d, w, f);
            foreach (var p in w.Projectiles) if (p.Active) DrawProjectile(d, p);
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

        private void DrawFighter(DrawList d, World w, Fighter f)
        {
            var a = _actors[f.Slot];
            float s = _camera.Scale, x = _camera.SX(f.X / 1000f), y = _camera.SY(f.Y / 1000f), h = f.Def.Height / 1000f * s;
            var color = ColorOf(w, f);
            if (f.State == FState.Respawn) { d.Ellipse(x, y - 0.12f * s, 2.3f * s, 0.55f * s, color); d.Ellipse(x, y - 0.04f * s, 2f * s, 0.36f * s, color.Light(0.55f)); }
            if (f.Grounded) d.Ellipse(x, y, f.Def.HalfWidth / 1000f * 2.6f * s, 0.16f * s, Theme.Ink.Fade(0.28f));
            if (f.Hitlag > 0 && f.State == FState.Hitstun) x += (w.Frame % 2 == 0 ? 1 : -1) * Math.Min(9, f.LaunchSpeed / 45f);

            if (f.State == FState.Attack)
            {
                var m = f.MoveDef;
                if (m.ChargeFrame > 0 && f.Charge > 0 && f.StateFrame <= m.ChargeFrame + 1) { float c = f.Charge / 60f; d.Glow(x, y + h * 0.5f, h * (0.7f + c * 0.5f), Theme.Yellow.Fade(0.35f + 0.35f * c * (0.6f + 0.4f * (float)Math.Sin(_time * 40)))); }
                DrawSwing(d, f, m, s);
            }
            bool blink = f.Invuln > 0 && w.Frame / 3 % 2 == 0 && f.State != FState.Respawn;
            float flash = Math.Max(a.Flash * 0.85f, blink ? 0.45f : 0);
            float sway = f.VX * f.Facing / 40f;
            FighterArt.Draw(d, f.DefId, f.Palette, a.Pose, x, y, h, f.Facing, _time + f.Slot, flash, 1, sway);

            if (f.State == FState.Shield || f.State == FState.ShieldStun)
            {
                float r = h * (0.32f + 0.32f * f.ShieldHp / Fighter.MaxShield);
                d.Circle(x, y + h * 0.5f, r, color.Light(0.25f).Fade(f.State == FState.ShieldStun ? 0.7f : 0.42f));
                d.Ring(x, y + h * 0.5f, r, Theme.Cloth.Fade(0.8f));
            }
            if (f.State == FState.ShieldBreak)
                for (int i = 0; i < 3; i++) { float o = _time * 5 + i * 2.1f; d.Rect(x + (float)Math.Cos(o) * h * 0.25f, y + h * 1.12f + (float)Math.Sin(o) * h * 0.06f, 0.2f * s, 0.2f * s, Theme.Yellow, 45); }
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

        private void DrawProjectile(DrawList d, Projectile p)
        {
            var def = p.Def;
            float s = _camera.Scale, x = _camera.SX(p.X / 1000f), y = _camera.SY(p.Y / 1000f), r = def.Radius / 1000f * s, dir = p.VX >= 0 ? 1 : -1;
            float spin = _time * 500 * -dir;
            switch (def.Name)
            {
                case "Gust Bolt": for (int i = 0; i < 4; i++) d.Triangle(x - dir * i * r * 0.55f, y + (float)Math.Sin(_time * 20 + i) * r * 0.2f, r * (1.5f - i * 0.28f), r * 1.4f, i == 0 ? Theme.Cloth : Col.Hex(0xA8E6EF).Fade(0.85f - i * 0.17f), -90 * dir); break;
                case "Boulder": d.Circle(x, y, r, Col.Hex(0x737985)); d.Rect(x, y, r * 1.55f, r * 1.55f, Col.Hex(0x8A8F98), spin * 0.4f); d.Rect(x, y, r * 0.6f, r * 0.6f, Col.Hex(0x37D3C4), 45 + spin * 0.4f); break;
                case "Shockwave": for (int i = -1; i <= 1; i++) d.Triangle(x + i * r * 0.6f, y - r * 0.1f, r * 0.8f, r * (i == 0 ? 2f : 1.3f), i == 0 ? Col.Hex(0xD9C9A8) : Col.Hex(0x9A7B57), i * 12); break;
                case "Spark": d.Glow(x, y, r * 2.6f, Col.Hex(0x4DE1FF, 0.7f)); d.Triangle(x, y, r * 1.1f, r * 2.6f, Theme.Yellow, -90 * dir); d.Rect(x, y, r, r, Theme.Cloth, spin); break;
                case "Tide Orb": d.Circle(x, y, r, Col.Hex(0x59B7E8, 0.75f)); d.Ring(x, y, r, Theme.Cloth); d.Ellipse(x - r * 0.3f, y + r * 0.35f, r * 0.5f, r * 0.3f, Theme.Cloth.Fade(0.9f), 30); break;
                case "Riptide": for (int i = 0; i < 4; i++) d.Circle(x - dir * i * r * 0.55f, y - r * 0.35f + (float)Math.Sin(_time * 14 + i) * r * 0.1f, r * (0.85f - i * 0.14f), i % 2 == 0 ? Col.Hex(0x3E9BD8) : Col.Hex(0x9BE0F5)); d.Triangle(x + dir * r * 0.4f, y + r * 0.4f, r, r * 1.1f, Theme.Cloth, -40 * dir); break;
                case "Lantern Buoy": float bob = (float)Math.Sin(_time * 4) * r * 0.1f; d.Glow(x, y + bob, r * 2.2f, Col.Hex(0xFFD98A, 0.6f)); d.Triangle(x, y - r * 0.4f + bob, r * 1.5f, r * 1.2f, Theme.Red); d.Rect(x, y + r * 0.35f + bob, r * 0.6f, r * 0.8f, Col.Hex(0xFFE9B0)); d.Rect(x, y + r * 0.82f + bob, r * 0.85f, r * 0.2f, Theme.Ink); break;
                case "Feather": d.Triangle(x, y, r * 1.1f, r * 3.2f, Theme.Cloth, -90 * dir + p.VY * 0.1f * dir); d.Triangle(x - dir * r * 0.6f, y, r * 0.8f, r * 1.8f, Col.Hex(0xF27B35), -90 * dir); break;
                case "Chain Hook": for (int i = 1; i < 7; i++) d.Ring(x - dir * i * r * 0.8f, y, r * 0.42f, Col.Hex(0xC9D2DC)); d.Triangle(x + dir * r * 0.2f, y, r * 1.8f, r * 1.8f, Col.Hex(0xF9E04B), -90 * dir); break;
                default: d.Glow(x, y, r * 1.9f, Col.Hex(0x9BFFD6, 0.7f)); d.Circle(x, y, r * 0.75f, Col.Hex(0x9BFFD6)); d.Circle(x, y, r * 0.45f, Theme.Cloth); break;
            }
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
