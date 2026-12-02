# Roadmap

Done
- Cross-platform app (Windows, Linux, Mac) with in-app update on request, text size, five skins
- Clip a part, split chapters (audio and video), choose which chapters to download
- One progress and time left across video and audio; chapter split progress
- Download history (skip what you already have), clipboard catcher, sign-in picker, site-icon header
- Responsible-use notice, Terms of use, Privacy; adult sites blocked; DRM message
- The original Windows PowerShell version is retired (it had no users); it stays in the git history

Open
- Windows code signing (SignPath Foundation said "not yet" - needs more public traction; a paid certificate is the other route)
- A real test on a Mac (the Mac builds have never run on one)
- Chapters: download only the chosen time ranges (faster for long videos) and skip cutting the chapters not chosen
- Small wins: subtitle language picker, speed limit, interface language switch
- Check the Creative Commons badge for YouTube (verify yt-dlp reports the licence)

Rejected
- PDF / document support (Google Docs and Slides already have File > Download > PDF)
- File sharing / expiring links (cost, legal and direction concerns)
- Per-item copyright warnings and a first-run consent popup
