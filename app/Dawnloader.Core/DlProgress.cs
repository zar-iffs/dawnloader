using System;
using System.Globalization;

namespace Dawnloader.Core
{
    // One progress and one time left for everything a video needs (the picture and the sound are two files that come one after the other),
    // weighted by size, so the bar does not jump to 50 % when the small file starts and the time left does not start over.
    public class DlProgress
    {
        public int PartsTotal = 1, PartIdx = 1;
        double done, cur, estTotal = -1, speed;

        public void Reset(double estimatedTotalBytes, int parts)
        {
            done = 0; cur = 0; speed = 0; PartIdx = 1; PartsTotal = Math.Max(1, parts); estTotal = estimatedTotalBytes;
        }
        public void NextPart() { done += cur; cur = 0; PartIdx++; }

        // pct 0-100 of the file being downloaded now; curTotalBytes its size (0 if the downloader does not say); bytesPerSec its speed (0 if not known)
        double lastPct;
        public void Sample(double pct, double curTotalBytes, double bytesPerSec)
        {
            lastPct = Math.Max(0, Math.Min(100, pct)); cur = curTotalBytes > 0 ? curTotalBytes : 0;
            if (bytesPerSec > 0) speed = speed <= 0 ? bytesPerSec : 0.8 * speed + 0.2 * bytesPerSec;
        }

        double Total()
        {
            double t = done + cur;
            if (PartIdx < PartsTotal && estTotal > t) t = estTotal;   // the files still to come, as far as the list's size estimate says
            return t;
        }
        // 0..1 over all the files of this video
        public double Fraction
        {
            get
            {
                if (cur <= 0 || Total() <= 0) return Math.Min(1, ((PartIdx - 1) + lastPct / 100.0) / PartsTotal);   // sizes unknown: every file counts the same
                return Math.Min(1, (done + cur * lastPct / 100.0) / Total());
            }
        }
        // seconds left for everything, or -1 when it cannot be told yet
        public double EtaSeconds
        {
            get
            {
                if (cur <= 0 || speed <= 0) return -1;
                double left = Total() - (done + cur * lastPct / 100.0);
                return left <= 0 ? 0 : left / speed;
            }
        }
    }
}
