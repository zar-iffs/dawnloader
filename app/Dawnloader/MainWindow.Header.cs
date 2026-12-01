// Header buttons (tools, skin, About), the supported-sites and Details windows, sign-in choices and the copied-link catcher.
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Dawnloader.Core;
using Dawnloader.Ui;

namespace Dawnloader
{
    public partial class MainWindow
    {
        ToolInstaller installer;
        LogWindow logWindow;
        bool closed;

        // ---------------- skin
        void ShowSkinMenu()
        {
            var m = new ContextMenu();
            m.Items.Add(new MenuItem { Header = "Skin", IsEnabled = false, FontSize = Ty.Body });
            foreach (var n in Skins.Names)
            {
                string name = n;
                var mi = MenuItem((name == Skins.Cur.Name ? "✓  " : "     ") + name, () => ChangeSkin(name));
                mi.IsEnabled = !busy; m.Items.Add(mi);
            }
            m.PlacementTarget = btnSkin; m.Placement = PlacementMode.BottomEdgeAlignedRight;
            m.Open(btnSkin);
        }

        bool skinChosen;   // only a skin the person picked is remembered, so the default can still change for everyone else
        public void ChangeSkin(string name)
        {
            if (busy) return;
            skinChosen = true;
            if (name == Skins.Cur.Name) return;
            Skins.Set(name); SaveSettings();
            foreach (var r in list.All) r.InvalidateVisual();
        }

        // ---------------- About, sites, details
        void ShowAbout() { var a = new AboutWindow(busy, settings.AutoUpdate, SetAutoUpdate, () => RestartToUpdate()); a.ShowDialog(this); }

        // ---------------- updating Dawnloader itself (Windows and Linux): look at start, download quietly, install when the app closes
        public const int MaxPasteLinks = 2000;   // more than this makes the list crawl; a normal playlist is far smaller
        // the size that fits a screen's usable area (in device-independent pixels, window frame included), with a little air around it
        public static void FitToScreen(double workW, double workH, out double w, out double h, out double minW, out double minH)
        {
            w = Math.Min(W, workW - 12); h = Math.Min(H, workH - 12);
            minW = Math.Min(920, w); minH = Math.Min(780, h);
        }

        void FitToScreen()
        {
            try
            {
                var sc = Screens.ScreenFromWindow(this) ?? Screens.Primary; if (sc == null) return;
                double s = sc.Scaling, chrome = FrameSize.HasValue ? Math.Max(0, FrameSize.Value.Height - ClientSize.Height) : 32, side = FrameSize.HasValue ? Math.Max(0, FrameSize.Value.Width - ClientSize.Width) : 0;
                var wa = sc.WorkingArea; double w, h, mw, mh;
                FitToScreen(wa.Width / s - side, wa.Height / s - chrome, out w, out h, out mw, out mh);
                MinWidth = mw; MinHeight = mh;
                if (Width > w) Width = w;
                if (Height > h) Height = h;
                int pw = (int)Math.Round((Width + side) * s), ph = (int)Math.Round((Height + chrome) * s);   // keep the whole window on the screen
                int x = Math.Max(wa.X, Math.Min(Position.X, wa.Right - pw)), y = Math.Max(wa.Y, Math.Min(Position.Y, wa.Bottom - ph));
                if (x != Position.X || y != Position.Y) Position = new PixelPoint(x, y);
            }
            catch { }
        }
        public IReadOnlyList<ChoiceRow.Choice> SignInChoices { get { return cbCookies.Items; } }
        public bool SplitChapters { get { return ckChapters.IsChecked == true; } set { ckChapters.IsChecked = value; } }
        public bool SplitChaptersVisible { get { return ckChapters.IsVisible; } }
        public bool SubsVisible { get { return ckSubs.IsVisible; } }

        // ---------------- shut down when finished: a 60-second countdown the person can cancel
        public bool ShutdownWhenDone { get { return ckShutdown.IsChecked == true; } set { ckShutdown.IsChecked = value; } }
        public bool ShutdownCountdownOpen { get { return shutdownWin != null; } }
        ShutdownWindow shutdownWin; DispatcherTimer shutdownTimer; int shutdownLeft;
        const int ShutdownSeconds = 60;

