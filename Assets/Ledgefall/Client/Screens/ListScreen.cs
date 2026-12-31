using System;
using System.Collections.Generic;

namespace Ledgefall.Client
{
    public sealed class MenuItem
    {
        public string Label = "", Hint = "";
        public Func<string> Value;
        public Action<int> Change;
        public Action Act;
        public Func<bool> Enabled = () => true;
    }

    /// <summary>
    /// Shared behaviour for every vertical menu: controller, keyboard and mouse navigation, values that change
    /// left and right, and scrolling.
    /// </summary>
    public abstract class ListScreen : Screen
    {
        protected const float RowH = 70, Left = -860;
        protected virtual float RowW => 820;
        protected readonly List<MenuItem> Items = new List<MenuItem>();
        protected int Index;
        protected virtual string Title => "";
        protected virtual string Subtitle => "";
        protected virtual int VisibleRows => 9;
        protected virtual float TopY => 250;
        private int _scroll;

        protected MenuItem Add(string label, Action act, string hint = "") { var i = new MenuItem { Label = label, Act = act, Hint = hint }; Items.Add(i); return i; }
        protected MenuItem Add(string label, Func<string> value, Action<int> change, string hint = "") { var i = new MenuItem { Label = label, Value = value, Change = change, Hint = hint }; Items.Add(i); return i; }
        protected MenuItem Toggle(string label, Func<bool> get, Action<bool> set, string hint = "") => Add(label, () => get() ? "On" : "Off", _ => set(!get()), hint);

        protected virtual void Cancel() { App.Sound(Sfx.Back); App.Pop(); }

        public override void Tick()
        {
            foreach (var n in App.Input.Navs.ToArray())
            {
                if (n.Y != 0) Step(-n.Y);
                else if (n.X != 0) ChangeValue(n.X);
                else if (n.Accept || n.Start) { Activate(); return; }
                else if (n.Back) { Cancel(); return; }
            }
            if (App.Pointer.RightClicked) { Cancel(); return; }
            if (!App.Pointer.Moved && !App.Pointer.Clicked) return;
            for (int r = 0; r < VisibleRows && r + _scroll < Items.Count; r++)
            {
                float y = TopY - r * RowH;
                if (App.Pointer.X < Left || App.Pointer.X > Left + RowW || Math.Abs(App.Pointer.Y - y) > RowH / 2) continue;
                int i = r + _scroll;
                if (!Items[i].Enabled()) return;
                if (i != Index) { Index = i; App.Sound(Sfx.Move, 0.6f); }
                if (!App.Pointer.Clicked) return;
                if (Items[i].Change != null && App.Pointer.X < Left + RowW - 240) ChangeValue(-1); else if (Items[i].Change != null) ChangeValue(1); else Activate();
                return;
            }
        }

        private void Step(int by)
        {
            for (int n = 0; n < Items.Count; n++)
            {
                Index = (Index + by + Items.Count) % Items.Count;
                if (Items[Index].Enabled()) break;
            }
            Reveal();
            App.Sound(Sfx.Move, 0.7f);
        }

        private void Reveal() => _scroll = Math.Max(0, Math.Min(Math.Max(Index - VisibleRows + 1, Math.Min(_scroll, Index)), Math.Max(0, Items.Count - VisibleRows)));

        private void ChangeValue(int by)
        {
            var i = Items[Index];
            if (i.Change == null || !i.Enabled()) return;
            i.Change(by);
            App.Sound(Sfx.Move);
        }

        private void Activate()
        {
            var i = Items[Index];
            if (!i.Enabled()) return;
            if (i.Act != null) { App.Sound(Sfx.Select); i.Act(); }
            else ChangeValue(1);
        }

