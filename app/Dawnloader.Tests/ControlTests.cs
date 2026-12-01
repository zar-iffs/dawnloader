using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Dawnloader.Ui;
using Xunit;

namespace Dawnloader.Tests
{
    public class ControlTests
    {
        static Panel Top(Control c, double w, double h) { c.Width = w; c.Height = h; c.HorizontalAlignment = HorizontalAlignment.Left; c.VerticalAlignment = VerticalAlignment.Top; var p = new Panel(); p.Children.Add(c); return p; }

        [AvaloniaFact]
        public void ButtonClickFiresOnlyWhenEnabled()
        {
            var b = new FlatButton("Download", "download", 0); int n = 0; b.Click += () => n++;
            var w = Shots.Host(Top(b, 200, 50), 300, 100);
            w.MouseDown(new Point(100, 25), MouseButton.Left); w.MouseUp(new Point(100, 25), MouseButton.Left);
            Assert.Equal(1, n);
            b.IsEnabled = false;
            w.MouseDown(new Point(100, 25), MouseButton.Left); w.MouseUp(new Point(100, 25), MouseButton.Left);
            Assert.Equal(1, n);
        }

        [AvaloniaFact]
        public void ButtonsRepaintOnSkinChange()
        {
            Skins.Set("Crimson");
            var b = new FlatButton("", "", 0);
            var w = Shots.Host(Top(b, 200, 50), 300, 100);
            Assert.Equal(Skins.Make("Crimson").Accent, Shots.Pixel(w, 100, 10));
            Skins.Set("Midnight");
            Assert.Equal(Skins.Make("Midnight").Accent, Shots.Pixel(w, 100, 10));
            Skins.Set("Crimson");
        }

        [AvaloniaFact]
        public void TileClickRaisesPickedAndShowsChecked()
        {
            Skins.Set("Crimson");
            var t = new Tile("Video", "Picture + sound", "video"); int n = 0; t.Picked += () => n++;
            var w = Shots.Host(Top(t, 240, 50), 300, 100);
            var before = Shots.Pixel(w, 120, 2);
            w.MouseDown(new Point(150, 25), MouseButton.Left); w.MouseUp(new Point(150, 25), MouseButton.Left);
            Assert.Equal(1, n);
            t.IsChecked = true;
            Assert.NotEqual(before, Shots.Pixel(w, 120, 2));       // border turns accent
        }

        [AvaloniaFact]
        public void ChoiceRowClickKeysAndPickAgain()
        {
            var r = new ChoiceRow();
            r.Items.Add(new ChoiceRow.Choice { Value = 0, Text = "Off" });
            r.Items.Add(new ChoiceRow.Choice { Value = 1, Letter = "F" });
            r.Items.Add(new ChoiceRow.Choice { Value = 5, IconName = "file" });
            int changed = 0, picked = 0; r.SelectionChanged += () => changed++; r.Picked += () => picked++;
            var w = Shots.Host(Top(r, 200, 32), 300, 100);
            var chips = r.ChipRects();
            Assert.Equal(3, chips.Count);
            var c1 = chips[1].Center;
            w.MouseDown(c1, MouseButton.Left); w.MouseUp(c1, MouseButton.Left);
            Assert.Equal(1, r.SelectedIndex); Assert.Equal(1, changed);
            w.MouseDown(c1, MouseButton.Left); w.MouseUp(c1, MouseButton.Left);
            Assert.Equal(1, picked); Assert.Equal(1, changed);
            r.Focus(); w.KeyPress(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null);
            Assert.Equal(5, r.SelectedIndex);
            w.KeyPress(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null);
            Assert.Equal(5, r.SelectedIndex);
        }

        [AvaloniaFact]
        public void ClipBarClampsHandles()
        {
            var c = new ClipBar(); c.Set(100, 10, 50); int moved = 0, released = 0; c.Changed += done => { if (done) released++; else moved++; };
            var w = Shots.Host(Top(c, 220, 44), 300, 100);
            // start handle at x = 10 + 0.1*200 = 30; drag it far right past the end handle
            w.MouseDown(new Point(30, 12), MouseButton.Left); w.MouseMove(new Point(215, 12)); w.MouseUp(new Point(215, 12), MouseButton.Left);
            Assert.True(c.Start <= c.End - 1, "start " + c.Start + " end " + c.End);
            Assert.Equal(50, c.End);
            // end handle dragged off the right edge stops at the duration
            w.MouseDown(new Point(110, 12), MouseButton.Left); w.MouseMove(new Point(400, 12)); w.MouseUp(new Point(400, 12), MouseButton.Left);
            Assert.Equal(100, c.End);
            Assert.True(moved > 0); Assert.Equal(2, released);
        }

        [AvaloniaFact]
        public void BarClampsValue()
        {
            var b = new Bar(); b.Value = 2; Assert.Equal(1, b.Value); b.Value = -1; Assert.Equal(0, b.Value);
        }
    }
}
