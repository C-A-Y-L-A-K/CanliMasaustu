using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Animation;
using Wallpaper.Core;

namespace Wallpaper.Widgets
{
    /// <summary>Creeper'a tıklayınca açılan şifreli kasa. Kapanınca kendiliğinden kilitlenir.</summary>
    public partial class KasaPenceresi : Window
    {
        Point _merkez = new Point(0.9, 1);
        bool _kapaniyor, _mesgul;

        class Gorunum : Oge { public KasaOgesi Kayit; }

        readonly System.Windows.Threading.DispatcherTimer _zamanlayici =
            new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMinutes(5) };

        void HareketVar() { if (_zamanlayici.IsEnabled) { _zamanlayici.Stop(); _zamanlayici.Start(); } }

        public KasaPenceresi()
        {
            InitializeComponent();
            SourceInitialized += (s, e) => Yerel.MasaustuneSabitle(this);
            // Başka yere tıklayınca kapanır; ama bir dosya/klasöre tıklanırsa AÇIK kalır (sürükleyip şifrelemek için).
            MasaustuTiklama.DisariTiklaninca(this, () => { if (!_mesgul) Kapat(); }, dosyalardaAcikKal: true);
            // Güvenlik için: 5 dakika hiçbir şey yapılmazsa kendiliğinden kilitlenip kapanır.
            _zamanlayici.Tick += (s, e) => { if (!_mesgul) Kapat(); };
            PreviewMouseMove += (s, e) => HareketVar();
            PreviewKeyDown += (s, e) => HareketVar();
            DragOver += (s, e) => HareketVar();
            Drop += Birakildi;
            DragOver += (s, e) => { if (!Kasa.Acik) { e.Effects = DragDropEffects.None; e.Handled = true; } };
        }

        public void AcYaninda(Rect yer)
        {
            if (IsVisible && !_kapaniyor) { Kapat(); return; } // ikinci tık: kapat
            _kapaniyor = false;
            Tag = "serbest";
            _merkez = Animasyon.Yerlestir(this, yer);
            KilitEkraniniHazirla();
            Show();
            Yerel.OneGetir(this);
            _zamanlayici.Start();
            Animasyon.Belir(Panel, _merkez);
            Sifre.Focus();
        }

