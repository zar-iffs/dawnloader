using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Dawnloader.Ui;
using Dawnloader.Core;
using Xunit;

namespace Dawnloader.Tests
{
    // a tiny local web server standing in for GitHub: path -> bytes
    sealed class Web : IDisposable
    {
        HttpListener l; public readonly Dictionary<string, byte[]> Files = new Dictionary<string, byte[]>();
        public string Base; public Action<string> OnHit;
        public Web()
        {
            var rnd = new Random(); int port;
            while (true) { port = rnd.Next(20000, 40000); try { l = new HttpListener(); l.Prefixes.Add("http://127.0.0.1:" + port + "/"); l.Start(); break; } catch (HttpListenerException) { } }
            Base = "http://127.0.0.1:" + port;
            Task.Run(async () =>
            {
                while (l.IsListening)
                {
                    HttpListenerContext c; try { c = await l.GetContextAsync(); } catch { return; }
                    if (OnHit != null) OnHit(c.Request.Url.AbsolutePath); byte[] b; if (Files.TryGetValue(c.Request.Url.AbsolutePath, out b)) { c.Response.OutputStream.Write(b, 0, b.Length); } else c.Response.StatusCode = 404;
                    c.Response.Close();
                }
            });
        }
        public void Dispose() { try { l.Stop(); l.Close(); } catch { } }

        // an archive laid out like tools/package.sh makes it, holding `payload` as the program
        public static byte[] Archive(string suffix, byte[] payload)
        {
            string dir = Fake.NewDir("arch");
            if (suffix.EndsWith(".zip"))
            {
                string z = Path.Combine(dir, "a.zip");
                using (var zf = ZipFile.Open(z, ZipArchiveMode.Create)) { var e = zf.CreateEntry("Dawnloader.exe"); using (var s = e.Open()) s.Write(payload, 0, payload.Length); }
                return File.ReadAllBytes(z);
            }
            Directory.CreateDirectory(Path.Combine(dir, "Dawnloader")); File.WriteAllBytes(Path.Combine(dir, "Dawnloader", "Dawnloader"), payload);
            string t = Path.Combine(Fake.NewDir("arch2"), "a.tar.gz");
            var p = Process.Start("tar", "-C \"" + dir + "\" -czf \"" + t + "\" Dawnloader"); p.WaitForExit();
            return File.ReadAllBytes(t);
        }

        // what GitHub's "latest release" answers
        public static string Release(string tag, string baseUrl)
        {
            return "{\"tag_name\":\"v" + tag + "\",\"html_url\":\"" + baseUrl + "/rel\",\"assets\":[" +
                "{\"name\":\"Dawnloader-" + tag + "-windows.zip\",\"browser_download_url\":\"" + baseUrl + "/dl/windows.zip\"}," +
                "{\"name\":\"Dawnloader-" + tag + "-linux-x64.tar.gz\",\"browser_download_url\":\"" + baseUrl + "/dl/linux.tar.gz\"}," +
                "{\"name\":\"Dawnloader-" + tag + "-mac-arm64.zip\",\"browser_download_url\":\"" + baseUrl + "/dl/mac.zip\"}]}";
        }
    }

    public class SelfUpdateTests
    {
        static string FakeExe(string content)
        {
            string p = Path.Combine(Fake.NewDir("exe"), "Dawnloader.exe"); File.WriteAllText(p, content); return p;
        }

        [Fact]
        public void PicksTheDownloadForThisSystem()
        {
            var assets = Json.Parse(Web.Release("2030.1.1", "http://x")) as Dictionary<string, object>;
            Assert.Equal("http://x/dl/windows.zip", SelfUpdate.PickAsset(assets["assets"], "-windows.zip"));
            Assert.Equal("http://x/dl/linux.tar.gz", SelfUpdate.PickAsset(assets["assets"], "-linux-x64.tar.gz"));
            Assert.Null(SelfUpdate.PickAsset(assets["assets"], "-linux-arm64.tar.gz"));
            Assert.Null(SelfUpdate.PickAsset(null, "-windows.zip"));
        }

        [Fact]
        public async Task CheckReportsTheDownloadAddress()
        {
            using (var w = new Web())
            {
                w.Files["/api"] = Encoding.UTF8.GetBytes(Web.Release("2999.1.1", w.Base));
                var r = await Updates.Check(w.Base + "/api");
                Assert.True(r.Newer); Assert.Equal("2999.1.1", r.Latest);
                Assert.Equal(w.Base + (SelfUpdate.AssetSuffix().EndsWith(".zip") ? "/dl/windows.zip" : "/dl/linux.tar.gz"), r.AssetUrl);
            }
        }

        [Fact]
        public async Task StagesTheNewProgramBesideTheOldOne()
        {
            foreach (var suffix in new[] { "-windows.zip", "-linux-x64.tar.gz" })
                using (var w = new Web())
                {
                    w.Files["/a"] = Web.Archive(suffix, Encoding.UTF8.GetBytes("NEW PROGRAM " + suffix));
                    string exe = FakeExe("old");
                    var prog = new List<double>();
                    string staged = await SelfUpdate.Stage(w.Base + "/a", suffix, exe, p => prog.Add(p));
                    Assert.Equal(exe + ".new", staged);
                    Assert.Equal("NEW PROGRAM " + suffix, File.ReadAllText(staged));
                    Assert.Equal("old", File.ReadAllText(exe));   // nothing is replaced yet
                    Assert.Contains(1.0, prog);
                }
        }

        [Fact]
        public async Task ABrokenDownloadStagesNothing()
        {
            using (var w = new Web())
            {
                w.Files["/a"] = Encoding.UTF8.GetBytes("this is not an archive");
                string exe = FakeExe("old");
                await Assert.ThrowsAnyAsync<Exception>(() => SelfUpdate.Stage(w.Base + "/a", "-windows.zip", exe, null));
                await Assert.ThrowsAnyAsync<Exception>(() => SelfUpdate.Stage(w.Base + "/missing", "-windows.zip", exe, null));
                Assert.False(File.Exists(exe + ".new")); Assert.Equal("old", File.ReadAllText(exe));
            }
        }

        [Fact]
        public void ApplySwapsAndKeepsTheOldOneUntilNextStart()
        {
            string exe = FakeExe("old"); File.WriteAllText(exe + ".new", "new");
            Assert.True(SelfUpdate.Apply(exe));
            Assert.Equal("new", File.ReadAllText(exe)); Assert.Equal("old", File.ReadAllText(exe + ".old")); Assert.False(File.Exists(exe + ".new"));
            SelfUpdate.Cleanup(exe);
            Assert.False(File.Exists(exe + ".old")); Assert.Equal("new", File.ReadAllText(exe));
        }

        [Fact]
        public void ApplyWithNothingStagedChangesNothing()
        {
            string exe = FakeExe("old");
            Assert.False(SelfUpdate.Apply(exe));
            Assert.Equal("old", File.ReadAllText(exe)); Assert.False(File.Exists(exe + ".old"));
        }

        [Fact]
        public void ApplyLeavesEverythingAloneIfItCannotSwap()
        {
            string exe = FakeExe("old"); File.WriteAllText(exe + ".new", "new"); Directory.CreateDirectory(exe + ".old"); File.WriteAllText(Path.Combine(exe + ".old", "x"), "x");   // a folder in the way of the old copy
            Assert.False(SelfUpdate.Apply(exe));
            Assert.Equal("old", File.ReadAllText(exe));
        }

    }
}
