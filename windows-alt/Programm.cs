using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace AprsBake
{
    static class Programm
    {
        public const string Version = "2.1";
        static readonly string Ordner = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "APRS-Bake");
        static readonly string Ziel = Path.Combine(Ordner, "APRS-Bake.exe");
        static readonly string Hier = Assembly.GetExecutingAssembly().Location;
        static FileStream sperre;

        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            bool still = Array.IndexOf(args, "--still") >= 0;
            try
            {
                Directory.CreateDirectory(Ordner);
                if (!Gleich(Hier, Ziel) && Einrichten()) return;
                if (!Sperren(still ? 0 : 1500)) { if (!still) Rufe("zeigen"); return; }     // läuft schon
                Abholen("zeigen"); Abholen("beenden");
                File.WriteAllText(Path.Combine(Ordner, "fassung"), Version);
                using (new Fenster(still)) Application.Run();
            }
            catch (Exception x) when (x is IOException || x is UnauthorizedAccessException)
            {
                MessageBox.Show("Das Programm kann nicht in seinen Ordner schreiben:\n" + x.Message, "APRS-Bake", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        static bool Gleich(string a, string b) { return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); }

        /// <summary>Legt das Programm in einen festen Ordner, damit Autostart und Verknüpfung auch dann noch stimmen, wenn der Download gelöscht wird.
        /// Eine neuere Fassung ersetzt so auch die alte. false = ging nicht, dann läuft es von hier aus</summary>
        static bool Einrichten()
        {
            try
            {
                if (!Sperren(0)) { Rufe("beenden"); if (!Sperren(15000)) return false; }
                Abholen("beenden");
                File.WriteAllBytes(Ziel, File.ReadAllBytes(Hier));
                Freigeben();
                Verknuepfung(Environment.SpecialFolder.Programs);
                Verknuepfung(Environment.SpecialFolder.DesktopDirectory);
                Process.Start(new ProcessStartInfo(Ziel) { UseShellExecute = false, WorkingDirectory = Ordner });
                return true;
            }
            catch (Exception x) when (x is IOException || x is UnauthorizedAccessException || x is System.ComponentModel.Win32Exception) { Freigeben(); return false; }
        }

        static void Verknuepfung(Environment.SpecialFolder wo)
        {
            try
            {
                object sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                object l = sh.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { Path.Combine(Environment.GetFolderPath(wo), "APRS-Bake.lnk") });
                foreach (var w in new[] { new[] { "TargetPath", Ziel }, new[] { "WorkingDirectory", Ordner }, new[] { "Description", "APRS-Bake" } })
                    l.GetType().InvokeMember(w[0], BindingFlags.SetProperty, null, l, new object[] { w[1] });
                l.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, l, null);
            }
            catch (Exception) { }                           // ohne Verknüpfung geht es auch
        }

        // -- nur einmal gleichzeitig: eine offene Datei als Sperre, Zurufe an das laufende Programm als kleine Dateien
        static bool Sperren(int warten)
        {
            for (var bis = DateTime.UtcNow.AddMilliseconds(warten); ; Thread.Sleep(200))
            {
                try { sperre = new FileStream(Path.Combine(Ordner, "laeuft"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); sperre.Lock(0, 1); return true; }
                catch (IOException) { Freigeben(); if (DateTime.UtcNow >= bis) return false; }
            }
        }
        static void Freigeben() { if (sperre != null) sperre.Dispose(); sperre = null; }
        static void Rufe(string was) { File.WriteAllText(Path.Combine(Ordner, was), ""); }
        public static bool Abholen(string was)
        {
            string p = Path.Combine(Ordner, was);
            if (!File.Exists(p)) return false;
            try { File.Delete(p); return true; } catch (IOException) { return false; }
        }

        // -- mit Windows starten
        const string Schluessel = @"Software\Microsoft\Windows\CurrentVersion\";
        public static bool Autostart
        {
            get
            {
                using (var k = Registry.CurrentUser.OpenSubKey(Schluessel + "Run"))
                    if (k == null || k.GetValue("APRS-Bake") == null) return false;
                using (var k = Registry.CurrentUser.OpenSubKey(Schluessel + @"Explorer\StartupApproved\Run"))
                {
                    var b = k == null ? null : k.GetValue("APRS-Bake") as byte[];      // ungerade = im Task-Manager ausgeschaltet
                    return b == null || b.Length == 0 || b[0] % 2 == 0;
                }
            }
            set
            {
                using (var k = Registry.CurrentUser.CreateSubKey(Schluessel + "Run"))
                    if (value) k.SetValue("APRS-Bake", "\"" + Hier + "\" --still"); else k.DeleteValue("APRS-Bake", false);
                using (var k = Registry.CurrentUser.OpenSubKey(Schluessel + @"Explorer\StartupApproved\Run", true))
                    if (k != null) k.DeleteValue("APRS-Bake", false);
            }
        }
    }
}
