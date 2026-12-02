using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Dawnloader;
using Dawnloader.Core;
using Dawnloader.Ui;
using Xunit;

namespace Dawnloader.Tests
{
    public class ProgressAndWindowTests
    {
        [Fact]
        public void SizesAndSpeedsFromAria2AndYtDlpAreUnderstood()
        {
            Assert.Equal(1.2 * 1073741824, Fmtx.ParseSize("1.2GiB"), 0);
            Assert.Equal(345 * 1024, Fmtx.ParseSize("345KiB"), 0);
            Assert.Equal(1.20 * 1073741824, Fmtx.ParseSize("~ 1.20GiB"), 0);
            Assert.Equal(5 * 1048576, Fmtx.ParseSize("5.00MiB/s"), 0);
            Assert.Equal(0, Fmtx.ParseSize("0B"), 0);
            Assert.Equal(0, Fmtx.ParseSize("Unknown B/s") == 0 ? 0 : 1);
            Assert.Equal(0, Fmtx.ParseSize(""), 0);
        }

        [Fact]
        public void TimeLeftIsShownInPlainUnits()
        {
            Assert.Equal("45 s", Fmtx.Eta(45)); Assert.Equal("12 min", Fmtx.Eta(12 * 60 + 10)); Assert.Equal("1 h 05 min", Fmtx.Eta(3900)); Assert.Equal("", Fmtx.Eta(-1));
        }

        [Fact]
        public void TheVideoAndTheSoundShareOneProgressAndTheTimeLeftDoesNotStartOver()
        {
            const double video = 1000e6, audio = 50e6, speed = 10e6;
            var p = new DlProgress(); p.Reset(video + audio, 2);
            p.Sample(50, video, speed);
            Assert.InRange(p.Fraction, 0.45, 0.50);                                 // half the video is under half of everything, not 25 % and not 50 %
            double eta1 = p.EtaSeconds; Assert.InRange(eta1, 50, 60);                 // (500 + 50) MB left at 10 MB/s
            p.Sample(100, video, speed); p.NextPart();                                // the video is done, the sound starts
            p.Sample(0, audio, speed);
            Assert.InRange(p.Fraction, 0.94, 0.96);                                 // not back to 0 and not 50 %
            Assert.InRange(p.EtaSeconds, 4, 6);                                      // only the sound is left: a few seconds, not the video's time again
            p.Sample(100, audio, speed); Assert.Equal(1.0, p.Fraction, 3); Assert.Equal(0, p.EtaSeconds, 3);
        }

        [Fact]
        public void WithoutSizesEveryFileCountsTheSame()
        {
            var p = new DlProgress(); p.Reset(-1, 2);
            p.Sample(50, 0, 0); Assert.Equal(0.25, p.Fraction, 3); Assert.Equal(-1, p.EtaSeconds);
            p.NextPart(); p.Sample(50, 0, 0); Assert.Equal(0.75, p.Fraction, 3);
        }

        [Fact]
        public void TheCentreOfTheWorkAreaIsFoundAndTheWindowNeverLeavesIt()
        {
            var wa = new PixelRect(0, 0, 1920, 1020);                                // a 1080 px screen with a 60 px taskbar
            Assert.Equal(new PixelPoint(372, 10), MainWindow.CenterIn(wa, 1175, 1000));
            Assert.Equal(new PixelPoint(0, 0), MainWindow.CenterIn(wa, 2500, 1200));  // too big: top left, nothing hidden at the top or left
            var second = new PixelRect(1920, 0, 1280, 984);
            Assert.Equal(new PixelPoint(1920 + 140, 4), MainWindow.CenterIn(second, 1000, 976));
        }

        [AvaloniaFact]
        public void ARealWindowHeightSmallerThanAskedGetsATextSizeThatFitsIt()
        {
            Fake.Setup(Fake.FakeBin);
            var w = new MainWindow(); w.Show();
            w.MinHeight = 0; w.Height = 1000; Fake.Wait(() => false, 1);
            Assert.Equal(100, w.ZoomPercent);
            w.Height = 700; Fake.Wait(() => false, 1);                                  // the system makes the window shorter than asked
            Assert.Equal(MainWindow.AutoZoom(w.ClientSize.Height), w.ZoomPercent);
            Assert.True(w.ZoomPercent < 100);
            w.Height = 1000; Fake.Wait(() => false, 1);                                 // and taller again: back to normal size
            Assert.Equal(100, w.ZoomPercent);
            w.Close();
        }

        [AvaloniaFact]
        public void TheScaledAreaAlwaysGivesItsContentTheWindowSizeDividedByTheZoom()
        {
            var child = new AnchorCanvas { DesignWidth = 940, DesignHeight = 840, MinDesign = new Size(920, 780) };
            var host = new ScaleHost { Child = child, Zoom = 0.95 };
            var win = new Window { Content = host, Width = 940, Height = 840 }; win.Show();
            foreach (var h in new[] { 840.0, 766.0, 700.0, 840.0, 780.0, 766.0 })           // the window is shrunk and grown again, as at start-up
            {
                win.Height = h; Fake.Wait(() => false, 1); win.UpdateLayout();
                Assert.InRange(child.Bounds.Width, 940 / 0.95 - 1, 940 / 0.95 + 1); Assert.InRange(child.Bounds.Height, host.Bounds.Height / 0.95 - 1, host.Bounds.Height / 0.95 + 1);   // (layout rounding)
                Assert.True(host.Bounds.Height <= h + 0.5);
            }
            host.Zoom = 1; win.UpdateLayout(); Assert.InRange(child.Bounds.Width, 939, 941);
            win.Close();
        }

