using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Headless.XUnit;
using Dawnloader.Core;
using Xunit;

namespace Dawnloader.Tests
{
    // the eight small problems the whole-branch review left open
    public class DeferredFixTests
    {
        static string FakeExe(string content)
        {
            string p = Path.Combine(Fake.NewDir("exe"), "Dawnloader.exe"); File.WriteAllText(p, content); return p;
        }
        static void Env(string exe, string api) { Environment.SetEnvironmentVariable("DAWNLOADER_SELF_PATH", exe); Environment.SetEnvironmentVariable("DAWNLOADER_UPDATE_API", api); }
        static void EnvOff() { Environment.SetEnvironmentVariable("DAWNLOADER_SELF_PATH", null); Environment.SetEnvironmentVariable("DAWNLOADER_UPDATE_API", null); SelfUpdate.PendingVersion = null; }

        // 1 ------------------------------------------------------------------------------------------------
        [AvaloniaFact]
        public void RestartNowKeepsTheAppOpenWhenTheSwapFails()
        {
            Fake.Setup(Fake.NewDir("notools"));
            string exe = FakeExe("old"); File.WriteAllText(exe + ".new", "new");
            Directory.CreateDirectory(exe + ".old"); File.WriteAllText(Path.Combine(exe + ".old", "x"), "x");   // a folder in the way: the swap cannot happen
            Env(exe, null);
            try
            {
                var w = new MainWindow(); w.Show();
                Assert.False(w.RestartToUpdate());
                Assert.True(w.IsVisible, "the app closed even though the update could not be installed");
                Assert.Equal("old", File.ReadAllText(exe));
                Assert.Contains("stays on this version", w.StatusText);
                w.Close();
            }
            finally { EnvOff(); }
        }

        [AvaloniaFact]
        public void RestartNowSwapsTheProgramAndClosesWhenItCan()
        {
            Fake.Setup(Fake.NewDir("notools"));
            string exe = FakeExe("old"); File.WriteAllText(exe + ".new", "new");
            Env(exe, null);
            try
            {
                var w = new MainWindow(); w.Show();
                Assert.True(w.RestartToUpdate());
                Assert.False(w.IsVisible);
                Assert.Equal("new", File.ReadAllText(exe));
            }
            finally { EnvOff(); }
        }

        // 2 ------------------------------------------------------------------------------------------------
        [AvaloniaFact]
        public void AWaitingUpdateIsNotInstalledOnceAutomaticUpdatesAreOff()
        {
            string data = Fake.Setup(Fake.NewDir("notools"));
            Directory.CreateDirectory(Path.Combine(data, "Dawnloader")); File.WriteAllText(Path.Combine(data, "Dawnloader", "dawnloader-settings.txt"), "AutoUpdate=0\n");
            string exe = FakeExe("old"); File.WriteAllText(exe + ".new", "new");   // downloaded earlier, while the switch was still on
            Env(exe, null);
            try
            {
                var w = new MainWindow(); w.Show(); w.Close();
                Assert.Equal("old", File.ReadAllText(exe));
            }
            finally { EnvOff(); }
        }

        [AvaloniaFact]
        public void SwitchingAutomaticUpdatesOffThrowsAwayTheDownloadedUpdate()
        {
            Fake.Setup(Fake.NewDir("notools"));
            string exe = FakeExe("old"); File.WriteAllText(exe + ".new", "new");
            Env(exe, null); SelfUpdate.PendingVersion = "2999.1.1";
            try
            {
                var w = new MainWindow(); w.Show();
                w.SetAutoUpdate(false);
                Assert.False(File.Exists(exe + ".new"));
                Assert.Null(SelfUpdate.PendingVersion);
                w.Close();
                Assert.Equal("old", File.ReadAllText(exe));
            }
            finally { EnvOff(); }
        }

        // 3 ------------------------------------------------------------------------------------------------
        [Fact]
        public void LeftoverCutFilesFromAKilledRunAreRemoved()
        {
            string dir = Fake.NewDir("out"); Directory.CreateDirectory(Path.Combine(dir, "Playlist"));
            string stale = Path.Combine(dir, "Playlist", "a [clip 0-5].cut-tmp.mp4"), fresh = Path.Combine(dir, "b.cut-tmp.mkv"), real = Path.Combine(dir, "c.mp4"), lookalike = Path.Combine(dir, "the cut-tmp notes.txt");
            foreach (var f in new[] { stale, fresh, real, lookalike }) File.WriteAllText(f, "x");
            File.SetLastWriteTimeUtc(stale, DateTime.UtcNow.AddHours(-3));   // a copy that is still cutting keeps writing, so a fresh file is left alone
            Engine.RemoveCutLeftovers(dir);
            Assert.False(File.Exists(stale)); Assert.True(File.Exists(fresh)); Assert.True(File.Exists(real)); Assert.True(File.Exists(lookalike));
        }

