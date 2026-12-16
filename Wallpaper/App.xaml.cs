using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using Wallpaper.Core;
using Wallpaper.Widgets;
using Forms = System.Windows.Forms;

namespace Wallpaper
{
    public partial class App : Application
    {
        Yapilandirma _y;
        readonly List<Window> _pencereler = new List<Window>();
        MainWindow _arkaPlan;
        CepPenceresi _cep;
        YanPanel _yanPanel;
        KasaPenceresi _kasa;
        OyunPenceresi _oyun;
        KlasorPenceresi _klasor;
        EkranKoruyucu _koruyucu;
        Forms.NotifyIcon _tepsi;
        readonly DispatcherTimer _bostaKontrol = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        bool _duraklatildi, _ayarAcik;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            Kasa.GeciciTemizle();
            var kayitli = Yapilandirma.Yukle();
            Temalar.Uygula(kayitli.Tema, kayitli.Saydamlik);
            MasaustuTiklama.Baslat();

            _tepsi = new Forms.NotifyIcon
            {
                Icon = UygulamaSimgesi(),
                Text = "Canlı Masaüstü",
                Visible = true
            };
            _tepsi.DoubleClick += (s, a) => AyarlariAc();
            // Sağ tık: menüyü kısa bir gecikmeyle aç (gizli simgeler paneli önce kapansın, odak bize kalsın)
            _tepsi.MouseUp += (s, a) =>
            {
                if (a.Button != Forms.MouseButtons.Right) return;
                var gecikme = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
                gecikme.Tick += (s2, a2) => { gecikme.Stop(); MenuyuAc(); };
                gecikme.Start();
            };

            // İlk çalıştırma: kurulum sihirbazı. Kurulum yapılmışsa ayarlar AppData'dan yüklenir.
            if (!Yapilandirma.KurulumYapildi)
            {
                var kurulum = new KurulumPenceresi(Yapilandirma.Yukle(), true);
                if (kurulum.ShowDialog() != true) { Shutdown(); return; }
                _tepsi.ShowBalloonTip(4000, "Canlı Masaüstü hazır",
                    "Ayarları değiştirmek için bu simgeye sağ tıklayıp \"Ayarlar…\"ı seç.", Forms.ToolTipIcon.Info);
            }

            // Müzik çalarken duvar kağıdı videosunun sesi kısılsın (iki ses karışmasın)
            MuzikPenceresi.CalmaDegisti += caliyor => { if (_arkaPlan != null) _arkaPlan.MuzikIcinKis(caliyor); };

            UygulamalarListesineKaydet();
            _bostaKontrol.Tick += (s, a) => BostaKontrol();
            _bostaKontrol.Start();
            Uygula(Yapilandirma.Yukle());
        }

        /// <summary>Yapılandırmaya göre tüm pencereleri (yeniden) oluşturur.</summary>
        void Uygula(Yapilandirma y)
        {
            MasaustuTiklama.Temizle();
            Temalar.Uygula(y.Tema, y.Saydamlik);
            foreach (var w in _pencereler) w.Close();
            _pencereler.Clear();
            _arkaPlan = null; _cep = null; _yanPanel = null; _kasa = null; _oyun = null; _klasor = null;
            Kasa.Kilitle();
            _y = y;

            if (!string.IsNullOrEmpty(y.Video) && System.IO.File.Exists(y.Video))
            {
                _arkaPlan = Ekle(new MainWindow());
                _arkaPlan.SesAyarla(y.VideoSes);
                _arkaPlan.MuzikIcinKis(MuzikPenceresi.CaliyorMu);
                _arkaPlan.Show();
            }
            else Yerel.DuvarKagidiniYenile(); // video kapatıldıysa Windows duvar kağıdını geri çiz

            if (y.Pin)
            {
                _yanPanel = Ekle(new YanPanel());
                _yanPanel.Show();
            }

            if (y.Cep)
            {
                _cep = Ekle(new CepPenceresi());
                if (y.CepAlani != null) MasaustuTiklama.Ekle(y.CepAlani, r => _cep.AcYaninda(r));
            }
            if (y.Kasa)
            {
                _kasa = Ekle(new KasaPenceresi());
                if (y.KasaAlani != null) MasaustuTiklama.Ekle(y.KasaAlani, r => _kasa.AcYaninda(r));
            }
            if (y.Oyun)
            {
                _oyun = Ekle(new OyunPenceresi());
                if (y.OyunAlani != null) MasaustuTiklama.Ekle(y.OyunAlani, r => _oyun.AcYaninda(r));
            }
            if (y.Klasor && y.Klasorler.Count > 0)
            {
                _klasor = Ekle(new KlasorPenceresi(y.Klasorler));
                if (y.KlasorAlani != null) MasaustuTiklama.Ekle(y.KlasorAlani, r => _klasor.AcYaninda(r));
            }
        }

