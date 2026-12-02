// Links dropped on the window: text dragged from a browser, or .txt / .url / .webloc files holding links
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Dawnloader.Core;

namespace Dawnloader
{
    public partial class MainWindow
    {
        void InitDrop()
        {
            DragDrop.SetAllowDrop(this, true);
            AddHandler(DragDrop.DragOverEvent, (s, e) => { e.DragEffects = e.Data.Contains(DataFormats.Text) || e.Data.Contains(DataFormats.Files) ? DragDropEffects.Copy : DragDropEffects.None; });
            AddHandler(DragDrop.DropEvent, (s, e) =>
            {
                var files = new List<string>();
                var items = e.Data.GetFiles(); if (items != null) foreach (var f in items) { var p = f.TryGetLocalPath(); if (p != null) files.Add(p); }
                int n = DropLinks(e.Data.GetText(), files);
                SetStatus(n == 0 ? "No new links in what was dropped." : "Added " + (n == 1 ? "1 link." : n + " links."), n == 0 ? "warn" : "ok");
                e.Handled = true;
            });
        }

        // adds the links found in the text and in small text files; returns how many were new
        public int DropLinks(string text, IEnumerable<string> files)
        {
            var found = new List<string>();
            found.AddRange(Engine.UrlsIn(text));
            foreach (var f in files ?? Enumerable.Empty<string>())
            {
                try
                {
                    var fi = new FileInfo(f);
                    if (!fi.Exists || fi.Length > 1024 * 1024) continue;
                    foreach (Match m in Regex.Matches(File.ReadAllText(f), @"https?://[^\s""'<>]+", RegexOptions.IgnoreCase)) found.Add(m.Value);
                }
                catch { }
            }
            var have = Engine.UrlsIn(txtLinks.Text);
            var add = Engine.UrlsIn(string.Join("\n", found)).Where(u => !have.Contains(u)).ToList();
            if (add.Count == 0) return 0;
            string cur = (txtLinks.Text ?? "").TrimEnd();
            txtLinks.Text = (cur == "" ? "" : cur + "\n") + string.Join("\n", add);
            FlushLinks();
            return add.Count;
        }
    }
}
