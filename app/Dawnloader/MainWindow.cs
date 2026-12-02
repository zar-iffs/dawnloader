// The Dawnloader window. Layout and wording follow the Windows app (the original PowerShell version, since removed from the repo MainForm.Build) position for position.
// This file builds the window; MainWindow.Engine.cs connects it to the download engine.
using System;
using System.Collections.Generic;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Dawnloader.Core;
using Dawnloader.Ui;

namespace Dawnloader
{
    public partial class MainWindow : Window
    {
        const double W = 940, H = 840, M = 16, CW = W - 2 * M;

        // things that must be recoloured when the skin changes
        readonly List<Action> recolor = new List<Action>();

        AnchorCanvas root, footer;
        ScaleHost zoomHost;
        HeaderPanel header; SiteStrip sites; TextBlock lblTitle, lblTools;
        FlatButton btnUpdate, btnSkin, btnAbout, btnDownload, btnCancel, btnPause, btnRetry, btnLog, btnPaste, btnClear, btnOpen, btnBrowse, btnWhole;
        Bar bar; TextBlock lblStatus, lblSummary;
        Card cLinks, cOpts, cQueue;
        TextBox txtLinks, txtOut, tClipS, tClipE;
        double vidChapX, vidThumbX, audThumbX; bool optionsRowReady;
        CheckBox ckCatch, ckSubs, ckThumb, ckExact, ckChapters, ckShutdown;
        Tile tVideo, tAudio;
        ComboBox cbQuality, cbContainer, cbAFmt, cbABr;
        TextBlock lblVideoHint, lblAudioHint, lblClipItem, lblClipRes, lblClipHelp;
        IconView cookieInfo;
        ChoiceRow cbCookies;
        ClipBox clipBox; ClipBar clipBar;
        QueueList list;

        public AnchorCanvas VideoRow { get; private set; }
        public AnchorCanvas AudioRow { get; private set; }
        public string StatusText { get { return lblStatus.Text; } }
        public string AudioHint { get { return lblAudioHint.Text; } }
        public string VideoHint { get { return lblVideoHint.Text; } }

        public MainWindow()
        {
            Title = "Dawnloader"; FontFamily = Ty.Family; Icon = new WindowIcon(Avalonia.Platform.AssetLoader.Open(new Uri("avares://Dawnloader/Assets/icon.png"))); Width = W; Height = H; MinWidth = 920; MinHeight = 780; WindowStartupLocation = WindowStartupLocation.CenterScreen;
            settings = Settings.Load();
            Skins.Set(string.IsNullOrEmpty(settings.Skin) ? Skins.Default : settings.Skin);
            Build();
            ApplySkin();
            Skins.Changed += ApplySkin;
            Closed += (s, e) => Skins.Changed -= ApplySkin;
            loading = true; LoadSettings(); loading = false;
            ApplyMode();
            Init();   // MainWindow.Engine.cs
            InitDrop();
        }

