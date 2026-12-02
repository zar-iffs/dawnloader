# CLAUDE.md - project guide

Dawnloader: one-click media downloader around yt-dlp, ffmpeg, deno and aria2, for Windows, Linux and Mac.
.NET 8 + Avalonia 11 (code-only UI, no XAML) in `app/`. The original PowerShell version is retired and removed (see git history).

## Layout
- `app/Dawnloader.Core` - engine, settings, updates (`Engine.cs`, `DlProgress.cs`, `Settings.cs`, `Updates.cs`, `SelfUpdate.cs`, `AppInfo.cs` holds the version).
- `app/Dawnloader` - the window: `MainWindow*.cs`, `Ui/` (hand-drawn controls, skins, dialogs, queue list).
- `app/Dawnloader.Tests` - xunit + Avalonia.Headless (`[AvaloniaFact]`). Needs fake yt-dlp/ffmpeg wrappers in the sandbox (`Fake.cs`).
- `tools/package.sh <win-x64|linux-x64|osx-arm64|osx-x64>` - makes a release package.
- `.github/workflows`: `build.yml` (push), `release.yml` (tag + include_mac + prerelease), `edit-release.yml` (notes from `docs/release-notes-preview.md`).

## Commands
`dotnet build app/Dawnloader.sln`, `dotnet test app/Dawnloader.sln`.

## Release
Bump the version in `app/Dawnloader.Core/AppInfo.cs` and `app/Dawnloader/Dawnloader.csproj` (Version, InformationalVersion), update `docs/release-notes-preview.md`, push, then run the Release workflow (tag `vYYYY.MM.N`).
GitHub's macOS runners sometimes queue for a long time; re-run the Mac jobs later.

## Behaviour rules worth keeping
- `-S` format sorting; non-YouTube sites prefer H.264 up to 1080p; "Best available" keeps the highest resolution.
- YouTube 403: fall back across extractor-args player clients. Instagram usually needs sign-in.
- Stage-2 fetch uses `--print "%(.{fields})j"`: any metadata field the UI needs must be in that list.
- Chapters: `--split-chapters`; with a partial choice the chapters are cut into a temporary folder and only the chosen ones are moved out.
- Updates only on request (About > Check for updates). Nothing is checked or downloaded at start.
- Adult sites are blocked; DRM-protected sites cannot be downloaded.

## Not verified
Real Mac run, Windows code signing (unsigned: SmartScreen warns), real Instagram/X/Google sign-in.
