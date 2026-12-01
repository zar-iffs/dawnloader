using System.Linq;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using Dawnloader.Ui;
using Xunit;

namespace Dawnloader.Tests
{
    public class BrandTests
    {
        [AvaloniaFact]
        public void TitleIsLowercaseInOutfit()
        {
            Fake.Setup(Fake.NewDir("notools"));
            var w = new MainWindow(); w.Show();
            var t = w.GetVisualDescendants().OfType<TextBlock>().Single(x => x.Text == "dawnloader");
            Assert.Equal("Outfit", t.FontFamily.Name.Split('#').Last().Split(' ')[0]);
            Typeface tf = new Typeface(t.FontFamily, t.FontStyle, t.FontWeight);
            IGlyphTypeface g;
            Assert.True(FontManager.Current.TryGetGlyphTypeface(tf, out g));
            Assert.StartsWith("Outfit", g.FamilyName);   // really the bundled font, not a fallback
            w.Close();
        }

        [AvaloniaFact]
        public void WindowHasTheAppIcon()
        {
            Fake.Setup(Fake.NewDir("notools"));
            var w = new MainWindow(); w.Show();
            Assert.NotNull(w.Icon);
            w.Close();
        }

        [AvaloniaFact]
        public void AboutTitleIsLowercaseToo()
        {
            Fake.Setup(Fake.NewDir("notools"));
            var a = new AboutWindow(); a.Show();
            Assert.Contains(a.GetVisualDescendants().OfType<TextBlock>(), x => x.Text == "dawnloader");
            a.Close();
        }
    }
}
