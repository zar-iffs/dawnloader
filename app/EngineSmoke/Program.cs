// Headless check of the shared Engine: Engine.exe <outdir> <url> [url...]  (needs yt-dlp + ffmpeg; aria2c optional)
// Runs the engine on a single "UI" thread exactly like a window would, prints every row change, exits when idle.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Dawnloader.Core;

static class P
{
    static readonly BlockingCollection<Action> q = new BlockingCollection<Action>();
    static int Main(string[] a)
    {
        if (a[0] == "--install")   // real download of the helper tools into XDG_DATA_HOME (Linux test of the installer)
        {
            var inst = new ToolInstaller(act => q.Add(act));
            inst.Log += l => Console.WriteLine("  " + l); bool fin = false; int lastPct = -1;
            inst.Progress += (v, t) => { int pc = (int)(v * 100); if (pc / 20 != lastPct / 20) { lastPct = pc; Console.WriteLine("  .. " + pc + "% " + t); } };
            var todo = ToolInstaller.Packages(true, true, true, false); Console.WriteLine("installing into " + Platform.ToolsDir);
            inst.Run(todo, f => { foreach (var x in f) Console.WriteLine("FAILED: " + x); fin = true; });
            while (!fin) { Action act; if (q.TryTake(out act, 200)) act(); }
            foreach (var n2 in new[] { "yt-dlp", "ffmpeg", "ffprobe", "deno" }) Console.WriteLine(n2 + ": " + (File.Exists(Path.Combine(Platform.ToolsDir, n2)) ? "present" : "MISSING"));
            return 0;
        }
        string outDir = a[0]; var urls = new List<string>(); for (int i = 1; i < a.Length; i++) urls.Add(a[i]);
        var db = Environment.GetEnvironmentVariable("YTD_DRIVE_BASE"); if (!string.IsNullOrEmpty(db)) { Web.DriveBase = db; Web.ThumbBase = db; }
        var e = new Engine(act => q.Add(act));
        e.OutDirSource = () => outDir;
        e.Options = () => new Opts { Video = Environment.GetEnvironmentVariable("SMOKE_AUDIO") == null, Container = "mp4", Height = 0, AFmt = "mp3", ABr = "0", Thumb = false, ClipExact = Environment.GetEnvironmentVariable("SMOKE_EXACT") == "1" };
        e.FindTools(AppContext.BaseDirectory);
        Console.WriteLine("tools: yt-dlp=" + e.YtDlp + " ffmpeg=" + e.Ffmpeg + " aria2=" + e.Aria2);
        var last = new Dictionary<Item, string>();
        e.Changed += it => { string s = it.TitleText + " | " + it.LenText + " | " + it.SizeText + " | " + it.Status; string o; if (!last.TryGetValue(it, out o) || o != s) { last[it] = s; Console.WriteLine("  row: " + s); } };
        e.Status += (t, k) => Console.WriteLine("status[" + k + "]: " + t);
        e.NeedTools += t => Console.WriteLine("NEED TOOLS: " + t);
        e.Log += l => { if (l.StartsWith(">") || l.StartsWith("---") || l.StartsWith("Blocked")) Console.WriteLine("  log: " + (l.Length > 150 ? l.Substring(0, 150) : l)); };
        e.SetLinks(urls);
        var sw = Stopwatch.StartNew(); bool started = false;
        while (sw.Elapsed.TotalSeconds < 120)
        {
            Action act; if (q.TryTake(out act, 200)) act();
            bool checking = false; foreach (var it in e.Items) if (it.State < 2) checking = true;
            if (!started && !checking) { started = true; var cl = Environment.GetEnvironmentVariable("SMOKE_CLIP"); if (cl != null) { var pp = cl.Split('-'); foreach (var it in e.Items) { it.ClipStart = double.Parse(pp[0]); it.ClipEnd = double.Parse(pp[1]); e.Recompute(it); } } Console.WriteLine("-- all checked, starting"); e.StartDownloads(); }
            if (started && !e.Busy && q.Count == 0) break;
        }
        foreach (var it in e.Items) Console.WriteLine("FINAL: " + it.Status + " :: " + it.Url);
        return 0;
    }
}
