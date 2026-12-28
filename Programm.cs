using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Microsoft.Win32;

namespace AprsBake
{
    static class Programm
    {
        public const string Version = "2.1";
        /// <summary>Ändert sich mit jeder Änderung am Quelltext, so ersetzt eine neue Datei die laufende auch bei gleicher Versionsnummer</summary>
        static readonly string Stand = Version + " " + typeof(Programm).Assembly.ManifestModule.ModuleVersionId;
        public static readonly string Ordner = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create), "APRS-Bake");
        static readonly string Hier = Environment.ProcessPath;
        static readonly string Ziel = Path.Combine(Ordner, OperatingSystem.IsWindows() ? "APRS-Bake.exe" : "APRS-Bake");
        static FileStream sperre;
        public static bool Still;

        [STAThread]
        static int Main(string[] args)
        {
            Still = Array.IndexOf(args, "--still") >= 0;
            Directory.CreateDirectory(Ordner);
            if (!Paket && !Gleich(Hier, Ziel) && Path.GetFileNameWithoutExtension(Hier) != "dotnet" && Einrichten()) return 0;
            if (!Sperren(Still ? 0 : 1500))                 // läuft schon
            {
                if (Still) return 0;
                if (!Paket || LaufendeFassung() == Stand) { Rufe("zeigen"); return 0; }
                Rufe("beenden");                            // eine andere Fassung läuft noch: ablösen
                if (!Sperren(15000)) return 0;
            }
            File.WriteAllText(Path.Combine(Ordner, "fassung"), Stand);
            Abholen("zeigen"); Abholen("beenden");
            return AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().StartWithClassicDesktopLifetime(args, ShutdownMode.OnExplicitShutdown);
        }

        /// <summary>Als macOS-Programm oder aus einem Linux-Paket: bleibt, wo es ist, und kopiert sich nirgendwohin</summary>
        static bool Paket { get { return OperatingSystem.IsMacOS() || OperatingSystem.IsLinux() && (Hier.StartsWith("/usr/") || Hier.StartsWith("/opt/")); } }

        static string LaufendeFassung()
        {
            try { return File.ReadAllText(Path.Combine(Ordner, "fassung")); } catch (IOException) { return ""; }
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
                for (int i = 0; ; i++)
                {
                    try { File.WriteAllBytes(Ziel, File.ReadAllBytes(Hier)); break; }
                    catch (Exception x) when (i < 20 && (x is IOException || x is UnauthorizedAccessException)) { Thread.Sleep(250); }    // die alte Fassung beendet sich gerade noch
                }
                if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(Ziel, (UnixFileMode)0x1ED);      // rwxr-xr-x
                Freigeben();
                if (OperatingSystem.IsWindows())
                {
                    Verknuepfung(Environment.SpecialFolder.Programs);
                    Verknuepfung(Environment.SpecialFolder.DesktopDirectory);
                }
                else
                {
                    string daten = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), bild = Path.Combine(daten, "icons", "hicolor", "256x256", "apps");
                    Directory.CreateDirectory(bild);
                    using (var von = Assembly.GetExecutingAssembly().GetManifestResourceStream("bake.png"))
                    using (var nach = File.Create(Path.Combine(bild, "aprs-bake.png"))) von.CopyTo(nach);
                    StarterDatei(Path.Combine(daten, "applications"), Ziel, "");
                }
                Process.Start(new ProcessStartInfo(Ziel) { UseShellExecute = false, WorkingDirectory = Ordner });
                return true;
            }
            catch (Exception x) when (x is IOException || x is UnauthorizedAccessException || x is System.ComponentModel.Win32Exception) { Freigeben(); return false; }
        }

        static void Verknuepfung(Environment.SpecialFolder wo)
        {
            if (!OperatingSystem.IsWindows()) return;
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

        static void StarterDatei(string ordner, string programm, string zusatz)
        {
            Directory.CreateDirectory(ordner);
            File.WriteAllText(Path.Combine(ordner, "aprs-bake.desktop"), "[Desktop Entry]\nType=Application\nName=APRS-Bake\nComment=Sendet eine APRS-Bake, solange der PC läuft\nExec=\"" + programm + "\"" + zusatz + "\nIcon=aprs-bake\nCategories=Network;HamRadio;\n");
        }

        // -- nur einmal gleichzeitig: eine offene Datei als Sperre, Zurufe an das laufende Programm als kleine Dateien
        static bool Sperren(int warten)
        {
            for (var bis = DateTime.UtcNow.AddMilliseconds(warten); ; Thread.Sleep(200))
            {
                try { sperre = new FileStream(Path.Combine(Ordner, "laeuft"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); return true; }
                catch (IOException) { if (DateTime.UtcNow >= bis) return false; }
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

        // -- mit dem System starten
        const string Schluessel = @"Software\Microsoft\Windows\CurrentVersion\";
        static readonly string LinuxStart = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "autostart");
        static readonly string MacStart = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "LaunchAgents", "aprs-bake.plist");

        public static bool Autostart
        {
            get
            {
                if (OperatingSystem.IsMacOS()) return File.Exists(MacStart);
                if (!OperatingSystem.IsWindows()) return File.Exists(Path.Combine(LinuxStart, "aprs-bake.desktop"));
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
                if (OperatingSystem.IsMacOS())
                {
                    if (!value) { File.Delete(MacStart); return; }
                    if (Hier.Contains("/AppTranslocation/") || Hier.Contains("/Downloads/")) throw new IOException("Zieh APRS-Bake zuerst in den Ordner „Programme“ und öffne es von dort. Sonst findet der Mac es beim nächsten Start nicht mehr.");
                    Directory.CreateDirectory(Path.GetDirectoryName(MacStart));
                    File.WriteAllText(MacStart, "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">\n<plist version=\"1.0\"><dict><key>Label</key><string>aprs-bake</string><key>ProgramArguments</key><array><string>"
                        + System.Security.SecurityElement.Escape(Hier) + "</string><string>--still</string></array><key>RunAtLoad</key><true/></dict></plist>\n");
                    return;
                }
                if (!OperatingSystem.IsWindows())
                {
                    if (value) StarterDatei(LinuxStart, Hier, " --still"); else File.Delete(Path.Combine(LinuxStart, "aprs-bake.desktop"));
                    return;
                }
                using (var k = Registry.CurrentUser.CreateSubKey(Schluessel + "Run"))
                    if (value) k.SetValue("APRS-Bake", "\"" + Hier + "\" --still"); else k.DeleteValue("APRS-Bake", false);
                using (var k = Registry.CurrentUser.OpenSubKey(Schluessel + @"Explorer\StartupApproved\Run", true))
                    if (k != null) k.DeleteValue("APRS-Bake", false);
            }
        }
    }
}
