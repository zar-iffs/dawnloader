// Text sizes, text drawing and the base classes that repaint when the skin changes.
using System;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Dawnloader.Ui
{
    public static class Ty
    {
        // the Windows app's sizes in pixels (T.Init)
        public const double Body = 13.5, Small = 12, CardTitle = 15, Big = 17, TileTitle = 15, Header = 22, HeaderSub = 13, Title = 14;

        // the wordmark font (Outfit SemiBold, bundled; licence in Assets/Fonts/OFL.txt)
        // the one font the whole window uses (Inter, bundled; the system font if it is missing). Controls are measured before they are shown, so every
        // control that is sized from its text must get this font explicitly - otherwise it is measured in one font and drawn in another.
        public static readonly FontFamily Family = new FontFamily("fonts:Inter#Inter, $Default");
        public static readonly FontFamily Brand = new FontFamily("avares://Dawnloader/Assets/Fonts#Outfit");
        public static Typeface Face(bool bold) { return new Typeface(Family, FontStyle.Normal, bold ? FontWeight.Bold : FontWeight.Normal); }

        public static FormattedText Text(string s, double px, bool bold, Color c, bool underline = false)
        {
            var ft = new FormattedText(s ?? "", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, Face(bold), px, new SolidColorBrush(c));
            if (underline) ft.SetTextDecorations(TextDecorations.Underline);
            return ft;
        }

        public static double Width(string s, double px, bool bold) { return Text(s, px, bold, Colors.Black).WidthIncludingTrailingWhitespace; }

        public static void Draw(DrawingContext g, string s, double px, bool bold, Color c, Point at) { g.DrawText(Text(s, px, bold, c), at); }

        // text centred vertically in a box, left-aligned
        public static void DrawMid(DrawingContext g, string s, double px, bool bold, Color c, Rect box)
        {
            var ft = Text(s, px, bold, c);
            g.DrawText(ft, new Point(box.X, box.Y + (box.Height - ft.Height) / 2));
        }

        // text centred both ways
        public static void DrawCenter(DrawingContext g, string s, double px, bool bold, Color c, Rect box)
        {
            var ft = Text(s, px, bold, c);
            g.DrawText(ft, new Point(box.X + (box.Width - ft.WidthIncludingTrailingWhitespace) / 2, box.Y + (box.Height - ft.Height) / 2));
        }

        // a site/browser letter on a rounded plate (Pics.Letter in the Windows app)
        public static void Letter(DrawingContext g, Rect r, string letter, Color bg, Color fg)
        {
            if (bg.A > 0) g.DrawRectangle(new SolidColorBrush(bg), null, r, r.Width * 0.28, r.Width * 0.28);
            DrawCenter(g, letter, r.Height * 0.52, true, fg, r);
        }

        public static Color WithAlpha(Color c, int a) { return Color.FromArgb((byte)a, c.R, c.G, c.B); }
    }

    // a hand-drawn control that repaints when the skin changes
    public abstract class SkinControl : Control
    {
        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); Skins.Changed += Repaint; }
        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { Skins.Changed -= Repaint; base.OnDetachedFromVisualTree(e); }
        void Repaint() { InvalidateVisual(); }
    }

    // a hand-drawn container (header, card, clip box) that repaints when the skin changes.
    // Panel.Render is sealed in Avalonia, so the background is drawn by a first child that fills the panel.
    public abstract class SkinPanel : AnchorCanvas
    {
        sealed class Painter : SkinControl
        {
            readonly SkinPanel owner;
            public Painter(SkinPanel o) { owner = o; IsHitTestVisible = false; }
            public override void Render(DrawingContext g) { owner.Paint(g, Bounds.Size); }
        }
        readonly Painter painter;
        protected SkinPanel() { painter = new Painter(this); Children.Add(painter); }
        protected abstract void Paint(DrawingContext g, Size size);
        public new void InvalidateVisual() { painter.InvalidateVisual(); }
        protected override bool FillsPanel(Control c) { return c == painter; }
    }
}
