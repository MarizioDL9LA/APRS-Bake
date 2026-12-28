#!/bin/bash
# Baut die beiden Windows-Fassungen als ZIP: 10/11 mit .NET 10 und Avalonia, 7/8.1 mit .NET Framework 4.8. Läuft auch unter Linux, braucht dotnet und python3.
set -euo pipefail
cd "$(dirname "$0")/.."
V=$(sed -n 's/.*Version = "\([0-9.]*\)".*/\1/p' Programm.cs)
neu=fertig/win-x64; alt=fertig/win-alt
rm -rf "$neu" "$alt"
dotnet publish -c Release -r win-x64 -o "$neu" -v q
dotnet build windows-alt -c Release -o "$alt" -v q
python3 - "$V" "$neu" "$alt" <<'P'
import sys, zipfile
v, neu, alt = sys.argv[1:]
liz = open("pakete/Lizenzen.txt", encoding="utf-8").read()
strich = "=" * 64 + "\nAvalonia"
for ordner, name, text in ((neu, "10-11", liz), (alt, "7-8", liz[:liz.index(strich)])):       # die Fassung für 7/8.1 enthält keine fremden Bibliotheken
    with zipfile.ZipFile(f"fertig/APRS-Bake-{v}-Windows-{name}.zip", "w", zipfile.ZIP_DEFLATED) as z:
        z.write(ordner + "/APRS-Bake.exe", "APRS-Bake.exe")
        z.writestr("Lizenzen.txt", text.replace("\r\n", "\n").replace("\n", "\r\n"))
P
ls -la fertig/*Windows*
