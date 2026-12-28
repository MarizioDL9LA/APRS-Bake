using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;

namespace AprsBake
{
    public partial class Fenster : Window
    {
        readonly Einstellungen stand;                       // was gespeichert ist
        readonly Sender sender;
        readonly Action schluss;
        readonly TrayIcon uhr = new TrayIcon();
        readonly WindowIcon[] bilder;
        readonly NativeMenuItem menueJetzt;
        bool fuellt, beenden, protokollOffen;
        int zeilen = -1;
        TaskCompletionSource<int> antwort;

        public Fenster() : this(() => { }) { }

        public Fenster(Action schluss)
        {
            this.schluss = schluss;
            InitializeComponent();
            Title = "APRS-Bake " + Programm.Version + " by DL9LA";
            Von.Text = "by DL9LA, Version " + Programm.Version;
            stand = Einstellungen.Laden();
            sender = new Sender(stand);
            Farben(stand.Aussehen);
            KarteBild.Links = 418;
            KarteBild.Quelle(stand.Karte);
            Symbol.ItemsSource = Symbole.Liste;
            Art.ItemsSource = Art2.ItemsSource = Einstellungen.Arten;
            Server.ItemsSource = Einstellungen.ServerListe;
            Verdrahten();
            Fuellen();

            bilder = new[] { Color.FromRgb(110, 122, 135), Color.FromRgb(214, 140, 20), Color.FromRgb(22, 150, 80), Color.FromRgb(205, 55, 45) }.Select(UhrBild).ToArray();
            var m = new NativeMenu();
            var oeffnen = new NativeMenuItem("Öffnen");
            oeffnen.Click += (o, e) => Zeigen();
            menueJetzt = new NativeMenuItem("Jetzt senden");
            menueJetzt.Click += (o, e) => sender.Jetzt();
            var ende = new NativeMenuItem("Beenden");
            ende.Click += async (o, e) => { if (!IsVisible || await Fragen()) Schluss(); };
            m.Add(oeffnen); m.Add(menueJetzt); m.Add(new NativeMenuItemSeparator()); m.Add(ende);
            uhr.Menu = m;
            uhr.Clicked += (o, e) => Zeigen();
            uhr.Icon = bilder[0];
            TrayIcon.SetIcons(Application.Current, new TrayIcons { uhr });
            uhr.IsVisible = true;

            new DispatcherTimer(TimeSpan.FromMilliseconds(400), DispatcherPriority.Background, (o, e) => Takt()).Start();
            Takt();
        }

        public void Zeigen()
        {
            Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
        }

        static WindowIcon UhrBild(Color c)
        {
            var b = new RenderTargetBitmap(new PixelSize(32, 32));
            using (var g = b.CreateDrawingContext())
            {
                var s = new Pen(Brushes.White, 2.4, null, PenLineCap.Round);
                g.DrawEllipse(new SolidColorBrush(c), null, new Point(16, 16), 15.5, 15.5);
                g.DrawGeometry(null, s, Geometry.Parse("M16,13 L10.5,26 M16,13 L21.5,26 M12.6,21.5 H19.4 M21,5.5 A7,7 0 0 1 21,16 M11,5.5 A7,7 0 0 0 11,16"));
                g.DrawEllipse(Brushes.White, null, new Point(16, 11), 2.8, 2.8);
            }
            var m = new MemoryStream();
            b.Save(m, new PngBitmapEncoderOptions());
            m.Position = 0;
            return new WindowIcon(m);
        }

