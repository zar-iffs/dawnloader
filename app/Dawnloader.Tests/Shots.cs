using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;

namespace Dawnloader.Tests
{
    static class Shots
    {
        // colour of one pixel of the window as last rendered
        public static Color Pixel(Window w, int x, int y)
        {
            var f = w.CaptureRenderedFrame();
            using (var b = f.Lock())
            unsafe
            {
                var p = (byte*)b.Address + y * b.RowBytes + x * 4;
                if (b.Format == Avalonia.Platform.PixelFormat.Rgba8888) return Color.FromArgb(p[3], p[0], p[1], p[2]);
                return Color.FromArgb(p[3], p[2], p[1], p[0]);     // Bgra8888
            }
        }
        public static Window Host(Control c, double w, double h)
        {
            var win = new Window { Width = w, Height = h, Content = c, Background = Brushes.White };
            win.Show();
            return win;
        }
    }
}
