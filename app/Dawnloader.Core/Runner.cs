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
    public class Runner
    {
        Process p; readonly Action<Action> ui; public bool Killed;
        public event Action<string> Line;
        public event Action<int> Exited;
        public Runner(Action<Action> ui) { this.ui = ui; }   // ui: runs a callback on the window's thread

        public void Start(string exe, List<string> args, string pathEnv)
        {
            var psi = new ProcessStartInfo(exe);
            var sb = new StringBuilder();
            foreach (var a in args) { if (sb.Length > 0) sb.Append(' '); sb.Append(Quote(a)); }
            psi.Arguments = sb.ToString();
            psi.UseShellExecute = false; psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = Encoding.UTF8; psi.StandardErrorEncoding = Encoding.UTF8;
            psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
            psi.EnvironmentVariables["PYTHONUTF8"] = "1";
            psi.EnvironmentVariables["PYTHONUNBUFFERED"] = "1";
            if (pathEnv != null) psi.EnvironmentVariables["PATH"] = pathEnv;
            p = new Process(); p.StartInfo = psi;
            var outEof = new ManualResetEvent(false); var errEof = new ManualResetEvent(false);
            p.OutputDataReceived += (s, e) => { if (e.Data != null) Post(e.Data); else outEof.Set(); };
            p.ErrorDataReceived += (s, e) => { if (e.Data != null) Post(e.Data); else errEof.Set(); };
            p.Start(); p.BeginOutputReadLine(); p.BeginErrorReadLine();
            var proc = p;
            var th = new Thread(() =>
            {
                int code = -1;
                try { proc.WaitForExit(); code = proc.ExitCode; } catch { }
                outEof.WaitOne(10000); errEof.WaitOne(10000);   // all lines are posted before Exited
                try { ui(() => { if (Exited != null) Exited(code); }); } catch { }
            });
            th.IsBackground = true; th.Start();
        }

        void Post(string s) { try { ui(() => { if (Line != null) Line(s); }); } catch { } }

        public void Kill()
        {
            Killed = true;
            try
            {
                if (p == null || p.HasExited) return;
                Platform.KillTree(p);
            }
            catch { }
        }

        public static string Quote(string s)
        {
            if (s.Length > 0 && s.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return s;
            s = Regex.Replace(s, @"(\\*)""", "$1$1\\\"");
            s = Regex.Replace(s, @"(\\+)$", "$1$1");
            return "\"" + s + "\"";
        }
    }

    // ------------------------------------------------------------------ data
}