        // ---------------- small builders
        TextBlock L(string text, double px, bool bold, Func<Skin, Color> color)
        {
            var t = new TextBlock { Text = text, FontFamily = Ty.Family, FontSize = px, FontWeight = bold ? FontWeight.Bold : FontWeight.Normal, VerticalAlignment = VerticalAlignment.Center };
            recolor.Add(() => t.Foreground = new SolidColorBrush(color(Skins.Cur)));
            return t;
        }
        TextBlock Hint()
        {
            var t = L("", Ty.Small, false, k => k.Muted); t.TextTrimming = TextTrimming.CharacterEllipsis; return t;
        }
        ComboBox Combo(string[] items, double w)
        {
            var c = new ComboBox { FontFamily = Ty.Family, ItemsSource = items, SelectedIndex = 0, Width = w, FontSize = Ty.Body, MinHeight = 30, Height = 30, Padding = new Thickness(8, 0, 0, 0), VerticalContentAlignment = VerticalAlignment.Center };
            recolor.Add(() => { var k = Skins.Cur; c.Background = new SolidColorBrush(k.Input); c.Foreground = new SolidColorBrush(k.Text); c.BorderBrush = new SolidColorBrush(k.Border); });
            c.SelectionChanged += (s, e) => OptionsChanged();
            return c;
        }
        CheckBox Check(string text)
        {
            var c = new CheckBox { Content = text, FontFamily = Ty.Family, FontSize = Ty.Body, MinHeight = 24, Padding = new Thickness(6, 0, 0, 0) };
            recolor.Add(() => c.Foreground = new SolidColorBrush(Skins.Cur.Text));
            c.IsCheckedChanged += (s, e) => OptionsChanged();
            return c;
        }
        TextBox Box()
        {
            var t = new TextBox { FontFamily = Ty.Family, FontSize = Ty.Body, MinHeight = 28, Height = 28, Padding = new Thickness(6, 3), VerticalContentAlignment = VerticalAlignment.Center };
            recolor.Add(() => { var k = Skins.Cur; t.Background = new SolidColorBrush(k.Input); t.Foreground = new SolidColorBrush(k.Text); t.BorderBrush = new SolidColorBrush(k.Border); });
            return t;
        }
        static Size Pref(Control c)
        {
            // a CheckBox has no template until it is shown, so measure it from its text: 20 box + 6 gap + text
            var cb = c as CheckBox;
            if (cb != null) return new Size(Math.Ceiling(Ty.Width(cb.Content as string, Ty.Body, false)) + 32, 32);
            c.Measure(Size.Infinity); return c.DesiredSize;
        }
        // place controls left-to-right on a row, vertically centred on y..y+h (ints are gaps)
        static double Row(AnchorCanvas parent, double x, double y, double h, params object[] ctrls)
        {
            foreach (var o in ctrls)
            {
                if (o is int) { x += (int)o; continue; }
                var c = (Control)o; var s = Pref(c);
                double w = double.IsNaN(c.Width) ? Math.Ceiling(s.Width) : c.Width, ch = double.IsNaN(c.Height) ? Math.Ceiling(s.Height) : c.Height;
                parent.Put(c, x, y + (h - ch) / 2, w, ch);
                x += w + 8;
            }
            return x;
        }
        static FlatButton Btn(string text, string icon, int kind, double px = Ty.Body, bool bold = true)
        {
            var b = new FlatButton(text, icon, kind); b.FontPx = px; b.Bold = bold; return b;
        }

