// Small windows: About (with Terms/Privacy and the update check), plain text, supported sites, details log, yes/no question.
// Wording follows the Windows app; text about files and updates is adjusted to this app on this system.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Dawnloader.Core;

namespace Dawnloader.Ui
{
    public class DialogBase : Window
    {
        protected readonly StackPanel Body = new StackPanel { Margin = new Thickness(22, 18, 22, 22) };
        protected double TextWidth;

        public DialogBase(string title, double width)
        {
            Title = title; FontFamily = Ty.Family; Width = width; SizeToContent = SizeToContent.Height; CanResize = false; ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            TextWidth = width - 44;
            Background = new SolidColorBrush(Skins.Cur.Bg);
            RequestedThemeVariant = Skins.Cur.Dark ? Avalonia.Styling.ThemeVariant.Dark : Avalonia.Styling.ThemeVariant.Light;
            Content = Body;
        }

        protected TextBlock Para(string text, double px, bool bold, Color c, double after = 10)
        {
            var t = new TextBlock { Text = text, FontSize = px, FontWeight = bold ? FontWeight.Bold : FontWeight.Normal, Foreground = new SolidColorBrush(c),
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, after) };
            Body.Children.Add(t); return t;
        }

        protected TextBlock Link(string text, Action act)
        {
            var t = new TextBlock { Text = text, FontSize = Ty.Body, Foreground = new SolidColorBrush(Skins.Cur.Accent), Cursor = new Cursor(StandardCursorType.Hand) };
            t.PointerEntered += (s, e) => t.TextDecorations = TextDecorations.Underline;
            t.PointerExited += (s, e) => t.TextDecorations = null;
            t.PointerReleased += (s, e) => act();
            return t;
        }

        protected TextBlock Plain(string text, Color c) { return new TextBlock { Text = text, FontSize = Ty.Body, Foreground = new SolidColorBrush(c) }; }

