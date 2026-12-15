using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Avalonia.Threading;

namespace Dawnloader.Tests
{
    // test surroundings: which helper tools the app sees, a throwaway settings folder, waiting for background work
    static class Fake
    {
        // the sandbox's fake yt-dlp/ffmpeg (map test links to local info files, then run the real yt-dlp)
        public const string FakeBin = "/home/claude/app/fakebin";

        public static string NewDir(string tag)
        {
            string d = Path.Combine(Path.GetTempPath(), "dawn-test-" + tag + "-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(d); return d;
        }

        // tools = folder searched for yt-dlp/ffmpeg/deno/aria2c (only that folder); data = settings + history folder
        public static string Setup(string tools)
        {
            if (tools == FakeBin && !File.Exists(Path.Combine(FakeBin, "yt-dlp"))) throw new Exception("sandbox fake yt-dlp missing: " + FakeBin);
            Dawnloader.Core.Engine.UseSections = true;   // the range route is off in the app but still tested
            Environment.SetEnvironmentVariable("DAWNLOADER_TOOL_PATH", tools);
            Environment.SetEnvironmentVariable("DAWNLOADER_NO_UPDATE_CHECK", "1");   // tests that want the start check turn it back on
            string data = NewDir("data");
            Environment.SetEnvironmentVariable("XDG_DATA_HOME", data);
            return data;
        }

        public static bool Wait(Func<bool> cond, double seconds)
        {
            var sw = Stopwatch.StartNew();
            while (sw.Elapsed.TotalSeconds < seconds)
            {
                Dispatcher.UIThread.RunJobs();
                if (cond()) return true;
                Thread.Sleep(25);
            }
            Dispatcher.UIThread.RunJobs();
            return cond();
        }

        // the sandbox's local media server the fake videos download from (port 8765, files in /home/claude/sim/media)
        public static void MediaServer()
        {
            if (PortOpen(8765)) return;
            Process.Start(new ProcessStartInfo("setsid", "python3 /home/claude/t2/media8765.py") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true });
            var sw = Stopwatch.StartNew();
            while (!PortOpen(8765) && sw.Elapsed.TotalSeconds < 10) Thread.Sleep(100);
            if (!PortOpen(8765)) throw new Exception("media server did not start");
        }
        static bool PortOpen(int port)
        {
            try { using (var c = new System.Net.Sockets.TcpClient()) { c.Connect("127.0.0.1", port); return true; } } catch { return false; }
        }

        // processes started by this test run that are still alive
        public static string Children()
        {
            var p = Process.Start(new ProcessStartInfo("pgrep", "-a -P " + Environment.ProcessId) { RedirectStandardOutput = true, UseShellExecute = false });
            string s = p.StandardOutput.ReadToEnd(); p.WaitForExit(); return s.Trim();
        }
    }
}