        // ---------------- layout
        void Build()
        {
            root = new AnchorCanvas { DesignWidth = W, DesignHeight = H, MinDesign = new Size(920, 780) };
            zoomHost = new ScaleHost { Child = root };   // scales the whole window; the layout is then given more or less room
            Content = zoomHost;

            // header
            header = root.Put(new HeaderPanel { DesignWidth = W, DesignHeight = 72 }, 0, 0, W, 72, Anchor.TopLR);
            lblTitle = L("dawnloader", Ty.Header + 3, true, k => k.HeadText); lblTitle.FontFamily = Ty.Brand; lblTitle.FontWeight = FontWeight.SemiBold;
            header.Put(lblTitle, 72, 8, 200, 30);
            sites = new SiteStrip();
            foreach (var spec in new[] { "YouTube|Y", "TikTok|T", "Instagram|I", "Facebook|f", "X (Twitter)|X", "Google Drive|D" })
            { var sp = spec.Split('|'); sites.Sites.Add(new SiteStrip.SiteInfo { Name = sp[0], Letter = sp[1] }); }
            header.Put(sites, 73, 43, sites.PreferredW(), 22);
            sites.MoreClicked += () => ShowSites();
            btnUpdate = Btn("Update yt-dlp", "refresh", 3);
            btnSkin = Btn("", "palette", 3); btnAbout = Btn("", "info", 3);
            ToolTip.SetTip(btnSkin, "Skin and text size"); ToolTip.SetTip(btnAbout, "About Dawnloader");
            btnSkin.Click += () => ShowSkinMenu(); btnAbout.Click += () => ShowAbout();
            btnUpdate.Click += () => UpdateOrInstall();
            lblTools = L("", Ty.Small, false, k => k.HeadSub);
            header.Put(btnUpdate, 0, 0, 10, 36, Anchor.TopRight); header.Put(btnSkin, 0, 0, 36, 36, Anchor.TopRight);
            header.Put(btnAbout, 0, 0, 36, 36, Anchor.TopRight); header.Put(lblTools, 0, 0, 10, 20, Anchor.TopRight);
            PlaceTools();

            // footer
            footer = root.Put(new AnchorCanvas { DesignWidth = W, DesignHeight = 84 }, 0, H - 84, W, 84, Anchor.BottomLR);
            btnDownload = Btn("Download", "download", 0, Ty.Big);
            double dw = Math.Max(220, btnDownload.PreferredWidth(54)), dx = W - M - dw;
            footer.Put(btnDownload, dx, 14, dw, 54, Anchor.TopRight);
            btnCancel = Btn("Cancel", "stop", 2, Ty.Big); btnCancel.IsVisible = false;
            footer.Put(btnCancel, dx, 14, dw, 54, Anchor.TopRight);
            btnDownload.Click += () => StartDownloads(); btnCancel.Click += () => CancelAll();
            btnPause = Btn("Resume", "pause", 1); btnRetry = Btn("Retry failed", "refresh", 1);
            double pw = Math.Max(btnPause.PreferredWidth(32), btnRetry.PreferredWidth(32)), px = dx - 12 - pw;
            footer.Put(btnPause, px, 36, pw, 32, Anchor.TopRight); footer.Put(btnRetry, px, 36, pw, 32, Anchor.TopRight);
            btnPause.Text = "Pause"; btnPause.IsVisible = false; btnRetry.IsVisible = false;
            ToolTip.SetTip(btnPause, "Pause the download - Resume carries on where it stopped"); ToolTip.SetTip(btnRetry, "Download again the links that failed or were cancelled");
            btnPause.Click += () => PauseOrResume(); btnRetry.Click += () => RetryFailed();
            btnLog = Btn("Details", "log", 4, Ty.Body, false);
            double lw = btnLog.PreferredWidth(32), lx = px - 8 - lw;
            footer.Put(btnLog, lx, 36, lw, 32, Anchor.TopRight);
            btnLog.Click += () => ShowLog();
            bar = footer.Put(new Bar(), M, 22, dx - 24 - M, 8, Anchor.TopLR);
            lblStatus = L("Ready.", Ty.Body, false, k => statusColor(k)); lblStatus.TextTrimming = TextTrimming.CharacterEllipsis;
            footer.Put(lblStatus, M, 38, lx - 8 - M, 26, Anchor.TopLR);

            double y = 72 + 12;

            // card 1: links
            cLinks = root.Put(new Card("1", "Paste your links") { DesignWidth = CW, DesignHeight = 122 }, M, y, CW, 122, Anchor.TopLR);
            btnPaste = Btn("Paste", "paste", 1);
            double bw = Math.Max(140, btnPaste.PreferredWidth(40)), bx = CW - M - bw, top = Card.ContentTop - 6;
            cLinks.Put(btnPaste, bx, top, bw, 40, Anchor.TopRight);
            btnClear = Btn("Clear", "clear", 1, Ty.Body, false);
            cLinks.Put(btnClear, bx, top + 46, bw, 30, Anchor.TopRight);
            btnPaste.Click += () => PasteLinks();
            btnClear.Click += () => { txtLinks.Text = ""; txtLinks.Focus(); };
            txtLinks = Box(); txtLinks.AcceptsReturn = true; txtLinks.TextWrapping = TextWrapping.NoWrap; txtLinks.Height = double.NaN;
            txtLinks.VerticalContentAlignment = VerticalAlignment.Top;
            txtLinks.Watermark = "One link per line - YouTube, TikTok, Instagram, Facebook, X, Google Drive, direct .mp4 links ...";
            cLinks.Put(txtLinks, M, top, bx - 12 - M, 122 - Card.ContentTop + 6 - M, Anchor.TopLR);
            ckCatch = Check("Catch copied links");
            var cs = Pref(ckCatch);
            cLinks.Put(ckCatch, bx + bw - Math.Ceiling(cs.Width), 14 + (24 - cs.Height) / 2, Math.Ceiling(cs.Width), cs.Height, Anchor.TopRight);
            ToolTip.SetTip(ckCatch, "When on, links you copy (Ctrl+C) in your browser or any app are added here automatically.\nOnly video and Google Drive links are picked up.");
            y += 122 + 10;

            // card 2: options (left) + clip box (right)
            const double clipW = 356, LW = CW - 2 * M - clipW - 18;
            cOpts = root.Put(new Card("2", "Choose what you want") { DesignWidth = CW }, M, y, CW, 240, Anchor.TopLR);
            tVideo = new Tile("Video", "Picture + sound", "video"); tAudio = new Tile("Audio only", "Music, podcasts", "audio");
            double th = 52, tw = (LW - 10) / 2;
            cOpts.Put(tVideo, M, Card.ContentTop, tw, th); cOpts.Put(tAudio, M + tw + 10, Card.ContentTop, tw, th);
            tVideo.Picked += () => PickMode(true); tAudio.Picked += () => PickMode(false);
            double oy = Card.ContentTop + th + 8, rh = 34, hh = 17;
            VideoRow = cOpts.Put(new AnchorCanvas { DesignWidth = LW, DesignHeight = rh + hh }, M, oy, LW, rh + hh);
            AudioRow = cOpts.Put(new AnchorCanvas { DesignWidth = LW, DesignHeight = rh + hh }, M, oy, LW, rh + hh);
            cbQuality = Combo(new[] { "Best available", "2160p (4K)", "1440p (2K)", "1080p (Full HD)", "720p (HD)", "480p", "360p" }, 156);
            cbContainer = Combo(new[] { "MP4", "MKV", "WEBM" }, 86);
            Row(VideoRow, 0, 0, rh, L("Quality", Ty.Body, false, k => k.Muted), cbQuality, 10, L("Format", Ty.Body, false, k => k.Muted), cbContainer);
            lblVideoHint = Hint(); VideoRow.Put(lblVideoHint, 2, rh, LW - 2, hh, Anchor.TopLR);
            cbAFmt = Combo(new[] { "MP3", "M4A", "OPUS", "FLAC", "WAV", "Original (no conversion)" }, 186);
            cbABr = Combo(new[] { "Best", "320 kbps", "192 kbps", "128 kbps" }, 104);
            Row(AudioRow, 0, 0, rh, L("Format", Ty.Body, false, k => k.Muted), cbAFmt, 10, L("Quality", Ty.Body, false, k => k.Muted), cbABr);
            lblAudioHint = Hint(); AudioRow.Put(lblAudioHint, 2, rh, LW - 2, hh, Anchor.TopLR);
            double my = oy + rh + hh + 2;
            var pMore = cOpts.Put(new AnchorCanvas { DesignWidth = LW, DesignHeight = 28 }, M, my, LW, 28);
            ckChapters = Check("Split chapters");   // both modes (a video podcast has chapters too)
            ckSubs = Check("English subtitles"); ckThumb = Check("Cover art + title tags"); ckThumb.IsChecked = true;
            ToolTip.SetTip(ckChapters, "For podcasts and long mixes that have chapters: saves one file per chapter in a folder named after the video,\ninstead of one long file. A video without chapters is saved as one file as usual.\nTo keep only some chapters, click the chapters button on the video's row in the list.");
            // video: subtitles, chapters, cover art in a row; audio: chapters, cover art (the subtitle box is hidden, so the others move left)
            double subsW = Math.Ceiling(Pref(ckSubs).Width), chapW = Math.Ceiling(Pref(ckChapters).Width), gap = 16;
            vidChapX = subsW + gap; vidThumbX = vidChapX + chapW + gap; audThumbX = chapW + gap;
            Row(pMore, 0, 0, 28, ckSubs); Row(pMore, vidChapX, 0, 28, ckChapters); Row(pMore, vidThumbX, 0, 28, ckThumb);
            optionsRowReady = true;
            double sy = my + 28 + 4;
            var pSign = cOpts.Put(new AnchorCanvas { DesignWidth = LW, DesignHeight = 34 }, M, sy, LW, 34);
            cookieInfo = new IconView { Icon = "info", Width = 22, Height = 22, Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Help) };
            recolor.Add(() => cookieInfo.Color = Skins.Cur.Muted);
            ToolTip.SetTip(cookieInfo, "Most links work without signing in - leave this Off.\n\nPick your browser only for private or age-restricted videos,\nor when a site asks you to sign in.\n" +
                "Dawnloader uses the login already saved in that browser.\n\nFirefox works best.");
            double sx = Row(pSign, 0, 0, 34, L("Sign in with", Ty.Body, false, k => k.Muted), cookieInfo);
            cbCookies = BuildSignIn();
            pSign.Put(cbCookies, sx + 2, 1, Math.Max(60, LW - sx - 2), 32);
            cbCookies.SelectionChanged += () => { OptionsChanged(); if (!loading && cbCookies.SelectedIndex == 5) PickCookiesFile(); };
            cbCookies.Picked += () => { if (!loading && cbCookies.SelectedIndex == 5) PickCookiesFile(); };
            double optsH = sy + 34 + M - 2;
            AnchorCanvas.Move(cOpts, M, y, CW, optsH); cOpts.DesignHeight = optsH;

