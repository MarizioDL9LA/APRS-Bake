using System;
using Avalonia;
using Avalonia.Media;

namespace AprsBake
{
    /// <summary>Eine Auswahl der APRS-Symbole. Die Bilder sind selbst gezeichnet, in einem Feld von 32 x 32 Punkten.</summary>
    class Symbole
    {
        public readonly string Code, Name;
        readonly Action<DrawingContext> bild;
        Symbole(string code, string name, Action<DrawingContext> bild) { Code = code; Name = name; this.bild = bild; }
        public override string ToString() { return Name; }

        static IBrush F(byte r, byte g, byte b) { return new SolidColorBrush(Color.FromRgb(r, g, b)).ToImmutable(); }
        static readonly IBrush Blau = F(42, 112, 176), Rot = F(208, 62, 52), Dunkel = F(40, 48, 58), Hell = F(250, 244, 230), Gruen = F(23, 133, 120), Glas = F(190, 220, 240), Weiss = F(255, 255, 255);
        static IPen Stift(double dick, IBrush farbe = null) { return new Pen(farbe ?? Dunkel, dick, null, PenLineCap.Round, PenLineJoin.Round); }

        static void Flaeche(DrawingContext g, IBrush c, params double[] p)
        {
            var q = new Point[p.Length / 2];
            for (int i = 0; i < q.Length; i++) q[i] = new Point(p[2 * i], p[2 * i + 1]);
            g.DrawGeometry(c, Stift(1.4), new PolylineGeometry(q, true));
            g.DrawLine(Stift(1.4), q[q.Length - 1], q[0]);
        }
        static void Kasten(DrawingContext g, IBrush c, double x, double y, double w, double h) { g.DrawRectangle(c, Stift(1.4), new Rect(x, y, w, h)); }
        static void Kreis(DrawingContext g, IBrush c, double x, double y, double r) { g.DrawEllipse(c, Stift(1.4), new Point(x, y), r, r); }
        static void Linie(DrawingContext g, double dick, params double[] p)
        {
            var s = Stift(dick);
            for (int i = 0; i + 3 < p.Length; i += 2) g.DrawLine(s, new Point(p[i], p[i + 1]), new Point(p[i + 2], p[i + 3]));
        }
        static void Haus(DrawingContext g)
        {
            Kasten(g, Hell, 7, 15, 18, 13);
            Flaeche(g, Rot, 3, 16, 16, 4, 29, 16);
            Kasten(g, Blau, 13.5, 20, 5, 8);
        }
        static void Raeder(DrawingContext g, double a, double b) { Kreis(g, Dunkel, a, 24, 3); Kreis(g, Dunkel, b, 24, 3); }

        public static readonly Symbole[] Liste =
        {
            new Symbole("/-", "Haus", Haus),
            new Symbole("/y", "Haus mit Antenne", g => {
                using (g.PushTransform(Matrix.CreateTranslation(0, 4))) Haus(g);
                Linie(g, 1.8, 16, 9, 16, 2); Linie(g, 1.8, 7, 4, 25, 4); Linie(g, 1.8, 9, 2, 9, 6); Linie(g, 1.8, 23, 2, 23, 6); }),
            new Symbole("/l", "Laptop", g => { Kasten(g, Dunkel, 7, 7, 18, 13); Kasten(g, Glas, 9, 9, 14, 9); Flaeche(g, Hell, 7, 20, 25, 20, 29, 26, 3, 26); }),
            new Symbole("/r", "Antennenmast", g => {
                Linie(g, 2, 9, 29, 16, 9, 23, 29); Linie(g, 1.6, 11.5, 22, 20.5, 22); Linie(g, 1.6, 13.5, 16, 18.5, 16); Kreis(g, Rot, 16, 8, 2.6);
                g.DrawGeometry(null, Stift(2, Rot), Geometry.Parse("M21,3.5 A7,7 0 0 1 21,12.5 M11,3.5 A7,7 0 0 0 11,12.5 M24.4,1 A11,11 0 0 1 24.4,15 M7.6,1 A11,11 0 0 0 7.6,15")); }),
            new Symbole("/[", "Person", g => { Linie(g, 3, 16, 12, 16, 20, 11, 29); Linie(g, 3, 16, 20, 21, 29); Linie(g, 3, 9, 17, 16, 13, 23, 17); Kreis(g, Hell, 16, 7, 4); }),
            new Symbole("/;", "Portabel (Zelt)", g => { Flaeche(g, Gruen, 2, 27, 16, 6, 30, 27); Flaeche(g, Dunkel, 11, 27, 16, 15, 21, 27); }),
            new Symbole("/>", "Auto", g => { Flaeche(g, Blau, 2, 23, 2, 17, 8, 16, 12, 10, 21, 10, 26, 16, 30, 18, 30, 23); Flaeche(g, Glas, 11, 16, 14, 12, 20, 12, 23, 16); Raeder(g, 9, 23); }),
            new Symbole("/v", "Kleinbus", g => { Flaeche(g, Rot, 2, 24, 2, 9, 23, 9, 30, 17, 30, 24); Flaeche(g, Glas, 18, 16, 18, 11, 22, 11, 27, 16); Kasten(g, Glas, 6, 11, 9, 5); Raeder(g, 9, 23); }),
            new Symbole("/R", "Wohnmobil", g => { Flaeche(g, Hell, 2, 24, 2, 6, 27, 6, 27, 14, 30, 18, 30, 24); Kasten(g, Glas, 6, 9, 7, 5); Flaeche(g, Glas, 22, 17, 22, 13, 26, 13, 28, 17); Raeder(g, 9, 23); }),
            new Symbole("/b", "Fahrrad", g => { Kreis(g, Weiss, 8, 21, 5.5); Kreis(g, Weiss, 24, 21, 5.5); Linie(g, 2, 8, 21, 13, 13, 21, 13, 16, 21, 8, 21); Linie(g, 2, 13, 13, 16, 21); Linie(g, 2, 24, 21, 20, 9, 24, 9); Linie(g, 2.4, 10, 11, 15, 11); }),
            new Symbole("/Y", "Segelboot", g => { Linie(g, 1.8, 16, 24, 16, 3); Flaeche(g, Weiss, 17, 4, 27, 20, 17, 20); Flaeche(g, Hell, 15, 7, 15, 20, 7, 20); Flaeche(g, Blau, 4, 23, 28, 23, 24, 29, 8, 29); }),
        };

        public static Symbole Suche(string code) { return Array.Find(Liste, s => s.Code == code) ?? Liste[0]; }

        public void Malen(DrawingContext g, Rect r)
        {
            using (g.PushTransform(Matrix.CreateScale(r.Width / 32, r.Height / 32) * Matrix.CreateTranslation(r.X, r.Y))) bild(g);
        }
    }

    /// <summary>Symbol als Bild in der Auswahlliste</summary>
    class SymbolBild : Avalonia.Controls.Control
    {
        public static readonly StyledProperty<object> SymbolProperty = AvaloniaProperty.Register<SymbolBild, object>(nameof(Symbol));
        public object Symbol { get { return GetValue(SymbolProperty); } set { SetValue(SymbolProperty, value); } }
        static SymbolBild() { AffectsRender<SymbolBild>(SymbolProperty); }
        public override void Render(DrawingContext g) { (Symbol as Symbole)?.Malen(g, new Rect(Bounds.Size)); }
    }
}
