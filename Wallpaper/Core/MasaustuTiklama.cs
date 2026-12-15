using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Threading;

namespace Wallpaper.Core
{
    /// <summary>
    /// Fare tıklamalarını arka planda dinler (WH_MOUSE_LL). İki işi var:
    /// 1) Gizli alanlar: masaüstünde pencere AÇMADAN, kullanıcının çizdiği şeklin içine yapılan tıklamayı yakalar
    ///    (tıklama doğrudan masaüstüne yapılmışsa ve altında simge yoksa).
    /// 2) Açık panellere "dışarı tıklandı" haberi verir (panel kapansın mı diye).
    /// </summary>
    static class MasaustuTiklama
    {
        class Alan { public Sekil Sekil; public Action<Rect> Eylem; }

        static readonly List<Alan> Alanlar = new List<Alan>();
        delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);
        static HookProc _proc;
        static IntPtr _kanca;
        static POINT _basNokta;
        static uint _basZaman;
        static bool _basili;
        static readonly int BizimSurec = Process.GetCurrentProcess().Id;

        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct MSLLHOOKSTRUCT { public POINT pt; public uint mouseData, flags, time; public IntPtr extra; }

        [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, HookProc p, IntPtr mod, uint tid);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int c, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string n);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);

        /// <summary>Her sol/sağ tuşa basışta (fiziksel piksel) — açık panellerin "dışarı tıklandı mı" kontrolü için.</summary>
        public static event Action<POINT> FareBasildi;

        public static void Baslat()
        {
            if (_kanca != IntPtr.Zero) return;
            _proc = Kanca;
            _kanca = SetWindowsHookEx(14 /* WH_MOUSE_LL */, _proc, GetModuleHandle(null), 0);
        }

        public static void Durdur()
        {
            if (_kanca != IntPtr.Zero) { UnhookWindowsHookEx(_kanca); _kanca = IntPtr.Zero; }
        }

        public static void Ekle(Sekil oran, Action<Rect> eylem) { Alanlar.Add(new Alan { Sekil = oran, Eylem = eylem }); }
        public static void Temizle() { Alanlar.Clear(); }

        // Her fare olayında çağrılır: çok hızlı dönmeli. Asıl kontrol sonra, arayüz iş parçacığında yapılır.
        static IntPtr Kanca(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                int mesaj = w.ToInt32();
                if (mesaj == 0x0201 || mesaj == 0x0204) // sol / sağ tuş bas
                {
                    var m = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(l, typeof(MSLLHOOKSTRUCT));
                    if (mesaj == 0x0201) { _basNokta = m.pt; _basZaman = m.time; _basili = true; }
                    var nokta = m.pt;
                    if (FareBasildi != null)
                        Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => { if (FareBasildi != null) FareBasildi(nokta); }));
                }
                else if (mesaj == 0x0202 && _basili) // sol tuş bırak
                {
                    _basili = false;
                    var m = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(l, typeof(MSLLHOOKSTRUCT));
                    if (Alanlar.Count > 0 && Math.Abs(m.pt.X - _basNokta.X) <= 5 && Math.Abs(m.pt.Y - _basNokta.Y) <= 5 && m.time - _basZaman < 600)
                    {
                        var nokta = m.pt;
                        Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => Kontrol(nokta)));
                    }
                }
            }
            return CallNextHookEx(_kanca, code, w, l);
        }

        static Point Oran(POINT p)
        {
            double vx = GetSystemMetrics(76), vy = GetSystemMetrics(77), vw = GetSystemMetrics(78), vh = GetSystemMetrics(79);
            return new Point((p.X - vx) / vw, (p.Y - vy) / vh);
        }

        static void Kontrol(POINT p)
        {
            var oran = Oran(p);
            Alan bulunan = null;
            foreach (var a in Alanlar) if (a.Sekil.Icerir(oran)) { bulunan = a; break; }
            if (bulunan == null) return;
            if (!MasaustundeMi(p) || SimgeVarMi(p)) return;
            bulunan.Eylem(Yapilandirma.Ekrana(bulunan.Sekil.Sinir));
        }

        /// <summary>Nokta herhangi bir gizli alanın içinde mi?</summary>
        public static bool AlandaMi(POINT p)
        {
            var oran = Oran(p);
            foreach (var a in Alanlar) if (a.Sekil.Icerir(oran)) return true;
            return false;
        }

        /// <summary>Noktadaki pencere bu programa mı ait (panel, sağ tık menüsü, mesaj kutusu...)?</summary>
        public static bool BizimMi(POINT p)
        {
            uint pid;
            // Kök pencereye bak: gömülü tarayıcının (WebView2) iç pencereleri başka bir sürece aittir
            // ama bizim penceremizin içindedir.
            GetWindowThreadProcessId(GetAncestor(WindowFromPoint(p), 2 /* GA_ROOT */), out pid);
            return pid == BizimSurec;
        }

        static bool MasaustundeMi(POINT p)
        {
            IntPtr kok = GetAncestor(WindowFromPoint(p), 2 /* GA_ROOT */);
            var sb = new StringBuilder(64);
            GetClassName(kok, sb, 64);
            string sinif = sb.ToString();
            return sinif == "WorkerW" || sinif == "Progman";
        }

        /// <summary>Masaüstündeki bir simge mi tıklandı?</summary>
        static bool SimgeVarMi(POINT p)
        {
            try
            {
                var el = AutomationElement.FromPoint(new Point(p.X, p.Y));
                var yuruyucu = TreeWalker.RawViewWalker;
                for (int i = 0; i < 3 && el != null; i++)
                {
                    if (el.Current.ControlType == ControlType.ListItem) return true;
                    if (el.Current.ControlType == ControlType.List) return false;
                    el = yuruyucu.GetParent(el);
                }
            }
            catch { }
            return false;
        }

        /// <summary>
        /// Tıklanan şey bir dosya/klasör mü? (masaüstü simgesi ya da Explorer penceresindeki bir öğe)
        /// Paneller buna bakarak "dosya seçip sürükleyecek" kullanıcıyı ayırt eder ve kapanmaz.
        /// </summary>
        public static bool DosyaOgesiMi(POINT p)
        {
            try
            {
                var el = AutomationElement.FromPoint(new Point(p.X, p.Y));
                if (el == null) return false;
                if (Process.GetProcessById(el.Current.ProcessId).ProcessName.ToLowerInvariant() != "explorer") return false;
                var yuruyucu = TreeWalker.RawViewWalker;
                for (int i = 0; i < 4 && el != null; i++)
                {
                    var t = el.Current.ControlType;
                    if (t == ControlType.ListItem || t == ControlType.DataItem) return true;
                    if (t == ControlType.List || t == ControlType.Window) return false;
                    el = yuruyucu.GetParent(el);
                }
            }
            catch { }
            return false;
        }

        /// <summary>
        /// Paneli "dışarı tıklanınca kapat" davranışına bağlar.
        /// Kapanmaz: panelin kendisine / programın diğer pencerelerine (menüler dahil) / bir gizli alana /
        /// (dosyalardaAcikKal ise) bir dosya veya klasöre tıklanınca.
        /// </summary>
        public static void DisariTiklaninca(Window w, Action kapat, bool dosyalardaAcikKal)
        {
            Action<POINT> dinleyici = p =>
            {
                if (!w.IsVisible || BizimMi(p) || AlandaMi(p)) return;
                if (dosyalardaAcikKal && DosyaOgesiMi(p)) return;
                kapat();
            };
            FareBasildi += dinleyici;
            w.Closed += (s, e) => FareBasildi -= dinleyici;
        }
    }
}
