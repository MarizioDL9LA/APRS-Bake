# APRS-Bake by DL9LA

Kleines Programm für Windows, macOS und Linux, das deine Station als Bake ins APRS-Netz (APRS-IS) sendet, solange der PC läuft. So sehen andere auf der APRS-Karte, dass du im Shack bist.

*Small desktop program for Windows, macOS and Linux that sends a position beacon for your station to APRS-IS while your computer is running. The user interface is in German.*

![APRS-Bake im dunklen Aussehen](bilder/dunkel.png)

- Rufzeichen, Symbol, Text und zwei Frequenzen mit Ablage, Ton und Betriebsart
- Standort per Klick auf eine Karte, mit Ortssuche
- Voreingestellt ist der Server `aprs.dl9la.de:14580`, jeder andere APRS-Server geht auch, Sendeabstand 5 bis 1440 Minuten
- Helles und dunkles Aussehen
- Startet auf Wunsch unsichtbar mit dem PC und meldet sich nach einem Ausfall selbst wieder an

## Welche Datei brauche ich?

Alle Dateien liegen unter [Releases](../../releases/latest). Du brauchst nur eine davon. „2.1“ steht hier für die Version, bei neueren Fassungen ist die Zahl höher.

| Dein Computer | Datei |
|---|---|
| Windows 10 oder 11 (64 Bit) | `APRS-Bake-2.1-Windows-10-11.zip` |
| Windows 7 (mit Service Pack 1) oder 8.1, auch 32 Bit | `APRS-Bake-2.1-Windows-7-8.zip` |
| Mac mit Apple-Chip (M1 oder neuer) | `APRS-Bake-2.1-macOS-Apple-Chip.zip` |
| Mac mit Intel-Prozessor | `APRS-Bake-2.1-macOS-Intel.zip` |
| Linux: Debian, Ubuntu, Mint | `APRS-Bake-2.1-Linux-AMD64.deb` |
| Linux: Fedora, openSUSE | `APRS-Bake-2.1-Linux-AMD64.rpm` |
| Ubuntu auf ARM (auch als virtuelle Maschine auf einem Mac mit Apple-Chip) | `APRS-Bake-2.1-Linux-ARM64.deb` |
| Raspberry Pi OS, 64 Bit | `APRS-Bake-2.1-Linux-ARM64.deb` |
| Raspberry Pi OS, 32 Bit (Pi 2 oder neuer) | `APRS-Bake-2.1-Linux-ARM32.deb` |
| Anderes Linux | `.tar.gz` mit AMD64 (normaler PC), ARM64 oder ARM32 |

Welchen Mac du hast, steht im Apfel-Menü unter „Über diesen Mac“. Beim Raspberry Pi zeigt der Befehl `dpkg --print-architecture` entweder `arm64` (64 Bit) oder `armhf` (32 Bit).

## Einrichten

Überall gleich: Programm öffnen, Rufzeichen eintragen, Ort suchen, den Standort auf der Karte anklicken und „Speichern und einschalten“ drücken. Nur das Öffnen ist je nach System verschieden.

### Windows

1. ZIP-Datei herunterladen und entpacken (Rechtsklick, „Alle extrahieren“).
2. `APRS-Bake.exe` mit Doppelklick öffnen. Windows warnt bei unbekannten Programmen: „Weitere Informationen“, dann „Trotzdem ausführen“.

Es ist egal, wo die Datei liegt. Beim ersten Öffnen kopiert sich das Programm selbst an seinen festen Platz und legt eine Verknüpfung auf dem Desktop und im Startmenü an. **Die ZIP-Datei und den entpackten Ordner kannst du danach löschen.**

