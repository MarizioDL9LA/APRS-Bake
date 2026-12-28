using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace AprsBake
{
    /// <summary>Lädt die sichtbaren Kartenbilder und hebt sie auf (Regeln des Kartenservers: eigener Name, aufheben, nichts auf Vorrat laden)</summary>
    class Kacheln
    {
        static readonly HttpClient netz = Netz();
        readonly string vorlage, ordner;
        readonly Dictionary<string, Bitmap> da = new Dictionary<string, Bitmap>();      // dunkle Bilder haben ein "d" davor
        readonly Queue<string> alter = new Queue<string>();
        readonly Dictionary<string, DateTime> pause = new Dictionary<string, DateTime>();
        readonly HashSet<string> laedt = new HashSet<string>();
        List<string> offen = new List<string>();
        public volatile bool Neu, Gestoert;

        static HttpClient Netz()
        {
            var n = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            n.DefaultRequestHeaders.UserAgent.ParseAdd("APRS-Bake/" + Programm.Version);
            return n;
        }

        public Kacheln(string vorlage)
        {
            this.vorlage = vorlage;
            ordner = Path.Combine(Programm.Ordner, "karte", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(vorlage)), 0, 4));
            for (int i = 0; i < 2; i++) new Thread(Laden) { IsBackground = true }.Start();
        }

        public Bitmap Hole(string k) { lock (da) { Bitmap b; return da.TryGetValue(k, out b) ? b : null; } }

        /// <summary>Was gerade zu sehen ist und noch fehlt. Ersetzt die alte Liste, damit nichts Überholtes geladen wird.</summary>
        public void Wunsch(List<string> l) { lock (da) { offen = l; Monitor.PulseAll(da); } }

        void Laden()
        {
            while (true)
            {
                string k;
                lock (da)
                {
                    DateTime t;
                    while ((k = offen.FirstOrDefault(x => !da.ContainsKey(x) && !laedt.Contains(x) && !(pause.TryGetValue(x, out t) && t > DateTime.UtcNow))) == null) Monitor.Wait(da, 5000);
                    laedt.Add(k);
                }
                Bitmap b = null;
                try { b = Bild(k.TrimStart('d'), k[0] == 'd'); Gestoert = false; }
                catch (Exception) { Gestoert = true; }       // kein Netz, kein Platz, kaputtes Bild: später noch einmal
                lock (da)
                {
                    laedt.Remove(k);
                    if (b == null) pause[k] = DateTime.UtcNow.AddSeconds(30);
                    else
                    {
                        da[k] = b; alter.Enqueue(k);
                        while (alter.Count > 400) da.Remove(alter.Dequeue());
                    }
                }
                Neu = true;
            }
        }

        Bitmap Bild(string k, bool dunkel)
        {
            string p = Path.Combine(ordner, k.Replace('/', '_') + ".png");
            bool alt = File.Exists(p);
            if (!alt || File.GetLastWriteTimeUtc(p) < DateTime.UtcNow.AddDays(-7))
            {
                try
                {
                    var t = k.Split('/');
                    var q = new HttpRequestMessage(HttpMethod.Get, vorlage.Replace("{z}", t[0]).Replace("{x}", t[1]).Replace("{y}", t[2]));
                    if (alt) q.Headers.IfModifiedSince = File.GetLastWriteTimeUtc(p);
                    using (var r = netz.Send(q))
                    {
                        if (r.StatusCode == HttpStatusCode.NotModified) File.SetLastWriteTimeUtc(p, DateTime.UtcNow);
                        else
                        {
                            r.EnsureSuccessStatusCode();
                            var m = new MemoryStream();
                            r.Content.ReadAsStream().CopyTo(m);
                            new Bitmap(new MemoryStream(m.ToArray())).Dispose();      // nur echte Bilder aufheben
                            Directory.CreateDirectory(ordner);
                            File.WriteAllBytes(p, m.ToArray());
                        }
                    }
                }
                catch (Exception) when (alt) { }             // lieber ein altes Bild als keins
            }
            var s = new MemoryStream(File.ReadAllBytes(p));
            return dunkel ? Dunkel(s) : new Bitmap(s);
        }

        /// <summary>Dreht hell und dunkel um, die Farbtöne bleiben: Wald bleibt grün, Wasser blau</summary>
        static Bitmap Dunkel(Stream s)
        {
            var b = WriteableBitmap.Decode(s);
            using (var z = b.Lock())
            {
                var p = new byte[z.Size.Width * 4];
                int blau = z.Format == PixelFormat.Rgba8888 ? 18 : 36, rot = 54 - blau;      // Grundton wie die Kästen im Fenster, #121a24
                for (int y = 0; y < z.Size.Height; y++)
                {
                    Marshal.Copy(z.Address + y * z.RowBytes, p, 0, p.Length);
                    for (int i = 0; i < p.Length; i += 4)
                    {
                        int um = 255 - Math.Max(p[i], Math.Max(p[i + 1], p[i + 2])) - Math.Min(p[i], Math.Min(p[i + 1], p[i + 2]));
                        int grau = (p[i] + p[i + 1] + p[i + 2]) / 3 + um;      // Farben etwas zurücknehmen
                        p[i] = (byte)(blau + (6 * (p[i] + um) + 4 * grau) * 20 / 255);
                        p[i + 1] = (byte)(26 + (6 * (p[i + 1] + um) + 4 * grau) * 20 / 255);
                        p[i + 2] = (byte)(rot + (6 * (p[i + 2] + um) + 4 * grau) * 20 / 255);
                    }
                    Marshal.Copy(p, 0, z.Address + y * z.RowBytes, p.Length);
                }
            }
            return b;
        }
    }

    /// <summary>Karte zum Schieben und Zoomen. Ein Klick setzt den Standort.</summary>
    class Karte : Control
    {
        Kacheln kacheln;
        double mx = 0.5288, my = 0.3365, rad;               // Mitte, 0..1 über die ganze Welt (Deutschland)
        int zoom = 6;
        double? breite, laenge;
        Point gedrueckt, letzte;
        bool zieht, unten;
        public Symbole Symbol = Symbole.Liste[0];
        public double Links;                                // so weit deckt die Bedienung die Karte zu
        public event Action<double, double> Geklickt;
        static readonly Cursor kreuz = new Cursor(StandardCursorType.Cross), hand = new Cursor(StandardCursorType.SizeAll);

        public Karte() { Cursor = kreuz; ClipToBounds = true; Focusable = true; }
        public void Quelle(string vorlage) { kacheln = new Kacheln(vorlage); InvalidateVisual(); }

        double Gross { get { return 256 * Math.Pow(2, zoom); } }
        Point Mitte { get { return new Point((Links + Bounds.Width) / 2, Bounds.Height / 2); } }
        static double X(double l) { return (l + 180) / 360; }
        static double Y(double b) { double s = Math.Sin(Math.Clamp(b, -85, 85) * Math.PI / 180); return 0.5 - Math.Log((1 + s) / (1 - s)) / (4 * Math.PI); }

        public bool Gestoert { get { return kacheln != null && kacheln.Gestoert; } }
        public void Standort(double? b, double? l) { breite = b; laenge = l; InvalidateVisual(); }
        public void Zeige(double b, double l, int z) { mx = X(l); my = Y(b); zoom = z; InvalidateVisual(); }
        public void Takt() { if (kacheln != null && kacheln.Neu) { kacheln.Neu = false; InvalidateVisual(); } }
        public void Zoomen(int um) { Zoomen(um, Mitte); }

        void Zoomen(int um, Point an)
        {
            int z = Math.Clamp(zoom + um, 3, 18);
            if (z == zoom) return;
            var d = an - Mitte;
            double x = mx + d.X / Gross, y = my + d.Y / Gross;
            zoom = z;
            mx = x - d.X / Gross; my = y - d.Y / Gross;
            Grenzen();
        }

        void Grenzen() { mx -= Math.Floor(mx); my = Math.Clamp(my, 0, 1); InvalidateVisual(); }

        protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
        {
            rad += e.Delta.Y;                               // Touchpads liefern Bruchteile
            if (Math.Abs(rad) >= 1) { Zoomen(Math.Sign(rad), e.GetPosition(this)); rad = 0; }
            e.Handled = true;
        }
        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            Focus();
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
            gedrueckt = letzte = e.GetPosition(this); unten = true; zieht = false;
            e.Pointer.Capture(this);
        }
        protected override void OnPointerMoved(PointerEventArgs e)
        {
            if (!unten) return;
            var p = e.GetPosition(this);
            if (!zieht && Math.Abs(p.X - gedrueckt.X) + Math.Abs(p.Y - gedrueckt.Y) < 6) return;
            zieht = true; Cursor = hand;
            mx -= (p.X - letzte.X) / Gross; my -= (p.Y - letzte.Y) / Gross;
            letzte = p;
            Grenzen();
        }
        protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e) { unten = false; Cursor = kreuz; }
        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            if (!unten) return;
            unten = false; Cursor = kreuz;
            e.Pointer.Capture(null);
            if (zieht) return;
            var d = e.GetPosition(this) - Mitte;
            double x = mx + d.X / Gross, y = my + d.Y / Gross;
            x -= Math.Floor(x);
            Geklickt?.Invoke(Math.Atan(Math.Sinh(Math.PI * (1 - 2 * y))) * 180 / Math.PI, x * 360 - 180);
        }

        public override void Render(DrawingContext g)
        {
            bool dunkel = ActualThemeVariant == Avalonia.Styling.ThemeVariant.Dark;
            string v = dunkel ? "d" : "";
            g.FillRectangle(new SolidColorBrush(dunkel ? Color.FromRgb(24, 34, 46) : Color.FromRgb(226, 230, 233)), new Rect(Bounds.Size));
            if (kacheln == null) return;
            int n = 1 << zoom;
            double lx = mx * Gross - Mitte.X, ly = my * Gross - Mitte.Y;
            var fehlt = new List<string>();
            double s = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
            Func<double, double> ganz = w => Math.Round(w * s) / s;     // auf ganze Bildpunkte, sonst entstehen Fugen
            for (int y = (int)Math.Floor(ly / 256); y * 256 < ly + Bounds.Height; y++)
                for (int x = (int)Math.Floor(lx / 256); x * 256 < lx + Bounds.Width; x++)
                {
                    if (y < 0 || y >= n) continue;
                    var ziel = new Rect(new Point(ganz(x * 256 - lx), ganz(y * 256 - ly)), new Point(ganz((x + 1) * 256 - lx), ganz((y + 1) * 256 - ly)));
                    int tx = ((x % n) + n) % n;
                    string k = v + zoom + "/" + tx + "/" + y;
                    var b = kacheln.Hole(k);
                    if (b != null) { g.DrawImage(b, new Rect(b.Size), ziel); continue; }
                    fehlt.Add(k);
                    for (int h = 1; h < 5 && zoom - h > 2; h++)        // solange das gröbere Bild vergrößert zeigen
                    {
                        b = kacheln.Hole(v + (zoom - h) + "/" + (tx >> h) + "/" + (y >> h));
                        if (b == null) continue;
                        double w = b.Size.Width / (1 << h);
                        g.DrawImage(b, new Rect((tx & ((1 << h) - 1)) * w, (y & ((1 << h) - 1)) * w, w, w), ziel);
                        break;
                    }
                }
            kacheln.Wunsch(fehlt.OrderBy(k => { var t = k.TrimStart('d').Split('/'); return Math.Abs(int.Parse(t[1]) + .5 - mx * n) + Math.Abs(int.Parse(t[2]) + .5 - my * n); }).ToList());

            if (breite == null || laenge == null) return;
            double dx = X(laenge.Value) - mx; dx -= Math.Round(dx);
            var p = new Point(Mitte.X + dx * Gross, Mitte.Y + (Y(breite.Value) - my) * Gross);
            var farbe = new SolidColorBrush(Color.FromRgb(23, 133, 120));
            using (g.PushTransform(Matrix.CreateTranslation(p.X, p.Y)))
            {
                g.DrawEllipse(new SolidColorBrush(Colors.Black, .22), null, new Point(0, 0), 7, 3);
                g.DrawGeometry(Brushes.White, new Pen(farbe, 3, null, PenLineCap.Round, PenLineJoin.Round), Geometry.Parse("M0,0 L-9,-13 A22,22 0 1 1 9,-13 Z"));
                Symbol.Malen(g, new Rect(-15, -48, 30, 30));
            }
        }
    }

    /// <summary>Ortssuche ohne Internet, Namen aus GeoNames</summary>
    static class Orte
    {
        public class Ort { public string Name, Eins, Zwei; public double Breite, Laenge; public override string ToString() { return Name; } }
        static List<Ort> alle;

        /// <summary>Schreibweise zum Suchen, in orte.gz steht jeder Name schon so</summary>
        static string Einfach(string t)
        {
            t = t.Trim().ToLowerInvariant().Replace("ß", "ss").Replace("ä", "ae").Replace("ö", "oe").Replace("ü", "ue");
            const string von = "áàâãåçčćéèêëěíìîïłñńňóòôõøřšśúùûůýžźż", zu = "aaaaaccceeeeeiiiilnnnooooorssuuuuyzzz";
            var b = new StringBuilder(t);
            for (int i = 0; i < von.Length; i++) b.Replace(von[i], zu[i]);
            return b.ToString();
        }

        public static List<Ort> Suche(string t)
        {
            if (alle == null)
            {
                var l = new List<Ort>();
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("orte.gz"))
                using (var z = new GZipStream(s, CompressionMode.Decompress))
                using (var r = new StreamReader(z, Encoding.UTF8))
                    for (string a; (a = r.ReadLine()) != null;)
                    {
                        var f = a.Split('\t');
                        l.Add(new Ort { Name = f[0] + " (" + f[3] + ")", Eins = f[4], Zwei = f[5], Breite = double.Parse(f[1], CultureInfo.InvariantCulture), Laenge = double.Parse(f[2], CultureInfo.InvariantCulture) });
                    }
                alle = l;
            }
            t = Einfach(t);
            if (t.Length < 2) return new List<Ort>();
            return alle.Where(o => o.Eins.StartsWith(t, StringComparison.Ordinal) || o.Zwei.StartsWith(t, StringComparison.Ordinal))
                .OrderBy(o => o.Eins == t || o.Zwei == t ? 0 : 1).Take(7).ToList();
        }
    }
}
