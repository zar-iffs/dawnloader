using System;
using System.IO;
using System.Linq;
using System.Text;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Dawnloader.Core;
using Dawnloader.Ui;
using Xunit;

namespace Dawnloader.Tests
{
    // updates happen only when the person asks: About > Check for updates > Update now
    public class OnRequestUpdateTests
    {
        static string FakeExe(string content) { string p = Path.Combine(Fake.NewDir("exe"), "Dawnloader.exe"); File.WriteAllText(p, content); return p; }
        static void Env(string exe, string api) { Environment.SetEnvironmentVariable("DAWNLOADER_SELF_PATH", exe); Environment.SetEnvironmentVariable("DAWNLOADER_UPDATE_API", api); }
        static void EnvOff() { Environment.SetEnvironmentVariable("DAWNLOADER_SELF_PATH", null); Environment.SetEnvironmentVariable("DAWNLOADER_UPDATE_API", null); }
        static string Asset(string tag, string b) { return "\"assets\":[{\"name\":\"Dawnloader-" + tag + "-windows.zip\",\"browser_download_url\":\"" + b + "/dl/windows.zip\"},{\"name\":\"Dawnloader-" + tag + "-linux-x64.tar.gz\",\"browser_download_url\":\"" + b + "/dl/linux.tar.gz\"}]"; }
        static void Serve(Web w, string content)
        {
            string suffix = SelfUpdate.AssetSuffix();
            w.Files[suffix.EndsWith(".zip") ? "/dl/windows.zip" : "/dl/linux.tar.gz"] = Web.Archive(suffix, Encoding.UTF8.GetBytes(content));
        }
        static T Find<T>(Window w, Func<T, bool> f) where T : Control { return w.GetVisualDescendants().OfType<T>().FirstOrDefault(f); }

        [AvaloniaFact]
        public async System.Threading.Tasks.Task TheCheckSeesPreReleasesAndIgnoresDrafts()
        {
            using (var w = new Web())
            {
                Fake.Setup(Fake.NewDir("notools"));
                // GitHub's "latest release" address hides pre-releases, so the whole list is read
                w.Files["/api"] = Encoding.UTF8.GetBytes("[{\"tag_name\":\"v2999.9.9\",\"draft\":true,\"html_url\":\"x\"},{\"tag_name\":\"v2026.12.1\",\"prerelease\":true,\"html_url\":\"y\"},{\"tag_name\":\"v2999.1.1\",\"prerelease\":true,\"html_url\":\"" + w.Base + "/rel\"," + Asset("2999.1.1", w.Base) + "}]");
                Env(FakeExe("old"), w.Base + "/api");
                try
                {
                    var r = await Updates.Check();
                    Assert.Null(r.Error); Assert.Equal("2999.1.1", r.Latest); Assert.True(r.Newer); Assert.NotNull(r.AssetUrl);
                }
                finally { EnvOff(); }
            }
        }

        [AvaloniaFact]
        public void StartingTheAppDoesNotLookForUpdatesOrDownloadAnything()
        {
            using (var w = new Web())
            {
                Fake.Setup(Fake.NewDir("notools"));
                int hits = 0; w.OnHit = p => hits++;
                w.Files["/api"] = Encoding.UTF8.GetBytes("{\"tag_name\":\"v2999.1.1\",\"html_url\":\"x\"," + Asset("2999.1.1", w.Base) + "}"); Serve(w, "NEW");
                string exe = FakeExe("old"); Env(exe, w.Base + "/api");
                try
                {
                    var win = new MainWindow(); win.Show();
                    Assert.False(Fake.Wait(() => hits > 0 || File.Exists(exe + ".new"), 3));
                    win.Close();
                    Assert.Equal("old", File.ReadAllText(exe));
                }
                finally { EnvOff(); }
            }
        }

        [AvaloniaFact]
        public void AboutHasNoAutomaticUpdateSwitch()
        {
            Fake.Setup(Fake.NewDir("notools"));
            var a = new AboutWindow(); a.Show();
            Assert.Empty(a.GetVisualDescendants().OfType<CheckBox>());
            a.Close();
        }

        [AvaloniaFact]
        public void UpdateNowDownloadsInstallsAndRestarts()
        {
            using (var w = new Web())
            {
                Fake.Setup(Fake.NewDir("notools"));
                w.Files["/api"] = Encoding.UTF8.GetBytes("{\"tag_name\":\"v2999.1.1\",\"html_url\":\"" + w.Base + "/rel\"," + Asset("2999.1.1", w.Base) + "}"); Serve(w, "NEW PROGRAM");
                string exe = FakeExe("old"); Env(exe, w.Base + "/api"); int restarts = 0;
                try
                {
                    var a = new AboutWindow(false, () => { restarts++; return SelfUpdate.Apply(exe); }); a.Show();
                    var btn = Find<FlatButton>(a, b => b.Text == "Check for updates"); btn.PerformClick();
                    Assert.True(Fake.Wait(() => btn.Text == "Update now", 20), "never offered the update: " + string.Join(" / ", a.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text)));
                    Assert.Equal("old", File.ReadAllText(exe));          // nothing is downloaded until asked
                    Assert.False(File.Exists(exe + ".new"));
                    btn.PerformClick();
                    Assert.True(Fake.Wait(() => restarts == 1, 20), "Update now never restarted");
                    Assert.Equal("NEW PROGRAM", File.ReadAllText(exe));
                    a.Close();
                }
                finally { EnvOff(); }
            }
        }

        [AvaloniaFact]
        public void IfTheSwapFailsTheAppStaysAndOffersTheDownloadPage()
        {
            using (var w = new Web())
            {
                Fake.Setup(Fake.NewDir("notools"));
                w.Files["/api"] = Encoding.UTF8.GetBytes("{\"tag_name\":\"v2999.1.1\",\"html_url\":\"" + w.Base + "/rel\"," + Asset("2999.1.1", w.Base) + "}"); Serve(w, "NEW");
                string exe = FakeExe("old"); Env(exe, w.Base + "/api");
                try
                {
                    var a = new AboutWindow(false, () => false); a.Show();
                    var btn = Find<FlatButton>(a, b => b.Text == "Check for updates"); btn.PerformClick();
                    Assert.True(Fake.Wait(() => btn.Text == "Update now", 20)); btn.PerformClick();
                    Assert.True(Fake.Wait(() => btn.Text == "Download it", 20), "button says " + btn.Text);
                    a.Close();
                }
                finally { EnvOff(); }
            }
        }

        [AvaloniaFact]
        public void ThePrivacyTextSaysUpdatesAreOnlyCheckedOnRequest()
        {
            string t = string.Join("\n", AboutWindow.PrivacyText());
            Assert.DoesNotContain("When it starts", t);
            Assert.DoesNotContain("Update automatically", t);
            Assert.Contains("Check for updates", t);
        }
    }
}
