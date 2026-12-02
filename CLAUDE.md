# CLAUDE.md - project guide

Dawnloader: one-click media downloader around yt-dlp, ffmpeg, deno and aria2, for Windows, Linux and Mac.
.NET 8 + Avalonia 11 (code-only UI, no XAML) in `app/`. The original PowerShell version is retired and removed (see git history).

## Layout
- `app/Dawnloader.Core` - engine, settings, updates (`Engine.cs`, `DlProgress.cs`, `Settings.cs`, `Updates.cs`, `SelfUpdate.cs`, `AppInfo.cs` holds the version).
- `app/Dawnloader` - the window: `MainWindow*.cs`, `Ui/` (hand-drawn controls, skins, dialogs, queue list).
- `app/Dawnloader.Tests` - xunit + Avalonia.Headless (`[AvaloniaFact]`). Needs fake yt-dlp/ffmpeg wrappers in the sandbox (`Fake.cs`).
- `tools/package.sh <win-x64|linux-x64|osx-arm64|osx-x64>` - makes a release package. `tools/update-manifests.py <ver> <windows.zip>` - Scoop/winget manifests.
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
- Chapters: "Split chapters" = `--split-chapters` on the whole file. A partial choice fetches only the chosen ranges (`--download-sections "*start-end"`, files named by start second in a temporary folder, renamed "NN - title"); if that fails it falls back to the whole file cut into a temporary folder.
- Updates: at start, at most once a day (switch in About), only the version number is fetched and a newer one is announced in the status line. Nothing is downloaded until About > Update now. Installed by Scoop/winget (`SelfUpdate.ManagedBy`): About points to `scoop update` / `winget upgrade` instead.
- Queue: Pause kills yt-dlp and Resume restarts it (yt-dlp continues the .part file); a row's stop icon skips just that link; "Retry failed" re-runs failed/cancelled ones. A system notification is shown when a run ends while the window is not in front.
- Distribution: `tools/update-manifests.py` writes `bucket/dawnloader.json` (Scoop; this repo is the bucket) and `packaging/winget/<ver>/` (for a PR to microsoft/winget-pkgs); the release workflow runs it on full releases.
- Adult sites are blocked; DRM-protected sites cannot be downloaded.

## Not verified
Real Mac run, Windows code signing (unsigned: SmartScreen warns), real Instagram/X/Google sign-in.