        void OnFinished(int ok, int failed, int waiting, bool cancelled)
        {
            if (closed || !ShutdownWhenDone || shutdownWin != null) return;
            if (cancelled) { SetStatus("Cancelled - not shutting down.", "warn"); return; }
            if (failed > 0) { SetStatus("Not shutting down - " + failed + " failed. Click Details for the reason.", "bad"); return; }
            if (waiting > 0) { SetStatus("Not shutting down - there are links still waiting. Press Download.", "warn"); return; }
            if (ok == 0) return;
            shutdownLeft = ShutdownSeconds;
            shutdownWin = new ShutdownWindow(shutdownLeft, () => { ShutdownWhenDone = false; CancelShutdown(); }, () => { shutdownLeft = 1; ShutdownTick(); });
            var sw = shutdownWin; sw.Closed += (s, e) => { if (shutdownWin == sw) { ShutdownWhenDone = false; CancelShutdown(); } };   // closed with the X: that is Cancel
            shutdownWin.Show(this);
            if (shutdownTimer == null) { shutdownTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; shutdownTimer.Tick += (s, e) => ShutdownTick(); }
            shutdownTimer.Start();
        }

        public void ShutdownTick()
        {
            if (shutdownWin == null || closed) return;
            if (--shutdownLeft > 0) { shutdownWin.SetSeconds(shutdownLeft); return; }
            EndCountdown();
            Platform.ShutDown();
        }

        public void CancelShutdown() { EndCountdown(); SetStatus("Shutdown cancelled.", ""); }

        void EndCountdown()
        {
            if (shutdownTimer != null) shutdownTimer.Stop();
            var w = shutdownWin; shutdownWin = null;
            if (w != null) w.Close();
        }
        string relaunchPath;
        // About > Restart now: swap the program now, and only close if that worked (otherwise the app stays open on the current version)
        public bool RestartToUpdate()
        {
            string self;
            if (!SelfUpdate.CanReplace(out self) || !SelfUpdate.Apply(self))
            {
                SetStatus("Couldn't install the update just now, so Dawnloader stays on this version. Try again later, or download the new version from GitHub.", "bad");
                return false;
            }
            relaunchPath = self; Close(); return true;
        }

        public void SetAutoUpdate(bool on)
        {
            settings.AutoUpdate = on;
            string exe; if (!on && SelfUpdate.CanReplace(out exe)) SelfUpdate.Discard(exe);   // switched off: a downloaded update must not install after all
        }

        async void StartAutoUpdate()
        {
            string exe;
            if (!SelfUpdate.CanReplace(out exe)) return;
            SelfUpdate.Cleanup(exe);   // the copy we replaced last time
            if (!settings.AutoUpdate) return;
            try
            {
                var r = await Updates.Check();
                if (closed || !r.Newer || r.AssetUrl == null || SelfUpdate.PendingVersion != null || !settings.AutoUpdate) return;
                await SelfUpdate.StageOrReuse(r.AssetUrl, r.Latest, exe, null);
                if (!settings.AutoUpdate) { SelfUpdate.Discard(exe); return; }   // switched off while it was downloading
                SelfUpdate.PendingVersion = r.Latest;
                if (!closed && !busy) SetStatus("Dawnloader " + r.Latest + " is downloaded. It installs when you close Dawnloader (or restart from About).", "ok");
            }
            catch { }   // no internet or a bad download: stay on this version, try again next start
        }
        void ShowSites() { new SitesWindow(Engine.YtDlp, Engine.YtDlpVersion).ShowDialog(this); }
        void ShowLog()
        {
            if (logWindow == null)
            {
                logWindow = new LogWindow(logLines);
                Action<string> add = s => logWindow.Add(s);
                LogAdded += add;
                logWindow.Closed += (s, e) => { LogAdded -= add; logWindow = null; };
                logWindow.Show(this);
            }
            else logWindow.Activate();
        }

        // ---------------- helper tools
        public string InstallPromptText(string why)
        {
            var todo = ToolInstaller.Missing(Engine); long mb = 0; var names = new List<string>();
            foreach (var t in todo) { mb += t.SizeMB; if (!names.Contains(t.Name == "ffprobe" ? "ffmpeg" : t.Name)) names.Add(t.Name == "ffprobe" ? "ffmpeg" : t.Name); }
            return why + "\n\nInstall them now?\n\n   " + string.Join(", ", names) + "   (about " + mb + " MB download)\n\n" +
                "They are free, come from their official sites, and go into your own user folder - no admin rights needed. Takes a minute or two.";
        }

        async void AskInstall(string why)
        {
            if (closed || busy || (installer != null && installer.Running)) return;   // closed: the window went away before this question ran
            if (ToolInstaller.Missing(Engine).Count == 0) return;
            if (await AskWindow.Ask(this, "Dawnloader - first-time setup", InstallPromptText(why))) InstallTools();
        }

        void UpdateOrInstall()
        {
            if (busy) return;
            if (ToolInstaller.Missing(Engine).Count > 0) InstallTools(); else UpdateYtDlp();
        }

