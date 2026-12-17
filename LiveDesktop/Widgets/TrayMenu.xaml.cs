using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using LiveDesktop.Core;

namespace LiveDesktop.Widgets
{
    /// <summary>The themed menu that opens when the tray icon is right-clicked (instead of Windows' plain menu).</summary>
    public partial class TrayMenu : Window
    {
        bool _closing;
        DateTime _openedAt;

        public TrayMenu(string subtitle)
        {
            InitializeComponent();
            Heading.Text = Lang.AppName;
            Subtitle.Text = subtitle;
            // When the tray icon is clicked, Windows briefly hands focus back to the taskbar / hidden icons flyout.
            // We ignore that first focus loss and bring the menu forward again, otherwise it would close at once.
            Deactivated += (s, e) =>
            {
                if ((DateTime.Now - _openedAt).TotalMilliseconds < 600)
                    Dispatcher.BeginInvoke(new Action(() => { if (!_closing) Native.BringToFront(this); }));
                else CloseMenu();
            };
            // The real way it closes: a click outside the menu (works regardless of focus)
            DesktopClicks.CloseOnOutsideClick(this, CloseMenu, stayOpenOnFiles: false);
            KeyDown += (s, e) => { if (e.Key == Key.Escape) CloseMenu(); };
        }

        /// <param name="glyph">Segoe Fluent Icons character (e.g. "" settings)</param>
        public void AddItem(string glyph, string text, Action action)
        {
            var row = new DockPanel();
            row.Children.Add(Label(glyph, 15, "Accent", true, new Thickness(0, 0, 12, 0)));
            row.Children.Add(Label(text, 13, "Text", false, new Thickness(0)));
            var b = new Button { Style = (Style)FindResource("MenuItem"), Content = row };
            b.Click += (s, e) => { CloseMenu(); action(); };
            Items.Children.Add(b);
        }

        public void AddSeparator()
        {
            var b = new Border { Height = 1, Margin = new Thickness(6, 4, 6, 4) };
            b.SetResourceReference(Border.BackgroundProperty, "SurfaceHi");
            Items.Children.Add(b);
        }

        /// <summary>A slider inside the menu (e.g. video volume).</summary>
        public void AddSlider(string glyph, string text, double value, Action<double> changed)
        {
            var dp = new DockPanel { Margin = new Thickness(10, 6, 10, 8) };
            var percent = Label("", 11, "TextDim", false, new Thickness(8, 0, 0, 0));
            percent.Width = 40; percent.TextAlignment = TextAlignment.Right;
            DockPanel.SetDock(percent, Dock.Right);
            dp.Children.Add(percent);
            dp.Children.Add(Label(glyph, 15, "Accent", true, new Thickness(0, 0, 12, 0)));
            var sp = new StackPanel();
            sp.Children.Add(Label(text, 13, "Text", false, new Thickness(0)));
            var k = new Slider { Minimum = 0, Maximum = 1, Value = value, Margin = new Thickness(0, 4, 0, 0) };
            Action show = () => percent.Text = k.Value <= 0.001 ? Lang.T("Sessiz", "Muted") : "%" + Math.Round(k.Value * 100);
            k.ValueChanged += (s, e) => { show(); changed(e.NewValue); };
            show();
            sp.Children.Add(k);
            dp.Children.Add(sp);
            Items.Children.Add(dp);
        }

        TextBlock Label(string text, double size, string color, bool icon, Thickness margin)
        {
            var t = new TextBlock { Text = text, FontSize = size, VerticalAlignment = VerticalAlignment.Center, Margin = margin };
            if (icon) { t.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"); t.Width = 18; }
            t.SetResourceReference(TextBlock.ForegroundProperty, color);
            return t;
        }

        /// <summary>Opens right above the mouse pointer (next to the tray icon).</summary>
        public void Open()
        {
            var mouse = System.Windows.Forms.Control.MousePosition;
            Left = -10000; Top = -10000;
            Show();
            UpdateLayout();
            var dpi = VisualTreeHelper.GetDpi(this);
            double x = mouse.X / dpi.DpiScaleX, y = mouse.Y / dpi.DpiScaleY;
            var a = SystemParameters.WorkArea;
            Left = Math.Max(a.Left, Math.Min(x - ActualWidth + 14, a.Right - ActualWidth + 14));
            Top = Math.Max(a.Top, Math.Min(y - ActualHeight + 14, a.Bottom - ActualHeight + 14));
            _openedAt = DateTime.Now;
            Native.BringToFront(this);
            var smooth = new CubicEase { EasingMode = EasingMode.EaseOut };
            Shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(12, 0, TimeSpan.FromMilliseconds(200)) { EasingFunction = smooth });
            Card.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));
        }

        public void CloseMenu()
        {
            if (_closing) return;
            _closing = true;
            Native.GiveBackFocus(this);
            Close();
        }
    }
}
