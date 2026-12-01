using System.IO;
using System.Linq;
using Avalonia.Headless.XUnit;
using Dawnloader.Core;
using Dawnloader.Ui;
using Xunit;

namespace Dawnloader.Tests
{
    public class ClipTests
    {
        const string Yt = "https://www.youtube.com/watch?v=J9Skrt_rxI8";     // 3:00:12 long

        [Theory]
        [InlineData("1:30", 90)]
        [InlineData("1:02:03", 3723)]
        [InlineData("2m5s", 125)]
        [InlineData("45", 45)]
        [InlineData("1:99", -1)]
        [InlineData("abc", -1)]
        [InlineData("", -1)]
        public void ParseTimeReadsClockTimes(string text, double want)
        {
            Assert.Equal(want, Fmtx.ParseTime(text));
        }

        static MainWindow ReadyWindow()
        {
            Fake.Setup(Fake.FakeBin);
            var w = new MainWindow(); w.Show();
            w.SetLinksText(Yt); w.FlushLinks();
            Assert.True(Fake.Wait(() => w.Engine.Items[0].State == 2, 30));
            w.SelectRow(0);
            return w;
        }

        [AvaloniaFact]
        public void EmptyListExplainsTheClipBox()
        {
            Fake.Setup(Fake.NewDir("notools"));
            var w = new MainWindow(); w.Show();
            Assert.Equal("Add a link, then trim it here to download only a part.", w.ClipItemText);
            w.Close();
        }

        [AvaloniaFact]
        public void ClipTextAndBarAgree()
        {
            var w = ReadyWindow();
            var it = w.Engine.Items[0];
            Assert.Equal(it.Title, w.ClipItemText);
            Assert.Equal("Whole video  ·  3:00:12", w.ClipResultText);
            w.ClipStartText = "0:30"; w.ClipEndText = "1:00";
            Assert.Equal(30, it.ClipStart); Assert.Equal(60, it.ClipEnd);
            Assert.Equal(30, w.Bar.Start); Assert.Equal(60, w.Bar.End);
            Assert.StartsWith("Clip: 0:30 of 3:00:12", w.ClipResultText);
            Assert.Equal("0:30 clip", it.LenText);
            Assert.True(w.WholeVideoVisible);
            w.Close();
        }

        [AvaloniaFact]
        public void BadClipTextShowsRedAndKeepsTheClip()
        {
            var w = ReadyWindow();
            var it = w.Engine.Items[0];
            w.ClipStartText = "1:99";
            Assert.Equal("Start time isn't valid - try 1:30.", w.ClipResultText);
            Assert.False(it.HasClip);
            w.ClipStartText = "0:10";                 // a valid start is used at once (as in the Windows app)
            w.ClipEndText = "0:05";
            Assert.Equal("End must be after the start.", w.ClipResultText);
            Assert.Equal(10, it.ClipStart); Assert.NotEqual(5, it.ClipEnd);
            w.Close();
        }

        [AvaloniaFact]
        public void RowIconsFollowTheRowState()
        {
            var w = ReadyWindow();
            var row = w.Rows[0];
            Assert.Equal(new[] { "cut", "clear" }, row.IconNames());
            var f = Path.Combine(Fake.NewDir("done"), "x.mp4"); File.WriteAllText(f, "x");
            row.Item.DonePath = f; row.Item.Done = true;
            Assert.Equal(new[] { "cut", "refresh", "folder", "clear" }, row.IconNames());
            w.Close();
        }

        [AvaloniaFact]
        public void RemoveIconRemovesTheLink()
        {
            var w = ReadyWindow();
            w.ClickRowIcon(w.Rows[0], "clear");
            Assert.Empty(w.Rows);
            Assert.DoesNotContain("J9Skrt_rxI8", w.LinksText);
            w.Close();
        }

        [AvaloniaFact]
        public void ClipIconFocusesTheClipBoxAndBadgeShows()
        {
            var w = ReadyWindow();
            w.ClickRowIcon(w.Rows[0], "cut");
            Assert.True(w.ClipStartFocused);
            w.ClipStartText = "0:30"; w.ClipEndText = "1:00";
            Assert.Equal("Clip", RowView.Badge(w.Rows[0].Item));
            w.Close();
        }
    }
}
