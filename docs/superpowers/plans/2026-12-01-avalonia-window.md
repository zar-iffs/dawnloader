# Avalonia Main Window (Step 3) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace the proof window in `app/Dawnloader` with the real Dawnloader window, looking and behaving like the Windows app (`src/ytd.cs`, `MainForm`) on Windows, macOS and Linux.

**Architecture:** Code-only Avalonia 11 (no XAML) so the WinForms layout code ports line-for-line. The window only displays and forwards: all download work goes through `Dawnloader.Core.Engine` events (`Changed`, `ListChanged`, `Log`, `Status`, `Progress`, `BusyChanged`, `NeedTools`). Custom drawing (icons, header gradient, clip bar, tiles) is ported from the GDI+ code to Avalonia `DrawingContext`.

**Tech Stack:** .NET 8, Avalonia 11.2.3 (+ Avalonia.Fonts.Inter for identical text on all systems), Avalonia.Headless.XUnit for window tests.

**Spec:** `docs/cross-platform.md` step 3, plus the reference screenshot of the current Windows window (`src/ytd.cs` `MainForm.Build()` is the layout source of truth). User decision: keep the current UI, no major rearrangement.

## Global Constraints

- Same five skins with the exact colour values from `src/ytd.cs` `T.MakeSkin`: Crimson (default), Midnight, Glass, Sunrise, Forest.
- Same sizes: window 940x840, minimum 860x680, margin 16, header 72, footer 84, card 1 height 122, card 2 height 240, clip box width 356.
- Same wording for every label, button, hint, tooltip and status text as `src/ytd.cs` (copy them, do not rephrase).
- Settings via `Dawnloader.Core.Settings` (file format shared with Windows). "Exact" is never remembered.
- No admin rights, no package manager needed; tool install via `ToolInstaller`.
- Windows source `src/ytd.cs` is not changed by this plan.
- Nothing is pushed until the user has seen screenshots (user instruction: "preview to me before push").

## Review Focus