        void InstallTools()
        {
            var todo = ToolInstaller.Missing(Engine); if (todo.Count == 0) { UpdateToolsLabel(); return; }
            installer = new ToolInstaller(a => Dispatcher.UIThread.Post(a));
            installer.Log += s => { logLines.Add(s); if (LogAdded != null) LogAdded(s); };
            installer.Progress += (v, t) => { bar.Value = v; SetStatus(t, ""); };
            SetBusy(true); bar.Value = 0;
            logLines.Add("Installing tools into " + Platform.ToolsDir);
            installer.Run(todo, InstallDone);
        }

        async void InstallDone(List<string> failed)
        {
            bool cancelled = false; foreach (var f in failed) if (f.EndsWith("cancelled")) cancelled = true;
            SetBusy(false);
            Engine.FindTools(AppContext.BaseDirectory); Engine.YtDlpVersion = "";
            UpdateToolsLabel();
            Engine.CheckVersion(age => UpdateToolsLabel());
            if (cancelled) { SetStatus("Setup cancelled. Click 'Install missing tools' to try again.", "warn"); bar.Value = 0; return; }
            if (failed.Count == 0 && Engine.YtDlp != null && Engine.Ffmpeg != null)
            {
                bar.Value = 1; SetStatus("✓ Tools installed - you're ready. Paste a link and press Download.", "ok");
                Engine.AfterToolsInstalled();
                return;
            }
            bar.Value = 0;
            SetStatus("Some tools could not be installed - see Details.", "bad");
            foreach (var f in failed) logLines.Add("INSTALL FAILED - " + f);
            var hints = new List<string>();
            foreach (var t in new[] { "yt-dlp", "ffmpeg", "deno" }) hints.Add("  " + Platform.InstallHint(t));
            await new TextWindow("Dawnloader", new[] { "Setup could not finish:", string.Join("\n", failed),
                "Check the internet connection and click 'Install missing tools' again.",
                "Or install them yourself:\n" + string.Join("\n", hints) + "\nthen reopen this app." }).ShowDialog(this);
        }

        void UpdateYtDlp()
        {
            if (Engine.YtDlp == null || busy) return;
            string ytp = Engine.YtDlp, exe; List<string> args;
            if (Platform.IsWindows && ytp.IndexOf("WinGet", StringComparison.OrdinalIgnoreCase) >= 0)
            { exe = "winget"; args = new List<string> { "upgrade", "--id", "yt-dlp.yt-dlp", "--accept-source-agreements", "--accept-package-agreements", "--disable-interactivity" }; }
            else if (Platform.Current == OS.Mac && (ytp.Contains("/homebrew/") || ytp.Contains("/Cellar/") || ytp.StartsWith("/usr/local/bin")))
            { exe = "brew"; args = new List<string> { "upgrade", "yt-dlp" }; }
            else { exe = ytp; args = new List<string> { "-U" }; }
            SetBusy(true); btnCancel.IsVisible = false; btnDownload.IsVisible = true; btnDownload.IsEnabled = false;
            SetStatus("Updating yt-dlp...", ""); logLines.Add("> " + exe + " " + string.Join(" ", args));
            var r = new Runner(a => Dispatcher.UIThread.Post(a));
            var said = new System.Text.StringBuilder();
            r.Line += s => { if (s.Trim().Length > 2) { logLines.Add(s); said.AppendLine(s); if (LogAdded != null) LogAdded(s); } };
            r.Exited += code =>
            {
                SetBusy(false); btnDownload.IsEnabled = true;
                string o = said.ToString();
                if (code == 0) SetStatus("✓ yt-dlp is up to date.", "ok");
                else if (code == -1978335189) SetStatus("✓ yt-dlp is already the newest version.", "ok");
                else if (o.Contains("pip") || o.Contains("package manager")) SetStatus("This yt-dlp was installed by another program - update it there (see Details).", "warn");
                else SetStatus("Update finished with code " + code + " - see Details.", "warn");
                Engine.YtDlpVersion = "";
                Engine.CheckVersion(age => UpdateToolsLabel());
                Engine.AfterYtDlpUpdate(); UpdateSummary();
            };
            try { r.Start(exe, args, Engine.PathEnv); }
            catch (Exception ex) { SetBusy(false); btnDownload.IsEnabled = true; SetStatus("Couldn't start the update: " + ex.Message, "bad"); }
        }

        // ---------------- sign-in
        bool BrowserShown(int v) { return Platform.BrowserFound(v); }

