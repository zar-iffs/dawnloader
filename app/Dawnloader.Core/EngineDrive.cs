// Google Drive: check a file (size + name), download the original, and (audio mode) convert it with ffmpeg.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;

namespace Dawnloader.Core
{
    public partial class Engine
    {
        volatile bool driveCancel, driveRunning; bool driveFetching;
        string cookieError, exportedCookies, exportedFor; DateTime exportedAt;

        // Runs on a worker thread. Returns the cookies to use for Google Drive requests (empty container = signed out).
        CookieContainer DriveCookies(Opts o)
        {
            cookieError = null;
            if (o.Cookies == "") return new CookieContainer();
            if (o.Cookies == "file") return Web.LoadCookies(o.CookieFile);
            lock (this)
            {
                if (exportedCookies != null && exportedFor == o.Cookies && (DateTime.Now - exportedAt).TotalMinutes < 10 && File.Exists(exportedCookies))
                    return Web.LoadCookies(exportedCookies);
                if (YtDlp == null) { cookieError = "yt-dlp is needed to read the browser sign-in"; return new CookieContainer(); }
                string tmp = Path.Combine(Platform.PrivateTempDir(), "ytd-cookies-" + o.Cookies + ".txt");
                try { File.Delete(tmp); } catch { }
                var psi = new ProcessStartInfo(YtDlp, "--ignore-config --no-warnings --cookies-from-browser " + o.Cookies + " --cookies " + Runner.Quote(tmp) + " --simulate ytd-cookie-export:");
                psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
                psi.EnvironmentVariables["PATH"] = PathEnv;
                string err = "";
                try
                {
                    using (var p = Process.Start(psi))
                    {
                        var errTask = p.StandardError.ReadToEndAsync(); p.StandardOutput.ReadToEnd();
                        p.WaitForExit(60000); err = errTask.Result;
                    }
                }
                catch (Exception ex) { err = ex.Message; }
                int lines = 0;
                try { foreach (var l in File.ReadAllLines(tmp)) if (l.Length > 0 && (!l.StartsWith("#") || l.StartsWith("#HttpOnly_"))) lines++; } catch { }
                if (lines == 0)
                {
                    var m = Regex.Match(err, @"ERROR:\s*(.+)");
                    string b = o.Cookies.Substring(0, 1).ToUpperInvariant() + o.Cookies.Substring(1);
                    cookieError = "Couldn't read " + b + "'s sign-in" + (m.Success && !m.Value.Contains("ytd-cookie-export") ? ": " + m.Groups[1].Value.Trim() : "") +
                                  ". Close " + b + " and try again, or use Firefox / a cookies.txt file.";
                    ui(() => { L(cookieError); });
                    return new CookieContainer();
                }
                exportedCookies = tmp; exportedFor = o.Cookies; exportedAt = DateTime.Now;
                ui(() => { L("Read " + lines + " sign-in cookies from " + o.Cookies + "."); });
                return Web.LoadCookies(tmp);
            }
        }

        static string DriveStatus(WebFile wf, Opts o)
        {
            switch (wf.Kind)
            {
                case "signin": return o.Cookies == "" ? "Needs sign-in - set Sign-in" : "No access with this Google account";
                case "quota": return "Drive limit reached - try later";
                case "net": return "No connection to Google Drive";
                default: return o.Cookies == "" ? "No access - try Sign-in" : "No access / file not found";
            }
        }

        // ---------------- Google Drive: check (size + name) on a worker thread
        void FetchDrive(Item it)
        {
            driveFetching = true;
            var o = Options();
            var th = new Thread(() =>
            {
                var wf = new WebFile(); byte[] thumb = null;
                try
                {
                    var cc = new CookieContainer();
                    var resp = Web.OpenDrive(it.DriveId, cc, wf);                       // 1st try: signed out
                    if (resp == null && (wf.Kind == "signin" || wf.Kind == "noaccess") && o.Cookies != "")
                    {
                        cc = DriveCookies(o); wf = new WebFile();
                        resp = Web.OpenDrive(it.DriveId, cc, wf);                       // 2nd try: signed in
                        if (resp != null) it.UseCookies = true;
                    }
                    if (resp != null) { try { wf.Req.Abort(); } catch { } try { resp.Close(); } catch { } thumb = Web.DriveThumb(it.DriveId, cc); }
                }
                catch (Exception ex) { wf.Kind = "net"; wf.Error = ex.Message; }
                try
                {
                    ui(() =>
                    {
                        driveFetching = false;
                        if (Items.Contains(it))
                        {
                            if (wf.Name != null)
                            {
                                it.FileName = wf.Name; it.Title = Path.GetFileNameWithoutExtension(wf.Name); it.ProbeSize = wf.Size;
                                it.TitleText = it.Title; it.State = 2; Recompute(it);
                                if (thumb != null) { it.Thumb = thumb; Touch(it); }
                                L("Drive file \"" + wf.Name + "\": " + Fmtx.Bytes(wf.Size));
                            }
                            else
                            {
                                it.State = 3; it.Error = wf.Error;
                                SetItemStatus(it, DriveStatus(wf, o), "bad", (wf.Kind == "signin" || wf.Kind == "noaccess") && o.Cookies == "" ? "firefox" : wf.Kind == "net" || wf.Kind == "quota" ? "retry" : "");
                                it.Tip = wf.Error + (cookieError != null ? "\n" + cookieError : "");
                                L("Drive " + it.DriveId + ": " + wf.Error + (cookieError != null ? " (" + cookieError + ")" : ""));
                            }
                        }
                        FetchNext();
                    });
                }
                catch { }
            });
            th.IsBackground = true; th.Start();
        }

