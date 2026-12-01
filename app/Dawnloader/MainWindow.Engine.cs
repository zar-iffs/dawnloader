// Connects the window to the download engine. (Filled in by plan tasks 4-6; stubs until then.)
using System;
using Dawnloader.Core;
using Dawnloader.Ui;

namespace Dawnloader
{
    public partial class MainWindow
    {
        bool busy, loading;
        bool BrowserShown(int v) { return true; }
        void OptionsChanged() { if (loading || tVideo == null) return; ApplyMode(); }
        void ShowSites() { }
        void ShowSkinMenu() { }
        void ShowAbout() { }
        void UpdateOrInstall() { }
        void StartDownloads() { }
        void CancelAll() { }
        void ShowLog() { }
        void PasteLinks() { }
        void PickCookiesFile() { }
        void ClipWhole() { }
        void ClipDragged(bool fin) { }
        void ClipTyped() { }
        void UpdateSummary() { }
        void OpenFolder() { }
        void Browse() { }
        void SyncClip() { }
    }
}
