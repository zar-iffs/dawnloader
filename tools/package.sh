#!/bin/bash
# Builds the cross-platform app for one target and packs it into releases/new/.
#   tools/package.sh win-x64 | linux-x64 | osx-arm64 | osx-x64
# Mac builds must run on a Mac (the app is self-signed with codesign, which Apple Silicon requires).
set -e
RID=$1; ROOT=$(cd "$(dirname "$0")/.." && pwd); OUT=$ROOT/releases/new; PUB=$(mktemp -d)
VER=$(grep -o 'Version = "[0-9.]*"' "$ROOT/app/Dawnloader.Core/AppInfo.cs" | grep -o '[0-9.]*')
mkdir -p "$OUT"
dotnet publish "$ROOT/app/Dawnloader" -c Release -r "$RID" --self-contained \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o "$PUB" -nologo -v q
case $RID in
  win-*)   (cd "$PUB" && zip -qr "$OUT/Dawnloader-$VER-windows.zip" Dawnloader.exe) ;;
  linux-*) mkdir -p "$PUB/pkg/Dawnloader" && cp "$PUB/Dawnloader" "$PUB/pkg/Dawnloader/" && chmod +x "$PUB/pkg/Dawnloader/Dawnloader"
           tar -C "$PUB/pkg" -czf "$OUT/Dawnloader-$VER-linux-x64.tar.gz" Dawnloader ;;
  osx-*)   ARCH=${RID#osx-}; APP="$PUB/Dawnloader.app"; mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
           for f in "$PUB"/*; do [ "$f" != "$APP" ] && cp -R "$f" "$APP/Contents/MacOS/"; done   # the program (+ any .dylib it did not bundle)
           cat > "$APP/Contents/Info.plist" <<PL
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
  <key>CFBundleName</key><string>Dawnloader</string>
  <key>CFBundleDisplayName</key><string>Dawnloader</string>
  <key>CFBundleIdentifier</key><string>io.github.zar-iffs.dawnloader</string>
  <key>CFBundleExecutable</key><string>Dawnloader</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleShortVersionString</key><string>$VER</string>
  <key>CFBundleVersion</key><string>$VER</string>
  <key>LSMinimumSystemVersion</key><string>11.0</string>
  <key>NSHighResolutionCapable</key><true/>
</dict></plist>
PL
           if command -v codesign >/dev/null; then codesign --force --deep -s - "$APP"; else echo "WARNING: not on a Mac - app not signed, it will not open on Apple Silicon"; fi
           (cd "$PUB" && ditto -c -k --keepParent Dawnloader.app "$OUT/Dawnloader-$VER-mac-$ARCH.zip" 2>/dev/null || zip -qry "$OUT/Dawnloader-$VER-mac-$ARCH.zip" Dawnloader.app) ;;
esac
rm -rf "$PUB"; ls -la "$OUT"
