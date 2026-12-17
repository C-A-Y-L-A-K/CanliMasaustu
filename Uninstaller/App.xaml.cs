using System;
using System.IO;
using System.Windows;

namespace LiveDesktop.Uninstaller
{
    public partial class App : Application
    {
        Uninstaller _u;

        protected override void OnExit(ExitEventArgs e)
        {
            if (_u != null) _u.DeleteSelfOnExit(); // Uninstall.exe is deleted after the window closes
            base.OnExit(e);
        }

        /// <summary>
        /// Normally runs with a window. For testing, the paths can be changed with --data, --temp, --program,
        /// --desktop, --start-menu, --reg-suffix; --silent uninstalls without a window and writes the result to the --report file.
        /// </summary>
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            var u = _u = new Uninstaller();
            bool silent = false, auto = false; string report = null;
            for (int i = 0; i < e.Args.Length; i++)
            {
                string a = e.Args[i], v = i + 1 < e.Args.Length ? e.Args[i + 1] : null;
                switch (a)
                {
                    case "--data": u.DataFolder = v; i++; break;
                    case "--temp": u.TempFolder = v; i++; break;
                    case "--program": u.ProgramFolder = v.TrimEnd('\\'); i++; break;
                    case "--desktop": u.Desktop = v; i++; break;
                    case "--start-menu": u.StartMenu = v; i++; break;
                    case "--reg-suffix": u.RunName += v; u.UninstallKey += v; i++; break;
                    case "--no-self-delete": u.DeleteSelf = false; break;
                    case "--no-kill": u.KillProgram = false; break;
                    case "--silent": silent = true; break;
                    case "--auto": auto = true; break; // test: the window opens, presses Uninstall itself and closes when done
                    case "--report": report = v; i++; break;
                }
            }
            Text.Init(u.DataFolder);
            if (silent)
            {
                var left = u.Run(true, true);
                if (report != null) File.WriteAllText(report, left.Count == 0 ? "OK" : "LEFT: " + string.Join(" | ", left));
                Shutdown();
                return;
            }
            var w = new UninstallWindow(u);
            w.Show();
            if (auto) w.AutoUninstall();
        }
    }

    /// <summary>Turkish / English texts; follows the language chosen in Live Desktop (or Windows' language).</summary>
    static class Text
    {
        public static bool Turkish = true;

        public static void Init(string dataFolder)
        {
            string code = null;
            try
            {
                string settings = Path.Combine(dataFolder, "ayarlar.txt");
                if (File.Exists(settings))
                    foreach (var line in File.ReadAllLines(settings))
                        if (line.StartsWith("dil=")) code = line.Substring(4);
            }
            catch { }
            Turkish = code == "tr" || (code != "en" && System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr");
        }

        public static string T(string turkish, string english) { return Turkish ? turkish : english; }
    }
}
