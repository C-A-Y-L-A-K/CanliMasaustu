using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LiveDesktop.Core
{
    /// <summary>Windows API calls: desktop layer, z-order, idle time, icons.</summary>
    static class Native
    {
        [DllImport("user32.dll")] static extern IntPtr FindWindow(string c, string w);
        [DllImport("user32.dll")] static extern IntPtr FindWindowEx(IntPtr p, IntPtr after, string c, string w);
        [DllImport("user32.dll")] static extern IntPtr SetParent(IntPtr child, IntPtr parent);
        [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr res);
        delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr l);
        [DllImport("user32.dll")] static extern bool MoveWindow(IntPtr h, int x, int y, int w, int hh, bool repaint);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SystemParametersInfo(uint a, uint b, StringBuilder c, uint d);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SystemParametersInfo(uint a, uint b, string c, uint d);
        [DllImport("user32.dll")] static extern bool RedrawWindow(IntPtr h, IntPtr rect, IntPtr region, uint flags);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);

        // ---------- Video layer (behind the icons) ----------

        static IntPtr _iconHost;

        /// <summary>The window that hosts the desktop icons (parent of SHELLDLL_DefView).</summary>
        /// <remarks>
        /// Asked for often. Instead of enumerating all windows each time the
        /// result is cached and only re-validated (it is looked up again if Explorer restarts).
        /// </remarks>
        static IntPtr IconHost()
        {
            IntPtr h = _iconHost;
            if (h != IntPtr.Zero && IsWindow(h) && FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero) return h;
            return _iconHost = FindIconHost();
        }

        /// <summary>Identity of the desktop window: changes when Explorer restarts.</summary>
        public static IntPtr DesktopHandle { get { return IconHost(); } }

        static IntPtr FindIconHost()
        {
            IntPtr found = IntPtr.Zero;
            EnumWindows((h, l) =>
            {
                if (FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero) { found = h; return false; }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        /// <summary>The window the video goes into: the WorkerW behind the icons (Zero while Explorer has not made it yet).</summary>
        static IntPtr WallpaperLayer()
        {
            IntPtr progman = FindWindow("Progman", null);
            IntPtr host = IconHost();
            IntPtr workerw = IntPtr.Zero;
            if (host != IntPtr.Zero && host != progman)
                workerw = FindWindowEx(IntPtr.Zero, host, "WorkerW", null);
            if (workerw == IntPtr.Zero && progman != IntPtr.Zero) // Windows 11 24H2+
                workerw = FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);
            return workerw;
        }

        public static void PlaceBehindIcons(IntPtr window)
        {
            IntPtr progman = FindWindow("Progman", null);
            SendMessageTimeout(progman, 0x052C, IntPtr.Zero, IntPtr.Zero, 0, 1000, out _); // ask Explorer to create the WorkerW
            IntPtr workerw = WallpaperLayer();

            // A real child window: it can never become the active window. Otherwise, when Windows looks for a window to
            // activate (say, an app was closed), it could pick the video, and the keyboard would go to this program.
            int style = GetWindowLong(window, -16 /* GWL_STYLE */);
            SetWindowLong(window, -16, (style & ~unchecked((int)0x80000000) /* WS_POPUP */) | 0x40000000 /* WS_CHILD */);
            SetWindowLong(window, -20, GetWindowLong(window, -20) | 0x08000000 /* WS_EX_NOACTIVATE */ | 0x80 /* WS_EX_TOOLWINDOW */);

            SetParent(window, workerw != IntPtr.Zero ? workerw : progman);
            MoveWindow(window, 0, 0, GetSystemMetrics(78), GetSystemMetrics(79), true);
        }

        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);

        /// <summary>
        /// Is the video still where it should be (in the visible wallpaper layer)? Right after sign-in Explorer may
        /// still be building the desktop when the program starts; the layer it gave us can be replaced or hidden a
        /// moment later, and the desktop would stay black.
        /// </summary>
        public static bool IsBehindIcons(IntPtr window)
        {
            IntPtr layer = WallpaperLayer();
            IntPtr parent = GetAncestor(window, 1 /* GA_PARENT */);
            return layer != IntPtr.Zero && parent == layer && IsWindowVisible(layer);
        }

        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint flags);

        /// <summary>Path of the current Windows wallpaper image.</summary>
        public static string WallpaperPath()
        {
            var sb = new StringBuilder(520);
            SystemParametersInfo(0x73, 520, sb, 0);
            string path = sb.ToString();
            if (File.Exists(path)) return path;
            // Sometimes Windows uses its own converted copy
            string copy = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Themes\TranscodedWallpaper");
            return File.Exists(copy) ? copy : null;
        }

        // ---------- Idle time and full-screen detection (for the screensaver) ----------

        [StructLayout(LayoutKind.Sequential)] struct LASTINPUTINFO { public uint cbSize, dwTime; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO i);
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public uint cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint f);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO i);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);

        /// <summary>Time since the last keyboard/mouse input.</summary>
        public static TimeSpan IdleTime()
        {
            var i = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO)) };
            if (!GetLastInputInfo(ref i)) return TimeSpan.Zero;
            return TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - i.dwTime));
        }

        static readonly uint OurProcess = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;

        /// <summary>
        /// Is a full-screen app in front (a game, full-screen video...)? Then the screensaver does not start.
        /// (Gamepad input does not count as "not idle" in Windows, so this check matters while gaming.)
        /// </summary>
        public static bool IsFullscreenAppActive()
        {
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero) return false;
            uint pid; GetWindowThreadProcessId(fg, out pid);
            if (pid == OurProcess) return false;
            var sb = new StringBuilder(64); GetClassName(fg, sb, 64);
            string cls = sb.ToString();
            if (cls == "WorkerW" || cls == "Progman" || cls == "Shell_TrayWnd") return false;
            RECT r; if (!GetWindowRect(fg, out r)) return false;
            var mi = new MONITORINFO { cbSize = (uint)Marshal.SizeOf(typeof(MONITORINFO)) };
            if (!GetMonitorInfo(MonitorFromWindow(fg, 2), ref mi)) return false;
            return r.L <= mi.rcMonitor.L && r.T <= mi.rcMonitor.T && r.R >= mi.rcMonitor.R && r.B >= mi.rcMonitor.B;
        }

        /// <summary>Makes Windows redraw the static wallpaper (when the video wallpaper goes away).</summary>
        public static void RefreshWallpaper()
        {
            var sb = new StringBuilder(520);
            SystemParametersInfo(0x73, 520, sb, 0);
            // If the picture was moved or deleted, Windows shows its own saved copy. Loading the missing file again would
            // turn the desktop black, so the desktop is only repainted then.
            if (File.Exists(sb.ToString())) SystemParametersInfo(0x14, 0, sb.ToString(), 0);
            else RedrawWindow(FindWindow("Progman", null), IntPtr.Zero, IntPtr.Zero, 0x85 /* RDW_INVALIDATE | RDW_ERASE | RDW_ALLCHILDREN */);
        }

        // ---------- Widget layer (just above the icons, below other windows) ----------

        [StructLayout(LayoutKind.Sequential)]
        struct WINDOWPOS { public IntPtr hwnd, hwndInsertAfter; public int x, y, cx, cy; public uint flags; }

        /// <summary>Pins a window right above the desktop icons: it does not come to the front and is hidden from Alt+Tab.</summary>
        public static void PinToDesktop(Window w)
        {
            IntPtr h = new WindowInteropHelper(w).EnsureHandle();
            SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x80); // WS_EX_TOOLWINDOW
            // NOT owned by the desktop window: Windows activates the last used owned window instead of its owner, so
            // activating the desktop could hand the keyboard to the side strip, and "Show desktop" went unnoticed.
            // If Win+D or "minimize all" minimizes the panel, restore it right away
            w.StateChanged += (s, e) => { if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal; };
            Pinned.Add(w);
            w.Closed += (s, e) => { Pinned.Remove(w); Lifted.Remove(w); };
            WatchShowDesktop();
            HwndSource.FromHwnd(h).AddHook((IntPtr hwnd, int msg, IntPtr wp, IntPtr lp, ref bool handled) =>
            {
                // Tag = "free": while a panel is open (e.g. the pocket) it may go above other windows
                if (msg == 0x46 && !IsFree(w)) // WM_WINDOWPOSCHANGING
                {
                    var pos = (WINDOWPOS)Marshal.PtrToStructure(lp, typeof(WINDOWPOS));
                    IntPtr desktop = TopDesktopWindow();
                    if (desktop != IntPtr.Zero)
                    {
                        if (IsRightAbove(hwnd, desktop)) pos.flags |= 0x4; // already in place: SWP_NOZORDER
                        else { pos.hwndInsertAfter = GetWindow(desktop, 3 /* GW_HWNDPREV */); pos.flags &= ~0x4u; }
                        Marshal.StructureToPtr(pos, lp, false);
                    }
                }
                return IntPtr.Zero;
            });
        }

        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);

        // ---------- Keeping the widgets above the desktop ----------
        // The desktop is made of several windows (Progman, the icons' WorkerW, the wallpaper's WorkerW), and
        // "Show desktop" (Win+D, the far corner of the taskbar) brings one of them above every app. A widget must sit
        // right above the topmost one, or the wallpaper covers it. The real window order is read every time instead of
        // being remembered. It is checked when Windows reports that the order changed, and every 2 seconds in any case.
        // (The "active window changed" event is not enough: "Show desktop" often raises the desktop without sending it.)

        static readonly System.Collections.Generic.List<Window> Pinned = new System.Collections.Generic.List<Window>();
        static readonly System.Collections.Generic.HashSet<Window> Lifted = new System.Collections.Generic.HashSet<Window>(); // open panels lifted above a shown desktop
        [DllImport("user32.dll")] static extern IntPtr GetDesktopWindow();
        delegate void WinEventProc(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time);
        static WinEventProc _orderProc;
        static System.Windows.Threading.DispatcherTimer _settle, _watch;
        static int _settleTicks;
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint tid, uint flags);

        static bool IsFree(Window w) { return "free".Equals(w.Tag); }

        /// <summary>The topmost visible desktop window (Progman or a full-size WorkerW).</summary>
        static IntPtr TopDesktopWindow()
        {
            IntPtr found = IntPtr.Zero;
            var sb = new StringBuilder(32);
            EnumWindows((h, l) =>
            {
                if (!IsWindowVisible(h)) return true;
                GetClassName(h, sb, 32);
                string cls = sb.ToString();
                RECT r;
                if ((cls != "WorkerW" && cls != "Progman") || !GetWindowRect(h, out r) || r.R - r.L < 400) return true;
                found = h;
                return false;
            }, IntPtr.Zero);
            return found;
        }

        /// <summary>Is the window above the desktop with nothing but this program's windows (or hidden ones) between?</summary>
        static bool IsRightAbove(IntPtr window, IntPtr desktop)
        {
            for (IntPtr h = GetWindow(desktop, 3); h != IntPtr.Zero; h = GetWindow(h, 3))
            {
                if (h == window) return true;
                if (IsWindowVisible(h) && !IsOurWindow(h)) return false;
            }
            return false;
        }

        static bool IsAbove(IntPtr window, IntPtr desktop)
        {
            for (IntPtr h = GetWindow(desktop, 3); h != IntPtr.Zero; h = GetWindow(h, 3))
                if (h == window) return true;
            return false;
        }

        static void WatchShowDesktop()
        {
            if (_orderProc != null) return;
            // The window order may still change for a moment after the active window did, so look a few more times
            _settle = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            _settle.Tick += (s, e) => { if (--_settleTicks <= 0) _settle.Stop(); KeepWidgetsInPlace(); };
            _watch = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _watch.Tick += (s, e) => KeepWidgetsInPlace();
            _watch.Start();
            IntPtr root = GetDesktopWindow();
            _orderProc = (hook, ev, h, obj, child, thread, time) =>
            {
                if (ev == 0x8004 && h != root) return; // a reorder inside some app's own window
                _settleTicks = 4;
                if (_settle.IsEnabled) return; // a burst of events: the timer is already looking
                _settle.Start();
                KeepWidgetsInPlace();
            };
            SetWinEventHook(3 /* EVENT_SYSTEM_FOREGROUND */, 3, IntPtr.Zero, _orderProc, 0, 0, 0 /* OUTOFCONTEXT */);
            SetWinEventHook(0x8004 /* EVENT_OBJECT_REORDER */, 0x8004, IntPtr.Zero, _orderProc, 0, 0, 0);
        }

        /// <summary>Puts back any widget the desktop covers, or that is no longer right above the desktop.</summary>
        static void KeepWidgetsInPlace()
        {
            IntPtr desktop = IntPtr.Zero;
            foreach (var w in Pinned.ToArray())
            {
                if (!w.IsVisible) continue;
                if (desktop == IntPtr.Zero && (desktop = TopDesktopWindow()) == IntPtr.Zero) return; // Explorer is restarting
                IntPtr h = new WindowInteropHelper(w).Handle;
                if (IsRightAbove(h, desktop)) continue;
                if (IsFree(w))
                {
                    // An open panel (Tag = "free") is a normal window for the moment; it only must not be under the
                    // desktop. If it was lifted above a shown desktop, it goes back down when the apps return.
                    // (Until the user clicks one of our panels: then it is in front because they want it there.)
                    if (!IsAbove(h, desktop)) Lifted.Add(w);
                    else if (IsOurWindow(GetForegroundWindow())) { Lifted.Remove(w); continue; }
                    else if (!Lifted.Contains(w)) continue;
                }
                else Lifted.Remove(w);
                SetWindowPos(h, GetWindow(desktop, 3), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 /* NOSIZE|NOMOVE|NOACTIVATE */);
            }
        }

        /// <summary>Sends a desktop window that was brought forward back below the other apps.</summary>
        public static void SendToDesktopLayer(Window w)
        {
            // Request a z-order change; the WM_WINDOWPOSCHANGING hook puts it right above the desktop
            SetWindowPos(new WindowInteropHelper(w).Handle, new IntPtr(1) /* HWND_BOTTOM */, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 /* NOSIZE|NOMOVE|NOACTIVATE */);
        }

        // ---------- Really bringing a window to the front ----------
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, IntPtr p);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool attach);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);

        /// <summary>
        /// Windows does not let a program that did not receive the last click bring itself forward (Activate fails
        /// silently). So panels opened from a desktop click can get keyboard focus, we briefly attach to the input
        /// of the foreground window.
        /// </summary>
        public static void BringToFront(Window w)
        {
            Lifted.Remove(w); // opened by the user: it stays in front
            IntPtr h = new WindowInteropHelper(w).Handle;
            IntPtr before = GetForegroundWindow();
            IntPtr earlier;
            if (before != h && !IsOurWindow(before)) PreviousForeground[h] = before;
            // Opened from another panel of ours (music from the strip): the app to return to is that panel's
            else if (before != h && PreviousForeground.TryGetValue(before, out earlier)) PreviousForeground[h] = earlier;
            uint front = GetWindowThreadProcessId(before, IntPtr.Zero), us = GetCurrentThreadId();
            if (front != us) AttachThreadInput(us, front, true);
            SetForegroundWindow(h);
            w.Activate();
            if (front != us) AttachThreadInput(us, front, false);
            // The keyboard alone is not enough: Windows can refuse it, or the window may already have it while it still
            // sits at the desktop level, and the panel would open unseen behind the other apps. So raise it as well.
            if ((GetWindowLong(h, -20) & 0x8 /* WS_EX_TOPMOST: the tray menu, already on top */) == 0) RaiseWithoutFocus(w);
        }

        /// <summary>The app that was active before each panel was brought forward (focus goes back there).</summary>
        static readonly System.Collections.Generic.Dictionary<IntPtr, IntPtr> PreviousForeground = new System.Collections.Generic.Dictionary<IntPtr, IntPtr>();

        static bool IsOurWindow(IntPtr h)
        {
            if (h == IntPtr.Zero) return false;
            uint pid; GetWindowThreadProcessId(h, out pid);
            return pid == OurProcess;
        }

        /// <summary>
        /// Call before a panel hides. If it still has the keyboard, the keyboard goes back to the app that had it
        /// before (or to the desktop). Without this, Windows hands the focus to another window of this program, and
        /// keys typed afterwards (e.g. in a game that did not get the focus) would go nowhere.
        /// </summary>
        public static void GiveBackFocus(Window w)
        {
            IntPtr h = new WindowInteropHelper(w).Handle;
            IntPtr previous;
            if (!PreviousForeground.TryGetValue(h, out previous)) previous = IntPtr.Zero;
            PreviousForeground.Remove(h);
            if (h == IntPtr.Zero || GetForegroundWindow() != h) return; // the user already moved on
            if (previous != IntPtr.Zero && IsWindow(previous) && IsWindowVisible(previous) && !IsOurWindow(previous))
                SetForegroundWindow(previous);
            else
            {
                IntPtr desktop = IconHost();
                if (desktop != IntPtr.Zero) SetForegroundWindow(desktop);
            }
        }

        /// <summary>
        /// Puts a window above the other apps WITHOUT taking the keyboard and without making it "always on top"
        /// (briefly topmost, then back to normal: it stays at the top of the normal windows).
        /// </summary>
        public static void RaiseWithoutFocus(Window w)
        {
            IntPtr h = new WindowInteropHelper(w).Handle;
            if (h == IntPtr.Zero) return;
            const uint flags = 0x0001 | 0x0002 | 0x0010; // NOSIZE | NOMOVE | NOACTIVATE
            SetWindowPos(h, new IntPtr(-1) /* HWND_TOPMOST */, 0, 0, 0, 0, flags);
            SetWindowPos(h, new IntPtr(-2) /* HWND_NOTOPMOST */, 0, 0, 0, 0, flags);
        }

        /// <summary>WS_EX_NOACTIVATE: clicks on the window do not take the keyboard away from the active app.</summary>
        public static void SetNoActivate(Window w)
        {
            IntPtr h = new WindowInteropHelper(w).Handle;
            SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x08000000);
        }

        // ---------- File icons ----------

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct SHFILEINFO
        {
            public IntPtr hIcon; public int iIcon; public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string szTypeName;
        }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SHGetFileInfo(string path, uint attr, ref SHFILEINFO psfi, uint cb, uint flags);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

        public static ImageSource Icon(string path)
        {
            var info = new SHFILEINFO();
            SHGetFileInfo(path, 0, ref info, (uint)Marshal.SizeOf(info), 0x100); // SHGFI_ICON | LARGE
            if (info.hIcon == IntPtr.Zero) return null;
            try
            {
                var bmp = Imaging.CreateBitmapSourceFromHIcon(info.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                bmp.Freeze();
                return bmp;
            }
            finally { DestroyIcon(info.hIcon); }
        }
    }
}
