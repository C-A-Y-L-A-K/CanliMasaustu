using System;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using LiveDesktop.Core;

namespace LiveDesktop.Widgets
{
    /// <summary>
    /// Screensaver shown after idle time: the wallpaper (or video) slowly blurs and a large clock and date fade in.
    /// Moving the mouse, clicking or pressing a key hides the clock, sharpens the picture and fades the screensaver out.
    /// </summary>
    public partial class Screensaver : Window
    {
        const double BlurAmount = 30;
        readonly DispatcherTimer _clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        readonly TimeSpan _startAt;
        Point? _firstMouse;
        bool _closing;
        TimeSpan _lastPosition;
        readonly DateTime _openedAt = DateTime.Now;
        // Input right after opening is ignored (e.g. the mouse is still moving when it is started from the tray menu)
        bool Settling { get { return (DateTime.Now - _openedAt).TotalMilliseconds < 1200; } }

        /// <summary>Where the video was when the screensaver closed (the wallpaper video continues from there).</summary>
        public TimeSpan VideoPosition { get { return _closing ? _lastPosition : Video.Position; } }

        /// <param name="video">The wallpaper video (if none, the Windows wallpaper image is shown)</param>
        /// <param name="startAt">Where the video should start (where the wallpaper video was)</param>
        internal Screensaver(string video, TimeSpan startAt)
        {
            InitializeComponent();
            _startAt = startAt;
            // Cover every screen
            Left = SystemParameters.VirtualScreenLeft; Top = SystemParameters.VirtualScreenTop;
            Width = SystemParameters.VirtualScreenWidth; Height = SystemParameters.VirtualScreenHeight;

            if (!string.IsNullOrEmpty(video) && File.Exists(video))
            {
                Video.Source = new Uri(video);
                Video.Visibility = Visibility.Visible;
                Picture.Visibility = Visibility.Collapsed;
                Loaded += (s, e) => Video.Play();
            }
            else
            {
                string path = Native.WallpaperPath();
                if (path != null)
                {
                    try
                    {
                        var b = new BitmapImage();
                        b.BeginInit(); b.UriSource = new Uri(path); b.CacheOption = BitmapCacheOption.OnLoad;
                        // Do not decode a huge wallpaper at full size (an 8K image would take hundreds of MB)
                        b.DecodePixelWidth = (int)Math.Min(3840, SystemParameters.VirtualScreenWidth * 1.5);
                        b.EndInit(); b.Freeze();
                        Picture.Source = b;
                    }
                    catch (Exception) { /* unreadable image: plain dark background */ }
                }
            }

            _clock.Tick += (s, e) => UpdateClock();
            UpdateClock();
            _clock.Start();

            Loaded += (s, e) => { Activate(); Intro(); };

            // Closing: mouse movement (ignoring small jitter), click, key
            MouseMove += (s, e) =>
            {
                var p = e.GetPosition(this);
                if (_firstMouse == null || Settling) { _firstMouse = p; return; }
                if ((p - _firstMouse.Value).Length > 12) Dismiss();
            };
            MouseDown += (s, e) => { if (!Settling) Dismiss(); };
            KeyDown += (s, e) => { if (!Settling) Dismiss(); };
            Closed += (s, e) => { _clock.Stop(); Video.Close(); };
        }

        static DoubleAnimation Ease(double to, double ms, double delay = 0)
        {
            return new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms))
            { BeginTime = TimeSpan.FromMilliseconds(delay), EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
        }

        /// <summary>Opening: the sharp picture appears, then slowly blurs and darkens while the clock floats up.</summary>
        void Intro()
        {
            BeginAnimation(OpacityProperty, Ease(1, 700));
            Blur.BeginAnimation(BlurEffect.RadiusProperty, Ease(BlurAmount, 1800, 300));
            Dim.BeginAnimation(OpacityProperty, Ease(0.18, 1800, 300));
            BottomShade.BeginAnimation(OpacityProperty, Ease(1, 1500, 600));
            ClockBox.BeginAnimation(OpacityProperty, Ease(1, 1200, 900));
            ClockShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(30, 0, TimeSpan.FromMilliseconds(1200))
            { BeginTime = TimeSpan.FromMilliseconds(900), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }

        void UpdateClock()
        {
            var now = DateTime.Now;
            var culture = Lang.Culture;
            Clock.Text = now.ToString("HH:mm", culture);
            Seconds.Text = now.ToString("ss", culture);
            Date.Text = Lang.Turkish ? now.ToString("d MMMM yyyy, dddd", culture) : now.ToString("dddd, MMMM d, yyyy", culture);
            NowPlaying.Text = string.IsNullOrEmpty(MusicWindow.NowPlaying) ? "" : "♪  " + MusicWindow.NowPlaying;
        }

        void Video_Opened(object s, RoutedEventArgs e)
        {
            if (_startAt > TimeSpan.Zero && Video.NaturalDuration.HasTimeSpan && _startAt < Video.NaturalDuration.TimeSpan)
                Video.Position = _startAt; // continue where the wallpaper video was
        }

        void Video_Ended(object s, RoutedEventArgs e) { Video.Position = TimeSpan.Zero; Video.Play(); }

        /// <summary>Closing: the clock fades, the picture sharpens, the dimming lifts and the window fades out (no hard cut).</summary>
        public void Dismiss()
        {
            if (_closing) return;
            _lastPosition = Video.Position;
            _closing = true;
            ClockBox.BeginAnimation(OpacityProperty, Ease(0, 250));
            BottomShade.BeginAnimation(OpacityProperty, Ease(0, 350));
            Dim.BeginAnimation(OpacityProperty, Ease(0, 450));
            Blur.BeginAnimation(BlurEffect.RadiusProperty, Ease(0, 500));
            var fade = Ease(0, 450, 250);
            fade.Completed += (s, e) => Close();
            BeginAnimation(OpacityProperty, fade);
        }
    }
}
