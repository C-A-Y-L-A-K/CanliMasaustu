using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using LiveDesktop.Core;

namespace LiveDesktop.Widgets
{
    /// <summary>
    /// What the pocket, vault, folders, games and side strip pages have in common: opening next to an area, closing
    /// (✕, Esc, a click elsewhere) and being dragged. The content is an element named "Panel" in the derived XAML.
    /// </summary>
    public abstract class PopupPanel : Window
    {
        Point _origin = new Point(0.5, 1); // where the open/close animation starts
        bool _closing;
        int _turn; // goes up with every open/close, so the end of a cancelled closing animation does nothing

        /// <param name="stayOpenOnFiles">Stay open while the user picks a file elsewhere to drop into the panel.</param>
        protected PopupPanel(bool stayOpenOnFiles)
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false; // BringToFront activates it, after noting which app gets the keyboard back
            AllowDrop = stayOpenOnFiles;
            SourceInitialized += (s, e) => Native.PinToDesktop(this);
            KeyDown += (s, e) => { if (e.Key == Key.Escape && CanClose) Dismiss(); };
            DesktopClicks.CloseOnOutsideClick(this, () => { if (CanClose) Dismiss(); }, stayOpenOnFiles);
            // Buttons, text boxes and lists handle the press themselves, so only the title and empty parts drag the panel
            MouseLeftButtonDown += (s, e) => { if (CanDrag && e.ButtonState == MouseButtonState.Pressed) Drag(); };
        }

        protected FrameworkElement Body { get { return (FrameworkElement)FindName("Panel"); } }

        public bool IsOpen { get { return IsVisible && !_closing; } }

        /// <summary>False while something runs that a click elsewhere or Esc must not interrupt.</summary>
        protected virtual bool CanClose { get { return true; } }

        protected virtual bool CanDrag { get { return true; } }

        /// <summary>Just before the panel appears: fill in the content.</summary>
        protected virtual void OnOpening() { }
        /// <summary>The panel is on screen and has the keyboard.</summary>
        protected virtual void OnOpened() { }
        /// <summary>The panel starts to close.</summary>
        protected virtual void OnDismissed() { }
        /// <summary>The panel is gone from the screen.</summary>
        protected virtual void OnHidden() { }
        protected virtual void AnimateIn() { Animations.PopIn(Body, _origin); }
        protected virtual void AnimateOut(Action done) { Animations.PopOut(Body, _origin, done); }

        /// <summary>Opens next to the area (always at the same place, wherever it was dragged before); closes if open.</summary>
        public void OpenNear(Rect area)
        {
            if (IsOpen) { Dismiss(); return; }
            _origin = Animations.PlaceNear(this, area);
            Open();
        }

        /// <summary>Opens at the current Left/Top.</summary>
        protected void Open()
        {
            _turn++;
            _closing = false;
            Tag = "free"; // while open it behaves like a normal window (not locked to the desktop layer)
            OnOpening();
            Show();
            Native.BringToFront(this);
            AnimateIn();
            OnOpened();
        }

        public void Dismiss()
        {
            if (!IsOpen) return;
            _closing = true;
            int turn = ++_turn;
            OnDismissed();
            Native.GiveBackFocus(this);
            AnimateOut(() =>
            {
                if (turn != _turn) return; // reopened while closing
                _closing = false;
                Tag = null;
                Hide();
                OnHidden();
            });
        }

        protected void Close_Click(object s, RoutedEventArgs e) { Dismiss(); }

        // ---------- Dragging ----------

        void Drag()
        {
            double left = Left, top = Top;
            DragMove(); // returns when the button is released
            if (Left == left && Top == top) return;
            _origin = new Point(0.5, 0.5); // no longer next to its area
            KeepOnScreen();
        }

        /// <summary>Moves the panel back if a part of it is outside the screen it is on.</summary>
        public void KeepOnScreen()
        {
            var dpi = VisualTreeHelper.GetDpi(this);
            var centre = new System.Drawing.Point((int)((Left + Width / 2) * dpi.DpiScaleX), (int)((Top + Height / 2) * dpi.DpiScaleY));
            var a = System.Windows.Forms.Screen.FromPoint(centre).WorkingArea;
            Left = Math.Max(a.Left / dpi.DpiScaleX, Math.Min(Left, a.Right / dpi.DpiScaleX - Width));
            Top = Math.Max(a.Top / dpi.DpiScaleY, Math.Min(Top, a.Bottom / dpi.DpiScaleY - Height));
        }
    }
}
