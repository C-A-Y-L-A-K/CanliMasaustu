using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Wallpaper.Core;

namespace Wallpaper.Widgets
{
    /// <summary>
    /// Opera GX tarzı yan şerit. Ekranın sağ, sol ya da üst kenarında ince bir tutamak durur; fareyi üstüne götürünce
    /// simge şeridi kayarak çıkar (📌 Pinler · ✅ Yapılacaklar · 📝 Notlar · 🎵 Müzik · ⚙ Ayarlar), uzaklaşınca saklanır.
    /// Şeridin tutamağından sürükleyerek kenar boyunca ya da başka bir kenara taşınır.
    ///
    /// Pencere, o kenar boyunca SABİT bir alandır: hiçbir tıklamada taşınmaz/boyutlanmaz (titreme olmaz).
    /// Arka planı olmadığı için boş yerler tıklamayı alttaki masaüstüne geçirir.
    /// </summary>
    public partial class YanPanel : Window
    {
        enum Durum { Gizli, Serit, Panel, Muzik }
        enum Kenar { Sag, Sol, Ust }

        const double Kalin = 58, Bosluk = 8, PanelG = 360, MuzikG = 420, TutUzun = 110, TutKalin = 12;
        Durum _durum = Durum.Gizli;
        Kenar _kenar = Kenar.Sag;
        double _oran;          // şeridin merkezinin kenar boyunca konumu (0..1)
        Rect _seritEkran;      // şeridin ekrandaki yeri (müzik paneli bunun yanına açılır)
        RadioButton _acikDugme;
        MuzikPenceresi _muzik;

        readonly DispatcherTimer _acZamanlayici = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        readonly DispatcherTimer _gizleZamanlayici = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(550) };