            double clipX = M + LW + 18;
            clipBox = cOpts.Put(new ClipBox { DesignWidth = CW - M - clipX, DesignHeight = optsH - 12 - M + 2 }, clipX, 12, CW - M - clipX, optsH - 12 - M + 2, Anchor.TopLR);
            double cw = clipBox.DesignWidth, cp = 14;
            btnWhole = Btn("Whole video", "", 4, Ty.Small, false); btnWhole.IsVisible = false;
            double ww = btnWhole.PreferredWidth(26);
            clipBox.Put(btnWhole, cw - 10 - ww, 9, ww, 26, Anchor.TopRight);
            ToolTip.SetTip(btnWhole, "Undo the clip - download everything");
            btnWhole.Click += () => ClipWhole();
            lblClipItem = Hint(); clipBox.Put(lblClipItem, cp, 38, cw - 2 * cp, 20, Anchor.TopLR);
            clipBar = clipBox.Put(new ClipBar(), cp - 6, 62, cw - 2 * cp + 12, 44, Anchor.TopLR);
            clipBar.Changed += fin => ClipDragged(fin);
            tClipS = Box(); tClipS.Width = 68; tClipE = Box(); tClipE.Width = 68;
            // the Text property (not TextChanged, which Avalonia raises later) so typed times are used at once
            // and the window's own updates (clipSync) are not taken for typing
            tClipS.PropertyChanged += (s, e) => { if (e.Property == TextBox.TextProperty) ClipTyped(); };
            tClipE.PropertyChanged += (s, e) => { if (e.Property == TextBox.TextProperty) ClipTyped(); };
            ckExact = Check("Exact");
            Row(clipBox, cp, 108, 32, L("Start", Ty.Body, false, k => k.Muted), tClipS, 4, L("End", Ty.Body, false, k => k.Muted), tClipE, 4, ckExact);
            ToolTip.SetTip(ckExact, "On: cuts exactly at your times. The clip is re-encoded, which takes longer.\n" +
                "Off (default): instant and keeps the original quality, but the start can be\na second or two early (it snaps to the nearest keyframe).");
            lblClipRes = L("", Ty.Body, true, k => clipResColor(k)); lblClipRes.TextTrimming = TextTrimming.CharacterEllipsis;
            clipBox.Put(lblClipRes, cp, 146, cw - 2 * cp, 22, Anchor.TopLR);
            lblClipHelp = L("", Ty.Small, false, k => k.Hint); lblClipHelp.TextTrimming = TextTrimming.CharacterEllipsis;
            clipBox.Put(lblClipHelp, cp, 168, cw - 2 * cp, 20, Anchor.TopLR);
            y += optsH + 10;