        // 4 ------------------------------------------------------------------------------------------------
        [AvaloniaFact]
        public async Task AnInstalledUpdateIsNotOfferedAgainEvenIfTheTagIsNewerThanTheBuild()
        {
            using (var w = new Web())
            {
                Fake.Setup(Fake.NewDir("notools"));
                string suffix = SelfUpdate.AssetSuffix();
                w.Files["/api"] = Encoding.UTF8.GetBytes(Web.Release("2999.1.1", w.Base));
                w.Files[suffix.EndsWith(".zip") ? "/dl/windows.zip" : "/dl/linux.tar.gz"] = Web.Archive(suffix, Encoding.UTF8.GetBytes("NEW"));
                string exe = FakeExe("old"); Env(exe, w.Base + "/api");
                try
                {
                    Assert.True((await Updates.Check()).Newer);
                    File.WriteAllText(exe + ".new", "NEW"); SelfUpdate.RecordStaged("2999.1.1");
                    Assert.True(SelfUpdate.Apply(exe));
                    var r = await Updates.Check();
                    Assert.False(r.Newer, "the version that was just installed is offered again");
                }
                finally { EnvOff(); }
            }
        }

        [AvaloniaFact]
        public void AnUpdateAlreadyWaitingIsNotDownloadedAgainAtEveryStart()
        {
            using (var w = new Web())
            {
                Fake.Setup(Fake.NewDir("notools"));
                string suffix = SelfUpdate.AssetSuffix();
                w.Files["/api"] = Encoding.UTF8.GetBytes(Web.Release("2999.1.1", w.Base));
                int hits = 0; w.OnHit = p => { if (p.StartsWith("/dl/")) hits++; };
                w.Files[suffix.EndsWith(".zip") ? "/dl/windows.zip" : "/dl/linux.tar.gz"] = Web.Archive(suffix, Encoding.UTF8.GetBytes("NEW"));
                string exe = FakeExe("old"); File.WriteAllText(exe + ".new", "NEW"); SelfUpdate.RecordStaged("2999.1.1");
                Env(exe, w.Base + "/api");
                try
                {
                    var win = new MainWindow(); win.Show();
                    Assert.True(Fake.Wait(() => SelfUpdate.PendingVersion == "2999.1.1", 10), "the waiting update was not picked up");
                    Assert.Equal(0, hits);
                    win.Close();
                }
                finally { EnvOff(); }
            }
        }

        // 5 ------------------------------------------------------------------------------------------------
        [Fact]
        public void SettingsUseTheClassicFileNameAndKeepKeysTheyDoNotKnow()
        {
            string data = Fake.Setup(Fake.NewDir("notools"));
            string f = Settings.FilePath;
            Assert.Equal("dawnloader-settings.txt", Path.GetFileName(f));
            Directory.CreateDirectory(Path.GetDirectoryName(f));
            File.WriteAllLines(f, new[] { "OutDir=/x", "FutureKey=keep me", "Quality=2" });
            var s = Settings.Load(); s.Quality = 4; s.Save();
            var saved = File.ReadAllLines(f);
            Assert.Contains("FutureKey=keep me", saved); Assert.Contains("Quality=4", saved); Assert.Contains("OutDir=/x", saved);
            Assert.Single(saved, l => l.StartsWith("Quality="));
        }

        [Fact]
        public void SettingsFromTheEarlierPreviewNameAreCarriedOver()
        {
            string data = Fake.Setup(Fake.NewDir("notools"));
            string old = Path.Combine(Platform.DataDir, "settings.txt"); Directory.CreateDirectory(Platform.DataDir);
            File.WriteAllLines(old, new[] { "OutDir=/from-preview", "Skin=Forest" });
            var s = Settings.Load();
            Assert.Equal("/from-preview", s.OutDir); Assert.Equal("Forest", s.Skin);
        }

