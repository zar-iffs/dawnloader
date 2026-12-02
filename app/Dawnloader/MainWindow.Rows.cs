// Clip box (card 2, right) and the per-row buttons and menu of the list - ported from the Windows app.
using System;
using System.Collections.Generic;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Dawnloader.Core;
using Dawnloader.Ui;

namespace Dawnloader
{
    public partial class MainWindow
    {
        Item clipItem; bool clipSync;

        // ---- for tests
        public void SelectRow(int i) { list.Select(list.All[i]); }
        public string ClipItemText { get { return lblClipItem.Text; } }
        public string ClipResultText { get { return lblClipRes.Text; } }
        public string ClipStartText { get { return tClipS.Text; } set { tClipS.Text = value; } }
        public string ClipEndText { get { return tClipE.Text; } set { tClipE.Text = value; } }
        public ClipBar Bar { get { return clipBar; } }
        public bool WholeVideoVisible { get { return btnWhole.IsVisible; } }
        public bool ClipStartFocused { get { return tClipS.IsFocused; } }
        public string LinksText { get { return txtLinks.Text ?? ""; } }
        public void ClickRowIcon(RowView r, string icon) { r.Press(icon); }

        static string Clock(double sec) { return sec <= 0 ? "0:00" : Fmtx.Dur(sec); }

        // which item the clip box shows: the selected row, else the one shown before, else the only link
        void SyncClip()
        {
            if (clipBox == null || list == null || Engine == null) return;
            Item want = list.SelectedRow != null ? list.SelectedRow.Item : null;
            if (want == null && clipItem != null && Engine.Items.Contains(clipItem)) want = clipItem;
            if (want == null && Engine.Items.Count == 1) want = Engine.Items[0];
            clipItem = want; RefreshClip();
        }

        void ClipText(TextBlock t, string s, Func<Skin, Color> c)
        {
            t.Text = s; t.Foreground = new SolidColorBrush(c(Skins.Cur));
        }

        void RefreshClip()
        {
            var it = clipItem; bool ok = Engine.Clippable(it) && !busy;
            clipSync = true;
            string help = "Drag the handles, or type times like 1:30.";
            if (it == null)
            {
                ClipText(lblClipItem, Engine.Items.Count == 0 ? "Add a link, then trim it here to download only a part." : "Click a video in the list below to trim it.", k => k.Muted);
                clipBar.Set(0, 0, 0); tClipS.Text = ""; tClipE.Text = ""; lblClipRes.Text = ""; help = "";
            }
            else
            {
                ClipText(lblClipItem, it.Title, k => k.Text); ToolTip.SetTip(lblClipItem, it.Title);
                if (!Engine.Clippable(it))
                {
                    clipBar.Set(0, 0, 0); tClipS.Text = ""; tClipE.Text = "";
                    clipResAccent = false;
                    ClipText(lblClipRes, it.IsPlaylist ? "Playlists can't be trimmed." : it.Kind == "drive" ? "Google Drive files can't be trimmed." : it.State == 3 ? "This link didn't load." : "Checking the link...", k => k.Muted);
                    help = it.IsPlaylist ? "Pick a single video to trim it." : "";
                }
                else
                {
                    double dur = it.Duration, a = it.HasClip ? it.ClipStart : 0, z = it.HasClip ? it.ClipEnd : dur;
                    clipBar.Set(dur, a, z > 0 ? z : 0);
                    if (!tClipS.IsFocused) tClipS.Text = Clock(a);
                    if (!tClipE.IsFocused) tClipE.Text = z > 0 ? Clock(z) : "";
                    ClipResult();
                    if (dur <= 0) help = "Length unknown - type the start and end.";
                    else if (it.HasClip)
                    {
                        string dd; double full = Est.ForItem(it, GetOpts(), out dd);
                        help = "Fetches the whole video" + (full > 0 ? " (" + Fmtx.Bytes(full) + ")" : "") + " at full speed, then cuts your clip.";
                    }
                }
            }
            lblClipHelp.Text = help;
            btnWhole.IsVisible = ok && it.HasClip;
            clipBar.IsEnabled = ok; tClipS.IsEnabled = ok; tClipE.IsEnabled = ok;
            clipSync = false;
        }