        [AvaloniaFact]
        public void TheDownloadButtonIsReallyDrawnAtTheBottomOfAShortWindow()
        {
            Fake.Setup(Fake.NewDir("notools"));
            var w = new MainWindow { MinHeight = 0, Width = 940, Height = 766 }; w.Show(); Fake.Wait(() => false, 1); w.UpdateLayout();
            var btn = w.GetVisualDescendants().OfType<FlatButton>().First(b => b.Text == "Download");
            var c = btn.TranslatePoint(new Point(btn.Bounds.Width * 0.15, btn.Bounds.Height - 6), w).Value;   // near its bottom edge, left of the label
            using (var frame = w.CaptureRenderedFrame())
            using (var fb = frame.Lock())
            {
                int x = (int)c.X, y = (int)c.Y; Assert.True(y < fb.Size.Height && x < fb.Size.Width, "outside the picture: " + c);
                var px = System.Runtime.InteropServices.Marshal.ReadInt32(fb.Address, y * fb.RowBytes + x * 4);
                bool bgra = fb.Format == Avalonia.Platform.PixelFormat.Bgra8888;
                int r = bgra ? (px >> 16) & 255 : px & 255, g = (px >> 8) & 255, b = bgra ? px & 255 : (px >> 16) & 255;
                Assert.True(r < 140 && b > 150, "the button's colour was expected, got " + r + "," + g + "," + b);   // the dark blue of the button, not the pale window background
            }
            w.Close();
        }

        [AvaloniaTheory]
        [InlineData(940, 766)]    // a 1080p laptop at 125 %: the window gets this much after the taskbar
        [InlineData(940, 700)]
        [InlineData(920, 780)]
        [InlineData(1100, 760)]
        public void NothingIsCutOffTheTopOrBottomOfAShortWindow(double width, double height)
        {
            Fake.Setup(Fake.NewDir("notools"));
            var w = new MainWindow { MinHeight = 0, MinWidth = 0, Width = width, Height = height }; w.Show(); Fake.Wait(() => false, 1); w.UpdateLayout();
            var client = w.ClientSize;
            var download = w.GetVisualDescendants().OfType<FlatButton>().First(b => b.Text == "Download");
            var bottom = download.TranslatePoint(new Point(0, download.Bounds.Height), w).Value;
            var header = w.GetVisualDescendants().OfType<HeaderPanel>().First();
            var top = header.TranslatePoint(new Point(0, 0), w).Value;
            var card = w.GetVisualDescendants().OfType<Card>().Last();
            var cardRight = card.TranslatePoint(new Point(card.Bounds.Width, 0), w).Value;
            Assert.True(top.Y >= -0.5, "header top " + top.Y);
            Assert.True(bottom.Y <= client.Height + 0.5, "Download bottom " + bottom.Y + " of " + client.Height);
            Assert.True(cardRight.X <= client.Width + 0.5 && cardRight.X >= client.Width * 0.9, "cards end at " + cardRight.X + " of " + client.Width);   // and they use the width
            w.Close();
        }

        [AvaloniaFact]
        public void ACheckedTextSizeIsNotChangedByTheWindowSize()
        {
            Fake.Setup(Fake.FakeBin);
            var w = new MainWindow(); w.Show(); w.SetZoom(110); w.MinHeight = 0;
            w.Height = 700; Fake.Wait(() => false, 1);
            Assert.Equal(110, w.ZoomPercent); w.SetZoom(0); w.Close();
        }

        [AvaloniaFact]
        public void TheAboutButtonsShareOneRowAtTheSameHeightWithOkOnTheRight()
        {
            var a = new AboutWindow(); a.Show(); a.UpdateLayout();
            var btns = a.GetVisualDescendants().OfType<FlatButton>().ToList();
            var check = btns.Single(b => b.Text == "Check for updates"); var ok = btns.Single(b => b.Text == "OK");
            Assert.Equal(check.Bounds.Height, ok.Bounds.Height);
            var pc = check.TranslatePoint(new Point(0, 0), a); var po = ok.TranslatePoint(new Point(0, 0), a);
            Assert.Equal(pc.Value.Y, po.Value.Y, 0.5);                                   // same line
            Assert.True(po.Value.X > pc.Value.X + check.Bounds.Width);                  // Check for updates left, OK right
            Assert.Equal(a.Bounds.Width - 22, po.Value.X + ok.Bounds.Width, 1.5);        // OK lines up with the right edge of the text
            a.Close();
        }

        [AvaloniaFact]
        public void SplittingShowsWhichChapterIsBeingCutOutOfHowMany()
        {
            try
            {
                Fake.Setup(Fake.FakeBin); Fake.MediaServer(); Environment.SetEnvironmentVariable("FAKE_RATE", "2M");
                var w = new MainWindow(); w.Show(); var outDir = Fake.NewDir("out"); w.OutDirText = outDir; w.PickAudio();
                w.SetLinksText("https://www.youtube.com/watch?v=chapz1abcd"); w.FlushLinks();
                Assert.True(Fake.Wait(() => w.Engine.Items[0].State == 2, 30));
                var it = w.Engine.Items[0]; var seen = new ConcurrentQueue<string>(); w.Engine.Changed += i => seen.Enqueue(i.Status ?? "");
                w.SplitChapters = true;   // every chapter: the whole file comes down and is cut here
                w.ClickDownload();
                Assert.True(Fake.Wait(() => it.Done || (it.Status ?? "").StartsWith("Failed"), 60), it.Status);
                Assert.Contains(seen, s => System.Text.RegularExpressions.Regex.IsMatch(s, @"^Splitting chapters \d of 3"));
                w.Close();
            }
            finally { Environment.SetEnvironmentVariable("FAKE_RATE", null); }
        }
    }
}
