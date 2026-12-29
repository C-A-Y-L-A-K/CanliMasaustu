using System;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using LiveDesktop.Core;

namespace LiveDesktop
{
    /// <summary>The video layer that plays behind the desktop icons.</summary>
    public partial class VideoWallpaper : Window
    {
        public VideoWallpaper()
        {
            InitializeComponent();
            // Until the video's first frame is ready, the normal Windows wallpaper is shown (instead of a black screen)
            ShowWindowsWallpaper();
            SourceInitialized += (s, e) => Reposition();
            SetVideo(Storage.Get("video"));
            SetVolume(Config.GetNumber("video.ses", 0));
            WatchPlacement();
            Closed += (s, e) => _placementCheck.Stop();
        }

        /// <summary>Puts the video behind the icons and stretches it over every screen (also called when the display layout changes).</summary>
        public void Reposition() { Native.PlaceBehindIcons(new WindowInteropHelper(this).Handle); }

        // ---------- Staying behind the icons ----------
        // When the program starts with Windows, Explorer may still be building the desktop. The layer the video was put
        // into can then be replaced or hidden a moment later, which left the desktop black. The placement is checked
        // often during the first minute, then every 30 seconds, and fixed if needed.

        readonly System.Windows.Threading.DispatcherTimer _placementCheck = new System.Windows.Threading.DispatcherTimer();
        int _checks;

        void WatchPlacement()
        {
            _placementCheck.Interval = TimeSpan.FromSeconds(2);
            _placementCheck.Tick += (s, e) =>
            {
                if (++_checks == 30) _placementCheck.Interval = TimeSpan.FromSeconds(30);
                IntPtr h = new WindowInteropHelper(this).Handle;
                if (h != IntPtr.Zero && !Native.IsBehindIcons(h)) Reposition();
            };
            _placementCheck.Start();
        }

        void ShowWindowsWallpaper()
        {
            try
            {
                string path = Native.WallpaperPath();
                if (path == null) return;
                var image = new System.Windows.Media.Imaging.BitmapImage();
                image.BeginInit();
                image.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad; // do not keep the file locked
                image.UriSource = new Uri(path, UriKind.Absolute);
                image.DecodePixelWidth = (int)SystemParameters.VirtualScreenWidth;
                image.EndInit();
                image.Freeze();
                Background = new System.Windows.Media.ImageBrush(image) { Stretch = System.Windows.Media.Stretch.UniformToFill };
            }
            catch { /* stays black until the video starts */ }
        }

        void Video_Opened(object s, RoutedEventArgs e)
        {
            // The picture is no longer visible behind the video: free its memory a moment after the first frame
            var later = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            later.Tick += (o, a) => { later.Stop(); if (Video.Source != null) Background = System.Windows.Media.Brushes.Black; };
            later.Start();
        }

        /// <summary>The video cannot be played (damaged file, missing codec): show the normal wallpaper instead of black.</summary>
        void Video_Failed(object s, ExceptionRoutedEventArgs e)
        {
            App.LogError(new Exception("Video could not be played: " + Video.Source, e.ErrorException));
            Video.Source = null;
            Visibility = Visibility.Hidden;
            WindowsWallpaper.Refresh();
        }

        double _targetVolume; // the volume the user chose
        bool _ducked;         // lowered because music is playing

        /// <summary>Video volume: 0 = muted, 1 = full.</summary>
        public void SetVolume(double volume)
        {
            _targetVolume = Math.Max(0, Math.Min(1, volume));
            if (!_ducked) ApplyVolume(_targetVolume);
        }

        public double Volume { get { return _targetVolume; } }

        /// <summary>Current playback position (so the screensaver continues from the same spot).</summary>
        public TimeSpan Position { get { return Video.Position; } set { Video.Position = value; } }

        /// <summary>Fades the video sound out while music plays and back in when it stops.</summary>
        public void DuckForMusic(bool duck)
        {
            if (duck == _ducked) return;
            _ducked = duck;
            if (_targetVolume <= 0) return; // already muted
            Video.IsMuted = false;
            var fade = new System.Windows.Media.Animation.DoubleAnimation(duck ? 0 : _targetVolume, TimeSpan.FromMilliseconds(900));
            fade.Completed += (s, e) => { if (_ducked == duck) ApplyVolume(duck ? 0 : _targetVolume); };
            Video.BeginAnimation(System.Windows.Controls.MediaElement.VolumeProperty, fade);
        }

        void ApplyVolume(double v)
        {
            Video.BeginAnimation(System.Windows.Controls.MediaElement.VolumeProperty, null);
            Video.Volume = v;
            Video.IsMuted = v <= 0;
        }

        public void SetVideo(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                Video.Stop();
                Video.Source = null;
                Gradient.Visibility = Visibility.Visible;
                return;
            }
            Video.Source = new Uri(path, UriKind.Absolute);
            Video.Play();
            Gradient.Visibility = Visibility.Collapsed;
        }

        public void SetPaused(bool paused) { if (Video.Source != null) { if (paused) Video.Pause(); else Video.Play(); } }

        void Video_Ended(object s, RoutedEventArgs e)
        {
            Video.Position = TimeSpan.Zero;
            Video.Play();
        }
    }
}
