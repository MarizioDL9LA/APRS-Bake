using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace AprsBake
{
    /// <summary>Eingabefehler, dessen Text so im Fenster erscheint</summary>
    class Fehler : Exception { public Fehler(string text) : base(text) { } }

    /// <summary>Alles, was im Fenster eingestellt wird. Liegt als Textdatei in %APPDATA%\APRS-Bake, ~/.config/APRS-Bake oder ~/Library/Application Support/APRS-Bake.</summary>
    class Einstellungen
    {
        public string Ruf = "", Symbol = "/-", Text = "", Frequenz = "", Ablage = "", Ton = "", Art = "", Frequenz2 = "", Ablage2 = "", Ton2 = "", Art2 = "", Server = ServerListe[0];
        public string Breite = "", Laenge = "", Karte = "https://tile.openstreetmap.org/{z}/{x}/{y}.png";
        public string Aussehen = "";                        // "" = wie das System, sonst hell oder dunkel
        public int Minuten = 20;
        public bool An, Gesagt;                              // Gesagt: Hinweis beim ersten Schließen war schon da

        public const int TextLaenge = 200;                  // Bytes samt Frequenzen, mit Rufzeichen und Standort bleibt das Paket unter 256
        public static readonly string[] ServerListe = { "aprs.dl9la.de:14580", "euro.aprs2.net:14580", "rotate.aprs2.net:14580" };
        public static readonly string[] Arten = { "", "FM", "DMR", "C4FM", "D-STAR", "SSB", "LoRa" };
        public static readonly string Ordner = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "APRS-Bake");
        static readonly string Datei = Path.Combine(Ordner, "einstellungen.txt");
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public Einstellungen Kopie() { return (Einstellungen)MemberwiseClone(); }

        public static Einstellungen Laden()
        {
            var e = new Einstellungen();
            if (!File.Exists(Datei)) return e;
            var d = new Dictionary<string, string>();
            foreach (var z in File.ReadAllLines(Datei, Encoding.UTF8))
            {
                int i = z.IndexOf('=');
                if (i > 0) d[z.Substring(0, i).Trim()] = z.Substring(i + 1).Trim();
            }
            string s;
            foreach (var f in Felder)
                if (d.TryGetValue(f, out s)) typeof(Einstellungen).GetField(f).SetValue(e, s);
            int n;
            if (d.TryGetValue("Minuten", out s) && int.TryParse(s, out n)) e.Minuten = Math.Max(5, Math.Min(1440, n));
            if (!d.ContainsKey("Fassung") && e.Server == "euro.aprs2.net:14580") e.Server = ServerListe[0];     // bis 2.0 voreingestellt, nicht selbst gewählt
            e.Gesagt = d.TryGetValue("Gesagt", out s) && s == "ja";
            e.An = d.TryGetValue("An", out s) && s == "ja";
            try { e.Pruefen(); } catch (Fehler) { e.An = false; }     // von Hand verändert oder beschädigt: nie Unsinn senden
            return e;
        }

        static readonly string[] Felder = { "Ruf", "Symbol", "Text", "Frequenz", "Ablage", "Ton", "Art", "Frequenz2", "Ablage2", "Ton2", "Art2", "Server", "Breite", "Laenge", "Karte", "Aussehen" };

        public string Zeilen()
        {
            var b = new StringBuilder();
            foreach (var f in Felder) b.AppendLine(f + "=" + typeof(Einstellungen).GetField(f).GetValue(this));
            return b.AppendLine("Minuten=" + Minuten).AppendLine("An=" + (An ? "ja" : "nein")).AppendLine("Gesagt=" + (Gesagt ? "ja" : "nein")).AppendLine("Fassung=" + Programm.Version).ToString();
        }

        public void Uebernehmen(Einstellungen von)
        {
            foreach (var f in Felder) typeof(Einstellungen).GetField(f).SetValue(this, typeof(Einstellungen).GetField(f).GetValue(von));
            Minuten = von.Minuten;
        }

        public void Speichern()
        {
            Directory.CreateDirectory(Ordner);
            string neu = Datei + ".neu";
            File.WriteAllText(neu, Zeilen(), new UTF8Encoding(false));
#if NETFRAMEWORK
            if (File.Exists(Datei)) File.Replace(neu, Datei, null); else File.Move(neu, Datei);
#else
            File.Move(neu, Datei, true);
#endif
        }

        public static bool Zahl(string s, out double v)
        {
            return double.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, Inv, out v);
        }

        static double? Wert(string s, string name, double von, double bis)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            double v;
            if (!Zahl(s, out v)) throw new Fehler(name + ": Das ist keine Zahl.");
            if (v < von || v > bis) throw new Fehler(name + ": Der Wert passt nicht (" + von.ToString("0.##") + " bis " + bis.ToString("0.##") + ").");
            return v;
        }

        /// <summary>Prüft alles und bringt Rufzeichen, Server und Text in die richtige Form</summary>
        public void Pruefen()
        {
            Ruf = Regex.Replace((Ruf ?? "").ToUpperInvariant(), @"\s", "");
            if (Ruf.EndsWith("-0")) Ruf = Ruf.Substring(0, Ruf.Length - 2);      // -0 wird bei APRS nicht mitgeschrieben
            if (Ruf == "") throw new Fehler("Bitte dein Rufzeichen eintragen.");
            if (!Regex.IsMatch(Ruf, @"^(?=[A-Z]*[0-9])(?=[0-9]*[A-Z])[A-Z0-9]{3,6}(-[A-Z0-9]{1,2})?$"))
                throw new Fehler("Das Rufzeichen passt nicht. Beispiele: DL1ABC oder DL1ABC-7.");
            if (Array.FindIndex(Symbole.Liste, s => s.Code == Symbol) < 0) throw new Fehler("Bitte ein Symbol auswählen.");
            Text = Regex.Replace(Text ?? "", @"\s+", " ").Trim();
            if (Regex.IsMatch(Text, @"[|~\p{Cc}]")) throw new Fehler("Text: Die Zeichen | und ~ sind bei APRS nicht erlaubt.");
            if (Array.IndexOf(Arten, Art) < 0 || Array.IndexOf(Arten, Art2) < 0) throw new Fehler("Bitte eine Betriebsart auswählen.");
            if (Frei() < 0) throw new Fehler("Der Text ist zu lang, bitte etwas kürzen.");
            if (Wert(Breite, "Breite", -90, 90) == null || Wert(Laenge, "Länge", -180, 180) == null)
                throw new Fehler("Der Standort fehlt noch. Klick ihn einfach auf der Karte an.");
            if (Minuten < 5 || Minuten > 1440) throw new Fehler("Sendeabstand: 5 bis 1440 Minuten.");
            string host; int port;
            Server = ServerTeile(Server, out host, out port);
        }

        public static string ServerTeile(string s, out string host, out int port)
        {
            var m = Regex.Match((s ?? "").Trim().ToLowerInvariant(), @"^([a-z0-9]([a-z0-9.-]{0,98}[a-z0-9])?)(:([0-9]{1,5}))?$");
            if (!m.Success) throw new Fehler("Server: Bitte eine Adresse eintragen, zum Beispiel aprs.dl9la.de:14580.");
            host = m.Groups[1].Value;
            port = m.Groups[4].Success ? int.Parse(m.Groups[4].Value) : 14580;
            if (port < 1 || port > 65535) throw new Fehler("Server: Der Port passt nicht, üblich ist 14580.");
            if (port == 10152) throw new Fehler("Server: Port 10152 schickt den gesamten Verkehr des APRS-Netzes. Bitte Port 14580 nehmen.");
            return host + ":" + port;
        }

        /// <summary>Wie viele Zeichen noch passen. Umlaute zählen doppelt, weil UTF-8 sie so überträgt.</summary>
        public int Frei() { return TextLaenge - Encoding.UTF8.GetByteCount(Kommentar()); }

        /// <summary>Text der Bake: QRV 439.400MHz -7.60 T71.9 FM + 145.500MHz FM Text.
        /// Mit "-760" beginnt er so, wie Funkgeräte die Frequenz übernehmen können: 439.400MHz T071 -760 FM Text</summary>
        public string Kommentar()
        {
            bool funk;
            string eins = Funkstelle(Frequenz, Ablage, Ton, Art, out funk), zwei = Funkstelle(Frequenz2, Ablage2, Ton2, Art2, out _);
            string r = string.Join(" + ", new[] { eins, zwei }.Where(t => t != ""));
            if (r.Contains("MHz") && !(funk && eins != "")) r = "QRV " + r;
            return (r + " " + (Text ?? "").Trim()).Trim();
        }

        static string Funkstelle(string frequenz, string ablage, string ton, string art, out bool istFunk)
        {
            var r = new List<string>();
            double? f = Wert(frequenz, "Frequenz", 1, 250000);
            var funk = Regex.Match(ablage ?? "", @"^\s*([+-]?)([0-9]{3})\s*$");
            istFunk = funk.Success;
            double? a = funk.Success ? (funk.Groups[1].Value == "-" ? -1 : 1) * int.Parse(funk.Groups[2].Value) / 100.0 : Wert(ablage, "Ablage", -9.99, 9.99);
            double? t = Wert(ton, "Ton", 60, 1750);
            if (t > 260 && t != 1750) throw new Fehler("Ton: CTCSS geht bis 254,1 Hz, sonst 1750 für den Tonruf.");
            if ((a ?? 0) == 0) a = null;
            if (f == null && (a != null || t != null)) throw new Fehler("Zu Ablage und Ton gehört auch eine Frequenz.");
            if (f != null)
            {
                long n = (long)Math.Round(f.Value * 10000);
                r.Add((n / 10000.0).ToString(n % 10 != 0 ? "0.0000" : "0.000", Inv) + "MHz");
                string tt = t == null ? null : t == 1750 ? "1750" : funk.Success ? "T" + ((int)t.Value).ToString("000") : "T" + t.Value.ToString("0.0", Inv);
                if (a != null && !funk.Success) r.Add(a.Value.ToString("+0.00;-0.00", Inv));
                if (tt != null) r.Add(tt);
                if (a != null && funk.Success) r.Add((a > 0 ? "+" : "-") + ((int)Math.Round(Math.Abs(a.Value) * 100)).ToString("000"));
            }
            if (art != "") r.Add(art);
            return string.Join(" ", r);
        }

        /// <summary>48.1234 -> 4807.40N, gerechnet in Hundertstelminuten, damit nie 60.00 Minuten entstehen</summary>
        static string Grad(string s, int stellen, char plus, char minus)
        {
            double v; Zahl(s, out v);
            long n = (long)Math.Round(Math.Abs(v) * 6000);
            return (n / 6000).ToString(new string('0', stellen)) + (n % 6000 / 100).ToString("00") + "." + (n % 100).ToString("00") + (v >= 0 ? plus : minus);
        }

        public string Paket()
        {
            return Ruf + ">APZBAK,TCPIP*:!" + Grad(Breite, 2, 'N', 'S') + Symbol[0] + Grad(Laenge, 3, 'E', 'W') + Symbol[1] + Kommentar();
        }

        /// <summary>Der übliche APRS-IS-Passcode, er ergibt sich aus dem Rufzeichen ohne Zusatz</summary>
        public static int Passcode(string ruf)
        {
            int h = 0x73E2;
            ruf = ruf.Split('-')[0];
            for (int i = 0; i < ruf.Length; i++) h ^= i % 2 == 0 ? ruf[i] << 8 : ruf[i];
            return h & 0x7FFF;
        }
    }
}
