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
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetWindowLongPtr64(IntPtr h, int i, IntPtr v);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SystemParametersInfo(uint a, uint b, StringBuilder c, uint d);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SystemParametersInfo(uint a, uint b, string c, uint d);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);

        // ---------- Video layer (behind the icons) ----------

        static IntPtr _iconHost;

        /// <summary>The window that hosts the desktop icons (parent of SHELLDLL_DefView).</summary>
        /// <remarks>
        /// Called every time a panel moves (WM_WINDOWPOSCHANGING). Instead of enumerating all windows each time the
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

        public static void PlaceBehindIcons(IntPtr window)
        {
            IntPtr progman = FindWindow("Progman", null);
            SendMessageTimeout(progman, 0x052C, IntPtr.Zero, IntPtr.Zero, 0, 1000, out _); // ask Explorer to create the WorkerW

            IntPtr workerw = IntPtr.Zero;
            IntPtr host = IconHost();
            if (host != IntPtr.Zero && host != progman)
                workerw = FindWindowEx(IntPtr.Zero, host, "WorkerW", null);
            if (workerw == IntPtr.Zero) // Windows 11 24H2+
                workerw = FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);

            SetParent(window, workerw != IntPtr.Zero ? workerw : progman);
            MoveWindow(window, 0, 0, GetSystemMetrics(78), GetSystemMetrics(79), true);
        }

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
            SystemParametersInfo(0x14, 0, sb.ToString(), 0);
        }

        // ---------- Widget layer (just above the icons, below other windows) ----------

        [StructLayout(LayoutKind.Sequential)]
        struct WINDOWPOS { public IntPtr hwnd, hwndInsertAfter; public int x, y, cx, cy; public uint flags; }

        /// <summary>Pins a window right above the desktop icons: it does not come to the front and is hidden from Alt+Tab.</summary>
        public static void PinToDesktop(Window w)
        {
            IntPtr h = new WindowInteropHelper(w).EnsureHandle();
            SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x80); // WS_EX_TOOLWINDOW
            // Owned by the desktop: when "Show desktop" (Win+D / bottom-right corner) brings the desktop forward,
            // owned windows stay visible with it, and they always sit right above the desktop.
            IntPtr desktop = IconHost();
            if (desktop != IntPtr.Zero)
            {
                if (IntPtr.Size == 8) SetWindowLongPtr64(h, -8 /* GWLP_HWNDPARENT */, desktop);
                else SetWindowLong(h, -8, desktop.ToInt32());
            }
            // If Win+D or "minimize all" minimizes the panel, restore it right away
            w.StateChanged += (s, e) => { if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal; };
            HwndSource.FromHwnd(h).AddHook((IntPtr hwnd, int msg, IntPtr wp, IntPtr lp, ref bool handled) =>
            {
                // Tag = "free": while a panel is open (e.g. the pocket) it may go above other windows
                if (msg == 0x46 && !"free".Equals(w.Tag)) // WM_WINDOWPOSCHANGING
                {
                    var pos = (WINDOWPOS)Marshal.PtrToStructure(lp, typeof(WINDOWPOS));
                    IntPtr layer = IconHost();
                    if (layer != IntPtr.Zero)
                    {
                        IntPtr above = GetWindow(layer, 3); // GW_HWNDPREV: the window right above the icon layer
                        if (above == hwnd) pos.flags |= 0x4; // already in place: SWP_NOZORDER
                        else { pos.hwndInsertAfter = above == IntPtr.Zero ? new IntPtr(0) : above; pos.flags &= ~0x4u; }
                        Marshal.StructureToPtr(pos, lp, false);
                    }
                }
                return IntPtr.Zero;
            });
        }

        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);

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
            IntPtr h = new WindowInteropHelper(w).Handle;
            uint front = GetWindowThreadProcessId(GetForegroundWindow(), IntPtr.Zero), us = GetCurrentThreadId();
            if (front != us) AttachThreadInput(us, front, true);
            SetForegroundWindow(h);
            w.Activate();
            if (front != us) AttachThreadInput(us, front, false);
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
