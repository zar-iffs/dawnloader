using System;
using System.Globalization;

namespace Dawnloader.Core
{
    // text formatting shared by the engine and the window
    public static class Fmtx
    {
        public static string Bytes(double b)
        {
            if (b < 0) return "?";
            if (b >= 1e9) return (b / 1073741824.0).ToString(b >= 1e11 ? "0" : "0.0", CultureInfo.InvariantCulture) + " GB";
            if (b >= 1e6) return (b / 1048576.0).ToString("0", CultureInfo.InvariantCulture) + " MB";
            if (b >= 1e3) return (b / 1024.0).ToString("0", CultureInfo.InvariantCulture) + " KB";
            return ((int)b) + " B";
        }
        // "1.2GiB", "345KiB", "~ 1.20GiB", "5.00MiB/s", "0B" -> bytes; 0 if it isn't a size
        public static double ParseSize(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return 0;
            var m = System.Text.RegularExpressions.Regex.Match(s, @"([\d.]+)\s*([KMGT]?)(i?)B", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (!m.Success) return 0;
            double v; if (!double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return 0;
            string unit = m.Groups[2].Value.ToUpperInvariant(); int p = unit == "" ? 0 : "KMGT".IndexOf(unit[0]) + 1;
            return v * Math.Pow(m.Groups[3].Value != "" ? 1024 : 1000, p);
        }
        // seconds -> "45 s", "7 min", "1 h 05 min"
        public static string Eta(double sec)
        {
            if (sec < 0) return "";
            if (sec < 90) return Math.Max(1, (int)Math.Round(sec)) + " s";
            if (sec < 3600) return (int)Math.Round(sec / 60) + " min";
            int m = (int)Math.Round(sec / 60); return (m / 60) + " h " + (m % 60).ToString("00") + " min";
        }
        // "1:30", "1:02:03", "2m5s", "45" -> seconds; -1 if it isn't a time
        public static double ParseTime(string s)
        {
            s = (s ?? "").Trim().ToLowerInvariant();
            if (s == "") return -1;
            var m = System.Text.RegularExpressions.Regex.Match(s, @"^(?:(\d+)h)?\s*(?:(\d+)m)?\s*(?:(\d+(?:\.\d+)?)s)?$");
            if (m.Success && m.Value != "" && (m.Groups[1].Success || m.Groups[2].Success || m.Groups[3].Success))
                return (m.Groups[1].Success ? int.Parse(m.Groups[1].Value) * 3600 : 0) + (m.Groups[2].Success ? int.Parse(m.Groups[2].Value) * 60 : 0) +
                       (m.Groups[3].Success ? double.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture) : 0);
            var parts = s.Split(':'); if (parts.Length > 3) return -1;
            double tot = 0;
            for (int i = 0; i < parts.Length; i++)
            {
                double v; if (!double.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v) || v < 0) return -1;
                if (i > 0 && v >= 60) return -1;
                tot = tot * 60 + v;
            }
            return tot;
        }

        public static string Dur(double s)
        {
            if (s <= 0) return "";
            var t = TimeSpan.FromSeconds(Math.Round(s));
            return t.TotalHours >= 1 ? string.Format("{0}:{1:00}:{2:00}", (int)t.TotalHours, t.Minutes, t.Seconds)
                                     : string.Format("{0}:{1:00}", t.Minutes, t.Seconds);
        }
    }
}
