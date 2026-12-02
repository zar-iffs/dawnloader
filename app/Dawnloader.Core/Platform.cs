// Everything that differs between Windows, macOS and Linux lives here, so the rest of the app never asks "which system is this?".
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace Dawnloader.Core
{
    public enum OS { Windows, Mac, Linux }

    public static class Platform
    {
        public static readonly OS Current =
            RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? OS.Windows :
            RuntimeInformation.IsOSPlatform(OSPlatform.OSX) ? OS.Mac : OS.Linux;

        public static bool IsWindows { get { return Current == OS.Windows; } }

        static string Home { get { return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); } }

        // where settings, download history and the helper tools Dawnloader installs itself are kept
        public static string DataDir
        {
            get
            {
                string d;
                switch (Current)
                {
                    case OS.Windows: d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Dawnloader"); break;
                    case OS.Mac: d = Path.Combine(Home, "Library", "Application Support", "Dawnloader"); break;
                    default:
                        string x = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
                        d = Path.Combine(string.IsNullOrEmpty(x) ? Path.Combine(Home, ".local", "share") : x, "Dawnloader"); break;
                }
                return d;
            }
        }
        // a folder for short-lived private files (browser sign-in copies): only this user can open it, unlike the shared /tmp on Linux
        public static string PrivateTempDir()
        {
            string d = Path.Combine(DataDir, "tmp");
            Directory.CreateDirectory(d);
            if (!IsWindows) { try { File.SetUnixFileMode(d, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute); } catch { } }
            return d;
        }
        public static string ToolsDir { get { return Path.Combine(DataDir, "tools"); } }

        public static string DefaultDownloads
        {
            get
            {
                string d = Path.Combine(Home, "Downloads");
                return Directory.Exists(d) ? d : Home;
            }
        }

        // folders searched for yt-dlp, ffmpeg, deno and aria2c, in order (first match wins)
        public static List<string> ToolSearchPath(string appDir)
        {
            var l = new List<string>();
            string only = Environment.GetEnvironmentVariable("DAWNLOADER_TOOL_PATH");   // for testing only: search just these folders
            if (!string.IsNullOrEmpty(only)) { Split(only, l); return l; }
            if (!string.IsNullOrEmpty(appDir)) l.Add(appDir);
            l.Add(ToolsDir);
            if (IsWindows)
            {
                string la = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                l.Add(Path.Combine(la, "Microsoft", "WinGet", "Links"));
                foreach (var t in new[] { EnvironmentVariableTarget.Machine, EnvironmentVariableTarget.User })
                    try { Split(Environment.GetEnvironmentVariable("Path", t), l); } catch { }
            }
            else
            {
                // apps started from the Mac Dock or a Linux menu get a short PATH, so add the usual install places
                l.Add("/opt/homebrew/bin"); l.Add("/usr/local/bin"); l.Add(Path.Combine(Home, ".local", "bin"));
                l.Add("/usr/bin"); l.Add("/bin"); l.Add("/snap/bin");
            }
            Split(Environment.GetEnvironmentVariable("PATH"), l);
            var seen = new HashSet<string>(StringComparer.Ordinal); var r = new List<string>();
            foreach (var d in l) { string t = d.Trim().Trim('"'); if (t != "" && seen.Add(t)) r.Add(t); }
            return r;
        }
        static void Split(string s, List<string> into) { if (!string.IsNullOrEmpty(s)) into.AddRange(s.Split(Path.PathSeparator)); }

        public static string FindTool(string name, IEnumerable<string> dirs)
        {
            foreach (var d in dirs)
            {
                try
                {
                    string f = Path.Combine(d, IsWindows ? name + ".exe" : name);
                    if (File.Exists(f)) return f;
                }
                catch { }
            }
            return null;
        }

        // the command a person would type to install the missing tools on this system
        public static string InstallHint(string tool)
        {
            switch (Current)
            {
                case OS.Windows:
                    switch (tool)
                    {
                        case "yt-dlp": return "winget install yt-dlp.yt-dlp";
                        case "ffmpeg": return "winget install Gyan.FFmpeg";
                        case "deno": return "winget install DenoLand.Deno";
                        case "aria2c": return "winget install aria2.aria2";
                    }
                    break;
                case OS.Mac:
                    return "brew install " + (tool == "aria2c" ? "aria2" : tool);
                default:
                    switch (tool)
                    {
                        case "yt-dlp": return "pipx install yt-dlp   (or your package manager)";
                        case "deno": return "curl -fsSL https://deno.land/install.sh | sh";
                        case "aria2c": return "sudo apt install aria2   (or dnf / pacman)";
                        default: return "sudo apt install " + tool + "   (or dnf / pacman)";
                    }
            }
            return tool;
        }

        // stops a process and everything it started (yt-dlp starts ffmpeg/aria2c; a Chocolatey shim starts the real ffmpeg)
        public static void KillTree(Process p)
        {
            try { if (p != null && !p.HasExited) p.Kill(true); } catch { }
        }

        // opens the file manager with the file selected (or just the folder)
        public static void ShowInFolder(string path)
        {
            try
            {
                bool isFile = File.Exists(path);
                string dir = isFile ? Path.GetDirectoryName(path) : path;
                switch (Current)
                {
                    case OS.Windows:
                        Start("explorer.exe", isFile ? "/select,\"" + path + "\"" : "\"" + dir + "\""); break;
                    case OS.Mac:
                        Start("open", isFile ? new[] { "-R", path } : new[] { dir }); break;
                    default:
                        // most Linux file managers support this D-Bus call to select a file; otherwise just open the folder
                        // (in the background: asking the file manager can take seconds, and the window must not freeze meanwhile)
                        System.Threading.Tasks.Task.Run(() =>
                        {
                            if (!isFile || !Start("dbus-send", new[] { "--session", "--dest=org.freedesktop.FileManager1", "--type=method_call",
                                    "/org/freedesktop/FileManager1", "org.freedesktop.FileManager1.ShowItems", "array:string:" + FileUri(path), "string:" }))
                                Start("xdg-open", new[] { dir });
                        });
                        break;
                }
            }
            catch { }
        }

        // a file:// link with every byte that isn't plain escaped (Uri.EscapeUriString leaves # and ? alone, which then end the path)
        public static Action ShutdownHook;   // tests replace the real shutdown
        // how each system powers off. (Windows closes programs the normal way, so one with unsaved work still gets to ask; Mac asks once for permission to control System Events.)
        public static bool ShutdownCommand(OS os, out string exe, out string[] args)
        {
            switch (os)
            {
                case OS.Windows: exe = "shutdown"; args = new[] { "/s", "/t", "0" }; return true;
                case OS.Mac: exe = "osascript"; args = new[] { "-e", "tell application \"System Events\" to shut down" }; return true;
                default: exe = "systemctl"; args = new[] { "poweroff" }; return true;
            }
        }
        public static void ShutDown()
        {
            if (ShutdownHook != null) { ShutdownHook(); return; }
            string exe; string[] args; ShutdownCommand(Current, out exe, out args);
            if (!Start(exe, args) && Current == OS.Linux) Start("shutdown", new[] { "-h", "now" });
        }
        // a system pop-up ("Downloads finished"). Windows: a toast shown through PowerShell; Mac: osascript; Linux: notify-send when installed.
        public static Action<string, string> NotifyHook;   // tests see the message instead
        public static void Notify(string title, string body)
        {
            if (NotifyHook != null) { NotifyHook(title, body); return; }
            try
            {
                if (IsWindows)
                {
                    Func<string, string> q = t => "'" + (t ?? "").Replace("'", "''") + "'";
                    string ps = "[Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType = WindowsRuntime] > $null;" +
                        "$t = [Windows.UI.Notifications.ToastNotificationManager]::GetTemplateContent([Windows.UI.Notifications.ToastTemplateType]::ToastText02);" +
                        "$x = $t.GetElementsByTagName('text'); $x.Item(0).AppendChild($t.CreateTextNode(" + q(title) + ")) > $null; $x.Item(1).AppendChild($t.CreateTextNode(" + q(body) + ")) > $null;" +
                        "[Windows.UI.Notifications.ToastNotificationManager]::CreateToastNotifier('{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\\WindowsPowerShell\\v1.0\\powershell.exe').Show([Windows.UI.Notifications.ToastNotification]::new($t))";
                    string enc = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(ps));
                    var psi = new ProcessStartInfo("powershell.exe") { UseShellExecute = false, CreateNoWindow = true };
                    foreach (var a in new[] { "-NoProfile", "-NonInteractive", "-WindowStyle", "Hidden", "-EncodedCommand", enc }) psi.ArgumentList.Add(a);
                    Process.Start(psi);
                }
                else if (Current == OS.Mac) Start("osascript", new[] { "-e", "display notification \"" + (body ?? "").Replace("\"", "'") + "\" with title \"" + (title ?? "").Replace("\"", "'") + "\"" });
                else Start("notify-send", new[] { "-a", "Dawnloader", title ?? "", body ?? "" });
            }
            catch { }
        }

        public static string FileUri(string path)
        {
            var sb = new System.Text.StringBuilder("file://");
            foreach (byte b in System.Text.Encoding.UTF8.GetBytes(path))
            {
                char c = (char)b;
                if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-' || c == '.' || c == '_' || c == '~' || c == '/') sb.Append(c);
                else sb.Append('%').Append(b.ToString("X2"));
            }
            return sb.ToString();
        }

        public static void OpenUrl(string url)
        {
            try
            {
                if (IsWindows) Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                else Start(Current == OS.Mac ? "open" : "xdg-open", new[] { url });
            }
            catch { }
        }

        static bool Start(string exe, string args)
        {
            try { var psi = new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true }; using (Process.Start(psi)) { } return true; }
            catch { return false; }
        }
        static bool Start(string exe, string[] args)
        {
            try
            {
                var psi = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true };
                foreach (var a in args) psi.ArgumentList.Add(a);
                using (var p = Process.Start(psi)) { if (exe == "dbus-send") { p.WaitForExit(3000); return p.ExitCode == 0; } }
                return true;
            }
            catch { return false; }
        }

        // browsers whose sign-in yt-dlp can borrow (--cookies-from-browser); Safari only exists on a Mac, Edge rarely on Linux
        // is this browser on this computer (its profile folder exists)? v: 1 Firefox, 2 Edge, 3 Chrome, 4 Brave, 6 Safari
        public static bool BrowserFound(int v)
        {
            var dirs = new List<string>();
            switch (Current)
            {
                case OS.Windows:
                    string ad = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), la = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                    if (v == 1) dirs.Add(Path.Combine(ad, "Mozilla", "Firefox", "Profiles"));
                    if (v == 2) dirs.Add(Path.Combine(la, "Microsoft", "Edge", "User Data"));
                    if (v == 3) dirs.Add(Path.Combine(la, "Google", "Chrome", "User Data"));
                    if (v == 4) dirs.Add(Path.Combine(la, "BraveSoftware", "Brave-Browser", "User Data"));
                    break;
                case OS.Mac:
                    string sup = Path.Combine(Home, "Library", "Application Support");
                    if (v == 1) dirs.Add(Path.Combine(sup, "Firefox", "Profiles"));
                    if (v == 2) dirs.Add(Path.Combine(sup, "Microsoft Edge"));
                    if (v == 3) dirs.Add(Path.Combine(sup, "Google", "Chrome"));
                    if (v == 4) dirs.Add(Path.Combine(sup, "BraveSoftware", "Brave-Browser"));
                    if (v == 6) return true;
                    break;
                default:
                    string cfg = Path.Combine(Home, ".config");
                    if (v == 1) { dirs.Add(Path.Combine(Home, ".mozilla", "firefox")); dirs.Add(Path.Combine(Home, "snap", "firefox", "common", ".mozilla", "firefox")); dirs.Add(Path.Combine(Home, ".var", "app", "org.mozilla.firefox", ".mozilla", "firefox")); }
                    if (v == 2) dirs.Add(Path.Combine(cfg, "microsoft-edge"));
                    if (v == 3) { dirs.Add(Path.Combine(cfg, "google-chrome")); dirs.Add(Path.Combine(cfg, "chromium")); }
                    if (v == 4) dirs.Add(Path.Combine(cfg, "BraveSoftware", "Brave-Browser"));
                    break;
            }
            foreach (var d in dirs) if (Directory.Exists(d)) return true;
            return false;
        }

        public static string[] CookieBrowsers
        {
            get
            {
                switch (Current)
                {
                    case OS.Mac: return new[] { "firefox", "chrome", "safari", "edge", "brave" };
                    case OS.Linux: return new[] { "firefox", "chrome", "chromium", "brave" };
                    default: return new[] { "firefox", "chrome", "edge", "brave" };
                }
            }
        }
    }
}