        readonly ObservableCollection<Oge> _pinler = new ObservableCollection<Oge>();
        readonly ObservableCollection<Gorev> _gorevler = new ObservableCollection<Gorev>();
        readonly DispatcherTimer _notZamanlayici = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };

        public YanPanel()
        {
            InitializeComponent();
            SourceInitialized += (s, e) => Yerel.MasaustuneSabitle(this);
            KeyDown += (s, e) => { if (e.Key == Key.Escape) { if (_durum == Durum.Muzik) MuzikGizle(true); else PanelKapat(); } };
            Drop += Birakildi;
            DragEnter += (s, e) => { if (_durum != Durum.Panel) { if (_durum == Durum.Gizli) SeritiGoster(); SayfaAc(DugmePin); } };
            // Not: müzik paneli dışarı tıklanınca KAPANMAZ (sadece Pinler/Yapılacaklar/Notlar paneli kapanır)
            // Başka yere tıklayınca panel kapanır; dosya/klasöre tıklanırsa açık kalır (sürükleyip pinleyebilesin)
            MasaustuTiklama.DisariTiklaninca(this, () => { if (_durum == Durum.Panel) PanelKapat(); }, dosyalardaAcikKal: true);

            _oran = Yapilandirma.SayiOku("yanpanel.konum", 0.45);
            var k = Veri.Oku("yanpanel.kenar");
            _kenar = k == "sol" ? Kenar.Sol : k == "ust" ? Kenar.Ust : Kenar.Sag;

            // ---- Fareyle açılma / saklanma ----
            TutamakAlani.MouseEnter += (s, e) => { _acZamanlayici.Start(); Tutamak.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(150))); };
            TutamakAlani.MouseLeave += (s, e) => { _acZamanlayici.Stop(); Tutamak.BeginAnimation(OpacityProperty, new DoubleAnimation(0.55, TimeSpan.FromMilliseconds(250))); };
            _acZamanlayici.Tick += (s, e) => { _acZamanlayici.Stop(); if (_durum == Durum.Gizli) SeritiGoster(); };
            Serit.MouseEnter += (s, e) => _gizleZamanlayici.Stop();
            Panel.MouseEnter += (s, e) => _gizleZamanlayici.Stop();
            MouseLeave += (s, e) => { if (_durum == Durum.Serit) _gizleZamanlayici.Start(); };
            _gizleZamanlayici.Tick += (s, e) => { _gizleZamanlayici.Stop(); if (_durum == Durum.Serit && !Serit.IsMouseOver && !_suruklaniyor) SeritiGizle(); };
            SurukleOlaylari();

            // ---- Veriler ----
            foreach (var yol in Veri.Pinler()) _pinler.Add(Oge.Olustur(yol));
            PinListe.ItemsSource = _pinler;
            _pinler.CollectionChanged += (s, e) => { Veri.PinleriKaydet(_pinler.Select(p => p.Yol)); PinGuncelle(); };
            PinGuncelle();

            foreach (var g in Notlar.Gorevler()) GorevEkle(g);
            GorevListe.ItemsSource = _gorevler;
            _gorevler.CollectionChanged += (s, e) => GorevleriKaydet();
            GorevSayacGuncelle();

            NotKutusu.Text = Notlar.Not;
            _notZamanlayici.Tick += (s, e) => { _notZamanlayici.Stop(); Notlar.NotKaydet(NotKutusu.Text); NotDurum.Text = "✓ Kaydedildi"; };

            // Görev çubuğu taşınırsa / çözünürlük değişirse yeniden yerleş
            System.ComponentModel.PropertyChangedEventHandler alanDegisti = (s, e) => { if (e.PropertyName == "WorkArea") Dispatcher.BeginInvoke(new Action(KenaraYerles)); };
            SystemParameters.StaticPropertyChanged += alanDegisti;
            Closed += (s, e) =>
            {
                SystemParameters.StaticPropertyChanged -= alanDegisti;
                if (_notZamanlayici.IsEnabled) Notlar.NotKaydet(NotKutusu.Text);
                if (_muzik != null) _muzik.Close();
            };

            KenaraYerles();
        }

        // ======================= Yerleşim =======================

        static Rect A { get { return SystemParameters.WorkArea; } }
        bool Dikey { get { return _kenar != Kenar.Ust; } }
        double PanelY { get { return Dikey ? Math.Min(600, A.Height - 40) : Math.Min(560, A.Height - Kalin - Bosluk - 20); } }
        static double Sinirla(double v, double en_az, double en_cok) { return en_cok < en_az ? en_az : Math.Max(en_az, Math.Min(v, en_cok)); }
        static void Yer(UIElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); }

        double SeritUzunlugu
        {
            get
            {
                // Gizliyken (Collapsed) yapılmış eski ölçüm (0) önbellekte kalır; geçersiz kılmazsak şerit yanlış yerde
                // belirip sonra doğru yerine atlardı.
                var v = Serit.Visibility; Serit.Visibility = Visibility.Visible;
                Serit.InvalidateMeasure();
                Serit.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                double uzunluk = Dikey ? Serit.DesiredSize.Height : Serit.DesiredSize.Width; // gizlemeden ÖNCE oku (gizli öğenin boyu 0 sayılır)
                Serit.Visibility = v;
                return uzunluk;
            }
        }

        /// <summary>Kenara göre pencerenin sabit alanını ve parçaların yönünü/şeklini ayarlar.</summary>
        void KenaraYerles()
        {
            var a = A;
            bool d = Dikey;
            SeritIcerik.Orientation = d ? Orientation.Vertical : Orientation.Horizontal;
            foreach (var b in new[] { DugmePin, DugmeGorev, DugmeNot, DugmeMuzik })
                b.Margin = d ? new Thickness(0, 3, 0, 3) : new Thickness(3, 0, 3, 0);
            SurukleSimge.Text = d ? "\uE76F" : "\uE784"; // yatay / dikey kavrama çizgileri
            Surukle.Width = d ? 44 : 18; Surukle.Height = d ? 18 : 44;
            Surukle.Margin = d ? new Thickness(0, 0, 0, 4) : new Thickness(0, 0, 4, 0);
            Serit.Padding = d ? new Thickness(6, 6, 6, 8) : new Thickness(6, 6, 8, 6);
            Serit.Width = d ? Kalin : double.NaN; Serit.Height = d ? double.NaN : Kalin;
            switch (_kenar)
            {
                case Kenar.Sag: Serit.CornerRadius = new CornerRadius(14, 0, 0, 14); Serit.BorderThickness = new Thickness(1, 1, 0, 1); break;
                case Kenar.Sol: Serit.CornerRadius = new CornerRadius(0, 14, 14, 0); Serit.BorderThickness = new Thickness(0, 1, 1, 1); break;
                default: Serit.CornerRadius = new CornerRadius(0, 0, 14, 14); Serit.BorderThickness = new Thickness(1, 0, 1, 1); break;
            }

            TutamakAlani.Width = d ? TutKalin : TutUzun; TutamakAlani.Height = d ? TutUzun : TutKalin;
            Tutamak.Width = d ? 5 : 96; Tutamak.Height = d ? 96 : 5;
            Tutamak.HorizontalAlignment = _kenar == Kenar.Sol ? HorizontalAlignment.Left : _kenar == Kenar.Sag ? HorizontalAlignment.Right : HorizontalAlignment.Center;
            Tutamak.VerticalAlignment = _kenar == Kenar.Ust ? VerticalAlignment.Top : VerticalAlignment.Center;
            Tutamak.Margin = _kenar == Kenar.Sag ? new Thickness(0, 0, 2, 0) : _kenar == Kenar.Sol ? new Thickness(2, 0, 0, 0) : new Thickness(0, 2, 0, 0);
            Panel.Height = PanelY;

            // Pencere: kenar boyunca sabit alan
            if (d) { Width = Kalin + Bosluk + PanelG; Height = a.Height; Top = a.Top; Left = _kenar == Kenar.Sag ? a.Right - Width : a.Left; }
            else { Width = a.Width; Height = Kalin + Bosluk + PanelY; Left = a.Left; Top = a.Top; }
            Yerlestir();
        }

        /// <summary>Duruma göre tutamağı, şeridi ve paneli pencerenin içinde konumlar (pencere kıpırdamaz).</summary>
        void Yerlestir()
        {
            double W = Width, H = Height;
            bool d = Dikey;
            double boy = d ? H : W;
            double merkez = _oran * boy;

            // Önce şeridin yeri; tutamak şeridin TAM ortasına hizalanır (fareyle açılınca şerit tutamağın olduğu yerde belirir)
            double L = SeritUzunlugu;
            double s = Sinirla(merkez - L / 2, 8, boy - L - 8);
            double t = Sinirla(s + L / 2 - TutUzun / 2, 0, boy - TutUzun);

            TutamakAlani.Visibility = _durum == Durum.Gizli ? Visibility.Visible : Visibility.Collapsed;
            if (d) Yer(TutamakAlani, _kenar == Kenar.Sag ? W - TutKalin : 0, t); else Yer(TutamakAlani, t, 0);

            Serit.Visibility = _durum == Durum.Gizli ? Visibility.Collapsed : Visibility.Visible;
            double sx = d ? (_kenar == Kenar.Sag ? W - Kalin : 0) : s, sy = d ? s : 0;
            Yer(Serit, sx, sy);
            _seritEkran = d ? new Rect(Left + sx, Top + sy, Kalin, L) : new Rect(Left + sx, Top + sy, L, Kalin);

            Panel.Visibility = _durum == Durum.Panel ? Visibility.Visible : Visibility.Collapsed;
            if (_durum == Durum.Panel)
            {
                double py = PanelY;
                Panel.Height = py;
                if (d) Yer(Panel, _kenar == Kenar.Sag ? W - Kalin - Bosluk - PanelG : Kalin + Bosluk, Sinirla(s + L / 2 - py / 2, 20, H - py - 20));
                else Yer(Panel, Sinirla(s + L / 2 - PanelG / 2, 20, W - PanelG - 20), Kalin + Bosluk);
            }
            if (_durum == Durum.Muzik && _muzik != null) _muzik.Goster(MuzikAlani());
        }

        /// <summary>Müzik panelinin ekrandaki yeri: diğer paneller gibi şeridin hemen yanı.</summary>
        Rect MuzikAlani()
        {
            var a = A; var r = _seritEkran;
            double w = MuzikG, h = Math.Min(660, a.Height - 40);
            if (!Dikey)
            {
                h = Math.Min(620, a.Bottom - r.Bottom - Bosluk - 20);
                return new Rect(Sinirla(r.Left + r.Width / 2 - w / 2, a.Left + 20, a.Right - w - 20), r.Bottom + Bosluk, w, h);
            }
            double y = Sinirla(r.Top + r.Height / 2 - h / 2, a.Top + 20, a.Bottom - h - 20);
            return _kenar == Kenar.Sag ? new Rect(r.Left - Bosluk - w, y, w, h) : new Rect(r.Right + Bosluk, y, w, h);
        }

        /// <summary>Yerinde belirme/kaybolma (kayma yok): sadece saydamlık.</summary>
        static void Sol(UIElement e, bool goster, double ms, Action bitince = null)
        {
            var a = new DoubleAnimation(goster ? 0 : e.Opacity, goster ? 1 : 0, TimeSpan.FromMilliseconds(ms));
            if (bitince != null) a.Completed += (s, ev) => bitince();
            e.BeginAnimation(OpacityProperty, a);
        }

        void SeritiGoster()
        {
            _durum = Durum.Serit;
            Yerlestir();
            Sol(Serit, true, 170);
        }

        void SeritiGizle()
        {
            Sol(Serit, false, 160, () =>
            {
                if (_durum != Durum.Serit) return;
                _durum = Durum.Gizli;
                Yerlestir();
                Serit.BeginAnimation(OpacityProperty, null);
                Serit.Opacity = 1;
            });
        }

        /// <summary>Şeritte bir bölümü açar (aynı bölüme tekrar tıklanırsa kapatır).</summary>
        void SayfaAc(RadioButton dugme)
        {
            if (_durum == Durum.Panel && _acikDugme == dugme) { PanelKapat(); return; }
            if (_durum == Durum.Muzik) MuzikGizle(false);
            bool yeniAciliyor = _durum != Durum.Panel;
            _acikDugme = dugme;
            dugme.IsChecked = true;

            FrameworkElement hedef = dugme == DugmeGorev ? SayfaGorev : dugme == DugmeNot ? (FrameworkElement)SayfaNot : SayfaPin;
            foreach (var p in new FrameworkElement[] { SayfaPin, SayfaGorev, SayfaNot }) p.Visibility = p == hedef ? Visibility.Visible : Visibility.Collapsed;
            PanelSimge.Text = (string)dugme.Content;
            PanelBaslik.Text = dugme == DugmeGorev ? "Yapılacaklar" : dugme == DugmeNot ? "Notlar" : "Pinler";

            _durum = Durum.Panel;
            _gizleZamanlayici.Stop();
            Tag = "serbest"; // açıkken normal pencere gibi (klavye odağı alabilsin)
            Yerlestir();
            Serit.BeginAnimation(OpacityProperty, null); Serit.Opacity = 1;
            Yerel.OneGetir(this);

            if (yeniAciliyor) Sol(Panel, true, 200);
            hedef.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)));

            if (hedef == SayfaPin) Animasyon.SirayaDiz(PinListe);
            if (hedef == SayfaNot) NotKutusu.Focus();
            if (hedef == SayfaGorev) YeniGorev.Focus();
        }

        void PanelKapat()
        {
            if (_durum != Durum.Panel) return;
            if (_acikDugme != null) _acikDugme.IsChecked = false;
            _acikDugme = null;
            Sol(Panel, false, 160, () =>
            {
                if (_durum != Durum.Panel || _acikDugme != null) return;
                _durum = Durum.Serit;
                Tag = null;
                Yerel.MasaustuKatmaninaDon(this); // uygulamaların altına geri in
                Yerlestir();
                if (!Serit.IsMouseOver) SeritiGizle();
            });
        }

        void Kapat_Tik(object s, RoutedEventArgs e) { PanelKapat(); }
        void Serit_Tik(object s, RoutedEventArgs e) { SayfaAc((RadioButton)s); }

        /// <summary>Tepsi menüsünden: şeridi ve pinler panelini aç/kapat.</summary>
        public void AcKapat()
        {
            if (_durum == Durum.Panel) PanelKapat();
            else { if (_durum == Durum.Gizli) SeritiGoster(); SayfaAc(DugmePin); }
        }

        // ======================= Müzik (şeride bağlı panel) =======================

        void Muzik_Tik(object s, RoutedEventArgs e) { MuzikAcKapat(); }

        /// <summary>
        /// Müzik paneli şeride bağlıdır: şeridin yanında açılır, şeritle birlikte taşınır.
        /// Başka yere tıklayınca kapanmaz; ✕, Esc ya da müzik simgesine tekrar tıklayınca kapanır (müzik çalmaya devam eder).
        /// </summary>
        public void MuzikAcKapat()
        {
            if (_durum == Durum.Muzik) { MuzikGizle(true); return; }
            if (_muzik == null)
            {
                _muzik = new MuzikPenceresi();
                _muzik.Gizlendi += () => { if (_durum == Durum.Muzik) MuzikGizle(true); };
            }
            if (_durum == Durum.Panel)
            {
                if (_acikDugme != null) _acikDugme.IsChecked = false;
                _acikDugme = null;
                Panel.BeginAnimation(OpacityProperty, null);
            }
            _durum = Durum.Muzik;
            _gizleZamanlayici.Stop();
            DugmeMuzik.IsChecked = true;
            Tag = "serbest";
            Yerlestir(); // şerit görünür + müzik paneli şeridin yanına yerleşir
            Serit.BeginAnimation(OpacityProperty, null); Serit.Opacity = 1;
            Yerel.OneGetir(this);
            _muzik.Ac();
        }

        void MuzikGizle(bool seridiDe)
        {
            DugmeMuzik.IsChecked = false;
            if (_muzik != null) _muzik.Gizle();
            if (_durum != Durum.Muzik) return;
            _durum = Durum.Serit;
            if (!seridiDe) return;
            Tag = null;
            Yerel.MasaustuKatmaninaDon(this);
            Yerlestir();
            if (!Serit.IsMouseOver) SeritiGizle();
        }

        // ======================= Sürükleyerek taşıma (kenar boyunca ya da başka kenara) =======================

        bool _suruklaniyor;

        Point FareEkran()
        {
            var p = System.Windows.Forms.Control.MousePosition;
            var dpi = VisualTreeHelper.GetDpi(this);
            return new Point(p.X / dpi.DpiScaleX, p.Y / dpi.DpiScaleY);
        }

        void SurukleOlaylari()
        {
            double tutmaFarki = 0; // tutulan nokta ile şerit merkezi arasındaki mesafe (kenar boyunca)
            Surukle.MouseLeftButtonDown += (s, e) =>
            {
                if (_durum == Durum.Panel) PanelKapat();
                var p = FareEkran();
                tutmaFarki = Dikey ? (_seritEkran.Top + _seritEkran.Height / 2 - p.Y) : (_seritEkran.Left + _seritEkran.Width / 2 - p.X);
                _suruklaniyor = true;
                Surukle.CaptureMouse();
                e.Handled = true;
            };
            Surukle.MouseMove += (s, e) =>
            {
                if (!_suruklaniyor) return;
                var p = FareEkran(); var a = A;
                // Fareye en yakın kenar (sağ / sol / üst)
                double dSol = p.X - a.Left, dSag = a.Right - p.X, dUst = p.Y - a.Top;
                var yeni = dUst < Math.Min(dSol, dSag) ? Kenar.Ust : dSol < dSag ? Kenar.Sol : Kenar.Sag;
                if (yeni != _kenar)
                {
                    _kenar = yeni;
                    KenaraYerles();
                    tutmaFarki = SeritUzunlugu / 2 - 9; // kavrama yeri şeridin başında
                }
                double boy = Dikey ? a.Height : a.Width;
                double konum = Dikey ? p.Y - a.Top : p.X - a.Left;
                _oran = Sinirla((konum + tutmaFarki) / boy, 0, 1);
                Yerlestir();
            };
            Surukle.MouseLeftButtonUp += (s, e) =>
            {
                if (!_suruklaniyor) return;
                _suruklaniyor = false;
                Surukle.ReleaseMouseCapture();
                Veri.Yaz("yanpanel.konum", _oran.ToString(CultureInfo.InvariantCulture));
                Veri.Yaz("yanpanel.kenar", _kenar == Kenar.Sol ? "sol" : _kenar == Kenar.Ust ? "ust" : "sag");
            };
        }

        // ======================= Pinler =======================

        void PinGuncelle() { PinBos.Visibility = _pinler.Count == 0 ? Visibility.Visible : Visibility.Collapsed; }

        void Birakildi(object sender, DragEventArgs e)
        {
            var yollar = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (yollar == null) return;
            SayfaAc(DugmePin);
            foreach (var yol in yollar)
                if (!_pinler.Any(p => string.Equals(p.Yol, yol, StringComparison.OrdinalIgnoreCase)))
                    _pinler.Add(Oge.Olustur(yol));
        }

        Oge SeciliPin { get { return PinListe.SelectedItem as Oge; } }

        void Pin_Tik(object s, MouseButtonEventArgs e)
        {
            var oge = (e.OriginalSource as FrameworkElement)?.DataContext as Oge;
            if (oge != null) oge.Ac();
        }

        void PinAc_Tik(object s, RoutedEventArgs e) { if (SeciliPin != null) SeciliPin.Ac(); }
        void PinKaldir_Tik(object s, RoutedEventArgs e) { if (SeciliPin != null) _pinler.Remove(SeciliPin); }
        void PinSol_Tik(object s, RoutedEventArgs e) { PinKaydir(-1); }
        void PinSag_Tik(object s, RoutedEventArgs e) { PinKaydir(1); }

        void PinKonum_Tik(object s, RoutedEventArgs e)
        {
            if (SeciliPin != null && (File.Exists(SeciliPin.Yol) || Directory.Exists(SeciliPin.Yol)))
                System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + SeciliPin.Yol + "\"");
        }

        void PinKaydir(int yon)
        {
            if (SeciliPin == null) return;
            int i = _pinler.IndexOf(SeciliPin), j = i + yon;
            if (j >= 0 && j < _pinler.Count) _pinler.Move(i, j);
        }

        // ======================= Yapılacaklar =======================

        void GorevEkle(Gorev g)
        {
            g.PropertyChanged += (s, e) => GorevleriKaydet();
            _gorevler.Add(g);
        }

        void GorevleriKaydet() { Notlar.GorevleriKaydet(_gorevler); GorevSayacGuncelle(); }

        void GorevSayacGuncelle()
        {
            int tamam = _gorevler.Count(g => g.Tamam);
            GorevSayac.Text = _gorevler.Count == 0 ? "Liste boş" : tamam + " / " + _gorevler.Count + " tamamlandı";
            GorevIlerleme.BeginAnimation(System.Windows.Controls.Primitives.RangeBase.ValueProperty,
                new DoubleAnimation(_gorevler.Count == 0 ? 0 : (double)tamam / _gorevler.Count, TimeSpan.FromMilliseconds(300)));
            TemizleDugme.Visibility = tamam > 0 ? Visibility.Visible : Visibility.Collapsed;
            YeniGorevIpucu.Visibility = string.IsNullOrEmpty(YeniGorev.Text) ? Visibility.Visible : Visibility.Collapsed;
        }

        void YeniGorev_Tus(object s, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) GorevEkle_Tik(null, null);
            YeniGorevIpucu.Visibility = Visibility.Collapsed;
        }

        void GorevEkle_Tik(object s, RoutedEventArgs e)
        {
            var metin = YeniGorev.Text.Trim();
            if (metin.Length == 0) return;
            GorevEkle(new Gorev { Metin = metin });
            YeniGorev.Clear();
            YeniGorev.Focus();
            GorevSayacGuncelle();
        }

        void GorevSil_Tik(object s, RoutedEventArgs e)
        {
            var g = (s as FrameworkElement)?.DataContext as Gorev;
            if (g != null) _gorevler.Remove(g);
        }

        void Temizle_Tik(object s, RoutedEventArgs e)
        {
            foreach (var g in _gorevler.Where(x => x.Tamam).ToList()) _gorevler.Remove(g);
        }

        // ======================= Notlar =======================

        void Not_Degisti(object s, TextChangedEventArgs e)
        {
            if (!IsLoaded) return;
            NotDurum.Text = "Yazılıyor…";
            _notZamanlayici.Stop();
            _notZamanlayici.Start(); // yazmayı bırakınca kaydet
        }

    }
}
