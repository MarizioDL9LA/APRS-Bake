using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace AprsBake
{
    enum Lage { Aus, Verbinde, Laeuft, Stoerung }

    /// <summary>Bleibt am APRS-Server angemeldet und sendet im eingestellten Abstand. Läuft in einem eigenen Thread.</summary>
    class Sender
    {
        const int Schutz = 30;                              // Sekunden zwischen zwei Sendungen, sonst wirft der Server sie als doppelt weg
        readonly object schloss = new object();
        readonly AutoResetEvent wecker = new AutoResetEvent(false);
        readonly List<string> protokoll = new List<string>();
        Einstellungen e;
        bool sofort = true, ende;
        DateTime gesendet = DateTime.MinValue;

        public Lage Lage { get; private set; }
        public string Meldung { get; private set; }
        public int Stand { get; private set; }              // zählt die Protokollzeilen, damit das Fenster nur bei Neuem malt

        public Sender(Einstellungen e)
        {
            this.e = e.Kopie(); Meldung = "";
            new Thread(Schleife) { IsBackground = true, Name = "Sender" }.Start();
        }

        public DateTime Gesendet { get { lock (schloss) return gesendet; } }
        public DateTime Naechste { get { lock (schloss) return sofort ? Frueh() : gesendet.AddMinutes(e.Minuten); } }
        DateTime Frueh() { return gesendet == DateTime.MinValue ? gesendet : gesendet.AddSeconds(Schutz); }

        public void Neu(Einstellungen n)
        {
            lock (schloss)
            {
                if (!e.An || (n.An && n.Paket() != e.Paket()) || n.Server != e.Server) sofort = true;
                e = n.Kopie();
            }
            wecker.Set();
        }

        public void Jetzt() { lock (schloss) sofort = true; wecker.Set(); }
        public void Ende() { ende = true; wecker.Set(); }

        public string[] Protokoll() { lock (protokoll) return protokoll.ToArray(); }

        void Notiz(string t)
        {
            string z = DateTime.Now.ToString("dd.MM. HH:mm:ss") + "  " + t;
            lock (protokoll)
            {
                if (protokoll.Count >= 300) protokoll.RemoveAt(0);
                protokoll.Add(z); Stand++;
            }
            try
            {
                string p = Path.Combine(Einstellungen.Ordner, "protokoll.txt");
                Directory.CreateDirectory(Einstellungen.Ordner);
                if (File.Exists(p) && new FileInfo(p).Length > 300000) { File.Copy(p, p + ".alt", true); File.Delete(p); }
                File.AppendAllText(p, z + Environment.NewLine, Encoding.UTF8);
            }
            catch (Exception x) when (x is IOException || x is UnauthorizedAccessException) { }
        }

        void Zeige(Lage l, string t) { Meldung = t; Lage = l; }

        void Schleife()
        {
            int pause = 10, kurz = 0;                       // kurz: wie oft der Server gleich wieder getrennt hat
            while (!ende)
            {
                Einstellungen s;
                lock (schloss) s = e;
                if (!s.An) { Zeige(Lage.Aus, "Ausgeschaltet"); pause = 10; kurz = 0; wecker.WaitOne(); continue; }
                DateTime seit = DateTime.MinValue;
                string grund;
                try
                {
                    Zeige(Lage.Verbinde, "Verbinde mit " + s.Server + " ...");
                    using (var c = Verbinden(s, out string rest))
                    {
                        seit = DateTime.UtcNow; pause = 10;
                        Notiz("Angemeldet als " + s.Ruf + " bei " + rest);
                        Zeige(Lage.Laeuft, "Angemeldet bei " + rest);
                        if (!Halten(c, s, rest, ref kurz)) continue;    // neu eingestellt oder ausgeschaltet
                    }
                    grund = "Der Server hat die Verbindung getrennt.";
                }
                catch (Fehler x) { grund = x.Message; }
                catch (SocketException x) { grund = x.SocketErrorCode == SocketError.HostNotFound || x.SocketErrorCode == SocketError.NoData || x.SocketErrorCode == SocketError.TryAgain ? "Server nicht gefunden. Ist das Internet da und die Adresse richtig?" : "Verbindung klappt nicht: " + x.Message; }
                catch (IOException x) { grund = "Verbindung unterbrochen: " + (x.InnerException ?? x).Message; }
                if (seit != DateTime.MinValue) kurz = (DateTime.UtcNow - seit).TotalMinutes < 5 ? kurz + 1 : 0;
                if (kurz >= 3) { grund = "Der Server trennt immer wieder. Vermutlich ist " + s.Ruf + " noch woanders angemeldet, nimm dann einen anderen Zusatz, zum Beispiel -1."; pause = Math.Max(pause, 300); }
                Notiz(grund + " Neuer Versuch in " + pause + " s.");
                Zeige(Lage.Stoerung, grund);
                if (wecker.WaitOne(pause * 1000)) pause = 5;
                pause = Math.Min(pause * 2, 300);
            }
        }

        static Socket Verbinden(Einstellungen s, out string name)
        {
            string host; int port;
            Einstellungen.ServerTeile(s.Server, out host, out port);
            Socket c = null;
            Exception letzter = null;
            foreach (var ip in Dns.GetHostAddresses(host).OrderBy(i => i.AddressFamily == AddressFamily.InterNetwork ? 0 : 1).Take(4))
            {
                c = new Socket(ip.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
                try
                {
                    var a = c.BeginConnect(ip, port, null, null);
                    if (!a.AsyncWaitHandle.WaitOne(8000)) throw new Fehler("Der Server " + s.Server + " antwortet nicht.");
                    c.EndConnect(a);
                    break;
                }
                catch (Exception x) when (x is Fehler || x is SocketException) { letzter = x; c.Close(); c = null; }
            }
            if (c == null) throw letzter ?? new Fehler("Server nicht gefunden.");
            try
            {
                c.SendTimeout = 15000;
                Schreiben(c, "user " + s.Ruf + " pass " + Einstellungen.Passcode(s.Ruf) + " vers DL9LA-APRS-Bake " + Programm.Version);
                var bis = DateTime.UtcNow.AddSeconds(20);
                string puffer = "", zuletzt = "";
                var b = new byte[8192];
                while (DateTime.UtcNow < bis)
                {
                    if (!c.Poll(500000, SelectMode.SelectRead)) continue;
                    int n = c.Receive(b);
                    if (n == 0) throw new Fehler("Der Server lehnt die Anmeldung ab" + (zuletzt == "" ? "." : ": " + zuletzt));
                    puffer += Encoding.UTF8.GetString(b, 0, n);
                    int i;
                    while ((i = puffer.IndexOf('\n')) >= 0)
                    {
                        string z = puffer.Substring(0, i).Trim();
                        puffer = puffer.Substring(i + 1);
                        if (z.StartsWith("#")) zuletzt = z.TrimStart('#', ' ');
                        if (!z.StartsWith("# logresp ", StringComparison.OrdinalIgnoreCase)) continue;
                        if (z.IndexOf("unverified", StringComparison.OrdinalIgnoreCase) >= 0 || z.IndexOf(" verified", StringComparison.OrdinalIgnoreCase) < 0)
                            throw new Fehler("Der Server nimmt die Anmeldung als " + s.Ruf + " nicht an.");
                        int k = z.IndexOf("server ", StringComparison.OrdinalIgnoreCase);
                        name = s.Server.Split(':')[0] + (k < 0 ? "" : " (" + z.Substring(k + 7).Split(' ', ',')[0] + ")");
                        return c;
                    }
                }
                throw new Fehler("Der Server antwortet nicht auf die Anmeldung. Stimmt der Port?");
            }
            catch { c.Close(); throw; }
        }

        static void Schreiben(Socket c, string zeile)
        {
            var b = Encoding.UTF8.GetBytes(zeile + "\r\n");
            for (int i = 0; i < b.Length;) i += c.Send(b, i, b.Length - i, SocketFlags.None);
        }

        /// <summary>Sendet, was fällig ist, und merkt, wenn die Verbindung weg ist. false = Einstellungen haben sich geändert</summary>
        bool Halten(Socket c, Einstellungen alt, string name, ref int kurz)
        {
            var b = new byte[8192];
            DateTime gehoert = DateTime.UtcNow, runde = gehoert, beginn = gehoert;
            while (true)
            {
                Einstellungen s;
                lock (schloss) s = e;
                if (ende || !s.An || s.Ruf != alt.Ruf || s.Server != alt.Server)
                {
                    try { c.Shutdown(SocketShutdown.Both); } catch (SocketException) { }
                    if (!s.An) Notiz("Abgemeldet");
                    return false;
                }
                var jetzt = DateTime.UtcNow;
                if (jetzt - runde > TimeSpan.FromSeconds(45)) throw new Fehler("Der PC hat geschlafen, ich melde mich neu an.");
                runde = jetzt;
                if ((jetzt - beginn).TotalMinutes > 5) kurz = 0;
                if (jetzt < Gesendet) lock (schloss) gesendet = jetzt;      // Uhr wurde zurückgestellt
                if (jetzt >= Naechste)
                {
                    string p = s.Paket();
                    Schreiben(c, p);
                    lock (schloss) { gesendet = jetzt; if (e == s) sofort = false; }
                    Notiz("Gesendet: " + p);
                }
                if (c.Poll(1000000, SelectMode.SelectRead))
                {
                    if (c.Receive(b) == 0) return true;
                    gehoert = DateTime.UtcNow;
                }
                else if ((DateTime.UtcNow - gehoert).TotalSeconds > 120) throw new Fehler("Vom Server kommt nichts mehr.");
            }
        }
    }
}
