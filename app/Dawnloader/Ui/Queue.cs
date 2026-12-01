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
            Cell(g, Item.TitleText, new Rect(Cols.ThumbW + 8, 0, tw - Cols.ThumbW - 16, H), k.Text, false, false);
            x = tw;
            Cell(g, Item.LenText, new Rect(x + 8, 0, Cols.Length - 16, H), k.Text, true, false); x += Cols.Length;
            Cell(g, Item.SizeText, new Rect(x + 8, 0, Cols.Size - 16, H), k.Text, true, false); x += Cols.Size;
            Cell(g, Item.Status, new Rect(x + 8, 0, Cols.Status - 16, H), StatusColor(Item), false, Item.StatusKind == "bad");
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
        protected override void OnPointerExited(PointerEventArgs e) { Hot = false; InvalidateVisual(); base.OnPointerExited(e); }
        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            if (e.InitialPressMouseButton == MouseButton.Left && Clicked != null) Clicked(this);
            base.OnPointerReleased(e);
        }
    }

    public class QueueList : Border
    {
        public readonly StackPanel Rows = new StackPanel();
        readonly ScrollViewer scroll;
        readonly TextBlock empty;
        public RowView SelectedRow { get; private set; }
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
                if (r == null) { r = new RowView(it); r.Clicked += Select; r.Refresh(); }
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
