using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using Wallpaper.Core;

namespace Wallpaper.Widgets
{
    /// <summary>Steam/Epic oyunlarını kapaklarıyla gösteren, tek tıkla başlatan panel.</summary>
    public partial class OyunPenceresi : Window
    {
        Point _merkez = new Point(0.5, 1);
        bool _kapaniyor;
        DateTime _sonKapanis;
        List<OyunBilgisi> _oyunlar = new List<OyunBilgisi>();

        public OyunPenceresi()
        {
            InitializeComponent();
            SourceInitialized += (s, e) => Yerel.MasaustuneSabitle(this);
            Deactivated += (s, e) => Kapat();
        }

        public async void AcYaninda(Rect yer)
        {
            if (IsVisible && !_kapaniyor) { Kapat(); return; }
            // Masaüstüne tıklayınca panel önce odağı kaybedip kapanmaya başlar; aynı tık onu yeniden açmasın
            if ((DateTime.Now - _sonKapanis).TotalMilliseconds < 400) return;
            _kapaniyor = false;
            Tag = "serbest";
            _merkez = Animasyon.Yerlestir(this, yer);
            Arama.Text = "";
            Show();
            Yerel.OneGetir(this);
            Arama.Focus();
            Animasyon.Belir(Panel, _merkez);

            // Her açılışta yeniden tara (yeni yüklenen oyunlar da görünsün); diskten okuma arka planda
            Bilgi.Text = "taranıyor…";
            _oyunlar = await Task.Run(() => Oyunlar.Bul());
            Filtrele();
        }

        void Filtrele()
        {
            string q = Arama.Text.Trim();
            var gorunen = _oyunlar.Where(o => q.Length == 0 || o.Ad.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
            Liste.ItemsSource = gorunen;
            Bilgi.Text = _oyunlar.Count + " oyun";
            Bos.Visibility = _oyunlar.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            AramaIpucu.Visibility = q.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            Animasyon.SirayaDiz(Liste);
        }

        void Arama_Degisti(object s, System.Windows.Controls.TextChangedEventArgs e) { if (IsVisible) Filtrele(); }

        void Arama_Tus(object s, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) Kapat();
            else if (e.Key == Key.Enter && Liste.Items.Count > 0) Baslat((OyunBilgisi)Liste.Items[0]); // ara + Enter = ilk oyunu başlat
        }

        void Liste_Tik(object s, MouseButtonEventArgs e)
        {
            var oyun = (e.OriginalSource as FrameworkElement)?.DataContext as OyunBilgisi;
            if (oyun != null) Baslat(oyun);
        }

        void Baslat(OyunBilgisi oyun)
        {
            try { oyun.Baslat(); }
            catch (Exception ex) { MessageBox.Show(ex.Message, oyun.Ad + " başlatılamadı"); return; }
            Kapat();
        }

        void Kapat_Tik(object s, RoutedEventArgs e) { Kapat(); }

        void Kapat()
        {
            if (!IsVisible || _kapaniyor) return;
            _kapaniyor = true;
            _sonKapanis = DateTime.Now;
            Animasyon.Kaybol(Panel, _merkez, () =>
            {
                if (!_kapaniyor) return;
                _kapaniyor = false;
                Tag = null;
                Hide();
            });
        }
    }
}
