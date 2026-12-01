using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia.Headless.XUnit;
using Dawnloader.Core;
using Dawnloader.Ui;
using Xunit;

namespace Dawnloader.Tests
{
    // audio chapter split and shut down when finished
    public class NewFeatureTests
    {
        const string Podcast = "https://www.youtube.com/watch?v=chapz1abcd";     // 3 chapters: Intro, "Main: topic/one?", Outro
        const string NoChapters = "https://www.youtube.com/watch?v=chapz2abcd";
        const string Failing = "https://www.youtube.com/watch?v=always403";

        // ---------------------------------------------------------------- chapters: arguments and settings
        [Fact]
        public void ChapterSplitIsAskedForOnlyInAudioModeWhenTurnedOn()
        {
            var e = new Engine(a => a()); var it = new Item { Url = Podcast, Kind = "youtube" };
            Func<bool, bool, string> args = (video, split) => string.Join(" ", e.BuildArgs(it, new Opts { Video = video, SplitChapters = split }, null));
            string on = args(false, true);
            Assert.Contains("--split-chapters", on);
            Assert.Contains("chapter:", on);
            Assert.DoesNotContain("--split-chapters", args(false, false));
            Assert.DoesNotContain("--split-chapters", args(true, true));
        }

        [Fact]
        public void ChapterChoiceIsRemembered()
        {
            Fake.Setup(Fake.NewDir("notools"));
            var s = new Settings(); s.SplitChapters = true; s.Save();
            Assert.True(Settings.Load().SplitChapters);
            Assert.Contains("Chapters=1", File.ReadAllLines(Settings.FilePath));
        }

        [AvaloniaFact]
        public void TheChapterBoxReplacesTheSubtitleBoxInAudioMode()
        {
            Fake.Setup(Fake.NewDir("notools"));
            var w = new MainWindow(); w.Show();
            Assert.True(w.SubsVisible); Assert.False(w.SplitChaptersVisible);
            w.PickAudio();
            Assert.False(w.SubsVisible); Assert.True(w.SplitChaptersVisible);
            w.PickVideo();
            Assert.True(w.SubsVisible); Assert.False(w.SplitChaptersVisible);
            w.Close();
        }

        // ---------------------------------------------------------------- chapters: a real download
        static MainWindow Download(string link, bool split, out string outDir)
        {
            Fake.Setup(Fake.FakeBin); Fake.MediaServer();
            Environment.SetEnvironmentVariable("FAKE_RATE", "2M");
            var w = new MainWindow(); w.Show();
            outDir = Fake.NewDir("out"); w.OutDirText = outDir;
            w.PickAudio(); w.SplitChapters = split;
            w.SetLinksText(link); w.FlushLinks();
            Assert.True(Fake.Wait(() => w.Engine.Items[0].State == 2, 30), "never got ready: " + w.Engine.Items[0].Status);
            w.ClickDownload();
            Assert.True(Fake.Wait(() => w.Engine.Items[0].Done || (w.Engine.Items[0].Status ?? "").StartsWith("Failed"), 60), "status: " + w.Engine.Items[0].Status);
            return w;
        }

        [AvaloniaFact]
        public void APodcastWithChaptersBecomesOneFilePerChapterInAFolder()
        {
            try
            {
                string outDir; var w = Download(Podcast, true, out outDir);
                var it = w.Engine.Items[0];
                Assert.True(it.Done, it.Status);
                var folder = Directory.GetDirectories(outDir).Single();
                var files = Directory.GetFiles(folder).Select(Path.GetFileName).OrderBy(x => x).ToList();
                Assert.Equal(3, files.Count);
                Assert.StartsWith("01 - Intro", files[0]); Assert.StartsWith("03 - Outro", files[2]);
                Assert.All(files, f => Assert.EndsWith(".mp3", f));
                Assert.Empty(Directory.GetFiles(outDir));                       // the full-length file is gone: the chapters are the result
                Assert.Equal(files[0], Path.GetFileName(it.DonePath));          // "show in folder" lands on the first chapter
                Assert.Contains("3 chapters", it.Status);
                w.Close();
            }
            finally { Environment.SetEnvironmentVariable("FAKE_RATE", null); }
        }

        [AvaloniaFact]
        public void AVideoWithoutChaptersIsStillOneFileWhenSplitIsOn()
        {
            try
            {
                string outDir; var w = Download(NoChapters, true, out outDir);
                Assert.True(w.Engine.Items[0].Done, w.Engine.Items[0].Status);
                Assert.Empty(Directory.GetDirectories(outDir));
                Assert.Single(Directory.GetFiles(outDir, "*.mp3"));
                w.Close();
            }
            finally { Environment.SetEnvironmentVariable("FAKE_RATE", null); }
        }

        [AvaloniaFact]
        public void WithSplitOffAPodcastStaysOneFile()
        {
            try
            {
                string outDir; var w = Download(Podcast, false, out outDir);
                Assert.True(w.Engine.Items[0].Done, w.Engine.Items[0].Status);
                Assert.Empty(Directory.GetDirectories(outDir));
                Assert.Single(Directory.GetFiles(outDir, "*.mp3"));
                w.Close();
            }
            finally { Environment.SetEnvironmentVariable("FAKE_RATE", null); }
        }

