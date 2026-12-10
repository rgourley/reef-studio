#!/bin/sh
# Builds dist/Reef Studio.saver on a Mac: a universal (Apple silicon + Intel) screensaver with index.html inside.
# Needs the Xcode command line tools (xcode-select --install). Run `npm run build` first so index.html is current.
# Install: double-click the .saver file, or copy it to ~/Library/Screen Savers.
set -e
cd "$(dirname "$0")/../.."
OUT="dist/Reef Studio.saver"
TMP="$(mktemp -d)"
rm -rf "$OUT"
mkdir -p "$OUT/Contents/MacOS" "$OUT/Contents/Resources"
for ARCH in arm64 x86_64; do
  xcrun swiftc -O -emit-library -module-name ReefStudio -target "$ARCH-apple-macos11" \
    -framework ScreenSaver -framework WebKit -framework AppKit \
    -o "$TMP/ReefStudio-$ARCH" screensaver/mac/ReefSaverView.swift
done
lipo -create -output "$OUT/Contents/MacOS/ReefStudio" "$TMP/ReefStudio-arm64" "$TMP/ReefStudio-x86_64"
cp screensaver/mac/Info.plist "$OUT/Contents/Info.plist"
cp index.html "$OUT/Contents/Resources/index.html"
codesign --force --deep --sign - "$OUT"
rm -rf "$TMP"
echo "wrote $OUT"
