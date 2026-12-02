// Hand-drawn controls, ported from the Windows app (the original PowerShell version, since removed from the repo): FlatButton, Tile, Bar, ChoiceRow, ClipBar, SiteStrip.
using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Dawnloader.Core;

namespace Dawnloader.Ui
{
    // clickable, with hover/press states
    public abstract class Pressable : SkinControl
    {
        protected bool hover, down;
        protected Pressable() { Focusable = true; Cursor = new Cursor(StandardCursorType.Hand); }
        protected override void OnPointerEntered(PointerEventArgs e) { hover = true; InvalidateVisual(); base.OnPointerEntered(e); }
        protected override void OnPointerExited(PointerEventArgs e) { hover = false; down = false; InvalidateVisual(); base.OnPointerExited(e); }
        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed && IsEffectivelyEnabled) { down = true; Focus(); InvalidateVisual(); e.Handled = true; }
            base.OnPointerPressed(e);
        }
        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            bool was = down; down = false; InvalidateVisual();
            if (was && IsEffectivelyEnabled && new Rect(Bounds.Size).Contains(e.GetPosition(this))) { e.Handled = true; Activate(); }
            base.OnPointerReleased(e);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if ((e.Key == Key.Space || e.Key == Key.Enter) && IsEffectivelyEnabled) { e.Handled = true; Activate(); }
            base.OnKeyDown(e);
        }
        protected override void OnGotFocus(GotFocusEventArgs e) { InvalidateVisual(); base.OnGotFocus(e); }
        protected override void OnLostFocus(Avalonia.Interactivity.RoutedEventArgs e) { InvalidateVisual(); base.OnLostFocus(e); }
        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);
            if (change.Property == IsEnabledProperty) InvalidateVisual();
        }
        protected abstract void Activate();
        protected bool ShowFocus { get { return IsFocused && IsKeyboardFocusWithin && FocusManagerShowsCues; } }
        bool FocusManagerShowsCues { get { return true; } }
    }

    public class FlatButton : Pressable
    {
        string text; public string IconName; public int Kind;   // 0 primary, 1 secondary, 2 danger, 3 on-header, 4 subtle
        public double FontPx = Ty.Body; public bool Bold = true;
        public event Action Click;
        public FlatButton(string text, string icon, int kind) { this.text = text; IconName = icon; Kind = kind; }
        public string Text { get { return text; } set { text = value; InvalidateVisual(); } }
        protected override void Activate() { if (Click != null) Click(); }
        public void PerformClick() { if (IsEnabled) Activate(); }

        public double PreferredWidth(double height)
        {
            if (string.IsNullOrEmpty(text)) return height;
            double icon = string.IsNullOrEmpty(IconName) ? 0 : (int)(height * 0.46) + 8;
            return Math.Ceiling(Ty.Width(text, FontPx, Bold)) + icon + 32;
        }

        public override void Render(DrawingContext g)
        {
            var k = Skins.Cur; double W = Bounds.Width, H = Bounds.Height;
            Color bg, fg, border;
            switch (Kind)
            {
                case 0: bg = down ? k.AccentDark : (hover ? k.AccentHover : k.Accent); fg = Colors.White; border = bg; break;
                case 2: bg = down || hover ? k.DangerHover : k.DangerBg; fg = k.Bad; border = k.DangerBorder; break;
                case 3: bg = Ty.WithAlpha(k.HeadBtn, hover ? 70 : 38); fg = k.HeadBtn; border = Ty.WithAlpha(k.HeadBtn, 105); break;
                case 4: bg = hover ? k.Soft : Colors.Transparent; fg = k.Muted; border = hover ? k.Border : Colors.Transparent; break;
                default: bg = down ? k.Down : (hover ? k.Hover : k.Input); fg = k.Text; border = hover ? k.BorderHover : k.Border; break;
            }
            if (!IsEffectivelyEnabled)
            {
                if (Kind == 0) { bg = k.AccentOff; border = bg; fg = Colors.White; }
                else fg = k.TextOff;
            }
            var r = new Rect(0.5, 0.5, Math.Max(0, W - 1), Math.Max(0, H - 1));
            g.DrawRectangle(bg.A > 0 ? new SolidColorBrush(bg) : null, border.A > 0 ? new Pen(new SolidColorBrush(border), 1) : null, r, 8, 8);
            if (IsFocused && IsKeyboardFocusWithin && Kind != 3 && FocusVisual) g.DrawRectangle(null, new Pen(new SolidColorBrush(Ty.WithAlpha(k.Accent, 120)), 2), r, 8, 8);
            bool hasText = !string.IsNullOrEmpty(text);
            var ft = hasText ? Ty.Text(text, FontPx, Bold, fg) : null;
            double iconSz = string.IsNullOrEmpty(IconName) ? 0 : Math.Min(H * (hasText ? 0.46 : 0.56), 26);
            double gap = iconSz > 0 && hasText ? 8 : 0;
            double total = iconSz + gap + (hasText ? ft.WidthIncludingTrailingWhitespace : 0);
            double x = (W - total) / 2;
            if (iconSz > 0) Icons.Draw(g, IconName, new Rect(x, (H - iconSz) / 2, iconSz, iconSz), fg);
            if (hasText) g.DrawText(ft, new Point(x + iconSz + gap, (H - ft.Height) / 2));
        }
        public bool FocusVisual;   // set by the window when the keyboard was used (like WinForms ShowFocusCues)
    }

    public class Tile : Pressable
    {
        public string Title, Sub, IconName; bool on;
        public event Action Picked;
        public Tile(string title, string sub, string icon) { Title = title; Sub = sub; IconName = icon; }
        public bool IsChecked { get { return on; } set { on = value; InvalidateVisual(); } }
        protected override void Activate() { if (Picked != null) Picked(); }
        public override void Render(DrawingContext g)
        {
            var k = Skins.Cur; double W = Bounds.Width, H = Bounds.Height;
            var r = new Rect(1, 1, Math.Max(0, W - 2), Math.Max(0, H - 2));
            Color bg = on ? k.AccentTint : (hover ? k.Hover : k.Input);
            Color bd = on ? k.Accent : (hover ? k.BorderHover : k.Border);
            g.DrawRectangle(new SolidColorBrush(bg), new Pen(new SolidColorBrush(bd), on ? 2 : 1), r, 10, 10);
            double c = H * 0.6, cx = 11, cy = (H - c) / 2;
            g.DrawEllipse(new SolidColorBrush(on ? k.Accent : k.Soft), null, new Rect(cx, cy, c, c));
            Icons.Draw(g, IconName, new Rect(cx + c * 0.2, cy + c * 0.2, c * 0.6, c * 0.6), on ? Colors.White : k.Muted);
            double tx = cx + c + 10;
            var t1 = Ty.Text(Title, Ty.TileTitle, true, IsEffectivelyEnabled ? k.Text : k.Muted);
            var t2 = Ty.Text(Sub, Ty.Small, false, k.Muted);
            double top = (H - t1.Height - t2.Height - 2) / 2;
            g.DrawText(t1, new Point(tx, top)); g.DrawText(t2, new Point(tx, top + t1.Height + 2));
        }
    }

    public class Bar : SkinControl
    {
        double v;
        public double Value { get { return v; } set { v = Math.Max(0, Math.Min(1, value)); InvalidateVisual(); } }
        public override void Render(DrawingContext g)
        {
            double W = Bounds.Width, H = Bounds.Height, rad = H / 2;
            g.DrawRectangle(new SolidColorBrush(Skins.Cur.Track), null, new Rect(0, 0, W, H), rad, rad);
            if (v > 0.001) g.DrawRectangle(new SolidColorBrush(Skins.Cur.Accent), null, new Rect(0, 0, Math.Max(H, W * v), H), rad, rad);
        }
    }

    // a row of small choice chips (the "Sign in with" browser picker)
    public class ChoiceRow : SkinControl
    {
        public class Choice { public int Value; public string Text, Tip, Letter, IconName; public Bitmap Img; public bool Show = true; }
        public List<Choice> Items = new List<Choice>();   // in display order
        int sel, hot = -1;
        public event Action SelectionChanged;
        public event Action Picked;     // the already-selected choice was clicked again (e.g. pick another cookies file)
        public ChoiceRow() { Focusable = true; RenderOptions.SetBitmapInterpolationMode(this, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality); }

        public int SelectedIndex
        {
            get { return sel; }
            set { if (sel == value) return; sel = value; InvalidateVisual(); if (SelectionChanged != null) SelectionChanged(); }
        }
        public Choice Selected { get { foreach (var c in Items) if (c.Value == sel) return c; return null; } }

        List<KeyValuePair<Choice, Rect>> Chips()
        {
            var l = new List<KeyValuePair<Choice, Rect>>(); double x = 0, H = Bounds.Height > 0 ? Bounds.Height : 32;
            foreach (var c in Items)
            {
                if (!c.Show && c.Value != sel) continue;
                double w = c.Text != null ? Math.Ceiling(Ty.Width(c.Text, Ty.Body, false)) + 20 : H;
                l.Add(new KeyValuePair<Choice, Rect>(c, new Rect(x, 0, w, H))); x += w + 6;
            }
            return l;
        }
        public List<Rect> ChipRects() { var r = new List<Rect>(); foreach (var kv in Chips()) r.Add(kv.Value); return r; }
        public double PreferredW() { var l = Chips(); return l.Count == 0 ? 0 : l[l.Count - 1].Value.Right + 1; }

        public override void Render(DrawingContext g)
        {
            var k = Skins.Cur; bool en = IsEffectivelyEnabled;
            foreach (var kv in Chips())
            {
                var c = kv.Key; var r = kv.Value; bool on = c.Value == sel, h = c.Value == hot && en;
                Color bg = on ? k.AccentTint : h ? k.Hover : k.Input, bd = on ? k.Accent : h ? k.BorderHover : k.Border;
                if (!en) bd = k.Border;
                g.DrawRectangle(new SolidColorBrush(bg), new Pen(new SolidColorBrush(bd), on ? 2 : 1), new Rect(r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2), 8, 8);
                var ir = r.Deflate(6);
                Color fg = !en ? k.TextOff : on ? k.Accent : k.Text;
                if (c.Text != null) Ty.DrawCenter(g, c.Text, Ty.Body, on, fg, r);
                else if (c.Img != null) { using (g.PushOpacity(en ? 1 : 0.45)) g.DrawImage(c.Img, ir); }
                else if (c.IconName != null) Icons.Draw(g, c.IconName, ir, fg);
                else Ty.Letter(g, ir, c.Letter, k.Soft, fg);
            }
        }
        int HitTest(Point pt) { foreach (var kv in Chips()) if (kv.Value.Contains(pt)) return kv.Key.Value; return -1; }
        protected override void OnPointerMoved(PointerEventArgs e)
        {
            int h = HitTest(e.GetPosition(this));
            if (h != hot)
            {
                hot = h; Cursor = new Cursor(h >= 0 && IsEffectivelyEnabled ? StandardCursorType.Hand : StandardCursorType.Arrow); InvalidateVisual();
                string t = null; foreach (var c in Items) if (c.Value == h) t = c.Tip;
                ToolTip.SetTip(this, t); ToolTip.SetIsOpen(this, false);
            }
            base.OnPointerMoved(e);
        }
        protected override void OnPointerExited(PointerEventArgs e) { hot = -1; InvalidateVisual(); base.OnPointerExited(e); }
        protected override void OnPointerPressed(PointerPressedEventArgs e) { Focus(); e.Handled = true; base.OnPointerPressed(e); }
        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            int h = HitTest(e.GetPosition(this));
            if (e.InitialPressMouseButton == MouseButton.Left && h >= 0 && IsEffectivelyEnabled)
            {
                if (h == sel && Picked != null) Picked();
                SelectedIndex = h;
            }
            base.OnPointerReleased(e);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            var l = Chips(); int i = l.FindIndex(kv => kv.Key.Value == sel);
            if (e.Key == Key.Left && i > 0) { SelectedIndex = l[i - 1].Key.Value; e.Handled = true; }
            if (e.Key == Key.Right && i >= 0 && i < l.Count - 1) { SelectedIndex = l[i + 1].Key.Value; e.Handled = true; }
            base.OnKeyDown(e);
        }
    }

    // clip range slider with two handles
    public class ClipBar : SkinControl
    {
        public double Duration, Start, End;
        int drag; double grab;
        public event Action<bool> Changed;   // true = user let go
        bool Live { get { return IsEffectivelyEnabled && Duration > 0; } }
        double X0 { get { return 10; } }
        double X1 { get { return Bounds.Width - 10; } }
        const double Tyy = 12;
        double Px(double t) { return Duration <= 0 ? X0 : X0 + Math.Max(0, Math.Min(Duration, t)) / Duration * (X1 - X0); }
        double Tm(double x) { return Duration <= 0 ? 0 : Math.Max(0, Math.Min(Duration, (x - X0) / (X1 - X0) * Duration)); }
        public void Set(double dur, double s, double e) { Duration = dur; Start = s; End = e; InvalidateVisual(); }
        static string Clock(double sec) { return sec < 0.5 ? "0:00" : Fmtx.Dur(sec); }

        public override void Render(DrawingContext g)
        {
            var k = Skins.Cur; double th = 6, r = 8, W = Bounds.Width;
            g.DrawRectangle(new SolidColorBrush(k.Track), null, new Rect(X0, Tyy - th / 2, Math.Max(0, X1 - X0), th), th / 2, th / 2);
            if (!Live) return;
            double a = Px(Start), z = Px(End);
            g.DrawRectangle(new SolidColorBrush(k.Accent), null, new Rect(a, Tyy - th / 2, Math.Max(th, z - a), th), th / 2, th / 2);
            foreach (var x in new[] { a, z })
                g.DrawEllipse(Brushes.White, new Pen(new SolidColorBrush(k.Accent), 2), new Point(x, Tyy), r, r);
            // times under the handles, kept apart and inside the control
            var fa = Ty.Text(Clock(Start), Ty.Small, false, k.Muted); var fz = Ty.Text(Clock(End), Ty.Small, false, k.Muted);
            double wa = fa.WidthIncludingTrailingWhitespace, wz = fz.WidthIncludingTrailingWhitespace;
            double la = Math.Max(0, Math.Min(W - wa, a - wa / 2)), lz = Math.Max(0, Math.Min(W - wz, z - wz / 2)), gap = 6;
            if (lz < la + wa + gap)
            {
                double mid = (a + z) / 2; la = mid - wa - gap / 2; lz = mid + gap / 2;
                if (la < 0) { lz -= la; la = 0; }
                if (lz + wz > W) { la -= lz + wz - W; lz = W - wz; }
                la = Math.Max(0, la);
            }
            double ty = Tyy + r + 4;
            g.DrawText(fa, new Point(la, ty)); g.DrawText(fz, new Point(lz, ty));
        }
        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            if (!Live || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
            double a = Px(Start), z = Px(End), x = e.GetPosition(this).X;
            if (Math.Abs(x - a) <= 12 || Math.Abs(x - z) <= 12) drag = Math.Abs(x - a) < Math.Abs(x - z) || (Math.Abs(x - a) == Math.Abs(x - z) && x < a) ? 1 : 2;
            else if (x > a && x < z) { drag = 3; grab = Tm(x) - Start; }
            else { drag = x < a ? 1 : 2; MoveTo(x); }
            e.Pointer.Capture(this); e.Handled = true;
        }
        void MoveTo(double x)
        {
            double t = Tm(x), minGap = Math.Min(1.0, Duration / 2);
            if (drag == 1) Start = Math.Min(t, End - minGap);
            else if (drag == 2) End = Math.Max(t, Start + minGap);
            else if (drag == 3) { double len = End - Start; Start = Math.Max(0, Math.Min(Duration - len, t - grab)); End = Start + len; }
            Start = Math.Round(Start); End = Math.Round(End); if (End > Duration) End = Duration;
            InvalidateVisual(); if (Changed != null) Changed(false);
        }
        protected override void OnPointerMoved(PointerEventArgs e)
        {
            double x = e.GetPosition(this).X;
            if (drag != 0) MoveTo(x);
            else if (Live)
            {
                double a = Px(Start), z = Px(End);
                Cursor = new Cursor(Math.Abs(x - a) <= 12 || Math.Abs(x - z) <= 12 ? StandardCursorType.SizeWestEast : x > a && x < z ? StandardCursorType.Hand : StandardCursorType.Arrow);
            }
            base.OnPointerMoved(e);
        }
        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            if (drag != 0) { drag = 0; e.Pointer.Capture(null); if (Changed != null) Changed(true); }
            base.OnPointerReleased(e);
        }
    }

    // the site icons under the title in the header, plus "+ 1000 more sites"
    public class SiteStrip : SkinControl
    {
        public class SiteInfo { public string Name, Letter; public Bitmap Img; }
        public List<SiteInfo> Sites = new List<SiteInfo>();
        public string MoreText = "+ 1000 more sites";
        public event Action MoreClicked;
        int hot = -2;
        const double Ic = 20, Gap = 6;
        Rect IconRect(int i) { return new Rect(i * (Ic + Gap), (Bounds.Height - Ic) / 2, Ic, Ic); }
        Rect MoreRect()
        {
            var ft = Ty.Text(MoreText, Ty.HeaderSub, false, Colors.Black);
            return new Rect(Sites.Count * (Ic + Gap) + 4, (Bounds.Height - ft.Height) / 2, ft.WidthIncludingTrailingWhitespace, ft.Height);
        }
        public double PreferredW() { return Sites.Count * (Ic + Gap) + 4 + Ty.Width(MoreText, Ty.HeaderSub, false) + 2; }
        public override void Render(DrawingContext g)
        {
            var k = Skins.Cur;
            for (int i = 0; i < Sites.Count; i++)
            {
                var r = IconRect(i); var s = Sites[i];
                // white plate so every site icon reads on any header colour
                g.DrawRectangle(new SolidColorBrush(Color.FromArgb((byte)(hot == i ? 255 : 238), 255, 255, 255)), null, r, 5, 5);
                if (s.Img != null) g.DrawImage(s.Img, r.Deflate(3));
                else Ty.Letter(g, r.Deflate(2), s.Letter, Colors.Transparent, Color.FromRgb(60, 66, 80));
            }
            var mr = MoreRect();
            g.DrawText(Ty.Text(MoreText, Ty.HeaderSub, false, hot == -1 ? k.HeadText : k.HeadSub, hot == -1), mr.TopLeft);
        }
        int HitTest(Point pt)
        {
            if (MoreRect().Inflate(3).Contains(pt)) return -1;
            for (int i = 0; i < Sites.Count; i++) if (IconRect(i).Contains(pt)) return i;
            return -2;
        }
        protected override void OnPointerMoved(PointerEventArgs e)
        {
            int h = HitTest(e.GetPosition(this));
            if (h != hot)
            {
                hot = h; Cursor = new Cursor(h == -2 ? StandardCursorType.Arrow : StandardCursorType.Hand);
                ToolTip.SetTip(this, h >= 0 ? Sites[h].Name + "  -  click for the full list" : h == -1 ? "See every site Dawnloader can download from" : null);
                InvalidateVisual();
            }
            base.OnPointerMoved(e);
        }
        protected override void OnPointerExited(PointerEventArgs e) { hot = -2; InvalidateVisual(); base.OnPointerExited(e); }
        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton == MouseButton.Left && HitTest(e.GetPosition(this)) != -2 && MoreClicked != null) MoreClicked();
            base.OnPointerReleased(e);
        }
    }
}
