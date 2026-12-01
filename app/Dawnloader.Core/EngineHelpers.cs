// Pure helpers used by the Engine (moved unchanged from the Windows app).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Dawnloader.Core
{
    public partial class Engine
    {
        static string CleanUrl(string u)
        {
            u = u.Trim();
            u = Regex.Replace(u, @"([?&])si=[^&]*&?", "$1");
            return u.TrimEnd('?', '&');
        }
        static bool IsPurePlaylist(string u) { return Regex.IsMatch(u, @"tiktok\.com/@[\w.-]+/?(\?|$)", RegexOptions.IgnoreCase) || (u.Contains("list=") && !u.Contains("v=") && !u.Contains("youtu.be/") && !u.Contains("/shorts/")) || u.Contains("/drive/folders/") || u.Contains("/drive/u/"); }
        static string KindOf(string u)
        {
            if (Regex.IsMatch(u, @"^https?://([\w-]+\.)?(youtube\.com|youtu\.be|youtube-nocookie\.com)/", RegexOptions.IgnoreCase)) return "youtube";
            if (Web.DriveId(u) != null) return "drive";
            return "other";
        }

        // links worth catching from the clipboard: video sites and direct media files (never adult sites)
        public static bool Catchable(string u)
        {
            if (Adult.Url(u)) return false;
            if (KindOf(u) != "other") return true;
            return Regex.IsMatch(u, @"^https?://([\w-]+\.)*(tiktok\.com|instagram\.com|facebook\.com|fb\.watch|x\.com|twitter\.com|vimeo\.com|dailymotion\.com|reddit\.com|redd\.it|twitch\.tv|soundcloud\.com|bilibili\.com|threads\.net|bsky\.app|pinterest\.com|streamable\.com|rumble\.com|kick\.com|9gag\.com|ted\.com|bandcamp\.com|mixcloud\.com)/", RegexOptions.IgnoreCase)
                || Regex.IsMatch(u, @"\.(mp4|m4v|mkv|webm|mov|mp3|m4a|m3u8)([?#].*)?$", RegexOptions.IgnoreCase);
        }

        // video links found in any text (clipboard): cleaned, without trailing punctuation, no repeats
        public static List<string> CatchableIn(string text)
        {
            var l = new List<string>();
            foreach (Match m in Regex.Matches(text ?? "", @"https?://[^\s""'<>]+"))
            {
                string u = CleanUrl(m.Value.TrimEnd('.', ',', ')', ']'));
                if (Catchable(u) && !l.Contains(u)) l.Add(u);
            }
            return l;
        }

        public static bool InPlaylist(Item it) { return it.Kind == "youtube" && Regex.IsMatch(it.Url, @"[?&]list=[\w-]+") && !IsPurePlaylist(it.Url); }
        public static bool IsMix(string u) { return Regex.IsMatch(u, @"[?&]list=RD"); }

        static string SiteName(string ex, string dom)
        {
            switch (ex.ToLowerInvariant())
            {
                case "tiktok": case "tiktokvm": return "TikTok";
                case "instagram": case "instagramstory": case "instagramios": return "Instagram";
                case "facebook": case "facebookreel": return "Facebook";
                case "twitter": return "X / Twitter";
            }
            return dom != "" ? dom : ex;
        }

        static bool NeedsSignIn(string s, Item it)
        {
            if (Regex.IsMatch(s, @"not a bot|sign in|sign-in|log ?in|logged.in|cookies|Private video|members-only|Join this channel|confirm your age|age.restricted|inappropriate|account|registered users|rate-limit|private account|only available for", RegexOptions.IgnoreCase)) return true;
            return it.Kind != "youtube" && Regex.IsMatch(s, @"HTTP Error (40[13]|429)");
        }

        static bool IsDrm(string s, string url)
        {
            if (Regex.IsMatch(s ?? "", @"\bDRM\b|copy.?protect|Widevine|PlayReady", RegexOptions.IgnoreCase)) return true;
            return Regex.IsMatch(url ?? "", @"^https?://([\w-]+\.)*(netflix\.com|disneyplus\.com|hotstar\.com|primevideo\.com|max\.com|hbomax\.com|open\.spotify\.com|music\.apple\.com|tv\.apple\.com|viu\.com|iq\.com|astrogo\.astro\.com\.my|sooka\.my|hulu\.com|paramountplus\.com|peacocktv\.com|crunchyroll\.com)/", RegexOptions.IgnoreCase)
                && Regex.IsMatch(s ?? "", "Unsupported URL|DRM|not supported|No video", RegexOptions.IgnoreCase);
        }

        // which fix-it button suits this error
        string ActionFor(string s, Item it)
        {
            s = s ?? "";
            if (IsDrm(s, it.Url)) return "";
            if (NeedsSignIn(s, it)) return Options().Cookies == "" ? "firefox" : "";
            if (Regex.IsMatch(s, "HTTP Error 403|Requested format is not available|Sign in to confirm|nsig|signature|player", RegexOptions.IgnoreCase) && it.Kind == "youtube") return "update";
            if (Regex.IsMatch(s, "Unsupported URL|No video formats found|no video in this post|There is no video|No video could be found", RegexOptions.IgnoreCase)) return "";
            if (Regex.IsMatch(s, "unavailable|removed|terminated|does not exist|Private video|HTTP Error 404", RegexOptions.IgnoreCase)) return "";
            return "retry";
        }

        static string Friendly(string s, int max)
        {
            if (IsDrm(s, "")) return "Copy-protected (DRM)";
            if (Regex.IsMatch(s, "not a bot", RegexOptions.IgnoreCase)) return "Needs sign-in: set Sign-in to Firefox";
            if (Regex.IsMatch(s, "Private video", RegexOptions.IgnoreCase)) return "Private video";
            if (Regex.IsMatch(s, "HTTP Error 403", RegexOptions.IgnoreCase)) return "Blocked by YouTube (403)";
            if (Regex.IsMatch(s, "age", RegexOptions.None) && Regex.IsMatch(s, "confirm your age|age-restricted|inappropriate", RegexOptions.IgnoreCase)) return "Age-restricted: needs Sign-in";
            if (Regex.IsMatch(s, "members-only|Join this channel", RegexOptions.IgnoreCase)) return "Members-only video";
            if (Regex.IsMatch(s, "unavailable|removed|terminated|does not exist", RegexOptions.IgnoreCase)) return "Video unavailable";
            if (Regex.IsMatch(s, "Unsupported URL", RegexOptions.IgnoreCase)) return "Not a supported link";
            if (Regex.IsMatch(s, "IP address is blocked|not available in your (country|region)|geo.?restrict", RegexOptions.IgnoreCase)) return "Blocked in your country / network";
            if (Regex.IsMatch(s, "rate-limit|login required|registered users|log in|logged.in", RegexOptions.IgnoreCase)) return "Needs sign-in - set Sign-in";
            if (Regex.IsMatch(s, "No video formats found|no video in this post|There is no video|No video could be found", RegexOptions.IgnoreCase)) return "No video in this post";
            if (Regex.IsMatch(s, "HTTP Error 429|Too Many Requests", RegexOptions.IgnoreCase)) return "Limited by site - set Sign-in";
            if (Regex.IsMatch(s, "HTTP Error 404", RegexOptions.IgnoreCase)) return "Not found - check the link";
            if (Regex.IsMatch(s, "getaddrinfo|timed out|Connection|Network is unreachable", RegexOptions.IgnoreCase)) return "Network problem - check internet";
            s = Regex.Replace(s, @"^\[[^\]]+\]\s*[\w-]+:\s*", "");
            return s.Length > max ? s.Substring(0, max - 2) + "..." : s;
        }

        static string FirstJsonLine(string output, char start)
        {
            foreach (var l in output.Split('\n')) { var t = l.Trim(); if (t.Length > 1 && t[0] == start) return t; }
            return null;
        }
        static string ErrorText(string output)
        {
            foreach (var l in output.Split('\n')) if (l.StartsWith("ERROR:")) return Regex.Replace(l.Substring(6).Trim(), @"^\[[^\]]+\]\s*[\w-]+:\s*", "");
            return "Could not read this link.";
        }
        static string Str(Dictionary<string, object> d, string k, string def) { object v; return d.TryGetValue(k, out v) && v != null ? v.ToString() : def; }
        static double Num(Dictionary<string, object> d, string k)
        {
            object v; if (!d.TryGetValue(k, out v) || v == null) return 0;
            try { return Convert.ToDouble(v, CultureInfo.InvariantCulture); } catch { return 0; }
        }


        static string Clock(double sec) { return sec <= 0 ? "0:00" : Fmtx.Dur(sec); }
        static string Stamp(double sec)     // file-name safe: 1m05s, 1h02m03s
        {
            var t = TimeSpan.FromSeconds(Math.Round(Math.Max(0, sec)));
            return t.TotalHours >= 1 ? string.Format("{0}h{1:00}m{2:00}s", (int)t.TotalHours, t.Minutes, t.Seconds) : string.Format("{0}m{1:00}s", t.Minutes, t.Seconds);
        }


        // keeps only the subtitle lines that overlap [start,end] and moves them so the clip begins at 0:00
        static bool CutSrt(string src, string dst, double start, double end)
        {
            string text = File.ReadAllText(src, Encoding.UTF8).Replace("\r\n", "\n").Replace('\r', '\n');
            var sb = new StringBuilder(); int n = 0;
            foreach (string block in Regex.Split(text.Trim('\uFEFF', '\n'), "\n\n+"))
            {
                Match m = Regex.Match(block, @"(\d+):(\d+):(\d+)[,.](\d+)\s*-->\s*(\d+):(\d+):(\d+)[,.](\d+)[^\n]*\n([\s\S]+)$");
                if (!m.Success) continue;
                double a = SrtSec(m, 1) - start, b = SrtSec(m, 5) - start, len = end - start;
                if (b <= 0 || a >= len) continue;
                if (a < 0) a = 0; if (b > len) b = len;
                sb.Append(++n).Append('\n').Append(SrtStamp(a)).Append(" --> ").Append(SrtStamp(b)).Append('\n').Append(m.Groups[9].Value.TrimEnd()).Append("\n\n");
            }
            if (n == 0) return false;
            File.WriteAllText(dst, sb.ToString(), new UTF8Encoding(false));
            return true;
        }
        static double SrtSec(Match m, int g)
        {
            string ms = m.Groups[g + 3].Value.PadRight(3, '0').Substring(0, 3);
            return int.Parse(m.Groups[g].Value) * 3600 + int.Parse(m.Groups[g + 1].Value) * 60 + int.Parse(m.Groups[g + 2].Value) + int.Parse(ms) / 1000.0;
        }
        static string SrtStamp(double t)
        {
            long ms = (long)Math.Round(t * 1000); long h = ms / 3600000; ms -= h * 3600000; long mi = ms / 60000; ms -= mi * 60000; long se = ms / 1000; ms -= se * 1000;
            return h.ToString("00") + ":" + mi.ToString("00") + ":" + se.ToString("00") + "," + ms.ToString("000");
        }

        // removes a temporary folder, retrying for a few seconds in case Windows (antivirus, a closing ffmpeg) still holds a file. Returns null when gone.
        static string DeleteTmp(string dir)
        {
            string err = null;
            for (int i = 0; i < 12; i++)
            {
                try
                {
                    if (!Directory.Exists(dir)) return null;
                    foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories)) { try { File.SetAttributes(f, FileAttributes.Normal); } catch { } }
                    Directory.Delete(dir, true);
                    return null;
                }
                catch (Exception ex) { err = ex.Message; }
                Thread.Sleep(500);
            }
            return Directory.Exists(dir) ? err : null;
        }

    }
}