        [Fact]
        public void SavingNeverLeavesAHalfWrittenFileOrStrayTemporaryFile()
        {
            Fake.Setup(Fake.NewDir("notools"));
            var s = new Settings(); s.OutDir = "/a"; s.Save(); s.OutDir = "/b"; s.Save();
            Assert.Equal(new[] { Path.GetFileName(Settings.FilePath) }, Directory.GetFiles(Platform.DataDir).Select(Path.GetFileName).ToArray());
            Assert.Contains("OutDir=/b", File.ReadAllLines(Settings.FilePath));
        }

        // 6 ------------------------------------------------------------------------------------------------
        [AvaloniaFact]
        public void PastingAHugeListIsCappedAndStaysQuick()
        {
            Fake.Setup(Fake.NewDir("notools"));
            var w = new MainWindow(); w.Show();
            var sb = new StringBuilder(); for (int i = 0; i < 20000; i++) sb.Append("https://example.com/watch?v=").Append(i).Append('\n');
            var sw = Stopwatch.StartNew();
            w.PasteText(sb.ToString());
            long ms = sw.ElapsedMilliseconds;
            Assert.True(w.Engine.Items.Count <= MainWindow.MaxPasteLinks, w.Engine.Items.Count + " rows");
            Assert.True(w.Engine.Items.Count > 100);
            Assert.True(ms < 1500, "pasting took " + ms + " ms");
            Assert.Contains("first", w.StatusText);
            w.Close();
        }

        // 7 ------------------------------------------------------------------------------------------------
        [AvaloniaFact]
        public void TheLinkCatcherReadsLessOftenWhileNothingChanges()
        {
            Fake.Setup(Fake.NewDir("notools"));
            var w = new MainWindow(); w.Show();
            w.CatchOn = true;
            int first = w.ClipIntervalMs;
            for (int i = 0; i < 40; i++) w.ClipTick("same text");
            Assert.True(w.ClipIntervalMs >= 3 * first, "still polling every " + w.ClipIntervalMs + " ms after 40 unchanged reads");
            w.ClipTick("something new");
            Assert.Equal(first, w.ClipIntervalMs);
            for (int i = 0; i < 40; i++) w.ClipTick("something new");
            w.WakeClipWatch();
            Assert.Equal(first, w.ClipIntervalMs);
            w.Close();
        }

        // 8 ------------------------------------------------------------------------------------------------
        [Fact]
        public void FileLinksEscapeHashQuestionMarkAndSpaces()
        {
            Assert.Equal("file:///tmp/a%23b%3Fc%20d/%C3%A9%25.mp4", Platform.FileUri("/tmp/a#b?c d/é%.mp4"));
            Assert.Equal("file:///home/u/Videos/ok-1_2.~x/f.mp4", Platform.FileUri("/home/u/Videos/ok-1_2.~x/f.mp4"));
        }

        [Fact]
        public void ShowInFolderOnLinuxDoesNotHoldUpTheAppAndSendsAnEscapedLink()
        {
            if (Platform.Current != OS.Linux) return;
            string bin = Fake.NewDir("fakebin"), log = Path.Combine(bin, "args.txt");
            File.WriteAllText(Path.Combine(bin, "dbus-send"), "#!/bin/sh\necho \"$@\" > \"" + log + "\"\nsleep 5\n");
            File.WriteAllText(Path.Combine(bin, "xdg-open"), "#!/bin/sh\nexit 0\n");
            foreach (var f in Directory.GetFiles(bin)) File.SetUnixFileMode(f, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            string dir = Path.Combine(Fake.NewDir("vid"), "a#b ?c"); Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, "v.mp4"); File.WriteAllText(file, "x");
            string path = Environment.GetEnvironmentVariable("PATH");
            Environment.SetEnvironmentVariable("PATH", bin + ":" + path);
            try
            {
                var sw = Stopwatch.StartNew();
                Platform.ShowInFolder(file);
                Assert.True(sw.ElapsedMilliseconds < 1000, "ShowInFolder held the app for " + sw.ElapsedMilliseconds + " ms");
                Assert.True(Fake.Wait(() => File.Exists(log) && new FileInfo(log).Length > 0, 5), "the file manager was never asked");
                string said = File.ReadAllText(log);
                Assert.Contains("file://" + Path.GetDirectoryName(file).Replace("#", "%23").Replace("?", "%3F").Replace(" ", "%20") + "/v.mp4", said);
                Assert.DoesNotContain("#", said); Assert.DoesNotContain("?", said);
            }
            finally { Environment.SetEnvironmentVariable("PATH", path); }
        }
    }
}
