// The download engine: turns pasted links into checked items, downloads them with yt-dlp (+ aria2, ffmpeg), cuts clips,
// keeps the download history. It has no window code; the window listens to the events and calls the public methods.
// Everything runs on the window's thread (callbacks from worker threads are posted back through `ui`).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Dawnloader.Core
{
    public partial class Engine
    {
        // ---------------- wiring
        readonly Action<Action> ui;
        public Func<Opts> Options = () => new Opts();
        public Func<string> OutDirSource = () => Platform.DefaultDownloads;
        volatile string outDirSnap;   // the save folder, read once on the window's thread while the chapter files are tidied in the background
        public string OutDir { get { return outDirSnap ?? (OutDirSource() ?? "").Trim().TrimEnd('\\', '/'); } }

        public event Action<Item> Changed;                 // a row's text, status or picture changed
        public event Action ListChanged;                   // rows were added or removed
        public event Action<string> Log;
        public event Action<string, string> Status;        // text, kind: "ok" | "warn" | "bad" | ""
        public event Action<double> Progress;              // whole run, 0..1
        public event Action<bool> BusyChanged;
        public event Action<string> NeedTools;             // yt-dlp/ffmpeg missing when a download was asked for

        public Engine(Action<Action> ui) { this.ui = ui; }

        void L(string s) { if (Log != null) Log(s); }
        void LB(string s) { ui(() => L(s)); }   // from a background thread
        void Say(string s, string kind) { if (Status != null) Status(s, kind); }
        void Bar(double v) { if (Progress != null) Progress(Math.Max(0, Math.Min(1, v))); }
        void Touch(Item it) { if (Changed != null) Changed(it); }
        void SetItemStatus(Item it, string text, string kind, string action = "")
        {
            if (it.Status == text && it.StatusKind == kind && it.Action == (action ?? "")) return;
            it.Status = text; it.StatusKind = kind; it.Action = action ?? ""; Touch(it);
        }

        // ---------------- helper tools
        public string YtDlp, Ffmpeg, Deno, Aria2, PathEnv;
        public string YtDlpVersion = "";
        public void FindTools(string appDir)
        {
            var dirs = Platform.ToolSearchPath(appDir);
            YtDlp = Platform.FindTool("yt-dlp", dirs); Ffmpeg = Platform.FindTool("ffmpeg", dirs);
            Deno = Platform.FindTool("deno", dirs); Aria2 = Platform.FindTool("aria2c", dirs);
            // yt-dlp looks for deno and aria2c on PATH, so their folders go first
            if (Aria2 != null) dirs.Insert(0, Path.GetDirectoryName(Aria2));
            if (Deno != null) dirs.Insert(0, Path.GetDirectoryName(Deno));
            PathEnv = string.Join(Path.PathSeparator.ToString(), dirs);
        }

        // yt-dlp version; done(age in days, or -1 if unknown) runs on the window thread
        public void CheckVersion(Action<int> done)
        {
            if (YtDlp == null) { done(-1); return; }
            L("yt-dlp : " + YtDlp); L("ffmpeg : " + (Ffmpeg ?? "NOT FOUND")); L("deno   : " + (Deno ?? "not found")); L("aria2c : " + (Aria2 ?? "not found"));
            var r = new Runner(ui); var outp = new StringBuilder();
            r.Line += s => outp.AppendLine(s);
            r.Exited += code =>
            {
                int age = -1;
                Match m = Regex.Match(outp.ToString(), @"^\s*(\d{4})\.(\d{2})\.(\d{2})\S*", RegexOptions.Multiline);
                if (m.Success)
                {
                    YtDlpVersion = m.Value.Trim();
                    try { age = (int)(DateTime.Now - new DateTime(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value))).TotalDays; } catch { }
                    L("yt-dlp version " + YtDlpVersion + " (" + age + " days old)");
                    if (age > 30) YtDlpVersion += " (old)";
                }
                done(age);
            };
            try { r.Start(YtDlp, new List<string> { "--version" }, PathEnv); } catch { done(-1); }
        }

        // the options changed: sign-in changes re-check links that failed or used the old sign-in; then sizes are recomputed
        string lastCookies;
        public void OptionsChanged()
        {
            string ck = Options().Cookies ?? "";
            if (lastCookies != null && ck != lastCookies)
            {
                exportedCookies = null;
                foreach (var it in Items)
                    if ((it.State == 3 && it.Error != "adult") || it.UseCookies)
                    { it.State = 0; it.UseCookies = false; it.Formats = null; it.Est = -1; it.Error = null; SetItemStatus(it, "Checking...", ""); }
            }
            lastCookies = ck;
            RecomputeAll(); FetchNext();
        }

        // the window is closing: stop everything this engine started
        public void Shutdown()
        {
            if (Busy) Cancel();
            cancelAll = true; driveCancel = true;
            if (cutProc != null) Platform.KillTree(cutProc);
            if (dlRunner != null) dlRunner.Kill();
            if (fetchRunner != null) fetchRunner.Kill();
        }

        // ---------------- links -> items
        public List<Item> Items = new List<Item>();
        public bool Busy { get; private set; }
        Runner fetchRunner, dlRunner; Item fetching; int fetchStage; readonly StringBuilder fetchOut = new StringBuilder();

        public static List<string> UrlsIn(string text)
        {
            var list = new List<string>();
            foreach (var part in (text ?? "").Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!Regex.IsMatch(part, "^https?://", RegexOptions.IgnoreCase)) continue;
                string u = CleanUrl(part);
                if (!list.Contains(u)) list.Add(u);
            }
            return list;
        }

        // makes the list match the links (keeps rows already checked). While downloading the list can only grow.
        public int SetLinks(IEnumerable<string> urls)
        {
            var keep = new List<Item>(); int added = 0;
            if (Busy) keep.AddRange(Items);
            foreach (var u in urls)
            {
                Item found = null;
                foreach (var it in Items) if (it.Url == u) { found = it; break; }
                if (Busy && found != null) continue;
                if (found == null)
                {
                    found = new Item(); found.Url = u; found.Title = u; found.TitleText = u; found.IsPlaylist = IsPurePlaylist(u);
                    found.Kind = KindOf(u);
                    if (found.Kind == "drive") { found.DriveId = Web.DriveId(u); found.IsPlaylist = false; found.Title = found.TitleText = "Google Drive file"; }
                    found.Status = "Checking..."; added++;
                    if (Adult.Url(u)) { found.State = 3; found.Error = "adult"; found.TitleText = Web.HostOf(u); found.Status = Adult.Short; found.StatusKind = "bad"; found.Tip = Adult.Why; }
                }
                keep.Add(found);
            }
            foreach (var it in Items) if (!keep.Contains(it) && it == fetching && fetchRunner != null) fetchRunner.Kill();
            Items = keep;
            if (Busy && added > 0) Say("Added " + (added == 1 ? "1 link" : added + " links") + " - press Download when the current ones finish.", "ok");
            if (ListChanged != null) ListChanged();
            FetchNext();
            return added;
        }

        public void Remove(Item it)
        {
            if (Busy && InRun(it)) return;
            var l = new List<string>(); foreach (var x in Items) if (x != it) l.Add(x.Url);
            SetLinks(l);
        }

        public void SetPlaylist(Item it, bool whole)
        {
            it.PlForce = whole; it.IsPlaylist = IsPurePlaylist(it.Url) || (whole && InPlaylist(it));
            it.State = 0; it.Formats = null; it.Est = -1; it.Count = 0; it.PlDuration = 0;
            it.TitleText = it.Title; it.LenText = ""; it.SizeText = "";
            SetItemStatus(it, "Checking...", ""); FetchNext();
        }

        // a single video that has been checked can be trimmed
        // keep only some chapters of a video (null, or all of them, = every chapter). A part-clip and a chapter choice are exclusive: the last one set wins.
        public void SetChapters(Item it, ICollection<int> keep)
        {
            if (keep == null || keep.Count == 0 || keep.Count >= it.Chapters) it.ChapterSel = null;
            else { it.ChapterSel = new HashSet<int>(keep.Where(n => n >= 1 && n <= it.Chapters)); if (it.ChapterSel.Count == 0) it.ChapterSel = null; }
            if (it.ChapterSel != null) { it.ClipStart = it.ClipEnd = -1; it.Archived = false; }
            Recompute(it);
        }
        public static bool Chaptered(Item it) { return it != null && !it.IsPlaylist && it.Kind != "drive" && it.State == 2 && it.Chapters > 1; }
        public static bool Clippable(Item it) { return it != null && !it.IsPlaylist && it.Kind != "drive" && it.State == 2; }

        void ResetItem(Item it)
        {
            it.State = 0; it.Formats = null; it.Est = -1; it.Error = null; it.Probed = false; it.ProbeSize = -1; it.Archived = false; it.Done = false;
            it.LenText = ""; it.SizeText = "";
            SetItemStatus(it, "Checking...", "");
        }

        // the "Retry" button on a row: check a failed link again, or download this one again
        public void Retry(Item it)
        {
            if (Busy) return;
            if (it.State == 3) { ResetItem(it); FetchNext(); }
            else StartDownloads(new List<Item> { it });
        }

        // after yt-dlp was updated: rows whose fix-it button said "Update yt-dlp" are checked again
        public void AfterYtDlpUpdate()
        {
            foreach (var it in Items) if (it.Action == "update") { if (it.State == 3) ResetItem(it); else { it.Action = ""; Recompute(it); } }
            FetchNext();
        }

        // tools were installed: links that failed for lack of them are checked again
        public void AfterToolsInstalled()
        {
            foreach (var it in Items) if (it.State == 3 && it.Error != "adult") ResetItem(it);
            FetchNext();
        }

        // "Download again": ignore the download history for this link
        public void DownloadAgain(Item it)
        {
            it.ForceAgain = true; it.Archived = false; it.Done = false; Recompute(it);
            Say("This one will be downloaded again.", "");
        }

        // ---------------- checking links (one at a time, in the background)
        void FetchNext()
        {
            if (fetchRunner != null || driveFetching) return;
            Item next = null;
            foreach (var it in Items) if (it.State == 0 && (YtDlp != null || it.Kind == "drive")) { next = it; break; }
            if (next == null) return;
            fetching = next; next.State = 1; SetItemStatus(next, "Checking...", "");
            if (next.Kind == "drive") { FetchDrive(next); return; }
            fetchStage = next.IsPlaylist ? 1 : 2;
            RunFetch(next, next.Url);
        }

        void RunFetch(Item it, string url)
        {
            var o = Options();
            var a = new List<string> { "--no-warnings", "--ignore-config", "--encoding", "utf-8" };
            if (it.UseCookies) CookieArgs(o, a);
            if (fetchStage == 1) { a.Add("--yes-playlist"); a.Add("--flat-playlist"); a.Add("-J"); }
            else
            {
                a.Add("--no-playlist");
                a.Add("--print"); a.Add("%(.{id,title,channel,uploader,duration,extractor_key,playlist_count,thumbnail,webpage_url_domain,age_limit,chapters})j");
                a.Add("--print"); a.Add("%(formats.:.{format_id,ext,vcodec,acodec,width,height,tbr,abr,filesize,filesize_approx,protocol,url})j");
            }
            a.Add("--"); a.Add(url);
            fetchOut.Length = 0;
            fetchRunner = new Runner(ui);
            fetchRunner.Line += s => fetchOut.AppendLine(s);
            fetchRunner.Exited += code => FetchDone(it, code);
            try { fetchRunner.Start(YtDlp, a, PathEnv); }
            catch (Exception ex) { fetchRunner = null; it.State = 3; SetItemStatus(it, "Can't run yt-dlp", "bad"); L("ERROR starting yt-dlp: " + ex.Message); }
        }

        void FetchDone(Item it, int code)
        {
            var r = fetchRunner; fetchRunner = null;
            string output = fetchOut.ToString();
            if (!Items.Contains(it) || (r != null && r.Killed)) { if (Items.Contains(it)) it.State = 0; FetchNext(); return; }
            try
            {
                if (fetchStage == 1)
                {
                    string json = FirstJsonLine(output, '{');
                    if (code != 0 || json == null) throw new Exception(ErrorText(output));
                    var d = (Dictionary<string, object>)Json.Parse(json);
                    if (Adult.Extractor(Str(d, "extractor_key", "")) || Adult.Host(Str(d, "webpage_url_domain", "")) || Adult.Url(Str(d, "webpage_url", ""))) throw new Exception(Adult.Why);
                    it.Title = Str(d, "title", it.Url); it.Channel = Str(d, "channel", Str(d, "uploader", ""));
                    var entries = d.ContainsKey("entries") ? d["entries"] as object[] : null;
                    it.Count = entries == null ? 0 : entries.Length;
                    double total = 0; int known = 0; string firstUrl = null;
                    it.PlKeys = new List<string>(); var arch = Archive(Options());
                    if (entries != null)
                        foreach (var eo in entries)
                        {
                            var e = eo as Dictionary<string, object>; if (e == null) continue;
                            string ek = (Str(e, "ie_key", "") ?? "").ToLowerInvariant(), eid = Str(e, "id", "");
                            if (ek != "" && eid != "") it.PlKeys.Add(ek + " " + eid);
                            double du = Num(e, "duration"); if (du > 0) { total += du; known++; }
                            if (firstUrl == null) { firstUrl = Str(e, "url", null); if (firstUrl == null && Str(e, "id", null) != null) firstUrl = "https://www.youtube.com/watch?v=" + Str(e, "id", ""); }
                        }
                    it.PlDuration = known > 0 ? total / known * it.Count : 0;
                    it.PlHave = 0; foreach (var k in it.PlKeys) if (arch.Contains(k)) it.PlHave++;
                    it.TitleText = it.Title + "  (playlist, " + it.Count + " videos)"; it.LenText = Fmtx.Dur(it.PlDuration); Touch(it);
                    L("Playlist \"" + it.Title + "\": " + it.Count + " videos");
                    if (firstUrl == null) throw new Exception("Playlist is empty or private.");
                    fetchStage = 3;  // sample the first video for bitrate
                    RunFetch(it, firstUrl);
                    return;
                }
                string meta = FirstJsonLine(output, '{'), fm = FirstJsonLine(output, '[');
                if (code != 0 || meta == null || fm == null) throw new Exception(ErrorText(output));
                var md = (Dictionary<string, object>)Json.Parse(meta);
                {
                    string xk = Str(md, "extractor_key", ""); double age = Num(md, "age_limit");
                    if (Adult.Extractor(xk) || Adult.Host(Str(md, "webpage_url_domain", "")) || (age >= 18 && (xk == "Generic" || xk == ""))) throw new Exception(Adult.Why);
                }
                var arr = (object[])Json.Parse(fm);
                var list = new List<Fmt>();
                foreach (var fo in arr)
                {
                    var f = fo as Dictionary<string, object>; if (f == null) continue;
                    var x = new Fmt();
                    x.Id = Str(f, "format_id", ""); x.Ext = Str(f, "ext", ""); x.V = Str(f, "vcodec", "none") ?? "none"; x.A = Str(f, "acodec", "none") ?? "none";
                    x.Proto = Str(f, "protocol", ""); x.Url = Str(f, "url", ""); x.H = (int)Num(f, "height"); int w = (int)Num(f, "width"); if (w > 0 && x.H > 0) x.H = Math.Min(w, x.H); x.Tbr = Num(f, "tbr"); x.Abr = Num(f, "abr");
                    x.Size = Num(f, "filesize"); if (x.Size <= 0) x.Size = Num(f, "filesize_approx");
                    list.Add(x);
                }
                it.Formats = list; it.Duration = Num(md, "duration"); {
                    var ch = md.ContainsKey("chapters") ? md["chapters"] as object[] : null; it.Chapters = ch == null ? 0 : ch.Length;
                    var cl = new List<Chap>();
                    if (ch != null) foreach (var co in ch) { var cd = co as Dictionary<string, object>; cl.Add(new Chap { Title = cd == null ? "" : Str(cd, "title", ""), Start = cd == null ? 0 : Num(cd, "start_time"), End = cd == null ? 0 : Num(cd, "end_time") }); }
                    it.ChapterList = cl;
                    if (it.ChapterSel != null && it.ChapterSel.Count > 0 && it.ChapterSel.Any(n => n < 1 || n > cl.Count)) it.ChapterSel = null;
                }
                if (fetchStage == 2)
                {
                    it.Id = Str(md, "id", ""); it.Title = Str(md, "title", it.Url); it.Channel = Str(md, "channel", Str(md, "uploader", ""));
                    it.TitleText = it.Title; it.LenText = Fmtx.Dur(it.Duration);
                    it.Extractor = Str(md, "extractor_key", "");
                    if (it.Extractor.StartsWith("Youtube") && it.Id != "") LoadThumb(it, "https://i.ytimg.com/vi/" + it.Id + "/mqdefault.jpg");
                    else { string tu = Str(md, "thumbnail", ""); if (tu.StartsWith("http")) LoadThumb(it, tu); }
                    string dom = Str(md, "webpage_url_domain", "");
                    it.ArchiveKey = it.Extractor != "" && it.Id != "" ? it.Extractor.ToLowerInvariant() + " " + it.Id : "";
                    it.Archived = !it.ForceAgain && it.ArchiveKey != "" && Archive(Options()).Contains(it.ArchiveKey);
                    if (it.Archived && it.DonePath == null) { string hp = HistoryPath(it.ArchiveKey); if (hp != null) it.DonePath = hp; }
                    if (it.Extractor != "" && it.Extractor != "Generic") it.Site = SiteName(it.Extractor, dom);
                }
                else
                {
                    string id = Str(md, "id", "");
                    if (id != "" && Str(md, "extractor_key", "").StartsWith("Youtube")) LoadThumb(it, "https://i.ytimg.com/vi/" + id + "/mqdefault.jpg");
                    if (it.PlDuration <= 0) it.PlDuration = it.Duration * it.Count;
                    it.LenText = Fmtx.Dur(it.PlDuration);
                }
                int maxH = 0; foreach (var f in list) if (f.IsVideoOnly || f.IsMuxed) maxH = Math.Max(maxH, f.H);
                it.Tip = it.Title + (it.Channel != "" ? "\n" + it.Channel : "") + (it.Site != "" ? "\n" + it.Site : "") + (maxH > 0 ? "\nBest available: " + maxH + "p" : "");
                it.State = 2;
                Recompute(it);
            }
            catch (Exception ex)
            {
                if (ex.Message == Adult.Why)
                {
                    it.State = 3; it.Error = "adult"; it.Formats = null; it.Tip = Adult.Why; it.LenText = ""; it.SizeText = "";
                    SetItemStatus(it, Adult.Short, "bad", ""); Touch(it);
                    L("Blocked (adult site): " + it.Url);
                    FetchNext(); return;
                }
                if (NeedsSignIn(ex.Message, it) && !it.UseCookies && Options().Cookies != "")
                {
                    it.UseCookies = true; it.State = 0;
                    L("Needs sign-in, retrying with " + Options().Cookies + ": " + it.Url);
                    FetchNext(); return;
                }
                it.State = 3; it.Error = ex.Message;
                string st = Friendly(ex.Message, 30), act = ActionFor(ex.Message, it);
                if (IsDrm(ex.Message, it.Url)) { st = "Copy-protected (DRM)"; act = ""; }
                else if (NeedsSignIn(ex.Message, it)) st = Options().Cookies == "" ? "Needs sign-in" : "No access with this sign-in";
                it.Tip = IsDrm(ex.Message, it.Url) ? "This service uses copy protection (DRM), so Dawnloader can't download it.\n\n" + ex.Message : ex.Message;
                SetItemStatus(it, st, "bad", act); Touch(it);
                L("Could not read " + it.Url + ": " + ex.Message);
            }
            FetchNext();
        }

        static readonly HttpClient http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        void LoadThumb(Item it, string url)
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try { var b = http.GetByteArrayAsync(url).Result; ui(() => { it.Thumb = b; Touch(it); }); } catch { }
            });
        }

        void ProbeDirect(Item it)
        {
            it.Probed = true;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                long size = Web.DirectSize(it.Url);
                if (size <= 0 && it.Formats != null && it.Formats.Count > 0)
                {
                    var last = it.Formats[it.Formats.Count - 1];
                    if (last.Proto.StartsWith("http") && last.Url.StartsWith("http")) size = Web.DirectSize(last.Url);
                }
                ui(() => { if (size > 0) { it.ProbeSize = size; Recompute(it); } });
            });
        }

        // ---------------- size estimate + "Ready" text
        public void RecomputeAll() { foreach (var it in Items) Recompute(it); }
        public void Recompute(Item it)
        {
            if (it.State != 2) return;
            string desc; var o = Options();
            it.Est = Est.ForItem(it, o, out desc);
            if (it.Est < 0 && it.ProbeSize > 0) { it.Est = it.ProbeSize; if (desc == "") desc = "Ready"; }
            bool exact = it.Est >= 0 && it.Est == it.ProbeSize && o.Video;
            string extra = "";
            if (it.HasClip && !it.IsPlaylist)
            {
                double len = (it.Duration > 0 ? Math.Min(it.ClipEnd, it.Duration) : it.ClipEnd) - it.ClipStart;
                if (it.Est > 0 && it.Duration > 0) it.Est = it.Est * Math.Max(0.01, len / it.Duration) + 200000;
                exact = false;
                it.LenText = Fmtx.Dur(len) + " clip";
                extra += " · clip " + Clock(it.ClipStart) + "-" + Clock(it.ClipEnd);
            }
            else if (!it.IsPlaylist) it.LenText = Fmtx.Dur(it.Duration);
            if (it.ChapterSel != null && !it.IsPlaylist) { double kept = 0; for (int ci = 0; ci < it.ChapterList.Count; ci++) if (it.ChapterSel.Contains(ci + 1)) kept += Math.Max(0, it.ChapterList[ci].End - it.ChapterList[ci].Start); if (kept > 0) { it.LenText = Fmtx.Dur(kept); if (it.Est > 0 && it.Duration > 0) { it.Est = it.Est * Math.Min(1, kept / it.Duration); exact = false; } } }
            if (it.ChapterSel != null && !it.IsPlaylist) extra += " · keeping " + it.ChapterSel.Count + " of " + it.Chapters + " chapters";
            else if (o.SplitChapters && !it.IsPlaylist && !it.HasClip) extra += it.Chapters > 0 ? " · " + it.Chapters + " chapters" : " · no chapters, one file";
            if (it.IsPlaylist && it.Count > 0 && it.PlHave > 0 && !it.ForceAgain)
            {
                int fresh = Math.Max(0, it.Count - it.PlHave);
                if (it.Est > 0) it.Est = it.Est * fresh / it.Count;
                extra += fresh == 0 ? "" : " · " + fresh + " new";
            }
            it.SizeText = it.Est < 0 ? "?" : (exact ? "" : o.Video ? "≈ " : "≤ ") + Fmtx.Bytes(it.Est);
            if (!InRun(it) && !it.Done)
            {
                bool allHave = it.IsPlaylist && it.Count > 0 && it.PlHave >= it.Count && !it.ForceAgain;
                if (it.Archived && !it.Partial) { it.SizeText = "0 B"; SetItemStatus(it, "Already downloaded", "", it.DonePath != null && File.Exists(it.DonePath) ? "show" : "again"); }
                else if (allHave) { it.SizeText = "0 B"; SetItemStatus(it, "All " + it.Count + " already downloaded", "", "again"); }
                else SetItemStatus(it, (desc == "" ? "Ready" : desc) + extra + (it.UseCookies ? " · signed in" : "") +
                    (InPlaylist(it) && !it.IsPlaylist ? " · in a playlist" : ""), "", it.DonePath != null && File.Exists(it.DonePath) ? "show" : "");
            }
            Touch(it);
            if (it.Est < 0 && it.Kind == "other" && !it.Probed && !it.IsPlaylist) ProbeDirect(it);
        }

        // "3 links · ≈ 1.2 GB · 40 GB free"; low = not enough space
        public string Summary(out bool low)
        {
            low = false;
            if (Items.Count == 0) return "";
            double total = 0; int checking = 0;
            foreach (var it in Items) { if (it.State < 2) checking++; else if (it.Est >= 0 && !(it.Archived && !it.Partial)) total += it.Est; }
            var sb = new StringBuilder(Items.Count == 1 ? "1 link" : Items.Count + " links");
            if (total > 0) sb.Append("  ·  ≈ " + Fmtx.Bytes(total));
            if (checking > 0) sb.Append("  ·  checking " + checking + "...");
            try
            {
                var di = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(OutDir)));
                sb.Append("  ·  " + Fmtx.Bytes(di.AvailableFreeSpace) + " free");
                if (total > di.AvailableFreeSpace * 0.95) { low = true; sb.Append(" - not enough space!"); }
            }
            catch { }
            return sb.ToString();
        }

        // ---------------- downloading
        List<Item> queue; int dlIndex, attempt, plIdx, plCount, plSkipped;
        bool cancelAll, saw403, sawBot, ariaRun; string lastErr, lastDest; int lastRowTick;
        readonly List<string> chapterFiles = new List<string>(); readonly List<int> chapterNos = new List<int>(); readonly HashSet<string> splitFulls = new HashSet<string>();   // chapter files made for this link, and the whole files they replace

        public bool InRun(Item it) { return Busy && (queue == null || queue.Contains(it)); }

        public event Action<int, int, int, bool> Finished;   // ok, failed, left waiting, cancelled
        public event Action PauseChanged;

        // ---------------- pause, stop one link, retry the failed ones
        public bool Paused { get; private set; }
        bool pauseReq, stopCur; string curEA; readonly HashSet<Item> stopped = new HashSet<Item>();
        Item Current { get { return Busy && queue != null && dlIndex < queue.Count ? queue[dlIndex] : null; } }
        void SetPaused(bool b) { Paused = b; if (PauseChanged != null) PauseChanged(); }

        // the running download can be paused while it is downloading (not while a clip is being cut, and not Google Drive files)
        public bool CanPause { get { var c = Current; return c != null && !Paused && dlRunner != null && !cutting && c.Kind != "drive"; } }
        public void Pause()
        {
            if (!CanPause) return;
            pauseReq = true; dlRunner.Kill();
        }
        // carries on from where it stopped: yt-dlp keeps the part already downloaded
        public void Resume()
        {
            var c = Current; if (!Paused || c == null) return;
            SetPaused(false); StartItem(c, curEA);
        }

        public bool CanStop(Item it)
        {
            if (!Busy || queue == null || it == null || stopped.Contains(it)) return false;
            int i = queue.IndexOf(it);
            if (i < dlIndex) return false;
            if (i > dlIndex) return true;
            return (dlRunner != null || Paused) && !cutting && it.Kind != "drive";
        }
        // stop just this link: the others carry on
        public void StopItem(Item it)
        {
            if (!CanStop(it)) return;
            if (queue.IndexOf(it) > dlIndex) { stopped.Add(it); SetItemStatus(it, "Cancelled", "bad", "retry"); Touch(it); return; }
            if (Paused) { SetPaused(false); if (it.ChapterSel != null) CleanChapTmp(it); SetItemStatus(it, "Cancelled", "bad", "retry"); dlIndex++; NextDownload(); return; }
            stopCur = true; dlRunner.Kill();
        }

        // links whose download failed or was cancelled (and links that could not be checked)
        public List<Item> FailedItems()
        {
            var l = new List<Item>();
            foreach (var it in Items)
            {
                if (it.Done || it.Error == "adult") continue;
                string st = it.Status ?? "";
                if (it.State == 3 || (it.State == 2 && (st.StartsWith("Failed") || st.StartsWith("Cancelled")))) l.Add(it);
            }
            return l;
        }
        public void RetryFailed()
        {
            if (Busy) return;
            var dl = new List<Item>(); bool check = false;
            foreach (var it in FailedItems()) { if (it.State == 3) { ResetItem(it); check = true; } else dl.Add(it); }
            if (dl.Count > 0) StartDownloads(dl); else if (check) FetchNext();
        }
        void SetBusy(bool b) { Busy = b; if (BusyChanged != null) BusyChanged(b); }

        public void StartDownloads(List<Item> only = null)
        {
            bool needYt = false; foreach (var it in only ?? Items) if (it.Kind != "drive") needYt = true;
            if (needYt && (YtDlp == null || Ffmpeg == null)) { if (NeedTools != null) NeedTools("Downloading needs a few free helper tools that aren't installed yet."); return; }
            if (Items.Count == 0) { Say("Paste a link first.", "warn"); return; }
            try { Directory.CreateDirectory(OutDir); }
            catch (Exception ex) { Say("Can't use that folder: " + ex.Message, "bad"); return; }
            queue = new List<Item>();
            foreach (var it in only ?? Items)
            {
                if (it.State == 3 && it.Error == "adult") continue;
                if (it.State == 3) { string was = Regex.Replace(it.Status ?? "", "^Skipped: ", ""); SetItemStatus(it, "Skipped: " + (was != "" ? was : Friendly(it.Error ?? "", 22)), "bad", it.Action); continue; }
                if (it.State < 2) { SetItemStatus(it, "Skipped: still checking", "bad"); continue; }
                if (only == null && it.Archived && !it.Partial) { SetItemStatus(it, "Skipped - already downloaded", "", it.DonePath != null ? "show" : "again"); continue; }
                if (only == null && it.IsPlaylist && it.Count > 0 && it.PlHave >= it.Count && !it.ForceAgain) { SetItemStatus(it, "Skipped - all already downloaded", "", "again"); continue; }
                it.Done = false; it.NoSubs = false; it.NoAria = false; SetItemStatus(it, "Waiting", ""); queue.Add(it);
            }
            if (queue.Count == 0) { Say("Nothing new to download - see the Status column.", "warn"); return; }
            cancelAll = false; dlIndex = 0; Bar(0); stopped.Clear(); pauseReq = stopCur = false; if (Paused) SetPaused(false);
            if (fetchRunner != null) fetchRunner.Kill();
            SetBusy(true);
            L(""); L("=== Download started " + DateTime.Now.ToString("HH:mm:ss") + " ===");
            NextDownload();
        }

        void NextDownload()
        {
            while (dlIndex < queue.Count && stopped.Contains(queue[dlIndex])) dlIndex++;
            if (cancelAll || dlIndex >= queue.Count) { FinishAll(); return; }
            attempt = 0;
            StartItem(queue[dlIndex], null);
        }

        void StartItem(Item it, string extractorArgs)
        {
            if (Adult.Url(it.Url) || Adult.Extractor(it.Extractor))
            {
                it.State = 3; it.Error = "adult"; SetItemStatus(it, Adult.Short, "bad", ""); L("Blocked (adult site): " + it.Url);
                dlIndex++; NextDownload(); return;
            }
            if (it.Kind == "drive") { StartDrive(it); return; }
            curEA = extractorArgs;
            saw403 = false; sawBot = false; lastErr = null; plIdx = 0; plCount = 0; lastDest = null; plSkipped = 0; chapterFiles.Clear(); chapterNos.Clear(); splitFulls.Clear();
            prog.Reset(plCount > 0 ? -1 : it.Est, 1); destSeen = 0; splitTotal = 0; splitWatch = null;
            secRun = Sections(it); cutRun = CutPicks(it); secIdx = 0; secTotal = secRun ? it.ChapterSel.Count : 0; secLen = 0; chapTidyDone = false; placedSecs = new List<string>();
            splitExpected = !secRun && (it.ChapterSel != null || (Options().SplitChapters && it.Chapters > 1 && !it.HasClip));
            SetItemStatus(it, attempt > 0 ? "Retrying (" + attempt + "/" + Fallbacks.Length + ")..." : "Starting...", "run");
            var args = BuildArgs(it, Options(), extractorArgs);
            var sb = new StringBuilder(); foreach (var x in args) sb.Append(Runner.Quote(x)).Append(' ');
            L("> yt-dlp " + sb.ToString().Trim());
            dlRunner = new Runner(ui);
            dlRunner.Line += s => OnDlLine(it, s);
            dlRunner.Exited += code => OnDlExit(it, code);
            try { dlRunner.Start(YtDlp, args, PathEnv); }
            catch (Exception ex) { L("ERROR: " + ex.Message); OnDlExit(it, -1); }
        }

        static readonly string[] Fallbacks = { "youtube:player_client=web_safari,android_vr", "youtube:player_client=tv,mweb" };

        public List<string> BuildArgs(Item it, Opts o, string extractorArgs)
        {
            var a = new List<string> { "--newline", "--ignore-config", "--encoding", "utf-8", "-N", "8" };
            // aria2 splits each ordinary file into up to 16 parts fetched at once; streams made of many pieces stay with yt-dlp (-N 8)
            ariaRun = Aria2 != null && !it.NoAria;
            if (ariaRun) { a.Add("--downloader"); a.Add("http:aria2c"); a.Add("--downloader-args"); a.Add("aria2c:--summary-interval=1"); }
            if (Ffmpeg != null) { a.Add("--ffmpeg-location"); a.Add(Path.GetDirectoryName(Ffmpeg)); }
            string outDir = OutDir;
            string clipTag = it.HasClip && !it.IsPlaylist ? " [clip " + Stamp(it.ClipStart) + "-" + Stamp(it.ClipEnd) + "]" : "";
            // a clip: the whole video comes down at full speed into a temporary folder and is cut on this computer afterwards
            it.FastClip = clipTag != "";
            if (it.FastClip) it.TmpDir = Path.Combine(outDir, ".dawnloader-tmp-" + Regex.Replace(it.Id != "" ? it.Id : Math.Abs(it.Url.GetHashCode()).ToString(), @"[^\w-]", "_"));
            a.Add("-P"); a.Add(it.FastClip ? it.TmpDir : outDir);
            if (it.IsPlaylist) { a.Add("--yes-playlist"); a.Add("-o"); a.Add("%(playlist_title|Single videos).80B/%(playlist_index&{} - |)s%(title).90B [%(id)s].%(ext)s"); }
            else { a.Add("--no-playlist"); a.Add("-o"); a.Add(it.Kind == "youtube" ? "%(title).150B [%(id)s]" + clipTag + ".%(ext)s" : (it.Extractor == "" || it.Extractor == "Generic") ? "%(title).150B" + clipTag + ".%(ext)s" : "%(title).90B [%(id)s]" + clipTag + ".%(ext)s"); }
            if (clipTag == "" && !it.ForceAgain && it.ChapterSel == null) { a.Add("--download-archive"); a.Add(ArchiveFile(o)); }
            bool thumbOk = o.Thumb;
            if (o.Video)
            {
                string res = o.Height > 0 ? "res:" + o.Height : "res";
                string cont = o.Container;
                bool upTo1080 = o.Height > 0 && o.Height <= 1080;
                string sort = cont == "mp4" ? res + ",vcodec:h264,acodec:aac"
                            : cont == "webm" ? res + ",ext:webm:webm"
                            : upTo1080 ? res + ",vcodec:h264" : res;
                if (it.Kind != "youtube" && upTo1080 && cont != "webm")
                    sort = "vcodec:h264," + res + (cont == "mp4" ? ",acodec:aac" : "");
                a.AddRange(new[] { "-f", "bv*+ba/b", "-S", sort, "--merge-output-format", cont });
                if (cont == "webm") thumbOk = false;
                if (o.Subs && !it.NoSubs && clipTag != "") a.AddRange(new[] { "--write-subs", "--write-auto-subs", "--sub-langs", "en.*,en", "--convert-subs", "srt" });
                else if (o.Subs && !it.NoSubs) a.AddRange(new[] { "--write-subs", "--write-auto-subs", "--sub-langs", "en.*,en", "--embed-subs", "--compat-options", "no-keep-subs" });
            }
            else
            {
                string src = o.AFmt == "m4a" ? "ba[ext=m4a]/ba/b" : o.AFmt == "opus" ? "ba[acodec=opus]/ba/b" : "ba/b";
                a.AddRange(new[] { "-f", src, "-x" });
                if (o.AFmt != "best") { a.Add("--audio-format"); a.Add(o.AFmt); }
                if (o.AFmt == "mp3" || o.AFmt == "m4a" || o.AFmt == "opus") { a.Add("--audio-quality"); a.Add(o.ABr); }
                if (o.AFmt == "wav") thumbOk = false;
            }
            if (Sections(it))   // just the chosen chapters: each range comes down as its own file into a temporary folder, named by its start second, renamed when done
            {
                a.Add("-P"); a.Add(ChapTmp(it));
                int oi = a.LastIndexOf("-o"); a[oi + 1] = "%(title).90B/%(section_start)d.%(ext)s";
                for (int ci = 0; ci < it.ChapterList.Count; ci++)
                    if (it.ChapterSel.Contains(ci + 1)) { a.Add("--download-sections"); a.Add("*" + Num(it.ChapterList[ci].Start) + "-" + Num(it.ChapterList[ci].End)); }
            }
            else if (CutPicks(it)) { a.Add("-P"); a.Add(ChapTmp(it)); }   // the whole video lands in the temporary folder; PlaceCuts cuts the chosen chapters out of it
            else if ((o.SplitChapters || (it.ChapterSel != null && !it.IsPlaylist)) && clipTag == "")   // podcasts and long mixes, audio or video: one file per chapter, in a folder named after the video
            {
                if (it.ChapterSel != null && !it.IsPlaylist) { a.Add("-P"); a.Add("chapter:" + ChapTmp(it)); }   // the chapters not wanted are cut here too, then discarded
                a.Add("--split-chapters"); a.Add("-o");
                a.Add((it.IsPlaylist ? "chapter:%(playlist_title|Single videos).80B/" : "chapter:") + "%(title).90B/%(section_number)02d - %(section_title).80B.%(ext)s");
            }
            if (thumbOk && !Sections(it) && !CutPicks(it)) a.Add("--embed-thumbnail");   // no cover on a file that is only going to be cut up   // not for chapter ranges: the cover step (mutagen) stalled on a range file; those keep their title tags
            if (o.Thumb && !CutPicks(it)) a.Add("--embed-metadata");   // not on the whole video that is only going to be cut up (a full rewrite of a multi-GB file)
            if (it.UseCookies) CookieArgs(o, a);
            if (extractorArgs != null) { a.Add("--extractor-args"); a.Add(extractorArgs); }
            a.Add("--"); a.Add(it.Url);
            return a;
        }

        // progress lines arrive many times a second; the row is updated at most 4 times a second
        bool RowDue(bool force)
        {
            int now = Environment.TickCount;
            if (!force && unchecked(now - lastRowTick) < 250) return false;
            lastRowTick = now; return true;
        }

        readonly DlProgress prog = new DlProgress(); int destSeen, splitTotal; bool splitExpected; Stopwatch splitWatch;
        bool secRun, cutRun, chapTidyDone; int secIdx, secTotal; double secLen; Stopwatch secWatch; List<string> placedSecs = new List<string>();   // fetching only the chosen chapters: which one, of how many
        double DlShare { get { return splitExpected ? 0.85 : 1.0; } }   // when chapters are cut afterwards, the last part of the bar is for that

        void OnDlLine(Item it, string line)
        {
            if (secRun && SectionLine(it, line)) return;
            Match ar = Regex.Match(line, @"\[#\w+\s+([^/\s]+)/([^(\s]+)\((\d+)%\)\s+CN:(\d+)\s+DL:(\S+?)(?:\s+ETA:(\w+))?\]");
            if (ar.Success)
            {
                int pc = int.Parse(ar.Groups[3].Value); string eta = ar.Groups[6].Value, spd = ar.Groups[5].Value + "/s";
                prog.Sample(pc, Fmtx.ParseSize(ar.Groups[2].Value), Fmtx.ParseSize(ar.Groups[5].Value));
                if (prog.EtaSeconds >= 0) eta = Fmtx.Eta(prog.EtaSeconds); else if (eta != "") eta = Regex.Replace(eta, @"(\d)([hms])", "$1$2 ").Trim();
                int shown = (int)Math.Round(prog.Fraction * 100);
                string pl = plCount > 0 ? " (" + plIdx + "/" + plCount + ")" : "";
                if (RowDue(pc >= 100))
                    SetItemStatus(it, (it.FastClip ? "Full video " : "Downloading ") + shown + "%" + pl + (eta != "" ? "  ·  " + eta + " left" : ""), "run");
                double frac = plCount > 0 ? ((plIdx - 1) + prog.Fraction) / plCount : prog.Fraction;
                Bar((dlIndex + frac * DlShare) / queue.Count);
                Say("Downloading " + (dlIndex + 1) + " of " + queue.Count + "  ·  " + shown + "%" + (eta != "" ? "  ·  " + eta + " left" : "") + "  ·  " + spd + "  ·  " + ar.Groups[4].Value + " connections  ·  " + it.Title, "");
                return;
            }
            if (ariaRun && (line.Trim() == "" || Regex.IsMatch(line, @"^\s*(\*\*\* Download Progress Summary|={10,}|-{10,}|FILE: )"))) return;
            Match m = Regex.Match(line, @"^\[download\]\s+([\d.]+)%(.*)");
            if (m.Success)
            {
                double pct = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                Match sp = Regex.Match(m.Groups[2].Value, @"at\s+(\S+)\s+ETA\s+(\S+)");
                Match of = Regex.Match(m.Groups[2].Value, @"of\s+~?\s*(\S+)");
                prog.Sample(pct, of.Success ? Fmtx.ParseSize(of.Groups[1].Value) : 0, sp.Success ? Fmtx.ParseSize(sp.Groups[1].Value) : 0);
                string eta = prog.EtaSeconds >= 0 ? Fmtx.Eta(prog.EtaSeconds) : sp.Success && Regex.IsMatch(sp.Groups[2].Value, @"\d") ? sp.Groups[2].Value : "";
                string pl = plCount > 0 ? " (" + plIdx + "/" + plCount + ")" : "";
                string rowEta = eta != "" ? "  ·  " + eta + " left" : "";
                if (RowDue(pct >= 100)) SetItemStatus(it, (it.FastClip ? "Full video " : "Downloading ") + (int)Math.Round(prog.Fraction * 100) + "%" + pl + rowEta, "run");
                double frac = plCount > 0 ? ((plIdx - 1) + prog.Fraction) / plCount : prog.Fraction;
                Bar((dlIndex + frac * DlShare) / queue.Count);
                Say("Downloading " + (dlIndex + 1) + " of " + queue.Count + "  ·  " + (int)Math.Round(prog.Fraction * 100) + "%" + (eta != "" ? "  ·  " + eta + " left" : "") + (sp.Success ? "  ·  " + sp.Groups[1].Value : "") + "  ·  " + it.Title, "");
                return;
            }
            L(line);
            Match pm = Regex.Match(line, @"^\[download\] Downloading item (\d+) of (\d+)");
            if (pm.Success) { plIdx = int.Parse(pm.Groups[1].Value); plCount = int.Parse(pm.Groups[2].Value); prog.Reset(-1, 1); destSeen = 0; }
            var fm = Regex.Match(line, @"^\[info\] .+: Downloading \d+ format\(s\): (\S+)");
            if (fm.Success) prog.PartsTotal = Math.Max(1, fm.Groups[1].Value.Split('+').Length);
            var dm = Regex.Match(line, @"^\[(?:download|ExtractAudio|VideoConvertor|FixupM3u8)\] Destination: (.+)$");
            if (dm.Success)
            {
                lastDest = dm.Groups[1].Value.Trim();
                if (line.StartsWith("[download] ") && !Regex.IsMatch(lastDest, @"\.(vtt|srt|ass|lrc|ttml|srv\d|json3|webp|jpe?g|png)$", RegexOptions.IgnoreCase) && ++destSeen > 1) prog.NextPart();   // the next file of the same video
            }
            dm = Regex.Match(line, @"^\[Merger\] Merging formats into ""(.+)""$"); if (dm.Success) lastDest = dm.Groups[1].Value;
            dm = Regex.Match(line, @"^\[download\] (.+) has already been downloaded$"); if (dm.Success) lastDest = dm.Groups[1].Value;
            if (Regex.IsMatch(line, @"^\[download\] .+ has already been recorded in the archive")) plSkipped++;
            var cm = Regex.Match(line, @"^\[SplitChapters\] Chapter (\d+); Destination: (.+)$");
            if (cm.Success)
            {
                string cf = cm.Groups[2].Value.Trim(); chapterFiles.Add(Path.IsPathRooted(cf) ? cf : Path.Combine(OutDir, cf)); chapterNos.Add(int.Parse(cm.Groups[1].Value));
                if (lastDest != null) splitFulls.Add(Path.IsPathRooted(lastDest) ? lastDest : Path.Combine(OutDir, lastDest));
            }
            var sm = Regex.Match(line, @"^\[SplitChapters\] Splitting video by chapters; (\d+) chapters found");
            if (sm.Success) { splitTotal = int.Parse(sm.Groups[1].Value); splitWatch = Stopwatch.StartNew(); }
            if (cm.Success && splitTotal > 0)   // a chapter starts being cut: n - 1 are done
            {
                int n = int.Parse(cm.Groups[1].Value), cutDone = n - 1; string left = "";
                if (cutDone >= 3 && splitWatch != null) left = "  ·  " + Fmtx.Eta(splitWatch.Elapsed.TotalSeconds / cutDone * (splitTotal - cutDone)) + " left";
                SetItemStatus(it, "Splitting chapters " + n + " of " + splitTotal + left, "run");
                Bar((dlIndex + DlShare + (1 - DlShare) * cutDone / splitTotal) / queue.Count);
                Say("Downloading " + (dlIndex + 1) + " of " + queue.Count + "  ·  splitting chapters " + n + " of " + splitTotal + left + "  ·  " + it.Title, "");
            }
            else if (line.StartsWith("[SplitChapters]") && !cm.Success) SetItemStatus(it, "Splitting into chapters...", "run");
            if (line.StartsWith("[Merger]")) SetItemStatus(it, "Joining video + audio...", "run");
            else if (line.StartsWith("[ExtractAudio]")) SetItemStatus(it, "Converting to " + Options().AFmt.ToUpperInvariant() + "...", "run");
            else if (line.StartsWith("[EmbedThumbnail]") || line.StartsWith("[Metadata]")) SetItemStatus(it, "Adding cover + tags...", "run");
            if (line.Contains("HTTP Error 403")) saw403 = true;
            if (Regex.IsMatch(line, "confirm you.re not a bot", RegexOptions.IgnoreCase)) sawBot = true;
            if (line.StartsWith("ERROR:")) lastErr = line.Substring(6).Trim();
        }

        // progress while the chosen chapters come down one range at a time (ffmpeg reports how far into the range it is)
        bool SectionLine(Item it, string line)
        {
            var d = Regex.Match(line, @"^\[download\] Destination: (.+)$");
            if (d.Success)
            {
                secIdx++; if (secIdx == 1) secWatch = Stopwatch.StartNew();
                int n = 0; secLen = 0;
                for (int ci = 0; ci < it.ChapterList.Count; ci++) if (it.ChapterSel.Contains(ci + 1) && ++n == secIdx) secLen = it.ChapterList[ci].End - it.ChapterList[ci].Start;
                L(line); SecStatus(it, 0); return true;
            }
            var t = Regex.Match(line, @"^size=.*?time=(-?)(\d+):(\d+):([\d.]+)");
            if (t.Success)
            {
                double at = t.Groups[1].Value == "-" ? 0 : int.Parse(t.Groups[2].Value) * 3600 + int.Parse(t.Groups[3].Value) * 60 + double.Parse(t.Groups[4].Value, CultureInfo.InvariantCulture);
                if (RowDue(false)) SecStatus(it, secLen > 0 ? Math.Min(1, at / secLen) : 0);
                return true;
            }
            return Regex.IsMatch(line, @"^\s*$|^\s+(Metadata|Stream|Duration|handler_name|vendor_id|encoder|major_brand|minor_version|compatible_brands|creation_time|title|artist|date|Side data)|^(Input|Output) #|^Stream mapping|^Press \[q\]|^\[(tcp|https|tls|hls|mov,mp4|matroska|in#|out#|aost|vost)[^\]]*\]", RegexOptions.IgnoreCase);
        }
        void SecStatus(Item it, double within)
        {
            double frac = secTotal > 0 ? (Math.Max(0, secIdx - 1) + within) / secTotal : 0;
            string left = "";
            if (secWatch != null && frac > 0.05) { double el = secWatch.Elapsed.TotalSeconds; left = "  ·  " + Fmtx.Eta(el / frac * (1 - frac)) + " left"; }
            int pct = (int)Math.Round(frac * 100);
            SetItemStatus(it, (secTotal > 1 ? "Chapter " + Math.Max(1, secIdx) + "/" + secTotal + "  ·  " : "Downloading  ") + pct + "%" + left, "run");   // short: the Status column is narrow
            Bar((dlIndex + frac) / queue.Count);
            Say("Downloading " + (dlIndex + 1) + " of " + queue.Count + "  ·  " + pct + "%" + (secTotal > 1 ? "  ·  chapter " + Math.Max(1, secIdx) + " of " + secTotal : "") + left + "  ·  " + it.Title, "");
        }

        volatile bool cutting, cutCancel; volatile Process cutProc;

        void OnDlExit(Item it, int code)
        {
            bool killed = dlRunner != null && dlRunner.Killed; dlRunner = null;
            if (pauseReq && !cancelAll) { pauseReq = false; SetItemStatus(it, "Paused", "warn"); Say("Paused. Click Resume to carry on.", "warn"); SetPaused(true); return; }
            if (stopCur && !cancelAll) { stopCur = false; if (it.ChapterSel != null) CleanChapTmp(it); SetItemStatus(it, "Cancelled", "bad", "retry"); Touch(it); dlIndex++; NextDownload(); return; }
            pauseReq = stopCur = false;
            if (killed || cancelAll) { if (it.ChapterSel != null) CleanChapTmp(it); SetItemStatus(it, "Cancelled", "bad", "retry"); FinishAll(); return; }
            if (code == 0 && it.FastClip && lastDest != null && Ffmpeg != null)
            {
                string full = Path.IsPathRooted(lastDest) ? lastDest : Path.Combine(it.TmpDir, lastDest);
                var o = Options(); double cs = it.ClipStart, ce = it.Duration > 0 ? Math.Min(it.ClipEnd, it.Duration) : it.ClipEnd;
                string outDir = OutDir, tmp = it.TmpDir; bool wantSubs = o.Video && o.Subs && !it.NoSubs;
                cutting = true; cutCancel = false;
                SetItemStatus(it, o.ClipExact && o.Video ? "Cutting the clip (exact, a moment)..." : "Cutting the clip...", "run");
                Say("Downloading " + (dlIndex + 1) + " of " + queue.Count + ": " + it.Title + "  ·  cutting your clip", "");
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    string final, res = CutClip(it, full, outDir, cs, ce, o.Video, o.ClipExact, out final), subNote = null;
                    if (res == null && wantSubs) subNote = SubsForClip(final, tmp, cs, ce);
                    string delErr = null;
                    if (res == null && !cutCancel) delErr = DeleteTmp(tmp);
                    ui(() =>
                    {
                        cutting = false;
                        if (delErr != null) L("Could not remove the temporary folder " + tmp + ": " + delErr);
                        if (cutCancel || cancelAll) { SetItemStatus(it, "Cancelled", "bad", "retry"); FinishAll(); return; }
                        if (subNote != null) L("Subtitles for the clip: " + subNote);
                        if (res != null) { lastErr = res; OnDlExitDone(it, 1); return; }
                        lastDest = final; OnDlExitDone(it, 0);
                    });
                });
                return;
            }
            OnDlExitDone(it, code);
        }

        // some chapters chosen: only their time ranges are fetched (falls back to the whole video when the site refuses that)
        // off by default: ffmpeg range downloads stalled on some videos (0 KB, never finishing); the whole video is fetched and cut instead
        public static bool UseSections = false;
        // some chapters ticked, whole video downloaded: Dawnloader cuts out only those (one ffmpeg copy each), not every chapter of a long video
        public static bool CutPicks(Item it) { return it.ChapterSel != null && !it.IsPlaylist && !it.HasClip && it.ChapterList.Count > 0 && !Sections(it); }
        public static bool Sections(Item it) { return UseSections && it.ChapterSel != null && !it.IsPlaylist && !it.NoSections && !it.HasClip && it.Kind != "drive" && it.ChapterList.Count > 0; }
        static string Num(double v) { return Math.Round(v, 3).ToString(CultureInfo.InvariantCulture); }

        // ---------------- chapter files: make each one a normal, seekable file
        // A range cut from a long video can come out fragmented (no seek index) and carrying the chapter list of the WHOLE video,
        // so players showed the full length and could not seek. Copy it into a fresh file (nothing re-encoded): index up front, no foreign chapters.
        public static double ProbeSeconds(string ffmpeg, string file)
        {
            try
            {
                var psi = new ProcessStartInfo(ffmpeg) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
                psi.ArgumentList.Add("-hide_banner"); psi.ArgumentList.Add("-i"); psi.ArgumentList.Add(file);
                using (var p = Process.Start(psi))
                {
                    p.StandardOutput.ReadToEnd(); string err = p.StandardError.ReadToEnd(); p.WaitForExit();
                    var m = Regex.Match(err, @"Duration: (\d+):(\d+):([\d.]+)");
                    return m.Success ? int.Parse(m.Groups[1].Value) * 3600 + int.Parse(m.Groups[2].Value) * 60 + double.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture) : -1;
                }
            }
            catch { return -1; }
        }

        public bool TidyMedia(string file)
        {
            if (Ffmpeg == null || !File.Exists(file)) return false;
            string ext = Path.GetExtension(file).ToLowerInvariant();
            if (ext != ".mp4" && ext != ".m4a" && ext != ".mov" && ext != ".mkv" && ext != ".webm") return true;   // other formats have no such problem
            string tmp = Path.Combine(Path.GetDirectoryName(file), Path.GetFileNameWithoutExtension(file) + ".tidy" + ext);
            try
            {
                var a = new List<string> { "-hide_banner", "-v", "error", "-y", "-i", file, "-map", "0", "-map_chapters", "-1", "-c", "copy" };
                if (ext != ".mkv" && ext != ".webm") { a.Add("-movflags"); a.Add("+faststart"); }
                a.Add(tmp);
                if (RunFf(a.ToArray(), null) != 0 || !File.Exists(tmp) || new FileInfo(tmp).Length == 0) { TryDel(tmp); return false; }
                File.Move(tmp, file, true);
                return true;
            }
            catch { TryDel(tmp); return false; }
        }

        // the whole video is in the temporary folder: each ticked chapter is copied out of it (no re-encoding) as "NN - <title>", seekable and with its own length
        List<string> PlaceCuts(Item it)
        {
            string ct = ChapTmp(it); var placed = new List<string>();
            if (!Directory.Exists(ct)) return placed;
            string whole = null; long best = -1;
            foreach (var f in Directory.GetFiles(ct, "*", SearchOption.AllDirectories))
            {
                string x = Path.GetExtension(f).ToLowerInvariant();
                if (x == ".webp" || x == ".jpg" || x == ".png" || x == ".part" || x == ".ytdl" || x == ".vtt" || x == ".srt" || x == ".json") continue;
                long len = new FileInfo(f).Length; if (len > best) { best = len; whole = f; }
            }
            if (whole == null) return placed;
            string ext = Path.GetExtension(whole), folder = Web.Safe(it.Title ?? ""); if (folder.Length > 90) folder = folder.Substring(0, 90).TrimEnd(); if (folder == "") folder = "Chapters";
            int n = 0, tot = it.ChapterSel.Count;
            foreach (int no in it.ChapterSel.OrderBy(v => v))
            {
                if (no < 1 || no > it.ChapterList.Count) continue;
                var ch = it.ChapterList[no - 1]; n++; int k = n;
                ui(() => { if (!cancelAll) SetItemStatus(it, "Cutting chapter " + k + " of " + tot, "run"); });
                string name = no.ToString("00") + " - " + Web.Safe(ch.Title == "" ? "Chapter " + no : ch.Title);
                if (name.Length > 120) name = name.Substring(0, 120).TrimEnd();
                string dest = Path.Combine(OutDir, folder, name + ext);
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    var a = new List<string> { "-hide_banner", "-v", "error", "-y", "-ss", Num(ch.Start), "-i", whole, "-t", Num(Math.Max(1, ch.End - ch.Start)), "-map", "0", "-map_chapters", "-1", "-metadata", "title=" + (ch.Title == "" ? "Chapter " + no : ch.Title), "-c", "copy" };
                    if (ext != ".mkv" && ext != ".webm" && ext != ".mp3" && ext != ".opus" && ext != ".wav" && ext != ".flac") { a.Add("-movflags"); a.Add("+faststart"); }
                    a.Add(dest);
                    if (Ffmpeg != null && RunFf(a.ToArray(), null) == 0 && File.Exists(dest) && new FileInfo(dest).Length > 0)
                    {
                        placed.Add(dest); double got = ProbeSeconds(Ffmpeg, dest);
                        LB("Chapter file " + Path.GetFileName(dest) + ": length " + (got >= 0 ? Fmtx.Dur(got) : "?") + " (chapter is " + Fmtx.Dur(ch.End - ch.Start) + ")");
                    }
                    else { TryDel(dest); LB("Could not cut chapter " + no + " out of the video."); }
                }
                catch (Exception ex) { LB("Could not cut chapter " + no + ": " + ex.Message); }
            }
            if (placed.Count == 0)   // nothing could be cut: keep the whole video rather than lose the download
            {
                try { string d = Path.Combine(OutDir, Path.GetFileName(whole)); File.Move(whole, d, true); placed.Add(d); LB("Kept the whole video instead."); } catch (Exception ex) { LB("Could not keep the whole video: " + ex.Message); }
            }
            CleanChapTmp(it);
            placed.Sort(StringComparer.Ordinal);
            return placed;
        }

        // the chosen ranges arrived as "<video title>/<start second>.<ext>" in the temporary folder: each becomes "NN - <chapter title>.<ext>" in the video's folder
        List<string> PlaceSections(Item it)
        {
            string ct = ChapTmp(it); var placed = new List<string>();
            if (!Directory.Exists(ct)) return placed;
            foreach (var f in Directory.GetFiles(ct, "*", SearchOption.AllDirectories))
            {
                int start; if (!int.TryParse(Path.GetFileNameWithoutExtension(f), out start)) continue;
                int no = 0;
                for (int ci = 0; ci < it.ChapterList.Count; ci++) if (it.ChapterSel.Contains(ci + 1) && (int)Math.Floor(it.ChapterList[ci].Start) == start) { no = ci + 1; break; }
                if (no == 0) continue;
                string rel = Path.GetDirectoryName(Path.GetRelativePath(ct, f)) ?? "";
                string name = no.ToString("00") + " - " + Web.Safe(it.ChapterList[no - 1].Title == "" ? "Chapter " + no : it.ChapterList[no - 1].Title);
                if (name.Length > 120) name = name.Substring(0, 120).TrimEnd();
                string dest = Path.Combine(OutDir, rel, name + Path.GetExtension(f));
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(dest)); File.Move(f, dest, true); placed.Add(dest);
                    double before = Ffmpeg != null ? ProbeSeconds(Ffmpeg, dest) : -1;
                    bool ok = TidyMedia(dest);
                    double after = Ffmpeg != null ? ProbeSeconds(Ffmpeg, dest) : -1;
                    double want = it.ChapterList[no - 1].End - it.ChapterList[no - 1].Start;
                    string nm = Path.GetFileName(dest), d1 = before >= 0 ? Fmtx.Dur(before) : "?", d2 = after >= 0 ? Fmtx.Dur(after) : "?";
                    LB("Chapter file " + nm + ": length " + d1 + (ok && before >= 0 && Math.Abs(before - after) > 1 ? " -> " + d2 : "") + " (chapter is " + Fmtx.Dur(want) + ")" + (ok ? "" : "; could not tidy it"));
                }
                catch (Exception ex) { LB("Could not move " + f + ": " + ex.Message); }
            }
            CleanChapTmp(it);
            placed.Sort(StringComparer.Ordinal);
            return placed;
        }

        string ChapTmp(Item it) { return Path.Combine(OutDir, ".dawnloader-chapters-" + Regex.Replace(it.Id != "" ? it.Id : Math.Abs(it.Url.GetHashCode()).ToString(), @"[^\w-]", "_")); }
        void CleanChapTmp(Item it) { try { string d = ChapTmp(it); if (Directory.Exists(d)) Directory.Delete(d, true); } catch (Exception ex) { LB("Could not remove the temporary folder: " + ex.Message); } }

        void OnDlExitDone(Item it, int code)
        {
            var o = Options();
            if (code == 0 && !chapTidyDone && (secRun || cutRun || chapterFiles.Any(File.Exists)))
            {
                // moving and tidying the chapter files (ffmpeg, one per file) can take minutes with many chapters: not on the window's thread
                var files = new List<string>(chapterFiles); bool sec = secRun, cut = cutRun; int tot = sec || cut ? it.ChapterSel.Count : files.Count;
                it.Done = false; outDirSnap = OutDir;
                SetItemStatus(it, "Tidying chapter files...", "run");
                Say("Downloading " + (dlIndex + 1) + " of " + queue.Count + "  ·  tidying the chapter files  ·  " + it.Title, "");
                System.Threading.Tasks.Task.Run(() =>
                {
                    List<string> placed = null;
                    try
                    {
                        if (sec) placed = PlaceSections(it);
                        else if (cut) placed = PlaceCuts(it);
                        else { int n = 0; foreach (var f in files) { if (!File.Exists(f)) continue; n++; int k = n; ui(() => { if (!cancelAll) SetItemStatus(it, "Tidying chapter files " + k + " of " + tot, "run"); }); TidyMedia(f); } }
                    }
                    catch (Exception ex) { LB("Tidying the chapter files failed: " + ex.Message); }
                    ui(() => { outDirSnap = null; if (placed != null) placedSecs = placed; chapTidyDone = true; OnDlExitDone(it, code); });
                });
                return;
            }
            if (code != 0 && it.ChapterSel != null) CleanChapTmp(it);
            if (code == 0)
            {
                it.Done = true;
                string full = lastDest == null ? null : (Path.IsPathRooted(lastDest) ? lastDest : Path.Combine(OutDir, lastDest));
                int chapters = 0;
                if (secRun || cutRun) { chapterFiles.Clear(); chapterFiles.AddRange(placedSecs); chapterNos.Clear(); splitFulls.Clear(); }
                else if (it.ChapterSel != null)   // only some chapters were wanted: all were cut into a temporary folder, the chosen ones move out of it, the rest go with the folder
                {
                    string ct = ChapTmp(it); var kept = new List<string>();
                    for (int ci = 0; ci < chapterFiles.Count; ci++)
                    {
                        string f = chapterFiles[ci]; if (!it.ChapterSel.Contains(chapterNos[ci]) || !File.Exists(f)) continue;
                        string rel = Path.GetRelativePath(ct, f);
                        if (rel.StartsWith("..") || Path.IsPathRooted(rel)) { kept.Add(f); continue; }
                        string dest = Path.Combine(OutDir, rel);
                        try { Directory.CreateDirectory(Path.GetDirectoryName(dest)); File.Move(f, dest, true); kept.Add(dest); }
                        catch (Exception ex) { L("Could not move " + f + ": " + ex.Message); kept.Add(f); }
                    }
                    chapterFiles.Clear(); chapterFiles.AddRange(kept); chapterNos.Clear();
                    if (kept.Count == 0 || !kept.Any(f => f.StartsWith(ct))) CleanChapTmp(it);
                }
                if (chapterFiles.Count > 0)   // the chapter files are the result: the whole-length file they were cut from goes
                {
                    foreach (var f in chapterFiles) if (File.Exists(f)) chapters++;
                    if (chapters > 0)
                    {
                        foreach (var f in splitFulls) try { if (File.Exists(f)) File.Delete(f); } catch (Exception ex) { L("Could not remove " + f + ": " + ex.Message); }
                        full = chapterFiles.Find(File.Exists);
                    }
                }
                if (full != null && File.Exists(full)) { it.DonePath = full; if (it.ArchiveKey != "" && !it.Partial) AddHistory(it.ArchiveKey, full); }
                string msg = "✓ Done" + (chapters > 0 ? " · " + chapters + (chapters == 1 ? " chapter" : " chapters") : "");
                if (it.NoSubs && o.Subs)
                {
                    msg += " · no subtitles (site limit)";
                    it.Tip = Regex.Split(it.Tip ?? "", "\n\nSubtitles:")[0] + "\n\nSubtitles: the site limited subtitle requests, so this video was saved without them." +
                        (o.Cookies == "" ? "\nTo get them, set 'Sign in with' to your browser (signed in to the site there), then click the ↻ icon on this row." : "\nTo get them, wait about an hour, then click the ↻ icon on this row.");
                }
                if (it.IsPlaylist && plSkipped > 0) msg += " · " + plSkipped + " already had";
                else if (!it.IsPlaylist && plSkipped > 0) msg = "✓ Already downloaded before";
                SetItemStatus(it, msg, "ok", it.DonePath != null ? "show" : ""); Touch(it);
                if (it.ArchiveKey != "" && !it.Partial) { it.Archived = true; archiveCache = null; }
                it.ForceAgain = false;
                dlIndex++; NextDownload(); return;
            }
            if (secRun && !it.NoSections)
            {
                it.NoSections = true; attempt = 0;
                L("--- Downloading just the chosen chapters failed (" + Friendly(lastErr ?? ("exit code " + code), 40) + "). Downloading the whole video and cutting it instead ---");
                StartItem(it, null); return;
            }
            if (!it.NoSubs && o.Video && o.Subs && lastErr != null && Regex.IsMatch(lastErr, "subtitles?", RegexOptions.IgnoreCase) && Regex.IsMatch(lastErr, "HTTP Error|Unable to download", RegexOptions.IgnoreCase))
            {
                it.NoSubs = true; attempt = 0;
                L("--- The site refused the subtitles (" + Friendly(lastErr, 40) + "). Downloading the video without them ---");
                StartItem(it, null); return;
            }
            if (ariaRun && !it.NoAria && lastErr != null && Regex.IsMatch(lastErr, "aria2c|exited with code|HTTP Error|Connection|timed out", RegexOptions.IgnoreCase))
            {
                it.NoAria = true;
                L("--- The fast 16-connection download failed (" + Friendly(lastErr, 40) + "). Trying again with a normal download ---");
                StartItem(it, null); return;
            }
            if (saw403 && it.Kind == "youtube" && attempt < Fallbacks.Length)
            {
                string ea = Fallbacks[attempt]; attempt++;
                L("--- YouTube refused the stream (HTTP 403). Automatic retry " + attempt + " of " + Fallbacks.Length + " using " + ea + " ---");
                StartItem(it, ea); return;
            }
            bool signHint = sawBot || NeedsSignIn(lastErr ?? "", it) || (saw403 && it.Kind == "youtube");
            if (signHint && !it.UseCookies && o.Cookies != "")
            {
                it.UseCookies = true; attempt = 0;
                L("--- Trying again signed in (" + o.Cookies + ") ---");
                StartItem(it, null); return;
            }
            string why = sawBot ? "needs sign-in" : (saw403 && it.Kind == "youtube") ? "blocked (403)" : Friendly(lastErr ?? ("exit code " + code), 22);
            string act = sawBot ? (o.Cookies == "" ? "firefox" : "update") : (saw403 && it.Kind == "youtube") ? "update" : ActionFor(lastErr ?? "", it);
            if (IsDrm(lastErr ?? "", it.Url)) { why = "copy-protected (DRM)"; act = ""; }
            it.Tip = lastErr ?? why;
            SetItemStatus(it, "Failed: " + why, "bad", act); Touch(it);
            it.Error = ((saw403 && it.Kind == "youtube") || sawBot) ? "blocked" : "other";
            dlIndex++; NextDownload();
        }

        void FinishAll()
        {
            int ok = 0, failed = 0, blocked = 0;
            foreach (var it in queue) { if (it.Done) ok++; else if ((it.Status ?? "").StartsWith("Failed")) { failed++; if (it.Error == "blocked") blocked++; } }
            SetBusy(false);
            if (cancelAll) { Say("Cancelled. " + ok + " finished.", "warn"); Bar(0); }
            else if (failed == 0 && queue.Count == Items.Count) { Bar(1); Say("✓ All done - " + ok + (ok == 1 ? " download" : " downloads") + " saved. Click the folder icon on a row to find it.", "ok"); }
            else
            {
                Bar(1);
                int skipped = 0, waiting = 0;
                foreach (var x in Items) if (!queue.Contains(x)) { if ((x.Status ?? "").StartsWith("Skipped") || x.Error == "adult") skipped++; else waiting++; }
                string msg = ok + " done" + (failed > 0 ? ", " + failed + " failed" : "") + (skipped > 0 ? ", " + skipped + " skipped" : "") + (waiting > 0 ? ", " + waiting + " waiting - press Download" : "") + ".";
                if (blocked > 0)
                {
                    msg += " Blocked by YouTube - use the buttons in the Status column.";
                    L(""); L("YouTube is blocking. Try in order: 1) Update yt-dlp  2) Sign-in = Firefox (logged in to YouTube, browser closed)  3) turn off VPN.");
                }
                else if (failed > 0) msg += " Click Details for the reason.";
                Say(msg, failed > 0 ? "bad" : "ok");
            }
            FetchNext();
            int wt = 0; foreach (var x in Items) if (!queue.Contains(x) && !((x.Status ?? "").StartsWith("Skipped") || x.Error == "adult")) wt++;
            if (Finished != null) Finished(ok, failed, wt, cancelAll);
        }

        public void Cancel()
        {
            if (!Busy) return;
            cancelAll = true; driveCancel = true;
            if (cutting) { cutCancel = true; Say("Cancelling...", "warn"); Platform.KillTree(cutProc); return; }
            if (Paused) { SetPaused(false); var c = Current; if (c != null) { if (c.ChapterSel != null) CleanChapTmp(c); SetItemStatus(c, "Cancelled", "bad", "retry"); } }
            for (int i = dlIndex + 1; i < queue.Count; i++) if (!stopped.Contains(queue[i])) SetItemStatus(queue[i], "Not started", "");
            if (dlRunner != null) dlRunner.Kill(); else if (!driveRunning) FinishAll();
        }

        // ---------------- clips: cut on this computer
        int RunFf(string[] args, Action<double> onTime)
        {
            var psi = new ProcessStartInfo(Ffmpeg) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
            foreach (string x in args) psi.ArgumentList.Add(x);
            using (var p = Process.Start(psi))
            {
                cutProc = p;
                var errSb = new StringBuilder();
                p.ErrorDataReceived += (se, ev) => { if (ev.Data != null) lock (errSb) errSb.AppendLine(ev.Data); };
                p.BeginErrorReadLine();
                string ln;
                while ((ln = p.StandardOutput.ReadLine()) != null)
                {
                    if (onTime == null) continue;
                    var tm = Regex.Match(ln, @"^out_time_(?:us|ms)=(\d+)");
                    if (tm.Success) onTime(double.Parse(tm.Groups[1].Value, CultureInfo.InvariantCulture) / 1e6);
                }
                p.WaitForExit(); cutProc = null; string err; lock (errSb) err = errSb.ToString();
                if (p.ExitCode != 0 && err.Length > 0) { string e2 = err.Trim(); ui(() => L("ffmpeg: " + e2)); }
                return p.ExitCode;
            }
        }

        string CutClip(Item it, string full, string outDir, double start, double end, bool video, bool exact, out string final)
        {
            final = null;
            try
            {
                if (!File.Exists(full)) return "the downloaded video wasn't found";
                Directory.CreateDirectory(outDir);
                final = Path.Combine(outDir, Path.GetFileName(full));
                string ext = Path.GetExtension(full).ToLowerInvariant();
                string work = Path.Combine(outDir, Path.GetFileNameWithoutExtension(full) + ".cut-tmp" + Path.GetExtension(full));   // the clip only gets its real name once it is whole
                var a = new List<string> { "-y", "-v", "error", "-ss", start.ToString("0.###", CultureInfo.InvariantCulture) };
                if (end > start) { a.Add("-to"); a.Add(end.ToString("0.###", CultureInfo.InvariantCulture)); }
                a.Add("-i"); a.Add(full); a.AddRange(new[] { "-map_chapters", "-1" });
                if (video && exact && ext != ".webm") a.AddRange(new[] { "-map", "0:v:0", "-map", "0:a?", "-c:v", "libx264", "-preset", "veryfast", "-crf", "18", "-pix_fmt", "yuv420p", "-c:a", "aac", "-b:a", "192k" });
                else if (video) a.AddRange(new[] { "-map", "0:v", "-map", "0:a?", "-c", "copy", "-avoid_negative_ts", "make_zero" });
                else a.AddRange(new[] { "-map", "0", "-c", "copy" });
                a.Add(work);
                Action<double> onTime = null;
                if (video && exact && ext != ".webm")
                {
                    a.Insert(0, "pipe:1"); a.Insert(0, "-progress"); a.Insert(2, "-nostats");
                    double len = Math.Max(1, end - start); var sw = Stopwatch.StartNew(); long lastUi = 0;
                    onTime = t =>
                    {
                        if (sw.ElapsedMilliseconds - lastUi < 500) return; lastUi = sw.ElapsedMilliseconds;
                        double pc = Math.Max(0.01, Math.Min(0.99, t / len)), left = sw.Elapsed.TotalSeconds * (1 - pc) / pc;
                        ui(() => { if (cutting) { SetItemStatus(it, "Cutting " + (int)(pc * 100) + "%  ·  " + Eta(left) + " left", "run"); Bar((dlIndex + pc) / queue.Count); } });
                    };
                }
                int rc = RunFf(a.ToArray(), onTime);
                if (cutCancel) { TryDel(work); return null; }
                if (rc != 0 || !File.Exists(work) || new FileInfo(work).Length == 0) { TryDel(work); return "ffmpeg couldn't cut the clip (see Details)"; }
                File.Move(work, final, true);
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }
        static void TryDel(string f) { try { File.Delete(f); } catch { } }
        static string Eta(double sec) { int s = (int)Math.Ceiling(sec); return s < 60 ? s + "s" : (s / 60) + ":" + (s % 60).ToString("00"); }

        // yt-dlp's subtitles cover the whole video: cut them to the clip, embed them, remove the loose files. null = success.
        string SubsForClip(string video, string subsDir, double start, double end)
        {
            try
            {
                if (!File.Exists(video)) return "video file not found";
                string dir = Path.GetDirectoryName(video), stem = Path.GetFileNameWithoutExtension(video), ext = Path.GetExtension(video).ToLowerInvariant();
                var subs = new List<string>();
                foreach (string f in Directory.GetFiles(subsDir ?? dir, "*.srt"))
                    if (Path.GetFileName(f).StartsWith(stem + ".", StringComparison.OrdinalIgnoreCase)) subs.Add(f);
                if (subs.Count == 0) return "no English subtitles exist for this video";
                subs.Sort(); if (subs.Count > 3) subs.RemoveRange(3, subs.Count - 3);
                var cut = new List<string>();
                foreach (string f in subs) { string o = f + ".cut.srt"; if (CutSrt(f, o, start, end)) cut.Add(o); }
                if (cut.Count == 0) { foreach (string f in subs) TryDel(f); return "none of the subtitles fall inside the clip"; }
                string tmp = Path.Combine(dir, stem + ".subs-tmp" + ext);
                string codec = ext == ".mp4" || ext == ".m4v" || ext == ".mov" ? "mov_text" : ext == ".webm" ? "webvtt" : "srt";
                var a = new List<string> { "-y", "-v", "error", "-i", video };
                foreach (string c in cut) { a.Add("-i"); a.Add(c); }
                a.AddRange(new[] { "-map", "0" });
                for (int i = 0; i < cut.Count; i++) { a.Add("-map"); a.Add((i + 1) + ":0"); }
                a.AddRange(new[] { "-c", "copy", "-c:s", codec });
                for (int i = 0; i < cut.Count; i++) { a.Add("-metadata:s:s:" + i); a.Add("language=eng"); }
                a.Add(tmp);
                int rc = RunFf(a.ToArray(), null);
                if (rc == 0 && File.Exists(tmp) && new FileInfo(tmp).Length > 0)
                {
                    File.Delete(video); File.Move(tmp, video);
                    foreach (string f in subs) TryDel(f); foreach (string c in cut) TryDel(c);
                    return null;
                }
                TryDel(tmp); foreach (string c in cut) TryDel(c);
                return "could not embed them (the .srt file(s) were kept next to the video)";
            }
            catch (Exception ex) { return ex.Message; }
        }

        // leftover clip folders (a cancelled clip keeps its download for Retry) are removed after 2 hours
        // a clip is cut into "<name>.cut-tmp.<ext>" first; if the app was killed mid-cut that file stays. A copy that is really still cutting keeps writing, so only untouched ones go.
        public static void RemoveCutLeftovers(string dir)
        {
            try
            {
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
                var opt = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MaxRecursionDepth = 4 };
                foreach (string f in Directory.EnumerateFiles(dir, "*.cut-tmp.*", opt))
                    try { if (DateTime.UtcNow - File.GetLastWriteTimeUtc(f) > TimeSpan.FromHours(1)) File.Delete(f); } catch { }
            }
            catch { }
        }

        public void CleanOldTemp()
        {
            string od = OutDir;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    if (!Directory.Exists(od)) return;
                    foreach (string d in Directory.GetDirectories(od, ".dawnloader-tmp-*"))
                        if (DateTime.UtcNow - Directory.GetLastWriteTimeUtc(d) > TimeSpan.FromHours(2)) DeleteTmp(d);
                    RemoveCutLeftovers(od);
                }
                catch { }
            });
        }

        // ---------------- download history (skip what you already have)
        HashSet<string> archiveCache; string archiveCacheFile; DateTime archiveCacheTime;
        static string ArchiveFile(Opts o) { Directory.CreateDirectory(Platform.DataDir); return Path.Combine(Platform.DataDir, o.Video ? "archive-video.txt" : "archive-audio.txt"); }
        HashSet<string> Archive(Opts o)
        {
            string f = ArchiveFile(o);
            DateTime t = File.Exists(f) ? File.GetLastWriteTimeUtc(f) : DateTime.MinValue;
            if (archiveCache != null && archiveCacheFile == f && archiveCacheTime == t) return archiveCache;
            var h = new HashSet<string>();
            try { if (File.Exists(f)) foreach (var l in File.ReadAllLines(f)) { var x = l.Trim(); if (x.Length > 0) h.Add(x); } } catch { }
            archiveCache = h; archiveCacheFile = f; archiveCacheTime = t;
            return h;
        }
        static string HistoryFile { get { return Path.Combine(Platform.DataDir, "history.txt"); } }
        static void AddHistory(string key, string path)
        {
            try { File.AppendAllText(HistoryFile, key + "\t" + path + "\t" + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + Environment.NewLine); } catch { }
        }
        static string HistoryPath(string key)
        {
            string found = null;
            try { if (File.Exists(HistoryFile)) foreach (var l in File.ReadAllLines(HistoryFile)) { var p = l.Split('\t'); if (p.Length >= 2 && p[0] == key) found = p[1]; } } catch { }
            return found != null && File.Exists(found) ? found : null;
        }

        // ---------------- sign-in
        static void CookieArgs(Opts o, List<string> a)
        {
            if (o.Cookies == "") return;
            if (o.Cookies == "file")
            {
                // yt-dlp rewrites the cookie file it is given, so hand it a copy and keep the user's file untouched
                try { string tmp = Path.Combine(Platform.PrivateTempDir(), "ytd-cookies-copy.txt"); File.Copy(o.CookieFile, tmp, true); a.Add("--cookies"); a.Add(tmp); } catch { }
                return;
            }
            a.Add("--cookies-from-browser"); a.Add(o.Cookies);
        }
    }
}
