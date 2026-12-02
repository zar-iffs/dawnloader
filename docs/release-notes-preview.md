**Dawnloader** - paste links, pick quality, click Download. One free, open-source app for **Windows, Linux and Mac**.

## Downloads (pick yours)
- **Windows**: `Dawnloader-2026.12.7-windows.zip` - unzip, run `Dawnloader.exe`
- **Linux (x64)**: `Dawnloader-2026.12.7-linux-x64.tar.gz` - extract, run `Dawnloader/Dawnloader`
- **Mac**: `Dawnloader-2026.12.7-mac-arm64.zip` (Apple silicon) or `-mac-x64.zip` (Intel) - unzip, right-click Dawnloader > Open the first time

On first start the app offers to download its helper tools (yt-dlp, ffmpeg, deno, aria2) into your user folder. No admin rights needed.

## What it does
- **Many sites**: YouTube, TikTok, Instagram, Facebook, X, Google Drive (including private files), direct video links, and 1000+ more through yt-dlp.
- **Video or audio only**: choose the quality (up to 4K) and the format (MP4, MKV, WEBM; or MP3, M4A, OPUS, FLAC, WAV).
- **Check before you download**: every link is listed with its length and estimated size first. Playlists are supported.
- **Clip a part**: trim a video to just the part you want.
- **Extras**: English subtitles, cover art and title tags, a link catcher that picks up links as you copy them, sign-in using your browser's login for private or age-restricted videos, five skins, adjustable text size.
- **Podcasts**: split a long audio or video file into one file per chapter, in a folder named after it, or tick just the chapters you want. Video chapters are cut without re-encoding, so a chapter can start a second or two early.
- **Shut down when finished**: 60-second countdown with Cancel; skipped if anything failed.
- **Private**: no account, no ads, no tracking. It contacts only the sites of your links, plus GitHub when you install helper tools or click Check for updates.

## Limitations
- **Adult sites are not supported.** Their links are refused.
- **Copy-protected (DRM) services such as Netflix or Spotify can't be downloaded.**
- Only download content you own, that is licensed for reuse, or that you have permission to save.
- Private, age-restricted or sign-in-only videos (and most Instagram links) need you to pick your browser under "Sign in with". Firefox works best.
- YouTube sometimes blocks downloads. Click "Update yt-dlp" first; that fixes most errors.
- **Not signed yet**: Windows may show a SmartScreen warning (More info > Run anyway) and Mac asks you to right-click > Open. Free signing for Windows has been applied for.
- **Updates**: About > Check for updates > Update now works on Windows and Linux. On Mac, download the new version yourself. Nothing is checked or downloaded in the background.
- Linux is x64 only. The Mac apps have not been tested on a real Mac yet.

## New in 2026.12.7
- **One progress and one time left per video.** The picture and the sound used to restart the time left when the second file began. Now both count together, weighted by size.
- **Splitting shows its progress:** "Splitting chapters 4 of 26", with a time left once a few are done.
- **The window opens in the middle of the screen and nothing is cut off at the top or bottom.** On some laptops the first window was a little too tall until you maximised it.
- About: "Check for updates" and "OK" now sit on one tidy row.
- Earlier: choose which chapters to download (2026.12.6); split chapters for video (2026.12.5).
- Earlier in 2026.12.4: text size (palette button, or Ctrl + / Ctrl - / Ctrl 0) with a smaller automatic size on short screens, and updates only when you ask.
- If you are on 2026.12.1 or 2026.12.2, install this version by hand once; after that Update now works.

The classic PowerShell version keeps working and updating as before. Please report problems as issues.

Code signing policy: free code signing provided by SignPath.io, certificate by SignPath Foundation (applied for; downloads are not signed yet). Roles and privacy statement: see the README.
