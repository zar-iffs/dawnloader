using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Dawnloader.Core;
using Dawnloader.Ui;
using Xunit;

namespace Dawnloader.Tests
{
    // audio chapter split and shut down when finished
    public class NewFeatureTests
    {
        const string Podcast = "https://www.youtube.com/watch?v=chapz1abcd";     // 3 chapters: Intro, "Main: topic/one?", Outro
        const string VideoPodcast = "https://www.youtube.com/watch?v=chapv1abcd";   // the same 3 chapters, as a small video
        const string NoChapters = "https://www.youtube.com/watch?v=chapz2abcd";
        const string Failing = "https://www.youtube.com/watch?v=always403";

        // ---------------------------------------------------------------- chapters: arguments and settings
        [Fact]
        public void ChapterSplitIsAskedForInBothModesWhenTurnedOn()
        {
            var e = new Engine(a => a()); var it = new Item { Url = Podcast, Kind = "youtube" };
            Func<bool, bool, string> args = (video, split) => string.Join(" ", e.BuildArgs(it, new Opts { Video = video, SplitChapters = split }, null));
            string on = args(false, true);
            Assert.Contains("--split-chapters", on);
            Assert.Contains("chapter:", on);
            Assert.DoesNotContain("--split-chapters", args(false, false));
            Assert.Contains("--split-chapters", args(true, true));          // a video podcast too
            Assert.Contains("chapter:", args(true, true));
            Assert.DoesNotContain("--split-chapters", args(true, false));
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
        public void TheChapterBoxIsShownInBothModesAndTheSubtitleBoxOnlyForVideo()
        {
            Fake.Setup(Fake.NewDir("notools"));
            var w = new MainWindow(); w.Show();
            Assert.True(w.SubsVisible); Assert.True(w.SplitChaptersVisible);
            w.PickAudio();
            Assert.False(w.SubsVisible); Assert.True(w.SplitChaptersVisible);
            w.PickVideo();
            Assert.True(w.SubsVisible); Assert.True(w.SplitChaptersVisible);
            w.Close();
        }

        [AvaloniaFact]
        public void TheThreeVideoOptionsFitBesideTheClipBoxWithoutOverlapping()
        {
            Fake.Setup(Fake.NewDir("notools"));
            var w = new MainWindow(); w.Show(); w.UpdateLayout();
            foreach (var audio in new[] { false, true })
            {
                if (audio) w.PickAudio(); else w.PickVideo();
                w.UpdateLayout();
                var boxes = w.GetVisualDescendants().OfType<CheckBox>().Where(c => c.IsVisible && (c.Content as string) != null
                    && new[] { "English subtitles", "Split chapters", "Cover art + title tags" }.Contains((string)c.Content)).ToList();
                Assert.Equal(audio ? 2 : 3, boxes.Count);
                var clip = w.GetVisualDescendants().OfType<ClipBox>().First();
                double clipLeft = clip.TranslatePoint(new Avalonia.Point(0, 0), w).Value.X;
                var rects = boxes.Select(c => new Avalonia.Rect(c.TranslatePoint(new Avalonia.Point(0, 0), w).Value, c.Bounds.Size)).OrderBy(r => r.X).ToList();
                for (int i = 0; i < rects.Count; i++)
                {
                    Assert.True(rects[i].Right <= clipLeft + 0.5, "a box runs under the clip panel: " + rects[i] + " vs " + clipLeft);
                    if (i > 0) Assert.True(rects[i].X >= rects[i - 1].Right - 0.5, "two boxes overlap: " + rects[i - 1] + " " + rects[i]);
                }
            }
            w.Close();
        }

        // ---------------------------------------------------------------- chapters: a real download
        static MainWindow Download(string link, bool split, out string outDir, bool audio = true)
        {
            Fake.Setup(Fake.FakeBin); Fake.MediaServer();
            Environment.SetEnvironmentVariable("FAKE_RATE", "2M");
            var w = new MainWindow(); w.Show();
            outDir = Fake.NewDir("out"); w.OutDirText = outDir;
            if (audio) w.PickAudio(); else w.PickVideo();
            w.SplitChapters = split;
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
        public void AVideoPodcastWithChaptersBecomesOneVideoPerChapterInAFolder()
        {
            try
            {
                string outDir; var w = Download(VideoPodcast, true, out outDir, false);
                var it = w.Engine.Items[0];
                Assert.True(it.Done, it.Status);
                var folder = Directory.GetDirectories(outDir).Single();
                var files = Directory.GetFiles(folder).Select(Path.GetFileName).OrderBy(x => x).ToList();
                Assert.Equal(3, files.Count);
                Assert.StartsWith("01 - Intro", files[0]); Assert.StartsWith("03 - Outro", files[2]);
                Assert.All(files, f => Assert.EndsWith(".mp4", f));
                Assert.Empty(Directory.GetFiles(outDir));                       // the full-length video is gone: the chapters are the result
                Assert.Equal(files[0], Path.GetFileName(it.DonePath));
                Assert.Contains("3 chapters", it.Status);
                w.Close();
            }
            finally { Environment.SetEnvironmentVariable("FAKE_RATE", null); }
        }

        [AvaloniaFact]
        public void TheReadyTextOfAVideoPodcastSaysHowManyChapters()
        {
            Fake.Setup(Fake.FakeBin); Fake.MediaServer();
            var w = new MainWindow(); w.Show(); w.OutDirText = Fake.NewDir("out"); w.PickVideo(); w.SplitChapters = true;
            w.SetLinksText(VideoPodcast); w.FlushLinks();
            Assert.True(Fake.Wait(() => w.Engine.Items[0].State == 2, 30), w.Engine.Items[0].Status);
            Assert.True(Fake.Wait(() => (w.Engine.Items[0].Status ?? "").Contains("3 chapters"), 10), "ready text: " + w.Engine.Items[0].Status);
            w.Close();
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