        // ---------------- Google Drive: download the original file, then (audio mode) convert with Ffmpeg
        void StartDrive(Item it)
        {
            var o = Options();
            if (!o.Video && Ffmpeg == null) { DriveFinished(it, false, "ffmpeg is needed to extract audio", "other"); return; }
            string outDir = OutDir;
            driveCancel = false; driveRunning = true;
            SetItemStatus(it, "Starting...", "run");
            L("Google Drive download: " + it.Url);
            var th = new Thread(() =>
            {
                string error = null, errKind = "other", saved = null;
                try
                {
                    var cc = it.UseCookies ? DriveCookies(o) : new CookieContainer();
                    var wf = new WebFile();
                    var resp = Web.OpenDrive(it.DriveId, cc, wf);
                    if (resp == null && !it.UseCookies && (wf.Kind == "signin" || wf.Kind == "noaccess") && o.Cookies != "")
                    { it.UseCookies = true; cc = DriveCookies(o); wf = new WebFile(); resp = Web.OpenDrive(it.DriveId, cc, wf); }
                    if (resp == null) { error = DriveStatus(wf, o) + " - " + wf.Error; errKind = wf.Kind == "signin" ? "drive-signin" : "other"; }
                    else
                    {
                        string path = Path.Combine(outDir, wf.Name);
                        if (File.Exists(path) && new FileInfo(path).Length == wf.Size && o.Video)
                        { try { wf.Req.Abort(); resp.Close(); } catch { } saved = path; }
                        else
                        {
                            if (File.Exists(path)) path = Unique(path);
                            long total = resp.ContentLength, done = 0; var sw = Stopwatch.StartNew(); long lastTick = 0;
                            string part = path + ".part";
                            try
                            {
                                using (resp) using (var s = resp.GetResponseStream()) using (var fs = new FileStream(part, FileMode.Create, FileAccess.Write))
                                {
                                    var buf = new byte[1 << 20]; int n;
                                    while ((n = s.Read(buf, 0, buf.Length)) > 0)
                                    {
                                        if (driveCancel) { wf.Req.Abort(); throw new OperationCanceledException(); }
                                        fs.Write(buf, 0, n); done += n;
                                        if (sw.ElapsedMilliseconds - lastTick > 250)
                                        {
                                            lastTick = sw.ElapsedMilliseconds;
                                            long d = done; double secs = sw.Elapsed.TotalSeconds;
                                            ui(() => { DriveProgress(it, d, total, secs); });
                                        }
                                    }
                                }
                                if (total > 0 && done != total) throw new IOException("Download stopped early (" + Fmtx.Bytes(done) + " of " + Fmtx.Bytes(total) + ")");
                                File.Move(part, path); saved = path;
                            }
                            catch { try { File.Delete(part); } catch { } throw; }
                        }
                    }
                }
                catch (OperationCanceledException) { error = "cancelled"; }
                catch (Exception ex) { error = ex.Message; }
                try
                {
                    ui(() =>
                    {
                        if (saved != null) it.DonePath = saved;
                        if (error == null && !o.Video) ConvertAudio(it, saved, o);
                        else DriveFinished(it, error == null, error, errKind);
                    });
                }
                catch { }
            });
            th.IsBackground = true; th.Start();
        }

        static string Unique(string path)
        {
            string dirn = Path.GetDirectoryName(path), name = Path.GetFileNameWithoutExtension(path), ext = Path.GetExtension(path);
            for (int i = 2; ; i++) { string p = Path.Combine(dirn, name + " (" + i + ")" + ext); if (!File.Exists(p)) return p; }
        }

