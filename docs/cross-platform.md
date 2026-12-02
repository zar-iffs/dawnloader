# Cross-platform Dawnloader (Windows, macOS, Linux)

Branch: `cross-platform`. Decided 2026-12-01: one Avalonia (.NET 8) app for all three systems replaces the
PowerShell + WinForms script once it reaches parity. Mac builds are unsigned (users right-click > Open once).
No Mac or Linux test machine: Linux is tested in the sandbox, Mac only via the CI build.

## Layout
- `app/Dawnloader.Core` - no window code. Models (Fmt, Item, Opts, Est), Adult, Web, Runner, Json, Platform, AppInfo.
  `Platform` holds everything that differs per system: data/tools folder, tool search path, install hints,
  kill process tree, show in folder, open URL, cookie browsers.
- `app/Dawnloader` - the Avalonia window (code only, no XAML): `MainWindow*.cs` (layout ported 1:1 from `Build()` in the original PowerShell version (removed from the repo; see the git history)
  through `Ui/AnchorCanvas`), `Ui/` (Skin, Icons + logo, Theme/Ty text helpers, Controls, Surfaces, Queue rows, Dialogs).
  Wordmark font Outfit SemiBold is bundled in `Assets/Fonts` (OFL licence beside it); app icon in `Assets/icon.png/.ico`.
- `app/Dawnloader.Tests` - xunit + Avalonia.Headless (`[AvaloniaFact]`). Needs the sandbox helpers (`Fake.cs`: fake yt-dlp dir,
  local media server on :8765, real yt-dlp/aria2/ffmpeg for the clip test) so it only runs there. Minimum window 920x780.
- `tools/package.sh RID` - self-contained single-file build, packed into `releases/new/`
  (Windows .zip with Dawnloader.exe, Linux .tar.gz, Mac .zip with a self-signed Dawnloader.app).
- `.github/workflows/build.yml` - builds all four targets; Mac targets run on macOS runners (codesign).

## Steps
1. [done] Solution, Core with platform layer, proof window, packaging, CI.
2. [done] Engine (`app/Dawnloader.Core/Engine.cs`, `EngineHelpers.cs`): link checking, queue, BuildArgs, aria2 + progress,
   retries/fallbacks, clip cut (copy and exact) + subtitle cut, history, adult block, sign-in args. Verified headless with
   `app/EngineSmoke` (real yt-dlp + aria2 + ffmpeg). Also in Core now: Google Drive (`EngineDrive.cs`), tool installer per OS
   (`ToolInstaller.cs`, checked on Linux), settings file (`Settings.cs`, same format as Windows), update check (`Updates.cs`, reads GitHub releases).
   (original note) Engine: move the download logic out of `MainForm` (the original PowerShell version, removed from the repo) into Core behind events
   (item changed, status, log, progress) - fetch, queue, BuildArgs, progress parsing, retries, aria2,
   clip cut + subtitles, Google Drive, download history, cookies, self-update, tool installer per OS.
3. [done] Avalonia window to parity (reviewed, merged to main 2026-12-01): header + tools line, paste box, Video/Audio options, list with thumbnails,
   row icons and clip bar, five skins, About/Terms/Privacy, Details log, supported sites, clipboard catcher.
   Also done in step 3: updates on request on Windows + Linux x64 (`SelfUpdate.cs`: About > Check for updates > Update now downloads to `<exe>.new`,
   swaps the program and restarts; nothing is checked or downloaded unless asked; the check reads the releases list so pre-releases
   are seen; Mac stays manual, no checksum yet);
   skins Crimson, Midnight, Glass (the default), Ocean, Forest; brand = sunrise mark + lowercase "dawnloader" in Outfit.
   Chapter split (`Opts.SplitChapters`, setting `Chapters`) works in audio and video mode via `--split-chapters`.
   Text size: `MainWindow.SetZoom` (80-125 %, Automatic = smaller when the window is under 800 px high; Ctrl +/-/0; setting `Zoom`) scales the whole window through a `LayoutTransformControl`, so the layout gets more room when smaller.
   Text everywhere uses one explicit font (`Ty.Family`, Inter); the window shrinks to fit short screens (`MainWindow.FitToScreen`);
   sign-in buttons show the real browser logos (`Assets/Browsers`, MIT licence file beside them).
4. [open] Release: GitHub Releases with the four downloads; the PowerShell version has since been retired.
5. [done] New features: "Shut down when finished" (checkbox in step 3; 60-second countdown with Cancel; skipped when any link failed, was
   cancelled or is still waiting; never remembered) and "Split into chapters" for audio (one file per chapter in a folder named after the video,
   the full-length file is removed once the chapter files exist; videos without chapters stay one file).
   Dropped by the owner: watch a channel (too messy). Not started: plain file links.

## Per-system notes
- Tools installer: Windows downloads .exe/.zip as today. Mac/Linux: yt-dlp (`yt-dlp_macos`, `yt-dlp_linux`) and
  deno have official binaries; ffmpeg needs a static build; aria2 has no official Mac/Linux binary, so point to brew/apt.
- Windows-only today and to replace: clipboard listener (use a timer poll), dark title bar, DPI call, explorer /select.

## Known gaps
- Settings use the classic file name (`dawnloader-settings.txt`), keep keys they do not know and save atomically, but the file lives in the
  app's own data folder, not next to the classic script. On first start the app picks up the classic file if it sits next to the program.
  Classic does not know `AutoUpdate`, so it drops that key when it saves.
- The copied-link catcher still has to read the clipboard on a timer (no change event exists); it slows from 0.7 s to 3 s while nothing changes.
- Pasting is capped at 2,000 links at once.
