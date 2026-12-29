using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using LiveDesktop.Core;
using LiveDesktop.Widgets;
using Forms = System.Windows.Forms;

namespace LiveDesktop
{
    public partial class App : Application
    {
        Config _c;
        readonly List<Window> _windows = new List<Window>();
        VideoWallpaper _wallpaper;
        PocketWindow _pocket;
        SidePanel _sidePanel;
        VaultWindow _vault;
        GamesWindow _games;
        FoldersWindow _folders;
        Screensaver _screensaver;
        Forms.NotifyIcon _tray;
        readonly DispatcherTimer _idleCheck = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        bool _paused, _settingsOpen;

        // ---------- Single instance ----------
        // If the program is started a second time (e.g. the shortcut is clicked again), the second copy sets nothing
        // up, exits and tells the running copy to open Settings. Otherwise there would be two tray icons, two videos
        // and two mouse hooks.
        const string SingleInstanceName = @"Local\CanliMasaustu_TekKopya";
        const string ShowEventName = @"Local\CanliMasaustu_Goster";
        // The installer sets this to close the running copy properly before updating it (settings and opened vault
        // files are saved on the way out)
        const string ExitEventName = @"Local\CanliMasaustu_Kapat";
        System.Threading.Mutex _singleInstance;
        System.Threading.EventWaitHandle _showEvent, _exitEvent;
        System.Threading.RegisteredWaitHandle _showWait, _exitWait;

