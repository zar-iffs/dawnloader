using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Dawnloader.Core;
using Dawnloader.Ui;
using Xunit;

namespace Dawnloader.Tests
{
    // problems found by the final whole-branch review
    public class ReviewFixTests
    {
        [AvaloniaFact]
        public void DetailsWindowStaysFastAndKeepsOnlyTheLastLines()
        {
            var w = new LogWindow(Enumerable.Range(0, 100).Select(i => "old " + i)); w.Show();
            var box = (TextBox)w.Content;
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < 6000; i++) w.Add("line " + i);
            Assert.True(sw.ElapsedMilliseconds < 1500, "adding 6000 lines took " + sw.ElapsedMilliseconds + " ms on the UI thread");
            w.Flush(); Assert.True((box.Text ?? "").EndsWith("line 5999"), "the newest line never showed; box has " + (box.Text ?? "").Length + " chars, ends " + (box.Text ?? "").Substring(Math.Max(0, (box.Text ?? "").Length - 20)));
            int n = box.Text.Split('\n').Length;
            Assert.True(n <= 2000, n + " lines kept in the box");
            Assert.DoesNotContain("old 0\n", box.Text);
            w.Close();
        }

        [AvaloniaFact]
        public async Task UnpackingTheUpdateHappensOffTheUiThread()
        {
            using (var w = new Web())
            {
                string suffix = SelfUpdate.AssetSuffix();
                w.Files["/a"] = Web.Archive(suffix, new byte[3 * 1024 * 1024]);
                string exe = Path.Combine(Fake.NewDir("exe"), "Dawnloader.exe"); File.WriteAllText(exe, "old");
                int ui = Thread.CurrentThread.ManagedThreadId; var seen = new List<int>();
                await SelfUpdate.Stage(w.Base + "/a", suffix, exe, p => seen.Add(Thread.CurrentThread.ManagedThreadId));
                Assert.NotEmpty(seen);
                Assert.DoesNotContain(ui, seen);
            }
        }

        [AvaloniaFact]
        public async Task TwoRequestsToUpdateShareOneDownload()
        {
            using (var w = new Web())
            {
                string suffix = SelfUpdate.AssetSuffix();
                w.Files["/a"] = Web.Archive(suffix, Encoding.UTF8.GetBytes("NEW"));
                string exe = Path.Combine(Fake.NewDir("exe"), "Dawnloader.exe"); File.WriteAllText(exe, "old");
                var t1 = SelfUpdate.StageShared(w.Base + "/a", suffix, exe, null);
                var t2 = SelfUpdate.StageShared(w.Base + "/a", suffix, exe, null);
                Assert.Same(t1, t2);
                await t1;
                var t3 = SelfUpdate.StageShared(w.Base + "/a", suffix, exe, null);
                Assert.NotSame(t1, t3); await t3;
            }
        }

        [Fact]
        public void CleanupRemovesOnlyOldLeftovers()
        {
            string exe = Path.Combine(Fake.NewDir("exe"), "Dawnloader.exe"); File.WriteAllText(exe, "x");
            string oldPart = exe + ".new.111.part", freshPart = exe + ".new.222.part";
            File.WriteAllText(oldPart, "x"); File.WriteAllText(freshPart, "x"); File.SetLastWriteTimeUtc(oldPart, DateTime.UtcNow.AddDays(-3));
            string oldDir = Path.Combine(Path.GetTempPath(), "dawnloader-update-" + Guid.NewGuid().ToString("N").Substring(0, 8)), freshDir = oldDir + "b";
            Directory.CreateDirectory(oldDir); Directory.CreateDirectory(freshDir); Directory.SetLastWriteTimeUtc(oldDir, DateTime.UtcNow.AddDays(-3));
            SelfUpdate.Cleanup(exe);
            Assert.False(File.Exists(oldPart)); Assert.True(File.Exists(freshPart));   // another copy of the app may be downloading right now
            Assert.False(Directory.Exists(oldDir)); Assert.True(Directory.Exists(freshDir));
            Directory.Delete(freshDir, true);
        }

        [Fact]
        public void SignInCopiesLiveInAFolderOnlyTheUserCanOpen()
        {
            Fake.Setup(Fake.NewDir("notools"));
            string d = Platform.PrivateTempDir();
            Assert.StartsWith(Platform.DataDir, d);
            if (!Platform.IsWindows)
                Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(d));
        }

        [AvaloniaFact]
        public void ACutInProgressIsNeverUnderTheFinalName()
        {
            string tools = Fake.NewDir("tools");
            File.CreateSymbolicLink(Path.Combine(tools, "yt-dlp"), "/usr/local/bin/yt-dlp");
            File.CreateSymbolicLink(Path.Combine(tools, "aria2c"), "/usr/bin/aria2c");
            string ff = Path.Combine(tools, "ffmpeg");
            File.WriteAllText(ff, "#!/bin/sh\n/usr/bin/ffmpeg \"$@\"\nrc=$?\nsleep 5\nexit $rc\n");
            File.SetUnixFileMode(ff, (UnixFileMode)0x1ED);   // 755
            Fake.Setup(tools); Fake.MediaServer();
            var w = new MainWindow(); w.Show();
            string outDir = Fake.NewDir("out"); w.OutDirText = outDir;
            w.SetLinksText("http://127.0.0.1:8765/big.mp4"); w.FlushLinks();
            Assert.True(Fake.Wait(() => w.Engine.Items.Count == 1 && w.Engine.Items[0].State == 2, 30), "link not ready");
            w.SelectRow(0); w.ClipStartText = "0:01"; w.ClipEndText = "0:06";
            w.ClickDownload();
            Assert.True(Fake.Wait(() => Fake.Children().Contains("ffmpeg -y -v error") && Directory.GetFiles(outDir, "*.mp4").Length > 0, 90),   // ffmpeg has written its file and is still running
                 "the cut never started: " + Fake.Children() + " | status: " + w.Engine.Items[0].Status + " | " + w.StatusText + " | files: " + string.Join(",", Directory.GetFileSystemEntries(outDir, "*", SearchOption.AllDirectories).Select(Path.GetFileName)));
            Assert.DoesNotContain(Directory.GetFiles(outDir, "*.mp4"), f => !f.Contains("cut-tmp"));   // the unfinished clip must not look finished
            Assert.True(Fake.Wait(() => Directory.GetFiles(outDir, "*.mp4").Any(f => !f.Contains("cut-tmp")), 30), "the finished clip never got its real name");
            Assert.DoesNotContain(Directory.GetFiles(outDir), f => f.Contains("cut-tmp"));
            w.Close();
        }
    }
}
