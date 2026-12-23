using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using LiveDesktop.Core;

namespace LiveDesktop.Widgets
{
    /// <summary>
    /// Side strip. A thin handle sits on the right, left or top screen edge; hovering it slides out
    /// the icon strip (Pins · To-do · Notes · Music), moving away hides it again.
    /// The pages and the music panel are windows of their own that open next to the strip.
    /// Drag the strip's grip to move it along the edge or to another edge.
    ///
    /// The window is a FIXED area along that edge: no click ever moves or resizes it (no flicker).
    /// It has no background, so empty parts pass clicks through to the desktop.
    /// </summary>
    public partial class SidePanel : Window
    {
        enum State { Hidden, Strip, Page, Music }
        enum Edge { Right, Left, Top }

        const double Thick = 58, Gap = 8, PageW = 360, MusicW = 420, HandleLong = 110, HandleThick = 12;
        State _state = State.Hidden;
        Edge _edge = Edge.Right;
        double _ratio;         // position of the strip's centre along the edge (0..1)
        Rect _stripOnScreen;   // where the strip is on screen (pages and music open next to it)
        RadioButton _openButton;
        readonly PagesWindow _pages = new PagesWindow();
        MusicWindow _music;

        readonly DispatcherTimer _openTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        readonly DispatcherTimer _hideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(550) };

        readonly DispatcherTimer _watch = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        bool _hiding;   // the strip is fading out
        int _fadeTurn;  // goes up with every new fade, so the end of a cancelled fade does nothing

