using System;
using System.IO;
using System.Linq;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Dawnloader;
using Dawnloader.Core;
using Dawnloader.Ui;
using Xunit;

namespace Dawnloader.Tests
{
    public class ChapterPickerTests
    {
        const string Podcast = "https://www.youtube.com/watch?v=chapz1abcd";     // 3 chapters: Intro, "Main: topic/one?", Outro
        const string VideoPodcast = "https://www.youtube.com/watch?v=chapv1abcd";
        const string NoChapters = "https://www.youtube.com/watch?v=chapz2abcd";

        static MainWindow Ready(string link, bool audio, out string outDir)
        {
            Fake.Setup(Fake.FakeBin); Fake.MediaServer();
            Environment.SetEnvironmentVariable("FAKE_RATE", "2M");
            var w = new MainWindow(); w.Show(); outDir = Fake.NewDir("out"); w.OutDirText = outDir;
            if (audio) w.PickAudio(); else w.PickVideo();
            w.SetLinksText(link); w.FlushLinks();
            Assert.True(Fake.Wait(() => w.Engine.Items[0].State == 2, 30), "never got ready: " + w.Engine.Items[0].Status);
            return w;
        }
        static void RunDownload(MainWindow w)
        {
            w.ClickDownload();
            Assert.True(Fake.Wait(() => w.Engine.Items[0].Done || (w.Engine.Items[0].Status ?? "").StartsWith("Failed"), 60), "status: " + w.Engine.Items[0].Status);
        }
        static RowView Row(MainWindow w) { return w.GetVisualDescendants().OfType<RowView>().First(); }

        [AvaloniaFact]
        public void TheChapterTitlesAndTimesAreReadFromTheVideo()
        {
            string o; var w = Ready(Podcast, true, out o); var it = w.Engine.Items[0];
            Assert.Equal(new[] { "Intro", "Main: topic/one?", "Outro" }, it.ChapterList.Select(c => c.Title).ToArray());
            Assert.Equal(0, it.ChapterList[0].Start); Assert.True(it.ChapterList[1].Start > 0); Assert.True(it.ChapterList[2].Start > it.ChapterList[1].Start);
            Assert.True(Engine.Chaptered(it));
            w.Close();
        }

        [AvaloniaFact]
        public void OnlyAVideoWithSeveralChaptersGetsTheChaptersButton()
        {
            string o; var w = Ready(Podcast, true, out o);
            Assert.Contains("chapters", Row(w).IconNames()); w.Close();
            w = Ready(NoChapters, true, out o);
            Assert.DoesNotContain("chapters", Row(w).IconNames()); w.Close();
        }

        [AvaloniaFact]
        public void TheDialogListsEveryChapterTickedAndSavingKeepsOnlyTheTickedOnes()
        {
            string o; var w = Ready(Podcast, true, out o); var it = w.Engine.Items[0];
            w.ClickRowIcon(Row(w), "chapters");
            var d = w.ChaptersDialog; Assert.NotNull(d);
            Assert.Equal(3, d.RowCount); Assert.Equal(3, d.CheckedCount); Assert.StartsWith("3 of 3 selected", d.CountText);
            d.SetChecked(2, false);
            Assert.Equal(2, d.CheckedCount); Assert.StartsWith("2 of 3 selected", d.CountText);
            d.Apply();
            Assert.True(Fake.Wait(() => w.ChaptersDialog == null, 5));
            Assert.Equal(new[] { 1, 3 }, it.ChapterSel.OrderBy(x => x).ToArray());
            Assert.Equal("2/3 chapters", RowView.Badge(it));
            Assert.NotEqual(Fmtx.Dur(it.Duration), it.LenText);   // the length column shows what is kept, not the whole video
            Assert.Contains("keeping 2 of 3 chapters", it.Status);
            w.Close();
        }

        [AvaloniaFact]
        public void NothingTickedCannotBeSavedAndTickingEverythingMeansAllChapters()
        {
            string o; var w = Ready(Podcast, true, out o); var it = w.Engine.Items[0];
            w.ClickRowIcon(Row(w), "chapters"); var d = w.ChaptersDialog;
            d.SelectNone(); Assert.False(d.OkEnabled); d.Apply(); Assert.False(d.Saved);
            d.SelectAll(); Assert.True(d.OkEnabled); d.Apply();
            Assert.True(Fake.Wait(() => w.ChaptersDialog == null, 5));
            Assert.Null(it.ChapterSel); Assert.Equal("", RowView.Badge(it));
            w.Close();
        }