        // ---------------------------------------------------------------- shut down when finished
        [Fact]
        public void EachSystemShutsDownItsOwnWay()
        {
            string exe; string[] a;
            Assert.True(Platform.ShutdownCommand(OS.Windows, out exe, out a)); Assert.Equal("shutdown", exe); Assert.Equal(new[] { "/s", "/t", "0" }, a);
            Assert.True(Platform.ShutdownCommand(OS.Mac, out exe, out a)); Assert.Equal("osascript", exe); Assert.Contains("shut down", string.Join(" ", a));
            Assert.True(Platform.ShutdownCommand(OS.Linux, out exe, out a)); Assert.Equal("systemctl", exe); Assert.Equal(new[] { "poweroff" }, a);
        }

        static MainWindow ReadyForShutdownTest(string link, out int shutdowns)
        {
            Fake.Setup(Fake.FakeBin); Fake.MediaServer();
            Environment.SetEnvironmentVariable("FAKE_RATE", "2M");
            int n = 0; Platform.ShutdownHook = () => n++;
            var w = new MainWindow(); w.Show(); w.OutDirText = Fake.NewDir("out");
            w.PickAudio(); w.SetLinksText(link); w.FlushLinks();
            Assert.True(Fake.Wait(() => w.Engine.Items[0].State == 2, 30));
            w.ShutdownWhenDone = true;
            w.ClickDownload();
            shutdowns = 0; return w;
        }
        static void Cleanup() { Platform.ShutdownHook = null; Environment.SetEnvironmentVariable("FAKE_RATE", null); }

        [AvaloniaFact]
        public void WhenEverythingSucceedsACountdownRunsAndThenTheComputerShutsDown()
        {
            int ignore; int count = 0;
            try
            {
                var w = ReadyForShutdownTest(NoChapters, out ignore);
                Platform.ShutdownHook = () => count++;
                Assert.True(Fake.Wait(() => w.ShutdownCountdownOpen, 60), "no countdown after the download finished: " + w.StatusText);
                for (int i = 0; i < 59; i++) w.ShutdownTick();
                Assert.Equal(0, count);
                w.ShutdownTick();
                Assert.Equal(1, count);
                w.ShutdownTick(); Assert.Equal(1, count);        // once only
                w.Close();
            }
            finally { Cleanup(); }
        }

        [AvaloniaFact]
        public void CancellingTheCountdownKeepsTheComputerOn()
        {
            int ignore, count = 0;
            try
            {
                var w = ReadyForShutdownTest(NoChapters, out ignore);
                Platform.ShutdownHook = () => count++;
                Assert.True(Fake.Wait(() => w.ShutdownCountdownOpen, 60));
                w.CancelShutdown();
                Assert.False(w.ShutdownCountdownOpen);
                for (int i = 0; i < 70; i++) w.ShutdownTick();
                Assert.Equal(0, count);
                w.Close();
            }
            finally { Cleanup(); }
        }

        [AvaloniaFact]
        public void ClosingTheWindowDuringTheCountdownDoesNotShutDown()
        {
            int ignore, count = 0;
            try
            {
                var w = ReadyForShutdownTest(NoChapters, out ignore);
                Platform.ShutdownHook = () => count++;
                Assert.True(Fake.Wait(() => w.ShutdownCountdownOpen, 60));
                w.Close();
                for (int i = 0; i < 70; i++) w.ShutdownTick();
                Assert.Equal(0, count);
            }
            finally { Cleanup(); }
        }

        [AvaloniaFact]
        public void AFailedLinkMeansNoShutdown()
        {
            int ignore, count = 0;
            try
            {
                var w = ReadyForShutdownTest(Failing, out ignore);
                Platform.ShutdownHook = () => count++;
                Assert.True(Fake.Wait(() => !w.Engine.Busy && (w.Engine.Items[0].Status ?? "").StartsWith("Failed"), 90), "status: " + w.Engine.Items[0].Status);
                Assert.False(w.ShutdownCountdownOpen);
                Assert.Contains("not shutting down", w.StatusText.ToLowerInvariant());
                for (int i = 0; i < 70; i++) w.ShutdownTick();
                Assert.Equal(0, count);
                w.Close();
            }
            finally { Cleanup(); }
        }

        [AvaloniaFact]
        public void ShutdownIsNeverRemembered()
        {
            Fake.Setup(Fake.NewDir("notools"));
            var w = new MainWindow(); w.Show(); w.ShutdownWhenDone = true; w.Close();
            Assert.DoesNotContain(File.ReadAllLines(Settings.FilePath), l => l.ToLowerInvariant().Contains("shutdown"));
            var w2 = new MainWindow(); w2.Show();
            Assert.False(w2.ShutdownWhenDone);
            w2.Close();
        }
    }
}