        // the OK button at the bottom right; a control given as `left` shares its row, so both sit on one line at the same height
        protected FlatButton OkButton(string text = "OK", Control left = null)
        {
            var ok = new FlatButton(text, "", 0) { Width = 110, Height = 38, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            ok.Click += () => Close();
            var row = new Grid { Margin = new Thickness(0, 6, 0, 0) };
            row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star)); row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
            if (left != null) { left.HorizontalAlignment = HorizontalAlignment.Left; left.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(left); }
            Grid.SetColumn(ok, 1); row.Children.Add(ok);
            Body.Children.Add(row); return ok;
        }
    }

    // a plain text window (Terms of use, Privacy): lines starting with # are headings
    public class TextWindow : DialogBase
    {
        public TextWindow(string title, string[] paras) : base(title, 520)
        {
            var k = Skins.Cur;
            foreach (var raw in paras)
            {
                bool head = raw.StartsWith("#");
                Para(head ? raw.Substring(1).Trim() : raw, Ty.Body, head, k.Text, head ? 4 : 10);
            }
            OkButton();
        }
    }

    public class AboutWindow : DialogBase
    {
        public bool Busy;   // set by the main window: no update while downloading

        sealed class Logo : Control
        {
            public override void Render(DrawingContext g)
            {
                var k = Skins.Cur; var r = new Rect(Bounds.Size);
                var gb = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative) };
                gb.GradientStops.Add(new GradientStop(k.HeadA.A < 255 ? k.Accent : k.HeadA, 0)); gb.GradientStops.Add(new GradientStop(k.HeadB.A < 255 ? k.AccentDark : k.HeadB, 1));
                g.DrawRectangle(gb, null, r, 14, 14);
                Icons.DrawLogo(g, r.Deflate(7), Colors.White);
            }
        }

        public AboutWindow(bool busy = false, Func<bool> restart = null, Settings settings = null) : base("About Dawnloader", 500)
        {
            var k = Skins.Cur; Busy = busy;
            var top = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, Margin = new Thickness(0, 2, 0, 18) };
            top.Children.Add(new Logo { Width = 56, Height = 56 });
            var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 4 };
            names.Children.Add(new TextBlock { Text = "dawnloader", FontFamily = Ty.Brand, FontSize = Ty.Header + 2, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(k.Text) });
            names.Children.Add(new TextBlock { Text = "Version " + AppInfo.Version + "  ·  free and open source (MIT)", FontSize = Ty.Small, Foreground = new SolidColorBrush(k.Muted) });
            top.Children.Add(names);
            Body.Children.Add(top);
            Para("Downloads video and audio from YouTube, TikTok, Instagram, Facebook, X, Google Drive and 1000+ other sites. Everything runs on this computer - nothing is uploaded anywhere.", Ty.Body, false, k.Text);
            Para("Use it responsibly", Ty.Body, true, k.Text);
            Para("Only download content you own, that is licensed for reuse, or that you have permission to save. You are responsible for how you use what you download. Streaming services that use copy protection (DRM), such as Netflix or Spotify, can't be downloaded.", Ty.Body, false, k.Text);
            Para("Built on yt-dlp (Unlicense), FFmpeg (LGPL/GPL), Deno (MIT), aria2 (GPL) and Avalonia (MIT). Not affiliated with any of the sites it supports.", Ty.Small, false, k.Muted);
            string gh = "https://github.com/" + AppInfo.Repo.Split('/')[0];
            var row1 = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Margin = new Thickness(0, 0, 0, 8) };
            row1.Children.Add(Plain("Made by", k.Muted)); row1.Children.Add(Link(AppInfo.Repo.Split('/')[0] + " on GitHub", () => Platform.OpenUrl(gh)));
            Body.Children.Add(row1);
            var row2 = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(0, 0, 0, 12) };
            row2.Children.Add(Link("Terms of use", () => new TextWindow("Terms of use", TermsText()).ShowDialog(this)));
            row2.Children.Add(Plain("·", k.Muted));
            row2.Children.Add(Link("Privacy", () => new TextWindow("Privacy", PrivacyText()).ShowDialog(this)));
            row2.Children.Add(Plain("·", k.Muted));
            row2.Children.Add(Link("Source code", () => Platform.OpenUrl("https://github.com/" + AppInfo.Repo)));
            Body.Children.Add(row2);
            if (settings != null)
            {
                var auto = new CheckBox { Content = "Tell me about new versions when Dawnloader starts", IsChecked = settings.AutoUpdateCheck, FontSize = Ty.Small, Foreground = new SolidColorBrush(k.Text), Margin = new Thickness(0, 0, 0, 6) };
                ToolTip.SetTip(auto, "Once a day at start, Dawnloader asks GitHub for the newest version number. Nothing is downloaded until you click Update now.");
                auto.IsCheckedChanged += (s, e) => { settings.AutoUpdateCheck = auto.IsChecked == true; settings.Save(); };
                Body.Children.Add(auto);
            }
            var msg = Para("", Ty.Small, false, k.Muted, 6); msg.MinHeight = 34;
            var upd = new FlatButton("Check for updates", "refresh", 1) { Width = 190, Height = 38 };
            string url = null; UpdateInfo offer = null; string selfExe = null;
            Action<string, Color> say = (t, c) => { msg.Text = t; msg.Foreground = new SolidColorBrush(c); };
            Action<UpdateInfo> toDownloadPage = r => { url = r.Url; offer = null; upd.Text = "Download it"; };
            upd.Click += async () =>
            {
                if (url != null) { Platform.OpenUrl(url); return; }
                if (offer != null)   // "Update now": download, swap the program, restart
                {
                    if (Busy) { say("Finish the current downloads first, then update.", k.Warn); return; }
                    var r0 = offer; upd.IsEnabled = false; say("Downloading version " + r0.Latest + "...", k.Muted);
                    try
                    {
                        await SelfUpdate.StageOrReuse(r0.AssetUrl, r0.Latest, selfExe, p => Avalonia.Threading.Dispatcher.UIThread.Post(() => say("Downloading version " + r0.Latest + "... " + (int)(p * 100) + "%", k.Muted)));
                        say("Installing...", k.Muted);
                        if (restart != null && restart()) return;     // the app closes and starts again as the new version
                        toDownloadPage(r0); say("Version " + r0.Latest + " was downloaded but couldn't be installed here, so Dawnloader stays on this version. Download it and replace this app.", k.Warn);
                    }
                    catch { toDownloadPage(r0); say("Version " + r0.Latest + " is available, but it couldn't be downloaded here. Download it and replace this app.", k.Warn); }
                    upd.IsEnabled = true;
                    return;
                }
                upd.IsEnabled = false; say("Checking GitHub...", k.Muted);
                var r = await Updates.Check();
                if (r.Error != null) { upd.IsEnabled = true; say(r.Error.Contains("404") ? "No release is published on GitHub yet." : "Couldn't reach GitHub. Check your internet connection and try again.", k.Bad); }
                else if (r.Newer && SelfUpdate.ManagedBy() != null)
                { upd.IsEnabled = true; say("Version " + r.Latest + " is available (you have " + AppInfo.Version + "). You installed Dawnloader with " + SelfUpdate.ManagedBy() + ", so update it there: " + SelfUpdate.UpdateCommand(SelfUpdate.ManagedBy()), k.Ok); }
                else if (r.Newer && r.AssetUrl != null && SelfUpdate.CanReplace(out selfExe))
                { upd.IsEnabled = true; offer = r; upd.Text = "Update now"; say("Version " + r.Latest + " is available (you have " + AppInfo.Version + "). Update now downloads it and restarts Dawnloader.", k.Ok); }
                else if (r.Newer) { upd.IsEnabled = true; toDownloadPage(r); say("Version " + r.Latest + " is available (you have " + AppInfo.Version + "). Download it, then replace this app with it.", k.Ok); }
                else { upd.IsEnabled = true; say("You have the latest version (" + AppInfo.Version + ").", k.Ok); }
            };
            OkButton("OK", upd);
        }

        public static string[] TermsText()
        {
            return new[] {
                "# Terms of use",
                "Dawnloader is free, open-source software under the MIT licence. It is provided \"as is\", without any warranty.",
                "You are responsible for what you download. Only download content you own, that is licensed for reuse, or that you have permission to save, and follow the rules of the sites you use.",
                "Adult (porn) sites are blocked: Dawnloader will not check or download links from them. Dawnloader does not get around copy protection (DRM). It is not made by, affiliated with or endorsed by YouTube, Google, TikTok, Meta, X or any other site. Site names and icons belong to their owners.",
                "The helper tools it uses (yt-dlp, FFmpeg, Deno, aria2) are separate projects with their own licences." };
        }

        public static string[] PrivacyText()
        {
            return new[] {
                "# Privacy",
                "Dawnloader has no account, no ads and no tracking. It does not collect or send any information about you.",
                "# What it connects to",
                "Only the sites of the links you add (to check, preview and download them), those sites' icons for the header, and the official download pages of the helper tools when you install or update them. Once a day when it starts (you can turn this off in About), and when you click 'Check for updates', Dawnloader asks this project's GitHub page for the newest version number. Nothing is downloaded unless you click 'Update now', which downloads the new version from GitHub and replaces the app.",
                "# Sign-in",
                "If you pick a browser under Sign in with, the login saved in that browser is used on this computer and sent only to the site you are downloading from. A temporary copy is kept in your temp folder and deleted when Dawnloader closes.",
                "# Files on your computer",
                "Settings, download history (to skip what you already have), cached site icons and the helper tools Dawnloader installs are in " + Platform.DataDir + " - delete that folder to clear them." };
        }
    }

    public class SitesWindow : DialogBase
    {
        List<string> all = new List<string>();
        readonly TextBox search; readonly ListBox list; readonly TextBlock count;
        public int Count { get { return all.Count; } }
        public string Search { get { return search.Text; } set { search.Text = value; Fill(); } }
        public List<string> Shown { get { return list.Items.Cast<string>().ToList(); } }

        public SitesWindow(string ytdlp, string version) : base("Supported sites", 460)
        {
            var k = Skins.Cur;
            Para("Most used", Ty.Body, true, k.Text, 8);
            Para("YouTube · TikTok · Instagram · Facebook · X (Twitter) · Google Drive · Vimeo · Reddit · Twitch · SoundCloud · Dailymotion · Bilibili", Ty.Body, false, k.Text, 14);
            count = Para(ytdlp == null ? "Install the helper tools first to see the full list." : "Loading the full list from yt-dlp...", Ty.Body, true, k.Text, 8);
            search = new TextBox { Watermark = "Search...", FontSize = Ty.Body, Margin = new Thickness(0, 0, 0, 8), Background = new SolidColorBrush(k.Input), Foreground = new SolidColorBrush(k.Text) };
            search.PropertyChanged += (s, e) => { if (e.Property == TextBox.TextProperty) Fill(); };
            Body.Children.Add(search);
            list = new ListBox { Height = 250, FontSize = Ty.Body, Margin = new Thickness(0, 0, 0, 8), Background = new SolidColorBrush(k.Input), BorderBrush = new SolidColorBrush(k.Border), BorderThickness = new Thickness(1) };
            Body.Children.Add(list);
            Para("Sites change often. If one stops working, click Update yt-dlp at the top.", Ty.Small, false, k.Muted, 4);
            OkButton();
            if (ytdlp == null) return;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                var names = new List<string>();
                try
                {
                    var psi = new ProcessStartInfo(ytdlp) { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true, StandardOutputEncoding = Encoding.UTF8 };
                    psi.ArgumentList.Add("--ignore-config"); psi.ArgumentList.Add("--list-extractors");
                    string outp; using (var pr = Process.Start(psi)) { outp = pr.StandardOutput.ReadToEnd(); pr.WaitForExit(20000); }
                    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var line in outp.Split('\n'))
                    {
                        string t = line.Trim(); if (t == "" || t.Contains("CURRENTLY BROKEN")) continue;
                        string n = t.Split(':')[0].Trim();
                        if (n == "" || n.Equals("generic", StringComparison.OrdinalIgnoreCase) || !seen.Add(n) || Adult.Extractor(n)) continue;
                        names.Add(n);
                    }
                    names.Sort(StringComparer.OrdinalIgnoreCase);
                }
                catch { }
                Dispatcher.UIThread.Post(() =>
                {
                    all = names;
                    count.Text = names.Count == 0 ? "Couldn't read the list from yt-dlp." :
                        names.Count.ToString("N0", CultureInfo.InvariantCulture) + " sites and services" + (version != "" ? " (yt-dlp " + version + ")" : "");
                    Fill();
                });
            });
        }

        void Fill()
        {
            string q = (search.Text ?? "").Trim();
            list.ItemsSource = all.Where(n => q == "" || n.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
        }
    }

    // the Details window: everything the helper tools printed
    public class LogWindow : Window
    {
        const int Keep = 2000;   // lines shown: rebuilding a longer text box makes the window crawl
        readonly TextBox box; readonly List<string> lines; readonly Avalonia.Threading.DispatcherTimer flush; bool dirty;
        public LogWindow(IEnumerable<string> start)
        {
            lines = start.Skip(Math.Max(0, start.Count() - Keep)).ToList();
            Title = "Dawnloader - details"; Width = 900; Height = 480; WindowStartupLocation = WindowStartupLocation.CenterOwner;
            box = new TextBox { IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.NoWrap, FontSize = 12.5,
                FontFamily = new FontFamily("Consolas,Menlo,DejaVu Sans Mono,Liberation Mono,monospace"), Text = string.Join("\n", lines) };
            Content = box;
            flush = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };   // new lines are shown a few times a second, not one by one
            flush.Tick += (s, e) => Flush();
            Opened += (s, e) => { box.CaretIndex = (box.Text ?? "").Length; flush.Start(); };
            Closed += (s, e) => flush.Stop();
        }
        public void Flush() { if (!dirty) return; dirty = false; box.Text = string.Join("\n", lines); box.CaretIndex = box.Text.Length; }
        public void Add(string line)
        {
            lines.Add(line); if (lines.Count > Keep) lines.RemoveRange(0, lines.Count - Keep);
            dirty = true;
        }
    }

    // a question with Yes / No; Result is true for Yes
    // "Shutting down in 60 seconds" with Cancel
    public class ShutdownWindow : DialogBase
    {
        readonly TextBlock line;
        public ShutdownWindow(int seconds, Action cancel, Action now) : base("Dawnloader - shutting down", 440)
        {
            var k = Skins.Cur;
            Para("All downloads finished.", Ty.CardTitle, true, k.Text, 6);
            line = Para("", Ty.Body, false, k.Text, 14); SetSeconds(seconds);
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right };
            var b1 = new FlatButton("Cancel", "", 0) { Width = 120, Height = 38 }; var b2 = new FlatButton("Shut down now", "", 1) { Width = 150, Height = 38 };
            b1.Click += () => cancel(); b2.Click += () => now();
            row.Children.Add(b2); row.Children.Add(b1);
            Body.Children.Add(row);
        }
        public void SetSeconds(int s) { line.Text = "This computer shuts down in " + s + (s == 1 ? " second." : " seconds.") + " Click Cancel to stop it."; }
    }

    // the chapters of one video, each with a tick: the ticked ones are kept
    public class ChaptersWindow : DialogBase
    {
        readonly Item item; readonly List<CheckBox> boxes = new List<CheckBox>(); readonly TextBlock count; readonly FlatButton ok;
        public bool Saved;
        public ChaptersWindow(Item it) : base("Choose chapters", 560)
        {
            item = it; var k = Skins.Cur;
            Para("Which chapters do you want?", Ty.Title, true, k.Text, 4);
            var name = Para(it.Title ?? "", Ty.Body, false, k.Muted, 10); name.TextTrimming = TextTrimming.CharacterEllipsis; name.TextWrapping = TextWrapping.NoWrap;
            var bar = new Grid { Margin = new Thickness(0, 0, 0, 8) }; bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star)); bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
            count = new TextBlock { FontSize = Ty.Body, Foreground = new SolidColorBrush(k.Text), VerticalAlignment = VerticalAlignment.Center };
            var links = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14 };
            links.Children.Add(Link("Select all", () => SelectAll())); links.Children.Add(Link("Select none", () => SelectNone()));
            Grid.SetColumn(links, 1); bar.Children.Add(count); bar.Children.Add(links); Body.Children.Add(bar);

            var rows = new StackPanel();
            for (int i = 0; i < it.ChapterList.Count; i++)
            {
                var c = it.ChapterList[i]; int n = i + 1;
                var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star)); g.ColumnDefinitions.Add(new ColumnDefinition(70, GridUnitType.Pixel)); g.ColumnDefinitions.Add(new ColumnDefinition(64, GridUnitType.Pixel));
                var t = new TextBlock { Text = n.ToString("00") + "   " + (string.IsNullOrWhiteSpace(c.Title) ? "Chapter " + n : c.Title), TextTrimming = TextTrimming.CharacterEllipsis, Foreground = new SolidColorBrush(k.Text), FontSize = Ty.Body, VerticalAlignment = VerticalAlignment.Center };
                var st = new TextBlock { Text = c.Start <= 0 ? "0:00" : Fmtx.Dur(c.Start), Foreground = new SolidColorBrush(k.Muted), FontSize = Ty.Small, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
                var ln = new TextBlock { Text = c.End > c.Start ? Fmtx.Dur(c.End - c.Start) : "", Foreground = new SolidColorBrush(k.Muted), FontSize = Ty.Small, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(st, 1); Grid.SetColumn(ln, 2); g.Children.Add(t); g.Children.Add(st); g.Children.Add(ln);
                var cb = new CheckBox { Content = g, IsChecked = it.ChapterSel == null || it.ChapterSel.Contains(n), MinHeight = 28, Padding = new Thickness(6, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch };
                cb.IsCheckedChanged += (s, e) => Refresh();
                boxes.Add(cb); rows.Children.Add(cb);
            }
            var sv = new ScrollViewer { Content = rows, Height = Math.Min(320, 30 * Math.Max(3, it.ChapterList.Count) + 8), VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, Padding = new Thickness(4, 2, 12, 2) };
            Body.Children.Add(new Border { Child = sv, Background = new SolidColorBrush(k.Input), BorderBrush = new SolidColorBrush(k.Border), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Margin = new Thickness(0, 0, 0, 10) });
            Para("Only the chapters you tick are downloaded, each saved as its own file in a folder named after the video.", Ty.Small, false, k.Muted, 12);

            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right };
            var cancel = new FlatButton("Cancel", "", 1) { Width = 110, Height = 38 }; ok = new FlatButton("Keep these", "", 0) { Width = 130, Height = 38 };
            cancel.Click += () => Close(); ok.Click += () => Apply();
            row.Children.Add(cancel); row.Children.Add(ok); Body.Children.Add(row);
            Refresh();
        }

        void Refresh()
        {
            int n = CheckedCount; double secs = 0;
            for (int i = 0; i < boxes.Count; i++) if (boxes[i].IsChecked == true) secs += Math.Max(0, item.ChapterList[i].End - item.ChapterList[i].Start);
            count.Text = n + " of " + boxes.Count + " selected" + (secs > 0 ? "  ·  " + Fmtx.Dur(secs) : "");
            if (ok != null) ok.IsEnabled = n > 0;
        }

        public int RowCount { get { return boxes.Count; } }
        public int CheckedCount { get { return boxes.Count(b => b.IsChecked == true); } }
        public bool OkEnabled { get { return ok.IsEnabled; } }
        public string CountText { get { return count.Text; } }
        public void SetChecked(int number, bool on) { boxes[number - 1].IsChecked = on; }
        public void SelectAll() { foreach (var b in boxes) b.IsChecked = true; }
        public void SelectNone() { foreach (var b in boxes) b.IsChecked = false; }
        public List<int> Chosen { get { var l = new List<int>(); for (int i = 0; i < boxes.Count; i++) if (boxes[i].IsChecked == true) l.Add(i + 1); return l; } }
        public void Apply() { if (CheckedCount == 0) return; Saved = true; Close(); }
    }

    public class AskWindow : DialogBase
    {
        public bool Result;
        public AskWindow(string title, string text, string yes = "Yes", string no = "No") : base(title, 480)
        {
            Para(text, Ty.Body, false, Skins.Cur.Text, 14);
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right };
            var b1 = new FlatButton(yes, "", 0) { Width = 110, Height = 38 }; var b2 = new FlatButton(no, "", 1) { Width = 110, Height = 38 };
            b1.Click += () => { Result = true; Close(); }; b2.Click += () => Close();
            row.Children.Add(b2); row.Children.Add(b1);
            Body.Children.Add(row);
        }
        public static async Task<bool> Ask(Window owner, string title, string text, string yes = "Yes", string no = "No")
        {
            var w = new AskWindow(title, text, yes, no); await w.ShowDialog(owner); return w.Result;
        }
    }
}