        void Verdrahten()
        {
            foreach (var t in new[] { Ruf, Inhalt, Frequenz, Ablage, Ton, Frequenz2, Ablage2, Ton2, Breite, Laenge }) t.TextChanged += (o, e) => Geaendert();
            foreach (var c in new[] { Symbol, Art, Art2 }) c.SelectionChanged += (o, e) => Geaendert();
            Server.PropertyChanged += (o, e) => { if (e.Property == ComboBox.TextProperty) Geaendert(); };
            Minuten.ValueChanged += (o, e) => Geaendert();
            Autostart.IsCheckedChanged += async (o, e) => { if (!fuellt) await AutostartSetzen(); };
            Speichern.Click += async (o, e) => await Sichern(true);
            Aus.Click += async (o, e) => { stand.An = false; await Schreiben(); };
            Jetzt.Click += (o, e) => sender.Jetzt();
            Fi.Click += (o, e) => Oeffnen("https://aprs.fi/" + (stand.Ruf == "" ? "" : "#!call=a%2F" + stand.Ruf));
            Map.Click += (o, e) => Oeffnen("https://aprsmap.dl9la.de/" + (stand.Ruf == "" ? "" : "#" + stand.Ruf));
            Osm.Click += (o, e) => Oeffnen("https://www.openstreetmap.org/copyright");
            Ueber.Click += async (o, e) => await UeberZeigen();
            ProtokollKnopf.Click += async (o, e) => await ProtokollZeigen();
            Mehr.Click += (o, e) => KarteBild.Zoomen(1);
            Weniger.Click += (o, e) => KarteBild.Zoomen(-1);
            Farbknopf.Click += async (o, e) =>
            {
                stand.Aussehen = stand.Aussehen == "" ? "hell" : stand.Aussehen == "hell" ? "dunkel" : "";
                Farben(stand.Aussehen);
                await Schreiben();
            };
            KarteBild.Geklickt += (y, x) =>
            {
                fuellt = true;
                Breite.Text = y.ToString("0.00000", CultureInfo.InvariantCulture); Laenge.Text = x.ToString("0.00000", CultureInfo.InvariantCulture);
                fuellt = false;
                Geaendert();
            };
            Ort.TextChanged += (o, e) => Suchen();
            Ort.AddHandler(KeyDownEvent, (o, e) =>
            {
                if (e.Key == Key.Enter) { e.Handled = true; Nehmen(); }
                else if (e.Key == Key.Escape) TrefferKasten.IsVisible = false;
                else if ((e.Key == Key.Down || e.Key == Key.Up) && TrefferKasten.IsVisible) { e.Handled = true; Treffer.SelectedIndex = Math.Clamp(Treffer.SelectedIndex + (e.Key == Key.Down ? 1 : -1), 0, Treffer.ItemCount - 1); }
            }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
            Treffer.Tapped += (o, e) => Nehmen();
        }

        void Suchen()
        {
            var l = Orte.Suche(Ort.Text ?? "");
            Treffer.ItemsSource = l;
            TrefferKasten.IsVisible = l.Count > 0;
            Treffer.SelectedIndex = l.Count > 0 ? 0 : -1;
        }

        void Nehmen()
        {
            var o = Treffer.SelectedItem as Orte.Ort;
            if (o == null) return;
            Ort.Text = "";
            KarteBild.Zeige(o.Breite, o.Laenge, 14);
            KarteBild.Focus();
        }

        // -- Farben: wie das System, hell oder dunkel
        void Farben(string a)
        {
            Application.Current.RequestedThemeVariant = a == "hell" ? ThemeVariant.Light : a == "dunkel" ? ThemeVariant.Dark : ThemeVariant.Default;
            Farbzeichen.Data = Geometry.Parse(a == "hell" ? "M12,8 A4,4 0 1 1 11.99,8 Z M12,2 V4 M12,20 V22 M2,12 H4 M20,12 H22 M4.9,4.9 L6.3,6.3 M17.7,17.7 L19.1,19.1 M4.9,19.1 L6.3,17.7 M17.7,6.3 L19.1,4.9"
                : a == "dunkel" ? "M20,14.5 A8.5,8.5 0 1 1 9.5,4 A7,7 0 0 0 20,14.5 Z" : "M3,4 H21 V16 H3 Z M8,20 H16 M12,16 V20");
            ToolTip.SetTip(Farbknopf, "Farben: " + (a == "" ? "wie Windows" : a).Replace("Windows", OperatingSystem.IsWindows() ? "Windows" : "das System"));
            KarteBild.InvalidateVisual();
        }

        // -- Eingaben
        void Fuellen()
        {
            fuellt = true;
            Ruf.Text = stand.Ruf; Inhalt.Text = stand.Text;
            Frequenz.Text = stand.Frequenz; Ablage.Text = stand.Ablage; Ton.Text = stand.Ton; Art.SelectedItem = stand.Art;
            Frequenz2.Text = stand.Frequenz2; Ablage2.Text = stand.Ablage2; Ton2.Text = stand.Ton2; Art2.SelectedItem = stand.Art2;
            Breite.Text = stand.Breite; Laenge.Text = stand.Laenge; Server.Text = stand.Server; Minuten.Value = stand.Minuten;
            Symbol.SelectedItem = Symbole.Suche(stand.Symbol);
            Autostart.IsChecked = Programm.Autostart;
            fuellt = false;
            double b, l;
            if (Einstellungen.Zahl(stand.Breite, out b) && Einstellungen.Zahl(stand.Laenge, out l)) KarteBild.Zeige(b, l, 14);
            Geaendert();
        }

        static string T(string s) { return (s ?? "").Trim(); }

        Einstellungen Lesen()
        {
            var e = stand.Kopie();
            e.Ruf = T(Ruf.Text); e.Text = T(Inhalt.Text);
            e.Frequenz = T(Frequenz.Text); e.Ablage = T(Ablage.Text); e.Ton = T(Ton.Text); e.Art = Art.SelectedItem as string ?? "";
            e.Frequenz2 = T(Frequenz2.Text); e.Ablage2 = T(Ablage2.Text); e.Ton2 = T(Ton2.Text); e.Art2 = Art2.SelectedItem as string ?? "";
            e.Breite = T(Breite.Text); e.Laenge = T(Laenge.Text); e.Server = T(Server.Text); e.Minuten = (int)(Minuten.Value ?? stand.Minuten);
            e.Symbol = (Symbol.SelectedItem as Symbole ?? Symbole.Liste[0]).Code;
            return e;
        }

        static bool Gleich(Einstellungen a, Einstellungen b) { return a.Zeilen() == b.Zeilen(); }

        void Geaendert()
        {
            if (fuellt) return;
            var e = Lesen();
            double b, l;
            bool da = Einstellungen.Zahl(e.Breite, out b) & Einstellungen.Zahl(e.Laenge, out l) && Math.Abs(b) <= 90 && Math.Abs(l) <= 180;
            KarteBild.Symbol = Symbole.Suche(e.Symbol);
            KarteBild.Standort(da ? b : null, da ? l : null);
            Hinweis.Text = da ? "Für alle sichtbar. Ein Klick auf die Karte setzt ihn neu." : "Such deinen Ort und klick deinen Standort auf der Karte an.";
            bool gleich = Gleich(e, stand);
            try { int f = e.Frei(); Frei.Text = f >= 0 ? "noch " + f + " Zeichen frei" : -f + " Zeichen zu lang"; } catch (Fehler) { }
            try
            {
                e.Pruefen();
                VorschauKopf.Text = "So steht es auf der Karte";
                Vorschau.Text = e.Kommentar() == "" ? e.Ruf : e.Ruf + ": " + e.Kommentar();
                Farbe(Vorschau, "Schrift");
            }
            catch (Fehler x) { VorschauKopf.Text = "Es fehlt noch etwas"; Vorschau.Text = x.Message; Farbe(Vorschau, "Mittel"); }
            Speichern.Content = stand.An ? gleich ? "Alles gespeichert" : "Änderungen speichern" : "Speichern und einschalten";
            Speichern.IsEnabled = !stand.An || !gleich;
            Aus.IsEnabled = stand.An;
        }

        static void Farbe(TextBlock t, string name) { t[!TextBlock.ForegroundProperty] = new Avalonia.Markup.Xaml.MarkupExtensions.DynamicResourceExtension(name); }

        async Task<bool> Sichern(bool einschalten)
        {
            var e = Lesen();
            try { e.Pruefen(); }
            catch (Fehler x) { await Frage("Moment noch", x.Message, "OK"); return false; }
            stand.Uebernehmen(e);
            if (einschalten) stand.An = true;
            fuellt = true; Ruf.Text = e.Ruf; Server.Text = e.Server; Inhalt.Text = e.Text; fuellt = false;
            return await Schreiben();
        }

        async Task<bool> Schreiben()
        {
            sender.Neu(stand);
            Geaendert();
            string grund;
            try { stand.Speichern(); return true; }
            catch (Exception x) when (x is IOException || x is UnauthorizedAccessException) { grund = x.Message; }
            await Frage("Speichern klappt nicht", grund, "OK");
            return false;
        }

        async Task AutostartSetzen()
        {
            string grund;
            try { Programm.Autostart = Autostart.IsChecked == true; return; }
            catch (Exception x) when (x is UnauthorizedAccessException || x is System.Security.SecurityException || x is IOException) { grund = x.Message; }
            fuellt = true; Autostart.IsChecked = Programm.Autostart; fuellt = false;
            await Frage("Der Autostart lässt sich nicht ändern", grund, "OK");
        }

        // -- Anzeige
        void Takt()
        {
            if (beenden) return;
            if (Programm.Abholen("beenden")) { Schluss(); return; }
            if (Programm.Abholen("zeigen")) Zeigen();
            var l = sender.Lage;
            string t = l == Lage.Laeuft && sender.Gesendet != DateTime.MinValue ? "Gesendet " + Zeit(sender.Gesendet) + ", nächste " + Zeit(sender.Naechste) : sender.Meldung;
            if (LageText.Text != t)
            {
                LageText.Text = t;
                ToolTip.SetTip(LageText, sender.Meldung);
                string f = l == Lage.Laeuft ? "Gut" : l == Lage.Stoerung ? "Schlecht" : l == Lage.Verbinde ? "Mittel" : "Leise";
                Farbe(LageText, f);
                Punkt[!Avalonia.Controls.Shapes.Shape.FillProperty] = new Avalonia.Markup.Xaml.MarkupExtensions.DynamicResourceExtension(f);
            }
            Jetzt.IsEnabled = menueJetzt.IsEnabled = l == Lage.Laeuft;
            if (uhr.Icon != bilder[(int)l]) uhr.Icon = bilder[(int)l];
            string k = "APRS-Bake: " + (l == Lage.Laeuft ? "sendet als " + stand.Ruf : l == Lage.Aus ? "ausgeschaltet" : l == Lage.Verbinde ? "verbindet" : "keine Verbindung");
            if (uhr.ToolTipText != k) uhr.ToolTipText = k;
            if (!IsVisible) return;
            KarteBild.Takt();
            KeineKarte.IsVisible = KarteBild.Gestoert;
            if (protokollOffen && zeilen != sender.Stand) ProtokollText();
        }

        static string Zeit(DateTime t) { return t.ToLocalTime().ToString("HH:mm"); }

        // -- Fragen und Hinweise im Fenster
        Task<int> Frage(string titel, string text, params string[] knoepfe)
        {
            antwort?.TrySetResult(-1);
            var a = antwort = new TaskCompletionSource<int>();
            DialogTitel.Text = titel; DialogText.Text = text;
            DialogKnoepfe.Children.Clear();
            for (int i = 0; i < knoepfe.Length; i++)
            {
                int n = i;
                var k = new Button { Content = knoepfe[i], IsDefault = i == 0, IsCancel = i == knoepfe.Length - 1 && i > 0 };
                if (i == 0) k.Classes.Add("haupt");
                k.Click += (o, e) => { Decke.IsVisible = false; a.TrySetResult(n); };
                DialogKnoepfe.Children.Add(k);
            }
            Dialog.MaxWidth = 520;
            DialogText.FontFamily = FontFamily.Default; DialogText.FontSize = 14;
            Decke.IsVisible = true;
            Dispatcher.UIThread.Post(() => DialogKnoepfe.Children[0].Focus());
            return a.Task;
        }

        void ProtokollText()
        {
            zeilen = sender.Stand;
            var p = sender.Protokoll();
            DialogText.Text = p.Length == 0 ? "Noch nichts gesendet." : string.Join("\n", p.Reverse());       // Neues oben
        }

        async Task ProtokollZeigen()
        {
            var t = Frage("Protokoll", "", "Schließen");
            Dialog.MaxWidth = 900; DialogText.FontSize = 13;
            ProtokollText();
            protokollOffen = true;
            await t;
            protokollOffen = false;
        }

        Task UeberZeigen()
        {
            return Frage("APRS-Bake " + Programm.Version + " by DL9LA",
                "Sendet deine Position über das Internet ins APRS-Netz (APRS-IS), solange der PC läuft. Nur für Funkamateure mit eigenem Rufzeichen.\n\n"
                + "Karte: © OpenStreetMap-Mitwirkende (ODbL)\nOrtsnamen: GeoNames (CC BY 4.0), teils eingedeutscht\nOberfläche: Avalonia (MIT), Schrift Inter (OFL)\n\n"
                + "Entfernen: Autostart ausschalten, das Programm beenden und diese Ordner löschen:\n" + Einstellungen.Ordner + "\n" + Programm.Ordner, "Schließen");
        }

        // -- Schließen: läuft bei der Uhr weiter
        protected override async void OnClosing(WindowClosingEventArgs e)
        {
            base.OnClosing(e);
            if (beenden || e.CloseReason == WindowCloseReason.OSShutdown || e.CloseReason == WindowCloseReason.ApplicationShutdown) return;
            e.Cancel = true;
            if (!await Fragen()) return;
            if (!stand.Gesagt)
            {
                await Frage("Die Bake läuft weiter", OperatingSystem.IsMacOS() ? "Das Fenster geht zu, das Programm bleibt oben in der Menüleiste. Dort öffnest du es wieder oder beendest es."
                    : OperatingSystem.IsWindows() ? "Das Fenster geht zu, das Programm bleibt unten rechts bei der Uhr. Dort öffnest du es wieder, und mit der rechten Maustaste kannst du es beenden."
                    : "Das Fenster geht zu, das Programm bleibt bei der Uhr. Siehst du dort kein Symbol, öffne APRS-Bake einfach noch einmal, dann kommt das Fenster wieder.", "Alles klar");
                stand.Gesagt = true;
                await Schreiben();
            }
            Hide();
        }

        /// <summary>Ungespeichertes nicht still verlieren. false = im Fenster bleiben</summary>
        async Task<bool> Fragen()
        {
            if (Gleich(Lesen(), stand)) return true;
            int a = await Frage("Änderungen speichern?", "Du hast etwas geändert und noch nicht gespeichert.", "Speichern", "Verwerfen", "Zurück");
            if (a == 0) return await Sichern(false);
            if (a == 1) { Fuellen(); return true; }
            return false;
        }

        void Schluss()
        {
            beenden = true;
            sender.Ende();
            uhr.IsVisible = false;
            schluss();
        }

        static void Oeffnen(string url) { try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch (System.ComponentModel.Win32Exception) { } }
    }
}
