// First cross-platform window: proves the shared core, tool lookup and process plumbing work on Windows, macOS and Linux.
// The full Dawnloader window is rebuilt on top of this step by step.
using System;
using System.Collections.Generic;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Dawnloader.Core;

namespace Dawnloader
{
    public class MainWindow : Window
    {
        readonly TextBlock tools = new TextBlock { TextWrapping = TextWrapping.Wrap };
        readonly TextBox log = new TextBox { IsReadOnly = true, AcceptsReturn = true, FontFamily = new FontFamily("Consolas,Menlo,DejaVu Sans Mono,monospace"), Height = 260 };

        public MainWindow()
        {
            Title = "Dawnloader"; Width = 760; Height = 520;
            var panel = new StackPanel { Margin = new Thickness(20), Spacing = 12 };
            panel.Children.Add(new TextBlock { Text = "Dawnloader " + AppInfo.Version + "  ·  " + Platform.Current, FontSize = 22, FontWeight = FontWeight.Bold });
            panel.Children.Add(tools);
            var btn = new Button { Content = "Run yt-dlp --version", HorizontalAlignment = HorizontalAlignment.Left };
            btn.Click += (s, e) => RunVersion();
            panel.Children.Add(btn);
            panel.Children.Add(log);
            Content = panel;
            ShowTools();
        }

        List<string> dirs;
        string Tool(string n) { return Platform.FindTool(n, dirs); }

        void ShowTools()
        {
            dirs = Platform.ToolSearchPath(AppContext.BaseDirectory);
            var lines = new List<string>();
            foreach (var n in new[] { "yt-dlp", "ffmpeg", "deno", "aria2c" })
            {
                string f = Tool(n);
                lines.Add(n + ":  " + (f ?? "missing  →  " + Platform.InstallHint(n)));
            }
            lines.Add("Settings and tools folder:  " + Platform.DataDir);
            lines.Add("Downloads go to:  " + Platform.DefaultDownloads);
            tools.Text = string.Join("\n", lines);
        }

        void RunVersion()
        {
            string y = Tool("yt-dlp");
            if (y == null) { log.Text += "yt-dlp not found.\n"; return; }
            var r = new Runner(a => Dispatcher.UIThread.Post(a));
            r.Line += s => log.Text += s + "\n";
            r.Exited += c => log.Text += "(exit code " + c + ")\n";
            r.Start(y, new List<string> { "--version" }, string.Join(Path.PathSeparator.ToString(), dirs));
        }
    }
}