- Window at minimum size 860x680: nothing overlaps or is cut off -> screenshot check in Task 7.
- First run with yt-dlp/ffmpeg missing: window opens, header says what is missing, "Install missing tools" appears, pasting links still lists them -> headless test in Task 4.
- Closing the window during a download: yt-dlp/aria2/ffmpeg processes stop, settings saved -> test in Task 4 (process count after close).
- 100 links pasted at once: list stays responsive, rows update without whole-list redraw -> headless test in Task 4 (100 fake rows, update one, others' controls not rebuilt).
- Clipboard catcher with non-text or very large clipboard (5 MB text): no freeze, no crash -> test in Task 6.

---

### Task 1: Theme and icons

**Files:**
- Create: `app/Dawnloader/Ui/Skin.cs` (Skin class + `Skins.Make(string)`, `Skins.Names`, `Skins.Cur`, `event Action Skins.Changed`), `app/Dawnloader/Ui/Icons.cs` (`Icons.Draw(DrawingContext, string name, Rect box, Color c)`), `app/Dawnloader/Ui/IconView.cs` (control: `Icon`, `Color`)
- Create: `app/Dawnloader.Tests/` (xunit + Avalonia.Headless.XUnit, references Dawnloader)
- Test: `app/Dawnloader.Tests/ThemeTests.cs`

**Interfaces:**
- Produces: `Skins.Cur` (current `Skin`, fields named exactly as in ytd.cs: Bg, Bg2, Card, Border, Line, Text, Muted, Hint, Accent, AccentDark, AccentHover, AccentTint, AccentOff, Ok, Warn, Bad, Soft, Hover, Down, BorderHover, Input, HeadA, HeadB, HeadText, HeadSub, HeadBtn, LogoBg, LogoFg, LogoCut, Track, DangerBg, DangerHover, DangerBorder, TextOff, ColHead, Dark, Glass), `Skins.Set(string name)` raises `Skins.Changed`.

- [ ] Test `EverySkinHasColours`: for each of Skins.Names, `Skins.Make(n).Accent.A > 0` and `Make("Nonsense").Name == "Crimson"`; `Make("Midnight").Accent == Color.FromRgb(240,72,92)`.
- [ ] Test `EveryIconDraws`: render an `IconView` for each icon name used in ytd.cs `Icons.Draw` in a headless window; no exception; frame has non-background pixels.
- [ ] Run tests, see them fail; implement; run, see pass. Commit.

### Task 2: Building-block controls

**Files:**
- Create in `app/Dawnloader/Ui/`: `FlatButton.cs` (kinds 0 primary, 1 normal, 2 danger, 3 header, 4 link - as ytd.cs), `Tile.cs`, `Card.cs` (number badge + title + content panel), `HeaderPanel.cs` (gradient HeadA->HeadB, logo), `Bar.cs`, `ChoiceRow.cs` (sign-in chooser: Off, F, C, E, B, file icon; on Mac add Safari "S"), `SiteStrip.cs` (favicons + "+ 1000 more sites"), `ClipBar.cs` (two-handle range), `ClipBox.cs`.
- Test: `app/Dawnloader.Tests/ControlTests.cs`

**Interfaces:**
- Produces: `FlatButton(string text, string icon, int kind)` with `Click`; `Tile(string title, string sub, string icon)` with `IsChecked`, `Click`; `Card(string num, string title)` with `Body` (Panel); `ChoiceRow.SelectedIndex` + `SelectionChanged`; `ClipBar.SetRange(double dur)`, `Start`, `End`, `event Action Moved`; `Bar.Value` 0..1.

- [ ] Tests: `TileClickChecks`, `ChoiceRowKeyboardAndClick` (index moves, event fires once), `ClipBarClampsHandles` (Start never > End, both within 0..dur), `ButtonsRepaintOnSkinChange` (after `Skins.Set("Midnight")` background brush equals Midnight colour).
- [ ] Fail, implement, pass, commit.

### Task 3: Window layout (static)

**Files:**
- Create: `app/Dawnloader/MainWindow.cs` (replaces proof window), `app/Dawnloader/Ui/RowView.cs` (one list row: thumbnail 56x32, Title, Length, Size, Status, action icons)
- Modify: `app/Dawnloader/Program.cs` (Inter font, start MainWindow), `Dawnloader.csproj` (add Avalonia.Fonts.Inter)

- [ ] Port `Build()` geometry: header, card 1 (links box with hint text, Paste, Clear, Catch copied links), card 2 (Video/Audio tiles, Quality + Format drop-downs, codec hint line, English subtitles, Cover art + title tags, Sign in with + (i), clip box), card 3 (column header, empty-list message "Your links will appear here with their size before you download.", Save to + Change... + Open), footer (bar, status, Details, Download/Cancel). Audio mode swaps Quality/Format for audio format + bitrate exactly as `ApplyMode()`.
- [ ] Test `LayoutHasEveryControl`: headless window contains buttons with texts Paste, Clear, Download, Details, Change..., Open; status text "Ready.".
- [ ] Screenshot on Xvfb in Crimson; compare by eye with the reference; fix differences. Commit.

### Task 4: Wire the engine

**Files:**
- Modify: `app/Dawnloader/MainWindow.cs`; Create `app/Dawnloader/MainWindow.Engine.cs` (partial)

**Interfaces:**
- Consumes: `Engine(Action<Action> ui)` with `ui = a => Dispatcher.UIThread.Post(a)`; `Engine.Options = () => settings.ToOpts()` with `ClipExact` from the checkbox; `Engine.OutDirSource`; `Engine.UrlsIn`, `SetLinks`, `StartDownloads`, `Cancel`, `Summary`, `RecomputeAll`, `FindTools(AppContext.BaseDirectory)`, `CleanOldTemp`; `Item.Row` holds the `RowView`.

- [ ] Links box: 600 ms debounce -> `SetLinks(UrlsIn(text))` (same as ytd.cs `debounce`).
- [ ] `ListChanged` rebuilds rows; `Changed(item)` updates only that item's RowView (thumbnail from `Item.Thumb` bytes).
- [ ] Options change -> save settings, `RecomputeAll`, summary line ("1 link · ≈ 3.3 GB · 28.9 GB free").
- [ ] Download/Cancel swap on `BusyChanged`; Status colours by kind; Progress -> Bar.
- [ ] Close: `Engine.Cancel()`, settings saved.
- [ ] Tests (headless, fake yt-dlp script in temp dir on PATH that prints canned JSON): `PastedLinkBecomesReadyRow`, `HundredRowsUpdateOnlyChangedRow`, `MissingToolsShowsInstallButton`, `CloseStopsDownload` (no child process left).
- [ ] Real run on Xvfb with real yt-dlp + local media server: link -> Ready -> Download -> "✓ Done", file exists. Commit.

### Task 5: Clip box and row actions

- [ ] Selecting a ready video row enables the clip box (title, ClipBar over its duration, Start/End text boxes in h:mm:ss, Exact). Editing either side updates `Item.ClipStart/ClipEnd` and the row's size estimate; behaviour copied from ytd.cs ClipBox code.
- [ ] Row action icons: open folder (`Platform.ShowInFolder(DonePath)`), fix-it action (`Item.Action`), remove; right-click menu as ytd.cs (Copy link, Whole playlist, Download again, Remove).
- [ ] Tests: `ClipTextAndBarAgree` ("0:30"/"1:00" -> ClipStart 30, ClipEnd 60, bar handles there), `BadClipTextShowsRed` ("1:99" not accepted). Real clip download 30-60 s on Xvfb -> output ~30 s (ffprobe). Commit.

### Task 6: Header actions, dialogs, clipboard catcher

- [ ] Header tools line exactly like ytd.cs (`yt-dlp 2026.10.26 (old) · ffmpeg, aria2 ✓ · deno missing`), button switches between "Install missing tools" (runs `ToolInstaller`, progress in footer) and "Update yt-dlp".
- [ ] Skin menu (5 skins, checked current, disabled while busy) -> `Skins.Set`, saved.
- [ ] About (version, check for updates via `Updates.Check`, Terms, Privacy texts copied from ytd.cs), Details log window, Supported sites window, Change... folder picker (`StorageProvider`), sign-in file picker for cookies.txt.
- [ ] Clipboard catcher: 700 ms timer reads text, ignores > 64 KB and non-text, adds only video/Drive links not already present.
- [ ] Tests: `CatcherAddsOnlyVideoLinks`, `CatcherIgnoresHugeText`, `SkinChoiceIsSaved`. Commit.

### Task 7: Verify and preview

- [ ] Xvfb screenshots: all 5 skins (empty), Crimson with a running download, a finished row, clip box in use, Audio mode, minimum size 860x680, About dialog.
- [ ] Full test run green; `tools/package.sh linux-x64` builds; CI workflow unchanged and still valid.
- [ ] Send screenshots to the user; push only after they approve.
