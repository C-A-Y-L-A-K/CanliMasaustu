using System;
using System.IO;
using System.Windows;

namespace LiveDesktop.Setup
{
    public partial class App : Application
    {
        /// <summary>
        /// Normally runs with a window. For testing: --silent installs without a window into --dir and writes the
        /// result to the --report file; --reg-suffix / --desktop / --start-menu change where entries and shortcuts go;
        /// --keep-running does not close a running copy.
        /// </summary>
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            var installer = new Installer();
            bool silent = false; string dir = null, report = null;
            for (int i = 0; i < e.Args.Length; i++)
            {
                string a = e.Args[i], v = i + 1 < e.Args.Length ? e.Args[i + 1] : null;
                switch (a)
                {
                    case "--silent": silent = true; break;
                    case "--dir": dir = v; i++; break;
                    case "--report": report = v; i++; break;
                    case "--reg-suffix": installer.UninstallKey += v; installer.RunName += v; i++; break;
                    case "--desktop": installer.Desktop = v; i++; break;
                    case "--start-menu": installer.StartMenu = v; i++; break;
                    case "--keep-running": installer.CloseRunning = false; break;
                }
            }
            Text.Init();
            installer.FindExisting();
            if (silent)
            {
                string result;
                try
                {
                    installer.Install(dir ?? installer.ExistingFolder ?? Installer.DefaultFolder, true, true);
                    result = "OK " + (installer.ExistingFolder ?? "-") + " " + (installer.ExistingVersion ?? "-");
                }
                catch (Exception ex) { result = "ERROR " + ex.Message; }
                if (report != null) File.WriteAllText(report, result);
                Shutdown();
                return;
            }
            new SetupWindow(installer).Show();
        }
    }

    /// <summary>Turkish / English texts; follows the language chosen in Live Desktop (or Windows' language).</summary>
    static class Text
    {
        public static bool Turkish = true;

        public static void Init()
        {
            string code = null;
            try
            {
                string settings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CanliMasaustu", "ayarlar.txt");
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