        T Ekle<T>(T w) where T : Window { _pencereler.Add(w); return w; }

        /// <summary>Tepsiden açılan paneller, saatin hemen üstünde belirir.</summary>
        static Rect TepsiKonumu
        {
            get { var a = SystemParameters.WorkArea; return new Rect(a.Right - 60, a.Bottom, 40, 0); }
        }

        static System.Drawing.Icon UygulamaSimgesi()
        {
            var akis = GetResourceStream(new Uri("pack://application:,,,/Wallpaper;component/Assets/uygulama.ico")).Stream;
            return new System.Drawing.Icon(akis, Forms.SystemInformation.SmallIconSize);
        }

        /// <summary>Temaya uyan tepsi menüsü; her açılışta güncel duruma göre kurulur.</summary>
        TepsiMenusu _menu;

        void MenuyuAc()
        {
            if (_y == null) return;
            if (_menu != null) _menu.Kapat(); // açık kalmış eski menü varsa
            var m = _menu = new TepsiMenusu("Tema: " + _y.Tema);
            m.Closed += (s, a) => { if (_menu == m) _menu = null; };
            m.Ekle("\uE713", "Ayarlar", AyarlariAc);
            m.Ayirici();
            if (_yanPanel != null) m.Ekle("\uE8A0", "Yan şeridi aç", () => _yanPanel.AcKapat());
            if (_yanPanel != null) m.Ekle("\uEC4F", "Müzik", () => _yanPanel.MuzikAcKapat());
            if (_cep != null) m.Ekle("\uE72E", "Gizli cep", () => _cep.AcYaninda(TepsiKonumu));
            if (_kasa != null) m.Ekle("\uEA18", "Şifreli kasa", () => _kasa.AcYaninda(TepsiKonumu));
            if (_oyun != null) m.Ekle("\uE7FC", "Oyunlar", () => _oyun.AcYaninda(TepsiKonumu));
            if (_klasor != null) m.Ekle("\uE8B7", "Klasörler", () => _klasor.AcYaninda(TepsiKonumu));
            if (_y.Koruyucu) m.Ekle("\uE708", "Ekran koruyucuyu başlat", KoruyucuyuAc);
            if (_arkaPlan != null)
            {
                m.Ayirici();
                m.Ekle(_duraklatildi ? "\uE768" : "\uE769", _duraklatildi ? "Videoyu devam ettir" : "Videoyu duraklat", () =>
                { _duraklatildi = !_duraklatildi; _arkaPlan.Duraklat(_duraklatildi); });
                m.Kaydirici("\uE767", "Video sesi", _arkaPlan.Ses, d =>
                {
                    _arkaPlan.SesAyarla(d);
                    _y.VideoSes = d;
                    Veri.Yaz("video.ses", d.ToString(System.Globalization.CultureInfo.InvariantCulture));
                });
            }
            m.Ayirici();
            if (System.IO.File.Exists(KaldirmaProgrami)) m.Ekle("\uE74D", "Programı kaldır…", () =>
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(KaldirmaProgrami) { UseShellExecute = true }));
            m.Ekle("\uE7E8", "Çıkış", Shutdown);
            m.Ac();
        }

        // ---------- Kaldırma ----------

        static string ProgramKlasoru { get { return System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location); } }
        static string KaldirmaProgrami { get { return System.IO.Path.Combine(ProgramKlasoru, "Uninstall.exe"); } }

        /// <summary>
        /// Windows Ayarlar → Uygulamalar listesine "Canlı Masaüstü" olarak eklenir; oradan "Kaldır" denince Uninstall.exe açılır.
        /// Yalnızca kullanıcıya özel kayıt (HKCU) kullanılır, yönetici izni gerekmez. Uninstall.exe yoksa (ör. Visual Studio'dan
        /// çalıştırılan geliştirme sürümü) kayıt yapılmaz.
        /// </summary>
        static void UygulamalarListesineKaydet()
        {
            if (!System.IO.File.Exists(KaldirmaProgrami)) return;
            try
            {
                string exe = System.Reflection.Assembly.GetExecutingAssembly().Location;
                long boyutKb = new System.IO.DirectoryInfo(ProgramKlasoru).EnumerateFiles("*", System.IO.SearchOption.AllDirectories).Sum(f => f.Length) / 1024;
                using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\CanliMasaustu"))
                {
                    k.SetValue("DisplayName", "Canlı Masaüstü");
                    k.SetValue("DisplayVersion", "1.1.1");
                    k.SetValue("Publisher", "C-A-Y-L-A-K");
                    k.SetValue("DisplayIcon", exe);
                    k.SetValue("InstallLocation", ProgramKlasoru);
                    k.SetValue("UninstallString", "\"" + KaldirmaProgrami + "\"");
                    k.SetValue("URLInfoAbout", "https://github.com/C-A-Y-L-A-K/CanliMasaustu");
                    k.SetValue("NoModify", 1, Microsoft.Win32.RegistryValueKind.DWord);
                    k.SetValue("NoRepair", 1, Microsoft.Win32.RegistryValueKind.DWord);
                    k.SetValue("EstimatedSize", (int)boyutKb, Microsoft.Win32.RegistryValueKind.DWord);
                }
            }
            catch { /* kayıt yapılamazsa program yine çalışır */ }
        }

        // ---------- Ekran koruyucu ----------

        void BostaKontrol()
        {
            if (_y == null || !_y.Koruyucu || _koruyucu != null || _ayarAcik) return;
            if (Yerel.BostaGecenSure() < TimeSpan.FromMinutes(_y.KoruyucuDakika)) return;
            if (Yerel.TamEkranUygulamaVar()) return; // oyun / tam ekran video
            KoruyucuyuAc();
        }

        void KoruyucuyuAc()
        {
            if (_koruyucu != null) return;
            // Duvar kağıdı videosu ekran koruyucu boyunca duraklatılır (sesi gelmesin); ekran koruyucu videoyu kaldığı yerden oynatır
            bool videoDurdu = false;
            TimeSpan konum = TimeSpan.Zero;
            if (_arkaPlan != null && !_duraklatildi)
            {
                konum = _arkaPlan.Konum;
                _arkaPlan.Duraklat(true);
                videoDurdu = true;
            }
            var k = _koruyucu = new EkranKoruyucu(_y.Video, konum);
            k.Closed += (s, a) =>
            {
                if (videoDurdu && _arkaPlan != null)
                {
                    _arkaPlan.Konum = k.VideoKonumu; // ekran koruyucuda kaldığı yerden devam
                    _arkaPlan.Duraklat(false);
                }
                _koruyucu = null;
            };
            k.Show();
        }

        void AyarlariAc()
        {
            if (_ayarAcik) return;
            _ayarAcik = true;
            try
            {
                var ayar = new KurulumPenceresi(Yapilandirma.Yukle(), false);
                if (ayar.ShowDialog() == true) Uygula(ayar.Sonuc);
            }
            finally { _ayarAcik = false; }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            if (_tepsi != null) { _tepsi.Visible = false; _tepsi.Dispose(); }
            MasaustuTiklama.Durdur();
            Kasa.Kilitle();
            Kasa.GeciciTemizle();
            if (_arkaPlan != null) Yerel.DuvarKagidiniYenile();
            base.OnExit(e);
        }
    }
}