        protected void DrawList_(DrawList d)
        {
            for (int r = 0; r < VisibleRows && r + _scroll < Items.Count; r++)
            {
                var item = Items[r + _scroll];
                bool on = r + _scroll == Index, enabled = item.Enabled();
                float y = TopY - r * RowH, h = RowH - 8;
                if (on) { d.Rect(Left + RowW / 2, y, RowW, h, Theme.Yellow); d.Rect(Left - 9, y, 18, h, Theme.Red); }
                var c = on ? Theme.Ink : enabled ? Theme.Cloth : Theme.Muted.Fade(0.45f);
                d.Text(item.Label, Left + 28, y, 36, c, Align.Left);
                if (item.Value == null) continue;
                float vx = Left + RowW - 190;
                d.Text(item.Value(), vx, y, 32, c, Align.Center);
                if (on && item.Change != null) { d.Triangle(vx - 165, y, 24, 18, Theme.Ink, 90); d.Triangle(vx + 165, y, 24, 18, Theme.Ink, -90); }
            }
            if (_scroll > 0) d.Triangle(Left + RowW / 2, TopY + RowH * 0.68f, 30, 14, Theme.Yellow);
            if (_scroll + VisibleRows < Items.Count) d.Triangle(Left + RowW / 2, TopY - (VisibleRows - 0.32f) * RowH, 30, 14, Theme.Yellow, 180);
        }

        public override void Draw(DrawList d)
        {
            Ui.Backdrop(d, App.Time);
            Ui.Header(d, Title, Subtitle);
            DrawList_(d);
            Ui.Hint(d, Items.Count > 0 ? Items[Index].Hint : "");
            Ui.Footer(d, App, Items.Count > 0 && Items[Index].Change != null ? "Left / Right  Change" : App.Input.MenuPrompt("accept") + "  Select", App.Input.MenuPrompt("back") + "  Back");
        }
    }

    public static class Ui
    {
        public static void Backdrop(DrawList d, float time)
        {
            d.Rect(0, 0, 1960, 1120, Theme.Deep);
            // A string of signal flags across the right edge, moving slowly in the wind.
            for (int i = 0; i < 9; i++)
            {
                float y = 470 - i * 118, x = 838 + (float)Math.Sin(time * 1.3f + i * 0.7f) * 14, tilt = (float)Math.Sin(time * 1.3f + i * 0.7f + 0.8f) * 4;
                var a = Theme.Players[i % 4].Dark(0.25f);
                d.Rect(x, y, 116, 92, a, tilt);
                if (i % 3 == 0) d.Rect(x, y, 48, 38, Theme.Cloth.Dark(0.2f), tilt);
                else if (i % 3 == 1) d.Rect(x, y, 116, 28, Theme.Cloth.Dark(0.2f), tilt);
                else d.Circle(x, y, 24, Theme.Cloth.Dark(0.2f));
            }
            d.Line(838, 560, 838, -560, 4, Theme.Cloth.Fade(0.35f));
        }

        public static void Header(DrawList d, string title, string subtitle)
        {
            d.Text(title, -860, 432, 78, Theme.Cloth, Align.Left);
            if (!string.IsNullOrEmpty(subtitle)) d.Text(subtitle, -856, 362, 30, Theme.Muted, Align.Left, false);
        }

        public static void Hint(DrawList d, string text) => d.Text(text, -860, -432, 28, Theme.Muted, Align.Left, false);

        public static void Footer(DrawList d, App app, params string[] prompts)
        {
            d.Rect(0, -510, 1960, 62, Theme.Ink);
            float x = -860;
            foreach (string p in prompts) { d.Text(p, x, -508, 26, Theme.Cloth, Align.Left, false); x += 60 + p.Length * 14.5f; }
            d.Text("v" + app.Platform.Version, 900, -508, 22, Theme.Muted.Fade(0.7f), Align.Right, false);
        }
    }

    /// <summary>A question or message with buttons, on top of whatever was there.</summary>
    public sealed class DialogScreen : ListScreen
    {
        private readonly string _title, _text;
        private readonly Action _cancel;
        public override bool Overlay => true;
        protected override float TopY => 20;

        public DialogScreen(string title, string text, Action cancel, params (string label, Action act)[] options)
        {
            _title = title;
            _text = text;
            _cancel = cancel;
            foreach (var o in options) Add(o.label, () => { App.Pop(); o.act?.Invoke(); });
        }

        protected override void Cancel() { App.Sound(Sfx.Back); App.Pop(); _cancel?.Invoke(); }

        public override void Draw(DrawList d)
        {
            d.Rect(0, 0, 1960, 1120, Theme.Ink.Fade(0.72f));
            d.Rect(0, 20, 1960, 470, Theme.Panel);
            d.Rect(0, 249, 1960, 12, Theme.Yellow);
            d.Text(_title, -860, 185, 54, Theme.Cloth, Align.Left);
            d.Text(_text, -856, 110, 30, Theme.Muted, Align.Left, false);
            DrawList_(d);
        }
    }
}
