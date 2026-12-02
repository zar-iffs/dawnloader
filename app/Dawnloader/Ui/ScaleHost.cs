using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Dawnloader.Ui
{
    // Scales everything inside by Zoom and gives the content exactly the room that is left: the window's size divided by Zoom.
    // (Avalonia's LayoutTransformControl can keep the content at its design size after a resize, which cut the top and bottom off.)
    public class ScaleHost : Decorator
    {
        double zoom = 1;
        public double Zoom
        {
            get { return zoom; }
            set { value = value <= 0 ? 1 : value; if (value == zoom) return; zoom = value; RenderTransform = new ScaleTransform(zoom, zoom); InvalidateMeasure(); InvalidateArrange(); }
        }

        public ScaleHost() { RenderTransformOrigin = new RelativePoint(0, 0, RelativeUnit.Relative); }

        protected override Size MeasureOverride(Size avail)
        {
            if (Child == null) return default;
            Child.Measure(new Size(avail.Width / zoom, avail.Height / zoom));
            return avail.Width > 1e9 || avail.Height > 1e9 ? new Size(Child.DesiredSize.Width * zoom, Child.DesiredSize.Height * zoom) : avail;
        }

        protected override Size ArrangeOverride(Size final)
        {
            Child?.Arrange(new Rect(0, 0, final.Width / zoom, final.Height / zoom));
            return final;
        }
    }
}