        [AvaloniaFact]
        public void AClipAndAChapterChoiceReplaceEachOther()
        {
            string o; var w = Ready(Podcast, true, out o); var it = w.Engine.Items[0];
            w.Engine.SetChapters(it, new[] { 2 });
            Assert.False(it.HasClip); Assert.True(it.Partial);
            w.SelectRow(0); w.ClipStartText = "0:01"; w.ClipEndText = "0:03";
            Assert.True(it.HasClip); Assert.Null(it.ChapterSel);
            w.Engine.SetChapters(it, new[] { 1, 2 });
            Assert.False(it.HasClip); Assert.Equal(2, it.ChapterSel.Count);
            w.Close();
        }

        [AvaloniaFact]
        public void ChoosingOneAudioChapterSavesOnlyThatFileEvenWithSplitOff()
        {
            try
            {
                string outDir; var w = Ready(Podcast, true, out outDir); var it = w.Engine.Items[0];
                Assert.False(w.SplitChapters);
                w.Engine.SetChapters(it, new[] { 2 });
                RunDownload(w);
                Assert.True(it.Done, it.Status);
                var folder = Directory.GetDirectories(outDir).Single();
                var files = Directory.GetFiles(folder).Select(Path.GetFileName).ToList();
                Assert.Single(files); Assert.StartsWith("02 - Main", files[0]);
                Assert.Empty(Directory.GetFiles(outDir));
                Assert.Equal(files[0], Path.GetFileName(it.DonePath));
                Assert.Contains("1 chapter", it.Status);
                Assert.False(it.Archived);                                   // only a part was saved: the video is not marked as downloaded
                w.Close();
            }
            finally { Environment.SetEnvironmentVariable("FAKE_RATE", null); }
        }

        [AvaloniaFact]
        public void ChoosingTwoVideoChaptersSavesTwoVideos()
        {
            try
            {
                string outDir; var w = Ready(VideoPodcast, false, out outDir); var it = w.Engine.Items[0];
                w.Engine.SetChapters(it, new[] { 1, 3 });
                RunDownload(w);
                Assert.True(it.Done, it.Status);
                var files = Directory.GetFiles(Directory.GetDirectories(outDir).Single()).Select(Path.GetFileName).OrderBy(x => x).ToList();
                Assert.Equal(2, files.Count);
                Assert.StartsWith("01 - Intro", files[0]); Assert.StartsWith("03 - Outro", files[1]); Assert.All(files, f => Assert.EndsWith(".mp4", f));
                Assert.Empty(Directory.GetFiles(outDir));
                w.Close();
            }
            finally { Environment.SetEnvironmentVariable("FAKE_RATE", null); }
        }

        [AvaloniaFact]
        public void AfterASomeChaptersDownloadTheRestCanStillBeDownloaded()
        {
            try
            {
                string outDir; var w = Ready(Podcast, true, out outDir); var it = w.Engine.Items[0];
                w.Engine.SetChapters(it, new[] { 1 }); RunDownload(w);
                Assert.False(it.Archived);
                w.Engine.SetChapters(it, new[] { 3 }); w.Engine.DownloadAgain(it); w.ClickDownload();   // the refresh button on the row, then Download
                Assert.True(Fake.Wait(() => it.Done || (it.Status ?? "").StartsWith("Failed"), 60), it.Status);
                var files = Directory.GetFiles(Directory.GetDirectories(outDir).Single()).Select(Path.GetFileName).OrderBy(x => x).ToList();
                Assert.True(files.Count == 2, string.Join(" | ", files) + " / status: " + it.Status + " / outDir: " + string.Join(",", Directory.GetFileSystemEntries(outDir, "*", SearchOption.AllDirectories).Select(Path.GetFileName)));
                Assert.StartsWith("01 - Intro", files[0]); Assert.StartsWith("03 - Outro", files[1]);
                w.Close();
            }
            finally { Environment.SetEnvironmentVariable("FAKE_RATE", null); }
        }
    }
}
