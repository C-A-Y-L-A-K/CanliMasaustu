using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;
using LiveDesktop.Core;

namespace LiveDesktop.Widgets
{
    /// <summary>
    /// Music panel. Two modes:
    ///  • YouTube Music — the site's own interface runs inside the panel (WebView2); search and play there.
    ///    You can sign in; with YouTube Premium there are no ads.
    ///  • Spotify — controls the Spotify app on this computer (play/pause, next/previous, volume, current track).
    ///    Spotify tracks are copy-protected (DRM) and cannot play in an embedded browser, so the panel drives the app.
    /// It is attached to the side strip: it opens next to the strip and moves with it (the strip decides where).
    /// It does not close when clicking elsewhere; ✕ moves it off-screen and the music keeps playing.
    /// </summary>
    public partial class MusicWindow : Window
    {
        const string YoutubeUrl = "https://music.youtube.com/";
        static readonly string DataFolder = Path.Combine(Storage.Folder, "WebView2"); // sign-ins stay here

        /// <summary>The current track ("Track — Artist"), empty when nothing plays. Shown by the screensaver.</summary>
        public static string NowPlaying { get; private set; }
        /// <summary>Is music playing? (The wallpaper video's sound is lowered while it is.)</summary>
        public static bool IsPlaying { get; private set; }
        public static event Action<bool> PlayingChanged;

        public event Action Dismissed;
        public bool IsOpen { get; private set; }