        void KilitEkraniniHazirla()
        {
            Icerik.Visibility = Visibility.Collapsed;
            KilitEkrani.Visibility = Visibility.Visible;
            KilitEkrani.BeginAnimation(OpacityProperty, null);
            KilitEkrani.Opacity = 1;
            KilitSimgesi.Text = "🔒";
            KilitOlcek.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty, null);
            KilitOlcek.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, null);
            KilitDonme.BeginAnimation(System.Windows.Media.RotateTransform.AngleProperty, null);
            Sifre.Clear(); Sifre2.Clear();
            bool ilk = !Kasa.Kurulu;
            Sifre2.Visibility = ilk ? Visibility.Visible : Visibility.Collapsed;
            AcButonu.Content = ilk ? "Şifreyi belirle" : "Kilidi aç";
            KilitMesaj.Text = ilk
                ? "İlk kullanım: bir şifre belirleyin ve tekrar yazın.\nŞifreyi unutursanız dosyalar KURTARILAMAZ."
                : "Şifrenizi girin";
            KilitMesaj.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, "YaziSoluk");
        }

        void Sifre_Tus(object s, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) Ac_Tik(null, null);
            else if (e.Key == Key.Escape) Kapat();
        }

        async void Ac_Tik(object s, RoutedEventArgs e)
        {
            if (_mesgul) return;
            string sifre = Sifre.Password;
            if (!Kasa.Kurulu)
            {
                if (sifre.Length < 4) { Hata("Yeni şifre en az 4 karakter olmalı"); return; }
                if (sifre != Sifre2.Password) { Hata("İki kutuya aynı şifreyi yazmalısın"); return; }
            }

            _mesgul = true;
            AcButonu.IsEnabled = false;
            KilitMesaj.Text = "Kontrol ediliyor…";
            // Anahtar türetme kasıtlı olarak yavaştır (kaba kuvvete karşı); arayüz donmasın diye arka planda
            bool ilk = !Kasa.Kurulu;
            bool basarili = await Task.Run(() => { if (ilk) { Kasa.Kur(sifre); return true; } return Kasa.KilidiAc(sifre); });
            AcButonu.IsEnabled = true;
            _mesgul = false;
            Sifre.Clear(); Sifre2.Clear();

            if (basarili) KilidiAcAnimasyonu();
            else { Hata("Yanlış şifre. Kurulumda belirlediğin kasa şifresini gir."); Sifre.Focus(); }
        }

        void Hata(string mesaj)
        {
            KilitMesaj.Text = mesaj;
            KilitMesaj.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0xFF, 0x70, 0x70));
            Animasyon.Salla(SifreAlani);
            Animasyon.Salla(KilitSimgesi);
        }

        /// <summary>Kilit açılır, döner, büyüyüp söner; ardından içerik süzülerek gelir.</summary>
        void KilidiAcAnimasyonu()
        {
            KilitSimgesi.Text = "🔓";
            var yay = new BackEase { Amplitude = 0.6, EasingMode = EasingMode.EaseOut };
            KilitDonme.BeginAnimation(System.Windows.Media.RotateTransform.AngleProperty,
                new DoubleAnimation(0, -18, TimeSpan.FromMilliseconds(260)) { EasingFunction = yay });
            var buyu = new DoubleAnimation(1, 1.6, TimeSpan.FromMilliseconds(420)) { BeginTime = TimeSpan.FromMilliseconds(180) };
            KilitOlcek.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty, buyu);
            KilitOlcek.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, buyu);
            var sol = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(300)) { BeginTime = TimeSpan.FromMilliseconds(260) };
            sol.Completed += (s, e) =>
            {
                KilitEkrani.Visibility = Visibility.Collapsed;
                Icerik.Visibility = Visibility.Visible;
                Icerik.Opacity = 0;
                Icerik.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(250)));
                Yenile();
            };
            KilitEkrani.BeginAnimation(OpacityProperty, sol);
        }

        void Yenile()
        {
            var ogeler = Kasa.Liste()
                .OrderBy(o => !o.Klasor).ThenBy(o => o.Ad)
                .Select(o => new Gorunum
                {
                    Kayit = o, Ad = o.Ad, Yol = o.Ad,
                    Ikon = o.Klasor ? Yerel.Simge(Veri.Klasor) : Yerel.Simge(Path.Combine(Veri.Klasor, "x" + Path.GetExtension(o.Ad)))
                }).ToList();
            Liste.ItemsSource = ogeler;
            Bilgi.Text = ogeler.Count == 0 ? "Boş · dosya sürükleyip bırakın" : ogeler.Count + " şifreli öğe";
            Animasyon.SirayaDiz(Liste);
        }

        async void Birakildi(object sender, DragEventArgs e)
        {
            if (!Kasa.Acik) return;
            var yollar = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (yollar == null) return;
            _mesgul = true;
            Bilgi.Text = "Şifreleniyor…";
            foreach (var yol in yollar)
            {
                if (Path.GetPathRoot(yol) == yol || Veri.IcindeMi(yol, Veri.Klasor)) continue;
                try { await Task.Run(() => Kasa.Ekle(yol)); }
                catch (Exception ex) { MessageBox.Show(yol + "\n\n" + ex.Message, "Şifrelenemedi"); }
            }
            _mesgul = false;
            Yenile();
        }

        Gorunum Secili { get { return Liste.SelectedItem as Gorunum; } }

        void Liste_CiftTik(object s, MouseButtonEventArgs e) { Ac2_Tik(null, null); }

        void Ac2_Tik(object s, RoutedEventArgs e)
        {
            if (Secili == null) return;
            _mesgul = true; // dosya açılınca odak kaybedilir; kasa hemen kapanmasın
            try { Kasa.Ac(Secili.Kayit); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Açılamadı"); }
            Dispatcher.BeginInvoke(new Action(() => _mesgul = false), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }

        async void Cikar_Tik(object s, RoutedEventArgs e)
        {
            if (Secili == null) return;
            var kayit = Secili.Kayit;
            _mesgul = true;
            try { await Task.Run(() => Kasa.Cikar(kayit, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), true)); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Çıkarılamadı"); }
            _mesgul = false;
            Yenile();
        }

        void Sil_Tik(object s, RoutedEventArgs e)
        {
            if (Secili == null) return;
            _mesgul = true;
            var cevap = MessageBox.Show("\"" + Secili.Ad + "\" kalıcı olarak silinsin mi? Bu geri alınamaz.",
                "Kasadan sil", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            _mesgul = false;
            if (cevap != MessageBoxResult.Yes) return;
            Kasa.Sil(Secili.Kayit);
            Yenile();
        }

        void Kapat_Tik(object s, RoutedEventArgs e) { Kapat(); }

        void Kapat()
        {
            if (!IsVisible || _kapaniyor) return;
            _kapaniyor = true;
            _zamanlayici.Stop();
            Kasa.Kilitle();
            Animasyon.Kaybol(Panel, _merkez, () =>
            {
                if (!_kapaniyor) return;
                _kapaniyor = false;
                Tag = null;
                Hide();
                Liste.ItemsSource = null;
            });
        }
    }
}