        void ClipResult()
        {
            var it = clipItem; if (it == null) return;
            string size = it.SizeText ?? "";
            if (it.HasClip)
            {
                double end = it.Duration > 0 ? Math.Min(it.ClipEnd, it.Duration) : it.ClipEnd;
                clipResAccent = true;
                ClipText(lblClipRes, "Clip: " + Fmtx.Dur(Math.Max(1, end - it.ClipStart)) + (it.Duration > 0 ? " of " + Fmtx.Dur(it.Duration) : "") + (size != "" && size != "?" ? "   ·   " + size : ""), k => k.Accent);
            }
            else
            {
                clipResAccent = false;
                ClipText(lblClipRes, "Whole " + (tAudio.IsChecked ? "audio" : "video") + (it.Duration > 0 ? "  ·  " + Fmtx.Dur(it.Duration) : ""), k => k.Muted);
            }
        }

        void ClipTyped()
        {
            if (clipSync || !Engine.Clippable(clipItem) || busy) return;
            var it = clipItem; double dur = it.Duration;
            double a = Fmtx.ParseTime(tClipS.Text), z = (tClipE.Text ?? "").Trim() == "" ? (dur > 0 ? dur : -2) : Fmtx.ParseTime(tClipE.Text);
            string err = null;
            if (a < 0) err = "Start time isn't valid - try 1:30.";
            else if (z == -2) err = "Type an end time.";
            else if (z < 0) err = "End time isn't valid - try 2:45.";
            else if (dur > 0 && a >= dur) err = "Start is after the end.";
            else if (z <= a) err = "End must be after the start.";
            if (err != null) { clipResAccent = false; ClipText(lblClipRes, err, k => k.Bad); return; }
            if (dur > 0 && z > dur) z = dur;
            ApplyClip(a, z);
        }

        void ClipDragged(bool fin)
        {
            if (clipSync || clipItem == null) return;
            clipSync = true; tClipS.Text = Clock(clipBar.Start); tClipE.Text = Clock(clipBar.End); clipSync = false;
            if (fin) ApplyClip(clipBar.Start, clipBar.End);
            else { clipResAccent = true; ClipText(lblClipRes, "Clip: " + Fmtx.Dur(Math.Max(1, clipBar.End - clipBar.Start)), k => k.Accent); }
        }

        void ApplyClip(double a, double z)
        {
            var it = clipItem; if (it == null) return;
            if (a <= 0.5 && it.Duration > 0 && z >= it.Duration - 0.5) it.ClipStart = it.ClipEnd = -1;
            else { it.ClipStart = a; it.ClipEnd = z; it.ChapterSel = null; }   // a clip replaces a chapter choice
            Engine.Recompute(it); UpdateSummary();
        }

        void ClipWhole()
        {
            if (clipItem == null) return;
            clipItem.ClipStart = clipItem.ClipEnd = -1; Engine.Recompute(clipItem); UpdateSummary();
        }

        // the list of chapters: tick the ones to keep
        public ChaptersWindow ChaptersDialog;
        async void ChooseChapters(Item it)
        {
            var w = new ChaptersWindow(it);
            ChaptersDialog = w;
            try { await w.ShowDialog(this); } finally { ChaptersDialog = null; }
            if (w.Saved) { Engine.SetChapters(it, w.Chosen); UpdateSummary(); RefreshClip(); (it.Row as RowView)?.Refresh(); }
        }

        void FocusClip(Item it)
        {
            var r = it.Row as RowView; if (r != null) { list.Select(r); list.Reveal(r); }
            clipItem = it; RefreshClip();
            tClipS.Focus(); tClipS.SelectAll();
        }

