// Downloads yt-dlp, ffmpeg, deno (and aria2 on Windows) from their official sites into the user's own folder - no admin rights, no package manager.
// Windows uses .exe/.zip; Linux and macOS use the official standalone binaries (ffmpeg: static builds, unpacked with the system `tar` on Linux).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Dawnloader.Core
{
    public class ToolPkg
    {
        public string Name;          // yt-dlp, ffmpeg, deno, aria2c
        public string File;          // name of the downloaded file
        public long SizeMB;
        public string[] Urls;        // tried in order
        public string[] Pick;        // for archives: file names to take out (null = the download itself is the program)
        public string SaveAs;        // for a plain download: final file name
    }

    public class ToolInstaller
    {
        readonly Action<Action> ui;
        volatile bool cancel; CancellationTokenSource cts;
        public event Action<string> Log;
        public event Action<double, string> Progress;     // 0..1 overall, text
        public ToolInstaller(Action<Action> ui) { this.ui = ui; }
        public bool Running { get; private set; }

        static bool Arm { get { return RuntimeInformation.ProcessArchitecture == Architecture.Arm64; } }

        static string[] Mirror(params string[] urls)
        {
            string m = Environment.GetEnvironmentVariable("YTD_TOOL_MIRROR");   // for testing only
            if (string.IsNullOrEmpty(m)) return urls;
            var r = new string[urls.Length];
            for (int i = 0; i < urls.Length; i++) r[i] = m.TrimEnd('/') + "/" + urls[i].Substring(urls[i].LastIndexOf('/') + 1);
            return r;
        }

        public static List<ToolPkg> Missing(Engine e)
        {
            return Packages(e.YtDlp == null, e.Ffmpeg == null, e.Deno == null, e.Aria2 == null);
        }

        public static List<ToolPkg> Packages(bool ytdlp, bool ffmpeg, bool deno, bool aria2)
        {
            var l = new List<ToolPkg>();
            const string yt = "https://github.com/yt-dlp/yt-dlp/releases/latest/download/";
            const string dn = "https://github.com/denoland/deno/releases/latest/download/";
            switch (Platform.Current)
            {
                case OS.Windows:
                    if (ytdlp) l.Add(new ToolPkg { Name = "yt-dlp", File = "yt-dlp.exe", SaveAs = "yt-dlp.exe", SizeMB = 24, Urls = Mirror(yt + "yt-dlp.exe") });
                    if (ffmpeg) l.Add(new ToolPkg { Name = "ffmpeg", File = "ffmpeg-essentials.zip", SizeMB = 115, Pick = new[] { "ffmpeg.exe", "ffprobe.exe" },
                        Urls = Mirror("https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip",
                                      "https://github.com/yt-dlp/FFmpeg-Builds/releases/download/latest/ffmpeg-master-latest-win64-gpl.zip") });
                    if (deno) l.Add(new ToolPkg { Name = "deno", File = "deno.zip", SizeMB = 43, Pick = new[] { "deno.exe" },
                        Urls = Mirror(dn + (Arm ? "deno-aarch64-pc-windows-msvc.zip" : "deno-x86_64-pc-windows-msvc.zip")) });
                    if (aria2) l.Add(new ToolPkg { Name = "aria2c", File = "aria2.zip", SizeMB = 3, Pick = new[] { "aria2c.exe" },
                        Urls = Mirror("https://github.com/aria2/aria2/releases/download/release-1.37.0/aria2-1.37.0-win-64bit-build1.zip") });
                    break;
                case OS.Mac:
                    if (ytdlp) l.Add(new ToolPkg { Name = "yt-dlp", File = "yt-dlp_macos", SaveAs = "yt-dlp", SizeMB = 38, Urls = Mirror(yt + "yt-dlp_macos") });
                    if (ffmpeg)
                    {
                        string a = Arm ? "arm64" : "amd64"; string b = "https://ffmpeg.martin-riedl.de/redirect/latest/macos/" + a + "/release/";
                        l.Add(new ToolPkg { Name = "ffmpeg", File = "ffmpeg.zip", SizeMB = 29, Pick = new[] { "ffmpeg" }, Urls = Mirror(b + "ffmpeg.zip") });
                        l.Add(new ToolPkg { Name = "ffprobe", File = "ffprobe.zip", SizeMB = 29, Pick = new[] { "ffprobe" }, Urls = Mirror(b + "ffprobe.zip") });
                    }
                    if (deno) l.Add(new ToolPkg { Name = "deno", File = "deno.zip", SizeMB = 40, Pick = new[] { "deno" },
                        Urls = Mirror(dn + (Arm ? "deno-aarch64-apple-darwin.zip" : "deno-x86_64-apple-darwin.zip")) });
                    break;
                default:
                    if (ytdlp) l.Add(new ToolPkg { Name = "yt-dlp", File = "yt-dlp_linux", SaveAs = "yt-dlp", SizeMB = 41, Urls = Mirror(yt + (Arm ? "yt-dlp_linux_aarch64" : "yt-dlp_linux")) });
                    if (ffmpeg) l.Add(new ToolPkg { Name = "ffmpeg", File = "ffmpeg.tar.xz", SizeMB = 65, Pick = new[] { "ffmpeg", "ffprobe" },
                        Urls = Mirror("https://github.com/yt-dlp/FFmpeg-Builds/releases/download/latest/" + (Arm ? "ffmpeg-master-latest-linuxarm64-gpl.tar.xz" : "ffmpeg-master-latest-linux64-gpl.tar.xz")) });
                    if (deno) l.Add(new ToolPkg { Name = "deno", File = "deno.zip", SizeMB = 42, Pick = new[] { "deno" },
                        Urls = Mirror(dn + (Arm ? "deno-aarch64-unknown-linux-gnu.zip" : "deno-x86_64-unknown-linux-gnu.zip")) });
                    break;
            }
            // aria2c has no official Mac/Linux download: it stays optional (brew install aria2 / apt install aria2)
            return l;
        }

        public void Cancel() { cancel = true; try { if (cts != null) cts.Cancel(); } catch { } }

        // runs on a worker thread; `done` is called on the window thread with a list of problems (empty = all installed)
        public void Run(List<ToolPkg> todo, Action<List<string>> done)
        {
            if (Running) return;
            Running = true; cancel = false; cts = new CancellationTokenSource();
            string tdir = Platform.ToolsDir;
            var th = new Thread(() =>
            {
                var failed = new List<string>();
                try { Directory.CreateDirectory(tdir); }
                catch (Exception ex) { failed.Add("Can't create " + tdir + ": " + ex.Message); }
                for (int i = 0; i < todo.Count && Directory.Exists(tdir) && !cancel; i++)
                {
                    var t = todo[i]; string err = null;
                    foreach (var url in t.Urls)
                    {
                        if (cancel) break;
                        Say("> download " + url);
                        err = InstallOne(t, url, tdir, i, todo.Count);
                        if (err == null) { Say("  " + t.Name + " installed"); break; }
                        Say("  failed: " + err);
                    }
                    if (err != null && !cancel) failed.Add(t.Name + ": " + err);
                }
                ui(() => { Running = false; done(failed); });
            });
            th.IsBackground = true; th.Start();
        }

        void Say(string s) { ui(() => { if (Log != null) Log(s); }); }
        void Prog(double v, string s) { ui(() => { if (Progress != null) Progress(v, s); }); }

        string InstallOne(ToolPkg t, string url, string tdir, int idx, int count)
        {
            string tmp = Path.Combine(tdir, t.File + ".part");
            try
            {
                using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) })
                {
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("Dawnloader");
                    using (var resp = http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cts.Token).Result)
                    {
                        if (!resp.IsSuccessStatusCode) return "server said HTTP " + (int)resp.StatusCode;
                        long total = resp.Content.Headers.ContentLength ?? -1, done = 0;
                        using (var rs = resp.Content.ReadAsStreamAsync().Result)
                        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write))
                        {
                            var buf = new byte[81920]; int n; var sw = Stopwatch.StartNew(); long last = -1000;
                            while ((n = rs.ReadAsync(buf, 0, buf.Length, cts.Token).Result) > 0)
                            {
                                if (cancel) return "cancelled";
                                fs.Write(buf, 0, n); done += n;
                                if (sw.ElapsedMilliseconds - last > 250)
                                {
                                    last = sw.ElapsedMilliseconds;
                                    double frac = total > 0 ? (double)done / total : 0;
                                    Prog((idx + frac) / count, "Installing " + t.Name + " (" + (idx + 1) + " of " + count + ")...  " + Fmtx.Bytes(done) + (total > 0 ? " of " + Fmtx.Bytes(total) : ""));
                                }
                            }
                        }
                        if (total > 0 && done < total) return "download was cut off";
                    }
                }
                Prog((idx + 1.0) / count, "Installing " + t.Name + " (" + (idx + 1) + " of " + count + ")...  unpacking");
                if (t.Pick == null) return Place(tmp, Path.Combine(tdir, t.SaveAs));
                if (t.File.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                {
                    using (var z = ZipFile.OpenRead(tmp))
                        foreach (var want in t.Pick)
                        {
                            ZipArchiveEntry hit = null;
                            foreach (var en in z.Entries) if (string.Equals(en.Name, want, StringComparison.OrdinalIgnoreCase)) { hit = en; break; }
                            if (hit == null) return want + " not found in the download";
                            string x = Path.Combine(tdir, want + ".new");
                            hit.ExtractToFile(x, true);
                            string e2 = Place(x, Path.Combine(tdir, want)); if (e2 != null) return e2;
                        }
                    return null;
                }
                // .tar.xz (Linux ffmpeg): the system tar unpacks it
                string work = Path.Combine(tdir, "unpack.tmp");
                try
                {
                    if (Directory.Exists(work)) Directory.Delete(work, true);
                    Directory.CreateDirectory(work);
                    var psi = new ProcessStartInfo("tar") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true };
                    foreach (var a in new[] { "-xJf", tmp, "-C", work }) psi.ArgumentList.Add(a);
                    using (var p = Process.Start(psi)) { string er = p.StandardError.ReadToEnd(); p.WaitForExit(); if (p.ExitCode != 0) return "tar could not unpack it (" + er.Trim() + ") - is xz installed?"; }
                    foreach (var want in t.Pick)
                    {
                        string found = null;
                        foreach (var f in Directory.GetFiles(work, want, SearchOption.AllDirectories)) { found = f; break; }
                        if (found == null) return want + " not found in the download";
                        string e2 = Place(found, Path.Combine(tdir, want)); if (e2 != null) return e2;
                    }
                    return null;
                }
                finally { try { Directory.Delete(work, true); } catch { } }
            }
            catch (Exception ex)
            {
                if (cancel) return "cancelled";
                var inner = ex is AggregateException && ex.InnerException != null ? ex.InnerException : ex;
                return inner.Message;
            }
            finally { try { if (File.Exists(tmp)) File.Delete(tmp); } catch { } }
        }

        // moves the program into place and makes it runnable; returns an error text or null
        static string Place(string from, string to)
        {
            if (Platform.IsWindows)
            {
                var head = new byte[2];
                using (var f = File.OpenRead(from)) f.Read(head, 0, 2);
                if (head[0] != 'M' || head[1] != 'Z') { File.Delete(from); return "the download is not a program (maybe blocked by a network filter)"; }
            }
            if (File.Exists(to)) File.Delete(to);
            File.Move(from, to, true);
            if (!Platform.IsWindows)
                File.SetUnixFileMode(to, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
            return null;
        }
    }
}
