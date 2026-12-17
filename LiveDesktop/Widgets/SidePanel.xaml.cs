using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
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
    /// Drag the strip's grip to move it along the edge or to another edge.
    ///
    /// The window is a FIXED area along that edge: no click ever moves or resizes it (no flicker).
    /// It has no background, so empty parts pass clicks through to the desktop.
    /// </summary>
    public partial class SidePanel : Window
    {
        enum State { Hidden, Strip, Panel, Music }
        enum Edge { Right, Left, Top }

        const double Thick = 58, Gap = 8, PanelW = 360, MusicW = 420, HandleLong = 110, HandleThick = 12;
        State _state = State.Hidden;
        Edge _edge = Edge.Right;
        double _ratio;         // position of the strip's centre along the edge (0..1)
        Rect _stripOnScreen;   // where the strip is on screen (the music panel opens next to it)
        RadioButton _openButton;
        MusicWindow _music;

        readonly DispatcherTimer _openTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        readonly DispatcherTimer _hideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(550) };

        readonly ObservableCollection<Item> _pins = new ObservableCollection<Item>();
        readonly ObservableCollection<TodoItem> _todos = new ObservableCollection<TodoItem>();
        readonly DispatcherTimer _notesTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };

        public SidePanel()
        {
            InitializeComponent();
            // The strip never takes the keyboard from the active app; only an open page (notes, to-do) does
            SourceInitialized += (s, e) => { Native.PinToDesktop(this); Native.SetNoActivate(this, true); };
            KeyDown += (s, e) => { if (e.Key == Key.Escape) { if (_state == State.Music) HideMusic(true); else ClosePanel(); } };
            Drop += Dropped;
            DragEnter += (s, e) => { if (_state != State.Panel) { if (_state == State.Hidden) ShowStrip(); OpenPage(PinsButton); } };
            // Note: the music panel does NOT close on outside clicks (only the Pins/To-do/Notes panel does).
            // A click elsewhere closes the panel; a click on a file/folder keeps it open (so it can be dragged in and pinned).
            DesktopClicks.CloseOnOutsideClick(this, () => { if (_state == State.Panel) ClosePanel(); }, stayOpenOnFiles: true);

            _ratio = Config.GetNumber("yanpanel.konum", 0.45);
            var k = Storage.Get("yanpanel.kenar");
            _edge = k == "sol" ? Edge.Left : k == "ust" ? Edge.Top : Edge.Right;

            // ---- Open on hover / hide ----
            HandleArea.MouseEnter += (s, e) => { _openTimer.Start(); Handle.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(150))); };
            HandleArea.MouseLeave += (s, e) => { _openTimer.Stop(); Handle.BeginAnimation(OpacityProperty, new DoubleAnimation(0.55, TimeSpan.FromMilliseconds(250))); };
            _openTimer.Tick += (s, e) => { _openTimer.Stop(); if (_state == State.Hidden) ShowStrip(); };
            Strip.MouseEnter += (s, e) => _hideTimer.Stop();
            Panel.MouseEnter += (s, e) => _hideTimer.Stop();
            MouseLeave += (s, e) => { if (_state == State.Strip) _hideTimer.Start(); };
            _hideTimer.Tick += (s, e) => { _hideTimer.Stop(); if (_state == State.Strip && !Strip.IsMouseOver && !_dragging) HideStrip(); };
            HookUpDragging();

            // ---- Data ----
            foreach (var path in Storage.LoadPins()) _pins.Add(Item.Create(path));
            PinList.ItemsSource = _pins;
            _pins.CollectionChanged += (s, e) => { Storage.SavePins(_pins.Select(p => p.FilePath)); UpdatePinsEmpty(); };
            UpdatePinsEmpty();

            foreach (var t in Notes.LoadTodos()) AddTodo(t);
            TodoList.ItemsSource = _todos;
            _todos.CollectionChanged += (s, e) => SaveTodos();
            UpdateTodoCount();

            NotesBox.Text = Notes.Text;
            _notesTimer.Tick += (s, e) =>
            {
                _notesTimer.Stop();
                if (Notes.Save(NotesBox.Text)) NotesStatus.Text = Lang.T("✓ Kaydedildi", "✓ Saved");
                else { NotesStatus.Text = Lang.T("⚠ Kaydedilemedi, tekrar denenecek", "⚠ Not saved, retrying"); _notesTimer.Start(); }
            };

            // Re-place when the taskbar moves / the resolution changes
            System.ComponentModel.PropertyChangedEventHandler workAreaChanged = (s, e) => { if (e.PropertyName == "WorkArea") Dispatcher.BeginInvoke(new Action(FitToEdge)); };
            SystemParameters.StaticPropertyChanged += workAreaChanged;
            Closed += (s, e) =>
            {
                SystemParameters.StaticPropertyChanged -= workAreaChanged;
                _openTimer.Stop(); _hideTimer.Stop();
                if (_notesTimer.IsEnabled) { _notesTimer.Stop(); Notes.Save(NotesBox.Text); }
                if (_music != null) _music.Close();
            };

            FitToEdge();
        }

        // ======================= Layout =======================

        static Rect A { get { return SystemParameters.WorkArea; } }
        bool Vertical { get { return _edge != Edge.Top; } }
        double PanelH { get { return Vertical ? Math.Min(600, A.Height - 40) : Math.Min(560, A.Height - Thick - Gap - 20); } }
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
            var a = A;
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
            Panel.Height = PanelH;

            // Window: a fixed area along the edge
            if (v) { Width = Thick + Gap + PanelW; Height = a.Height; Top = a.Top; Left = _edge == Edge.Right ? a.Right - Width : a.Left; }
            else { Width = a.Width; Height = Thick + Gap + PanelH; Left = a.Left; Top = a.Top; }
            Arrange();
        }

        /// <summary>Positions the handle, strip and panel inside the window for the current state (the window does not move).</summary>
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
            double sx = v ? (_edge == Edge.Right ? W - Thick : 0) : s, sy = v ? s : 0;
            Place(Strip, sx, sy);
            _stripOnScreen = v ? new Rect(Left + sx, Top + sy, Thick, L) : new Rect(Left + sx, Top + sy, L, Thick);

            Panel.Visibility = _state == State.Panel ? Visibility.Visible : Visibility.Collapsed;
            if (_state == State.Panel)
            {
                double ph = PanelH;
                Panel.Height = ph;
                if (v) Place(Panel, _edge == Edge.Right ? W - Thick - Gap - PanelW : Thick + Gap, Clamp(s + L / 2 - ph / 2, 20, H - ph - 20));
                else Place(Panel, Clamp(s + L / 2 - PanelW / 2, 20, W - PanelW - 20), Thick + Gap);
            }
            if (_state == State.Music && _music != null) _music.SetBounds(MusicBounds());
        }

        /// <summary>Where the music panel goes on screen: right next to the strip, like the other panels.</summary>
        Rect MusicBounds()
        {
            var a = A; var r = _stripOnScreen;
            double w = MusicW, h = Math.Min(660, a.Height - 40);
            if (!Vertical)
            {
                h = Math.Min(620, a.Bottom - r.Bottom - Gap - 20);
                return new Rect(Clamp(r.Left + r.Width / 2 - w / 2, a.Left + 20, a.Right - w - 20), r.Bottom + Gap, w, h);
            }
            double y = Clamp(r.Top + r.Height / 2 - h / 2, a.Top + 20, a.Bottom - h - 20);
            return _edge == Edge.Right ? new Rect(r.Left - Gap - w, y, w, h) : new Rect(r.Right + Gap, y, w, h);
        }

        /// <summary>Appears/disappears in place (no sliding): opacity only.</summary>
        static void Fade(UIElement e, bool show, double ms, Action done = null)
        {
            var a = new DoubleAnimation(show ? 0 : e.Opacity, show ? 1 : 0, TimeSpan.FromMilliseconds(ms));
            if (done != null) a.Completed += (s, ev) => done();
            e.BeginAnimation(OpacityProperty, a);
        }

        void ShowStrip()
        {
            _state = State.Strip;
            Arrange();
            Fade(Strip, true, 170);
        }

        void HideStrip()
        {
            Fade(Strip, false, 160, () =>
            {
                if (_state != State.Strip) return;
                _state = State.Hidden;
                Arrange();
                Strip.BeginAnimation(OpacityProperty, null);
                Strip.Opacity = 1;
            });
        }

        /// <summary>Opens a page from the strip (clicking the same page again closes it).</summary>
        void OpenPage(RadioButton button)
        {
            if (_state == State.Panel && _openButton == button) { ClosePanel(); return; }
            if (_state == State.Music) HideMusic(false);
            bool opening = _state != State.Panel;
            _openButton = button;
            button.IsChecked = true;

            FrameworkElement page = button == TodoButton ? TodoPage : button == NotesButton ? (FrameworkElement)NotesPage : PinsPage;
            foreach (var p in new FrameworkElement[] { PinsPage, TodoPage, NotesPage }) p.Visibility = p == page ? Visibility.Visible : Visibility.Collapsed;
            PanelIcon.Text = (string)button.Content;
            PanelTitle.Text = button == TodoButton ? Lang.T("Yapılacaklar", "To-do") : button == NotesButton ? Lang.T("Notlar", "Notes") : Lang.T("Pinler", "Pins");

            _state = State.Panel;
            _hideTimer.Stop();
            Tag = "free"; // while open it behaves like a normal window (can take keyboard focus)
            Native.SetNoActivate(this, false);
            Arrange();
            Strip.BeginAnimation(OpacityProperty, null); Strip.Opacity = 1;
            Native.BringToFront(this);

            if (opening) Fade(Panel, true, 200);
            page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)));

            if (page == PinsPage) Animations.Stagger(PinList);
            if (page == NotesPage) NotesBox.Focus();
            if (page == TodoPage) NewTodo.Focus();
        }

        void ClosePanel()
        {
            if (_state != State.Panel) return;
            if (_openButton != null) _openButton.IsChecked = false;
            _openButton = null;
            Native.GiveBackFocus(this);
            Fade(Panel, false, 160, () =>
            {
                if (_state != State.Panel || _openButton != null) return;
                _state = State.Strip;
                Native.SetNoActivate(this, true);
                Tag = null;
                Native.SendToDesktopLayer(this); // back below the apps
                Arrange();
                if (!Strip.IsMouseOver) HideStrip();
            });
        }

        void Close_Click(object s, RoutedEventArgs e) { ClosePanel(); }
        void Strip_Click(object s, RoutedEventArgs e) { OpenPage((RadioButton)s); }

        /// <summary>From the tray menu: open/close the strip with the pins page.</summary>
        public void TogglePins()
        {
            if (_state == State.Panel) ClosePanel();
            else { if (_state == State.Hidden) ShowStrip(); OpenPage(PinsButton); }
        }

        // ======================= Music (a panel attached to the strip) =======================

        void Music_Click(object s, RoutedEventArgs e) { ToggleMusic(); }

        /// <summary>
        /// The music panel is attached to the strip: it opens next to it and moves with it.
        /// It does not close on outside clicks; ✕, Esc or the music icon close it (the music keeps playing).
        /// </summary>
        public void ToggleMusic()
        {
            if (_state == State.Music) { HideMusic(true); return; }
            if (_music == null)
            {
                _music = new MusicWindow();
                _music.Dismissed += () => { if (_state == State.Music) HideMusic(true); };
            }
            if (_state == State.Panel)
            {
                if (_openButton != null) _openButton.IsChecked = false;
                _openButton = null;
                Panel.BeginAnimation(OpacityProperty, null);
            }
            _state = State.Music;
            _hideTimer.Stop();
            MusicButton.IsChecked = true;
            Native.SetNoActivate(this, false);
            Tag = "free";
            Arrange(); // strip visible + the music panel placed next to it
            Strip.BeginAnimation(OpacityProperty, null); Strip.Opacity = 1;
            Native.BringToFront(this);
            _music.Open();
        }

        void HideMusic(bool stripToo)
        {
            MusicButton.IsChecked = false;
            if (_music != null) _music.Dismiss();
            if (_state != State.Music) return;
            _state = State.Strip;
            if (!stripToo) return;
            Native.GiveBackFocus(this);
            Native.SetNoActivate(this, true);
            Tag = null;
            Native.SendToDesktopLayer(this);
            Arrange();
            if (!Strip.IsMouseOver) HideStrip();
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
                if (_state == State.Panel) ClosePanel();
                var p = MouseOnScreen();
                grabOffset = Vertical ? (_stripOnScreen.Top + _stripOnScreen.Height / 2 - p.Y) : (_stripOnScreen.Left + _stripOnScreen.Width / 2 - p.X);
                _dragging = true;
                DragGrip.CaptureMouse();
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
                Storage.Set("yanpanel.konum", _ratio.ToString(CultureInfo.InvariantCulture));
                Storage.Set("yanpanel.kenar", _edge == Edge.Left ? "sol" : _edge == Edge.Top ? "ust" : "sag");
            };
        }

        // ======================= Pins =======================

        void UpdatePinsEmpty() { PinsEmpty.Visibility = _pins.Count == 0 ? Visibility.Visible : Visibility.Collapsed; }

        void Dropped(object sender, DragEventArgs e)
        {
            var paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths == null) return;
            OpenPage(PinsButton);
            foreach (var path in paths)
                if (!_pins.Any(p => string.Equals(p.FilePath, path, StringComparison.OrdinalIgnoreCase)))
                    _pins.Add(Item.Create(path));
        }

        Item SelectedPin { get { return PinList.SelectedItem as Item; } }

        void Pin_Click(object s, MouseButtonEventArgs e)
        {
            var item = (e.OriginalSource as FrameworkElement)?.DataContext as Item;
            if (item != null) item.Open();
        }

        void PinOpen_Click(object s, RoutedEventArgs e) { if (SelectedPin != null) SelectedPin.Open(); }
        void PinRemove_Click(object s, RoutedEventArgs e) { if (SelectedPin != null) _pins.Remove(SelectedPin); }
        void PinLeft_Click(object s, RoutedEventArgs e) { MovePin(-1); }
        void PinRight_Click(object s, RoutedEventArgs e) { MovePin(1); }

        void PinLocation_Click(object s, RoutedEventArgs e)
        {
            if (SelectedPin != null && (File.Exists(SelectedPin.FilePath) || Directory.Exists(SelectedPin.FilePath)))
                System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + SelectedPin.FilePath + "\"");
        }

        void MovePin(int direction)
        {
            if (SelectedPin == null) return;
            int i = _pins.IndexOf(SelectedPin), j = i + direction;
            if (j >= 0 && j < _pins.Count) _pins.Move(i, j);
        }

        // ======================= To-do =======================

        void AddTodo(TodoItem t)
        {
            t.PropertyChanged += (s, e) => SaveTodos();
            _todos.Add(t);
        }

        void SaveTodos() { Notes.SaveTodos(_todos); UpdateTodoCount(); }

        void UpdateTodoCount()
        {
            int done = _todos.Count(g => g.Done);
            TodoCount.Text = _todos.Count == 0 ? Lang.T("Liste boş", "The list is empty")
                                               : Lang.T(done + " / " + _todos.Count + " tamamlandı", done + " / " + _todos.Count + " done");
            TodoProgress.BeginAnimation(System.Windows.Controls.Primitives.RangeBase.ValueProperty,
                new DoubleAnimation(_todos.Count == 0 ? 0 : (double)done / _todos.Count, TimeSpan.FromMilliseconds(300)));
            ClearDoneButton.Visibility = done > 0 ? Visibility.Visible : Visibility.Collapsed;
            NewTodoHint.Visibility = string.IsNullOrEmpty(NewTodo.Text) ? Visibility.Visible : Visibility.Collapsed;
        }

        void NewTodo_KeyDown(object s, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) TodoAdd_Click(null, null);
            NewTodoHint.Visibility = Visibility.Collapsed;
        }

        void TodoAdd_Click(object s, RoutedEventArgs e)
        {
            var text = NewTodo.Text.Trim();
            if (text.Length == 0) return;
            AddTodo(new TodoItem { Text = text });
            NewTodo.Clear();
            NewTodo.Focus();
            UpdateTodoCount();
        }

        void TodoDelete_Click(object s, RoutedEventArgs e)
        {
            var t = (s as FrameworkElement)?.DataContext as TodoItem;
            if (t != null) _todos.Remove(t);
        }

        void ClearDone_Click(object s, RoutedEventArgs e)
        {
            foreach (var t in _todos.Where(x => x.Done).ToList()) _todos.Remove(t);
        }

        // ======================= Notes =======================

        void Notes_Changed(object s, TextChangedEventArgs e)
        {
            if (!IsLoaded) return;
            NotesStatus.Text = Lang.T("Yazılıyor…", "Typing…");
            _notesTimer.Stop();
            _notesTimer.Start(); // save once typing stops
        }
    }
}