        public SidePanel()
        {
            InitializeComponent();
            // The strip never takes the keyboard from the active app; the pages and the music panel do that themselves
            SourceInitialized += (s, e) => { Native.PinToDesktop(this); Native.SetNoActivate(this); };
            _pages.Dismissed += () => { if (_state == State.Page) { _openButton.IsChecked = false; BackToStrip(); } };
            // Files can be dropped on the strip too: they are pinned
            DragEnter += (s, e) => { if (_state != State.Page) OpenPage(PinsButton); };
            Drop += (s, e) => { if (_openButton != PinsButton || _state != State.Page) OpenPage(PinsButton); _pages.AddPins(e); };
            // While a page is open the strip stays above File Explorer together with it
            DesktopClicks.CloseOnOutsideClick(this, () => { }, stayOpenOnFiles: true, isOpen: () => _state == State.Page);

            _ratio = Config.GetNumber("yanpanel.konum", 0.45);
            var k = Storage.Get("yanpanel.kenar");
            _edge = k == "sol" ? Edge.Left : k == "ust" ? Edge.Top : Edge.Right;

            // ---- Open on hover / hide ----
            HandleArea.MouseEnter += (s, e) => { _openTimer.Start(); Handle.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(150))); };
            HandleArea.MouseLeave += (s, e) => { _openTimer.Stop(); Handle.BeginAnimation(OpacityProperty, new DoubleAnimation(0.55, TimeSpan.FromMilliseconds(250))); };
            _openTimer.Tick += (s, e) => { _openTimer.Stop(); if (_state == State.Hidden) ShowStrip(); };
            Strip.MouseEnter += (s, e) => { _hideTimer.Stop(); if (_state == State.Strip && _hiding) ShowStrip(); }; // came back while it was fading out
            MouseLeave += (s, e) => { if (_state == State.Strip) HideSoon(550); };
            _hideTimer.Tick += (s, e) => { _hideTimer.Stop(); if (_state == State.Strip && !_dragging && !MouseOnStrip()) HideStrip(); };
            // Safety net: Windows can move the window (resolution change, monitor asleep) or a "mouse left" message can
            // get lost; the strip must never stay in a wrong place or stuck open.
            _watch.Tick += (s, e) =>
            {
                if (_dragging) return;
                var r = WindowArea();
                if (Math.Abs(Left - r.Left) > 1 || Math.Abs(Top - r.Top) > 1 || Math.Abs(Width - r.Width) > 1 || Math.Abs(Height - r.Height) > 1) FitToEdge();
                if (_state == State.Strip && !_hiding && !_hideTimer.IsEnabled && !MouseOnStrip()) HideStrip();
            };
            _watch.Start();
            HookUpDragging();

            // Re-place when the taskbar moves / the resolution changes
            System.ComponentModel.PropertyChangedEventHandler workAreaChanged = (s, e) => { if (e.PropertyName == "WorkArea") Dispatcher.BeginInvoke(new Action(FitToEdge)); };
            SystemParameters.StaticPropertyChanged += workAreaChanged;
            Closed += (s, e) =>
            {
                SystemParameters.StaticPropertyChanged -= workAreaChanged;
                _openTimer.Stop(); _hideTimer.Stop(); _watch.Stop();
                _pages.Close();
                if (_music != null) _music.Close();
            };

            FitToEdge();
        }

        // ======================= Layout =======================

        static Rect A { get { return SystemParameters.WorkArea; } }
        bool Vertical { get { return _edge != Edge.Top; } }
        static double Clamp(double v, double min, double max) { return max < min ? min : Math.Max(min, Math.Min(v, max)); }
        static void Place(UIElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); }

        double StripLength
        {
            get
            {
                // While hidden (Collapsed) an old measurement (0) stays cached; without invalidating it the strip
                // would appear in the wrong place and then jump.
                var v = Strip.Visibility; Strip.Visibility = Visibility.Visible;
                Strip.InvalidateMeasure();
                Strip.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                double length = Vertical ? Strip.DesiredSize.Height : Strip.DesiredSize.Width; // read BEFORE hiding again (a hidden element measures 0)
                Strip.Visibility = v;
                return length;
            }
        }

        /// <summary>Sets the window's fixed area and the orientation/shape of the parts for the current edge.</summary>
        void FitToEdge()
        {
            bool v = Vertical;
            StripContent.Orientation = v ? Orientation.Vertical : Orientation.Horizontal;
            foreach (var b in new[] { PinsButton, TodoButton, NotesButton, MusicButton })
                b.Margin = v ? new Thickness(0, 3, 0, 3) : new Thickness(3, 0, 3, 0);
            DragGripIcon.Text = v ? "" : ""; // horizontal / vertical grip lines
            DragGrip.Width = v ? 44 : 18; DragGrip.Height = v ? 18 : 44;
            DragGrip.Margin = v ? new Thickness(0, 0, 0, 4) : new Thickness(0, 0, 4, 0);
            Strip.Padding = v ? new Thickness(6, 6, 6, 8) : new Thickness(6, 6, 8, 6);
            Strip.Width = v ? Thick : double.NaN; Strip.Height = v ? double.NaN : Thick;
            switch (_edge)
            {
                case Edge.Right: Strip.CornerRadius = new CornerRadius(14, 0, 0, 14); Strip.BorderThickness = new Thickness(1, 1, 0, 1); break;
                case Edge.Left: Strip.CornerRadius = new CornerRadius(0, 14, 14, 0); Strip.BorderThickness = new Thickness(0, 1, 1, 1); break;
                default: Strip.CornerRadius = new CornerRadius(0, 0, 14, 14); Strip.BorderThickness = new Thickness(1, 0, 1, 1); break;
            }

            HandleArea.Width = v ? HandleThick : HandleLong; HandleArea.Height = v ? HandleLong : HandleThick;
            Handle.Width = v ? 5 : 96; Handle.Height = v ? 96 : 5;
            Handle.HorizontalAlignment = _edge == Edge.Left ? HorizontalAlignment.Left : _edge == Edge.Right ? HorizontalAlignment.Right : HorizontalAlignment.Center;
            Handle.VerticalAlignment = _edge == Edge.Top ? VerticalAlignment.Top : VerticalAlignment.Center;
            Handle.Margin = _edge == Edge.Right ? new Thickness(0, 0, 2, 0) : _edge == Edge.Left ? new Thickness(2, 0, 0, 0) : new Thickness(0, 2, 0, 0);

            var area = WindowArea();
            Width = area.Width; Height = area.Height; Left = area.Left; Top = area.Top;
            Arrange();
            if (_pages.IsOpen) _pages.KeepOnScreen();
        }

        /// <summary>The window's place: a fixed area along the edge.</summary>
        Rect WindowArea()
        {
            var a = A;
            if (!Vertical) return new Rect(a.Left, a.Top, a.Width, Thick);
            return new Rect(_edge == Edge.Right ? a.Right - Thick : a.Left, a.Top, Thick, a.Height);
        }

        /// <summary>Positions the handle and the strip inside the window for the current state (the window does not move).</summary>
        void Arrange()
        {
            double W = Width, H = Height;
            bool v = Vertical;
            double length = v ? H : W;
            double centre = _ratio * length;

            // The strip first; the handle is aligned to the strip's exact centre (so hovering opens the strip right there)
            double L = StripLength;
            double s = Clamp(centre - L / 2, 8, length - L - 8);
            double t = Clamp(s + L / 2 - HandleLong / 2, 0, length - HandleLong);

            HandleArea.Visibility = _state == State.Hidden ? Visibility.Visible : Visibility.Collapsed;
            if (v) Place(HandleArea, _edge == Edge.Right ? W - HandleThick : 0, t); else Place(HandleArea, t, 0);

            Strip.Visibility = _state == State.Hidden ? Visibility.Collapsed : Visibility.Visible;
            double sx = v ? 0 : s, sy = v ? s : 0;
            Place(Strip, sx, sy);
            _stripOnScreen = v ? new Rect(Left + sx, Top + sy, Thick, L) : new Rect(Left + sx, Top + sy, L, Thick);

            if (_state == State.Music && _music != null) _music.SetBounds(Beside(MusicW, 660, 620));
        }

        /// <summary>The place right next to the strip for a page or the music panel (height on a side edge / on the top edge).</summary>
        Rect Beside(double w, double heightAtSide, double heightAtTop)
        {
            var a = A; var r = _stripOnScreen;
            double h = Math.Min(heightAtSide, a.Height - 40);
            if (!Vertical)
            {
                h = Math.Min(heightAtTop, a.Bottom - r.Bottom - Gap - 20);
                return new Rect(Clamp(r.Left + r.Width / 2 - w / 2, a.Left + 20, a.Right - w - 20), r.Bottom + Gap, w, h);
            }
            double y = Clamp(r.Top + r.Height / 2 - h / 2, a.Top + 20, a.Bottom - h - 20);
            return _edge == Edge.Right ? new Rect(r.Left - Gap - w, y, w, h) : new Rect(r.Right + Gap, y, w, h);
        }

        void ShowStrip(State state = State.Strip)
        {
            _fadeTurn++; _hiding = false;
            _hideTimer.Stop();
            _state = state;
            Arrange();
            Animations.Fade(Strip, true, 170);
        }

        /// <summary>Hides the strip after a moment, unless the mouse is on it by then.</summary>
        void HideSoon(double ms)
        {
            _hideTimer.Stop();
            _hideTimer.Interval = TimeSpan.FromMilliseconds(ms);
            _hideTimer.Start();
        }

        /// <summary>
        /// Is the mouse really on the strip? IsMouseOver can be out of date (no "mouse left" message arrives when
        /// another window comes over the strip), so the actual cursor position is used.
        /// </summary>
        bool MouseOnStrip()
        {
            var p = System.Windows.Forms.Control.MousePosition;
            return _stripOnScreen.Contains(MouseOnScreen()) && DesktopClicks.IsOurs(new DesktopClicks.POINT { X = p.X, Y = p.Y });
        }

        void HideStrip()
        {
            if (_hiding) return;
            _hiding = true;
            int turn = ++_fadeTurn;
            Animations.Fade(Strip, false, 160, () =>
            {
                if (turn != _fadeTurn) return; // something was opened meanwhile
                _hiding = false;
                _state = State.Hidden;
                Arrange();
            });
        }

        /// <summary>The strip with something open next to it: it comes above the apps too, but without the keyboard.</summary>
        void ShowStripInFront(State state)
        {
            Tag = "free";
            ShowStrip(state);
            Native.RaiseWithoutFocus(this);
        }

        /// <summary>Opens a page from the strip (clicking the same page again closes it).</summary>
        void OpenPage(RadioButton button)
        {
            if (_state == State.Page && _openButton == button) { _pages.Dismiss(); return; }
            var before = _state;
            _openButton = button;
            button.IsChecked = true;
            ShowStripInFront(State.Page);
            if (before == State.Music) CloseMusic();
            _pages.ShowPage(button == TodoButton ? PagesWindow.Page.Todo : button == NotesButton ? PagesWindow.Page.Notes : PagesWindow.Page.Pins,
                            (string)button.Content, Beside(PageW, 600, 560));
        }

        /// <summary>
        /// Nothing is open any more: the window goes back below the apps. The strip stays a moment, so closing a page
        /// does not make everything vanish at once.
        /// </summary>
        void BackToStrip()
        {
            _state = State.Strip;
            Tag = null;
            Native.SendToDesktopLayer(this);
            Arrange();
            HideSoon(1200);
        }

        void Strip_Click(object s, RoutedEventArgs e) { OpenPage((RadioButton)s); }

        /// <summary>From the tray menu: open/close the strip with the pins page.</summary>
        public void TogglePins()
        {
            if (_state == State.Page) _pages.Dismiss();
            else OpenPage(PinsButton);
        }

        // ======================= Music (a panel attached to the strip) =======================

        void Music_Click(object s, RoutedEventArgs e) { ToggleMusic(); }

        /// <summary>
        /// The music panel is attached to the strip: it opens next to it and moves with it.
        /// It does not close on outside clicks; ✕, Esc or the music icon close it (the music keeps playing).
        /// </summary>
        public void ToggleMusic()
        {
            if (_state == State.Music) { CloseMusic(); BackToStrip(); return; }
            if (_music == null)
            {
                _music = new MusicWindow();
                _music.Dismissed += () => { if (_state == State.Music) { CloseMusic(); BackToStrip(); } };
            }
            var before = _state;
            MusicButton.IsChecked = true;
            ShowStripInFront(State.Music); // also places the music panel next to the strip
            if (before == State.Page) { _openButton.IsChecked = false; _pages.Dismiss(); }
            _music.Open();
        }

        void CloseMusic()
        {
            if (_state == State.Music) _state = State.Strip; // first: Dismiss raises Dismissed, which would come back here
            MusicButton.IsChecked = false;
            _music.Dismiss();
        }

        // ======================= Dragging (along the edge or to another edge) =======================

        bool _dragging;

        Point MouseOnScreen()
        {
            var p = System.Windows.Forms.Control.MousePosition;
            var dpi = VisualTreeHelper.GetDpi(this);
            return new Point(p.X / dpi.DpiScaleX, p.Y / dpi.DpiScaleY);
        }

        void HookUpDragging()
        {
            double grabOffset = 0; // distance between the grabbed point and the strip centre (along the edge)
            DragGrip.MouseLeftButtonDown += (s, e) =>
            {
                _pages.Dismiss();
                var p = MouseOnScreen();
                grabOffset = Vertical ? (_stripOnScreen.Top + _stripOnScreen.Height / 2 - p.Y) : (_stripOnScreen.Left + _stripOnScreen.Width / 2 - p.X);
                _dragging = DragGrip.CaptureMouse();
                e.Handled = true;
            };
            DragGrip.MouseMove += (s, e) =>
            {
                if (!_dragging) return;
                var p = MouseOnScreen(); var a = A;
                // The edge closest to the mouse (right / left / top)
                double dLeft = p.X - a.Left, dRight = a.Right - p.X, dTop = p.Y - a.Top;
                var edge = dTop < Math.Min(dLeft, dRight) ? Edge.Top : dLeft < dRight ? Edge.Left : Edge.Right;
                if (edge != _edge)
                {
                    _edge = edge;
                    FitToEdge();
                    grabOffset = StripLength / 2 - 9; // the grip is at the start of the strip
                }
                double length = Vertical ? a.Height : a.Width;
                double pos = Vertical ? p.Y - a.Top : p.X - a.Left;
                _ratio = Clamp((pos + grabOffset) / length, 0, 1);
                Arrange();
            };
            DragGrip.MouseLeftButtonUp += (s, e) =>
            {
                if (!_dragging) return;
                _dragging = false;
                DragGrip.ReleaseMouseCapture();
                SavePosition();
            };
            // The drag was cut short (another window took the mouse): without this the strip stayed "being dragged"
            DragGrip.LostMouseCapture += (s, e) =>
            {
                if (!_dragging) return;
                _dragging = false;
                SavePosition();
            };
        }

        void SavePosition()
        {
            Storage.Set("yanpanel.konum", _ratio.ToString(CultureInfo.InvariantCulture));
            Storage.Set("yanpanel.kenar", _edge == Edge.Left ? "sol" : _edge == Edge.Top ? "ust" : "sag");
            if (_state == State.Strip) HideSoon(550);
        }
    }
}
