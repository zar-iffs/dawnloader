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

        static MainWindow Ready(string link, out string outDir, string tools = Fake.FakeBin)
        {
            Fake.Setup(tools); Fake.MediaServer();
            Environment.SetEnvironmentVariable("FAKE_RATE", "2M");
            var w = new MainWindow(); w.Show(); outDir = Fake.NewDir("out"); w.OutDirText = outDir; w.PickVideo();
            w.SetLinksText(link); w.FlushLinks();
            Assert.True(Fake.Wait(() => w.Engine.Items[0].State == 2, 30), "never got ready: " + w.Engine.Items[0].Status);
            return w;
        }

        [AvaloniaFact]
        public void TheAppDefaultCutsChaptersFromTheWholeVideoNotByRange()
        {
            try
            {
                string outDir; var w = Ready(VideoPodcast, out outDir); var it = w.Engine.Items[0];
                Engine.UseSections = false;   // what the released app does
                w.Engine.SetChapters(it, new[] { 2 });
                var a = w.Engine.BuildArgs(it, w.Engine.Options(), null);
                Assert.DoesNotContain("--download-sections", a); Assert.DoesNotContain("--split-chapters", a); Assert.DoesNotContain("--embed-metadata", a); Assert.DoesNotContain("--embed-thumbnail", a);   // whole video once, then only the ticked chapter is cut
                w.ClickDownload();
                Assert.True(Fake.Wait(() => it.Done || (it.Status ?? "").StartsWith("Failed"), 60), it.Status);
                Assert.True(it.Done, it.Status);
                var files = Directory.GetFiles(Directory.GetDirectories(outDir).Single());
                Assert.Single(files); Assert.StartsWith("02 - Main", Path.GetFileName(files[0]));
                double len = Engine.ProbeSeconds(w.Engine.Ffmpeg, files[0]);
                Assert.InRange(len, 2, 4.5);   // the chapter's own length (3 s), not the whole video's
                w.Close();
            }
            finally { Engine.UseSections = true; Environment.SetEnvironmentVariable("FAKE_RATE", null); }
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
        // the tidy-up of the chapter files runs in the background: the window must keep updating while it works (it froze with 21 chapters)
        [AvaloniaFact]
        public void TheWindowKeepsRespondingWhileTheChapterFilesAreTidied()
        {
            try
            {
                // a tool folder where every tidy-up ffmpeg call takes a second
                string bin = Fake.NewDir("slowbin");
                File.Copy(Path.Combine(Fake.FakeBin, "yt-dlp"), Path.Combine(bin, "yt-dlp"));
                File.WriteAllText(Path.Combine(bin, "ffmpeg"), "#!/bin/bash\ncase \"$*\" in *map_chapters*) sleep 1.2;; esac\nexec /usr/local/bin/ffmpeg \"$@\"\n");
                foreach (var f in new[] { "yt-dlp", "ffmpeg" }) File.SetUnixFileMode(Path.Combine(bin, f), (UnixFileMode)0x1ED);
                string outDir; var w = Ready(VideoPodcast, out outDir, bin); var it = w.Engine.Items[0];
                w.SplitChapters = true;
                w.ClickDownload();
                var seen = new System.Collections.Generic.HashSet<string>();
                Fake.Wait(() => { var st = it.Status ?? ""; if (st.StartsWith("Tidying chapter files")) seen.Add(st); return it.Done; }, 90);
                Assert.True(it.Done, it.Status);
                Assert.True(seen.Count >= 2, "the status never moved on while tidying: " + string.Join(" | ", seen));
                Assert.Equal(3, Directory.GetFiles(Directory.GetDirectories(outDir).Single()).Length);
                w.Close();
            }
            finally { Environment.SetEnvironmentVariable("FAKE_RATE", null); }
        }
    }
}
