using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Threading;

namespace LiveDesktop.Core
{
    /// <summary>
    /// Listens to mouse clicks in the background (WH_MOUSE_LL). Two jobs:
    /// 1) Hidden hotspots: catches clicks inside the shapes the user drew on the desktop WITHOUT putting any window
    ///    there (only when the click went straight to the desktop and there is no icon under it).
    /// 2) Tells open panels that the user clicked somewhere else (so they can close).
    /// </summary>
    static class DesktopClicks
    {
        class Hotspot { public Shape Shape; public Action<Rect> Action; }

        static readonly List<Hotspot> Hotspots = new List<Hotspot>();
        delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);
        static HookProc _proc;
        static IntPtr _hook;
        static POINT _downPoint;
        static uint _downTime;
        static bool _isDown;
        static readonly int OurProcess = Process.GetCurrentProcess().Id;

        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct MSLLHOOKSTRUCT { public POINT pt; public uint mouseData, flags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr hwnd; public uint message; public IntPtr w, l; public uint time; public POINT pt; }

        [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, HookProc p, IntPtr mod, uint tid);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int c, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string n);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern int GetMessage(out MSG m, IntPtr h, uint min, uint max);
        [DllImport("user32.dll")] static extern bool PostThreadMessage(uint tid, uint msg, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();

        /// <summary>
        /// Raised when a left/right button is released: where it was pressed and where it was released (physical pixels).
        /// Used for the "clicked outside?" checks: deciding at release time tells a click apart from a drag.
        /// </summary>
        public static event Action<POINT, POINT> Released;

        /// <summary>Raised when a left/right button is pressed (physical pixels).</summary>
        public static event Action<POINT> Pressed;
        static POINT _pressPoint;

        static Dispatcher _ui;
        static uint _hookThread;

        /// <summary>
        /// The hook lives on its own thread with its own message loop. On the UI thread, a moment of UI work (a big
        /// folder, a heavy animation...) could make Windows silently remove the hook as "not responding", and the
        /// hidden hotspots would stop working.
        /// </summary>
        public static void Start()
        {
            if (_hookThread != 0) return;
            _ui = Dispatcher.CurrentDispatcher;
            _proc = HookCallback;
            using (var ready = new System.Threading.ManualResetEventSlim())
            {
                var t = new System.Threading.Thread(() =>
                {
                    _hookThread = GetCurrentThreadId();
                    _hook = SetWindowsHookEx(14 /* WH_MOUSE_LL */, _proc, GetModuleHandle(null), 0);
                    ready.Set();
                    MSG m;
                    while (GetMessage(out m, IntPtr.Zero, 0, 0) > 0) { } // the hook is called from this loop
                    if (_hook != IntPtr.Zero) { UnhookWindowsHookEx(_hook); _hook = IntPtr.Zero; }
                }) { IsBackground = true, Name = "Mouse hook" };
                t.Start();
                ready.Wait(3000);
            }
        }

        public static void Stop()
        {
            if (_hookThread != 0) { PostThreadMessage(_hookThread, 0x0012 /* WM_QUIT */, IntPtr.Zero, IntPtr.Zero); _hookThread = 0; }
        }

        // The list only changes on the UI thread; the hook thread only asks "are there any hotspots?"
        static volatile int _hotspotCount;
        public static void Add(Shape ratio, Action<Rect> action) { Hotspots.Add(new Hotspot { Shape = ratio, Action = action }); _hotspotCount = Hotspots.Count; }
        public static void Clear() { Hotspots.Clear(); _hotspotCount = 0; }

        // Called for every mouse event: must return fast. The real check runs later on the UI thread.
        static IntPtr HookCallback(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                int msg = w.ToInt32();
                if (msg == 0x0201 || msg == 0x0204) // left / right button down
                {
                    var m = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(l, typeof(MSLLHOOKSTRUCT));
                    if (msg == 0x0201) { _downPoint = m.pt; _downTime = m.time; _isDown = true; }
                    _pressPoint = m.pt;
                    var point = m.pt;
                    if (Pressed != null) _ui.BeginInvoke(DispatcherPriority.Input, new Action(() => { if (Pressed != null) Pressed(point); }));
                }
                else if (msg == 0x0205) // right button up
                    RaiseReleased(l);
                else if (msg == 0x0202) // left button up
                {
                    RaiseReleased(l);
                    if (!_isDown) return CallNextHookEx(_hook, code, w, l);
                    _isDown = false;
                    var m = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(l, typeof(MSLLHOOKSTRUCT));
                    if (_hotspotCount > 0 && Math.Abs(m.pt.X - _downPoint.X) <= 5 && Math.Abs(m.pt.Y - _downPoint.Y) <= 5 && m.time - _downTime < 600)
                    {
                        var point = m.pt;
                        _ui.BeginInvoke(DispatcherPriority.Background, new Action(() => CheckClick(point)));
                    }
                }
            }
            return CallNextHookEx(_hook, code, w, l);
        }

        static void RaiseReleased(IntPtr l)
        {
            if (Released == null) return;
            var m = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(l, typeof(MSLLHOOKSTRUCT));
            POINT down = _pressPoint, up = m.pt;
            _ui.BeginInvoke(DispatcherPriority.Input, new Action(() => { if (Released != null) Released(down, up); }));
        }

        static Point Ratio(POINT p)
        {
            double vx = GetSystemMetrics(76), vy = GetSystemMetrics(77), vw = GetSystemMetrics(78), vh = GetSystemMetrics(79);
            return new Point((p.X - vx) / vw, (p.Y - vy) / vh);
        }

        static void CheckClick(POINT p)
        {
            var ratio = Ratio(p);
            Hotspot found = null;
            foreach (var h in Hotspots) if (h.Shape.Contains(ratio)) { found = h; break; }
            if (found == null) return;
            if (!IsOnDesktop(p) || IsIconAt(p)) return;
            found.Action(Config.ToScreen(found.Shape.Bounds));
        }

        /// <summary>Is the point inside any hidden hotspot?</summary>
        public static bool IsInHotspot(POINT p)
        {
            var ratio = Ratio(p);
            foreach (var h in Hotspots) if (h.Shape.Contains(ratio)) return true;
            return false;
        }

        /// <summary>Does the window at this point belong to this program (panel, context menu, message box...)?</summary>
        public static bool IsOurs(POINT p)
        {
            uint pid;
            // Look at the root window: the embedded browser's (WebView2) inner windows belong to another process
            // but sit inside our window.
            GetWindowThreadProcessId(GetAncestor(WindowFromPoint(p), 2 /* GA_ROOT */), out pid);
            return pid == OurProcess;
        }

        static string RootClassAt(POINT p)
        {
            IntPtr root = GetAncestor(WindowFromPoint(p), 2 /* GA_ROOT */);
            var sb = new StringBuilder(64);
            GetClassName(root, sb, 64);
            return sb.ToString();
        }

        static bool IsOnDesktop(POINT p)
        {
            string cls = RootClassAt(p);
            return cls == "WorkerW" || cls == "Progman";
        }

        /// <summary>Is the point inside a File Explorer window?</summary>
        static bool IsInFileExplorer(POINT p)
        {
            string cls = RootClassAt(p);
            return cls == "CabinetWClass" || cls == "ExploreWClass";
        }

        /// <summary>Was a desktop icon clicked?</summary>
        static bool IsIconAt(POINT p)
        {
            try
            {
                var el = AutomationElement.FromPoint(new Point(p.X, p.Y));
                var walker = TreeWalker.RawViewWalker;
                for (int i = 0; i < 3 && el != null; i++)
                {
                    if (el.Current.ControlType == ControlType.ListItem) return true;
                    if (el.Current.ControlType == ControlType.List) return false;
                    el = walker.GetParent(el);
                }
            }
            catch { }
            return false;
        }

        /// <summary>
        /// Is the clicked thing a file/folder (a desktop icon or an item in an Explorer window)?
        /// Panels use this to stay open for a user who is about to drag a file into them.
        /// </summary>
        public static bool IsFileItem(POINT p)
        {
            try
            {
                var el = AutomationElement.FromPoint(new Point(p.X, p.Y));
                if (el == null) return false;
                using (var proc = Process.GetProcessById(el.Current.ProcessId))
                    if (!string.Equals(proc.ProcessName, "explorer", StringComparison.OrdinalIgnoreCase)) return false;
                var walker = TreeWalker.RawViewWalker;
                for (int i = 0; i < 4 && el != null; i++)
                {
                    var t = el.Current.ControlType;
                    if (t == ControlType.ListItem || t == ControlType.DataItem) return true;
                    if (t == ControlType.List || t == ControlType.Window) return false;
                    el = walker.GetParent(el);
                }
            }
            catch { }
            return false;
        }

        /// <summary>
        /// Makes a panel close when the user clicks outside it. It stays open for clicks on itself, on the program's
        /// other windows (menus included) and on a hidden hotspot. With stayOpenOnFiles it also stays open while the
        /// user picks a file to drop into it: a click on a file or folder (desktop icon or File Explorer item), or a
        /// drag that started outside. Any other click (also an empty spot in File Explorer) closes it.
        /// The panel is not "always on top": a press in File Explorer brings Explorer forward, so the panel is put
        /// back above it right after (without taking the keyboard), and stays visible while the file is dragged.
        /// </summary>
        /// <remarks>
        /// Decided when the button is RELEASED, not when it is pressed. At the press, Explorer is busy starting a
        /// possible drag, so asking it what was clicked could fail and the panel would close in the user's face.
        /// </remarks>
        public static void CloseOnOutsideClick(Window w, Action close, bool stayOpenOnFiles, Func<bool> isOpen = null)
        {
            if (isOpen == null) isOpen = () => w.IsVisible; // the side strip's window is always visible, so it says itself
            // Decided at the press: the click that opened the panel (tray menu, hotspot) must not close it again, and a
            // panel being dragged is no longer under the point where it was pressed.
            bool pressedOutside = false;
            Action<POINT> remember = p => pressedOutside = isOpen() && !IsOurs(p) && !IsInHotspot(p);
            Pressed += remember;
            w.Closed += (s, e) => Pressed -= remember;
            Action<POINT, POINT> listener = (down, up) =>
            {
                if (!pressedOutside || !isOpen()) return;
                if (stayOpenOnFiles)
                {
                    bool dragged = Math.Abs(up.X - down.X) > 4 || Math.Abs(up.Y - down.Y) > 4;
                    if (dragged || IsFileItem(down)) { Native.RaiseWithoutFocus(w); return; }
                }
                close();
            };
            Released += listener;
            w.Closed += (s, e) => Released -= listener;
            if (!stayOpenOnFiles) return;

            // Pressing in File Explorer brings it forward over the panel; put the panel back on top a moment later
            var raise = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
            raise.Tick += (s, e) => { raise.Stop(); if (isOpen()) Native.RaiseWithoutFocus(w); };
            Action<POINT> pressed = p =>
            {
                if (isOpen() && !IsOurs(p) && IsInFileExplorer(p)) { raise.Stop(); raise.Start(); }
            };
            Pressed += pressed;
            w.Closed += (s, e) => { Pressed -= pressed; raise.Stop(); };
        }
    }
}
