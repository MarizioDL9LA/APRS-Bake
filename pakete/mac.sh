#!/bin/bash
# Baut die macOS-Programme (Apple-Chip und Intel) als ZIP. Läuft auch unter Linux, braucht dotnet, python3 und rcodesign.
set -euo pipefail
cd "$(dirname "$0")/.."
V=$(sed -n 's/.*Version = "\([0-9.]*\)".*/\1/p' Programm.cs)
RC=${RCODESIGN:-rcodesign}
for a in "arm64 Apple-Chip" "x64 Intel"; do
  set -- $a
  aus=fertig/mac-$1; app=$aus/APRS-Bake.app
  rm -rf "$aus"; mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
  dotnet publish -c Release -r osx-$1 -o "$aus/roh" -v q
  rm -f "$aus"/roh/*.pdb "$aus"/roh/*.dSYM
  cp "$aus"/roh/* "$app/Contents/MacOS/"
  cp pakete/bake.icns pakete/Lizenzen.txt "$app/Contents/Resources/"
  cat > "$app/Contents/Info.plist" <<P
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>CFBundleIdentifier</key><string>de.dl9la.aprs-bake</string>
<key>CFBundleName</key><string>APRS-Bake</string>
<key>CFBundleDisplayName</key><string>APRS-Bake</string>
<key>CFBundleExecutable</key><string>APRS-Bake</string>
<key>CFBundleIconFile</key><string>bake</string>
<key>CFBundlePackageType</key><string>APPL</string>
<key>CFBundleInfoDictionaryVersion</key><string>6.0</string>
<key>CFBundleShortVersionString</key><string>$V</string>
<key>CFBundleVersion</key><string>$V</string>
<key>CFBundleDevelopmentRegion</key><string>de</string>
<key>LSMinimumSystemVersion</key><string>12.0</string>
<key>LSApplicationCategoryType</key><string>public.app-category.utilities</string>
<key>NSHighResolutionCapable</key><true/>
</dict></plist>
P
  chmod 755 "$app"/Contents/MacOS/*
  "$RC" sign "$app" >/dev/null 2>"$aus/signatur.log" || { cat "$aus/signatur.log"; exit 1; }     # ohne Apple-Konto: nur "ad hoc", nicht beglaubigt
  python3 - "$aus" "fertig/APRS-Bake-$V-macOS-$2.zip" <<'P'
import os, sys, zipfile
wurzel, ziel = sys.argv[1:]
with zipfile.ZipFile(ziel, "w", zipfile.ZIP_DEFLATED) as z:
    for o, _, n in os.walk(os.path.join(wurzel, "APRS-Bake.app")):
        for d in sorted(n):
            p = os.path.join(o, d)
            z.write(p, os.path.relpath(p, wurzel))      # samt Ausführrecht
P
done
ls -la fertig/*.zip
