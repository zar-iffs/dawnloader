using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia.Headless.XUnit;
using Dawnloader.Ui;
using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Dawnloader.Tests
{
    public class EngineWiringTests
    {
        const string Yt = "https://www.youtube.com/watch?v=J9Skrt_rxI8";

        [AvaloniaFact]
        public void PastedLinkBecomesReadyRow()
        {
            Fake.Setup(Fake.FakeBin);
            var w = new MainWindow(); w.Show();
            w.SetLinksText(Yt); w.FlushLinks();
            Assert.Single(w.Rows);
            Assert.True(Fake.Wait(() => w.Engine.Items[0].State == 2, 30), "status: " + w.Engine.Items[0].Status);
            var row = w.Rows[0];
            Assert.Equal("1080p H.264", row.Item.Status);       // a ready video row shows the format it will get
            Assert.NotEqual(Yt, row.Item.TitleText);
            Assert.StartsWith("1 link", w.SummaryText);
            w.Close();
        }

        [AvaloniaFact]
        public void HundredRowsKeepTheirRowWhenALinkIsAdded()
        {
            Fake.Setup(Fake.NewDir("notools"));
            var w = new MainWindow(); w.Show();
            var urls = Enumerable.Range(0, 100).Select(i => "https://example.com/v/" + i).ToList();
            w.SetLinksText(string.Join("\n", urls)); w.FlushLinks();
            Assert.Equal(100, w.Rows.Count);
            var before = w.Rows.ToList();
            w.SetLinksText(string.Join("\n", urls) + "\nhttps://example.com/v/new"); w.FlushLinks();
            Assert.Equal(101, w.Rows.Count);
            for (int i = 0; i < 100; i++) Assert.Same(before[i], w.Rows[i]);
            w.Close();
        }

        [AvaloniaFact]
        public void MissingToolsShowsInstallButton()
        {
            Fake.Setup(Fake.NewDir("notools"));
            var w = new MainWindow(); w.Show();
            Assert.Equal("Install missing tools", w.UpdateButtonText);
            Assert.Contains("yt-dlp MISSING", w.ToolsText);
            w.SetLinksText(Yt); w.FlushLinks();
            Assert.Single(w.Rows);
            Assert.Equal("Checking...", w.Rows[0].Item.Status);
            w.Close();
        }

        [AvaloniaFact]
        public void SettingsAreLoadedAndSaved()
        {
            string data = Fake.Setup(Fake.NewDir("notools"));
            string f = Path.Combine(data, "Dawnloader", "dawnloader-settings.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(f));
            File.WriteAllLines(f, new[] { "OutDir=/tmp/dawn-out-x", "Mode=Audio", "AFmt=3", "Skin=Forest" });
            var w = new MainWindow(); w.Show();
            Assert.True(w.AudioRow.IsVisible);
            Assert.Equal("Lossless copy of the original audio - large files.", w.AudioHint);
            Assert.Equal("Forest", Skins.Cur.Name);
            Assert.Equal("/tmp/dawn-out-x", w.OutDirText);
            w.PickVideo();
            w.Close();
            var saved = File.ReadAllLines(f);
            Assert.Contains("Mode=Video", saved); Assert.Contains("Skin=Forest", saved); Assert.Contains("OutDir=/tmp/dawn-out-x", saved);
            Skins.Set("Crimson");
        }

        [AvaloniaFact]
        public void CloseStopsDownload()
        {
            Fake.Setup(Fake.FakeBin);
            Fake.MediaServer();      // a real, slow (40 KB/s) download that would keep running for minutes
            Environment.SetEnvironmentVariable("FAKE_SLEEP", "60");
            try
            {
                var w = new MainWindow(); w.Show();
                w.OutDirText = Fake.NewDir("out");
                w.SetLinksText(Yt); w.FlushLinks();
                Assert.True(Fake.Wait(() => w.Engine.Items[0].State == 2, 30));
                w.ClickDownload();
                Assert.True(Fake.Wait(() => w.Engine.Busy && Fake.Children().Contains("yt-dlp"), 15), "download did not start: " + Fake.Children());
                Assert.True(w.CancelVisible);
                w.Close();
                Assert.True(Fake.Wait(() => !Fake.Children().Contains("yt-dlp") && !Fake.Children().Contains("sleep"), 2), "still running 2 s after closing: " + Fake.Children());
            }
            finally { Environment.SetEnvironmentVariable("FAKE_SLEEP", null); }
        }
    }
}
