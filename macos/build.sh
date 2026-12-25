#!/bin/bash
# Builds "Hannibal Music.app" (macOS) into ../build and zips it.
set -euo pipefail
cd "$(dirname "$0")/.."
APP="build/macos/Hannibal Music.app"
rm -rf build/macos && mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
swiftc -O -framework Cocoa -framework WebKit macos/main.swift -o "$APP/Contents/MacOS/HannibalMusic"
cp macos/Info.plist "$APP/Contents/Info.plist"
cp macos/AppIcon.icns "$APP/Contents/Resources/AppIcon.icns"
cp -R player "$APP/Contents/Resources/VinylPlayer"
cp macos/nowplaying.sh "$APP/Contents/Resources/nowplaying.sh"
chmod +x "$APP/Contents/Resources/nowplaying.sh"
xattr -cr "$APP"
codesign --force --deep -s - "$APP"
(cd build/macos && ditto -c -k --keepParent "Hannibal Music.app" "../Hannibal-Music-macOS.zip")
echo "Built build/Hannibal-Music-macOS.zip"