        readonly DispatcherTimer _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.2) };
        bool _webReady, _webStarting, _settingVolume, _closed;

        bool Youtube { get { return ModeYoutube.IsChecked == true; } }

        public MusicWindow()
        {
            InitializeComponent();
            SourceInitialized += (s, e) =>
            {
                Native.PinToDesktop(this); // attached to the desktop: stays visible with "Show desktop"
                RoundCorners();
            };
            Tag = "free"; // but it may come to the front like a normal window (falls behind when switching apps)
            KeyDown += (s, e) => { if (e.Key == Key.Escape) Dismiss(); };

            _statusTimer.Tick += (s, e) => UpdateStatus();
            Closed += (s, e) =>
            {
                _closed = true;
                _statusTimer.Stop();
                NowPlaying = "";
                SetPlaying(false);
                if (Web.CoreWebView2 != null) Web.Dispose();
            };

            (Storage.Get("muzik.mod") == "spotify" ? ModeSpotify : ModeYoutube).IsChecked = true;
        }

        // ---------- Show / hide / move ----------

        /// <summary>Places the panel where the side strip says (if open); also called when the strip moves.</summary>
        public void SetBounds(Rect bounds)
        {
            _bounds = bounds;
            if (!IsOpen) return;
            Left = bounds.Left; Top = bounds.Top; Width = bounds.Width; Height = bounds.Height;
        }

        Rect _bounds;

        /// <summary>Opens the panel (its place must have been given with SetBounds).</summary>
        public void Open()
        {
            if (!IsVisible) { Left = -20000; Show(); }
            IsOpen = true;
            SetBounds(_bounds);
            Native.BringToFront(this);
            _statusTimer.Start();
            if (Youtube) StartYoutube(); else UpdateSpotify();
        }

        /// <summary>Hides without closing: the window goes off-screen and the music keeps playing.</summary>
        public void Dismiss()
        {
            if (!IsOpen) return;
            IsOpen = false;
            Native.GiveBackFocus(this); // it only moves off-screen: it must not keep the keyboard
            Left = -20000;
            if (Dismissed != null) Dismissed();
        }

        void Close_Click(object s, RoutedEventArgs e) { Dismiss(); }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);
        void RoundCorners()
        {
            int round = 2; // DWMWCP_ROUND (Windows 11)
            DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 33, ref round, sizeof(int));
        }

        // ---------- Mode ----------

        void Mode_Changed(object s, RoutedEventArgs e)
        {
            if (YoutubeArea == null) return; // during InitializeComponent
            Storage.Set("muzik.mod", Youtube ? "youtube" : "spotify");
            YoutubeArea.Visibility = Youtube ? Visibility.Visible : Visibility.Collapsed;
            SpotifyArea.Visibility = Youtube ? Visibility.Collapsed : Visibility.Visible;
            if (Youtube) { if (IsVisible) StartYoutube(); }
            else
            {
                // Do not let both play at once
                if (_webReady) _ = Js("(function(){var v=document.querySelector('video'); if(v&&!v.paused) document.querySelector('#play-pause-button')?.click();})()");
                UpdateSpotify();
            }
            UpdateVolumeSlider();
            UpdateStatus();
        }

        // ---------- YouTube Music ----------

        async void StartYoutube()
        {
            // Starting takes a few seconds; a second call meanwhile (e.g. the mode changed while opening) used to
            // fail with "already initialized" and leave the panel showing an error.
            if (_webReady || _webStarting || Web.CoreWebView2 != null) return;
            _webStarting = true;
            try
            {
                Directory.CreateDirectory(DataFolder);
                var env = await CoreWebView2Environment.CreateAsync(null, DataFolder);
                await Web.EnsureCoreWebView2Async(env);
                if (_closed) return;
                var c = Web.CoreWebView2;
                c.Settings.AreDevToolsEnabled = false;
                c.Settings.IsStatusBarEnabled = false;
                // Links that try to open a new window open inside the panel
                c.NewWindowRequested += (s, e) => { e.Handled = true; c.Navigate(e.Uri); };
                c.NavigationCompleted += (s, e) => { WebStatus.Visibility = Visibility.Collapsed; ApplyYoutubeVolume(); };
                c.Navigate(YoutubeUrl);
                _webReady = true;
            }
            catch (Exception ex)
            {
                if (!_closed)
                    WebStatus.Text = Lang.T("YouTube Music açılamadı.\n" + ex.Message + "\n\nMicrosoft Edge WebView2 Runtime yüklü olmalı (Windows 11'de hazır gelir).",
                                            "Could not open YouTube Music.\n" + ex.Message + "\n\nThe Microsoft Edge WebView2 Runtime must be installed (it comes with Windows 11).");
            }
            finally { _webStarting = false; }
        }

        /// <summary>Runs a script in the page; quietly returns "null" if the panel closed or the page is not ready.</summary>
        async System.Threading.Tasks.Task<string> Js(string code)
        {
            try
            {
                if (_closed || Web.CoreWebView2 == null) return "null";
                return await Web.CoreWebView2.ExecuteScriptAsync(code);
            }
            catch (Exception) { return "null"; } // while navigating / closing
        }

        // ---------- Volume ----------

        double SavedVolume(string mode, double fallback) { return Config.GetNumber("muzik.ses." + mode, fallback); }

        void UpdateVolumeSlider()
        {
            _settingVolume = true;
            if (Youtube) VolumeSlider.Value = SavedVolume("youtube", 0.7);
            else
            {
                var v = AudioSessions.GetVolume("Spotify");
                VolumeSlider.Value = v.HasValue ? v.Value : SavedVolume("spotify", 1);
            }
            _settingVolume = false;
            UpdateVolumeIcon();
        }

        void Volume_Changed(object s, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_settingVolume || ModeYoutube == null) return;
            if (Youtube)
            {
                Storage.Set("muzik.ses.youtube", e.NewValue.ToString(CultureInfo.InvariantCulture));
                ApplyYoutubeVolume();
            }
            else
            {
                Storage.Set("muzik.ses.spotify", e.NewValue.ToString(CultureInfo.InvariantCulture));
                AudioSessions.SetVolume("Spotify", (float)e.NewValue);
            }
            UpdateVolumeIcon();
        }

        void UpdateVolumeIcon()
        {
            double v = VolumeSlider.Value;
            VolumeIcon.Text = v <= 0.001 ? "" : v < 0.34 ? "" : v < 0.67 ? "" : ""; // mute / low / medium / high
        }

        /// <summary>Uses the YouTube player's own volume setting (kept when the track changes).</summary>
        void ApplyYoutubeVolume()
        {
            if (!_webReady) return;
            int percent = (int)Math.Round(SavedVolume("youtube", 0.7) * 100);
            _ = Js("(function(v){var p=document.querySelector('#movie_player');" +
                   "if(p&&p.setVolume){p.setVolume(v); if(v>0&&p.unMute)p.unMute();}" +
                   "else{var x=document.querySelector('video'); if(x)x.volume=v/100;}})(" + percent + ")");
        }

        // ---------- Spotify ----------

        static bool SpotifyInstalled { get { using (var k = Registry.ClassesRoot.OpenSubKey("spotify")) return k != null; } }

        void UpdateSpotify()
        {
            if (SpotifyInstalled)
            {
                SpotifyTitle.Text = Lang.T("Spotify'a bağlı", "Connected to Spotify");
                SpotifyText.Text = Lang.T("Şarkıyı Spotify uygulamasında seç; buradan oynat/duraklat, şarkı geçişi ve ses ayarı yapabilirsin.",
                                          "Pick a song in the Spotify app; play/pause, skip tracks and change the volume from here.");
                SpotifyButton.Content = Lang.T("Spotify'ı aç", "Open Spotify");
                SpotifyControls.Visibility = Visibility.Visible;
            }
            else
            {
                SpotifyTitle.Text = Lang.T("Spotify uygulaması bulunamadı", "Spotify app not found");
                SpotifyText.Text = Lang.T("Spotify şarkıları kopya korumalı olduğu için panelin içinde çalınamıyor. Spotify uygulamasını yüklersen bu panel ona bağlanır: oynat/duraklat, sonraki şarkı, ses ve çalan şarkı buradan yönetilir.",
                                          "Spotify tracks are copy-protected, so they cannot play inside the panel. Install the Spotify app and this panel connects to it: play/pause, next track, volume and the current track are controlled from here.");
                SpotifyButton.Content = Lang.T("Spotify'ı yükle (Microsoft Store)", "Install Spotify (Microsoft Store)");
                SpotifyControls.Visibility = Visibility.Collapsed;
            }
        }

        void SpotifyButton_Click(object s, RoutedEventArgs e)
        {
            string uri = SpotifyInstalled ? "spotify:" : "ms-windows-store://pdp/?ProductId=9NCBCSZSJRSB";
            try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); } catch { }
        }

        static string SpotifyWindowTitle()
        {
            string title = null;
            foreach (var p in Process.GetProcessesByName("Spotify"))
            {
                try { if (title == null && !string.IsNullOrEmpty(p.MainWindowTitle)) title = p.MainWindowTitle; }
                catch (InvalidOperationException) { } // the process just exited
                finally { p.Dispose(); }
            }
            return title;
        }

        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        static void MediaKey(byte vk) { keybd_event(vk, 0, 1, UIntPtr.Zero); keybd_event(vk, 0, 3, UIntPtr.Zero); }

        void PlayPause_Click(object s, RoutedEventArgs e) { MediaKey(0xB3); Dispatcher.BeginInvoke(new Action(UpdateStatus), DispatcherPriority.Background); }
        void Next_Click(object s, RoutedEventArgs e) { MediaKey(0xB0); }
        void Previous_Click(object s, RoutedEventArgs e) { MediaKey(0xB1); }

        // ---------- Status ----------

        /// <summary>Reads the current track, play state and (if changed on the site/app) the volume.</summary>
        async void UpdateStatus()
        {
            if (_closed) return;
            string title = null, artist = null;
            bool playing = false;
            if (Youtube && _webReady)
            {
                string json = await Js(@"(function(){
                    var m = navigator.mediaSession && navigator.mediaSession.metadata;
                    var v = document.querySelector('video');
                    var p = document.querySelector('#movie_player');
                    return JSON.stringify({ t: m ? m.title : '', a: m ? m.artist : '', p: !!(v && !v.paused && !v.ended),
                                            s: (p && p.getVolume) ? p.getVolume() : -1 });
                })()");
                if (_closed) return;
                try
                {
                    var js = new JavaScriptSerializer();
                    var d = js.Deserialize<Dictionary<string, object>>(js.Deserialize<string>(json)); // the result is JSON inside JSON
                    title = (string)d["t"]; artist = (string)d["a"]; playing = (bool)d["p"];
                    int volume = Convert.ToInt32(d["s"]);
                    // If the user changed the volume in YouTube's own controls, follow it with the slider
                    if (volume >= 0 && !VolumeSlider.IsMouseCaptureWithin && Math.Abs(volume / 100.0 - VolumeSlider.Value) > 0.02)
                    {
                        _settingVolume = true; VolumeSlider.Value = volume / 100.0; _settingVolume = false;
                        Storage.Set("muzik.ses.youtube", (volume / 100.0).ToString(CultureInfo.InvariantCulture));
                        UpdateVolumeIcon();
                    }
                }
                catch { }
            }
            else if (!Youtube)
            {
                string t = SpotifyWindowTitle();
                // While playing, Spotify's window title is "Artist - Track"; when paused it shows "Spotify ..."
                playing = t != null && t.Contains(" - ") && !t.StartsWith("Spotify");
                if (playing) { int i = t.IndexOf(" - "); artist = t.Substring(0, i); title = t.Substring(i + 3); }
                TrackTitle.Text = playing ? title : (t != null ? Lang.T("Duraklatıldı", "Paused") : Lang.T("Şu an çalan şarkı yok", "Nothing is playing"));
                TrackArtist.Text = playing ? artist : "";
                PlayIcon.Text = playing ? "" : "";
            }

            NowPlaying = playing && !string.IsNullOrEmpty(title) ? title + (string.IsNullOrEmpty(artist) ? "" : " — " + artist) : "";
            SetPlaying(playing);
        }

        static void SetPlaying(bool playing)
        {
            if (playing == IsPlaying) return;
            IsPlaying = playing;
            if (PlayingChanged != null) PlayingChanged(playing);
        }
    }
}