        bool IsFirstInstance()
        {
            bool created;
            _singleInstance = new System.Threading.Mutex(true, SingleInstanceName, out created);
            if (!created)
            {
                try { System.Threading.EventWaitHandle.OpenExisting(ShowEventName).Set(); } catch { }
                return false;
            }
            _showEvent = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, ShowEventName);
            _showWait = System.Threading.ThreadPool.RegisterWaitForSingleObject(_showEvent,
                (d, t) => Dispatcher.BeginInvoke(new Action(OpenSettings)), null, -1, false);
            _exitEvent = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.ManualReset, ExitEventName);
            _exitWait = System.Threading.ThreadPool.RegisterWaitForSingleObject(_exitEvent,
                (d, t) => Dispatcher.BeginInvoke(new Action(Shutdown)), null, -1, true);
            return true;
        }

        /// <summary>
        /// Versions before 2.0 were called CanliMasaustu.exe and did not check for a second copy. When the new version
        /// was unpacked over an old one, both ran (two tray icons, two videos) and the old exe stayed in the folder.
        /// </summary>
        static void RetireOldVersion()
        {
            int me = System.Diagnostics.Process.GetCurrentProcess().Id;
            foreach (var p in System.Diagnostics.Process.GetProcessesByName("CanliMasaustu"))
                using (p)
                    try { if (p.Id != me) { p.Kill(); p.WaitForExit(3000); } } catch { }
            string self = System.Reflection.Assembly.GetExecutingAssembly().Location;
            foreach (var name in new[] { "CanliMasaustu.exe", "CanliMasaustu.exe.config" })
            {
                string old = System.IO.Path.Combine(ProgramFolder, name);
                try { if (!string.Equals(old, self, StringComparison.OrdinalIgnoreCase) && System.IO.File.Exists(old)) System.IO.File.Delete(old); } catch { }
            }
        }

        // ---------- Unexpected errors ----------
        // An unexpected error in a panel (file locked, disk full...) must not take the whole program down: it is
        // written to a log, a short notification is shown and the program keeps running.
        static string ErrorLog { get { return System.IO.Path.Combine(Storage.Folder, "hatalar.log"); } }
        DateTime _lastErrorNotice;

        void CatchErrors()
        {
            DispatcherUnhandledException += (s, a) =>
            {
                LogError(a.Exception);
                a.Handled = true;
                if ((DateTime.Now - _lastErrorNotice).TotalSeconds > 30 && _tray != null)
                {
                    _lastErrorNotice = DateTime.Now;
                    _tray.ShowBalloonTip(4000, Lang.AppName, Lang.T("Bir işlem tamamlanamadı: ", "An operation could not be completed: ") + a.Exception.Message, Forms.ToolTipIcon.Warning);
                }
            };
            AppDomain.CurrentDomain.UnhandledException += (s, a) => LogError(a.ExceptionObject as Exception);
            System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (s, a) => { LogError(a.Exception); a.SetObserved(); };
        }

        internal static void LogError(Exception ex)
        {
            if (ex == null) return;
            try
            {
                var info = new System.IO.FileInfo(ErrorLog);
                if (info.Exists && info.Length > 512 * 1024) info.Delete(); // keep the log small
                System.IO.File.AppendAllText(ErrorLog, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + ex + "\r\n\r\n");
            }
            catch { }
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            if (!IsFirstInstance()) { Shutdown(); return; }
            CatchErrors();
            RetireOldVersion();
            Vault.CleanTemp();
            var saved = Config.Load();
            Lang.Apply(saved.Language);
            Themes.Apply(saved.Theme, saved.Opacity);
            DesktopClicks.Start();

            _tray = new Forms.NotifyIcon
            {
                Icon = AppIcon(),
                Text = Lang.AppName,
                Visible = true
            };
            _tray.DoubleClick += (s, a) => OpenSettings();
            // Right-click: open the menu after a short delay (so the hidden icons flyout closes first and we keep focus)
            _tray.MouseUp += (s, a) =>
            {
                if (a.Button != Forms.MouseButtons.Right) return;
                var delay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
                delay.Tick += (s2, a2) => { delay.Stop(); OpenMenu(); };
                delay.Start();
            };

            // First launch: setup wizard. Once set up, the settings are loaded from AppData.
            if (!Config.IsSetupDone)
            {
                _settingsOpen = true; // no second settings window while setup is running
                var result = RunWizard(saved, true);
                _settingsOpen = false;
                if (result == null) { Shutdown(); return; }
                _tray.ShowBalloonTip(4000, Lang.T("Canlı Masaüstü hazır", "Live Desktop is ready"),
                    Lang.T("Ayarları değiştirmek için bu simgeye sağ tıklayıp \"Ayarlar\"ı seç.", "To change settings, right-click this icon and choose \"Settings\"."), Forms.ToolTipIcon.Info);
            }

            // While music plays, the wallpaper video's sound is lowered (so the two do not mix)
            MusicWindow.PlayingChanged += playing => { if (_wallpaper != null) _wallpaper.DuckForMusic(playing); };

            RegisterInAppsList();
            Config.RefreshStartupPath();
            WatchExplorer();
            _idleCheck.Tick += (s, a) => CheckIdle();
            _idleCheck.Start();
            Apply(Config.Load());
            Storage.ProtectWallpaper();
        }

        /// <summary>Shows the wizard; reopens it in the new language when the user switches language. Null = cancelled.</summary>
        Config RunWizard(Config config, bool firstRun)
        {
            int step = 1;
            while (true)
            {
                var w = new SetupWindow(config, firstRun, step);
                if (w.ShowDialog() == true) return w.Result;
                if (!w.RestartForLanguage) return null;
                config = w.Draft;
                step = w.CurrentStep;
                Storage.Set("dil", config.Language);
                if (_tray != null) _tray.Text = Lang.AppName;
            }
        }

        /// <summary>(Re)creates every window according to the configuration.</summary>
        void Apply(Config c)
        {
            DesktopClicks.Clear();
            Lang.Apply(c.Language);
            Themes.Apply(c.Theme, c.Opacity);
            foreach (var w in _windows)
                try { w.Close(); } catch (InvalidOperationException) { /* the window may already be gone when Explorer exited */ }
            _windows.Clear();
            bool hadVideo = _wallpaper != null;
            _wallpaper = null; _pocket = null; _sidePanel = null; _vault = null; _games = null; _folders = null;
            Vault.Lock();
            _c = c;
            _builtOnDesktop = Native.DesktopHandle;
            if (_tray != null) _tray.Text = Lang.AppName;

            if (!string.IsNullOrEmpty(c.Video) && System.IO.File.Exists(c.Video))
            {
                _wallpaper = Add(new VideoWallpaper());
                _wallpaper.SetVolume(c.VideoVolume);
                _wallpaper.DuckForMusic(MusicWindow.IsPlaying);
                _wallpaper.Show();
            }
            // The video was turned off: let Windows redraw its own wallpaper. (Without a video, e.g. at startup, the
            // wallpaper is left alone.)
            else if (hadVideo) WindowsWallpaper.Refresh();

            if (c.SidePanel)
            {
                _sidePanel = Add(new SidePanel());
                _sidePanel.Show();
            }

            if (c.Pocket)
            {
                _pocket = Add(new PocketWindow());
                if (c.PocketArea != null) DesktopClicks.Add(c.PocketArea, r => OpenPanel(_pocket, r));
            }
            if (c.Vault)
            {
                _vault = Add(new VaultWindow());
                if (c.VaultArea != null) DesktopClicks.Add(c.VaultArea, r => OpenPanel(_vault, r));
            }
            if (c.Games)
            {
                _games = Add(new GamesWindow());
                if (c.GamesArea != null) DesktopClicks.Add(c.GamesArea, r => _games.OpenNear(r));
            }
            if (c.Folders && c.FolderList.Count > 0)
            {
                _folders = Add(new FoldersWindow(c.FolderList));
                if (c.FoldersArea != null) DesktopClicks.Add(c.FoldersArea, r => OpenPanel(_folders, r));
            }
        }

        /// <summary>Opens the pocket, vault or folders panel; an open games panel closes (it would cover the new one).</summary>
        void OpenPanel(PopupPanel panel, Rect area)
        {
            if (_games != null) _games.Dismiss();
            panel.OpenNear(area);
        }

        T Add<T>(T w) where T : Window { _windows.Add(w); return w; }

        /// <summary>Panels opened from the tray appear right above the clock.</summary>
        static Rect TrayArea
        {
            get { var a = SystemParameters.WorkArea; return new Rect(a.Right - 60, a.Bottom, 40, 0); }
        }

        static System.Drawing.Icon AppIcon()
        {
            var stream = GetResourceStream(new Uri("pack://application:,,,/LiveDesktop;component/Assets/app.ico")).Stream;
            return new System.Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize);
        }

        /// <summary>The themed tray menu; built fresh every time it opens.</summary>
        TrayMenu _menu;

        void OpenMenu()
        {
            if (_c == null) return;
            if (_menu != null) _menu.CloseMenu(); // an old menu is still open
            var m = _menu = new TrayMenu(Lang.T("Tema: ", "Theme: ") + Themes.Find(_c.Theme).Name);
            m.Closed += (s, a) => { if (_menu == m) _menu = null; };
            m.AddItem("", Lang.T("Ayarlar", "Settings"), OpenSettings);
            m.AddItem("", Lang.T("Dil: Türkçe → English", "Language: English → Türkçe"), SwitchLanguage);
            m.AddSeparator();
            if (_sidePanel != null) m.AddItem("", Lang.T("Yan şeridi aç", "Open the side strip"), () => _sidePanel.TogglePins());
            if (_sidePanel != null) m.AddItem("", Lang.T("Müzik", "Music"), () => _sidePanel.ToggleMusic());
            if (_pocket != null) m.AddItem("", Lang.T("Gizli cep", "Hidden pocket"), () => OpenPanel(_pocket, TrayArea));
            if (_vault != null) m.AddItem("", Lang.T("Şifreli kasa", "Encrypted vault"), () => OpenPanel(_vault, TrayArea));
            if (_games != null) m.AddItem("", Lang.T("Oyunlar", "Games"), () => _games.OpenNear(TrayArea));
            if (_folders != null) m.AddItem("", Lang.T("Klasörler", "Folders"), () => OpenPanel(_folders, TrayArea));
            if (_c.Screensaver) m.AddItem("", Lang.T("Ekran koruyucuyu başlat", "Start the screensaver"), StartScreensaver);
            if (_wallpaper != null)
            {
                m.AddSeparator();
                m.AddItem(_paused ? "" : "", _paused ? Lang.T("Videoyu devam ettir", "Resume video") : Lang.T("Videoyu duraklat", "Pause video"), () =>
                { _paused = !_paused; _wallpaper.SetPaused(_paused); });
                m.AddSlider("", Lang.T("Video sesi", "Video sound"), _wallpaper.Volume, d =>
                {
                    _wallpaper.SetVolume(d);
                    _c.VideoVolume = d;
                    Storage.Set("video.ses", d.ToString(System.Globalization.CultureInfo.InvariantCulture));
                });
            }
            m.AddSeparator();
            if (System.IO.File.Exists(UninstallerPath)) m.AddItem("", Lang.T("Programı kaldır…", "Uninstall…"), () =>
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(UninstallerPath) { UseShellExecute = true }));
            m.AddItem("", Lang.T("Çıkış", "Exit"), Shutdown);
            m.Open();
        }

        /// <summary>Switches Turkish ⇄ English and rebuilds the windows in the new language.</summary>
        void SwitchLanguage()
        {
            if (_settingsOpen || _c == null) return;
            _c.Language = Lang.Turkish ? "en" : "tr";
            Storage.Set("dil", _c.Language);
            Apply(_c);
        }

        // ---------- Uninstall ----------

        static string ProgramFolder { get { return System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location); } }
        static string UninstallerPath { get { return System.IO.Path.Combine(ProgramFolder, "Uninstall.exe"); } }

        /// <summary>
        /// Adds the program to Windows Settings → Apps; "Uninstall" there runs Uninstall.exe.
        /// Only the per-user registry (HKCU) is used, no admin rights needed. Skipped when Uninstall.exe is missing
        /// (e.g. a development build run from Visual Studio).
        /// </summary>
        static void RegisterInAppsList()
        {
            if (!System.IO.File.Exists(UninstallerPath)) return;
            try
            {
                string exe = System.Reflection.Assembly.GetExecutingAssembly().Location;
                // Only the program's own files are counted (if the folder is e.g. Downloads, do not scan all of it)
                var folder = new System.IO.DirectoryInfo(ProgramFolder);
                long sizeKb = folder.EnumerateFiles().Sum(f => f.Length) / 1024;
                var runtimes = new System.IO.DirectoryInfo(System.IO.Path.Combine(ProgramFolder, "runtimes"));
                if (runtimes.Exists) sizeKb += runtimes.EnumerateFiles("*", System.IO.SearchOption.AllDirectories).Sum(f => f.Length) / 1024;
                using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\CanliMasaustu"))
                {
                    var version = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
                    k.SetValue("DisplayName", Lang.AppName);
                    k.SetValue("DisplayVersion", version.Major + "." + version.Minor + "." + version.Build);
                    k.SetValue("Publisher", "C-A-Y-L-A-K");
                    k.SetValue("DisplayIcon", exe);
                    k.SetValue("InstallLocation", ProgramFolder);
                    k.SetValue("UninstallString", "\"" + UninstallerPath + "\"");
                    k.SetValue("URLInfoAbout", "https://github.com/C-A-Y-L-A-K/CanliMasaustu");
                    k.SetValue("NoModify", 1, Microsoft.Win32.RegistryValueKind.DWord);
                    k.SetValue("NoRepair", 1, Microsoft.Win32.RegistryValueKind.DWord);
                    k.SetValue("EstimatedSize", (int)sizeKb, Microsoft.Win32.RegistryValueKind.DWord);
                }
            }
            catch { /* the program still runs without the entry */ }
        }

        // ---------- Screensaver ----------

        void CheckIdle()
        {
            if (_c == null || !_c.Screensaver || _screensaver != null || _settingsOpen) return;
            if (Native.IdleTime() < TimeSpan.FromMinutes(_c.ScreensaverMinutes)) return;
            if (Native.IsFullscreenAppActive()) return; // game / full-screen video
            StartScreensaver();
        }

        void StartScreensaver()
        {
            if (_screensaver != null) return;
            // The wallpaper video pauses while the screensaver runs (no sound); the screensaver plays it from the same spot
            bool videoPaused = false;
            TimeSpan position = TimeSpan.Zero;
            if (_wallpaper != null && !_paused)
            {
                position = _wallpaper.Position;
                _wallpaper.SetPaused(true);
                videoPaused = true;
            }
            var s = _screensaver = new Screensaver(_c.Video, position);
            s.Closed += (o, a) =>
            {
                if (videoPaused && _wallpaper != null)
                {
                    _wallpaper.Position = s.VideoPosition; // continue where the screensaver was
                    _wallpaper.SetPaused(false);
                }
                _screensaver = null;
            };
            s.Show();
        }

        void OpenSettings()
        {
            if (_settingsOpen) return;
            _settingsOpen = true;
            try
            {
                bool turkishBefore = Lang.Turkish;
                var result = RunWizard(Config.Load(), false);
                if (result != null) Apply(result);
                else if (Lang.Turkish != turkishBefore && _c != null)
                {
                    // The language was switched in the wizard and then cancelled: keep the new language everywhere
                    _c.Language = Lang.Turkish ? "tr" : "en";
                    Apply(_c);
                }
            }
            finally { _settingsOpen = false; }
        }

        // ---------- When Explorer restarts / the display changes ----------

        /// <summary>
        /// When Explorer crashes or restarts, the desktop windows go away, and the video and panels attached to them
        /// would vanish too. When Explorer is back ("TaskbarCreated" broadcast) everything is rebuilt.
        /// When the resolution / display layout changes, the video is fitted to the new size.
        /// </summary>
        void WatchExplorer()
        {
            uint taskbarCreated = RegisterWindowMessage("TaskbarCreated");
            // An invisible top-level window: broadcast messages only reach top-level windows
            var p = new System.Windows.Interop.HwndSourceParameters("LiveDesktop_Watcher") { Width = 0, Height = 0, WindowStyle = 0, ExtendedWindowStyle = 0x80 /* WS_EX_TOOLWINDOW */ };
            _watcher = new System.Windows.Interop.HwndSource(p);
            var rebuild = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            rebuild.Tick += (s, a) =>
            {
                rebuild.Stop();
                if (_c == null) return;
                if (_settingsOpen) { rebuild.Start(); return; } // try again once the settings window is closed
                // Windows may send this without Explorer crashing (e.g. a taskbar setting changed); if the desktop
                // window is the same, do not rebuild the panels (and stop the music) for nothing, just refit the video.
                if (Native.DesktopHandle == _builtOnDesktop) { if (_wallpaper != null) _wallpaper.Reposition(); }
                else Apply(_c);
            };
            _watcher.AddHook((IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) =>
            {
                if (msg == (int)taskbarCreated) { rebuild.Stop(); rebuild.Start(); } // give the desktop a moment to get ready
                return IntPtr.Zero;
            });

            var display = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            display.Tick += (s, a) => { display.Stop(); if (_wallpaper != null) _wallpaper.Reposition(); };
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (s, a) => Dispatcher.BeginInvoke(new Action(() => { display.Stop(); display.Start(); }));
        }

        System.Windows.Interop.HwndSource _watcher;
        IntPtr _builtOnDesktop;
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern uint RegisterWindowMessage(string name);

        protected override void OnExit(ExitEventArgs e)
        {
            if (_showEvent == null) { base.OnExit(e); return; } // second instance: set nothing up, nothing to clean
            Storage.Flush(); // pending setting changes
            if (_showWait != null) _showWait.Unregister(null);
            if (_exitWait != null) _exitWait.Unregister(null);
            if (_watcher != null) _watcher.Dispose();
            if (_tray != null) { _tray.Visible = false; _tray.Dispose(); }
            DesktopClicks.Stop();
            Vault.Lock();
            Vault.CloseOpenCopies(); // saves opened vault files one last time and deletes their temporary copies
            if (_wallpaper != null) WindowsWallpaper.Refresh();
            base.OnExit(e);
        }
    }
}
