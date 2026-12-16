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
            SourceInitialized += (s, e) => Reposition();
            SetVideo(Storage.Get("video"));
            SetVolume(Config.GetNumber("video.ses", 0));
        }

        /// <summary>Puts the video behind the icons and stretches it over every screen (also called when the display layout changes).</summary>
        public void Reposition() { Native.PlaceBehindIcons(new WindowInteropHelper(this).Handle); }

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
