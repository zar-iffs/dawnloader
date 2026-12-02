# Dawnloader

**Paste links, pick the quality, click Download.** A free, open-source video and audio downloader for **Windows, Linux and Mac**, built around
yt-dlp, ffmpeg, deno and aria2. It works with YouTube, TikTok, Instagram, Facebook, X, Google Drive and 1000+ other sites (adult sites are not supported).
Nothing is uploaded anywhere; everything runs on your computer. No account, no ads, no tracking.

![Dawnloader](docs/screens/dawnloader-app-glass.png)
<sub>Screenshots: the Linux build with sample links. The Windows and Mac windows look the same.</sub>

## Download
Get the newest version from the **[Releases page](https://github.com/zar-iffs/dawnloader/releases/latest)**:

| System | File | Run it |
|---|---|---|
| Windows | `Dawnloader-<version>-windows.zip` | unzip, run `Dawnloader.exe` |
| Linux (x64) | `Dawnloader-<version>-linux-x64.tar.gz` | extract, run `Dawnloader/Dawnloader` |
| Mac (Apple silicon / Intel) | `Dawnloader-<version>-mac-arm64.zip` / `-mac-x64.zip` | unzip, right-click `Dawnloader.app` > Open the first time |

No installer and no PowerShell. On first start the app offers to download its helper tools (yt-dlp, ffmpeg, deno, aria2, about 185 MB) into your user folder; no admin rights needed.

- **Not signed yet:** Windows may show a SmartScreen warning (More info > Run anyway), and Mac asks you to right-click > Open once (or run `xattr -dr com.apple.quarantine Dawnloader.app`). Free signing for Windows has been applied for.
- **Updating:** open About (the **i** button) > Check for updates > Update now. It works on Windows and Linux; on Mac, download the new version yourself. Nothing is checked or downloaded in the background.

## What it does
- **Paste links** (or turn on "Catch copied links") and see each title, length and estimated size before downloading. Playlists and Google Drive files and folders (including private ones) work too.
- **Video or audio only:** quality up to 4K, MP4 / MKV / WEBM, or MP3 / M4A / OPUS / FLAC / WAV / original audio.
- **Clip a part:** drag the handles or type start and end times; instant, or frame-exact with "Exact".
- **Split chapters** (audio or video): a podcast or long mix with chapters becomes one file per chapter, in a folder. Click the chapters button on a video's row to tick only the chapters you want; the rest are discarded. Video chapters are cut without re-encoding, so a chapter can start a second or two early.
- English subtitles, cover art and title tags, skips what you already downloaded, one-click fixes in the list (Update yt-dlp, Use Firefox sign-in, Retry).
- **Sign in with your browser's saved login** only when a link needs it (private or age-restricted videos).
- **Shut down when finished:** a 60-second countdown with Cancel; skipped if anything failed.
- Five skins (Crimson, Midnight, Glass, Ocean, Forest) and an adjustable text size (palette button, or Ctrl + / Ctrl - / Ctrl 0); the window fits small laptop screens.

![Audio only, Forest skin](docs/screens/dawnloader-app-forest-audio.png)
![Midnight skin](docs/screens/dawnloader-app-midnight.png)

## Limitations
- **Adult sites are not supported;** their links are refused.
- **Copy-protected (DRM) services such as Netflix or Spotify can't be downloaded.**
- Only download content you own, that is licensed for reuse, or that you have permission to save.
- Private, age-restricted or sign-in-only videos (and most Instagram links) need a browser chosen under "Sign in with"; Firefox works best.
- YouTube sometimes blocks downloads; click "Update yt-dlp" first, which fixes most errors.
- Linux builds are x64 only. The Mac builds have not been tested on a real Mac yet.

## Privacy
No account, no ads, no tracking. The app only connects to the sites of the links you add (plus their
icons for the header) and to GitHub / gyan.dev when installing or updating the helper tools or when you click Check for updates.
Nothing is checked or downloaded in the background.

## Code signing policy
Windows downloads are planned to be signed once the project is accepted by SignPath Foundation (not signed yet).
Free code signing provided by [SignPath.io](https://signpath.io), certificate by [SignPath Foundation](https://signpath.org).

- **Team roles:** author, reviewer and approver - [zar-iffs](https://github.com/zar-iffs) (sole maintainer). Every release is approved by hand before it is signed.
- **What is signed:** only Windows programs built from this repository by GitHub Actions. The helper tools Dawnloader downloads later (yt-dlp, ffmpeg, deno, aria2) are not part of the download and are not signed by this project.
- **Privacy:** this program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it. See [Privacy](#privacy).

## Classic Windows version
The original PowerShell + WinForms version (Windows only) keeps working and updating as before. Download [`releases/Dawnloader-2026.11.zip`](releases/Dawnloader-2026.11.zip),
extract it and double-click `Start Dawnloader.bat` (or keep `dist/Dawnloader.ps1` and `Start Dawnloader.bat` together in one folder).
Its settings sit next to `Dawnloader.ps1`; history and cached icons are in `%LOCALAPPDATA%\Dawnloader`.

![Classic version](docs/screens/dawnloader-crimson.png)

## Develop
- **App (Windows, Linux, Mac):** .NET 8 and Avalonia, in `app/`. Build with `dotnet build app/Dawnloader.sln`, test with `dotnet test app/Dawnloader.sln`, package with `tools/package.sh <win-x64|linux-x64|osx-arm64|osx-x64>`.
  Releases are built by GitHub Actions (`.github/workflows/release.yml`). Plan and notes: `docs/cross-platform.md`.
- **Classic version:** `python3 tools/build.py` turns `src/ytd.cs` and `src/launcher.template.ps1` into `dist/Dawnloader.ps1`. See `CLAUDE.md` for its constraints and test setup.

## Disclaimer
For downloading content you own, that is licensed for reuse, or that you have permission to save.
Respect each site's terms and copyright law. Dawnloader does not bypass DRM and is not affiliated with
any of the sites it supports. Provided as is, without warranty (MIT licence).
