using System;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using Wallpaper.Core;

namespace Wallpaper
{
    /// <summary>Masaüstü simgelerinin arkasında oynayan video katmanı.</summary>
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            SourceInitialized += (s, e) => Yerel.SimgelerinArkasinaKoy(new WindowInteropHelper(this).Handle);
            VideoAyarla(Veri.Oku("video"));
            SesAyarla(Yapilandirma.SayiOku("video.ses", 0));
        }

        double _hedefSes;   // kullanıcının seçtiği ses
        bool _kisildi;      // müzik çaldığı için kısıldı mı

        /// <summary>Videonun ses düzeyi: 0 = sessiz, 1 = tam.</summary>
        public void SesAyarla(double ses)
        {
            _hedefSes = Math.Max(0, Math.Min(1, ses));
            if (!_kisildi) SesiUygula(_hedefSes);
        }

        public double Ses { get { return _hedefSes; } }

        /// <summary>Videonun şu anki yeri (ekran koruyucu kaldığı yerden devam etsin diye).</summary>
        public TimeSpan Konum { get { return Video.Position; } set { Video.Position = value; } }

        /// <summary>Müzik çalmaya başlayınca videonun sesini yumuşakça kısar, müzik durunca geri açar.</summary>
        public void MuzikIcinKis(bool kis)
        {
            if (kis == _kisildi) return;
            _kisildi = kis;
            if (_hedefSes <= 0) return; // zaten sessiz
            Video.IsMuted = false;
            var gecis = new System.Windows.Media.Animation.DoubleAnimation(kis ? 0 : _hedefSes, TimeSpan.FromMilliseconds(900));
            gecis.Completed += (s, e) => { if (_kisildi == kis) SesiUygula(kis ? 0 : _hedefSes); };
            Video.BeginAnimation(System.Windows.Controls.MediaElement.VolumeProperty, gecis);
        }

        void SesiUygula(double v)
        {
            Video.BeginAnimation(System.Windows.Controls.MediaElement.VolumeProperty, null);
            Video.Volume = v;
            Video.IsMuted = v <= 0;
        }

        public void VideoAyarla(string yol)
        {
            if (string.IsNullOrEmpty(yol) || !File.Exists(yol))
            {
                Video.Stop();
                Video.Source = null;
                Gecis.Visibility = Visibility.Visible;
                return;
            }
            Video.Source = new Uri(yol, UriKind.Absolute);
            Video.Play();
            Gecis.Visibility = Visibility.Collapsed;
        }

        public void Duraklat(bool dur) { if (Video.Source != null) { if (dur) Video.Pause(); else Video.Play(); } }

        void Video_Bitti(object s, RoutedEventArgs e)
        {
            Video.Position = TimeSpan.Zero;
            Video.Play();
        }
    }
}