Die Fassung für **Windows 7 und 8.1** braucht das kostenlose [.NET Framework 4.8 von Microsoft](https://dotnet.microsoft.com/download/dotnet-framework/net48). Fehlt es, meldet Windows das beim Öffnen. Dann dort die „Runtime“ installieren und neu starten.

### macOS

1. ZIP-Datei herunterladen und mit Doppelklick entpacken.
2. `APRS-Bake` in den Ordner „Programme“ ziehen. Das ist wichtig, sonst funktioniert der Autostart nicht.
3. Programm öffnen. macOS blockiert es beim ersten Mal, weil es nicht bei Apple angemeldet ist. Auf „Fertig“ klicken, nicht auf „In den Papierkorb legen“.
4. „Systemeinstellungen“, dann „Datenschutz & Sicherheit“ öffnen, ganz nach unten gehen und bei APRS-Bake auf „Dennoch öffnen“ klicken und mit dem Mac-Passwort oder Touch ID bestätigen. Das ist nur beim ersten Mal nötig.

Es braucht macOS 14 oder neuer. Mit macOS 12 und 13 kann es gehen, zugesichert ist es nicht.

### Linux

- **.deb** (Beispiel): `sudo apt install ./APRS-Bake-2.1-Linux-AMD64.deb`
- **.rpm** unter Fedora: `sudo dnf install ./APRS-Bake-2.1-Linux-AMD64.rpm`, unter openSUSE: `sudo zypper install --allow-unsigned-rpm ./APRS-Bake-2.1-Linux-AMD64.rpm`
- **.tar.gz**: entpacken und `APRS-Bake` öffnen. Das Programm kopiert sich an seinen festen Platz, der entpackte Ordner kann danach weg.

Danach steht APRS-Bake im Startmenü. Es braucht eine grafische Oberfläche und ein halbwegs aktuelles System, etwa Debian 12 oder Ubuntu 22.04 und neuer.

## Gut zu wissen

- **Mit dem PC starten:** den Schalter für den Autostart unten im Fenster einschalten.
- **Fenster schließen:** Das Programm läuft im Hintergrund weiter und zeigt sein Symbol unter Windows unten rechts bei der Uhr, auf dem Mac oben in der Menüleiste. Über das Symbol beendest du es. Manche Linux-Oberflächen zeigen kein solches Symbol, dann öffnest du das Programm einfach noch einmal, und das Fenster kommt wieder.
- **Neue Version:** herunterladen und öffnen oder installieren wie beim ersten Mal, auf dem Mac die alte in „Programme“ ersetzen. Deine Einstellungen bleiben.
- **Entfernen:** Autostart ausschalten, Programm beenden, dann die Ordner unten und die Verknüpfungen löschen. Auf dem Mac das Programm in den Papierkorb, bei .deb `sudo apt remove aprs-bake`, bei .rpm `sudo dnf remove aprs-bake`.

| Beispiel für den Benutzer „max“ | Programm | Einstellungen und Protokoll | Kartenbilder |
|---|---|---|---|
| Windows | `C:\Users\max\AppData\Local\APRS-Bake` | `C:\Users\max\AppData\Roaming\APRS-Bake` | beim Programm |
| macOS | `/Applications/APRS-Bake.app` | `/Users/max/Library/Application Support/APRS-Bake` | bei den Einstellungen |
| Linux | `/opt/aprs-bake`, beim .tar.gz `/home/max/.local/share/APRS-Bake` | `/home/max/.config/APRS-Bake` | `/home/max/.local/share/APRS-Bake` |

Unter Windows ist der Ordner `AppData` normalerweise versteckt. Kopiere einfach `%LOCALAPPDATA%\APRS-Bake` oder `%APPDATA%\APRS-Bake` in die Adresszeile des Explorers und drücke Enter.

## Was getestet ist

- **Windows 10/11:** im täglichen Betrieb.
- **Mac mit Apple-Chip:** ausprobiert, läuft.
- **Linux AMD64:** .deb und .tar.gz ausprobiert, laufen. **.rpm: ungetestet.**
- **Linux ARM64:** .deb unter Ubuntu in einer virtuellen Maschine auf dem Mac ausprobiert, läuft. **Auf dem Raspberry Pi: ungetestet.**
- **Mac mit Intel: ungetestet.**
- **Windows 7 und 8.1: ungetestet** auf einem echten Gerät, das Programm lief nur in einer Nachbildung.
- **Linux ARM32** sowie .rpm und .tar.gz für ARM64: **ungetestet.**

Läuft es bei dir, oder läuft es nicht? Eine kurze Meldung unter [Issues](../../issues) hilft allen weiter.

**Nur für Funkamateure mit eigenem Rufzeichen.** Rufzeichen, Standort und Text sind öffentlich sichtbar.

## Selbst bauen

Mit dem .NET SDK 10, unter Windows, Linux oder macOS, zum Beispiel:

    dotnet publish -c Release -r win-x64 -o fertig

Statt `win-x64` gehen auch `linux-x64`, `linux-arm64`, `linux-arm`, `osx-arm64` und `osx-x64`. Die fertigen Dateien entstehen mit `pakete/windows.sh`, `pakete/mac.sh` und `pakete/linux.sh`.

Die Oberfläche ist mit [Avalonia](https://avaloniaui.net) gebaut. Die Fassung für Windows 7 und 8.1 hat eine eigene Oberfläche mit Windows Forms im Ordner `windows-alt`, Senden und Einstellungen sind bei beiden derselbe Quelltext.

## Lizenz und Quellen

Der Quelltext steht unter der [MIT-Lizenz](LICENSE). Die Symbole sind eigens gezeichnet und gehören dazu. Von anderen stammen:

- **Kartenbild:** © [OpenStreetMap-Mitwirkende](https://www.openstreetmap.org/copyright), ODbL. Die Karte wird beim Benutzen von tile.openstreetmap.org geladen, es gelten die [Regeln für den Kartenserver](https://operations.osmfoundation.org/policies/tiles/).
- **Ortsnamen** (`orte.gz`): [GeoNames](https://www.geonames.org), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), Auswahl ab 1000 Einwohnern, Namen teils eingedeutscht.
- **Bibliotheken:** Avalonia (MIT), SkiaSharp und HarfBuzzSharp (MIT), .NET (MIT), Schrift Inter (SIL OFL 1.1).
