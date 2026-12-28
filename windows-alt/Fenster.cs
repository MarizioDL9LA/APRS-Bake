using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace AprsBake
{
    class Fenster : Form
    {
        static readonly Color Gruen = Color.FromArgb(38, 140, 75), Rot = Color.FromArgb(190, 50, 40), Gelb = Color.FromArgb(214, 140, 20), Grau = Color.FromArgb(120, 128, 136);
        readonly float S;
        readonly Einstellungen stand;                       // was gespeichert ist
        readonly Sender sender;
        readonly NotifyIcon ablage = new NotifyIcon();
        readonly Icon[] bilder = new Icon[4];
        readonly System.Windows.Forms.Timer takt = new System.Windows.Forms.Timer { Interval = 500 };
        readonly ToolTip tipp = new ToolTip { AutoPopDelay = 20000 };
        TextBox ruf, text, frequenz, ablageFeld, ton, frequenz2, ablage2, ton2, breite, laenge, ort;
        ComboBox symbol, art, art2, server;
        NumericUpDown minuten;
        CheckBox autostart;
        Label vorschau, hinweis, lage, frei;
        Panel punkt;
        Button speichern, aus, jetzt, farben;
        bool dunkel;
        ListBox protokoll, treffer;
        Karte karte;
        bool beenden, gesagt, fuellt;
        int zeilen = -1;

        int P(double v) { return (int)Math.Round(v * S); }

        public Fenster(bool still)
        {
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) S = Math.Max(1, g.DpiX / 96);
            stand = Einstellungen.Laden();
            sender = new Sender(stand);
            Font = new Font("Segoe UI", 9.75f);
            AutoScaleMode = AutoScaleMode.None;
            Text = "APRS-Bake " + Programm.Version + " by DL9LA";
            ClientSize = new Size(P(1060), P(700));
            StartPosition = FormStartPosition.CenterScreen;
            AutoScroll = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception x) when (x is IOException || x is ArgumentException) { }
            for (int i = 0; i < 4; i++) bilder[i] = Ablagebild(new[] { Grau, Gelb, Gruen, Rot }[i]);
            Aufbau();
            Fuellen();

            var m = new ContextMenuStrip();
            m.Items.Add("Öffnen", null, (o, e) => Zeigen()).Font = new Font(Font, FontStyle.Bold);
            m.Items.Add("Jetzt senden", null, (o, e) => sender.Jetzt());
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("Beenden", null, (o, e) => Schluss(true));
            m.Opening += (o, e) => m.Items[1].Enabled = sender.Lage == Lage.Laeuft;
            ablage.ContextMenuStrip = m;
            ablage.MouseClick += (o, e) => { if (e.Button == MouseButtons.Left) Zeigen(); };
            takt.Tick += (o, e) => Takt();
            takt.Start();
            Takt();
            ablage.Visible = true;
            if (!still) Show();
        }

        void Zeigen()
        {
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
        }

        Icon Ablagebild(Color c)
        {
            using (var b = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var f = new SolidBrush(c)) g.FillEllipse(f, 0, 0, 31, 31);
                using (var s = new Pen(Color.White, 2.6f))
                {
                    g.DrawLine(s, 16, 13, 10, 27); g.DrawLine(s, 16, 13, 22, 27); g.DrawLine(s, 12, 22, 20, 22);
                    g.FillEllipse(Brushes.White, 13, 8, 6, 6);
                    g.DrawArc(s, 8, 3, 16, 16, -45, 90); g.DrawArc(s, 8, 3, 16, 16, 135, 90);
                }
                return Icon.FromHandle(b.GetHicon());
            }
        }

        // -- Aufbau
        T Neu<T>(Control in_, T c, double x, double y, double w, double h, string hilfe = null) where T : Control
        {
            c.SetBounds(P(x), P(y), P(w), P(h));
            in_.Controls.Add(c);
            if (hilfe != null) tipp.SetToolTip(c, hilfe);
            return c;
        }
        Label Wort(Control in_, string t, double x, double y, double w) { return Neu(in_, new Label { Text = t, TextAlign = ContentAlignment.MiddleLeft }, x, y, w, 25); }
        Label Leise(Control in_, string t, double x, double y, double w) { var l = Wort(in_, t, x, y, w); l.Tag = "leise"; return l; }

        Panel Kasten(string t, double y, double h)
        {
            var k = Neu(this, new Panel { Tag = "kasten" }, 12, y, 400, h);
            k.Paint += (o, e) => { using (var s = new Pen(Rand)) e.Graphics.DrawRectangle(s, 0, 0, k.Width - 1, k.Height - 1); };
            Wort(k, t, 12, 6, 110).Font = new Font(Font, FontStyle.Bold);
            return k;
        }
        TextBox Feld(Control in_, double x, double y, double w, string hilfe = null) { return Neu(in_, new TextBox { BorderStyle = BorderStyle.FixedSingle }, x, y, w, 25, hilfe); }
        ComboBox Wahl(Control in_, object[] werte, double x, double y, double w, bool frei_ = false, string hilfe = null)
        {
            var c = Neu(in_, new ComboBox { DropDownStyle = frei_ ? ComboBoxStyle.DropDown : ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat }, x, y, w, 25, hilfe);
            c.Items.AddRange(werte);
            return c;
        }

        void Aufbau()
        {
            var kopf = Neu(this, new Panel(), 0, 0, 1060, 58);
            kopf.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            kopf.Resize += (o, e) => kopf.Invalidate();
            kopf.Paint += (o, e) =>
            {
                using (var f = new LinearGradientBrush(kopf.ClientRectangle, Color.FromArgb(23, 133, 120), Color.FromArgb(42, 112, 176), 0f)) e.Graphics.FillRectangle(f, kopf.ClientRectangle);
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var z = g.Save();
                g.TranslateTransform(P(10), P(9)); g.ScaleTransform(S * 1.65f, S * 1.65f);
                using (var s = new Pen(Color.White, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    g.DrawLine(s, 12, 11, 7.5f, 21); g.DrawLine(s, 12, 11, 16.5f, 21); g.DrawLine(s, 9.3f, 17, 14.7f, 17);
                    g.DrawArc(s, 6.4f, 2.4f, 11.2f, 11.2f, -46, 92); g.DrawArc(s, 6.4f, 2.4f, 11.2f, 11.2f, 134, 92);
                    g.DrawArc(s, 2.6f, -1.4f, 18.8f, 18.8f, -46, 92); g.DrawArc(s, 2.6f, -1.4f, 18.8f, 18.8f, 134, 92);
                    g.FillEllipse(Brushes.White, 9.8f, 5.8f, 4.4f, 4.4f);
                }
                g.Restore(z);
                using (var gross = new Font(Font.FontFamily, 15f, FontStyle.Bold)) TextRenderer.DrawText(g, "APRS-Bake", gross, new Point(P(58), P(6)), Color.White);
                TextRenderer.DrawText(g, "by DL9LA, Version " + Programm.Version, Font, new Point(P(61), P(33)), Color.FromArgb(225, 240, 245));
            };
            punkt = Neu(kopf, new Panel { BackColor = Color.Transparent }, 250, 23, 12, 12);
            punkt.Paint += (o, e) => { e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; using (var f = new SolidBrush(Farbe(sender.Lage))) e.Graphics.FillEllipse(f, 0, 0, punkt.Width - 1, punkt.Height - 1); using (var r = new Pen(Color.White, 1.5f)) e.Graphics.DrawEllipse(r, 1, 1, punkt.Width - 3, punkt.Height - 3); };
            lage = Neu(kopf, new Label { AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false, BackColor = Color.Transparent, ForeColor = Color.White, Tag = "fest" }, 270, 9, 660, 40);
            lage.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            farben = Neu(kopf, new Button { FlatStyle = FlatStyle.Flat, ForeColor = Color.White, BackColor = Color.FromArgb(38, 100, 156), Tag = "fest" }, 946, 13, 100, 32, "Farben: hell, dunkel oder wie Windows");
            farben.FlatAppearance.BorderColor = Color.FromArgb(150, 200, 220);
            farben.Anchor = AnchorStyles.Top | AnchorStyles.Right;

            var g1 = Kasten("Deine Station", 68, 70);
            ruf = Feld(g1, 12, 34, 110, "Dein eigenes Rufzeichen, wenn du magst mit Zusatz, zum Beispiel DL1ABC-7");
            ruf.CharacterCasing = CharacterCasing.Upper; ruf.MaxLength = 9;
            symbol = Wahl(g1, Symbole.Liste, 132, 33, 256);
            symbol.DrawMode = DrawMode.OwnerDrawFixed; symbol.ItemHeight = P(20); symbol.MaxDropDownItems = 11;
            symbol.DrawItem += (o, e) =>
            {
                e.DrawBackground();
                if (e.Index < 0) return;
                var r = new RectangleF(e.Bounds.X + 3, e.Bounds.Y + 1, e.Bounds.Height - 2, e.Bounds.Height - 2);
                e.Graphics.FillRectangle(Brushes.White, r);
                Symbole.Liste[e.Index].Malen(e.Graphics, r);
                TextRenderer.DrawText(e.Graphics, Symbole.Liste[e.Index].Name, Font, new Rectangle(e.Bounds.X + e.Bounds.Height + P(8), e.Bounds.Y, e.Bounds.Width, e.Bounds.Height), e.ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
            };

            var g2 = Kasten("QRV", 146, 122);
            var leer = Leise(g2, "was leer bleibt, wird nicht gesendet", 124, 6, 264); leer.TextAlign = ContentAlignment.MiddleRight;
            string[] namen = { "Frequenz", "Ablage", "Ton", "Art" };
            for (int i = 0; i < 4; i++) Leise(g2, namen[i], new[] { 12, 128, 208, 288 }[i], 29, 78);
            string ha = "-7.60 steht gut lesbar hinter der Frequenz.\n-760 ist die Schreibweise, die manche Funkgeräte übernehmen. Dann entfällt das QRV davor.", ht = "CTCSS, zum Beispiel 71.9, oder 1750 für den Tonruf";
            frequenz = Feld(g2, 12, 54, 106, "Zum Beispiel 145.500"); ablageFeld = Feld(g2, 128, 54, 70, ha); ton = Feld(g2, 208, 54, 70, ht); art = Wahl(g2, Einstellungen.Arten, 288, 53, 100);
            frequenz2 = Feld(g2, 12, 86, 106, "Zweite Frequenz"); ablage2 = Feld(g2, 128, 86, 70, ha); ton2 = Feld(g2, 208, 86, 70, ht); art2 = Wahl(g2, Einstellungen.Arten, 288, 85, 100);

            var g3 = Kasten("Text", 276, 134);
            frei = Leise(g3, "", 150, 6, 238); frei.TextAlign = ContentAlignment.MiddleRight;
            text = Feld(g3, 12, 34, 376, "Umlaute zählen doppelt. Funkgeräte zeigen oft nur die ersten 40 Zeichen, die Karten im Internet alles.");
            text.MaxLength = Einstellungen.TextLaenge;
            vorschau = Neu(g3, new Label { Padding = new Padding(P(4)), UseMnemonic = false, Tag = "feld" }, 12, 66, 376, 60);

            var g4 = Kasten("Senden", 418, 124);
            Wort(g4, "Alle", 12, 34, 34);
            minuten = Neu(g4, new NumericUpDown { Minimum = 5, Maximum = 1440, BorderStyle = BorderStyle.FixedSingle }, 48, 34, 66, 25, "Für eine feste Station reichen 20 bis 30 Minuten");
            Wort(g4, "Minuten", 120, 34, 70);
            server = Wahl(g4, Einstellungen.ServerListe, 12, 65, 376, true, "Du kannst jeden APRS-Server eintragen. Ohne Port wird 14580 genommen.");
            autostart = Neu(g4, new CheckBox { Text = "Startet automatisch mit Windows" }, 13, 94, 370, 24, "Startet unsichtbar im Hintergrund und sendet gleich los");

            speichern = Neu(this, new Button { FlatStyle = FlatStyle.Flat, ForeColor = Color.White, Tag = "fest" }, 12, 552, 190, 38);
            speichern.FlatAppearance.BorderSize = 0;
            jetzt = Neu(this, new Button { Text = "Jetzt senden", FlatStyle = FlatStyle.Flat }, 210, 552, 100, 38);
            aus = Neu(this, new Button { Text = "Ausschalten", FlatStyle = FlatStyle.Flat }, 316, 552, 96, 38);

            Wort(this, "Ort suchen", 426, 70, 78);
            ort = Feld(this, 506, 70, 200);
            hinweis = Neu(this, new Label { TextAlign = ContentAlignment.MiddleLeft }, 718, 70, 330, 25);
            treffer = Neu(this, new ListBox { Visible = false, IntegralHeight = false, BorderStyle = BorderStyle.FixedSingle }, 506, 96, 260, 160);
            karte = Neu(this, new Karte(stand.Karte, S), 426, 104, 622, 440);
            karte.Font = new Font("Segoe UI", 8.25f);
            Wort(this, "Breite", 426, 558, 46);
            breite = Feld(this, 474, 558, 90);
            Wort(this, "Länge", 576, 558, 46);
            laenge = Feld(this, 624, 558, 90);
            var fi = Neu(this, new LinkLabel { Text = "aprs.fi", TextAlign = ContentAlignment.MiddleLeft }, 800, 558, 56, 25);
            var map = Neu(this, new LinkLabel { Text = "APRS-Map DL9LA", TextAlign = ContentAlignment.MiddleLeft }, 862, 558, 126, 25, "Zeigt Deutschland und die Nachbarländer");
            var info = Neu(this, new LinkLabel { Text = "Über", TextAlign = ContentAlignment.MiddleLeft }, 1004, 558, 46, 25);
            fi.LinkClicked += (o, e) => Oeffnen("https://aprs.fi/" + (stand.Ruf == "" ? "" : "#!call=a%2F" + stand.Ruf));
            map.LinkClicked += (o, e) => Oeffnen("https://aprsmap.dl9la.de/" + (stand.Ruf == "" ? "" : "#" + stand.Ruf));
            info.LinkClicked += (o, e) => Ueber();

            protokoll = Neu(this, new ListBox { IntegralHeight = false, HorizontalScrollbar = true, Font = new Font("Consolas", 9f), SelectionMode = SelectionMode.None, BorderStyle = BorderStyle.FixedSingle }, 12, 600, 1036, 88);
            farben.Click += (o, e) => { stand.Aussehen = stand.Aussehen == "" ? "hell" : stand.Aussehen == "hell" ? "dunkel" : ""; Faerben(); Sichern(); };
            Faerben();

            MinimumSize = new Size(Math.Min(P(700), Size.Width), P(420));
            AutoScrollMinSize = new Size(P(1060), P(660));
            karte.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            protokoll.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            fi.Anchor = map.Anchor = info.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            treffer.BringToFront();
            var schirm = Screen.PrimaryScreen.WorkingArea;
            if (Width > schirm.Width || Height > schirm.Height) Size = new Size(Math.Min(Width, schirm.Width), Math.Min(Height, schirm.Height));

            foreach (var t in new[] { ruf, text, frequenz, ablageFeld, ton, frequenz2, ablage2, ton2, breite, laenge }) t.TextChanged += (o, e) => Geaendert();
            foreach (var c in new[] { symbol, art, art2 }) c.SelectedIndexChanged += (o, e) => Geaendert();
            server.TextChanged += (o, e) => Geaendert();
            minuten.ValueChanged += (o, e) => Geaendert();
            autostart.Click += (o, e) => AutostartSetzen();
            speichern.Click += (o, e) => Speichern(true);
            aus.Click += (o, e) => { stand.An = false; Sichern(); };
            jetzt.Click += (o, e) => sender.Jetzt();
            karte.Geklickt += (y, x) => { fuellt = true; breite.Text = y.ToString("0.00000", CultureInfo.InvariantCulture); laenge.Text = x.ToString("0.00000", CultureInfo.InvariantCulture); fuellt = false; Geaendert(); };
            ort.TextChanged += (o, e) => Suchen();
            ort.KeyDown += (o, e) =>
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Nehmen(); }
                else if (e.KeyCode == Keys.Escape) treffer.Visible = false;
                else if ((e.KeyCode == Keys.Down || e.KeyCode == Keys.Up) && treffer.Visible) { e.Handled = true; treffer.SelectedIndex = Math.Max(0, Math.Min(treffer.Items.Count - 1, treffer.SelectedIndex + (e.KeyCode == Keys.Down ? 1 : -1))); }
            };
            ort.Leave += (o, e) => { if (!treffer.Focused) treffer.Visible = false; };
            treffer.MouseClick += (o, e) => Nehmen();
        }

        // -- Farben wie in der großen Fassung
        Color Rand { get { return dunkel ? Color.FromArgb(44, 59, 78) : Color.FromArgb(207, 217, 227); } }
        Color Schrift { get { return dunkel ? Color.FromArgb(230, 237, 243) : Color.FromArgb(23, 33, 44); } }
        Color Blass { get { return dunkel ? Color.FromArgb(143, 161, 181) : Color.FromArgb(86, 103, 122); } }
        Color Warnung { get { return dunkel ? Color.FromArgb(255, 179, 92) : Color.FromArgb(180, 83, 9); } }

        void Faerben()
        {
            dunkel = stand.Aussehen == "dunkel";
            if (stand.Aussehen == "")
                try { dunkel = Convert.ToInt32(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) ?? 1) == 0; } catch (Exception) { }
            farben.Text = stand.Aussehen == "" ? "Automatisch" : stand.Aussehen == "hell" ? "Hell" : "Dunkel";
            BackColor = dunkel ? Color.FromArgb(18, 26, 36) : Color.FromArgb(233, 238, 243);
            ForeColor = Schrift;
            Faerben(this);
            karte.Dunkel = dunkel;
            Invalidate(true);
        }

        void Faerben(Control von)
        {
            Color kasten = dunkel ? Color.FromArgb(26, 36, 48) : Color.White, feld = dunkel ? Color.FromArgb(32, 45, 60) : Color.FromArgb(241, 245, 249);
            foreach (Control c in von.Controls)
            {
                var t = c.Tag as string;
                if (t == "fest") continue;
                if (t == "kasten") c.BackColor = kasten;
                if (t == "leise") c.ForeColor = Blass;
                if (t == "feld" || c is TextBox || c is ComboBox || c is ListBox || c is NumericUpDown) { c.BackColor = feld; c.ForeColor = Schrift; }
                var k = c as Button;
                if (k != null) { k.BackColor = feld; k.ForeColor = Schrift; k.FlatAppearance.BorderColor = Rand; }
                var l = c as LinkLabel;
                if (l != null) l.LinkColor = l.ActiveLinkColor = l.VisitedLinkColor = dunkel ? Color.FromArgb(78, 207, 192) : Color.FromArgb(11, 122, 109);
                if (!(c is NumericUpDown)) Faerben(c);
            }
        }

        void Suchen()
        {
            var l = Orte.Suche(ort.Text);
            treffer.Items.Clear();
            treffer.Items.AddRange(l.ToArray());
            treffer.Visible = l.Count > 0;
            if (l.Count == 0) return;
            treffer.SelectedIndex = 0;
            treffer.Height = treffer.ItemHeight * l.Count + P(6);
        }

        void Nehmen()
        {
            var o = treffer.SelectedItem as Orte.Ort;
            if (o == null) return;
            ort.Text = "";
            treffer.Visible = false;
            karte.Zeige(o.Breite, o.Laenge, 14);
            karte.Focus();
        }

        // -- Eingaben
        void Fuellen()
        {
            fuellt = true;
            ruf.Text = stand.Ruf; text.Text = stand.Text; frequenz.Text = stand.Frequenz; ablageFeld.Text = stand.Ablage; ton.Text = stand.Ton;
            frequenz2.Text = stand.Frequenz2; ablage2.Text = stand.Ablage2; ton2.Text = stand.Ton2; art2.SelectedItem = stand.Art2;
            breite.Text = stand.Breite; laenge.Text = stand.Laenge; server.Text = stand.Server; minuten.Value = stand.Minuten;
            symbol.SelectedItem = Symbole.Suche(stand.Symbol);
            art.SelectedItem = stand.Art;
            autostart.Checked = Programm.Autostart;
            fuellt = false;
            double b, l;
            if (Einstellungen.Zahl(stand.Breite, out b) && Einstellungen.Zahl(stand.Laenge, out l)) karte.Zeige(b, l, 15);
            Geaendert();
        }

        Einstellungen Lesen()
        {
            var e = stand.Kopie();
            e.Ruf = ruf.Text.Trim(); e.Text = text.Text.Trim(); e.Frequenz = frequenz.Text.Trim(); e.Ablage = ablageFeld.Text.Trim(); e.Ton = ton.Text.Trim();
            e.Breite = breite.Text.Trim(); e.Laenge = laenge.Text.Trim(); e.Server = server.Text.Trim(); e.Minuten = (int)minuten.Value;
            e.Symbol = ((Symbole)symbol.SelectedItem ?? Symbole.Liste[0]).Code;
            e.Art = art.SelectedItem as string ?? "";
            e.Frequenz2 = frequenz2.Text.Trim(); e.Ablage2 = ablage2.Text.Trim(); e.Ton2 = ton2.Text.Trim(); e.Art2 = art2.SelectedItem as string ?? "";
            return e;
        }

        static bool Gleich(Einstellungen a, Einstellungen b) { return a.Zeilen() == b.Zeilen(); }

        void Geaendert()
        {
            if (fuellt) return;
            var e = Lesen();
            double b, l;
            bool da = Einstellungen.Zahl(e.Breite, out b) & Einstellungen.Zahl(e.Laenge, out l) && Math.Abs(b) <= 90 && Math.Abs(l) <= 180;
            karte.Symbol = Symbole.Suche(e.Symbol);
            karte.Standort(da ? b : (double?)null, da ? l : (double?)null);
            karte.Invalidate();
            hinweis.Text = da ? "Der Standort ist öffentlich sichtbar." : "Klick deinen Standort auf der Karte an.";
            hinweis.ForeColor = da ? Blass : Warnung;
            try { int f = e.Frei(); frei.Text = f >= 0 ? "noch " + f + " Zeichen frei" : -f + " Zeichen zu lang"; } catch (Fehler) { }
            bool gleich = Gleich(e, stand);
            try
            {
                e.Pruefen();
                vorschau.Text = "So steht es auf der Karte:\n" + e.Ruf + ": " + e.Kommentar();
                vorschau.ForeColor = Schrift;
            }
            catch (Fehler x) { vorschau.Text = x.Message; vorschau.ForeColor = Warnung; }
            speichern.Text = stand.An ? gleich ? "Alles gespeichert" : "Änderungen speichern" : "Speichern und einschalten";
            speichern.Enabled = !stand.An || !gleich;
            speichern.BackColor = speichern.Enabled ? Color.FromArgb(23, 125, 125) : Rand;
            aus.Enabled = stand.An;
        }

        bool Speichern(bool einschalten)
        {
            var e = Lesen();
            try { e.Pruefen(); }
            catch (Fehler x) { MessageBox.Show(this, x.Message, "APRS-Bake", MessageBoxButtons.OK, MessageBoxIcon.Information); return false; }
            stand.Uebernehmen(e);
            if (einschalten) stand.An = true;
            fuellt = true; ruf.Text = e.Ruf; server.Text = e.Server; text.Text = e.Text; fuellt = false;
            return Sichern();
        }

        bool Sichern()
        {
            sender.Neu(stand);
            Geaendert();
            try { stand.Speichern(); return true; }
            catch (Exception x) when (x is IOException || x is UnauthorizedAccessException)
            {
                MessageBox.Show(this, "Die Einstellungen konnten nicht gespeichert werden:\n" + x.Message, "APRS-Bake", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }

        void AutostartSetzen()
        {
            try { Programm.Autostart = autostart.Checked; }
            catch (Exception x) when (x is UnauthorizedAccessException || x is System.Security.SecurityException || x is IOException)
            {
                autostart.Checked = !autostart.Checked;
                MessageBox.Show(this, "Windows lässt den Autostart nicht ändern:\n" + x.Message, "APRS-Bake", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // -- Anzeige
        static Color Farbe(Lage l) { return l == Lage.Laeuft ? Gruen : l == Lage.Stoerung ? Rot : l == Lage.Verbinde ? Gelb : Grau; }

        void Takt()
        {
            if (Programm.Abholen("beenden")) { Schluss(false); return; }
            if (Programm.Abholen("zeigen")) Zeigen();
            var l = sender.Lage;
            string t = sender.Meldung;
            if (l == Lage.Laeuft)
            {
                var g = sender.Gesendet;
                var n = sender.Naechste;
                if (g != DateTime.MinValue) t += ". Zuletzt gesendet um " + g.ToLocalTime().ToString("HH:mm") + ", nächste Bake um " + n.ToLocalTime().ToString("HH:mm") + ".";
            }
            if (lage.Text != t) { lage.Text = t; punkt.Invalidate(); }
            jetzt.Enabled = l == Lage.Laeuft;
            if (ablage.Icon != bilder[(int)l]) ablage.Icon = bilder[(int)l];
            string k = "APRS-Bake: " + (l == Lage.Laeuft ? "sendet als " + stand.Ruf : l == Lage.Aus ? "ausgeschaltet" : l == Lage.Verbinde ? "verbindet" : "keine Verbindung");
            if (ablage.Text != k) ablage.Text = k;
            if (!Visible) return;
            karte.Takt();
            if (zeilen == sender.Stand) return;
            zeilen = sender.Stand;
            var p = sender.Protokoll();
            Array.Reverse(p);                               // Neues oben
            protokoll.BeginUpdate(); protokoll.Items.Clear(); protokoll.Items.AddRange(p); protokoll.EndUpdate();
        }

        // -- Schließen: läuft unten rechts weiter
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing && !beenden)
            {
                e.Cancel = true;
                if (!Fragen()) return;
                Hide();
                if (!gesagt) ablage.ShowBalloonTip(5000, "APRS-Bake läuft weiter", "Du findest das Programm unten rechts bei der Uhr. Mit der rechten Maustaste kannst du es beenden.", ToolTipIcon.Info);
                gesagt = true;
                return;
            }
            sender.Ende();
            ablage.Visible = false;
            base.OnFormClosing(e);
        }

        /// <summary>Ungespeichertes nicht still verlieren. false = im Fenster bleiben</summary>
        bool Fragen()
        {
            if (Gleich(Lesen(), stand)) return true;
            var a = MessageBox.Show(this, "Möchtest du deine Änderungen speichern?", "APRS-Bake", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (a == DialogResult.Yes) return Speichern(false);
            if (a == DialogResult.No) { Fuellen(); return true; }
            return false;
        }

        void Schluss(bool fragen)
        {
            if (fragen && Visible && !Fragen()) return;
            beenden = true;
            takt.Stop();
            sender.Ende();
            ablage.Visible = false;
            Application.ExitThread();                       // das Programm läuft auch ohne Fenster
        }

        void Oeffnen(string url) { try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch (System.ComponentModel.Win32Exception) { } }

        void Ueber()
        {
            MessageBox.Show(this, "APRS-Bake " + Programm.Version + " by DL9LA, Fassung für ältere Windows-Versionen\n\nSendet deine Position über das Internet ins APRS-Netz (APRS-IS), solange der PC läuft. Nur für Funkamateure mit eigenem Rufzeichen.\n\n"
                + "Karte: © OpenStreetMap-Mitwirkende, ODbL, openstreetmap.org/copyright\nOrtsnamen: GeoNames, CC BY 4.0, geonames.org, teils eingedeutscht\n\n"
                + "Entfernen: Haken beim Autostart wegnehmen, das Programm unten rechts beenden und diese Ordner löschen:\n" + Einstellungen.Ordner + "\n" + Path.GetDirectoryName(Application.ExecutablePath) + "\nDazu die Verknüpfung auf dem Schreibtisch und im Startmenü.",
                "Über APRS-Bake", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
