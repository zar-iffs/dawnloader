# Cross-platform Dawnloader (Windows, macOS, Linux)

Branch: `cross-platform`. Decided 2026-12-01: one Avalonia (.NET 8) app for all three systems replaces the
PowerShell + WinForms script once it reaches parity. Mac builds are unsigned (users right-click > Open once).
No Mac or Linux test machine: Linux is tested in the sandbox, Mac only via the CI build.

## Layout
- `app/Dawnloader.Core` - no window code. Models (Fmt, Item, Opts, Est), Adult, Web, Runner, Json, Platform, AppInfo.
  `Platform` holds everything that differs per system: data/tools folder, tool search path, install hints,
  kill process tree, show in folder, open URL, cookie browsers.
- `app/Dawnloader` - the Avalonia window. Currently a proof window (tool check + runs yt-dlp).
- `tools/package.sh RID` - self-contained single-file build, packed into `releases/new/`
  (Windows .zip with Dawnloader.exe, Linux .tar.gz, Mac .zip with a self-signed Dawnloader.app).
- `.github/workflows/build.yml` - builds all four targets; Mac targets run on macOS runners (codesign).

## Steps
1. [done] Solution, Core with platform layer, proof window, packaging, CI.
2. [done] Engine (`app/Dawnloader.Core/Engine.cs`, `EngineHelpers.cs`): link checking, queue, BuildArgs, aria2 + progress,
   retries/fallbacks, clip cut (copy and exact) + subtitle cut, history, adult block, sign-in args. Verified headless with
   `app/EngineSmoke` (real yt-dlp + aria2 + ffmpeg). Also in Core now: Google Drive (`EngineDrive.cs`), tool installer per OS
   (`ToolInstaller.cs`, checked on Linux), settings file (`Settings.cs`, same format as Windows), update check (`Updates.cs`, reads GitHub releases; no silent self-replace).
   (original note) Engine: move the download logic out of `MainForm` (src/ytd.cs) into Core behind events
   (item changed, status, log, progress) - fetch, queue, BuildArgs, progress parsing, retries, aria2,
   clip cut + subtitles, Google Drive, download history, cookies, self-update, tool installer per OS.
3. Avalonia window to parity: header + tools line, paste box, Video/Audio options, list with thumbnails,
   row icons and clip bar, five skins, About/Terms/Privacy, Details log, supported sites, clipboard catcher.
4. Release: GitHub Releases with the four downloads; the old .ps1 updater points Windows users to the new app.
5. Then new features: shut down when done, plain file links, chapter split for music/podcasts, watch a channel.

## Per-system notes
- Tools installer: Windows downloads .exe/.zip as today. Mac/Linux: yt-dlp (`yt-dlp_macos`, `yt-dlp_linux`) and
  deno have official binaries; ffmpeg needs a static build; aria2 has no official Mac/Linux binary, so point to brew/apt.
- Windows-only today and to replace: clipboard listener (use a timer poll), dark title bar, DPI call, explorer /select.
