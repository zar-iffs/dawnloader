// The download list in card 3: a column header, one hand-drawn row per link, and the empty-list message.
using System;
using System.Collections.Generic;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Dawnloader.Core;

namespace Dawnloader.Ui
{
    public static class Cols
    {
        public const double Length = 76, Size = 92, Status = 236, Icons = 8 + 5 * 28, ThumbW = 64, ThumbH = 36, RowH = 44, HeadH = 28;
        public static double Title(double total) { return Math.Max(160, total - Length - Size - Status - Icons); }
    }

    public class QueueHeader : SkinControl
    {
        public override void Render(DrawingContext g)
        {
            var k = Skins.Cur; double W = Bounds.Width, H = Bounds.Height;
            g.FillRectangle(new SolidColorBrush(k.ColHead), new Rect(0, 0, W, H));
            g.DrawLine(new Pen(new SolidColorBrush(k.Line), 1), new Point(0, H - 0.5), new Point(W, H - 0.5));
            double[] w = { Cols.Title(W), Cols.Length, Cols.Size, Cols.Status };
            string[] names = { "Title", "Length", "Size (est.)", "Status" };
            double x = 0;
            for (int i = 0; i < 4; i++)
            {
                var ft = Ty.Text(names[i], Ty.Small, false, k.Muted);
                double tx = i == 1 || i == 2 ? x + w[i] - 8 - ft.WidthIncludingTrailingWhitespace : x + 8;
                g.DrawText(ft, new Point(tx, (H - ft.Height) / 2));
                x += w[i];
            }
        }
    }

    // one link in the list
    public class RowView : SkinControl
    {
        public readonly Item Item;
        public Bitmap Thumb;
        public bool Selected, Hot;
        public event Action<RowView> Clicked;
        public event Action<RowView, string, Rect> IconClicked;   // icon name, where it is (for a menu under it)
        public event Action<RowView> PillClicked;
        public static Func<bool> Busy = () => false;
        public static Func<Item, bool> CanStop = it => false;
        string hotIcon; bool hotPill;

        // icons at the right end of the row, left to right. "Show in folder" always shows; the rest on hover or when selected.
        public List<string> IconNames()
        {
            var l = new List<string>(); var it = Item; bool free = !Busy();
            if (CanStop(it)) l.Add("stop");
            if (free && Engine.InPlaylist(it)) l.Add("list");
            if (free && Engine.Chaptered(it)) l.Add("chapters");
            if (free && Engine.Clippable(it)) l.Add("cut");
            if (free && !it.ForceAgain && (it.Archived || it.Done || (it.IsPlaylist && it.PlHave > 0))) l.Add("refresh");
            if (it.DonePath != null && File.Exists(it.DonePath)) l.Add("folder");
            if (free) l.Add("clear");
            return l;
        }
        public static string IconTip(Item it, string icon)
        {
            switch (icon)
            {
                case "list": return it.IsPlaylist ? "Playlist: download all, or only this video" : "In a playlist: download only this video, or the whole list";
                case "chapters": return it.ChapterSel != null ? "Chapters: keeping " + it.ChapterSel.Count + " of " + it.Chapters + " (click to change)" : "Choose which chapters to download (" + it.Chapters + " chapters)";
                case "cut": return it.HasClip ? "Change the clip (" + Clock(it.ClipStart) + " - " + Clock(it.ClipEnd) + ")" : "Download only a part (clip)";
                case "refresh": return "Download again";
                case "stop": return "Stop this one (the others carry on)";
                case "folder": return "Show in folder";
                case "clear": return "Remove from list";
            }
            return "";
        }
        static string Clock(double sec) { return sec <= 0 ? "0:00" : Fmtx.Dur(sec); }
        public static string Badge(Item it) { return it.HasClip ? "Clip" : it.ChapterSel != null ? it.ChapterSel.Count + "/" + it.Chapters + " chapters" : ""; }
        public static string ActionLabel(string a)
        {
            switch (a)
            {
                case "update": return "Update yt-dlp";
                case "firefox": return "Use Firefox sign-in";
                case "retry": return "Retry";
            }
            return null;    // "show" and "again" are row icons
        }

