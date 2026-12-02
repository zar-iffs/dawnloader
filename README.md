# Dawnloader

One-click Windows downloader for video and audio from YouTube, TikTok, Instagram, Facebook, X,
Google Drive and 1000+ other sites (adult sites are blocked). A PowerShell launcher plus a WinForms window (C#) around
yt-dlp / ffmpeg / deno / aria2. Nothing is uploaded anywhere; everything runs on your PC.

![Dawnloader](docs/screens/dawnloader-crimson.png)

## Features
- **Clip a part** - drag the handles or type start/end times; the video is fetched at full speed and your clip is cut on your PC (instant, or frame-exact with "Exact")
- Paste links (or turn on "Catch copied links") and see title, length and estimated size before downloading
- Video (quality + MP4/MKV/WEBM) or audio only (MP3, M4A, OPUS, FLAC, WAV or original)
- Playlists, Google Drive files and folders (including private ones), direct links
- Skips what you already downloaded; row icons to clip, re-download, show in folder or remove
- One-click fixes in the list (Update yt-dlp, Use Firefox sign-in, Retry)
- Sign in with your browser's saved login only when a link needs it
- Five skins: Crimson, Midnight, Glass, Sunrise, Forest (Glass shown below)

![Glass skin](docs/screens/dawnloader-glass.png)

## Use
Download [`releases/Dawnloader-2026.11.zip`](releases/Dawnloader-2026.11.zip), extract it, and double-click `Start Dawnloader.bat`
(or keep `dist/Dawnloader.ps1` and `Start Dawnloader.bat` together in one folder).
On first run the app offers to download yt-dlp, ffmpeg, deno and aria2 (~185 MB, no admin) into
`%LOCALAPPDATA%\Dawnloader\tools`.

## New cross-platform app (Windows, Mac, Linux) - preview
A single self-contained app (no PowerShell, nothing to install) is in `app/`; builds are produced by GitHub Actions
(Actions > Build cross-platform app > artifacts). It updates itself on Windows and Linux; on Mac download new versions yourself.
New there: **Split into chapters** for audio (podcasts and long mixes become one file per chapter) and **Shut down when finished**.
The Mac build is unsigned: unzip, then right-click `Dawnloader.app` > Open once (or run `xattr -dr com.apple.quarantine Dawnloader.app`).

## Privacy
No account, no ads, no tracking. The app only connects to the sites of the links you add (plus their
icons for the header) and to GitHub / gyan.dev when installing or updating the helper tools.
To update later: open About (the i button) and click Check for updates. The old script is kept as `Dawnloader.ps1.bak`.

Settings sit next to `Dawnloader.ps1`; download history and cached icons are in `%LOCALAPPDATA%\Dawnloader`.

## Code signing policy
Windows downloads are planned to be signed once the project is accepted by SignPath Foundation (not signed yet).
Free code signing provided by [SignPath.io](https://signpath.io), certificate by [SignPath Foundation](https://signpath.org).

- **Team roles:** author, reviewer and approver - [zar-iffs](https://github.com/zar-iffs) (sole maintainer). Every release is approved by hand before it is signed.
- **What is signed:** only Windows programs built from this repository by GitHub Actions. The helper tools Dawnloader downloads later (yt-dlp, ffmpeg, deno, aria2) are not part of the download and are not signed by this project.
- **Privacy:** this program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it. See [Privacy](#privacy).

## Develop
    python3 tools/build.py        # src/ytd.cs + src/launcher.template.ps1 -> dist/Dawnloader.ps1

See `CLAUDE.md` for architecture, constraints and the test setup.

## Disclaimer
For downloading content you own, that is licensed for reuse, or that you have permission to save.
Respect each site's terms and copyright law. Dawnloader does not bypass DRM and is not affiliated with
any of the sites it supports. Provided as is, without warranty (MIT licence).
