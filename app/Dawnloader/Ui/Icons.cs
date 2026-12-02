// Line icons on a 24x24 grid, shape for shape the same as the Windows app (the original PowerShell version, since removed from the repo Icons).
using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Dawnloader.Ui
{
    public static class Icons
    {
        public static void Draw(DrawingContext g, string name, Rect b, Color c)
        {
            if (string.IsNullOrEmpty(name)) return;
            if (name == "logo") { DrawLogo(g, b, c); return; }
            double k = b.Width / 24.0;
            Func<double, double, Point> P = (x, y) => new Point(b.X + x * k, b.Y + y * k);
            Func<double, double, double, double, Rect> R = (x, y, w, h) => new Rect(b.X + x * k, b.Y + y * k, w * k, h * k);
            var br = new SolidColorBrush(c);
            var pen = new Pen(br, Math.Max(1.4, 2.1 * k), null, PenLineCap.Round, PenLineJoin.Round);
            Action<Point[]> Lines = pts => g.DrawGeometry(null, pen, Poly(pts, false));
            Action<Point, Point> Line = (p1, p2) => g.DrawLine(pen, p1, p2);
            switch (name)
            {
                case "download":
                    Line(P(12, 3.5), P(12, 15)); Lines(new[] { P(6.5, 9.5), P(12, 15), P(17.5, 9.5) }); Line(P(4.5, 20), P(19.5, 20));
                    break;
                case "paste":
                    g.DrawRectangle(null, pen, R(5, 4.5, 14, 16.5), 2.2 * k, 2.2 * k);
                    g.DrawRectangle(br, null, R(8.5, 2.5, 7, 4.5), 1.4 * k, 1.4 * k);
                    Line(P(9, 11.5), P(15, 11.5)); Line(P(9, 15.5), P(13, 15.5));
                    break;
                case "clear":
                    Line(P(7, 7), P(17, 17)); Line(P(17, 7), P(7, 17));
                    break;
                case "folder":
                    g.DrawGeometry(null, pen, Poly(new[] { P(3, 6), P(9.5, 6), P(11.5, 8.5), P(21, 8.5), P(21, 19), P(3, 19) }, true));
                    break;
                case "open":
                    g.DrawGeometry(null, pen, Poly(new[] { P(3, 6), P(9.5, 6), P(11.5, 8.5), P(19, 8.5), P(19, 11), P(7, 11), P(3, 19) }, true));
                    Lines(new[] { P(3, 19), P(7, 11), P(22, 11), P(18, 19), P(3, 19) });
                    break;
                case "refresh":
                    g.DrawGeometry(null, pen, Arc(R(4.5, 4.5, 15, 15), -50, 290));
                    Lines(new[] { P(20.2, 3.5), P(19.3, 8.6), P(14.4, 7.6) });
                    break;
                case "video":
                    g.DrawRectangle(null, pen, R(2.5, 5, 19, 14), 3.2 * k, 3.2 * k);
                    g.DrawGeometry(br, null, Poly(new[] { P(10, 8.8), P(15.6, 12), P(10, 15.2) }, true));
                    break;
                case "audio":
                    Line(P(9.5, 17), P(9.5, 5.5)); Line(P(19.5, 15), P(19.5, 3.5));
                    g.DrawLine(new Pen(br, 3.2 * k), P(9.5, 5.2), P(19.5, 3.2));
                    g.DrawEllipse(br, null, R(3.5, 14.2, 7, 5.6)); g.DrawEllipse(br, null, R(13.5, 12.2, 7, 5.6));
                    break;
                case "pause":
                    g.DrawRectangle(br, null, R(6.5, 5, 4, 14), 1.2 * k, 1.2 * k); g.DrawRectangle(br, null, R(13.5, 5, 4, 14), 1.2 * k, 1.2 * k);
                    break;
                case "stop":
                    g.DrawRectangle(br, null, R(6, 6, 12, 12), 2.2 * k, 2.2 * k);
                    break;
                case "log":
                    Line(P(5, 7), P(19, 7)); Line(P(5, 12), P(19, 12)); Line(P(5, 17), P(14, 17));
                    break;
                case "check":
                    Lines(new[] { P(5, 12.5), P(10, 17.5), P(19, 7) });
                    break;
                case "info":
                    g.DrawEllipse(null, pen, R(3, 3, 18, 18)); Line(P(12, 11), P(12, 16.5)); g.DrawEllipse(br, null, R(10.7, 6.4, 2.6, 2.6));
                    break;
                case "play":
                    g.DrawGeometry(br, null, Poly(new[] { P(8, 5), P(19, 12), P(8, 19) }, true));
                    break;
                case "palette":
                    g.DrawEllipse(null, pen, R(3, 3, 18, 18));
                    g.DrawEllipse(br, null, R(7, 7.5, 3, 3)); g.DrawEllipse(br, null, R(11, 5.5, 3, 3)); g.DrawEllipse(br, null, R(15, 8, 3, 3));
                    g.DrawEllipse(br, null, R(13, 14, 4.5, 4.5));
                    break;
                case "chapters":   // a list with ticks
                    Lines(new[] { P(4, 7), P(5.6, 8.8), P(8.4, 5.4) }); Line(P(12, 7), P(20, 7));
                    Lines(new[] { P(4, 12.6), P(5.6, 14.4), P(8.4, 11) }); Line(P(12, 12.6), P(20, 12.6));
                    g.DrawRectangle(null, pen, R(4, 16.6, 4.4, 4.4), 1 * k, 1 * k); Line(P(12, 18.8), P(17, 18.8));
                    break;
                case "cut":
                    g.DrawEllipse(null, pen, R(3.5, 14.5, 5.5, 5.5)); g.DrawEllipse(null, pen, R(15, 14.5, 5.5, 5.5));
                    Line(P(8.2, 15.5), P(18, 3.5)); Line(P(15.8, 15.5), P(6, 3.5));
                    break;
                case "file":
                    Lines(new[] { P(14, 3), P(6, 3), P(6, 21), P(18, 21), P(18, 7), P(14, 3), P(14, 7), P(18, 7) });
                    Line(P(9, 12), P(15, 12)); Line(P(9, 16), P(15, 16));
                    break;
                case "list":
                    g.DrawEllipse(br, null, R(3.5, 5.5, 3, 3)); g.DrawEllipse(br, null, R(3.5, 10.5, 3, 3)); g.DrawEllipse(br, null, R(3.5, 15.5, 3, 3));
                    Line(P(9.5, 7), P(20, 7)); Line(P(9.5, 12), P(20, 12)); Line(P(9.5, 17), P(20, 17));
                    break;
            }
        }

        // the sunrise logo: a half sun with five rays, the horizon, and two fading reflection lines (drawn on a 96 x 96 grid)
        public static void DrawLogo(DrawingContext g, Rect b, Color sun)
        {
            double k = b.Width / 96.0;
            Func<double, double, Point> P = (x, y) => new Point(b.X + x * k, b.Y + y * k);
            Func<double, double, Pen> pen = (w, a) => new Pen(new SolidColorBrush(Color.FromArgb((byte)(sun.A * a), sun.R, sun.G, sun.B)), Math.Max(1.1, w * k), null, PenLineCap.Round);
            var half = new StreamGeometry();
            using (var c = half.Open())
            {
                c.BeginFigure(P(17, 58), true);
                c.ArcTo(P(79, 58), new Size(31 * k, 31 * k), 0, false, SweepDirection.Clockwise);
                c.EndFigure(true);
            }
            g.DrawGeometry(new SolidColorBrush(sun), null, half);
            foreach (var a in new[] { -90, -60, -120, -30, -150 })
            {
                double r = a * Math.PI / 180;
                g.DrawLine(pen(3.8, 1), P(48 + 36 * Math.Cos(r), 58 + 36 * Math.Sin(r)), P(48 + 45 * Math.Cos(r), 58 + 45 * Math.Sin(r)));
            }
            g.DrawLine(pen(4.2, 1), P(10, 58), P(86, 58));
            g.DrawLine(pen(3.8, 0.6), P(25, 67.5), P(71, 67.5));
            g.DrawLine(pen(3.8, 0.35), P(36, 76.5), P(60, 76.5));
        }

        static Geometry Poly(Point[] pts, bool closed)
        {
            var sg = new StreamGeometry();
            using (var c = sg.Open())
            {
                c.BeginFigure(pts[0], closed);
                for (int i = 1; i < pts.Length; i++) c.LineTo(pts[i]);
                c.EndFigure(closed);
            }
            return sg;
        }

        // GDI DrawArc: angles in degrees, clockwise from the x axis (y points down)
        static Geometry Arc(Rect r, double start, double sweep)
        {
            double cx = r.Center.X, cy = r.Center.Y, rx = r.Width / 2, ry = r.Height / 2;
            Func<double, Point> At = a => new Point(cx + rx * Math.Cos(a * Math.PI / 180), cy + ry * Math.Sin(a * Math.PI / 180));
            var sg = new StreamGeometry();
            using (var c = sg.Open())
            {
                c.BeginFigure(At(start), false);
                c.ArcTo(At(start + sweep), new Size(rx, ry), 0, Math.Abs(sweep) > 180, sweep > 0 ? SweepDirection.Clockwise : SweepDirection.CounterClockwise);
                c.EndFigure(false);
            }
            return sg;
        }
    }

    // a control that shows one icon
    public class IconView : Control
    {
        public static readonly StyledProperty<string> IconProperty = AvaloniaProperty.Register<IconView, string>(nameof(Icon));
        public static readonly StyledProperty<Color> ColorProperty = AvaloniaProperty.Register<IconView, Color>(nameof(Color), Colors.Black);
        static IconView() { AffectsRender<IconView>(IconProperty, ColorProperty); }
        public string Icon { get { return GetValue(IconProperty); } set { SetValue(IconProperty, value); } }
        public Color Color { get { return GetValue(ColorProperty); } set { SetValue(ColorProperty, value); } }
        public override void Render(DrawingContext g)
        {
            double s = Math.Min(Bounds.Width, Bounds.Height);
            Icons.Draw(g, Icon, new Rect((Bounds.Width - s) / 2, (Bounds.Height - s) / 2, s, s), Color);
        }
    }
}