        bool Shown(string icon) { return icon == "folder" || Selected || Hot; }
        List<KeyValuePair<string, Rect>> IconRects()
        {
            var res = new List<KeyValuePair<string, Rect>>(); var icons = IconNames();
            double sz = 26, gap = 2, x = Bounds.Width - 6 - icons.Count * (sz + gap) + gap;
            foreach (var n in icons) { res.Add(new KeyValuePair<string, Rect>(n, new Rect(x, (Bounds.Height - sz) / 2, sz, sz))); x += sz + gap; }
            return res;
        }
        string IconAt(Point p, out Rect r)
        {
            r = default(Rect);
            foreach (var kv in IconRects()) if (kv.Value.Contains(p) && Shown(kv.Key)) { r = kv.Value; return kv.Key; }
            return null;
        }
        Rect PillRect()
        {
            string lab = ActionLabel(Item.Action); if (lab == null) return default(Rect);
            double cellRight = Cols.Title(Bounds.Width) + Cols.Length + Cols.Size + Cols.Status;
            double w = Math.Ceiling(Ty.Width(lab, Ty.Small, false)) + 18, h = 24;
            return new Rect(cellRight - w - 6, (Bounds.Height - h) / 2, w, h);
        }
        bool PillLive { get { return Item.Action != "" && ActionLabel(Item.Action) != null && !Busy(); } }

        public void Press(string icon)
        {
            foreach (var kv in IconRects()) if (kv.Key == icon) { if (IconClicked != null) IconClicked(this, icon, kv.Value); return; }
        }
        public RowView(Item it) { Item = it; Height = Cols.RowH; it.Row = this; }

        public void Refresh()
        {
            if (Item.Thumb != null && Thumb == null)
                try { using (var ms = new MemoryStream(Item.Thumb)) Thumb = Bitmap.DecodeToWidth(ms, (int)(Cols.ThumbW * 2)); } catch { }
            ToolTip.SetTip(this, string.IsNullOrEmpty(Item.Tip) ? null : Item.Tip);
            InvalidateVisual();
        }

        public static Color StatusColor(Item it)
        {
            var k = Skins.Cur;
            switch (it.StatusKind) { case "ok": return k.Ok; case "warn": return k.Warn; case "bad": return k.Bad; case "busy": return k.Accent; default: return k.Muted; }
        }

