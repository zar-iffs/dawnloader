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
        public bool Subs, Thumb = true, Catch, AutoUpdate = true;
        public string Skin = "";
        // "Exact" clip cutting is deliberately NOT stored: it starts off every run

        public static string FilePath { get { return Path.Combine(Platform.DataDir, "settings.txt"); } }

        public static Settings Load(string path = null)
        {
            var s = new Settings(); var d = new Dictionary<string, string>();
            try { foreach (var line in File.ReadAllLines(path ?? FilePath)) { int i = line.IndexOf('='); if (i > 0) d[line.Substring(0, i)] = line.Substring(i + 1); } } catch { }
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
            if (d.TryGetValue("AutoUpdate", out v)) s.AutoUpdate = v != "0";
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
                File.WriteAllLines(p, new[] {
                    "OutDir=" + OutDir, "Mode=" + (Audio ? "Audio" : "Video"), "Quality=" + Quality, "Container=" + Container, "AFmt=" + AFmt, "ABr=" + ABr,
                    "Cookies=" + Cookies, "CookieFile=" + CookieFile, "Subs=" + (Subs ? 1 : 0), "Thumb=" + (Thumb ? 1 : 0), "Catch=" + (Catch ? 1 : 0), "Skin=" + Skin, "AutoUpdate=" + (AutoUpdate ? 1 : 0) });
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
            o.Subs = Subs; o.Thumb = Thumb;
            o.Cookies = new[] { "", "firefox", "edge", "chrome", "brave", "file" }[Math.Max(0, Math.Min(5, Cookies))];
            o.CookieFile = CookieFile;
            return o;
        }
    }
}
