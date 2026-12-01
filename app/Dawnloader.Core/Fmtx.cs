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
        public static string Dur(double s)
        {
            if (s <= 0) return "";
            var t = TimeSpan.FromSeconds(Math.Round(s));
            return t.TotalHours >= 1 ? string.Format("{0}:{1:00}:{2:00}", (int)t.TotalHours, t.Minutes, t.Seconds)
                                     : string.Format("{0}:{1:00}", t.Minutes, t.Seconds);
        }
    }
}
