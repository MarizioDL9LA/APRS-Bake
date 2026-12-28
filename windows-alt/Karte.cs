using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace AprsBake
{
    /// <summary>Lädt die sichtbaren Kartenbilder und hebt sie auf (Regeln des Kartenservers: eigener Name, aufheben, nichts auf Vorrat laden)</summary>
    class Kacheln
    {
        readonly string vorlage, ordner;
        readonly Dictionary<string, Bitmap> da = new Dictionary<string, Bitmap>();
        readonly Queue<string> alter = new Queue<string>();
        readonly Dictionary<string, DateTime> pause = new Dictionary<string, DateTime>();
        List<string> offen = new List<string>();
        readonly HashSet<string> laedt = new HashSet<string>();
        public volatile bool Neu, Gestoert;

        public Kacheln(string vorlage)
        {
            this.vorlage = vorlage;
            using (var h = SHA256.Create())
                ordner = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "APRS-Bake", "karte", BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(vorlage)), 0, 4).Replace("-", ""));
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
                catch (Exception x) when (x is WebException || x is IOException || x is ArgumentException || x is UnauthorizedAccessException) { Gestoert = true; }
                lock (da)
                {
                    laedt.Remove(k);
                    if (b == null) pause[k] = DateTime.UtcNow.AddSeconds(30);
                    else
                    {
                        da[k] = b; alter.Enqueue(k);
                        while (alter.Count > 300) da.Remove(alter.Dequeue());
                    }
                }
                Neu = true;
            }
        }

        Bitmap Bild(string k, bool dunkel)
        {
            string p = Path.Combine(ordner, k.Replace('/', '_') + ".png");
            bool alt = File.Exists(p);
            byte[] b = null;
            if (!alt || File.GetLastWriteTimeUtc(p) < DateTime.UtcNow.AddDays(-7))
            {
                try
                {
                    var t = k.Split('/');
                    var q = (HttpWebRequest)WebRequest.Create(vorlage.Replace("{z}", t[0]).Replace("{x}", t[1]).Replace("{y}", t[2]));
                    q.UserAgent = "APRS-Bake/" + Programm.Version + " (Windows desktop app)";
                    q.Timeout = q.ReadWriteTimeout = 15000;
                    if (alt) q.IfModifiedSince = File.GetLastWriteTime(p);
                    using (var r = q.GetResponse())
                    using (var s = r.GetResponseStream())
                    using (var m = new MemoryStream()) { s.CopyTo(m); b = m.ToArray(); }
                    new Bitmap(new MemoryStream(b)).Dispose();              // nur echte Bilder aufheben
                    Directory.CreateDirectory(ordner);
                    File.WriteAllBytes(p, b);
                }
                catch (WebException x) when (alt)
                {
                    var r = x.Response as HttpWebResponse;
                    if (r != null && r.StatusCode == HttpStatusCode.NotModified) File.SetLastWriteTimeUtc(p, DateTime.UtcNow);
                }
            }
            var bild = new Bitmap(new MemoryStream(b ?? File.ReadAllBytes(p)));
            if (!dunkel) return bild;
            using (bild) return Dunkel(bild);
        }

        /// <summary>Dreht hell und dunkel um, die Farbtöne bleiben: Wald bleibt grün, Wasser blau</summary>
        static Bitmap Dunkel(Bitmap von)
        {
            var r = new Rectangle(0, 0, von.Width, von.Height);
            var b = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(b)) g.DrawImage(von, r, r, GraphicsUnit.Pixel);
            var z = b.LockBits(r, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            var p = new byte[z.Stride * z.Height];
            Marshal.Copy(z.Scan0, p, 0, p.Length);
            for (int i = 0; i < p.Length; i += 4)
            {
                int um = 255 - Math.Max(p[i], Math.Max(p[i + 1], p[i + 2])) - Math.Min(p[i], Math.Min(p[i + 1], p[i + 2]));
                int grau = (p[i] + p[i + 1] + p[i + 2]) / 3 + um;
                p[i] = (byte)(36 + (6 * (p[i] + um) + 4 * grau) * 20 / 255);
                p[i + 1] = (byte)(26 + (6 * (p[i + 1] + um) + 4 * grau) * 20 / 255);
                p[i + 2] = (byte)(18 + (6 * (p[i + 2] + um) + 4 * grau) * 20 / 255);
            }
            Marshal.Copy(p, 0, z.Scan0, p.Length);
            b.UnlockBits(z);
            return b;
        }
    }

    /// <summary>Karte zum Schieben und Zoomen. Ein Klick setzt den Standort.</summary>
    class Karte : Control
    {
        readonly Kacheln kacheln;
        readonly float skala;
        double mx = 0.5288, my = 0.3365;                    // Mitte, 0..1 über die ganze Welt (Deutschland)
        int zoom = 6;
        double? breite, laenge;
        Point gedrueckt, letzte;
        bool zieht, unten;
        public bool Dunkel;
        public Symbole Symbol = Symbole.Liste[0];
        public event Action<double, double> Geklickt;

        public Karte(string vorlage, float skala)
        {
            this.skala = skala;
            kacheln = new Kacheln(vorlage);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Cursor = Cursors.Cross;
        }

        double Gross { get { return 256 * skala * Math.Pow(2, zoom); } }
        static double X(double l) { return (l + 180) / 360; }
        static double Y(double b) { double s = Math.Sin(Math.Max(-85, Math.Min(85, b)) * Math.PI / 180); return 0.5 - Math.Log((1 + s) / (1 - s)) / (4 * Math.PI); }

        public void Standort(double? b, double? l) { if (b == breite && l == laenge) return; breite = b; laenge = l; Invalidate(); }
        public void Zeige(double b, double l, int z) { mx = X(l); my = Y(b); zoom = z; Invalidate(); }
        public void Takt() { if (kacheln.Neu) { kacheln.Neu = false; Invalidate(); } }

        public void Zoomen(int um, Point an)
        {
            int z = Math.Max(3, Math.Min(18, zoom + um));
            if (z == zoom) return;
            double dx = an.X - Width / 2.0, dy = an.Y - Height / 2.0, x = mx + dx / Gross, y = my + dy / Gross;
            zoom = z;
            mx = x - dx / Gross; my = y - dy / Gross;
            Grenzen(); Invalidate();
        }

        void Grenzen() { mx -= Math.Floor(mx); my = Math.Max(0, Math.Min(1, my)); }

        Rectangle Knopf(int i) { int g = (int)(32 * skala), r = (int)(10 * skala); return new Rectangle(r, r + i * (g + 2), g, g); }

        protected override void OnMouseWheel(MouseEventArgs e) { Zoomen(e.Delta > 0 ? 1 : -1, e.Location); }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); if (FindForm() == Form.ActiveForm) Focus(); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            if (e.Button != MouseButtons.Left) return;
            for (int i = 0; i < 2; i++) if (Knopf(i).Contains(e.Location)) { Zoomen(i == 0 ? 1 : -1, new Point(Width / 2, Height / 2)); return; }
            gedrueckt = letzte = e.Location; unten = true; zieht = false;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!unten) { Cursor = Knopf(0).Contains(e.Location) || Knopf(1).Contains(e.Location) ? Cursors.Hand : Cursors.Cross; return; }
            if (!zieht && Math.Abs(e.X - gedrueckt.X) + Math.Abs(e.Y - gedrueckt.Y) < 6 * skala) return;
            zieht = true; Cursor = Cursors.SizeAll;
            mx -= (e.X - letzte.X) / Gross; my -= (e.Y - letzte.Y) / Gross;
            letzte = e.Location;
            Grenzen(); Invalidate();
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (!unten || e.Button != MouseButtons.Left) return;
            unten = false; Cursor = Cursors.Cross;
            if (zieht) return;
            double x = mx + (e.X - Width / 2.0) / Gross, y = my + (e.Y - Height / 2.0) / Gross;
            x -= Math.Floor(x);
            double b = Math.Atan(Math.Sinh(Math.PI * (1 - 2 * y))) * 180 / Math.PI;
            if (Geklickt != null) Geklickt(b, x * 360 - 180);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Dunkel ? Color.FromArgb(24, 34, 46) : Color.FromArgb(226, 230, 233));
            string v = Dunkel ? "d" : "";
            int n = 1 << zoom, k = (int)(256 * skala);
            double lx = mx * Gross - Width / 2.0, ly = my * Gross - Height / 2.0;
            var fehlt = new List<string>();
            g.InterpolationMode = skala == 1 ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBilinear;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            double kg = Gross / n;
            for (int y = (int)Math.Floor(ly / kg); y * kg < ly + Height; y++)
                for (int x = (int)Math.Floor(lx / kg); x * kg < lx + Width; x++)
                {
                    if (y < 0 || y >= n) continue;
                    int x1 = (int)Math.Round(x * kg - lx), y1 = (int)Math.Round(y * kg - ly), x2 = (int)Math.Round((x + 1) * kg - lx), y2 = (int)Math.Round((y + 1) * kg - ly);
                    int tx = ((x % n) + n) % n;
                    string s = v + zoom + "/" + tx + "/" + y;
                    var b = kacheln.Hole(s);
                    var ziel = new Rectangle(x1, y1, x2 - x1, y2 - y1);
                    if (b != null) { g.DrawImage(b, ziel, 0, 0, b.Width, b.Height, GraphicsUnit.Pixel); continue; }
                    fehlt.Add(s);
                    for (int h = 1; h < 5 && zoom - h > 2; h++)            // solange das gröbere Bild vergrößert zeigen
                    {
                        b = kacheln.Hole(v + (zoom - h) + "/" + (tx >> h) + "/" + (y >> h));
                        if (b == null) continue;
                        int w = b.Width >> h;
                        g.DrawImage(b, ziel, (tx & ((1 << h) - 1)) * w, (y & ((1 << h) - 1)) * w, w, w, GraphicsUnit.Pixel);
                        break;
                    }
                }
            fehlt = fehlt.OrderBy(s => { var t = s.TrimStart('d').Split('/'); return Math.Abs(int.Parse(t[1]) + .5 - mx * n) + Math.Abs(int.Parse(t[2]) + .5 - my * n); }).ToList();
            kacheln.Wunsch(fehlt);
            g.PixelOffsetMode = PixelOffsetMode.Default;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            if (breite != null && laenge != null)
            {
                double dx = X(laenge.Value) - mx; dx -= Math.Round(dx);
                float px = (float)(Width / 2.0 + dx * Gross), py = (float)(Height / 2.0 + (Y(breite.Value) - my) * Gross), r = 20 * skala;
                if (px > -100 && px < Width + 100 && py > -100 && py < Height + 100)
                {
                    using (var st = new Pen(Color.FromArgb(23, 133, 120), 2.5f * skala))
                    {
                        g.FillPolygon(Brushes.White, new[] { new PointF(px - 8 * skala, py - 14 * skala), new PointF(px, py), new PointF(px + 8 * skala, py - 14 * skala) });
                        g.DrawLines(st, new[] { new PointF(px - 8 * skala, py - 14 * skala), new PointF(px, py), new PointF(px + 8 * skala, py - 14 * skala) });
                        g.FillEllipse(Brushes.White, px - r, py - 12 * skala - 2 * r, 2 * r, 2 * r);
                        g.DrawEllipse(st, px - r, py - 12 * skala - 2 * r, 2 * r, 2 * r);
                    }
                    Symbol.Malen(g, new RectangleF(px - 13 * skala, py - 12 * skala - r - 13 * skala, 26 * skala, 26 * skala));
                }
            }
            using (var st = new Pen(Color.FromArgb(40, 48, 58), 2.4f * skala))
                for (int i = 0; i < 2; i++)
                {
                    var q = Knopf(i); float cx = q.X + q.Width / 2f, cy = q.Y + q.Height / 2f, w = 7 * skala;
                    g.FillRectangle(Brushes.White, q);
                    g.DrawRectangle(Pens.Gray, q);
                    g.DrawLine(st, cx - w, cy, cx + w, cy);
                    if (i == 0) g.DrawLine(st, cx, cy - w, cx, cy + w);
                }
            Schild(g, "© OpenStreetMap-Mitwirkende", Width, Height, true);
            if (kacheln.Gestoert && fehlt.Count > 0) Schild(g, "Die Karte lädt gerade nicht. Ist das Internet da?", Width / 2, Height / 2, false);
        }

        void Schild(Graphics g, string t, int x, int y, bool ecke)
        {
            var m = g.MeasureString(t, Font);
            float a = ecke ? x - m.Width - 4 : x - m.Width / 2, b = ecke ? y - m.Height - 2 : y;
            using (var h = new SolidBrush(Color.FromArgb(215, 255, 255, 255))) g.FillRectangle(h, a - 3, b - 1, m.Width + 8, m.Height + 4);
            g.DrawString(t, Font, Brushes.Black, a, b);
        }
    }

    /// <summary>Ortssuche ohne Internet, Namen aus GeoNames</summary>
    static class Orte
    {
        public class Ort { public string Name, Schluessel, Schluessel2; public double Breite, Laenge; public override string ToString() { return Name; } }
        static List<Ort> alle;

        /// <summary>Schreibweise zum Suchen, in orte.gz steht jeder Name schon so</summary>
        static string Einfach(string t)
        {
            t = t.Trim().ToLowerInvariant().Replace("ß", "ss").Replace("ä", "ae").Replace("ö", "oe").Replace("ü", "ue");
            return new string(t.Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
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
                        l.Add(new Ort { Name = f[0] + " (" + f[3] + ")", Schluessel = f[4], Schluessel2 = f[5], Breite = double.Parse(f[1], CultureInfo.InvariantCulture), Laenge = double.Parse(f[2], CultureInfo.InvariantCulture) });
                    }
                alle = l;
            }
            t = Einfach(t);
            if (t.Length < 2) return new List<Ort>();
            return alle.Where(o => o.Schluessel.StartsWith(t, StringComparison.Ordinal) || o.Schluessel2.StartsWith(t, StringComparison.Ordinal))
                .OrderBy(o => o.Schluessel == t || o.Schluessel2 == t ? 0 : 1).Take(8).ToList();
        }
    }
}
