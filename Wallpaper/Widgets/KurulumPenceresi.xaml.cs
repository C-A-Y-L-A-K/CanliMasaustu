using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Wallpaper.Core;

namespace Wallpaper.Widgets
{
    /// <summary>İlk açılışta kurulum, sonrasında "Ayarlar" olarak kullanılan sihirbaz.</summary>
    public partial class KurulumPenceresi : Window
    {
        internal Yapilandirma Sonuc { get; private set; }
        readonly Yapilandirma _y;
        int _adim = 1;
        PasswordBox _kasaSifre1, _kasaSifre2;
        readonly Dictionary<string, Action> _alanYenile = new Dictionary<string, Action>();
        readonly Dictionary<string, Func<Sekil>> _alanlar = new Dictionary<string, Func<Sekil>>(); // açık özelliklerin alanları

        internal KurulumPenceresi(Yapilandirma mevcut, bool ilkKurulum)
        {
            InitializeComponent();
            _y = mevcut;
            if (ilkKurulum)
            {   // İlk kurulumda önerilen varsayılanlar
                _y.Cep = _y.Pin = true;
            }
            SecCep.IsChecked = _y.Cep; SecKasa.IsChecked = _y.Kasa; SecPin.IsChecked = _y.Pin;
            SecKlasor.IsChecked = _y.Klasor; SecOyun.IsChecked = _y.Oyun; SecKoruyucu.IsChecked = _y.Koruyucu;
            VideoSesKaydirici.Value = _y.VideoSes;
            VideoSesYaz();
            SecBaslangic.IsChecked = _y.WindowsIleBaslat;
            if (!string.IsNullOrEmpty(_y.Video)) { ArkaVideo.IsChecked = true; VideoYazi.Text = "Video: " + Path.GetFileName(_y.Video); }
            Title = ilkKurulum ? "Canlı Masaüstü - Kurulum" : "Canlı Masaüstü - Ayarlar";

            // Tema önizlemesi: vazgeçilirse kayıtlı temaya geri dön
            string eskiTema = _y.Tema; double eskiSaydam = _y.Saydamlik;
            Closed += (s, e) => { if (DialogResult != true) Temalar.Uygula(eskiTema, eskiSaydam); };
            SaydamlikKaydirici.Value = _y.Saydamlik;
            TemalariOlustur();
            Goster(1, 0);
        }

        // ---------- Sayfa geçişleri ----------

