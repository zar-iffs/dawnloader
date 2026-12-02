// Connects the window to the download engine (Dawnloader.Core.Engine): settings in and out, links, rows, busy state, closing.
using System;
using System.Collections.Generic;
using System.IO;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Dawnloader.Core;
using Dawnloader.Ui;

namespace Dawnloader
{
    public partial class MainWindow
    {
        bool busy, loading;
        Settings settings;
        DispatcherTimer debounce;
        readonly List<string> logLines = new List<string>();
        public IReadOnlyList<string> LogLines { get { return logLines; } }
        string cookiesFilePath = "";

        public Engine Engine { get; private set; }

        // ---- for tests and for the windows of later steps
        public void SetLinksText(string t) { txtLinks.Text = t; }
        public void FlushLinks() { debounce.Stop(); Engine.SetLinks(Engine.UrlsIn(txtLinks.Text)); }
        public List<RowView> Rows { get { return list.All; } }
        public string SummaryText { get { return lblSummary.Text; } }
        public string ToolsText { get { return lblTools.Text; } }
        public string UpdateButtonText { get { return btnUpdate.Text; } }
        public string OutDirText { get { return txtOut.Text; } set { txtOut.Text = value; } }
        public bool CancelVisible { get { return btnCancel.IsVisible; } }
        public void ClickDownload() { StartDownloads(); }

        void Init()
        {
            Engine = new Engine(a => Dispatcher.UIThread.Post(a));
            Engine.Options = GetOpts;
            Engine.OutDirSource = () => txtOut.Text;
            Engine.Changed += it => { var r = it.Row as RowView; if (r != null) r.Refresh(); UpdateSummary(); SyncQueueButtons(); };
            Engine.ListChanged += () => { list.Sync(Engine.Items); UpdateSummary(); };
            Engine.Log += s => { logLines.Add(s); if (logLines.Count > 5000) logLines.RemoveRange(0, 1000); if (LogAdded != null) LogAdded(s); };
            Engine.Status += (t, k) => SetStatus(t, k);
            Engine.Progress += v => bar.Value = v;
            Engine.BusyChanged += SetBusy;
            Engine.PauseChanged += SyncQueueButtons;
            Engine.NeedTools += why => AskInstall(why);
            Engine.FindTools(AppContext.BaseDirectory);
            Engine.OptionsChanged();   // remembers the starting sign-in choice

            debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
            debounce.Tick += (s, e) => FlushLinks();
            txtLinks.TextChanged += (s, e) => { debounce.Stop(); debounce.Start(); };

            UpdateToolsLabel(); SyncClip();
            ckCatch.IsCheckedChanged += (s, e) =>
            {
                if (loading) return;
                lastClip = null; StartClipboardWatch();
                SetStatus(CatchOn ? "Copy a video or Google Drive link anywhere - it will appear here automatically." : "Catching copied links is off.", "");
            };
            StartClipboardWatch();
            LoadFavicons();
            Opened += (s, e) =>
            {
                FitToScreen(true); RefreshZoom();   // (when no screen is known FitToScreen does nothing, so the size is set here too)
                // once the window has its real size and frame, fit and centre it once more, so nothing is cut off the first time it is shown
                Dispatcher.UIThread.Post(() => { if (!closed) { FitToScreen(true); RefreshZoom(); } }, DispatcherPriority.Background);
                StartUpdateCheck();
                Engine.CheckVersion(age =>
                {
                    if (age > 30) SetStatus("yt-dlp is " + age + " days old - click Update yt-dlp (top right) to avoid download errors.", "warn");
                    UpdateToolsLabel();
                });
                Engine.CleanOldTemp();
                CleanOldUpdate();
                if (Engine.YtDlp == null || Engine.Ffmpeg == null) Dispatcher.UIThread.Post(() => AskInstall("This app needs a few free helper tools before it can download."));
            };
            Activated += (s, e) => WakeClipWatch();
            Engine.Finished += OnFinished;
            Closed += (s, e) => { closed = true; EndCountdown(); if (clipTimer != null) clipTimer.Stop(); if (logWindow != null) logWindow.Close(); };
            Closing += (s, e) =>
            {
                SaveSettings();
                Engine.Shutdown();
                try { foreach (var f in Directory.GetFiles(Platform.PrivateTempDir(), "ytd-cookies-*.txt")) File.Delete(f); } catch { }   // temporary sign-in copies
                if (relaunchPath != null) SelfUpdate.Relaunch(relaunchPath);
            };
        }

        public event Action<string> LogAdded;

