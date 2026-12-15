**Dawnloader** - paste links, pick quality, click Download. One free, open-source app for **Windows, Linux and Mac**.

## Downloads (pick yours)
- **Windows**: `Dawnloader-2026.12.17-windows.zip` - unzip, run `Dawnloader.exe`
- **Linux (x64)**: `Dawnloader-2026.12.17-linux-x64.tar.gz` - extract, run `Dawnloader/Dawnloader`
- **Mac**: not built for this release; use the Mac files from 2026.12.10
- **Windows with Scoop**: `scoop bucket add dawnloader https://github.com/zar-iffs/dawnloader` then `scoop install dawnloader`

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
- **Not signed yet**: Windows may show a SmartScreen warning (More info > Run anyway) and Mac asks you to right-click > Open. Code signing is planned.
- **Updates**: once a day at start the app looks up the newest version number and tells you (switch in About). Nothing is downloaded until you click Update now (Windows and Linux; on Mac, download the new version yourself). Installed with Scoop: `scoop update dawnloader`.
- Linux is x64 only. The Mac apps have not been tested on a real Mac yet.

## New in 2026.12.17
- **Chapters: no more rewriting of the whole video.** The title tag is now added to each chapter file as it is cut, instead of yt-dlp rewriting the entire (multi-GB) download first. That rewrite was the slowest step.
- **Chapters are much faster.** Only the chapters you tick are cut out of the downloaded video (one quick copy each). Before, every chapter of a long video was cut and the unwanted ones thrown away, and the cover was embedded in the whole file first.
- **Chapters: back to the reliable way.** Picking chapters downloads the whole video and cuts the chosen chapters out of it (the range download stalled on some videos). Each chapter file is tidied so players show its own length and can seek. Slower for very long videos, but it finishes.
- **Fixed: stuck at "Adding cover" when downloading chapters.** Chapter downloads no longer run the cover-art step that could stall; the chapter files still get their title tags.
- **Fixed: window "Not Responding" at "Adding cover + tags" / tidying chapter files.** The tidy-up of the chapter files now runs in the background, so the window stays responsive and shows "Tidying chapter files 3 of 21".
- **Chapter files are now normal, seekable files.** A chapter cut out of a long video could show the length of the whole video in players like VLC and not allow seeking. Each chapter file is now rewritten (no re-encoding) with the index up front and without the whole video's chapter list. The Details log shows each file's length.
- **The time left is always visible while downloading.** It was being cut off by the narrow Status column and by long titles. The row now reads e.g. "Chapter 2/6 · 45% · 3 min left", and the bottom line starts with the progress and time left, then the title.
- **Pause and Resume** while downloading; Resume carries on from where it stopped.
- **Stop just one link:** the square on a row skips that link and the others carry on.
- **Retry failed:** one button runs again only the links that failed or were cancelled.
- **Drag and drop** links, or a .txt file of links, onto the window.
- **A pop-up when the downloads finish** while you are in another window.
- **New versions are announced:** once a day at start Dawnloader looks up the newest version number and says so in the status line (turn off in About). Nothing is downloaded until you click Update now.
- **Install with Scoop:** `scoop bucket add dawnloader https://github.com/zar-iffs/dawnloader` then `scoop install dawnloader`.
- Fixed in 2026.12.8: the window is no longer cut off at the top and bottom when it opens.
- Earlier: choose which chapters to download (2026.12.6); split chapters for video (2026.12.5).
- Earlier in 2026.12.4: text size (palette button, or Ctrl + / Ctrl - / Ctrl 0) with a smaller automatic size on short screens.
- If you are on 2026.12.1 or 2026.12.2, install this version by hand once; after that Update now works.

Please report problems as issues.

The downloads are not code-signed yet, so Windows may show a SmartScreen warning (More info > Run anyway).
