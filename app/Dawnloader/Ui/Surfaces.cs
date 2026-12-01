// Containers with a painted background: the header, the numbered cards and the clip box.
using System;
using Avalonia;
using Avalonia.Media;

namespace Dawnloader.Ui
{
    public class HeaderPanel : SkinPanel
    {
        protected override void Paint(DrawingContext g, Size size)
        {
            var k = Skins.Cur; double W = size.Width, H = size.Height;
            var grad = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative) };
            grad.GradientStops.Add(new GradientStop(k.HeadA, 0)); grad.GradientStops.Add(new GradientStop(k.HeadB, 1));
            g.FillRectangle(grad, new Rect(0, 0, W, H));
            if (k.Glass) g.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)), 1), new Point(0, H - 0.5), new Point(W, H - 0.5));
            double d = 42;
            IBrush tile = new SolidColorBrush(k.LogoBg);
            if (k.Glass)   // on the pale glass header a flat tile looks pasted on: a soft gradient in the skin's own colours
            {
                var gb = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative) };
                gb.GradientStops.Add(new GradientStop(k.Accent, 0)); gb.GradientStops.Add(new GradientStop(k.AccentDark, 1)); tile = gb;
            }
            g.DrawRectangle(tile, null, new Rect(20, (H - d) / 2, d, d), 11, 11);
            Icons.DrawLogo(g, new Rect(20 + 4.5, (H - d) / 2 + 4.5, d - 9, d - 9), k.LogoFg);
        }
    }

    public class Card : SkinPanel
    {
        public string Title, Step;
        public const double ContentTop = 46;
        public Card(string step, string title) { Step = step; Title = title; }
        protected override void Paint(DrawingContext g, Size size)
        {
            var k = Skins.Cur;
            g.DrawRectangle(new SolidColorBrush(k.Card), new Pen(new SolidColorBrush(k.Border), 1), new Rect(0.5, 0.5, Math.Max(0, size.Width - 1), Math.Max(0, size.Height - 1)), 12, 12);
            double d = 24; var badge = new Rect(16, 14, d, d);
            g.DrawEllipse(new SolidColorBrush(k.Accent), null, badge);
            Ty.DrawCenter(g, Step, Ty.Body, true, Colors.White, badge);
            Ty.DrawMid(g, Title, Ty.CardTitle, true, k.Text, new Rect(48, 14, 600, d));
        }
    }

    public class ClipBox : SkinPanel
    {
        protected override void Paint(DrawingContext g, Size size)
        {
            var k = Skins.Cur;
            g.DrawRectangle(new SolidColorBrush(k.ColHead), new Pen(new SolidColorBrush(k.Border), 1), new Rect(0.5, 0.5, Math.Max(0, size.Width - 1), Math.Max(0, size.Height - 1)), 10, 10);
            double d = 18;
            Icons.Draw(g, "cut", new Rect(14, 13, d, d), k.Accent);
            double x = 14 + d + 8;
            var t = Ty.Text("Clip a part", Ty.Title, true, k.Text);
            g.DrawText(t, new Point(x, 13 + (d - t.Height) / 2));
            var o = Ty.Text("optional", Ty.Small, false, k.Hint);
            g.DrawText(o, new Point(x + t.WidthIncludingTrailingWhitespace + 8, 13 + (d - o.Height) / 2 + 1));
        }
    }
}