        // ---------------- row buttons
        void RowIcon(RowView row, string icon, Rect where)
        {
            var it = row.Item;
            switch (icon)
            {
                case "cut": FocusClip(it); break;
                case "chapters": ChooseChapters(it); break;
                case "folder": ShowInFolder(it.DonePath); break;
                case "refresh": Engine.DownloadAgain(it); UpdateSummary(); break;
                case "clear": RemoveLink(it); break;
                case "stop": Engine.StopItem(it); break;
                case "list":
                    {
                        list.Select(row);
                        var menu = new ContextMenu();
                        bool whole = it.IsPlaylist;
                        menu.Items.Add(MenuItem((whole ? "" : "✓  ") + "Only this video", () => Engine.SetPlaylist(it, false)));
                        menu.Items.Add(MenuItem((whole ? "✓  " : "") + (Engine.IsMix(it.Url) ? "The whole YouTube Mix (auto-generated, can be long)" : "The whole playlist"), () => Engine.SetPlaylist(it, true)));
                        menu.PlacementTarget = row; menu.Placement = PlacementMode.Bottom; menu.HorizontalOffset = 0;
                        menu.PlacementRect = where;
                        menu.Open(row);
                    }
                    break;
            }
        }

        static MenuItem MenuItem(string text, Action a)
        {
            var m = new MenuItem { Header = text, FontSize = Ty.Body }; m.Click += (s, e) => a(); return m;
        }

        void DoAction(Item it)
        {
            switch (it.Action)
            {
                case "show": if (it.DonePath != null) ShowInFolder(it.DonePath); else OpenFolder(); break;
                case "firefox":
                    cbCookies.SelectedIndex = 1;    // OptionsChanged re-checks the failed links signed in
                    SetStatus("Sign-in set to Firefox - be signed in to the site in Firefox. Checking again...", "");
                    break;
                case "update": if (!busy) UpdateOrInstall(); break;
                case "retry": Engine.Retry(it); UpdateSummary(); break;
                case "again": Engine.DownloadAgain(it); UpdateSummary(); break;
            }
        }

        void ShowRowMenu(RowView row)
        {
            var it = row.Item; var m = new ContextMenu();
            if (!busy)
            {
                if (Engine.InPlaylist(it))
                {
                    if (it.IsPlaylist) m.Items.Add(MenuItem("Download only this video", () => Engine.SetPlaylist(it, false)));
                    else m.Items.Add(MenuItem(Engine.IsMix(it.Url) ? "Download the whole YouTube Mix (auto-generated, can be long)" : "Download the whole playlist", () => Engine.SetPlaylist(it, true)));
                }
                if (Engine.Clippable(it))
                {
                    m.Items.Add(MenuItem(it.HasClip ? "Change the clip" : "Download only a part (clip)", () => FocusClip(it)));
                    if (it.HasClip) m.Items.Add(MenuItem("Download the whole video", () => { it.ClipStart = it.ClipEnd = -1; Engine.Recompute(it); UpdateSummary(); }));
                }
                if (it.Archived || (it.IsPlaylist && it.PlHave > 0 && !it.ForceAgain) || it.Done)
                    m.Items.Add(MenuItem("Download again", () => { Engine.DownloadAgain(it); UpdateSummary(); }));
                if (m.Items.Count > 0) m.Items.Add(new Separator());
            }
            if (it.DonePath != null && File.Exists(it.DonePath)) m.Items.Add(MenuItem("Show in folder", () => ShowInFolder(it.DonePath)));
            m.Items.Add(MenuItem("Copy link", async () => { if (Clipboard != null) await Clipboard.SetTextAsync(it.Url); }));
            if (!busy) m.Items.Add(MenuItem("Remove from list", () => RemoveLink(it)));
            m.Items.Add(MenuItem("Open download folder", () => OpenFolder()));
            m.Open(row);
        }

        void RemoveLink(Item it)
        {
            var keep = new List<string>();
            foreach (var line in (txtLinks.Text ?? "").Replace("\r", "").Split('\n'))
            {
                var urls = Engine.UrlsIn(line);
                if (urls.Count == 1 && urls[0] == it.Url) continue;
                keep.Add(line);
            }
            txtLinks.Text = string.Join("\n", keep);
            FlushLinks();
        }

        void ShowInFolder(string path)
        {
            if (path == null || !File.Exists(path)) { OpenFolder(); return; }
            Platform.ShowInFolder(path);
        }
    }
}
