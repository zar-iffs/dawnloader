using System;
using System.IO;
using System.Linq;
using Avalonia.Headless.XUnit;
using Dawnloader;
using Dawnloader.Core;
using Xunit;

namespace Dawnloader.Tests
{
    // choosing some chapters fetches only those parts of the video, not the whole video
    public class ChapterSectionTests
    {
        const string VideoPodcast = "https://www.youtube.com/watch?v=chapv1abcd";   // 3 chapters: 0-3 Intro, 3-6 "Main: topic/one?", 6-9 Outro

        static MainWindow Ready(string link, out string outDir)
        {
            Fake.Setup(Fake.FakeBin); Fake.MediaServer();
            Environment.SetEnvironmentVariable("FAKE_RATE", "2M");
            var w = new MainWindow(); w.Show(); outDir = Fake.NewDir("out"); w.OutDirText = outDir; w.PickVideo();
            w.SetLinksText(link); w.FlushLinks();
            Assert.True(Fake.Wait(() => w.Engine.Items[0].State == 2, 30), "never got ready: " + w.Engine.Items[0].Status);
            return w;
        }

        [AvaloniaFact]
        public void OnlyTheChosenChapterTimesAreRequested()
        {
            string outDir; var w = Ready(VideoPodcast, out outDir); var it = w.Engine.Items[0];
            w.Engine.SetChapters(it, new[] { 1, 3 });
            var a = w.Engine.BuildArgs(it, w.Engine.Options(), null);
            var secs = a.Select((x, i) => x == "--download-sections" ? a[i + 1] : null).Where(x => x != null).ToList();
            Assert.Equal(new[] { "*0-3", "*6-9" }, secs);
            Assert.DoesNotContain("--split-chapters", a);
            w.Close(); Environment.SetEnvironmentVariable("FAKE_RATE", null);
        }

        [AvaloniaFact]
        public void TheSizeEstimateCountsOnlyTheChosenChapters()
        {
            string outDir; var w = Ready(VideoPodcast, out outDir); var it = w.Engine.Items[0];
            double whole = it.Est; Assert.True(whole > 0);
            w.Engine.SetChapters(it, new[] { 2 });
            Assert.InRange(it.Est, whole * 0.25, whole * 0.45);
            w.Close(); Environment.SetEnvironmentVariable("FAKE_RATE", null);
        }

        [AvaloniaFact]
        public void IfTheSiteRefusesPartsTheWholeVideoIsCutInstead()
        {
            try
            {
                Environment.SetEnvironmentVariable("FAKE_NOSECTIONS", "1");
                string outDir; var w = Ready(VideoPodcast, out outDir); var it = w.Engine.Items[0];
                w.Engine.SetChapters(it, new[] { 1, 3 });
                w.ClickDownload();
                Assert.True(Fake.Wait(() => it.Done || (it.Status ?? "").StartsWith("Failed"), 60), it.Status);
                Assert.True(it.Done, it.Status);
                var files = Directory.GetFiles(Directory.GetDirectories(outDir).Single()).Select(Path.GetFileName).OrderBy(x => x).ToList();
                Assert.Equal(2, files.Count); Assert.StartsWith("01 - Intro", files[0]); Assert.StartsWith("03 - Outro", files[1]);
                Assert.Contains(w.LogLines, l => l.Contains("whole video"));
                w.Close();
            }
            finally { Environment.SetEnvironmentVariable("FAKE_RATE", null); Environment.SetEnvironmentVariable("FAKE_NOSECTIONS", null); }
        }
        [AvaloniaFact]
        public void TheRowStatusIsShortEnoughForTheNarrowColumnAndTheBottomLineStartsWithProgress()
        {
            string outDir; var w = Ready(VideoPodcast, out outDir); var it = w.Engine.Items[0];
            w.Engine.SetChapters(it, new[] { 1, 2 });
            string rowSeen = null, lineSeen = null;
            w.ClickDownload();
            Fake.Wait(() => { var st = it.Status ?? ""; if (st.Contains("left") && st.Contains("%")) { rowSeen = st; lineSeen = w.StatusText; return true; } return it.Done; }, 60);
            Assert.NotNull(rowSeen);
            Assert.True(rowSeen.Length <= 32, "too long for the Status column: " + rowSeen);
            Assert.StartsWith("Chapter ", rowSeen);
            Assert.Matches(@"^Downloading 1 of 1  ·  \d+%  ·  chapter \d of 2  ·  .* left  ·  ", lineSeen);
            Assert.True(Fake.Wait(() => it.Done, 60), it.Status);
            w.Close(); Environment.SetEnvironmentVariable("FAKE_RATE", null);
        }
    }
}
