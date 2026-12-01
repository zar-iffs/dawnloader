**Preview of the new Dawnloader for Windows and Linux** - one app, nothing to install, same look and features as the Windows version, with automatic updates.

Downloads (pick yours):
- **Windows**: `Dawnloader-2026.12.2-windows.zip` - unzip, run `Dawnloader.exe`
- **Linux (x64)**: `Dawnloader-2026.12.2-linux-x64.tar.gz` - extract, run `Dawnloader/Dawnloader`
- **macOS**: not in this release yet (the Mac builds are added in a later one).

New in this version:
- **Split into chapters** (audio mode): a podcast or long mix with chapters becomes one file per chapter in a folder.
- **Shut down when finished**: 60-second countdown with Cancel; skipped if anything failed.
- The window fits your screen, real browser logos in the sign-in buttons, Glass is the default skin with a matching logo.
- Fixes: Restart now stays open if the update can't be installed; switching automatic updates off drops a downloaded update; leftover half-cut files are cleaned up; settings keep unknown keys and save safely; paste is capped at 2,000 links; the link catcher polls less while idle; Linux "Show in folder" no longer freezes and handles `#` and `?`.

On first start the app offers to download yt-dlp, ffmpeg, deno and aria2 into your user folder. Settings and history are kept in your user folder too (if the classic version's settings file sits next to this program, it is picked up on first start).

Preview: tested on Linux; the Windows build comes from the same code but has had little testing on Windows. Please report problems as issues. The classic PowerShell version keeps working and updating as before.