        void DriveProgress(Item it, long done, long total, double secs)
        {
            double speed = secs > 0 ? done / secs : 0;
            string pct = total > 0 ? ((int)(done * 100 / total)) + "%" : Fmtx.Bytes(done);
            SetItemStatus(it, "Downloading " + pct, "run");
            if (total > 0) Bar((dlIndex + (double)done / total) / queue.Count);
            string left = (total > 0 && speed > 0) ? "  \u00B7  " + Fmtx.Dur((total - done) / speed) + " left" : "";
            Say("Downloading " + (dlIndex + 1) + " of " + queue.Count + ": " + it.Title + "  \u00B7  " + Fmtx.Bytes(speed) + "/s" + left, "");
        }

        void ConvertAudio(Item it, string src, Opts o)
        {
            string ext; var a = new List<string> { "-hide_banner", "-nostdin", "-y", "-i", src, "-vn", "-map_metadata", "0" };
            string br = o.ABr == "0" ? null : o.ABr.TrimEnd('K') + "k";
            switch (o.AFmt)
            {
                case "mp3": ext = ".mp3"; a.AddRange(br == null ? new[] { "-c:a", "libmp3lame", "-q:a", "0" } : new[] { "-c:a", "libmp3lame", "-b:a", br }); break;
                case "m4a": ext = ".m4a"; a.AddRange(new[] { "-c:a", "aac", "-b:a", br ?? "256k" }); break;
                case "opus": ext = ".opus"; a.AddRange(new[] { "-c:a", "libopus", "-b:a", br ?? "160k" }); break;
                case "flac": ext = ".flac"; a.AddRange(new[] { "-c:a", "flac" }); break;
                case "wav": ext = ".wav"; a.AddRange(new[] { "-c:a", "pcm_s16le" }); break;
                default: ext = ".mka"; a.AddRange(new[] { "-c:a", "copy" }); break;
            }
            string dst = Path.ChangeExtension(src, ext); if (File.Exists(dst)) dst = Unique(dst);
            a.AddRange(new[] { "-metadata", "title=" + it.Title, dst });
            SetItemStatus(it, "Converting to " + (o.AFmt == "best" ? "audio" : o.AFmt.ToUpperInvariant()) + "...", "run");
            L("> ffmpeg " + string.Join(" ", a.ConvertAll(Runner.Quote).ToArray()));
            double dur = 0;
            dlRunner = new Runner(ui);
            dlRunner.Line += line =>
            {
                var m = Regex.Match(line, @"Duration:\s*(\d+):(\d+):(\d+\.?\d*)");
                if (m.Success && dur == 0) dur = int.Parse(m.Groups[1].Value) * 3600 + int.Parse(m.Groups[2].Value) * 60 + double.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
                var t = Regex.Match(line, @"time=(\d+):(\d+):(\d+\.?\d*)");
                if (t.Success && dur > 0)
                {
                    double cur = int.Parse(t.Groups[1].Value) * 3600 + int.Parse(t.Groups[2].Value) * 60 + double.Parse(t.Groups[3].Value, CultureInfo.InvariantCulture);
                    SetItemStatus(it, "Converting " + Math.Min(100, (int)(cur * 100 / dur)) + "%", "run");
                }
                else if (line.Contains("Error") || line.Contains("Invalid")) L(line);
            };
            dlRunner.Exited += code =>
            {
                bool killed = dlRunner != null && dlRunner.Killed; dlRunner = null;
                if (code == 0 && !killed) { try { File.Delete(src); } catch { } it.DonePath = dst; DriveFinished(it, true, null, ""); }
                else { try { File.Delete(dst); } catch { } DriveFinished(it, false, killed ? "cancelled" : "ffmpeg could not extract the audio (exit " + code + ")", "other"); }
            };
            try { dlRunner.Start(Ffmpeg, a, PathEnv); }
            catch (Exception ex) { dlRunner = null; DriveFinished(it, false, "Couldn't start ffmpeg: " + ex.Message, "other"); }
        }

        void DriveFinished(Item it, bool ok, string error, string errKind)
        {
            driveRunning = false;
            if (error == "cancelled" || cancelAll) { SetItemStatus(it, "Cancelled", "bad", "retry"); FinishAll(); return; }
            if (ok) { it.Done = true; SetItemStatus(it, "\u2713 Done", "ok", it.DonePath != null ? "show" : ""); }
            else
            {
                it.Error = errKind; L("Drive download failed: " + error);
                string shortErr = error ?? "";
                int dash = shortErr.IndexOf(" - "); if (dash > 0) shortErr = shortErr.Substring(0, dash);
                SetItemStatus(it, "Failed: " + (shortErr.Length > 26 ? shortErr.Substring(0, 24) + "..." : shortErr), "bad", errKind == "drive-signin" && Options().Cookies == "" ? "firefox" : "retry");
                it.Tip = error;
            }
            dlIndex++; NextDownload();
        }

    }
}