            // card 3: queue
            double qh = H - 84 - y;
            cQueue = root.Put(new Card("3", "Check and download") { DesignWidth = CW, DesignHeight = qh }, M, y, CW, qh, Anchor.All);
            lblSummary = L("", Ty.Body, true, k => k.Text); lblSummary.TextAlignment = TextAlignment.Right;
            cQueue.Put(lblSummary, CW - M - 500, 14, 500, 24, Anchor.TopRight);
            ckShutdown = new CheckBox { Content = "Shut down when finished", FontFamily = Ty.Family, FontSize = Ty.Body, MinHeight = 24, Padding = new Thickness(6, 0, 0, 0) };
            recolor.Add(() => ckShutdown.Foreground = new SolidColorBrush(Skins.Cur.Text));
            ToolTip.SetTip(ckShutdown, "When every download has finished without problems, Dawnloader counts down 60 seconds (you can cancel)\nand then shuts the computer down. Not remembered: it starts off every time.");
            var shs = Pref(ckShutdown);
            cQueue.Put(ckShutdown, 262, 14 + (24 - shs.Height) / 2, Math.Ceiling(shs.Width), shs.Height);
            const double sh = 36;
            btnOpen = Btn("Open", "open", 1); btnBrowse = Btn("Change...", "folder", 1);
            double ow = btnOpen.PreferredWidth(sh), brw = btnBrowse.PreferredWidth(sh), oyy = qh - M - sh;
            cQueue.Put(btnOpen, CW - M - ow, oyy, ow, sh, Anchor.BottomRight);
            cQueue.Put(btnBrowse, CW - M - ow - 8 - brw, oyy, brw, sh, Anchor.BottomRight);
            btnOpen.Click += () => OpenFolder(); btnBrowse.Click += () => Browse();
            var lblSave = L("Save to", Ty.Body, false, k => k.Muted); var ls = Pref(lblSave);
            cQueue.Put(lblSave, M, oyy + (sh - ls.Height) / 2, Math.Ceiling(ls.Width), ls.Height, Anchor.Left | Anchor.Bottom);
            txtOut = Box();
            double ox = M + Math.Ceiling(ls.Width) + 8;
            cQueue.Put(txtOut, ox, oyy + (sh - 28) / 2, CW - M - ow - 8 - brw - 8 - ox, 28, Anchor.BottomLR);
            txtOut.TextChanged += (s, e) => UpdateSummary();
            list = cQueue.Put(new QueueList(), M, Card.ContentTop, CW - 2 * M, oyy - 12 - Card.ContentTop, Anchor.All);
            list.SelectionChanged += () => SyncClip();
            list.RowIcon += RowIcon; list.RowPill += r => DoAction(r.Item); list.RowMenu += ShowRowMenu;
            list.RowDouble += r => { if (r.Item.DonePath != null && File.Exists(r.Item.DonePath)) ShowInFolder(r.Item.DonePath); else OpenFolder(); };
            RowView.Busy = () => busy;
            RowView.CanStop = it => Engine != null && Engine.CanStop(it);
        }

