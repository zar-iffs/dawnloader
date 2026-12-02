// Places children at fixed positions like the Windows app does, and keeps them anchored to the
// left/top/right/bottom edges when the window is resized (WinForms "Anchor").
using System;
using Avalonia;
using Avalonia.Controls;

namespace Dawnloader.Ui
{
    [Flags] public enum Anchor { Left = 1, Top = 2, Right = 4, Bottom = 8, TopLeft = 3, TopRight = 6, TopLR = 7, All = 15, BottomLR = 13, BottomRight = 12 }

    public class AnchorCanvas : Panel
    {
        public static readonly AttachedProperty<Rect> BoxProperty = AvaloniaProperty.RegisterAttached<AnchorCanvas, Control, Rect>("Box");
        public static readonly AttachedProperty<Anchor> AnchorProperty = AvaloniaProperty.RegisterAttached<AnchorCanvas, Control, Anchor>("Anchor", Anchor.TopLeft);

        // size the child positions were designed for
        public double DesignWidth, DesignHeight;
        public Size MinDesign;   // the smallest size this panel's content can be squeezed to (0 = it always asks for its design size); lets a window scaled by the text size use a shorter or narrower area

        static AnchorCanvas()
        {
            AffectsParentArrange<AnchorCanvas>(BoxProperty, AnchorProperty);
            AffectsParentMeasure<AnchorCanvas>(BoxProperty);
        }

        public T Put<T>(T c, double x, double y, double w, double h, Anchor a = Anchor.TopLeft) where T : Control
        {
            c.SetValue(BoxProperty, new Rect(x, y, w, h)); c.SetValue(AnchorProperty, a);
            if (!Children.Contains(c)) Children.Add(c);
            return c;
        }

        public static void Move(Control c, double x, double y, double w, double h) { c.SetValue(BoxProperty, new Rect(x, y, w, h)); }
        public static Rect BoxOf(Control c) { return c.GetValue(BoxProperty); }

        protected virtual bool FillsPanel(Control c) { return false; }

        public Rect Place(Control c, Size size)
        {
            if (FillsPanel(c)) return new Rect(size);
            var b = c.GetValue(BoxProperty); var a = c.GetValue(AnchorProperty);
            double dx = DesignWidth > 0 ? size.Width - DesignWidth : 0, dy = DesignHeight > 0 ? size.Height - DesignHeight : 0;
            double x = b.X, y = b.Y, w = b.Width, h = b.Height;
            bool l = (a & Anchor.Left) != 0, r = (a & Anchor.Right) != 0, t = (a & Anchor.Top) != 0, bt = (a & Anchor.Bottom) != 0;
            if (l && r) w += dx; else if (r) x += dx; else if (!l) x += dx / 2;
            if (t && bt) h += dy; else if (bt) y += dy; else if (!t) y += dy / 2;
            return new Rect(x, y, Math.Max(0, w), Math.Max(0, h));
        }

        protected override Size MeasureOverride(Size avail)
        {
            var s = new Size(double.IsInfinity(avail.Width) ? DesignWidth : avail.Width, double.IsInfinity(avail.Height) ? DesignHeight : avail.Height);
            foreach (var c in Children) { var r = Place(c, s); c.Measure(r.Size); }
            if (MinDesign.Width > 0 && MinDesign.Height > 0 && !double.IsInfinity(avail.Width) && !double.IsInfinity(avail.Height))
                return new Size(Math.Max(MinDesign.Width, avail.Width), Math.Max(MinDesign.Height, avail.Height));   // all it is offered, never less than the minimum: a scaled window then fills its area exactly
            return new Size(DesignWidth, DesignHeight);
        }

        protected override Size ArrangeOverride(Size final)
        {
            foreach (var c in Children) c.Arrange(Place(c, final));
            return final;
        }
    }
}
