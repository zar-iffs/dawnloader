using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Avalonia.Headless.XUnit;
using Dawnloader;
using Dawnloader.Core;
using Xunit;

namespace Dawnloader.Tests
{
    // a chapter file cut out of a long video must be a normal, seekable file that is only as long as the chapter
    public class ChapterFileTidyTests
    {
        static string Ff { get { return Platform.FindTool("ffmpeg", new[] { Fake.FakeBin }); } }
        static void Run(params string[] a)
        {
            var psi = new ProcessStartInfo(Ff) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true };
            psi.ArgumentList.Add("-v"); psi.ArgumentList.Add("error"); psi.ArgumentList.Add("-y");
            foreach (var x in a) psi.ArgumentList.Add(x);
            using (var p = Process.Start(psi)) { string e = p.StandardError.ReadToEnd(); p.WaitForExit(); Assert.True(p.ExitCode == 0, e); }
        }

        // 20 s fragmented mp4 that carries the chapter list of a 2h37 video
        static string Make(string dir)
        {
            var meta = new StringBuilder(";FFMETADATA1\ntitle=Whole video\n");
            for (int i = 0; i < 21; i++) meta.Append("[CHAPTER]\nTIMEBASE=1/1000\nSTART=" + i * 450000 + "\nEND=" + (i + 1) * 450000 + "\ntitle=Chapter " + (i + 1) + "\n");
            string m = Path.Combine(dir, "meta.txt"); File.WriteAllText(m, meta.ToString());
            string f = Path.Combine(dir, "chapter.mp4");
            Run("-f", "lavfi", "-i", "testsrc=size=160x90:rate=10", "-f", "lavfi", "-i", "sine=frequency=440", "-i", m, "-t", "20", "-map", "0:v", "-map", "1:a", "-map_metadata", "2", "-map_chapters", "2",
                "-c:v", "libx264", "-g", "20", "-c:a", "aac", "-movflags", "frag_keyframe+empty_moov+default_base_moof", f);
            return f;
        }
        static int Count(byte[] d, string tag)
        {
            var t = Encoding.ASCII.GetBytes(tag); int n = 0;
            for (int i = 0; i + 4 <= d.Length; i++) if (d[i] == t[0] && d[i + 1] == t[1] && d[i + 2] == t[2] && d[i + 3] == t[3]) n++;
            return n;
        }
        static int Index(byte[] d, string tag)
        {
            var t = Encoding.ASCII.GetBytes(tag);
            for (int i = 0; i + 4 <= d.Length; i++) if (d[i] == t[0] && d[i + 1] == t[1] && d[i + 2] == t[2] && d[i + 3] == t[3]) return i;
            return -1;
        }

        [Fact]
        public void ATidiedChapterFileIsPlainSeekableAndCarriesNoChaptersOfTheWholeVideo()
        {
            Fake.Setup(Fake.FakeBin);
            string dir = Fake.NewDir("tidy"); string f = Make(dir);
            Assert.True(Count(File.ReadAllBytes(f), "moof") > 0, "test file should start out fragmented");
            var e = new Engine(a => a()); e.Ffmpeg = Ff;
            Assert.True(e.TidyMedia(f));
            var d = File.ReadAllBytes(f);
            Assert.Equal(0, Count(d, "moof"));                                   // not fragmented any more
            Assert.True(Index(d, "moov") < Index(d, "mdat"), "index must come first");   // faststart: seekable while still loading
            Assert.Equal(0, Count(d, "chpl"));                                   // none of the 21 chapters of the whole video
            Assert.InRange(Engine.ProbeSeconds(Ff, f), 19.5, 20.6);
            Assert.Empty(Directory.GetFiles(dir, "*.tidy*"));                    // no leftovers
        }

        [Fact]
        public void ATidyThatFailsLeavesTheFileAsItWas()
        {
            Fake.Setup(Fake.FakeBin);
            string dir = Fake.NewDir("tidy2"); string f = Path.Combine(dir, "broken.mp4"); File.WriteAllText(f, "not a video");
            var e = new Engine(a => a()); e.Ffmpeg = Ff;
            Assert.False(e.TidyMedia(f));
            Assert.Equal("not a video", File.ReadAllText(f));
            Assert.Empty(Directory.GetFiles(dir, "*.tidy*"));
        }
    }
}
