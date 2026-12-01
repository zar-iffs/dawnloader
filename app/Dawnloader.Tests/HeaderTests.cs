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
    public class HeaderTests
    {
        [AvaloniaFact]
        public void CatcherAddsOnlyVideoLinks()
        {
            Fake.Setup(Fake.NewDir("notools"));
            var w = new MainWindow(); w.Show();
            w.CatchOn = true;
            w.CatchText("look https://www.youtube.com/watch?v=abcdefghijk and https://example.com/page and https://vimeo.com/123.");
            Assert.Contains("https://www.youtube.com/watch?v=abcdefghijk", w.LinksText);
            Assert.Contains("https://vimeo.com/123\n", w.LinksText);
            Assert.DoesNotContain("example.com", w.LinksText);
            Assert.Equal("Caught 2 links from the clipboard.", w.StatusText);
            Assert.Equal(2, w.Rows.Count);
            w.CatchText("look https://www.youtube.com/watch?v=abcdefghijk and https://example.com/page and https://vimeo.com/123.");
            Assert.Equal(2, w.Rows.Count);                       // same clipboard again: nothing new
            w.Close();
        }

        [AvaloniaFact]
        public void CatcherIgnoresHugeTextAndWhenOff()
        {
            Fake.Setup(Fake.NewDir("notools"));
            var w = new MainWindow(); w.Show();
            w.CatchOn = true;
            w.CatchText(new string('x', 100000) + " https://www.youtube.com/watch?v=abcdefghijk");
            Assert.Empty(w.Rows);
            w.CatchOn = false;
            w.CatchText("https://vimeo.com/999");
            Assert.Empty(w.Rows);
            w.Close();
        }

        [AvaloniaFact]
        public void SkinChoiceIsSaved()
        {
            string data = Fake.Setup(Fake.NewDir("notools"));
            var w = new MainWindow(); w.Show();
            w.ChangeSkin("Midnight");
            Assert.Equal("Midnight", Skins.Cur.Name);
            Assert.Contains("Skin=Midnight", File.ReadAllLines(Path.Combine(data, "Dawnloader", "dawnloader-settings.txt")));
            w.Close(); Skins.Set("Crimson");
        }

        [AvaloniaFact]
        public void InstallPromptNamesTheMissingTools()
        {
            Fake.Setup(Fake.NewDir("notools"));
            var w = new MainWindow(); w.Show();
            string t = w.InstallPromptText("This app needs a few free helper tools before it can download.");
            Assert.Contains("yt-dlp, ffmpeg, deno", t);
            Assert.Contains("MB download", t);
            Assert.Contains("no admin rights needed", t);
            w.Close();
        }

        static string AllText(Window w) { return string.Join("\n", w.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text)); }

        [AvaloniaFact]
        public void AboutShowsVersionAndLinks()
        {
            var a = new AboutWindow(); a.Show();
            string t = AllText(a);
            Assert.Contains("Version " + AppInfo.Version, t);
            Assert.Contains("Use it responsibly", t);
            Assert.Contains("Terms of use", t); Assert.Contains("Privacy", t);
            a.Close();
        }

        [AvaloniaFact]
        public void PrivacyTextFitsThisSystem()
        {
            string t = string.Join("\n", AboutWindow.PrivacyText());
            Assert.DoesNotContain("Dawnloader.ps1", t);
            Assert.DoesNotContain("%LOCALAPPDATA%", t);
            Assert.Contains(Platform.DataDir, t);
        }

        [AvaloniaFact]
        public void SitesWindowListsExtractors()
        {
            Fake.Setup(Fake.FakeBin);
            var w = new MainWindow(); w.Show();
            var s = new SitesWindow(w.Engine.YtDlp, ""); s.Show();
            Assert.True(Fake.Wait(() => s.Count > 100, 30), "count " + s.Count);
            s.Search = "vimeo";
            Assert.True(s.Shown.All(n => n.ToLowerInvariant().Contains("vimeo")));
            Assert.NotEmpty(s.Shown);
            s.Close(); w.Close();
        }
    }
}