        // ---------------- settings
        void LoadSettings()
        {
            var s = settings;
            txtOut.Text = s.OutDir;
            tVideo.IsChecked = !s.Audio; tAudio.IsChecked = s.Audio;
            cbQuality.SelectedIndex = s.Quality; cbContainer.SelectedIndex = Math.Min(2, s.Container);
            cbAFmt.SelectedIndex = s.AFmt; cbABr.SelectedIndex = Math.Min(3, s.ABr);
            cookiesFilePath = s.CookieFile ?? "";
            cbCookies.SelectedIndex = s.Cookies;
            ckSubs.IsChecked = s.Subs; ckChapters.IsChecked = s.SplitChapters; ckThumb.IsChecked = s.Thumb; ckCatch.IsChecked = s.Catch;
            zoomSetting = s.Zoom; RefreshZoom();
            ckExact.IsChecked = false;      // Exact is never remembered: it starts off every run
        }

        void SaveSettings()
        {
            var s = settings;
            s.OutDir = txtOut.Text ?? ""; s.Audio = tAudio.IsChecked;
            s.Quality = Math.Max(0, cbQuality.SelectedIndex); s.Container = Math.Max(0, cbContainer.SelectedIndex);
            s.AFmt = Math.Max(0, cbAFmt.SelectedIndex); s.ABr = Math.Max(0, cbABr.SelectedIndex);
            s.Cookies = cbCookies.SelectedIndex; s.CookieFile = cookiesFilePath;
            s.Subs = ckSubs.IsChecked == true; s.SplitChapters = ckChapters.IsChecked == true; s.Thumb = ckThumb.IsChecked == true; s.Catch = ckCatch.IsChecked == true;
            if (skinChosen) s.Skin = Skins.Cur.Name;
            s.Zoom = zoomSetting;
            s.Save();
        }

        static readonly string[] CookieNames = { "", "firefox", "edge", "chrome", "brave", "file", "safari" };
        Opts GetOpts()
        {
            var o = new Opts();
            o.Video = tVideo.IsChecked; o.Height = new[] { 0, 2160, 1440, 1080, 720, 480, 360 }[Math.Max(0, cbQuality.SelectedIndex)];
            o.Container = new[] { "mp4", "mkv", "webm" }[Math.Max(0, cbContainer.SelectedIndex)];
            o.AFmt = AFmt;
            o.ABr = new[] { "0", "320K", "192K", "128K" }[Math.Max(0, cbABr.SelectedIndex)];
            o.Subs = ckSubs.IsChecked == true; o.SplitChapters = ckChapters.IsChecked == true; o.Thumb = ckThumb.IsChecked == true; o.ClipExact = ckExact.IsChecked == true;
            int ci = cbCookies.SelectedIndex; o.Cookies = ci >= 0 && ci < CookieNames.Length ? CookieNames[ci] : "";
            o.CookieFile = cookiesFilePath;
            return o;
        }

        void OptionsChanged()
        {
            if (loading || Engine == null) { if (tVideo != null && !loading) ApplyMode(); return; }
            ApplyMode();
            Engine.OptionsChanged();
            UpdateSummary();
            SaveSettings();
        }

        // ---------------- list + summary
        void UpdateSummary()
        {
            if (Engine == null) return;
            bool low; lblSummary.Text = Engine.Summary(out low);
            lblSummary.Foreground = new SolidColorBrush(low ? Skins.Cur.Bad : Skins.Cur.Text);
            SyncClip();
        }

        // ---------------- busy
        void SetBusy(bool b)
        {
            busy = b;
            btnDownload.IsVisible = !b; btnCancel.IsVisible = b; btnUpdate.IsEnabled = !b;
            txtLinks.IsReadOnly = b; btnClear.IsEnabled = !b;   // Paste stays on: links can be added (not removed) while downloading
            tVideo.IsEnabled = !b; tAudio.IsEnabled = !b;
            foreach (Control c in new Control[] { cbQuality, cbContainer, cbAFmt, cbABr, ckSubs, ckChapters, ckThumb, cbCookies, txtOut, btnBrowse }) c.IsEnabled = !b;
            if (!b) ApplyMode();
            SyncClip(); SyncQueueButtons();
            foreach (var r in list.All) r.InvalidateVisual();
        }

        void StartDownloads()
        {
            FlushLinks();
            Engine.StartDownloads();
            if (Engine.Items.Count == 0) txtLinks.Focus();
        }

        // Pause / Resume while downloading; "Retry failed" once a run is over and something failed
        void SyncQueueButtons()
        {
            if (Engine == null || btnPause == null) return;
            btnPause.IsVisible = busy;
            btnPause.IsEnabled = Engine.Paused || Engine.CanPause;
            btnPause.Text = Engine.Paused ? "Resume" : "Pause"; btnPause.IconName = Engine.Paused ? "play" : "pause"; btnPause.InvalidateVisual();
            btnRetry.IsVisible = !busy && Engine.FailedItems().Count > 0;
        }
        void PauseOrResume()
        {
            if (Engine.Paused) Engine.Resume(); else Engine.Pause();
            SyncQueueButtons();
        }
        void RetryFailed() { FlushLinks(); Engine.RetryFailed(); UpdateSummary(); SyncQueueButtons(); }
        public bool PauseVisible { get { return btnPause.IsVisible; } }
        public string PauseText { get { return btnPause.Text; } }
        public void ClickPause() { PauseOrResume(); }
        public bool RetryFailedVisible { get { SyncQueueButtons(); return btnRetry.IsVisible; } }
        public void ClickRetryFailed() { RetryFailed(); }

