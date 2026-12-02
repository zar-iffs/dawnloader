**Preview of the new Dawnloader for Windows and Linux** - one app, nothing to install, same look and features as the Windows version.

Downloads (pick yours):
- **Windows**: `Dawnloader-2026.12.4-windows.zip` - unzip, run `Dawnloader.exe`
- **Linux (x64)**: `Dawnloader-2026.12.4-linux-x64.tar.gz` - extract, run `Dawnloader/Dawnloader`
- **macOS (Apple silicon / Intel)**: `Dawnloader-2026.12.4-mac-arm64.zip` / `-mac-x64.zip` - unzip, right-click Dawnloader > Open the first time (the app is not signed yet).

New in this version:
- **Split into chapters** (audio mode): a podcast or long mix with chapters becomes one file per chapter in a folder.
- **Shut down when finished**: 60-second countdown with Cancel; skipped if anything failed.
- **Updates only when you ask**: About > Check for updates > Update now. Nothing is checked or downloaded in the background. If you are on 2026.12.1 or 2026.12.2, install this version by hand once; after that Update now works (pre-releases included).
- **Text size** (palette button, or Ctrl + / Ctrl - / Ctrl 0): the whole window can be made smaller or larger. On a short laptop screen it now starts smaller by itself, so the file list is no longer squeezed.
- The window fits your screen, real browser logos in the sign-in buttons, Glass is the default skin with a matching logo.
- Fixes: the update check now sees pre-releases; leftover half-cut files are cleaned up; settings keep unknown keys and save safely; paste is capped at 2,000 links; the link catcher polls less while idle; Linux "Show in folder" no longer freezes and handles `#` and `?`.

On first start the app offers to download yt-dlp, ffmpeg, deno and aria2 into your user folder. Settings and history are kept in your user folder too (if the classic version's settings file sits next to this program, it is picked up on first start).

Preview: tested on Linux; the Windows build comes from the same code but has had little testing on Windows. Please report problems as issues. The classic PowerShell version keeps working and updating as before.

Code signing policy: free code signing provided by SignPath.io, certificate by SignPath Foundation (applied for; Windows downloads are not signed yet). Roles and privacy statement: see the README.
