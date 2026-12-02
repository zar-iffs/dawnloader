// Shared, window-free part of Dawnloader (Windows, macOS, Linux).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Dawnloader.Core
{
    public class Fmt
    {
        public string Id = "", Ext = "", V = "none", A = "none", Proto = "", Url = "";
        public int H; public double Tbr, Abr, Size;
        public bool IsVideoOnly { get { return V != "none" && A == "none" && H > 0 && Proto != "mhtml"; } }
        public bool IsAudioOnly { get { return A != "none" && V == "none"; } }
        public bool IsMuxed { get { return A != "none" && V != "none"; } }
        public double Bytes(double dur) { if (Size > 0) return Size; if (Tbr > 0 && dur > 0) return Tbr * 1000 / 8 * dur; return -1; }
    }

    public class Item
    {
        public string Url, Id = "", Title, Channel = "", Error, Status = "", StatusKind = "";
        public bool IsPlaylist; public int Count;
        public double Duration, PlDuration;
        public List<Fmt> Formats;
        public int State;          // 0 waiting to check, 1 checking, 2 ready, 3 error
        public double Est = -1;
        // what the window shows for this row (the engine keeps these up to date and raises Engine.Changed)
        public string TitleText = "", LenText = "", SizeText = "", Tip = "";
        public byte[] Thumb;              // small picture (JPEG/PNG bytes) once loaded
        public object Row;                // the window's row for this item (set by the UI)
        public bool Done;
        public string ThumbUrl;
        public string Kind = "other";      // youtube | drive | other
        public string DriveId, FileName;
        public long ProbeSize = -1; public bool Probed;
        public bool UseCookies;
        public string Extractor = "", Site = "";
        public bool NoSections;           // fetching only the chosen chapters failed for this one: download the whole video and cut it here
        public bool NoAria;               // the fast multi-connection download (aria2) failed for this one: use yt-dlp's own downloader
        public bool NoSubs;               // subtitles failed (site limit): this one is downloaded without them
        public bool FastClip; public string TmpDir = "";   // clip: whole video is downloaded to TmpDir first, then cut
        public bool PlForce;              // user asked (right-click) for the whole playlist of a video link
        public double ClipStart = -1, ClipEnd = -1;
        public string Action = "";        // fix-it button shown in the Status column
        public string DonePath, ArchiveKey = "";
        public bool Archived, ForceAgain;
        public int Chapters;              // chapters the video has (for "split into chapters")
        public List<Chap> ChapterList = new List<Chap>();   // title and times of each chapter, in order
        public HashSet<int> ChapterSel;   // 1-based numbers of the chapters to keep; null = all of them
        public bool Partial { get { return HasClip || ChapterSel != null; } }   // only a part of the video is wanted (a clip, or some chapters)
        public int PlHave;                // playlist videos already downloaded before
        public List<string> PlKeys;
        public bool HasClip { get { return ClipStart >= 0 && ClipEnd > ClipStart; } }
    }

    public class Chap { public string Title = ""; public double Start, End; }

    public class Opts
    {
        public bool Video = true; public int Height; public string Container = "mp4";
        public string AFmt = "mp3"; public string ABr = "0"; public bool Playlist, Subs, Thumb = true, H264First, ClipExact, SplitChapters; public string Cookies = ""; public string CookieFile = "";
    }

    // ------------------------------------------------------------------ format choice + size estimate (mirrors the yt-dlp -S rules used for download)
    public static class Est
    {
        static int CodecRank(string v) { if (v.StartsWith("av01")) return 4; if (v.StartsWith("vp9") || v.StartsWith("vp09")) return 3; if (v.StartsWith("h265") || v.StartsWith("hevc") || v.StartsWith("hvc1") || v.StartsWith("hev1")) return 2; if (H264(v)) return 1; return 0; }
        static bool H264(string v) { return v.StartsWith("avc") || v.StartsWith("h264"); }
        static bool H264(Fmt f) { return H264(f.V); }
        public static string CodecName(string v) { return H264(v) ? "H.264" : v.StartsWith("av01") ? "AV1" : v.StartsWith("vp") ? "VP9" : CodecRank(v) == 2 ? "H.265" : v; }

        public static Fmt PickVideo(List<Fmt> fs, Opts o)
        {
            // "bv*" in the download command = any format that has video, including ones with sound built in
            var vids = new List<Fmt>();
            foreach (var f in fs) if ((f.IsVideoOnly || f.IsMuxed) && f.H > 0 && f.Proto != "mhtml") vids.Add(f);
            if (vids.Count == 0) return null;
            int cap = o.Height > 0 ? o.Height : int.MaxValue;
            var cand = new List<Fmt>();
            foreach (var f in vids) if (f.H <= cap) cand.Add(f);
            if (cand.Count == 0) { int min = int.MaxValue; foreach (var f in vids) min = Math.Min(min, f.H); foreach (var f in vids) if (f.H == min) cand.Add(f); }
            bool upTo1080 = o.Height > 0 && o.Height <= 1080;      // 1080p or lower: prefer H.264 = plays on any TV/phone
            Fmt best = null;
            bool h264First = o.H264First && upTo1080 && o.Container != "webm";
            foreach (var f in cand) if (best == null || Better(f, best, upTo1080, o.Container, h264First)) best = f;
            return best;
        }

        static bool Better(Fmt a, Fmt b, bool upTo1080, string cont, bool h264First)
        {
            int[] ka = Key(a, upTo1080, cont), kb = Key(b, upTo1080, cont);
            if (h264First) { ka = new[] { H264(a) ? 1 : 0, ka[0], ka[2] }; kb = new[] { H264(b) ? 1 : 0, kb[0], kb[2] }; }
            for (int i = 0; i < ka.Length; i++) if (ka[i] != kb[i]) return ka[i] > kb[i];
            return a.Tbr > b.Tbr;
        }
        static int[] Key(Fmt f, bool upTo1080, string cont)
        {
            int aac = f.A.StartsWith("mp4a") ? 1 : 0;
            if (cont == "mp4") return new[] { f.H, H264(f) ? 1 : 0, aac };
            if (cont == "mkv" && upTo1080) return new[] { f.H, H264(f) ? 1 : 0, f.IsVideoOnly ? 1 : 0 };
            if (cont == "webm") return new[] { f.H, f.Ext == "webm" ? 1 : 0, CodecRank(f.V) };
            return new[] { f.H, CodecRank(f.V), 0 };
        }

        public static Fmt PickAudio(List<Fmt> fs, string prefer)   // prefer: "aac", "opus" or ""
        {
            Fmt best = null;
            foreach (var f in fs)
            {
                if (!f.IsAudioOnly) continue;
                if (best == null) { best = f; continue; }
                int pa = Pref(f, prefer), pb = Pref(best, prefer);
                if (pa != pb) { if (pa > pb) best = f; continue; }
                if (f.Abr > best.Abr) best = f;
            }
            return best;
        }
        static int Pref(Fmt f, string prefer)
        {
            bool aac = f.A.StartsWith("mp4a"), opus = f.A.StartsWith("opus");
            if (prefer == "aac") return aac ? 2 : (opus ? 1 : 0);
            return opus ? 2 : (aac ? 1 : 0);
        }

        // bytes for one video; desc gets a short "what you'll get" text
        public static double ForVideo(List<Fmt> fs, double dur, Opts o, out string desc)
        {
            desc = "";
            if (fs == null || fs.Count == 0) return -1;
            if (o.Video)
            {
                var v = PickVideo(fs, o);
                if (v == null)
                {
                    Fmt m = null; foreach (var f in fs) if (f.IsMuxed && (m == null || f.H > m.H)) m = f;
                    if (m == null) return -1;
                    desc = m.H + "p"; return m.Bytes(dur);
                }
                bool aacFirst = o.Container == "mp4";
                var a = v.IsMuxed ? null : PickAudio(fs, aacFirst ? "aac" : "opus");
                desc = v.H + "p " + CodecName(v.V);
                double vb = v.Bytes(dur), ab = a != null ? a.Bytes(dur) : 0;
                if (vb < 0) return -1;
                return vb + Math.Max(0, ab);
            }
            else
            {
                string prefer = o.AFmt == "m4a" ? "aac" : (o.AFmt == "opus" ? "opus" : "");
                var a = PickAudio(fs, prefer);
                double src = a != null ? a.Bytes(dur) : -1;
                double kbps = 0;
                switch (o.AFmt)
                {
                    case "mp3": kbps = o.ABr == "0" ? 245 : double.Parse(o.ABr.TrimEnd('K'), CultureInfo.InvariantCulture); break;
                    case "wav": kbps = 1536; break;
                    case "flac": kbps = 900; break;
                    case "m4a": case "opus": if (o.ABr != "0") kbps = double.Parse(o.ABr.TrimEnd('K'), CultureInfo.InvariantCulture); break;
                }
                desc = o.AFmt.ToUpperInvariant();
                if (kbps > 0 && dur > 0) return kbps * 1000 / 8 * dur;
                return src;
            }
        }

        public static double ForItem(Item it, Opts o, out string desc)
        {
            desc = "";
            if (it.Formats == null) return -1;
            o.H264First = it.Kind != "youtube";
            double one = ForVideo(it.Formats, it.Duration, o, out desc);
            if (!it.IsPlaylist) return one;
            if (one < 0 || it.Duration <= 0) return -1;
            double rate = one / it.Duration;                      // bytes per second, measured on the first video
            double total = it.PlDuration > 0 ? it.PlDuration : it.Duration * it.Count;
            return rate * total;
        }
    }

    // ------------------------------------------------------------------ web: Google Drive original files + direct-link sizes
    public class WebFile { public string Name, Error, Kind = "", ContentType = ""; public long Size = -1; public HttpWebRequest Req; }

    // Dawnloader does not work with adult (porn) sites: they are refused when a link is added, when it is checked, when it is
    // downloaded, and are left out of the supported-sites list. Matching is by site name / web address, plus the "age_limit" a site reports.
    public static class Adult
    {
        public const string Short = "Blocked: adult site", Why = "Dawnloader doesn't support adult sites, so this link was not checked or downloaded.";
        // pieces of a host name (web address) that belong to adult sites
        static readonly string[] HostTokens = {
            "porn", "xxx", "hentai", "jizz", "sextube", "sexvid", "sexcam", "livesex", "nudevista", "xvideo", "xnxx", "xhamster", "xtube", "redtube", "youporn",
            "spankbang", "spankwire", "chaturbate", "stripchat", "bongacams", "cam4.", "camsoda", "cammodels", "livejasmin", "eporner", "tube8", "tnaflix", "empflix",
            "beeg.", "txxx", "nuvid", "drtuber", "4tube", "thisvid", "rule34", "redgifs", "scrolller", "manyvids", "myvidster", "peekvids", "sunporno", "slutload",
            "eroprofile", "erocast", "erome.", "toypics", "behindkink", "murrtube", "nonktube", "zenporn", "brazzers", "onlyfans", "fansly", "motherless", "fapello",
            "nhentai", "hanime", "vporn", "tubegalore", "faphouse", "clips4sale", "keezmovies", "extremetube", "mofosex", "camwhores", "fux.com", "xmovies" };
        // pieces of a yt-dlp extractor name (lower case)
        static readonly string[] KeyTokens = {
            "porn", "xxx", "sexu", "hentai", "jizz", "redtube", "xvideos", "xnxx", "xhamster", "xtube", "spankbang", "spankwire", "chaturbate", "stripchat", "bongacams",
            "cam4", "camsoda", "cammodels", "eporner", "tube8", "tnaflix", "empflix", "beeg", "txxx", "nuvid", "drtuber", "fourtube", "thisvid", "rule34", "redgifs",
            "scrolller", "manyvids", "myvidster", "peekvids", "sunporno", "slutload", "eroprofile", "erocast", "toypics", "behindkink", "murrtube", "nonktube", "zenporn",
            "youporn", "noodlemagazine", "nubiles", "keezmovies", "extremetube", "mofosex", "motherless", "camwhores", "fux" };
        public static bool Host(string host)
        {
            if (string.IsNullOrEmpty(host)) return false;
            host = host.ToLowerInvariant() + ".";
            foreach (var t in HostTokens) if (host.Contains(t)) return true;
            return Regex.IsMatch(host, @"(^|[.-])sex[.-]");     // sex.com, sex-tube.net ... (not "essex", "sussex")
        }
        public static bool Url(string url)
        {
            // the whole address part, including anything before an "@" (so name@host tricks are caught too)
            var m = Regex.Match(url ?? "", @"^[a-z][a-z0-9+.-]*://([^/?#]+)", RegexOptions.IgnoreCase);
            return m.Success && Host(m.Groups[1].Value);
        }
        public static bool Extractor(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            key = key.ToLowerInvariant();
            foreach (var t in KeyTokens) if (key.Contains(t)) return true;
            return false;
        }
    }

    public static class Web
    {
        public static string DriveBase = "https://drive.usercontent.google.com";
        public static string ThumbBase = "https://drive.google.com";
        const string UA = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Safari/537.36";

        public static string DriveId(string url)
        {
            if (!Regex.IsMatch(url, @"^https?://(docs|drive|drive\.usercontent)\.google\.com/", RegexOptions.IgnoreCase)) return null;
            if (url.Contains("/folders/")) return null;
            var m = Regex.Match(url, @"/file/d/([\w-]{10,})"); if (m.Success) return m.Groups[1].Value;
            m = Regex.Match(url, @"[?&]id=([\w-]{10,})"); if (m.Success) return m.Groups[1].Value;
            return null;
        }

        public static string HostOf(string url)
        {
            var m = Regex.Match(url ?? "", @"^[a-z][a-z0-9+.-]*://(?:[^/@]*@)?([^/:?#]+)", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value : url;
        }

        public static CookieContainer LoadCookies(string file)
        {
            var cc = new CookieContainer(); cc.Capacity = 10000; cc.PerDomainCapacity = 1000;
            if (string.IsNullOrEmpty(file) || !File.Exists(file)) return cc;
            foreach (var raw in File.ReadAllLines(file))
            {
                string line = raw.TrimEnd('\r');
                if (line.StartsWith("#HttpOnly_")) line = line.Substring(10);
                else if (line.StartsWith("#") || line.Trim().Length == 0) continue;
                var p = line.Split('\t'); if (p.Length < 7) continue;
                try { var c = new Cookie(p[5], p[6], p[2], p[0]); c.Secure = p[3].ToUpperInvariant() == "TRUE"; cc.Add(c); } catch { }
            }
            return cc;
        }

        static HttpWebRequest Req(string url, CookieContainer cc)
        {
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }
            var r = (HttpWebRequest)WebRequest.Create(url);
            r.Method = "GET"; r.CookieContainer = cc; r.AllowAutoRedirect = true; r.MaximumAutomaticRedirections = 10;
            r.UserAgent = UA; r.Timeout = 30000; r.ReadWriteTimeout = 60000;
            return r;
        }

        static string ReadMax(Stream s, int max)
        {
            var ms = new MemoryStream(); var buf = new byte[8192]; int n;
            while (ms.Length < max && (n = s.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, n);
            return Encoding.UTF8.GetString(ms.ToArray());
        }

        public static string FileNameFrom(string cd)
        {
            if (string.IsNullOrEmpty(cd)) return null;
            var m = Regex.Match(cd, @"filename\*\s*=\s*UTF-8''([^;]+)", RegexOptions.IgnoreCase);
            string n = m.Success ? Uri.UnescapeDataString(m.Groups[1].Value.Trim('"')) : null;
            if (n == null) { m = Regex.Match(cd, @"filename\s*=\s*""?([^"";]+)""?", RegexOptions.IgnoreCase); if (m.Success) n = m.Groups[1].Value; }
            return n == null ? null : Safe(n);
        }
        public static string Safe(string n)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) n = n.Replace(c, '_');
            foreach (char c in "<>:\"/\\|?*") n = n.Replace(c, '_');
            n = n.Trim().TrimEnd('.');
            return n.Length == 0 ? "download" : n;
        }

        // Opens the response that carries the original Drive file (follows the "can't scan for viruses" page).
        // Returns null with info.Kind = signin | quota | noaccess | net. Caller disposes the response.
        public static HttpWebResponse OpenDrive(string id, CookieContainer cc, WebFile info)
        {
            string url = DriveBase + "/download?id=" + Uri.EscapeDataString(id) + "&export=download&confirm=t";
            for (int hop = 0; hop < 3; hop++)
            {
                var req = Req(url, cc); info.Req = req;
                HttpWebResponse resp;
                try { resp = (HttpWebResponse)req.GetResponse(); }
                catch (WebException ex)
                {
                    var er = ex.Response as HttpWebResponse;
                    if (er != null)
                    {
                        int code = (int)er.StatusCode; er.Close();
                        info.Kind = (code == 401 || code == 403) ? "signin" : "noaccess";
                        info.Error = code == 404 ? "File not found, or this Google account has no access" : "Drive refused the file (HTTP " + code + ")";
                    }
                    else { info.Kind = "net"; info.Error = "No connection to Google Drive: " + ex.Message; }
                    return null;
                }
                string ct = (resp.ContentType ?? "").ToLowerInvariant();
                string cd = resp.Headers["Content-Disposition"];
                if (!string.IsNullOrEmpty(cd) || !ct.StartsWith("text/html"))
                {
                    info.Name = FileNameFrom(cd) ?? ("Drive file " + id + ".mp4"); info.Size = resp.ContentLength; info.ContentType = ct;
                    return resp;
                }
                Uri final = resp.ResponseUri; string html;
                using (resp) html = ReadMax(resp.GetResponseStream(), 400000);
                if (final.Host.StartsWith("accounts.") || final.AbsolutePath.Contains("ServiceLogin") || Regex.IsMatch(html, @"<title>[^<]*Sign.in", RegexOptions.IgnoreCase))
                { info.Kind = "signin"; info.Error = "This Drive file needs sign-in"; return null; }
                if (Regex.IsMatch(html, "Too many users|download quota|quota exceeded", RegexOptions.IgnoreCase))
                { info.Kind = "quota"; info.Error = "Drive's download limit for this file was reached - try again later"; return null; }
                var form = Regex.Match(html, @"<form\b[^>]*\bid=""download-form""[^>]*>(.*?)</form>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
                if (form.Success)
                {
                    var am = Regex.Match(form.Value, @"\baction=""([^""]+)""", RegexOptions.IgnoreCase);
                    var q = new StringBuilder();
                    foreach (Match inp in Regex.Matches(form.Groups[1].Value, @"<input\b[^>]*>", RegexOptions.IgnoreCase))
                    {
                        var nm = Regex.Match(inp.Value, @"\bname=""([^""]*)"""); var vm = Regex.Match(inp.Value, @"\bvalue=""([^""]*)""");
                        if (!nm.Success || !Regex.IsMatch(inp.Value, @"type=""hidden""", RegexOptions.IgnoreCase)) continue;
                        q.Append(q.Length == 0 ? "" : "&").Append(Uri.EscapeDataString(WebUtility.HtmlDecode(nm.Groups[1].Value)))
                         .Append('=').Append(Uri.EscapeDataString(vm.Success ? WebUtility.HtmlDecode(vm.Groups[1].Value) : ""));
                    }
                    string action = am.Success ? WebUtility.HtmlDecode(am.Groups[1].Value) : "/download";
                    url = new Uri(final, action).GetLeftPart(UriPartial.Path) + "?" + q;
                    continue;
                }
                info.Kind = "noaccess"; info.Error = "Drive showed a page instead of the file (no access, or not a file link)";
                return null;
            }
            info.Kind = "noaccess"; info.Error = "Drive kept asking for confirmation"; return null;
        }

        // Size of a direct media link (-1 if it is not a plain media file).
        public static long DirectSize(string url)
        {
            try
            {
                var r = Req(url, new CookieContainer());
                using (var resp = (HttpWebResponse)r.GetResponse())
                {
                    string ct = (resp.ContentType ?? "").ToLowerInvariant();
                    long len = resp.ContentLength;
                    r.Abort();
                    if (ct.StartsWith("video/") || ct.StartsWith("audio/") || ct.Contains("octet-stream")) return len;
                }
            }
            catch { }
            return -1;
        }

        public static byte[] DriveThumb(string id, CookieContainer cc)
        {
            try
            {
                var r = Req(ThumbBase + "/thumbnail?id=" + Uri.EscapeDataString(id) + "&sz=w320", cc);
                using (var resp = (HttpWebResponse)r.GetResponse())
                {
                    if (!(resp.ContentType ?? "").StartsWith("image/")) return null;
                    var ms = new MemoryStream(); resp.GetResponseStream().CopyTo(ms); return ms.ToArray();
                }
            }
            catch { return null; }
        }
    }

    // ------------------------------------------------------------------ small picture helpers
}