        void PlaceTools()
        {
            double hw = header.DesignWidth, cy = (72 - 36) / 2.0;
            double ax = hw - 16 - 36, sx = ax - 8 - 36, uw = btnUpdate.PreferredWidth(36), ux = sx - 12 - uw;
            AnchorCanvas.Move(btnAbout, ax, cy, 36, 36); AnchorCanvas.Move(btnSkin, sx, cy, 36, 36); AnchorCanvas.Move(btnUpdate, ux, cy, uw, 36);
            var ts = Pref(lblTools);
            AnchorCanvas.Move(lblTools, ux - 14 - Math.Ceiling(ts.Width), (72 - ts.Height) / 2, Math.Ceiling(ts.Width), Math.Ceiling(ts.Height));
        }

        // the browser's own logo (bundled, see Assets/Browsers/LICENSE.txt); the letter is the fallback if it can't be loaded
        static Avalonia.Media.Imaging.Bitmap BrowserLogo(string name)
        {
            try { return new Avalonia.Media.Imaging.Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri("avares://Dawnloader/Assets/Browsers/" + name.ToLowerInvariant() + ".png"))); }
            catch { return null; }
        }

        ChoiceRow BuildSignIn()
        {
            var c = new ChoiceRow();
            c.Items.Add(new ChoiceRow.Choice { Value = 0, Text = "Off", Tip = "No sign-in - fine for most links" });
            Action<int, string, string, string> browser = (v, name, letter, note) =>
                c.Items.Add(new ChoiceRow.Choice { Value = v, Letter = letter, Img = BrowserLogo(name), Tip = "Use your " + name + " sign-in" + note, Show = BrowserShown(v) });
            browser(1, "Firefox", "F", " (works best)");
            browser(3, "Chrome", "C", "\nIf it fails, close Chrome and try again.");
            browser(2, "Edge", "E", "\nIf it fails, close Edge and try again.");
            browser(4, "Brave", "B", "\nIf it fails, close Brave and try again.");
            if (Platform.Current == OS.Mac) browser(6, "Safari", "S", "\nMac may ask Dawnloader for Full Disk Access.");
            c.Items.Add(new ChoiceRow.Choice { Value = 5, IconName = "file", Tip = "Use a cookies.txt file (advanced)" });
            return c;
        }

        // ---------------- skin
        string statusKind = "";
        Color statusColor(Skin k) { return statusKind == "ok" ? k.Ok : statusKind == "warn" ? k.Warn : statusKind == "bad" ? k.Bad : k.Muted; }
        bool clipResAccent;
        Color clipResColor(Skin k) { return clipResAccent ? k.Accent : k.Text; }

        void ApplySkin()
        {
            var k = Skins.Cur;
            RequestedThemeVariant = k.Dark ? ThemeVariant.Dark : ThemeVariant.Light;
            // the built-in controls (check boxes, drop-downs, text boxes) take the skin's accent colour
            if (Application.Current != null)
                foreach (var st in Application.Current.Styles)
                {
                    var ft = st as Avalonia.Themes.Fluent.FluentTheme; if (ft == null) continue;
                    foreach (var v in new[] { ThemeVariant.Light, ThemeVariant.Dark })
                    {
                        Avalonia.Themes.Fluent.ColorPaletteResources pal;
                        if (!ft.Palettes.TryGetValue(v, out pal)) { pal = new Avalonia.Themes.Fluent.ColorPaletteResources(); ft.Palettes[v] = pal; }
                        pal.Accent = k.Accent;
                    }
                }
            if (k.Bg == k.Bg2) Background = new SolidColorBrush(k.Bg);
            else
            {
                // 35 degrees, like the Windows app
                var gb = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0.82, 0.57, RelativeUnit.Relative) };
                gb.GradientStops.Add(new GradientStop(k.Bg, 0)); gb.GradientStops.Add(new GradientStop(k.Bg2, 1));
                Background = gb;
            }
            foreach (var a in recolor) a();
        }

        public void SetStatus(string text, string kind)
        {
            statusKind = kind ?? ""; lblStatus.Text = text; lblStatus.Foreground = new SolidColorBrush(statusColor(Skins.Cur));
        }

        // ---------------- mode
        public void PickAudio() { PickMode(false); }
        public void PickVideo() { PickMode(true); }
        void PickMode(bool video)
        {
            if (busy) return;
            tVideo.IsChecked = video; tAudio.IsChecked = !video;
            ApplyMode(); OptionsChanged();
        }

        string AFmt { get { return new[] { "mp3", "m4a", "opus", "flac", "wav", "best" }[Math.Max(0, cbAFmt.SelectedIndex)]; } }

        void ApplyMode()
        {
            bool v = tVideo.IsChecked;
            VideoRow.IsVisible = v; AudioRow.IsVisible = !v;
            ckSubs.IsVisible = v;
            ckSubs.IsEnabled = v && !busy; ckChapters.IsEnabled = !busy; ckThumb.IsEnabled = !busy;
            if (optionsRowReady)
            {
                var cb = AnchorCanvas.BoxOf(ckChapters); AnchorCanvas.Move(ckChapters, v ? vidChapX : 0, cb.Y, cb.Width, cb.Height);
                var tb = AnchorCanvas.BoxOf(ckThumb); AnchorCanvas.Move(ckThumb, v ? vidThumbX : audThumbX, tb.Y, tb.Width, tb.Height);
            }
            string f = AFmt;
            cbABr.IsEnabled = !busy && (f == "mp3" || f == "m4a" || f == "opus");
            string hint;
            switch (f)
            {
                case "mp3": hint = "Plays everywhere - the safe choice."; break;
                case "m4a": hint = "AAC - great on phones and Apple devices."; break;
                case "opus": hint = "Smallest files for the same quality."; break;
                case "flac": hint = "Lossless copy of the original audio - large files."; break;
                case "wav": hint = "Uncompressed - very large files."; break;
                default: hint = "Keeps the site's original audio, no re-encoding."; break;
            }
            lblAudioHint.Text = hint; ToolTip.SetTip(lblAudioHint, hint);
            cbContainer.IsEnabled = !busy;
            int h = new[] { 0, 2160, 1440, 1080, 720, 480, 360 }[Math.Max(0, cbQuality.SelectedIndex)];
            string vh;
            if (cbContainer.SelectedIndex == 2) vh = "VP9/AV1 - fine on PCs and phones, not on every TV.";
            else if (h == 0) vh = "Highest resolution (4K uses VP9/AV1 - plays on modern devices).";
            else if (h <= 1080) vh = "H.264 - plays on any TV, phone or PC.";
            else vh = "Above 1080p only VP9/AV1 exists - plays on modern TVs, phones and PCs.";
            lblVideoHint.Text = vh; ToolTip.SetTip(lblVideoHint, vh);
        }
    }
}
