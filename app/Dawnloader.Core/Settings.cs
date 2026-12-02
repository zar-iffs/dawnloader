// Remembered choices (same key=value file format as the Windows version, so settings carry over).
using System;
using System.Collections.Generic;
using System.IO;

namespace Dawnloader.Core
{
    public class Settings
    {
        public string OutDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Path.Combine("Downloads", "Dawnloader"));
        public bool Audio;
        public int Quality = 3, Container, AFmt, ABr, Cookies;      // positions in the drop-down lists
        public string CookieFile = "";
        public bool Subs, Thumb = true, Catch, SplitChapters;
        public string Skin = "";
        public bool AutoUpdateCheck = true;   // at start, at most once a day, ask GitHub for the newest version number (never downloads by itself)
        public string LastUpdateCheck = "";   // yyyy-MM-dd of the last start check
        public int Zoom;   // window size in percent; 0 = automatic (smaller on a short screen)
        // "Exact" clip cutting is deliberately NOT stored: it starts off every run

        // same file name as the Windows classic version. (Classic keeps its file next to its script; the first start here picks that one up if it sits next to this program.)
        public static string FilePath { get { return Path.Combine(Platform.DataDir, "dawnloader-settings.txt"); } }
        static IEnumerable<string> OlderFiles()
        {
            yield return Path.Combine(Platform.DataDir, "settings.txt");                 // the name the early previews used
            yield return Path.Combine(AppContext.BaseDirectory, "dawnloader-settings.txt");   // classic, when unpacked in the same folder
        }
        static readonly HashSet<string> Known = new HashSet<string> { "OutDir", "Mode", "Quality", "Container", "AFmt", "ABr", "Cookies", "CookieFile", "Subs", "Thumb", "Catch", "Skin", "Zoom", "Chapters", "UpdateCheck", "LastUpdateCheck" };
        Dictionary<string, string> other = new Dictionary<string, string>();   // keys another version wrote: kept when we save

        public static Settings Load(string path = null)
        {
            var s = new Settings(); var d = new Dictionary<string, string>();
            string from = path ?? FilePath;
            if (path == null && !File.Exists(from)) foreach (var o in OlderFiles()) if (File.Exists(o)) { from = o; break; }
            try { foreach (var line in File.ReadAllLines(from)) { int i = line.IndexOf('='); if (i > 0) d[line.Substring(0, i)] = line.Substring(i + 1); } } catch { }
            foreach (var kv in d) if (!Known.Contains(kv.Key)) s.other[kv.Key] = kv.Value;
            string v;
            if (d.TryGetValue("OutDir", out v) && v.Length > 0) s.OutDir = v;
            s.Audio = d.TryGetValue("Mode", out v) && v == "Audio";
            s.Quality = Idx(d, "Quality", 3); s.Container = Idx(d, "Container", 0); s.AFmt = Idx(d, "AFmt", 0); s.ABr = Idx(d, "ABr", 0); s.Cookies = Idx(d, "Cookies", 0);
            if (d.TryGetValue("CookieFile", out v)) s.CookieFile = v;
            if (s.Cookies == 5 && !File.Exists(s.CookieFile)) s.Cookies = 0;
            s.Subs = d.TryGetValue("Subs", out v) && v == "1";
            s.Thumb = !d.TryGetValue("Thumb", out v) || v == "1";
            s.Catch = d.TryGetValue("Catch", out v) && v == "1";
            if (d.TryGetValue("Skin", out v)) s.Skin = v;
            int z; if (d.TryGetValue("Zoom", out v) && int.TryParse(v, out z) && z >= 70 && z <= 150) s.Zoom = z;
            s.SplitChapters = d.TryGetValue("Chapters", out v) && v == "1";
            s.AutoUpdateCheck = !d.TryGetValue("UpdateCheck", out v) || v != "0";
            if (d.TryGetValue("LastUpdateCheck", out v)) s.LastUpdateCheck = v;
            return s;
        }

        static int Idx(Dictionary<string, string> d, string key, int def)
        {
            string v; int i;
            return d.TryGetValue(key, out v) && int.TryParse(v, out i) && i >= 0 && i <= 6 ? i : def;
        }

        public void Save(string path = null)
        {
            try
            {
                string p = path ?? FilePath; Directory.CreateDirectory(Path.GetDirectoryName(p));
                var lines = new List<string> {
                    "OutDir=" + OutDir, "Mode=" + (Audio ? "Audio" : "Video"), "Quality=" + Quality, "Container=" + Container, "AFmt=" + AFmt, "ABr=" + ABr,
                    "Cookies=" + Cookies, "CookieFile=" + CookieFile, "Subs=" + (Subs ? 1 : 0), "Thumb=" + (Thumb ? 1 : 0), "Catch=" + (Catch ? 1 : 0), "Skin=" + Skin, "Zoom=" + Zoom, "Chapters=" + (SplitChapters ? 1 : 0),
                    "UpdateCheck=" + (AutoUpdateCheck ? 1 : 0), "LastUpdateCheck=" + LastUpdateCheck };
                foreach (var kv in other) lines.Add(kv.Key + "=" + kv.Value);
                string tmp = p + "." + Environment.ProcessId + ".tmp";   // write beside it, then swap in: a crash never leaves half a file
                try { File.WriteAllLines(tmp, lines); File.Move(tmp, p, true); }
                finally { try { if (File.Exists(tmp)) File.Delete(tmp); } catch { } }
            }
            catch { }
        }

        static readonly int[] Heights = { 0, 2160, 1440, 1080, 720, 480, 360 };
        public Opts ToOpts()
        {
            var o = new Opts();
            o.Video = !Audio; o.Height = Heights[Math.Max(0, Math.Min(Heights.Length - 1, Quality))];
            o.Container = new[] { "mp4", "mkv", "webm" }[Math.Max(0, Math.Min(2, Container))];
            o.AFmt = new[] { "mp3", "m4a", "opus", "flac", "wav", "best" }[Math.Max(0, Math.Min(5, AFmt))];
            o.ABr = new[] { "0", "320K", "192K", "128K" }[Math.Max(0, Math.Min(3, ABr))];
            o.Subs = Subs; o.Thumb = Thumb; o.SplitChapters = SplitChapters;
            o.Cookies = new[] { "", "firefox", "edge", "chrome", "brave", "file" }[Math.Max(0, Math.Min(5, Cookies))];
            o.CookieFile = CookieFile;
            return o;
        }
    }
}
