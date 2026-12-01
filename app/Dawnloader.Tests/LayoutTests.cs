using System.Linq;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Dawnloader.Ui;
using Xunit;

namespace Dawnloader.Tests
{
    public class LayoutTests
    {
        [AvaloniaFact]
        public void LayoutHasEveryControl()
        {
            Fake.Setup(Fake.NewDir("notools"));
            var w = new MainWindow(); w.Show();
            var texts = w.GetVisualDescendants().OfType<FlatButton>().Select(b => b.Text).ToList();
            foreach (var t in new[] { "Paste", "Clear", "Download", "Details", "Change...", "Open" }) Assert.Contains(t, texts);
            Assert.Equal("Ready.", w.StatusText);
            Assert.Equal(940, w.Width); Assert.Equal(840, w.Height);
            Assert.Equal(860, w.MinWidth); Assert.Equal(680, w.MinHeight);
            var cards = w.GetVisualDescendants().OfType<Card>().Select(c => c.Title).ToList();
            Assert.Equal(new[] { "Paste your links", "Choose what you want", "Check and download" }, cards);
            w.Close();
        }

        [AvaloniaFact]
        public void CheckBoxesAreWideEnoughForTheirText()
        {
            Fake.Setup(Fake.NewDir("notools"));
            var w = new MainWindow(); w.Show();
            foreach (var cb in w.GetVisualDescendants().OfType<CheckBox>())
            {
                cb.Measure(Avalonia.Size.Infinity);
                Assert.True(cb.Bounds.Width >= cb.DesiredSize.Width - 1, cb.Content + ": " + cb.Bounds.Width + " < " + cb.DesiredSize.Width);
            }
            w.Close();
        }

        [AvaloniaFact]
        public void BuiltInControlsTakeTheSkinAccent()
        {
            Fake.Setup(Fake.NewDir("notools"));
            var w = new MainWindow(); w.Show();
            Skins.Set("Forest");
            object v; Assert.True(w.TryFindResource("SystemAccentColor", w.ActualThemeVariant, out v));
            Assert.Equal(Skins.Make("Forest").Accent, (Avalonia.Media.Color)v);
            Skins.Set("Crimson"); w.Close();
        }

        [AvaloniaFact]
        public void AudioModeSwapsOptionRows()
        {
            Fake.Setup(Fake.NewDir("notools"));
            var w = new MainWindow(); w.Show();
            Assert.True(w.VideoRow.IsVisible); Assert.False(w.AudioRow.IsVisible);
            w.PickAudio();
            Assert.False(w.VideoRow.IsVisible); Assert.True(w.AudioRow.IsVisible);
            Assert.Equal("Plays everywhere - the safe choice.", w.AudioHint);
            w.Close();
        }
    }
}