        async void PickCookiesFile()
        {
            try
            {
                var r = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
                {
                    Title = "Pick a cookies.txt file (Netscape format)", AllowMultiple = false,
                    FileTypeFilter = new[] { new FilePickerFileType("Cookies file") { Patterns = new[] { "*.txt" } }, FilePickerFileTypes.All }
                });
                string p = r != null && r.Count > 0 ? r[0].TryGetLocalPath() : null;
                if (p != null) { cookiesFilePath = p; OptionsChanged(); }
                else { loading = true; cbCookies.SelectedIndex = 0; loading = false; OptionsChanged(); }
            }
            catch (Exception ex) { SetStatus("Can't pick a file: " + ex.Message, "warn"); }
        }

        // ---------------- copied-link catcher
        DispatcherTimer clipTimer; string lastClip; bool clipReading; int clipIdle;
        public bool CatchOn { get { return ckCatch.IsChecked == true; } set { ckCatch.IsChecked = value; } }

        void StartClipboardWatch()
        {
            if (clipTimer == null) { clipTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) }; clipTimer.Tick += (s, e) => PollClipboard(); }
            clipIdle = 0; ApplyClipInterval();
            if (CatchOn) clipTimer.Start(); else clipTimer.Stop();
        }

        async void PollClipboard()
        {
            if (clipReading || Clipboard == null || !CatchOn) return;
            clipReading = true;
            try { ClipTick(await Clipboard.GetTextAsync()); }
            catch { }
            finally { clipReading = false; }
        }

        // The clipboard can't tell us when it changes, so it is read on a timer. While nothing changes the timer slows down
        // (0.7 s, then 1.5 s, then 3 s) and goes back to fast when the clipboard changes or the window is switched to.
        public int ClipIntervalMs { get { return clipIdle < 10 ? 700 : clipIdle < 30 ? 1500 : 3000; } }
        public void WakeClipWatch() { clipIdle = 0; ApplyClipInterval(); }
        void ApplyClipInterval() { if (clipTimer != null) clipTimer.Interval = TimeSpan.FromMilliseconds(ClipIntervalMs); }
        public void ClipTick(string t)
        {
            if (lastClip == null) { lastClip = t ?? ""; return; }
            if (t == lastClip) { if (clipIdle < 1000) clipIdle++; ApplyClipInterval(); return; }
            clipIdle = 0; ApplyClipInterval();
            CatchText(t);
        }

        // the clipboard holds this text: add the video links in it
        public void CatchText(string text)
        {
            if (!CatchOn || loading || text == null || text == lastClip) return;
            lastClip = text;
            if (text.Length > 64 * 1024) return;           // a whole document was copied, not a link
            var have = Engine.UrlsIn(txtLinks.Text); var add = new List<string>();
            foreach (var u in Engine.CatchableIn(text)) if (!have.Contains(u)) add.Add(u);
            if (add.Count == 0) return;
            string cur = (txtLinks.Text ?? "").TrimEnd();
            txtLinks.Text = (cur.Length > 0 ? cur + "\n" : "") + string.Join("\n", add) + "\n";
            txtLinks.CaretIndex = txtLinks.Text.Length;
            FlushLinks();
            if (!busy) SetStatus("Caught " + (add.Count == 1 ? "a link" : add.Count + " links") + " from the clipboard.", "ok");
        }

        // ---------------- site icons in the header (downloaded once, cached)
        void LoadFavicons()
        {
            string dir = Path.Combine(Platform.DataDir, "icons");
            var specs = new[] { "youtube|https://www.youtube.com/favicon.ico", "tiktok|https://www.tiktok.com/favicon.ico", "instagram|https://www.instagram.com/favicon.ico",
                "facebook|https://www.facebook.com/favicon.ico", "x|https://x.com/favicon.ico", "drive|https://ssl.gstatic.com/images/branding/product/1x/drive_2020q4_32dp.png" };
            for (int i = 0; i < specs.Length && i < sites.Sites.Count; i++)
            {
                var sp = specs[i].Split('|'); var site = sites.Sites[i];
                string f = Path.Combine(dir, sp[0] + ".png");
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    byte[] data = null;
                    try { if (File.Exists(f) && (DateTime.Now - File.GetLastWriteTime(f)).TotalDays < 60) data = File.ReadAllBytes(f); } catch { }
                    if (data == null)
                        try
                        {
                            using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) })
                            {
                                http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 Dawnloader");
                                data = http.GetByteArrayAsync(sp[1]).Result;
                            }
                        }
                        catch { return; }
                    Dispatcher.UIThread.Post(() =>
                    {
                        try
                        {
                            using (var ms = new MemoryStream(data)) site.Img = new Bitmap(ms);
                            try { Directory.CreateDirectory(dir); if (!File.Exists(f) || (DateTime.Now - File.GetLastWriteTime(f)).TotalDays >= 60) site.Img.Save(f); } catch { }
                            sites.InvalidateVisual();
                        }
                        catch { }
                    });
                });
            }
        }
    }
}
