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

        protected FlatButton OkButton(string text = "OK")
        {
            var ok = new FlatButton(text, "", 0) { Width = 110, Height = 38, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0) };
            ok.Click += () => Close();
            Body.Children.Add(ok); return ok;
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

        public AboutWindow(bool busy = false, bool auto = true, Action<bool> setAuto = null, Action restart = null) : base("About Dawnloader", 500)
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
            var msg = Para("", Ty.Small, false, k.Muted, 6); msg.MinHeight = 34;
            var upd = new FlatButton("Check for updates", "refresh", 1) { Width = 190, Height = 38, HorizontalAlignment = HorizontalAlignment.Left };
            Body.Children.Add(upd);
            var chk = new CheckBox { Content = "Update automatically", IsChecked = auto, FontSize = Ty.Body, Margin = new Thickness(0, 6, 0, 0), Foreground = new SolidColorBrush(k.Text) };
            chk.IsCheckedChanged += (s, e) => { if (setAuto != null) setAuto(chk.IsChecked == true); };
            ToolTip.SetTip(chk, "When Dawnloader starts it looks for a newer version, downloads it quietly and installs it when you close the app.");
            Body.Children.Add(chk);
            string url = null;
            Action<string, Color> say = (t, c) => { msg.Text = t; msg.Foreground = new SolidColorBrush(c); };
            Action showReady = () =>
            {
                upd.Text = "Restart now";
                say("Version " + SelfUpdate.PendingVersion + " is downloaded. It installs when you close Dawnloader, or you can restart now.", k.Ok);
            };
            if (SelfUpdate.PendingVersion != null) showReady();
            upd.Click += async () =>
            {
                if (SelfUpdate.PendingVersion != null)
                {
                    if (Busy) { say("Finish the current downloads first, then restart.", k.Warn); return; }
                    if (restart != null) restart();
                    return;
                }
                if (url != null) { Platform.OpenUrl(url); return; }
                upd.IsEnabled = false; say("Checking GitHub...", k.Muted);
                var r = await Updates.Check();
                string exe;
                if (r.Error != null) { upd.IsEnabled = true; say(r.Error.Contains("404") ? "No release is published on GitHub yet." : "Couldn't reach GitHub. Check your internet connection and try again.", k.Bad); }
                else if (r.Newer && r.AssetUrl != null && SelfUpdate.CanReplace(out exe))
                {
                    try
                    {
                        say("Downloading version " + r.Latest + "...", k.Muted);
                        await SelfUpdate.StageOrReuse(r.AssetUrl, r.Latest, exe, p => Avalonia.Threading.Dispatcher.UIThread.Post(() => say("Downloading version " + r.Latest + "... " + (int)(p * 100) + "%", k.Muted)));
                        SelfUpdate.PendingVersion = r.Latest; showReady();
                    }
                    catch { url = r.Url; upd.Text = "Download it"; say("Version " + r.Latest + " is available, but it couldn't be installed automatically. Download it and replace this app.", k.Warn); }
                    upd.IsEnabled = true;
                }
                else if (r.Newer) { upd.IsEnabled = true; url = r.Url; upd.Text = "Download it"; say("Version " + r.Latest + " is available (you have " + AppInfo.Version + "). Download it, then replace this app with it.", k.Ok); }
                else { upd.IsEnabled = true; say("You have the latest version (" + AppInfo.Version + ").", k.Ok); }
            };
            OkButton();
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
                "Only the sites of the links you add (to check, preview and download them), those sites' icons for the header, and the official download pages of the helper tools when you install or update them. When it starts, Dawnloader asks this project's GitHub page for the newest version number and, if there is one, downloads it and installs it when you close the app. Turn that off with 'Update automatically' in About; 'Check for updates' there does it on demand.",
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