        public override void Render(DrawingContext g)
        {
            var k = Skins.Cur; double W = Bounds.Width, H = Bounds.Height;
            Color bg = Selected ? k.AccentTint : Hot ? k.Hover : k.Input;
            g.FillRectangle(new SolidColorBrush(bg), new Rect(0, 0, W, H));
            g.DrawLine(new Pen(new SolidColorBrush(k.Line), 1), new Point(0, H - 0.5), new Point(W, H - 0.5));
            double tw = Cols.Title(W), x = 0;
            // thumbnail (or a placeholder with a play icon)
            var tr = new Rect(4, (H - Cols.ThumbH) / 2 + 2, Cols.ThumbW - 6, Cols.ThumbH - 4);
            using (g.PushClip(new RoundedRect(tr, 4)))
            {
                if (Thumb != null)
                {
                    double sr = Thumb.Size.Width / Thumb.Size.Height, dr = tr.Width / tr.Height;
                    var src = sr > dr ? new Rect((Thumb.Size.Width - Thumb.Size.Height * dr) / 2, 0, Thumb.Size.Height * dr, Thumb.Size.Height)
                                      : new Rect(0, (Thumb.Size.Height - Thumb.Size.Width / dr) / 2, Thumb.Size.Width, Thumb.Size.Width / dr);
                    g.DrawImage(Thumb, src, tr);
                }
                else
                {
                    g.FillRectangle(new SolidColorBrush(k.Soft), tr);
                    double s = Cols.ThumbH * 0.45;
                    Icons.Draw(g, Item.IsPlaylist ? "list" : "play", new Rect(tr.X + (tr.Width - s) / 2, tr.Y + (tr.Height - s) / 2, s, s), k.Hint);
                }
            }
            double tx = Cols.ThumbW + 8;
            string badge = Badge(Item);
            if (badge != "")
            {
                double bw = Math.Ceiling(Ty.Width(badge, Ty.Small, false)) + 10, bh = 20; var br = new Rect(tx, (H - bh) / 2, bw, bh);
                g.DrawRectangle(new SolidColorBrush(k.Soft), null, br, 5, 5);
                Ty.DrawCenter(g, badge, Ty.Small, false, k.Muted, br);
                tx += bw + 6;
            }
            Cell(g, Item.TitleText, new Rect(tx, 0, tw - tx - 8, H), k.Text, false, false);
            x = tw;
            Cell(g, Item.LenText, new Rect(x + 8, 0, Cols.Length - 16, H), k.Text, true, false); x += Cols.Length;
            Cell(g, Item.SizeText, new Rect(x + 8, 0, Cols.Size - 16, H), k.Text, true, false); x += Cols.Size;
            var pr = PillRect();
            double right = pr.Width > 0 ? pr.X - 6 : x + Cols.Status - 8;
            Cell(g, Item.Status, new Rect(x + 8, 0, Math.Max(0, right - x - 8), H), StatusColor(Item), false, false);
            if (pr.Width > 0)
            {
                bool off = Busy();
                g.DrawRectangle(new SolidColorBrush(off ? k.Input : hotPill ? k.Soft : k.AccentTint), new Pen(new SolidColorBrush(off ? k.Line : k.Accent), 1), pr, 6, 6);
                Ty.DrawCenter(g, ActionLabel(Item.Action), Ty.Small, false, off ? k.TextOff : k.Accent, pr);
            }
            foreach (var kv in IconRects())
            {
                if (!Shown(kv.Key)) continue;
                var r = kv.Value; bool hot = kv.Key == hotIcon;
                bool on = (kv.Key == "cut" && Item.HasClip) || (kv.Key == "chapters" && Item.ChapterSel != null) || (kv.Key == "list" && Item.IsPlaylist);
                if (hot || on) g.DrawRectangle(new SolidColorBrush(hot ? k.Soft : k.AccentTint), null, r.Deflate(0.5), 6, 6);
                Color c = hot || on || kv.Key == "folder" ? k.Accent : k.Muted;
                if (kv.Key == "clear" && hot) c = k.Bad;
                Icons.Draw(g, kv.Key, r.Deflate(5), c);
            }
        }

        static void Cell(DrawingContext g, string s, Rect r, Color c, bool right, bool bold)
        {
            if (string.IsNullOrEmpty(s) || r.Width <= 4) return;
            var ft = Ty.Text(s, Ty.Body, bold, c);
            ft.MaxTextWidth = r.Width; ft.MaxLineCount = 1; ft.Trimming = TextTrimming.CharacterEllipsis;
            double w = Math.Min(r.Width, ft.WidthIncludingTrailingWhitespace);
            g.DrawText(ft, new Point(right ? r.Right - w : r.X, r.Y + (r.Height - ft.Height) / 2));
        }

