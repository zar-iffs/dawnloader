using System;
using System.IO;
using System.Linq;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Dawnloader.Core;
using Dawnloader.Ui;
using Xunit;

namespace Dawnloader.Tests
{
    // short laptop screens: the whole window can be made smaller (or larger), and it starts smaller by itself on a short screen
    public class TextSizeTests
    {
        [Fact]
        public void TheAutomaticSizeShrinksOnlyWhenTheWindowIsShort()
        {
            Assert.Equal(100, MainWindow.AutoZoom(840));
            Assert.Equal(100, MainWindow.AutoZoom(800));
            Assert.Equal(100, MainWindow.AutoZoom(1400));
            Assert.Equal(90, MainWindow.AutoZoom(727));    // a 1080p laptop at 150 %
            Assert.Equal(85, MainWindow.AutoZoom(716));
            Assert.Equal(80, MainWindow.AutoZoom(500));    // never smaller than 80 %
        }

        [AvaloniaFact]
        public void ASmallerSizeGivesTheLayoutMoreRoom()
        {
            Fake.Setup(Fake.NewDir("notools"));
            var w = new MainWindow { MinHeight = 0, Height = 760 }; w.Show();
            w.SetZoom(100); w.UpdateLayout(); double at100 = w.LogicalHeight;
            w.SetZoom(80); w.UpdateLayout(); double at80 = w.LogicalHeight;
            Assert.Equal(80, w.ZoomPercent);
            Assert.InRange(at80, at100 / 0.8 - 2, at100 / 0.8 + 2);   // 20 % smaller text means 25 % more height to lay out, so the list grows
            w.Close();
        }

        [AvaloniaFact]
        public void ALargerSizeRaisesTheSmallestWindow()
        {
            Fake.Setup(Fake.NewDir("notools"));
            var w = new MainWindow(); w.Show();
            w.SetZoom(100); double mw = w.MinWidth;
            w.SetZoom(125);
            Assert.Equal(mw * 1.25, w.MinWidth, 3);
            w.Close();
        }

        [AvaloniaFact]
        public void AShortWindowStartsAtASmallerSizeByItself()
        {
            Fake.Setup(Fake.NewDir("notools"));
            var w = new MainWindow { MinHeight = 0, Height = 700 }; w.Show();
            Assert.True(w.ZoomIsAuto);
            Assert.Equal(85, w.ZoomPercent);
            w.Close();
        }

        [AvaloniaFact]
        public void AChosenSizeIsRememberedAndAutomaticIsNot()
        {
            Fake.Setup(Fake.NewDir("notools"));
            var w = new MainWindow(); w.Show(); w.SetZoom(110); w.Close();
            Assert.Contains("Zoom=110", File.ReadAllLines(Settings.FilePath));
            var again = new MainWindow(); again.Show();
            Assert.Equal(110, again.ZoomPercent); Assert.False(again.ZoomIsAuto);
            again.SetZoom(0); again.Close();
            Assert.Contains("Zoom=0", File.ReadAllLines(Settings.FilePath));    // back to automatic
        }

        [AvaloniaFact]
        public void KeyboardShortcutsStepTheSizeLikeABrowser()
        {
            Fake.Setup(Fake.NewDir("notools"));
            var w = new MainWindow(); w.Show(); w.SetZoom(100);
            w.KeyPress(Key.OemMinus, RawInputModifiers.Control, PhysicalKey.Minus, "-");
            Assert.Equal(90, w.ZoomPercent);
            w.KeyPress(Key.OemPlus, RawInputModifiers.Control, PhysicalKey.Equal, "=");
            w.KeyPress(Key.OemPlus, RawInputModifiers.Control, PhysicalKey.Equal, "=");
            Assert.Equal(110, w.ZoomPercent);
            for (int i = 0; i < 5; i++) w.KeyPress(Key.OemPlus, RawInputModifiers.Control, PhysicalKey.Equal, "=");
            Assert.Equal(125, w.ZoomPercent);                                    // stops at the largest
            w.KeyPress(Key.D0, RawInputModifiers.Control, PhysicalKey.Digit0, "0");
            Assert.True(w.ZoomIsAuto);                                           // Ctrl+0 goes back to automatic
            w.Close();
        }

        [Fact]
        public void TheSettingsFileKeepsTheSizeAndOldFilesMeanAutomatic()
        {
            Fake.Setup(Fake.NewDir("notools"));
            var s = Settings.Load(); Assert.Equal(0, s.Zoom);
            s.Zoom = 90; s.Save();
            Assert.Equal(90, Settings.Load().Zoom);
            File.WriteAllText(Settings.FilePath, "Zoom=banana\n");
            Assert.Equal(0, Settings.Load().Zoom);                               // nonsense is ignored
        }
    }
}
