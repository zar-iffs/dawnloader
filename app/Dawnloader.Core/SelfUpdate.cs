// Updating Dawnloader itself (Windows and Linux), only when asked (About > Check for updates > Update now):
// download the new program next to the running one as "<exe>.new", then swap the two and restart. The running file is renamed, never overwritten, so it works while the app is open
// (Windows allows renaming a running exe). The Mac app is a signed-by-you bundle, so there the person downloads it themselves.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace Dawnloader.Core
{
    public static class SelfUpdate
    {
        // the ending of this system's file in a release (see tools/package.sh); null where we don't update in place
        public static string AssetSuffix()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return "-windows.zip";
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux) && RuntimeInformation.OSArchitecture == Architecture.X64) return "-linux-x64.tar.gz";
            return null;
        }

        public static string PickAsset(object assets, string suffix)
        {
            var list = assets as object[];
            if (list == null || suffix == null) return null;
            foreach (var o in list)
            {
                var d = o as Dictionary<string, object>; object n, u;
                if (d != null && d.TryGetValue("name", out n) && Convert.ToString(n).EndsWith(suffix, StringComparison.OrdinalIgnoreCase) && d.TryGetValue("browser_download_url", out u))
                    return Convert.ToString(u);
            }
            return null;
        }

        // the program file to replace, or false when this copy can't update itself (Mac, a dev build, a read-only folder)
        // installed with Scoop or winget? Then that tool keeps the app up to date, not Update now.
        public static string ManagedBy(string exePath)
        {
            string p = (exePath ?? "").Replace('/', '\\').ToLowerInvariant();
            if (p.Contains("\\scoop\\apps\\")) return "scoop";
            if (p.Contains("\\microsoft\\winget\\packages\\")) return "winget";
            return null;
        }
        public static string UpdateCommand(string manager)
        {
            return manager == "scoop" ? "scoop update dawnloader" : manager == "winget" ? "winget upgrade " + AppInfo.WingetId : null;
        }
        public static string ManagedBy() { return ManagedBy(Environment.GetEnvironmentVariable("DAWNLOADER_SELF_PATH") ?? Environment.ProcessPath); }

        public static bool CanReplace(out string exe)
        {
            exe = Environment.GetEnvironmentVariable("DAWNLOADER_SELF_PATH");   // for testing only
            if (!string.IsNullOrEmpty(exe)) return true;
            exe = null;
            if (AssetSuffix() == null) return false;
            var asm = Assembly.GetEntryAssembly();
            if (asm == null || !string.IsNullOrEmpty(asm.Location)) return false;   // not a single-file program (run from a build folder)
            string p = Environment.ProcessPath;
            if (string.IsNullOrEmpty(p) || !File.Exists(p)) return false;
            try
            {
                string probe = Path.Combine(Path.GetDirectoryName(p), ".dawnloader-write-test-" + Guid.NewGuid().ToString("N").Substring(0, 6));
                File.WriteAllText(probe, ""); File.Delete(probe);
            }
            catch { return false; }
            exe = p; return true;
        }

        public static async Task<string> Stage(string url, string suffix, string exe, Action<double> progress)
        {
            string work = Path.Combine(Path.GetTempPath(), "dawnloader-update-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(work);
            string neu = exe + ".new", part = neu + "." + Environment.ProcessId + ".part";   // per process: two running copies must not share a half-written file
            try
            {
                string arc = Path.Combine(work, "download");
                using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) })
                {
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("Dawnloader/" + AppInfo.Version);
                    using (var resp = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
                    {
                        resp.EnsureSuccessStatusCode();
                        long total = resp.Content.Headers.ContentLength ?? -1, got = 0;
                        using (var src = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false))
                        using (var dst = File.Create(arc))
                        {
                            var buf = new byte[81920]; int n;
                            while ((n = await src.ReadAsync(buf, 0, buf.Length).ConfigureAwait(false)) > 0)
                            {
                                dst.Write(buf, 0, n); got += n;
                                if (progress != null && total > 0) progress(Math.Min(0.99, (double)got / total));
                            }
                        }
                    }
                }
                if (suffix.EndsWith(".zip"))
                {
                    using (var zf = ZipFile.OpenRead(arc))
                    {
                        ZipArchiveEntry e = null;
                        foreach (var x in zf.Entries) if (x.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) { e = x; break; }
                        if (e == null) throw new InvalidDataException("the download has no program in it");
                        e.ExtractToFile(part, true);
                    }
                }
                else
                {
                    string ex = Path.Combine(work, "x"); Directory.CreateDirectory(ex);
                    var psi = new ProcessStartInfo("tar") { UseShellExecute = false, RedirectStandardError = true };
                    psi.ArgumentList.Add("-xzf"); psi.ArgumentList.Add(arc); psi.ArgumentList.Add("-C"); psi.ArgumentList.Add(ex);
                    using (var p = Process.Start(psi)) { p.StandardError.ReadToEnd(); p.WaitForExit(); if (p.ExitCode != 0) throw new InvalidDataException("the download could not be unpacked"); }
                    string prog = Path.Combine(ex, "Dawnloader", "Dawnloader");
                    if (!File.Exists(prog)) throw new InvalidDataException("the download has no program in it");
                    File.Copy(prog, part, true);
                    try { File.SetUnixFileMode(part, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute); } catch { }
                }
                if (new FileInfo(part).Length == 0) throw new InvalidDataException("the downloaded program is empty");
                if (File.Exists(neu)) File.Delete(neu);
                File.Move(part, neu);
                if (progress != null) progress(1.0);
                return neu;
            }
            catch { try { if (File.Exists(part)) File.Delete(part); } catch { } throw; }
            finally { try { Directory.Delete(work, true); } catch { } }
        }

        // one download at a time: the start-up check and About's button share it instead of writing the same files
        static Task<string> running; static readonly object gate = new object();
        public static Task<string> StageShared(string url, string suffix, string exe, Action<double> progress)
        {
            lock (gate)
            {
                if (running == null || running.IsCompleted) running = Task.Run(() => Stage(url, suffix, exe, progress));
                return running;
            }
        }

        // which release the waiting "<exe>.new" is and which one was last installed, remembered across starts.
        // (The build's own version number can lag behind its release tag; without this the same release would be downloaded again at every start.)
        static string StatePath { get { return Path.Combine(Platform.DataDir, "update-state.txt"); } }
        static string StateGet(string key)
        {
            try { foreach (var l in File.ReadAllLines(StatePath)) if (l.StartsWith(key + "=")) return l.Substring(key.Length + 1).Trim(); } catch { }
            return null;
        }
        static void StateSet(string key, string val)
        {
            try
            {
                var keep = new List<string>();
                try { foreach (var l in File.ReadAllLines(StatePath)) if (!l.StartsWith(key + "=")) keep.Add(l); } catch { }
                if (!string.IsNullOrEmpty(val)) keep.Add(key + "=" + val);
                Directory.CreateDirectory(Platform.DataDir); File.WriteAllLines(StatePath, keep);
            }
            catch { }
        }
        public static void RecordStaged(string tag) { StateSet("staged", (tag ?? "").TrimStart('v', 'V')); }
        public static string StagedVersion() { return StateGet("staged"); }
        public static string InstalledVersion() { return StateGet("installed"); }

        // download a release's program, unless that very release is already waiting next to the running one
        public static async Task StageOrReuse(string url, string tag, string exe, Action<double> progress)
        {
            tag = (tag ?? "").TrimStart('v', 'V');
            if (Staged(exe) && StagedVersion() == tag) return;
            await StageShared(url, AssetSuffix(), exe, progress);
            RecordStaged(tag);
        }

        public static bool Staged(string exe) { return File.Exists(exe + ".new"); }

        // swaps in the staged program: the running file becomes "<exe>.old" (removed by Cleanup on the next start)
        public static bool Apply(string exe)
        {
            string neu = exe + ".new", old = exe + ".old";
            if (!File.Exists(neu)) return false;
            bool moved = false;
            try
            {
                if (File.Exists(old)) File.Delete(old);
                File.Move(exe, old); moved = true;
                File.Move(neu, exe);
                string tag = StagedVersion(); if (tag != null) { StateSet("installed", tag); StateSet("staged", null); }
                return true;
            }
            catch
            {
                if (moved && !File.Exists(exe)) { try { File.Move(old, exe); } catch { } }
                return false;
            }
        }

        public static void Cleanup(string exe)
        {
            try { if (File.Exists(exe + ".old")) File.Delete(exe + ".old"); } catch { }
            // half-written downloads and unpack folders from runs that were closed mid-update (a day old, so another copy still working is left alone)
            DateTime old = DateTime.UtcNow.AddDays(-1);
            try { foreach (var f in Directory.GetFiles(Path.GetDirectoryName(exe), Path.GetFileName(exe) + ".new.*.part")) if (File.GetLastWriteTimeUtc(f) < old) File.Delete(f); } catch { }
            try { foreach (var d in Directory.GetDirectories(Path.GetTempPath(), "dawnloader-update-*")) if (Directory.GetLastWriteTimeUtc(d) < old) Directory.Delete(d, true); } catch { }
        }

        public static void Relaunch(string exe)
        {
            try { Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false }); } catch { }
        }
    }
}