        protected override void OnPointerEntered(PointerEventArgs e) { Hot = true; InvalidateVisual(); base.OnPointerEntered(e); }
        protected override void OnPointerExited(PointerEventArgs e) { Hot = false; hotIcon = null; hotPill = false; InvalidateVisual(); base.OnPointerExited(e); }
        protected override void OnPointerMoved(PointerEventArgs e)
        {
            var p = e.GetPosition(this); Rect r;
            string ic = IconAt(p, out r); bool pill = PillLive && PillRect().Contains(p);
            if (ic != hotIcon || pill != hotPill)
            {
                hotIcon = ic; hotPill = pill; InvalidateVisual();
                Cursor = new Cursor(ic != null || pill ? StandardCursorType.Hand : StandardCursorType.Arrow);
                ToolTip.SetTip(this, ic != null ? IconTip(Item, ic) : string.IsNullOrEmpty(Item.Tip) ? null : Item.Tip);
            }
            base.OnPointerMoved(e);
        }
        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton == MouseButton.Left)
            {
                var p = e.GetPosition(this); Rect r;
                if (Clicked != null) Clicked(this);
                string ic = IconAt(p, out r);
                if (ic != null) { if (IconClicked != null) IconClicked(this, ic, r); }
                else if (PillLive && PillRect().Contains(p) && PillClicked != null) PillClicked(this);
            }
            base.OnPointerReleased(e);
        }
        public event Action<RowView> DoubleClicked;
        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            if (e.ClickCount == 2 && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed && DoubleClicked != null) DoubleClicked(this);
            base.OnPointerPressed(e);
        }
    }

    public class QueueList : Border
    {
        public readonly StackPanel Rows = new StackPanel();
        readonly ScrollViewer scroll;
        readonly TextBlock empty;
        public RowView SelectedRow { get; private set; }
        public event Action<RowView, string, Rect> RowIcon;
        public event Action<RowView> RowPill, RowDouble, RowMenu;
        public void Reveal(RowView r) { r.BringIntoView(); }
        public event Action SelectionChanged;

        public QueueList()
        {
            BorderThickness = new Thickness(1);
            empty = new TextBlock { Text = "Your links will appear here with their size before you download.", FontSize = Ty.Body,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
            scroll = new ScrollViewer { Content = Rows, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
            var body = new Panel(); body.Children.Add(scroll); body.Children.Add(empty);
            var dock = new DockPanel();
            var head = new QueueHeader { Height = Cols.HeadH }; DockPanel.SetDock(head, Dock.Top);
            dock.Children.Add(head); dock.Children.Add(body);
            Child = dock;
            ApplySkin();
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); ApplySkin(); Skins.Changed += ApplySkin; }
        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { Skins.Changed -= ApplySkin; base.OnDetachedFromVisualTree(e); }

        public void ApplySkin()
        {
            var k = Skins.Cur;
            BorderBrush = new SolidColorBrush(k.Line); Background = new SolidColorBrush(k.Input);
            empty.Foreground = new SolidColorBrush(k.Muted);
        }

        // make the rows match the items: existing rows are kept (only new links get a new row)
        public void Sync(IList<Item> items)
        {
            var want = new List<Control>();
            foreach (var it in items)
            {
                var r = it.Row as RowView;
                if (r == null)
                {
                    r = new RowView(it); r.Clicked += Select; r.Refresh();
                    r.IconClicked += (row, icon, rect) => { if (RowIcon != null) RowIcon(row, icon, rect); };
                    r.PillClicked += row => { if (RowPill != null) RowPill(row); };
                    r.DoubleClicked += row => { if (RowDouble != null) RowDouble(row); };
                    r.ContextRequested += (s2, e2) => { Select(r); if (RowMenu != null) RowMenu(r); e2.Handled = true; };
                }
                want.Add(r);
            }
            var have = Rows.Children;
            bool prefix = have.Count <= want.Count;
            for (int i = 0; prefix && i < have.Count; i++) if (have[i] != want[i]) prefix = false;
            if (prefix) { for (int i = have.Count; i < want.Count; i++) have.Add(want[i]); }
            else { have.Clear(); have.AddRange(want); }
            if (SelectedRow != null && !want.Contains(SelectedRow)) Select(null);
            empty.IsVisible = want.Count == 0;
        }

        public List<RowView> All { get { var l = new List<RowView>(); foreach (var c in Rows.Children) l.Add((RowView)c); return l; } }

        public void Select(RowView r)
        {
            if (SelectedRow == r) return;
            if (SelectedRow != null) { SelectedRow.Selected = false; SelectedRow.InvalidateVisual(); }
            SelectedRow = r;
            if (r != null) { r.Selected = true; r.InvalidateVisual(); }
            if (SelectionChanged != null) SelectionChanged();
        }
    }
}
