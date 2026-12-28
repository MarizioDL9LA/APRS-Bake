# APRS-Bake by DL9LA

Kleines Programm für Windows, das deine Station als Bake ins APRS-Netz (APRS-IS) sendet, solange der PC läuft. So sehen andere auf der APRS-Karte, dass du im Shack bist.

*Small Windows tray program that sends a position beacon for your station to APRS-IS while your PC is running. The user interface is in German.*

![APRS-Bake im dunklen Aussehen](bilder/dunkel.png)

- Rufzeichen, Symbol, Text und zwei Frequenzen mit Ablage, Ton und Betriebsart
- Standort per Klick auf eine Karte, mit Ortssuche
- Voreingestellt ist der Server `aprs.dl9la.de:14580`, jeder andere APRS-Server geht auch, Sendeabstand 5 bis 1440 Minuten
- Helles und dunkles Aussehen
- Startet auf Wunsch unsichtbar mit Windows und meldet sich nach einem Ausfall selbst wieder an

## Benutzen

1. Unter [Releases](../../releases/latest) die ZIP-Datei herunterladen und entpacken (Rechtsklick, „Alle extrahieren“).
2. `APRS-Bake.exe` mit Doppelklick öffnen. Windows warnt bei unbekannten Programmen: „Weitere Informationen“, dann „Trotzdem ausführen“.
3. Rufzeichen eintragen, Ort suchen und den Standort auf der Karte anklicken.
4. „Speichern und einschalten“ drücken.

### Wohin mit der Datei?

Das ist egal, sie darf im Download-Ordner liegen. Beim ersten Öffnen kopiert sich das Programm selbst an seinen festen Platz und legt eine Verknüpfung auf dem Desktop und im Startmenü an. **Die ZIP-Datei und den entpackten Ordner kannst du danach löschen.** Öffne das Programm ab dann über die Verknüpfung.

- **Mit Windows starten:** unten im Fenster den Schalter „automatisch mit dem PC“ einschalten.
- **Fenster schließen:** Das Programm läuft unten rechts bei der Uhr weiter. Mit der rechten Maustaste beendest du es.
- **Neue Version:** herunterladen und öffnen wie beim ersten Mal. Sie ersetzt die alte, deine Einstellungen bleiben.
- **Entfernen:** Autostart ausschalten, Programm beenden, dann die beiden Ordner unten und die Verknüpfungen löschen.

| Was | Wo es liegt (Beispiel für den Benutzer „Max“) | Kurzform für die Adresszeile im Explorer |
|---|---|---|
| Programm und Kartenbilder | `C:\Users\Max\AppData\Local\APRS-Bake` | `%LOCALAPPDATA%\APRS-Bake` |
| Einstellungen und Protokoll | `C:\Users\Max\AppData\Roaming\APRS-Bake` | `%APPDATA%\APRS-Bake` |

Der Ordner `AppData` ist in Windows normalerweise versteckt. Am einfachsten kopierst du die Kurzform oben in die Adresszeile des Explorers und drückst Enter.

Es braucht Windows 10 oder 11 (64 Bit) und keine weitere Installation.

**Nur für Funkamateure mit eigenem Rufzeichen.** Rufzeichen, Standort und Text sind öffentlich sichtbar.

## Selbst bauen

Mit dem .NET SDK 10, unter Windows, Linux oder macOS:

    dotnet publish -c Release -r win-x64 -o fertig

Die Oberfläche ist mit [Avalonia](https://avaloniaui.net) gebaut. Der Quelltext ist auch für `linux-x64` und `osx-arm64` vorbereitet, fertige Pakete dafür gibt es noch nicht.

## Lizenz und Quellen

Der Quelltext steht unter der [MIT-Lizenz](LICENSE). Die Symbole sind eigens gezeichnet und gehören dazu. Von anderen stammen:

- **Kartenbild:** © [OpenStreetMap-Mitwirkende](https://www.openstreetmap.org/copyright), ODbL. Die Karte wird beim Benutzen von tile.openstreetmap.org geladen, es gelten die [Regeln für den Kartenserver](https://operations.osmfoundation.org/policies/tiles/).
- **Ortsnamen** (`orte.gz`): [GeoNames](https://www.geonames.org), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), Auswahl ab 1000 Einwohnern, Namen teils eingedeutscht.
- **Bibliotheken:** Avalonia (MIT), SkiaSharp und HarfBuzzSharp (MIT), .NET (MIT), Schrift Inter (SIL OFL 1.1).
