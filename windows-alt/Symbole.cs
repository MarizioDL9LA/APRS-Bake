using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace AprsBake
{
    /// <summary>Eine Auswahl der APRS-Symbole. Die Bilder sind selbst gezeichnet, in einem Feld von 32 x 32 Punkten.</summary>
    class Symbole
    {
        public readonly string Code, Name;
        readonly Action<Graphics> bild;
        Symbole(string code, string name, Action<Graphics> bild) { Code = code; Name = name; this.bild = bild; }
        public override string ToString() { return Name; }

        static readonly Color Blau = Color.FromArgb(29, 98, 176), Rot = Color.FromArgb(200, 55, 45), Dunkel = Color.FromArgb(40, 48, 58), Hell = Color.FromArgb(250, 244, 230), Gruen = Color.FromArgb(46, 130, 80), Glas = Color.FromArgb(190, 220, 240);

        static void Flaeche(Graphics g, Color c, params float[] p)
        {
            var q = new PointF[p.Length / 2];
            for (int i = 0; i < q.Length; i++) q[i] = new PointF(p[2 * i], p[2 * i + 1]);
            using (var b = new SolidBrush(c)) g.FillPolygon(b, q);
            using (var s = new Pen(Dunkel, 1.4f) { LineJoin = LineJoin.Round }) g.DrawPolygon(s, q);
        }
        static void Kasten(Graphics g, Color c, float x, float y, float w, float h) { Flaeche(g, c, x, y, x + w, y, x + w, y + h, x, y + h); }
        static void Kreis(Graphics g, Color c, float x, float y, float r)
        {
            using (var b = new SolidBrush(c)) g.FillEllipse(b, x - r, y - r, 2 * r, 2 * r);
            using (var s = new Pen(Dunkel, 1.4f)) g.DrawEllipse(s, x - r, y - r, 2 * r, 2 * r);
        }
        static void Linie(Graphics g, float dick, params float[] p)
        {
            using (var s = new Pen(Dunkel, dick) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                for (int i = 0; i + 3 < p.Length; i += 2) g.DrawLine(s, p[i], p[i + 1], p[i + 2], p[i + 3]);
        }
        static void Haus(Graphics g)
        {
            Kasten(g, Hell, 7, 15, 18, 13);
            Flaeche(g, Rot, 3, 16, 16, 4, 29, 16);
            Kasten(g, Blau, 13.5f, 20, 5, 8);
        }
        static void Raeder(Graphics g, float a, float b) { Kreis(g, Dunkel, a, 24, 3); Kreis(g, Dunkel, b, 24, 3); }

        public static readonly Symbole[] Liste =
        {
            new Symbole("/-", "Haus", Haus),
            new Symbole("/y", "Haus mit Antenne", g => {
                g.TranslateTransform(0, 4); Haus(g); g.TranslateTransform(0, -4);
                Linie(g, 1.8f, 16, 9, 16, 2); Linie(g, 1.8f, 7, 4, 25, 4); Linie(g, 1.8f, 9, 2, 9, 6); Linie(g, 1.8f, 23, 2, 23, 6); }),
            new Symbole("/l", "Laptop", g => { Kasten(g, Dunkel, 7, 7, 18, 13); Kasten(g, Glas, 9, 9, 14, 9); Flaeche(g, Hell, 7, 20, 25, 20, 29, 26, 3, 26); }),
            new Symbole("/r", "Antennenmast", g => {
                Linie(g, 2, 9, 29, 16, 9, 23, 29); Linie(g, 1.6f, 11.5f, 22, 20.5f, 22); Linie(g, 1.6f, 13.5f, 16, 18.5f, 16); Kreis(g, Rot, 16, 8, 2.6f);
                using (var s = new Pen(Rot, 2)) { g.DrawArc(s, 9, 1, 14, 14, -40, 80); g.DrawArc(s, 9, 1, 14, 14, 140, 80); g.DrawArc(s, 5, -3, 22, 22, -40, 80); g.DrawArc(s, 5, -3, 22, 22, 140, 80); } }),
            new Symbole("/[", "Person", g => { Linie(g, 3, 16, 12, 16, 20, 11, 29); Linie(g, 3, 16, 20, 21, 29); Linie(g, 3, 9, 17, 16, 13, 23, 17); Kreis(g, Hell, 16, 7, 4); }),
            new Symbole("/;", "Portabel (Zelt)", g => { Flaeche(g, Gruen, 2, 27, 16, 6, 30, 27); Flaeche(g, Dunkel, 11, 27, 16, 15, 21, 27); }),
            new Symbole("/>", "Auto", g => { Flaeche(g, Blau, 2, 23, 2, 17, 8, 16, 12, 10, 21, 10, 26, 16, 30, 18, 30, 23); Flaeche(g, Glas, 11, 16, 14, 12, 20, 12, 23, 16); Raeder(g, 9, 23); }),
            new Symbole("/v", "Kleinbus", g => { Flaeche(g, Rot, 2, 24, 2, 9, 23, 9, 30, 17, 30, 24); Flaeche(g, Glas, 18, 16, 18, 11, 22, 11, 27, 16); Kasten(g, Glas, 6, 11, 9, 5); Raeder(g, 9, 23); }),
            new Symbole("/R", "Wohnmobil", g => { Flaeche(g, Hell, 2, 24, 2, 6, 27, 6, 27, 14, 30, 18, 30, 24); Kasten(g, Glas, 6, 9, 7, 5); Flaeche(g, Glas, 22, 17, 22, 13, 26, 13, 28, 17); Raeder(g, 9, 23); }),
            new Symbole("/b", "Fahrrad", g => { Kreis(g, Color.White, 8, 21, 5.5f); Kreis(g, Color.White, 24, 21, 5.5f); Linie(g, 2, 8, 21, 13, 13, 21, 13, 16, 21, 8, 21); Linie(g, 2, 13, 13, 16, 21); Linie(g, 2, 24, 21, 20, 9, 24, 9); Linie(g, 2.4f, 10, 11, 15, 11); }),
            new Symbole("/Y", "Segelboot", g => { Linie(g, 1.8f, 16, 24, 16, 3); Flaeche(g, Color.White, 17, 4, 27, 20, 17, 20); Flaeche(g, Hell, 15, 7, 15, 20, 7, 20); Flaeche(g, Blau, 4, 23, 28, 23, 24, 29, 8, 29); }),
        };

        public static Symbole Suche(string code) { return Array.Find(Liste, s => s.Code == code) ?? Liste[0]; }

        public void Malen(Graphics g, RectangleF r)
        {
            var z = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(r.X, r.Y);
            g.ScaleTransform(r.Width / 32, r.Height / 32);
            bild(g);
            g.Restore(z);
        }
    }
}
