using System;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Dawnloader.Core;
using Dawnloader.Ui;
using Xunit;

namespace Dawnloader.Tests
{
    // from the first real-Windows test of the preview
    public class FeedbackTests
    {
        [AvaloniaFact]
        public void LabelsAreMeasuredInTheSameFontTheyAreDrawnIn()
        {
            // a label was sized for one font and drawn in a wider one, so "Start", "Save to" and "Sign in with" lost their last letter
            Fake.Setup(Fake.NewDir("notools"));
            var w = new MainWindow(); w.Show();
            foreach (var text in new[] { "Start", "End", "Save to", "Sign in with", "Quality", "Format" })
            {
                var tb = w.GetVisualDescendants().OfType<TextBlock>().First(t => t.Text == text);
                Assert.Equal(Ty.Family, tb.FontFamily);
            }
            Assert.Equal(Ty.Family, w.FontFamily);
            w.Close();
        }

        [Fact]
        public void TheWindowFitsTheScreenItOpensOn()
        {
            double w, h, mw, mh;
            MainWindow.FitToScreen(1520, 823, out w, out h, out mw, out mh);      // 1920x1080 at 125 %, minus the taskbar
            Assert.Equal(940, w); Assert.Equal(811, h); Assert.Equal(780, mh); Assert.Equal(920, mw);
            MainWindow.FitToScreen(1366, 728, out w, out h, out mw, out mh);      // a small laptop
            Assert.Equal(716, h); Assert.Equal(716, mh); Assert.Equal(920, mw);
            MainWindow.FitToScreen(3840, 2000, out w, out h, out mw, out mh);     // a big screen keeps the normal size
            Assert.Equal(940, w); Assert.Equal(840, h);
            MainWindow.FitToScreen(800, 600, out w, out h, out mw, out mh);      // tiny: never taller or wider than the screen
            Assert.True(h <= 588 && w <= 788 && mw <= w && mh <= h);
        }

        [AvaloniaFact]
        public void SignInUsesTheRealBrowserLogos()
        {
            Fake.Setup(Fake.NewDir("notools"));
            var w = new MainWindow(); w.Show();
            var browsers = w.SignInChoices.Where(c => c.Tip != null && new[] { "Firefox", "Chrome", "Edge", "Brave" }.Any(n => c.Tip.Contains(n))).ToList();
            Assert.Equal(4, browsers.Count);
            Assert.All(browsers, c => Assert.NotNull(c.Img));
            w.Close();
        }

        [AvaloniaFact]
        public void GlassIsTheSkinUntilThePersonPicksAnother()
        {
            string data = Fake.Setup(Fake.NewDir("notools"));
            var w = new MainWindow(); w.Show();
            Assert.Equal("Glass", Skins.Cur.Name);
            w.Close();
            Assert.DoesNotContain(File.ReadAllLines(Settings.FilePath), l => l.StartsWith("Skin=") && l.Length > 5);   // not picked: nothing remembered, so a later default still applies
            var w2 = new MainWindow(); w2.Show(); w2.ChangeSkin("Forest"); w2.Close();
            var w3 = new MainWindow(); w3.Show();
            Assert.Equal("Forest", Skins.Cur.Name);
            w3.ChangeSkin("Glass"); w3.Close();
            Skins.Set("Glass");
        }

        [AvaloniaFact]
        public void TheHeaderLogoIsAGradientInTheGlassColours()
        {
            Fake.Setup(Fake.NewDir("notools"));
            var w = new MainWindow(); w.Show();
            Assert.Equal("Glass", Skins.Cur.Name);
            var top = Shots.Pixel(w, 24, 29); var bottom = Shots.Pixel(w, 24, 48);   // inside the logo tile, left of the mark
            Assert.NotEqual(top, bottom);
            Assert.True(top.B > top.R && bottom.B > bottom.R, "the tile is not the indigo of the Glass skin: " + top + " / " + bottom);
            w.Close();
        }
    }
}