        void CancelAll()
        {
            if (installer != null && installer.Running) { installer.Cancel(); SetStatus("Cancelling...", "warn"); return; }
            Engine.Cancel();
        }

        // ---------------- tools line in the header
        void UpdateToolsLabel()
        {
            var e = Engine; var parts = new List<string>();
            parts.Add(e.YtDlp == null ? "yt-dlp MISSING" : ("yt-dlp " + (e.YtDlpVersion == "" ? "✓" : e.YtDlpVersion)));
            // helpers that are present share one tick, so the line stays short: "ffmpeg, deno, aria2 ✓"
            var have = new List<string>();
            if (e.Ffmpeg != null) have.Add("ffmpeg"); else parts.Add("ffmpeg MISSING");
            if (e.Deno != null) have.Add("deno"); else parts.Add("deno missing");
            if (e.Aria2 != null) have.Add("aria2"); else parts.Add("aria2 missing");
            if (have.Count > 0) parts.Insert(1, string.Join(", ", have) + " ✓");
            lblTools.Text = string.Join("  ·  ", parts);
            var hints = new List<string>();
            if (e.YtDlp == null) hints.Add(Platform.InstallHint("yt-dlp"));
            if (e.Ffmpeg == null) hints.Add(Platform.InstallHint("ffmpeg"));
            if (e.Deno == null) hints.Add(Platform.InstallHint("deno") + "   (recommended for YouTube)");
            if (e.Aria2 == null) hints.Add(Platform.InstallHint("aria2c") + "   (faster downloads: 16 connections)");
            ToolTip.SetTip(lblTools, hints.Count == 0 ? "All tools found." : "Click 'Install missing tools' (right), or install them yourself:\n" + string.Join("\n", hints));
            bool need = ToolInstaller.Missing(e).Count > 0;
            btnUpdate.Text = need ? "Install missing tools" : "Update yt-dlp"; btnUpdate.IconName = need ? "download" : "refresh";
            ToolTip.SetTip(btnUpdate, need ? "Downloads the missing tools from their official sites into your user folder. No admin rights needed." : "Get the newest yt-dlp (fixes most YouTube errors).");
            PlaceTools();
        }

        // ---------------- folder
        async void Browse()
        {
            try
            {
                var start = Directory.Exists(txtOut.Text) ? await StorageProvider.TryGetFolderFromPathAsync(txtOut.Text) : null;
                var r = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Where should downloads be saved?", SuggestedStartLocation = start });
                if (r != null && r.Count > 0) { var p = r[0].TryGetLocalPath(); if (p != null) { txtOut.Text = p; SaveSettings(); } }
            }
            catch (Exception ex) { SetStatus("Can't choose a folder: " + ex.Message, "warn"); }
        }

        void OpenFolder()
        {
            try { Directory.CreateDirectory(txtOut.Text.Trim()); Platform.OpenUrl(txtOut.Text.Trim()); }
            catch (Exception ex) { SetStatus("Can't open folder: " + ex.Message, "warn"); }
        }

        public void PasteText(string t)
        {
            string cur = (txtLinks.Text ?? "").TrimEnd();
            var urls = Engine.UrlsIn(t); int room = Math.Max(0, MaxPasteLinks - Engine.UrlsIn(cur).Count);
            bool cut = urls.Count > room;
            string add = cut ? string.Join("\n", urls.GetRange(0, room)) : t.Trim();
            txtLinks.Text = (cur.Length > 0 && add.Length > 0 ? cur + "\n" : cur.Length > 0 ? cur : "") + add + (add.Length > 0 ? "\n" : "");
            txtLinks.CaretIndex = txtLinks.Text.Length;
            FlushLinks();
            if (cut) SetStatus("That was a lot of links: only the first " + room.ToString("N0") + " of " + urls.Count.ToString("N0") + " were added (" + MaxPasteLinks.ToString("N0") + " is the most at once).", "warn");
        }

        async void PasteLinks()
        {
            try
            {
                string t = Clipboard == null ? null : await Clipboard.GetTextAsync();
                if (string.IsNullOrEmpty(t)) { SetStatus("Clipboard is empty - copy a video link first.", "warn"); return; }
                string cur = (txtLinks.Text ?? "").TrimEnd();
                txtLinks.Text = (cur.Length > 0 ? cur + "\n" : "") + t.Trim() + "\n";
                txtLinks.CaretIndex = txtLinks.Text.Length;
                FlushLinks();
            }
            catch (Exception ex) { SetStatus("Couldn't read the clipboard: " + ex.Message, "warn"); }
        }

    }
}
