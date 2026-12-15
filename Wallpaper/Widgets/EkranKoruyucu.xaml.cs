using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Wallpaper.Core;

namespace Wallpaper.Widgets
{
    /// <summary>
    /// Boşta kalınca açılan ekran koruyucu: duvar kağıdı (ya da video) yavaşça bulanıklaşır, üstünde büyük saat ve tarih belirir.
    /// Fare hareketi, tıklama ya da tuşa basınca saat kaybolur, görüntü yumuşakça netleşir ve ekran koruyucu solarak kapanır.
    /// </summary>
    public partial class EkranKoruyucu : Window
    {
        static readonly CultureInfo Tr = new CultureInfo("tr-TR");
        const double BulaniklikMiktari = 30;
        readonly DispatcherTimer _saat = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        readonly TimeSpan _baslangic;
        Point? _ilkFare;
        bool _kapaniyor;
        TimeSpan _sonKonum;
        readonly DateTime _acilis = DateTime.Now;
        // Açıldıktan hemen sonraki fare/tuş hareketleri sayılmaz (ör. tepsi menüsünden başlatırken fare zaten oynuyor)
        bool Bekliyor { get { return (DateTime.Now - _acilis).TotalMilliseconds < 1200; } }

        /// <summary>Kapanırken videonun kaldığı yer (duvar kağıdı videosu oradan devam eder).</summary>
        public TimeSpan VideoKonumu { get { return _kapaniyor ? _sonKonum : Video.Position; } }

        /// <param name="video">Duvar kağıdı videosu (yoksa Windows duvar kağıdı resmi gösterilir)</param>
        /// <param name="baslangic">Videonun başlayacağı yer (duvar kağıdında kaldığı yer)</param>
        internal EkranKoruyucu(string video, TimeSpan baslangic)
        {
            InitializeComponent();
            _baslangic = baslangic;
            // Tüm ekranları kapla
            Left = SystemParameters.VirtualScreenLeft; Top = SystemParameters.VirtualScreenTop;
            Width = SystemParameters.VirtualScreenWidth; Height = SystemParameters.VirtualScreenHeight;

            if (!string.IsNullOrEmpty(video) && File.Exists(video))
            {
                Video.Source = new Uri(video);
                Video.Visibility = Visibility.Visible;
                Resim.Visibility = Visibility.Collapsed;
                Loaded += (s, e) => Video.Play();
            }
            else
            {
                string yol = Yerel.DuvarKagidiYolu();
                if (yol != null)
                {
                    var b = new BitmapImage();
                    b.BeginInit(); b.UriSource = new Uri(yol); b.CacheOption = BitmapCacheOption.OnLoad; b.EndInit(); b.Freeze();
                    Resim.Source = b;
                }
            }

            _saat.Tick += (s, e) => SaatYaz();
            SaatYaz();
            _saat.Start();

            Loaded += (s, e) => { Activate(); Giris(); };

            // Kapanış: fare hareketi (küçük titremeler hariç), tıklama, tuş
            MouseMove += (s, e) =>
            {
                var p = e.GetPosition(this);
                if (_ilkFare == null || Bekliyor) { _ilkFare = p; return; }
                if ((p - _ilkFare.Value).Length > 12) Kapat();
            };
            MouseDown += (s, e) => { if (!Bekliyor) Kapat(); };
            KeyDown += (s, e) => { if (!Bekliyor) Kapat(); };
            Closed += (s, e) => { _saat.Stop(); Video.Close(); };
        }

        static DoubleAnimation Gecis(double hedef, double ms, double gecikme = 0)
        {
            return new DoubleAnimation(hedef, TimeSpan.FromMilliseconds(ms))
            { BeginTime = TimeSpan.FromMilliseconds(gecikme), EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
        }

        /// <summary>Açılış: önce net görüntü belirir, sonra yavaşça bulanıklaşıp kararır, saat aşağıdan süzülerek gelir.</summary>
        void Giris()
        {
            BeginAnimation(OpacityProperty, Gecis(1, 700));
            Bulaniklik.BeginAnimation(BlurEffect.RadiusProperty, Gecis(BulaniklikMiktari, 1800, 300));
            Karartma.BeginAnimation(OpacityProperty, Gecis(0.18, 1800, 300));
            AltGolge.BeginAnimation(OpacityProperty, Gecis(1, 1500, 600));
            SaatKutusu.BeginAnimation(OpacityProperty, Gecis(1, 1200, 900));
            SaatKayma.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(30, 0, TimeSpan.FromMilliseconds(1200))
            { BeginTime = TimeSpan.FromMilliseconds(900), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }

        void SaatYaz()
        {
            var simdi = DateTime.Now;
            Saat.Text = simdi.ToString("HH:mm", Tr);
            Saniye.Text = simdi.ToString("ss", Tr);
            Tarih.Text = simdi.ToString("d MMMM yyyy, dddd", Tr);
            Calan.Text = string.IsNullOrEmpty(MuzikPenceresi.SuAnCalan) ? "" : "♪  " + MuzikPenceresi.SuAnCalan;
        }

        void Video_Acildi(object s, RoutedEventArgs e)
        {
            if (_baslangic > TimeSpan.Zero && Video.NaturalDuration.HasTimeSpan && _baslangic < Video.NaturalDuration.TimeSpan)
                Video.Position = _baslangic; // duvar kağıdında kaldığı yerden devam
        }

        void Video_Bitti(object s, RoutedEventArgs e) { Video.Position = TimeSpan.Zero; Video.Play(); }

        /// <summary>Kapanış: saat kaybolur, görüntü netleşir, karartma kalkar ve pencere solarak kapanır (ani geçiş yok).</summary>
        public void Kapat()
        {
            if (_kapaniyor) return;
            _sonKonum = Video.Position;
            _kapaniyor = true;
            SaatKutusu.BeginAnimation(OpacityProperty, Gecis(0, 250));
            AltGolge.BeginAnimation(OpacityProperty, Gecis(0, 350));
            Karartma.BeginAnimation(OpacityProperty, Gecis(0, 450));
            Bulaniklik.BeginAnimation(BlurEffect.RadiusProperty, Gecis(0, 500));
            var sol = Gecis(0, 450, 250);
            sol.Completed += (s, e) => Close();
            BeginAnimation(OpacityProperty, sol);
        }
    }
}
