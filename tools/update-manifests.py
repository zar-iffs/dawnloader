#!/usr/bin/env python3
"""Writes the Scoop and winget manifests for a release.

usage: tools/update-manifests.py <version> <path to Dawnloader-<version>-windows.zip>

- bucket/dawnloader.json          Scoop (this repo is its own bucket):
                                  scoop bucket add dawnloader https://github.com/zar-iffs/dawnloader
                                  scoop install dawnloader
- packaging/winget/<version>/     the three files a pull request to microsoft/winget-pkgs needs
                                  (manifests/z/zar-iffs/Dawnloader/<version>/)
Run by the release workflow after a non-preview release; can also be run by hand.
"""
import hashlib, json, os, shutil, sys

REPO = "zar-iffs/dawnloader"
ID = "zar-iffs.Dawnloader"
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DESC_SHORT = "One-click video and audio downloader for YouTube and 1000+ sites"
DESC_LONG = ("Paste links, pick quality, click Download. Video or audio only, up to 4K, MP4/MKV/WEBM or MP3/M4A/OPUS/FLAC/WAV, "
             "playlists, clips, chapters, subtitles. Built on yt-dlp and FFmpeg, which it installs into your user folder on first start. "
             "No account, no ads, no tracking.")


def main():
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    ver, zip_path = sys.argv[1].lstrip("vV"), sys.argv[2]
    sha = hashlib.sha256(open(zip_path, "rb").read()).hexdigest()
    url = "https://github.com/%s/releases/download/v%s/Dawnloader-%s-windows.zip" % (REPO, ver, ver)

    scoop = {
        "version": ver,
        "description": DESC_SHORT,
        "homepage": "https://github.com/" + REPO,
        "license": "MIT",
        "notes": "Dawnloader installs its helper tools (yt-dlp, ffmpeg, deno, aria2) into your user folder the first time it starts.",
        "architecture": {"64bit": {"url": url, "hash": sha}},
        "shortcuts": [["Dawnloader.exe", "Dawnloader"]],
        "checkver": "github",
        "autoupdate": {"architecture": {"64bit": {"url": "https://github.com/%s/releases/download/v$version/Dawnloader-$version-windows.zip" % REPO}}},
    }
    os.makedirs(os.path.join(ROOT, "bucket"), exist_ok=True)
    with open(os.path.join(ROOT, "bucket", "dawnloader.json"), "w", newline="\n") as f:
        json.dump(scoop, f, indent=4)
        f.write("\n")

    head = "# yaml-language-server: $schema=https://aka.ms/winget-manifest.%s.1.9.0.schema.json\n"
    files = {
        ID + ".yaml": (head % "version") + "PackageIdentifier: %s\nPackageVersion: %s\nDefaultLocale: en-US\nManifestType: version\nManifestVersion: 1.9.0\n" % (ID, ver),
        ID + ".installer.yaml": (head % "installer") +
            "PackageIdentifier: %s\nPackageVersion: %s\nInstallerType: zip\nNestedInstallerType: portable\nNestedInstallerFiles:\n"
            "- RelativeFilePath: Dawnloader.exe\n  PortableCommandAlias: dawnloader\nInstallers:\n- Architecture: x64\n  InstallerUrl: %s\n  InstallerSha256: %s\n"
            "ManifestType: installer\nManifestVersion: 1.9.0\n" % (ID, ver, url, sha.upper()),
        ID + ".locale.en-US.yaml": (head % "defaultLocale") +
            "PackageIdentifier: %s\nPackageVersion: %s\nPackageLocale: en-US\nPublisher: zar-iffs\nPublisherUrl: https://github.com/zar-iffs\n"
            "PackageName: Dawnloader\nPackageUrl: https://github.com/%s\nLicense: MIT\nLicenseUrl: https://github.com/%s/blob/main/LICENSE\n"
            "ShortDescription: %s\nDescription: %s\nTags:\n- downloader\n- youtube\n- yt-dlp\n- video\n- audio\n- podcast\n"
            "ReleaseNotesUrl: https://github.com/%s/releases/tag/v%s\nManifestType: defaultLocale\nManifestVersion: 1.9.0\n"
            % (ID, ver, REPO, REPO, DESC_SHORT, DESC_LONG, REPO, ver),
    }
    wdir = os.path.join(ROOT, "packaging", "winget")
    if os.path.isdir(wdir):
        shutil.rmtree(wdir)   # only the newest version is kept here
    os.makedirs(os.path.join(wdir, ver))
    for name, text in files.items():
        with open(os.path.join(wdir, ver, name), "w", newline="\n") as f:
            f.write(text)
    print("manifests for %s written (sha256 %s)" % (ver, sha))


if __name__ == "__main__":
    main()
