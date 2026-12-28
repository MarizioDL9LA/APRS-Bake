#!/bin/bash
# Baut für Linux die Pakete .deb und .rpm und ein .tar.gz. Braucht dotnet, dpkg-deb und rpmbuild.
set -euo pipefail
cd "$(dirname "$0")/.."
V=$(sed -n 's/.*Version = "\([0-9.]*\)".*/\1/p' Programm.cs)
TEXT="Sendet eine APRS-Bake, solange der PC läuft"
export SOURCE_DATE_EPOCH=$(git log -1 --format=%ct)
mkdir -p fertig
# dotnet  Debian  RPM      Name in der Datei
while read -r r deb rpm name; do
  aus=fertig/linux-$r
  rm -rf "$aus"
  dotnet publish -c Release -r linux-$r -o "$aus/roh" -v q </dev/null
  w=$aus/wurzel
  install -Dm755 "$aus/roh/APRS-Bake" "$w/opt/aprs-bake/APRS-Bake"
  mkdir -p "$w/usr/bin"; ln -s /opt/aprs-bake/APRS-Bake "$w/usr/bin/aprs-bake"
  install -Dm644 bake.png "$w/usr/share/icons/hicolor/256x256/apps/aprs-bake.png"
  mkdir -p "$w/usr/share/applications"
  printf '[Desktop Entry]\nType=Application\nName=APRS-Bake\nComment=%s\nExec=/opt/aprs-bake/APRS-Bake\nIcon=aprs-bake\nCategories=Network;HamRadio;\n' "$TEXT" > "$w/usr/share/applications/aprs-bake.desktop"
  install -Dm644 pakete/Lizenzen.txt "$w/usr/share/doc/aprs-bake/copyright"

  # .tar.gz: ein Ordner mit dem Programm, richtet sich beim ersten Öffnen selbst ein
  t=$aus/APRS-Bake-$V; mkdir -p "$t"; cp "$aus/roh/APRS-Bake" pakete/Lizenzen.txt "$t/"
  tar -C "$aus" --owner=0 --group=0 -czf "fertig/APRS-Bake-$V-Linux-$name.tar.gz" "APRS-Bake-$V"

  # .rpm, vor den Debian-Angaben
  if [ "$rpm" != - ]; then
    mkdir -p "$aus/rpm"; cat > "$aus/rpm/aprs-bake.spec" <<S
Name: aprs-bake
Version: $V
Release: 1
Summary: $TEXT
License: MIT
URL: https://github.com/MarizioDL9LA/APRS-Bake
AutoReqProv: no
Requires: fontconfig, ca-certificates, (openssl-libs or libopenssl3)
%description
$TEXT. Mit Karte, Autostart und deutscher Oberfläche.
Nur für Funkamateure mit eigenem Rufzeichen.
%install
cp -a %{wurzel}/. %{buildroot}/
%files
/opt/aprs-bake
/usr/bin/aprs-bake
/usr/share/icons/hicolor/256x256/apps/aprs-bake.png
/usr/share/applications/aprs-bake.desktop
/usr/share/doc/aprs-bake
S
    rpmbuild -bb --quiet --target "$rpm" --define "_topdir $PWD/$aus/rpm" --define "_build_id_links none" --define "__os_install_post %{nil}" --define "wurzel $PWD/$w" "$aus/rpm/aprs-bake.spec" </dev/null
    cp "$aus"/rpm/RPMS/*/*.rpm "fertig/APRS-Bake-$V-Linux-$name.rpm"
  fi

  mkdir -p "$w/DEBIAN"
  cat > "$w/DEBIAN/control" <<D
Package: aprs-bake
Version: $V
Architecture: $deb
Maintainer: DL9LA <371319069+MarizioDL9LA@users.noreply.github.com>
Installed-Size: $(du -sk "$w" | cut -f1)
Depends: libc6, libx11-6, libice6, libsm6, libfontconfig1, libssl3 | libssl3t64 | libssl1.1, ca-certificates
Section: hamradio
Priority: optional
Homepage: https://github.com/MarizioDL9LA/APRS-Bake
Description: $TEXT
 Mit Karte, Autostart und deutscher Oberfläche.
 Nur für Funkamateure mit eigenem Rufzeichen.
D
  dpkg-deb --root-owner-group -Zxz -z1 --build "$w" "fertig/APRS-Bake-$V-Linux-$name.deb" >/dev/null
done <<L
x64 amd64 x86_64 AMD64
arm64 arm64 aarch64 ARM64
arm armhf - ARM32
L
ls -la fertig/*Linux*
