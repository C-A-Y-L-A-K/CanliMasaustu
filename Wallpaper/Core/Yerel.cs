using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Wallpaper.Core
{
    /// <summary>Windows API çağrıları: masaüstü katmanı, z-sırası, simgeler.</summary>
    static class Yerel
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

        // ---------- Video katmanı (simgelerin arkası) ----------

        /// <summary>Masaüstü simgelerini barındıran pencere (SHELLDLL_DefView'in ebeveyni).</summary>
        static IntPtr SimgeKatmani()
        {
            IntPtr bulunan = IntPtr.Zero;
            EnumWindows((h, l) =>
            {
                if (FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero) { bulunan = h; return false; }
                return true;
            }, IntPtr.Zero);
            return bulunan;
        }

        public static void SimgelerinArkasinaKoy(IntPtr pencere)
        {
            IntPtr progman = FindWindow("Progman", null);
            SendMessageTimeout(progman, 0x052C, IntPtr.Zero, IntPtr.Zero, 0, 1000, out _);

            IntPtr workerw = IntPtr.Zero;
            IntPtr host = SimgeKatmani();
            if (host != IntPtr.Zero && host != progman)
                workerw = FindWindowEx(IntPtr.Zero, host, "WorkerW", null);
            if (workerw == IntPtr.Zero) // Windows 11 24H2+
                workerw = FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);

            SetParent(pencere, workerw != IntPtr.Zero ? workerw : progman);
            MoveWindow(pencere, 0, 0, GetSystemMetrics(78), GetSystemMetrics(79), true);
        }

        /// <summary>Windows'un şu anki duvar kağıdı resminin yolu.</summary>
        public static string DuvarKagidiYolu()
        {
            var sb = new StringBuilder(520);
            SystemParametersInfo(0x73, 520, sb, 0);
            string yol = sb.ToString();
            if (File.Exists(yol)) return yol;
            // Bazı durumlarda Windows'un dönüştürülmüş kopyası kullanılır
            string kopya = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Themes\TranscodedWallpaper");
            return File.Exists(kopya) ? kopya : null;
        }

        // ---------- Boşta kalma ve tam ekran uygulama tespiti (ekran koruyucu için) ----------

        [StructLayout(LayoutKind.Sequential)] struct LASTINPUTINFO { public uint cbSize, dwTime; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO i);
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public uint cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint f);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO i);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);

        /// <summary>Son klavye/fare hareketinden bu yana geçen süre.</summary>
        public static TimeSpan BostaGecenSure()
        {
            var i = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO)) };
            if (!GetLastInputInfo(ref i)) return TimeSpan.Zero;
            return TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - i.dwTime));
        }

        /// <summary>
        /// Önde tam ekran bir uygulama var mı (oyun, tam ekran video...)? Varsa ekran koruyucu açılmaz.
        /// (Gamepad kullanımı Windows'ta "boşta değil" sayılmadığı için oyun sırasında bu kontrol önemli.)
        /// </summary>
        public static bool TamEkranUygulamaVar()
        {
            IntPtr fg = GetForegroundWindowPublic();
            if (fg == IntPtr.Zero) return false;
            uint pid; GetWindowThreadProcessId(fg, out pid);
            if (pid == (uint)System.Diagnostics.Process.GetCurrentProcess().Id) return false;
            var sb = new StringBuilder(64); GetClassName(fg, sb, 64);
            string sinif = sb.ToString();
            if (sinif == "WorkerW" || sinif == "Progman" || sinif == "Shell_TrayWnd") return false;
            RECT r; if (!GetWindowRect(fg, out r)) return false;
            var mi = new MONITORINFO { cbSize = (uint)Marshal.SizeOf(typeof(MONITORINFO)) };
            if (!GetMonitorInfo(MonitorFromWindow(fg, 2), ref mi)) return false;
            return r.L <= mi.rcMonitor.L && r.T <= mi.rcMonitor.T && r.R >= mi.rcMonitor.R && r.B >= mi.rcMonitor.B;
        }

        static IntPtr GetForegroundWindowPublic() { return GetForegroundWindow(); }

        /// <summary>Statik duvar kağıdını yeniden çizdirir (uygulama kapanınca).</summary>
        public static void DuvarKagidiniYenile()
        {
            var sb = new StringBuilder(520);
            SystemParametersInfo(0x73, 520, sb, 0);
            SystemParametersInfo(0x14, 0, sb.ToString(), 0);
        }

        // ---------- Widget katmanı (simgelerin hemen üstü, diğer pencerelerin altı) ----------

        [StructLayout(LayoutKind.Sequential)]
        struct WINDOWPOS { public IntPtr hwnd, hwndInsertAfter; public int x, y, cx, cy; public uint flags; }

        /// <summary>Pencereyi masaüstü simgelerinin hemen üstüne sabitler; öne gelmez, Alt+Tab'da görünmez.</summary>
        public static void MasaustuneSabitle(Window w)
        {
            IntPtr h = new WindowInteropHelper(w).EnsureHandle();
            SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x80); // WS_EX_TOOLWINDOW
            // Sahibi masaüstü olsun: "Masaüstünü göster" (Win+D / sağ alt köşe) masaüstünü öne getirdiğinde
            // sahipli pencereler de onunla birlikte görünür kalır; ayrıca hep masaüstünün hemen üstünde dururlar.
            IntPtr masaustu = SimgeKatmani();
            if (masaustu != IntPtr.Zero)
            {
                if (IntPtr.Size == 8) SetWindowLongPtr64(h, -8 /* GWLP_HWNDPARENT */, masaustu);
                else SetWindowLong(h, -8, masaustu.ToInt32());
            }
            // Win+D veya "tümünü küçült" paneli küçültürse hemen geri aç
            w.StateChanged += (s, e) => { if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal; };
            HwndSource.FromHwnd(h).AddHook((IntPtr hwnd, int msg, IntPtr wp, IntPtr lp, ref bool handled) =>
            {
                // Tag = "serbest": panel açıkken (ör. cep) diğer pencerelerin üstüne çıkabilsin
                if (msg == 0x46 && !"serbest".Equals(w.Tag)) // WM_WINDOWPOSCHANGING
                {
                    var pos = (WINDOWPOS)Marshal.PtrToStructure(lp, typeof(WINDOWPOS));
                    IntPtr katman = SimgeKatmani();
                    if (katman != IntPtr.Zero)
                    {
                        IntPtr ust = GetWindow(katman, 3); // GW_HWNDPREV: simge katmanının hemen üstündeki pencere
                        if (ust == hwnd) pos.flags |= 0x4; // zaten doğru yerde: SWP_NOZORDER
                        else { pos.hwndInsertAfter = ust == IntPtr.Zero ? new IntPtr(0) : ust; pos.flags &= ~0x4u; }
                        Marshal.StructureToPtr(pos, lp, false);
                    }
                }
                return IntPtr.Zero;
            });
        }

        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);

        /// <summary>Öne gelmiş (serbest bırakılmış) bir masaüstü penceresini tekrar uygulamaların altına indirir.</summary>
        public static void MasaustuKatmaninaDon(Window w)
        {
            // Z-sırası değişikliği istenir; WM_WINDOWPOSCHANGING kancası onu masaüstünün hemen üstüne yerleştirir
            SetWindowPos(new WindowInteropHelper(w).Handle, new IntPtr(1) /* HWND_BOTTOM */, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 /* NOSIZE|NOMOVE|NOACTIVATE */);
        }

        // ---------- Pencereyi gerçekten öne getirme ----------
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, IntPtr p);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool attach);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);

        /// <summary>
        /// Windows, son tıklamayı almamış bir programın kendini öne almasına izin vermez (Activate sessizce başarısız olur).
        /// Masaüstüne tıklayınca açılan paneller klavye odağını alabilsin diye önde olan pencerenin girdisine geçici olarak bağlanırız.
        /// </summary>
        public static void OneGetir(Window w)
        {
            IntPtr h = new WindowInteropHelper(w).Handle;
            uint onde = GetWindowThreadProcessId(GetForegroundWindow(), IntPtr.Zero), biz = GetCurrentThreadId();
            if (onde != biz) AttachThreadInput(biz, onde, true);
            SetForegroundWindow(h);
            w.Activate();
            if (onde != biz) AttachThreadInput(biz, onde, false);
        }

        // ---------- Dosya simgeleri ----------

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

        public static ImageSource Simge(string yol)
        {
            var info = new SHFILEINFO();
            SHGetFileInfo(yol, 0, ref info, (uint)Marshal.SizeOf(info), 0x100); // SHGFI_ICON | LARGE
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
