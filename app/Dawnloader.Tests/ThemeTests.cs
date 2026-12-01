using System;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Dawnloader.Ui;
using Xunit;

namespace Dawnloader.Tests
{
    public class ThemeTests
    {
        [Fact]
        public void EverySkinHasColours()
        {
            Assert.Equal(new[] { "Crimson", "Midnight", "Glass", "Sunrise", "Forest" }, Skins.Names);
            foreach (var n in Skins.Names) { var s = Skins.Make(n); Assert.Equal(n, s.Name); Assert.True(s.Accent.A > 0); Assert.True(s.Text.A > 0); }
            Assert.Equal("Crimson", Skins.Make("Nonsense").Name);
            Assert.Equal(Color.FromRgb(240, 72, 92), Skins.Make("Midnight").Accent);
            Assert.Equal(Color.FromArgb(150, 255, 255, 255), Skins.Make("Glass").Card);
            Assert.True(Skins.Make("Midnight").Dark); Assert.True(Skins.Make("Glass").Glass);
        }

        [AvaloniaFact]
        public void SetRaisesChanged()
        {
            int n = 0; Action h = () => n++;
            Skins.Changed += h;
            try { Skins.Set("Forest"); Assert.Equal("Forest", Skins.Cur.Name); Assert.Equal(1, n); }
            finally { Skins.Changed -= h; Skins.Set("Crimson"); }
        }

        public static readonly string[] IconNames = {
            "download", "paste", "clear", "folder", "open", "refresh", "video", "audio", "stop", "log", "check",
            "info", "play", "palette", "cut", "file", "list", "logo" };

        [AvaloniaFact]
        public void EveryIconDraws()
        {
            foreach (var name in IconNames)
            {
                var iv = new IconView { Icon = name, Color = Colors.Black, Width = 48, Height = 48 };
                var w = new Window { Width = 48, Height = 48, Content = iv, Background = Brushes.White };
                w.Show();
                var frame = w.CaptureRenderedFrame();
                Assert.NotNull(frame);
                using (var buf = frame.Lock())
                {
                    int dark = 0;
                    unsafe
                    {
                        var p = (byte*)buf.Address;
                        for (int y = 0; y < buf.Size.Height; y++)
                            for (int x = 0; x < buf.Size.Width; x++) { byte b = p[y * buf.RowBytes + x * 4]; if (b < 128) dark++; }
                    }
                    Assert.True(dark > 10, "icon '" + name + "' drew nothing");
                }
                w.Close();
            }
        }
    }
}
