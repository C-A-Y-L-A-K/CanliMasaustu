using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using Microsoft.Win32;

namespace LiveDesktop.Core
{
    /// <summary>Features and areas chosen in the setup wizard. Stored in %LOCALAPPDATA%\CanliMasaustu\ayarlar.txt.</summary>
    class Config
    {
        public bool Pocket, Vault, SidePanel, Folders, Games, Screensaver;
        public Shape PocketArea, VaultArea, FoldersArea, GamesArea; // relative to the screen (0..1); null = not chosen
        public List<string> FolderList = new List<string>();
        public string Video;                // empty = use the normal Windows wallpaper
        public double VideoVolume;          // 0 = muted, 1 = full
        public int ScreensaverMinutes = 10; // idle time before the screensaver starts
        public bool StartWithWindows;
        public string Theme = Themes.Default;
        public double Opacity = 0.85;
        public string Language = "";        // "tr", "en" or "" (follow Windows)

        public static bool IsSetupDone { get { return Storage.Get("kurulum.tamam") == "1"; } }

        // Setting keys are the original (v1) names so existing installs keep their settings.
        public static Config Load()
        {
            var c = new Config
            {
                Pocket = Flag("ozellik.cep"), Vault = Flag("ozellik.kasa"), SidePanel = Flag("ozellik.pin"),
                Folders = Flag("ozellik.klasor"), Games = Flag("ozellik.oyun"), Screensaver = Flag("ozellik.koruyucu"),
                PocketArea = Shape.Parse(Storage.Get("alan.cep")), VaultArea = Shape.Parse(Storage.Get("alan.kasa")),
                FoldersArea = Shape.Parse(Storage.Get("alan.klasor")), GamesArea = Shape.Parse(Storage.Get("alan.oyun")),
                Video = Storage.Get("video"),
                VideoVolume = GetNumber("video.ses", 0),
                ScreensaverMinutes = (int)GetNumber("koruyucu.dakika", 10),
                StartWithWindows = IsInStartup(),
                Theme = string.IsNullOrEmpty(Storage.Get("tema")) ? Themes.Default : Storage.Get("tema"),
                Opacity = GetNumber("tema.saydamlik", 0.85),
                Language = Storage.Get("dil") ?? ""
            };
            var folders = Storage.Get("klasorler");
            if (!string.IsNullOrEmpty(folders)) c.FolderList = folders.Split('|').Where(k => k.Length > 0).ToList();
            else if (!string.IsNullOrEmpty(Storage.Get("klasor.yol"))) c.FolderList.Add(Storage.Get("klasor.yol")); // very old: single folder
            return c;
        }

        public void Save()
        {
            Storage.Set("ozellik.cep", Pocket ? "1" : "0");
            Storage.Set("ozellik.kasa", Vault ? "1" : "0");
            Storage.Set("ozellik.pin", SidePanel ? "1" : "0");
            Storage.Set("ozellik.klasor", Folders ? "1" : "0");
            Storage.Set("ozellik.oyun", Games ? "1" : "0");
            Storage.Set("ozellik.koruyucu", Screensaver ? "1" : "0");
            Storage.Set("alan.cep", PocketArea != null ? PocketArea.Serialize() : "");
            Storage.Set("alan.kasa", VaultArea != null ? VaultArea.Serialize() : "");
            Storage.Set("alan.klasor", FoldersArea != null ? FoldersArea.Serialize() : "");
            Storage.Set("alan.oyun", GamesArea != null ? GamesArea.Serialize() : "");
            Storage.Set("klasorler", string.Join("|", FolderList)); // "|" cannot appear in Windows paths
            Storage.Set("klasor.yol", "");
            Storage.Set("video", Video ?? "");
            Storage.Set("video.ses", VideoVolume.ToString(CultureInfo.InvariantCulture));
            Storage.Set("koruyucu.dakika", ScreensaverMinutes.ToString(CultureInfo.InvariantCulture));
            Storage.Set("tema", Theme);
            Storage.Set("tema.saydamlik", Opacity.ToString(CultureInfo.InvariantCulture));
            Storage.Set("dil", Language ?? "");
            Storage.Set("kurulum.tamam", "1");
            Storage.Flush();
            SetStartup(StartWithWindows);
        }

        static bool Flag(string k) { return Storage.Get(k) == "1"; }

        public static double GetNumber(string k, double fallback)
        {
            double d;
            return double.TryParse(Storage.Get(k), NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : fallback;
        }

        // ----- Screen <-> ratio (areas stay in place when the resolution changes) -----
        static Rect Screen { get { return new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight); } }

        public static Point ToRatio(Point p) { var e = Screen; return new Point((p.X - e.X) / e.Width, (p.Y - e.Y) / e.Height); }
        public static Point ToScreen(Point p) { var e = Screen; return new Point(e.X + p.X * e.Width, e.Y + p.Y * e.Height); }
        public static Rect ToScreen(Rect r) { return new Rect(ToScreen(r.TopLeft), ToScreen(r.BottomRight)); }
        public static Shape ToRatio(Shape s) { return s.Transform(ToRatio); }
        public static Shape ToScreen(Shape s) { return s.Transform(ToScreen); }

        // ----- Start with Windows -----
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunName = "CanliMasaustu";
        static string ExePath { get { return System.Reflection.Assembly.GetExecutingAssembly().Location; } }

        static bool IsInStartup()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue(RunName) != null;
        }

        static void SetStartup(bool add)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (k == null) return;
                if (add) k.SetValue(RunName, "\"" + ExePath + "\"");
                else if (k.GetValue(RunName) != null) k.DeleteValue(RunName);
            }
        }

        /// <summary>
        /// If "Start with Windows" is on but the program was moved, or the old v1 exe (CanliMasaustu.exe) in this same
        /// folder was replaced by the new one, points the startup entry at this exe. A second copy running from
        /// somewhere else (e.g. a Visual Studio build) does not take the entry over.
        /// </summary>
        public static void RefreshStartupPath()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (k == null) return;
                    var stored = k.GetValue(RunName) as string;
                    if (stored == null) return;
                    string storedPath = stored.Trim('"');
                    bool sameFolderOldName = string.Equals(Path.GetDirectoryName(storedPath), Path.GetDirectoryName(ExePath), StringComparison.OrdinalIgnoreCase)
                                             && !string.Equals(storedPath, ExePath, StringComparison.OrdinalIgnoreCase);
                    if (!File.Exists(storedPath) || sameFolderOldName) k.SetValue(RunName, "\"" + ExePath + "\"");
                }
            }
            catch { }
        }
    }
}
