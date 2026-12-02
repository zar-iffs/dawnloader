using System;
using System.IO;
using System.Linq;
using Avalonia.Headless.XUnit;
using Dawnloader;
using Dawnloader.Core;
using Xunit;

namespace Dawnloader.Tests
{
    // pause and resume, stopping one link, retrying the failed ones, dropping links on the window
    public class QueueControlTests
    {
        const string A = "https://www.youtube.com/watch?v=chapz2abcd";        // audio, no chapters
        const string B = "https://www.youtube.com/watch?v=chapz1abcd";        // audio, 3 chapters
        const string Failing = "https://www.youtube.com/watch?v=always403";

        static MainWindow Ready(string links, string rate, out string outDir)
        {
            Fake.Setup(Fake.FakeBin); Fake.MediaServer();
            Environment.SetEnvironmentVariable("FAKE_RATE", rate);
            var w = new MainWindow(); w.Show(); outDir = Fake.NewDir("out"); w.OutDirText = outDir; w.PickAudio(); w.SplitChapters = false;
            w.SetLinksText(links); w.FlushLinks();
            Assert.True(Fake.Wait(() => w.Engine.Items.All(i => i.State >= 2), 40), "never got ready");
            return w;
        }
        static bool Running(Item it) { return (it.Status ?? "").StartsWith("Downloading"); }
        static bool Ended(Item it) { return it.Done || (it.Status ?? "").StartsWith("Failed") || (it.Status ?? "").StartsWith("Cancelled"); }

        [AvaloniaFact]
        public void PausingStopsTheDownloadAndResumeFinishesIt()
        {
            try
            {
                string outDir; var w = Ready(A, "15K", out outDir); var it = w.Engine.Items[0];
                Assert.False(w.PauseVisible);
                w.ClickDownload();
                Assert.True(Fake.Wait(() => Running(it), 30), it.Status);
                Assert.True(w.PauseVisible); Assert.Equal("Pause", w.PauseText);
                w.ClickPause();
                Assert.True(Fake.Wait(() => (it.Status ?? "").StartsWith("Paused"), 10), it.Status);
                Assert.True(w.Engine.Busy); Assert.True(w.Engine.Paused); Assert.Equal("Resume", w.PauseText);
                Fake.Wait(() => false, 1.5);
                Assert.StartsWith("Paused", it.Status); Assert.False(it.Done);
                w.ClickPause();
                Assert.True(Fake.Wait(() => Ended(it), 60), it.Status);
                Assert.True(it.Done, it.Status); Assert.False(w.Engine.Busy);
                Assert.Single(Directory.GetFiles(outDir).Where(f => f.EndsWith(".mp3")));
                w.Close();
            }
            finally { Environment.SetEnvironmentVariable("FAKE_RATE", null); }
        }

        [AvaloniaFact]
        public void StoppingTheRunningLinkMovesOnToTheNext()
        {
            try
            {
                string outDir; var w = Ready(A + "\n" + B, "15K", out outDir); var a = w.Engine.Items[0]; var b = w.Engine.Items[1];
                w.ClickDownload();
                Assert.True(Fake.Wait(() => Running(a), 30), a.Status);
                Assert.True(w.Engine.CanStop(a));
                w.Engine.StopItem(a);
                Assert.True(Fake.Wait(() => Ended(b), 60), b.Status);
                Assert.StartsWith("Cancelled", a.Status); Assert.False(a.Done);
                Assert.True(b.Done, b.Status);
                w.Close();
            }
            finally { Environment.SetEnvironmentVariable("FAKE_RATE", null); }
        }

        [AvaloniaFact]
        public void StoppingAWaitingLinkLeavesItOutOfTheRun()
        {
            try
            {
                string outDir; var w = Ready(A + "\n" + B, "15K", out outDir); var a = w.Engine.Items[0]; var b = w.Engine.Items[1];
                w.ClickDownload();
                Assert.True(Fake.Wait(() => Running(a), 30), a.Status);
                Assert.True(w.Engine.CanStop(b));
                w.Engine.StopItem(b);
                Assert.StartsWith("Cancelled", b.Status);
                Assert.True(Fake.Wait(() => !w.Engine.Busy, 60), a.Status);
                Assert.True(a.Done, a.Status); Assert.False(b.Done);
                Assert.Single(Directory.GetFiles(outDir).Where(f => f.EndsWith(".mp3")));
                w.Close();
            }
            finally { Environment.SetEnvironmentVariable("FAKE_RATE", null); }
        }

        [AvaloniaFact]
        public void RetryFailedRunsOnlyTheOnesThatFailed()
        {
            try
            {
                string outDir; var w = Ready(A + "\n" + Failing, "2M", out outDir); var ok = w.Engine.Items[0]; var bad = w.Engine.Items[1];
                Assert.False(w.RetryFailedVisible);
                w.ClickDownload();
                Assert.True(Fake.Wait(() => !w.Engine.Busy && Ended(bad), 90), bad.Status);
                Assert.True(ok.Done); Assert.StartsWith("Failed", bad.Status);
                Assert.True(w.RetryFailedVisible);
                string okStatus = ok.Status;
                w.ClickRetryFailed();
                Assert.True(w.Engine.Busy);
                Assert.False(w.Engine.InRun(ok)); Assert.True(w.Engine.InRun(bad));
                Assert.Equal(okStatus, ok.Status);
                Assert.True(Fake.Wait(() => !w.Engine.Busy, 90), bad.Status);
                w.Close();
            }
            finally { Environment.SetEnvironmentVariable("FAKE_RATE", null); }
        }

        [AvaloniaFact]
        public void DroppedTextAndTextFilesAddTheirLinks()
        {
            Fake.Setup(Fake.NewDir("notools"));
            var w = new MainWindow(); w.Show();
            w.SetLinksText("https://example.com/one");
            string f = Path.Combine(Fake.NewDir("drop"), "links.txt");
            File.WriteAllText(f, "first https://example.com/two\nhttps://example.com/three\nnot a link");
            int n = w.DropLinks("see https://example.com/four and https://example.com/one", new[] { f, "/no/such/file.mp4" });
            Assert.Equal(3, n);   // two, three, four; one was already there
            var urls = Engine.UrlsIn(w.LinksText);
            Assert.Equal(new[] { "https://example.com/one", "https://example.com/four", "https://example.com/two", "https://example.com/three" }, urls.ToArray());
            w.Close();
        }
        [AvaloniaFact]
        public void ANotificationSaysWhenTheDownloadsAreDoneIfYouAreAway()
        {
            var said = new System.Collections.Generic.List<string>();
            Platform.NotifyHook = (t, b) => said.Add(t + " | " + b);
            try
            {
                string outDir; var w = Ready(A + "\n" + Failing, "2M", out outDir);
                w.AwayOverride = true;
                w.ClickDownload();
                Assert.True(Fake.Wait(() => !w.Engine.Busy, 90));
                Fake.Wait(() => said.Count > 0, 2);
                Assert.Single(said); Assert.Contains("1 saved", said[0]); Assert.Contains("1 failed", said[0]);
                said.Clear(); w.AwayOverride = false;                  // looking at the window: no pop-up
                w.ClickRetryFailed();
                Assert.True(Fake.Wait(() => !w.Engine.Busy, 90));
                Fake.Wait(() => false, 0.5);
                Assert.Empty(said);
                w.Close();
            }
            finally { Platform.NotifyHook = null; Environment.SetEnvironmentVariable("FAKE_RATE", null); }
        }
    }
}