        void Goster(int adim, int yon)
        {
            _adim = adim;
            HataYazi.Text = "";
            var sayfalar = new FrameworkElement[] { Sayfa1, Sayfa2, Sayfa3 };
            for (int i = 0; i < 3; i++) sayfalar[i].Visibility = i == adim - 1 ? Visibility.Visible : Visibility.Collapsed;
            var noktalar = new[] { Nokta1, Nokta2, Nokta3 };
            for (int i = 0; i < 3; i++)
                noktalar[i].SetResourceReference(Border.BackgroundProperty, i < adim ? "Vurgu" : "YuzeyAcik");

            AdimYazi.Text = new[] { "1/3 · Hangi özellikleri istiyorsun?", "2/3 · Masaüstünde yerlerini seç", "3/3 · Görünüm ve özet" }[adim - 1];
            GeriDugme.Visibility = adim == 1 ? Visibility.Hidden : Visibility.Visible;
            IleriDugme.Content = adim == 3 ? "Kurulumu tamamla ✓" : "İleri →";
            if (adim == 2) AlanlariOlustur();
            if (adim == 3) OzetiYaz();

            // Kayarak gelme efekti
            var sayfa = sayfalar[adim - 1];
            var kayma = new TranslateTransform();
            sayfa.RenderTransform = kayma;
            if (yon != 0)
            {
                kayma.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(60 * yon, 0, TimeSpan.FromMilliseconds(320))
                { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
                sayfa.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)));
            }
        }

        void Ileri_Tik(object s, RoutedEventArgs e)
        {
            if (_adim == 1)
            {
                _y.Cep = SecCep.IsChecked == true; _y.Kasa = SecKasa.IsChecked == true; _y.Pin = SecPin.IsChecked == true;
                _y.Klasor = SecKlasor.IsChecked == true; _y.Oyun = SecOyun.IsChecked == true; _y.Koruyucu = SecKoruyucu.IsChecked == true;
                _y.WindowsIleBaslat = SecBaslangic.IsChecked == true;
                if (ArkaWindows.IsChecked == true) _y.Video = "";
                else if (string.IsNullOrEmpty(_y.Video)) { Hata("Video duvar kağıdı için önce bir video seç."); return; }
                if (!(_y.Cep || _y.Kasa || _y.Pin || _y.Klasor || _y.Oyun || _y.Koruyucu)) { Hata("En az bir özellik seç."); return; }
                Goster(2, 1);
            }
            else if (_adim == 2)
            {
                if (_y.Klasor && (_y.Klasorler.Count == 0 || _y.KlasorAlani == null))
                { Hata("Klasör kısayolu için en az bir klasör ekle ve alanı seç."); return; }
                // Sonradan tekrar açılan bir özelliğin eski alanı başka bir alanla çakışabilir
                var dolu = _alanlar.Where(a => a.Value() != null).ToList();
                for (int i = 0; i < dolu.Count; i++)
                    for (int j = i + 1; j < dolu.Count; j++)
                        if (Sekil.Cakisir(dolu[i].Value(), dolu[j].Value()))
                        { Hata("\"" + dolu[i].Key + "\" ile \"" + dolu[j].Key + "\" alanları çakışıyor. Birini yeniden seç."); return; }
                if (_kasaSifre1 != null)
                {
                    if (_kasaSifre1.Password.Length < 4) { Hata("Kasa şifresi en az 4 karakter olmalı."); _kasaSifre1.Focus(); return; }
                    if (_kasaSifre1.Password != _kasaSifre2.Password) { Hata("Kasa şifreleri birbirini tutmuyor."); _kasaSifre2.Focus(); return; }
                }
                Goster(3, 1);
            }
            else
            {
                if (_y.Kasa && _kasaSifre1 != null && !Kasa.Kurulu)
                {
                    Kasa.Kur(_kasaSifre1.Password);
                    Kasa.Kilitle();
                }
                _y.Kaydet();
                Sonuc = _y;
                DialogResult = true;
            }
        }

        void Geri_Tik(object s, RoutedEventArgs e) { if (_adim > 1) Goster(_adim - 1, -1); }
        void Iptal_Tik(object s, RoutedEventArgs e) { DialogResult = false; }
        void Baslik_FareBas(object s, MouseButtonEventArgs e) { DragMove(); }

        void Hata(string mesaj)
        {
            HataYazi.Text = mesaj;
            Animasyon.Salla(HataYazi);
        }

        void VideoSes_Degisti(object s, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_y == null) return; // InitializeComponent sırasında
            _y.VideoSes = Math.Round(e.NewValue, 2);
            VideoSesYaz();
        }

        void VideoSesYaz() { VideoSesYazi.Text = _y.VideoSes <= 0 ? "Sessiz" : "%" + Math.Round(_y.VideoSes * 100); }

        void VideoSec_Tik(object s, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Title = "Duvar kağıdı videosu seç", Filter = "Videolar|*.mp4;*.wmv;*.avi;*.mov;*.mkv" };
            if (dlg.ShowDialog(this) != true) return;
            _y.Video = dlg.FileName;
            VideoYazi.Text = "Video: " + Path.GetFileName(dlg.FileName);
            ArkaVideo.IsChecked = true;
        }

        // ---------- 2. Adım: alan kartları ----------

        void AlanlariOlustur()
        {
            AlanListesi.Children.Clear();
            _alanYenile.Clear();
            _alanlar.Clear();
            if (!_y.Kasa) _kasaSifre1 = _kasaSifre2 = null;
            if (_y.Cep) AlanKarti("🔒 Gizli dosya cebi", "Seçmezsen sadece saatin yanındaki simgeden açılır.",
                () => _y.CepAlani, r => _y.CepAlani = r, null);
            if (_y.Kasa) AlanKarti("🛡️ Şifreli kasa", "Seçmezsen sadece saatin yanındaki simgeden açılır.",
                () => _y.KasaAlani, r => _y.KasaAlani = r, KasaSifreSatiri());
            if (_y.Klasor) AlanKarti("📁 Klasör kısayolu", "Klasörlerini ekle ve tıklanacak alanı seç. Alana tıklayınca hepsi bir panelde listelenir.",
                () => _y.KlasorAlani, r => _y.KlasorAlani = r, KlasorSatiri());
            if (_y.Oyun) AlanKarti("🎮 Oyun başlatıcı", "Seçmezsen saatin yanındaki simgeden açılır.",
                () => _y.OyunAlani, r => _y.OyunAlani = r, null);
            if (_y.Pin) BilgiKarti("🗂️ Yan panel", "Alan seçmen gerekmez: ekranın kenarında ince bir tutamak durur. Fareyi üstüne götürünce simge şeridi açılır. Şeridin başındaki tutamaktan sürükleyerek kenar boyunca kaydırabilir ya da sol / sağ / üst kenara taşıyabilirsin.", null);
            if (_y.Koruyucu) BilgiKarti("🌙 Ekran koruyucu", "Alan seçmen gerekmez. Ne kadar süre boşta kalınca açılsın?", KoruyucuSatiri());
        }

        void BilgiKarti(string baslik, string aciklama, FrameworkElement ek)
        {
            var b = KartKutusu();
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = baslik, Style = (Style)FindResource("KartBaslik") });
            sp.Children.Add(new TextBlock { Text = aciklama, Style = (Style)FindResource("KartAciklama") });
            if (ek != null) sp.Children.Add(ek);
            b.Child = sp;
            AlanListesi.Children.Add(b);
        }

        FrameworkElement KoruyucuSatiri()
        {
            var sp = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            foreach (int dk in new[] { 1, 3, 5, 10, 15, 30, 60 })
            {
                int d = dk;
                var r = new RadioButton { Content = d + " dk", GroupName = "Koruyucu", Margin = new Thickness(0, 0, 14, 4), IsChecked = _y.KoruyucuDakika == d, Cursor = Cursors.Hand };
                r.SetResourceReference(Control.ForegroundProperty, "Yazi");
                r.Checked += (s, e) => _y.KoruyucuDakika = d;
                sp.Children.Add(r);
            }
            return sp;
        }

        /// <summary>Kodla oluşturulan öğeyi tema rengine bağlar (tema değişince güncellenir).</summary>
        static T Renk<T>(T e, DependencyProperty ozellik, string kaynak) where T : FrameworkElement
        {
            e.SetResourceReference(ozellik, kaynak);
            return e;
        }

        static Border KartKutusu()
        {
            var b = new Border
            {
                CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 0, 0, 8),
                BorderThickness = new Thickness(1)
            };
            b.SetResourceReference(Border.BackgroundProperty, "Yuzey");
            b.SetResourceReference(Border.BorderBrushProperty, "YuzeyAcik");
            return b;
        }

        void AlanKarti(string baslik, string aciklama, Func<Sekil> oku, Action<Sekil> yaz, FrameworkElement ek)
        {
            _alanlar[baslik] = oku;
            var kutu = KartKutusu();
            var dp = new DockPanel();
            var dugmeler = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(dugmeler, Dock.Right);
            var sec = new Button { Style = (Style)FindResource("Dugme"), Padding = new Thickness(12, 6, 12, 6) };
            var temizle = new Button { Content = "Kaldır", Style = (Style)FindResource("IkincilDugme"), Margin = new Thickness(6, 0, 0, 0) };
            dugmeler.Children.Add(sec); dugmeler.Children.Add(temizle);
            dp.Children.Add(dugmeler);

            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = baslik, Style = (Style)FindResource("KartBaslik") });
            sp.Children.Add(new TextBlock { Text = aciklama, Style = (Style)FindResource("KartAciklama") });
            var durum = new TextBlock { FontSize = 12, Margin = new Thickness(0, 4, 0, 0) };
            sp.Children.Add(durum);
            if (ek != null) sp.Children.Add(ek);
            dp.Children.Add(sp);
            kutu.Child = dp;

            Action yenile = () =>
            {
                var sekil = oku();
                bool var = sekil != null;
                durum.Text = !var ? "Alan seçilmedi" : "✓ Alan seçildi (" +
                    (sekil.Tur == SekilTuru.Elips ? "daire/elips" : sekil.Tur == SekilTuru.Cokgen ? "özel şekil" : "dikdörtgen") + ")";
                if (var) durum.Foreground = new SolidColorBrush(Color.FromRgb(0x4C, 0xC2, 0x5E));
                else durum.SetResourceReference(TextBlock.ForegroundProperty, "YaziCokSoluk");
                sec.Content = var ? "Yeniden seç" : "Alanı seç";
                temizle.Visibility = var ? Visibility.Visible : Visibility.Collapsed;
            };
            sec.Click += (s, e) =>
            {
                var r = AlanSec(baslik, oku());
                if (r != null) { yaz(r); yenile(); }
            };
            temizle.Click += (s, e) => { yaz(null); yenile(); };
            yenile();
            AlanListesi.Children.Add(kutu);
        }

        /// <summary>Kasa ilk kez kuruluyorsa şifre belirleme alanı; kuruluysa bilgi satırı.</summary>
        FrameworkElement KasaSifreSatiri()
        {
            if (Kasa.Kurulu)
            {
                _kasaSifre1 = _kasaSifre2 = null;
                return new TextBlock { Text = "🔑 Kasa şifresi daha önce belirlenmiş. Kasayı açarken o şifreyi kullan.",
                    Foreground = new SolidColorBrush(Color.FromRgb(0x7E, 0xE0, 0x8A)), FontSize = 12, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap };
            }
            var sp = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            sp.Children.Add(Renk(new TextBlock { Text = "🔑 Kasa şifresini belirle (en az 4 karakter):", FontSize = 12 }, TextBlock.ForegroundProperty, "Yazi"));
            Func<PasswordBox> kutu = () =>
            {
                var pb = new PasswordBox
                {
                    Height = 30, FontSize = 13, Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(0, 6, 0, 0), Width = 260,
                    HorizontalAlignment = HorizontalAlignment.Left
                };
                pb.SetResourceReference(Control.BackgroundProperty, "YuzeyAcik");
                pb.SetResourceReference(Control.ForegroundProperty, "Yazi");
                pb.SetResourceReference(PasswordBox.CaretBrushProperty, "Yazi");
                pb.SetResourceReference(Control.BorderBrushProperty, "Kenarlik");
                return pb;
            };
            // Kartlar her girişte yeniden oluşturulur; yazılan şifre kaybolmasın
            string onceki1 = _kasaSifre1 != null ? _kasaSifre1.Password : "", onceki2 = _kasaSifre2 != null ? _kasaSifre2.Password : "";
            _kasaSifre1 = kutu(); _kasaSifre2 = kutu();
            _kasaSifre1.Password = onceki1; _kasaSifre2.Password = onceki2;
            sp.Children.Add(_kasaSifre1);
            sp.Children.Add(Renk(new TextBlock { Text = "Tekrar:", FontSize = 11, Margin = new Thickness(0, 4, 0, 0) }, TextBlock.ForegroundProperty, "YaziSoluk"));
            sp.Children.Add(_kasaSifre2);
            if (Kasa.SahipsizDosyaVar)
                sp.Children.Add(new TextBlock { Text = "⚠ Kasa klasöründe eski şifreli dosyalar var ama bilgi dosyaları silinmiş. Bu dosyalar yeni şifreyle açılamaz; silinmezler, \"eski_...\" klasörüne taşınırlar.",
                    Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x80, 0x80)), FontSize = 11, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap });
            sp.Children.Add(new TextBlock { Text = "⚠ Şifreyi unutursan kasadaki dosyalar kurtarılamaz.", Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0xC0, 0x60)), FontSize = 11, Margin = new Thickness(0, 6, 0, 0) });
            return sp;
        }

        /// <summary>Birden fazla klasör: liste + ekle/kaldır.</summary>
        FrameworkElement KlasorSatiri()
        {
            var kok = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            var liste = new StackPanel();
            var ekle = new Button { Content = "＋ Klasör ekle…", Style = (Style)FindResource("IkincilDugme"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 0) };
            Action yenile = null;
            yenile = () =>
            {
                liste.Children.Clear();
                if (_y.Klasorler.Count == 0)
                    liste.Children.Add(Renk(new TextBlock { Text = "Henüz klasör eklenmedi", FontSize = 12 }, TextBlock.ForegroundProperty, "YaziCokSoluk"));
                foreach (var k in _y.Klasorler.ToList())
                {
                    var yol = k;
                    var satir = new DockPanel { Margin = new Thickness(0, 0, 0, 3) };
                    var sil = new Button { Content = "✕", Style = (Style)FindResource("IkincilDugme"), Padding = new Thickness(8, 2, 8, 2) };
                    sil.Click += (s, e) => { _y.Klasorler.Remove(yol); yenile(); };
                    DockPanel.SetDock(sil, Dock.Right);
                    satir.Children.Add(sil);
                    satir.Children.Add(Renk(new TextBlock { Text = "📁 " + yol, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 8, 0) }, TextBlock.ForegroundProperty, "Yazi"));
                    liste.Children.Add(satir);
                }
            };
            ekle.Click += (s, e) =>
            {
                using (var dlg = new System.Windows.Forms.FolderBrowserDialog { Description = "Kısayol paneline eklenecek klasörü seç" })
                    if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK && !_y.Klasorler.Contains(dlg.SelectedPath, StringComparer.OrdinalIgnoreCase))
                    { _y.Klasorler.Add(dlg.SelectedPath); yenile(); }
            };
            yenile();
            kok.Children.Add(liste);
            kok.Children.Add(ekle);
            return kok;
        }

        /// <summary>Sihirbazı görünmez yapar, masaüstünde şekil çizdirir, ekrana oranlı şekli döndürür.</summary>
        Sekil AlanSec(string baslik, Sekil onceki)
        {
            // Not: Hide() kullanılamaz. ShowDialog ile açılmış bir pencere gizlenirse WPF onu
            // "iptal edildi" sayıp kapatır (ilk kurulumda bu programı kapatıyordu). Bu yüzden sadece görünmez yapıyoruz.
            Opacity = 0;
            IsHitTestVisible = false;
            try
            {
                // Diğer açık kısayolların alanları: seçici bunlarla çakışmaya izin vermez
                var digerleri = _alanlar
                    .Where(a => a.Key != baslik && a.Value() != null)
                    .Select(a => new KeyValuePair<string, Sekil>(a.Key, Yapilandirma.Ekrana(a.Value())))
                    .ToList();
                var secici = new AlanSecici(baslik + " için alanı çiz", onceki != null ? Yapilandirma.Ekrana(onceki) : null, digerleri);
                if (secici.ShowDialog() == true) return Yapilandirma.Orana(secici.Secim);
                return null;
            }
            finally { Opacity = 1; IsHitTestVisible = true; Activate(); }
        }

        // ---------- 3. Adım: temalar ----------

        void TemalariOlustur()
        {
            TemaListesi.Children.Clear();
            foreach (var t in Temalar.Liste)
            {
                var tema = t;
                bool secili = tema.Ad == _y.Tema;
                // Küçük önizleme kartı: tema zemini, vurgu çubuğu, yazı rengiyle ad
                var kart = new Border
                {
                    Width = 140, Height = 64, Margin = new Thickness(0, 0, 8, 8), CornerRadius = new CornerRadius(10), Cursor = Cursors.Hand,
                    Background = new SolidColorBrush(tema.Arka),
                    BorderBrush = new SolidColorBrush(secili ? tema.Vurgu : Color.FromArgb(0x55, 0x80, 0x80, 0x80)),
                    BorderThickness = new Thickness(secili ? 3 : 1)
                };
                var ic = new StackPanel { Margin = new Thickness(10, 8, 10, 8) };
                ic.Children.Add(new Border { Height = 6, Width = 46, CornerRadius = new CornerRadius(3), Background = new SolidColorBrush(tema.Vurgu), HorizontalAlignment = HorizontalAlignment.Left });
                ic.Children.Add(new TextBlock { Text = (secili ? "✓ " : "") + tema.Ad, Foreground = new SolidColorBrush(tema.Yazi), FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 0) });
                ic.Children.Add(new TextBlock { Text = tema.Acik ? "Açık" : "Koyu", Foreground = new SolidColorBrush(Color.FromArgb(0x99, tema.Yazi.R, tema.Yazi.G, tema.Yazi.B)), FontSize = 10 });
                kart.Child = ic;
                kart.MouseLeftButtonUp += (s, e) =>
                {
                    _y.Tema = tema.Ad;
                    Temalar.Uygula(_y.Tema, _y.Saydamlik);
                    TemalariOlustur();
                    OzetiYaz();
                };
                TemaListesi.Children.Add(kart);
            }
        }

        void Saydamlik_Degisti(object s, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_y == null) return; // InitializeComponent sırasında
            _y.Saydamlik = Math.Round(e.NewValue, 2);
            SaydamlikYazi.Text = "%" + Math.Round(_y.Saydamlik * 100);
            Temalar.Uygula(_y.Tema, _y.Saydamlik);
        }

        void OzetiYaz()
        {
            var satirlar = new List<string>();
            if (_y.Cep) satirlar.Add("🔒 Gizli cep  —  " + (_y.CepAlani != null ? "seçtiğin alanda" : "tepsi menüsünden"));
            if (_y.Kasa) satirlar.Add("🛡️ Şifreli kasa  —  " + (_y.KasaAlani != null ? "seçtiğin alanda" : "tepsi menüsünden") + (Kasa.Kurulu ? "" : " · şifre belirlendi"));
            if (_y.Pin) satirlar.Add("🗂️ Yan şerit  —  pinler, yapılacaklar, notlar, müzik");
            if (_y.Klasor) satirlar.Add("📁 Klasör kısayolu  —  " + _y.Klasorler.Count + " klasör");
            if (_y.Oyun) satirlar.Add("🎮 Oyun başlatıcı  —  " + (_y.OyunAlani != null ? "seçtiğin alanda" : "tepsi menüsünden"));
            if (_y.Koruyucu) satirlar.Add("🌙 Ekran koruyucu  —  " + _y.KoruyucuDakika + " dk boşta kalınca");
            satirlar.Add(string.IsNullOrEmpty(_y.Video) ? "🖼️ Windows duvar kağıdı" : "🎬 Video: " + Path.GetFileName(_y.Video) + (_y.VideoSes > 0 ? " · ses %" + Math.Round(_y.VideoSes * 100) : " · sessiz"));
            if (_y.WindowsIleBaslat) satirlar.Add("🚀 Windows ile başlar");
            satirlar.Add("🎨 Tema: " + _y.Tema);
            Ozet.Text = string.Join("\n", satirlar);
        }
    }
}
