using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;
using Wallpaper.Core;

namespace Wallpaper.Widgets
{
    /// <summary>
    /// Müzik paneli. İki mod:
    ///  • YouTube Music — sitenin kendi arayüzü panelin içinde (WebView2) açılır; arama ve çalma oradan yapılır.
    ///    Hesabınla giriş yapabilirsin; YouTube Premium varsa reklam çıkmaz.
    ///  • Spotify — bilgisayardaki Spotify uygulamasını yönetir (oynat/duraklat, sonraki/önceki, ses, çalan şarkı).
    ///    Spotify şarkıları kopya korumalı (DRM) olduğundan gömülü tarayıcıda çalınamaz; bu yüzden uygulamaya bağlanır.
    /// Yan şeride bağlıdır: şeridin yanında açılır, şeritle birlikte taşınır (yerini şerit belirler).
    /// Başka yere tıklayınca kapanmaz; ✕ ile kapatılınca ekran dışına alınır, müzik çalmaya devam eder.
    /// </summary>
    public partial class MuzikPenceresi : Window
    {
        const string YoutubeAdres = "https://music.youtube.com/";
        static readonly string VeriKlasoru = Path.Combine(Veri.Klasor, "WebView2"); // giriş bilgileri burada kalır

        /// <summary>Şu an çalan şarkı ("Şarkı — Sanatçı"), çalmıyorsa boş. Ekran koruyucu gösterir.</summary>
        public static string SuAnCalan { get; private set; }
        /// <summary>Müzik çalıyor mu? (Duvar kağıdı videosunun sesi buna göre kısılır.)</summary>
        public static bool CaliyorMu { get; private set; }
        public static event Action<bool> CalmaDegisti;

        public event Action Gizlendi;
        public bool AcikMi { get; private set; }

        readonly DispatcherTimer _durumZamanlayici = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.2) };
        bool _webHazir, _sesYaziliyor;

        bool Youtube { get { return ModYoutube.IsChecked == true; } }

        public MuzikPenceresi()
        {
            InitializeComponent();
            SourceInitialized += (s, e) =>
            {
                Yerel.MasaustuneSabitle(this); // masaüstüne bağlı: "Masaüstünü göster" ile birlikte görünür kalır
                KoseleriYuvarla();
            };
            Tag = "serbest"; // ama normal pencere gibi öne gelebilsin (başka uygulamaya geçince arkada kalır)
            KeyDown += (s, e) => { if (e.Key == Key.Escape) Gizle(); };

            _durumZamanlayici.Tick += (s, e) => DurumuGuncelle();
            Closed += (s, e) =>
            {
                _durumZamanlayici.Stop();
                SuAnCalan = "";
                CalmaDurumu(false);
                if (Web.CoreWebView2 != null) Web.Dispose();
            };

            (Veri.Oku("muzik.mod") == "spotify" ? ModSpotify : ModYoutube).IsChecked = true;
        }

        // ---------- Göster / gizle / taşı ----------

        /// <summary>Paneli yan şeridin verdiği yere yerleştirir (açıksa); şerit taşınınca da çağrılır.</summary>
        public void Goster(Rect yer)
        {
            _yer = yer;
            if (!AcikMi) return;
            Left = yer.Left; Top = yer.Top; Width = yer.Width; Height = yer.Height;
        }

        Rect _yer;

        /// <summary>Paneli açar (yeri önceden Goster ile verilmiş olmalı).</summary>
        public void Ac()
        {
            if (!IsVisible) { Left = -20000; Show(); }
            AcikMi = true;
            Goster(_yer);
            Yerel.OneGetir(this);
            _durumZamanlayici.Start();
            if (Youtube) YoutubeHazirla(); else SpotifyGuncelle();
        }

        /// <summary>Gizler ama kapatmaz: pencere ekran dışına alınır, müzik çalmaya devam eder.</summary>
        public void Gizle()
        {
            if (!AcikMi) return;
            AcikMi = false;
            Left = -20000;
            if (Gizlendi != null) Gizlendi();
        }

        void Kapat_Tik(object s, RoutedEventArgs e) { Gizle(); }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int deger, int boyut);
        void KoseleriYuvarla()
        {
            int yuvarlak = 2; // DWMWCP_ROUND (Windows 11)
            DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 33, ref yuvarlak, sizeof(int));
        }

        // ---------- Mod ----------

        void Mod_Degisti(object s, RoutedEventArgs e)
        {
            if (YoutubeAlani == null) return; // InitializeComponent sırasında
            Veri.Yaz("muzik.mod", Youtube ? "youtube" : "spotify");
            YoutubeAlani.Visibility = Youtube ? Visibility.Visible : Visibility.Collapsed;
            SpotifyAlani.Visibility = Youtube ? Visibility.Collapsed : Visibility.Visible;
            if (Youtube) { if (IsVisible) YoutubeHazirla(); }
            else
            {
                // İkisi aynı anda çalmasın
                if (_webHazir) Js("(function(){var v=document.querySelector('video'); if(v&&!v.paused) document.querySelector('#play-pause-button')?.click();})()");
                SpotifyGuncelle();
            }
            SesKaydiriciyiGuncelle();
            DurumuGuncelle();
        }

        // ---------- YouTube Music ----------

        async void YoutubeHazirla()
        {
            if (_webHazir || Web.CoreWebView2 != null) return;
            try
            {
                Directory.CreateDirectory(VeriKlasoru);
                var ortam = await CoreWebView2Environment.CreateAsync(null, VeriKlasoru);
                await Web.EnsureCoreWebView2Async(ortam);
                var c = Web.CoreWebView2;
                c.Settings.AreDevToolsEnabled = false;
                c.Settings.IsStatusBarEnabled = false;
                // Yeni pencere açmaya çalışan bağlantılar panelin içinde açılsın
                c.NewWindowRequested += (s, e) => { e.Handled = true; c.Navigate(e.Uri); };
                c.NavigationCompleted += (s, e) => { WebDurum.Visibility = Visibility.Collapsed; YoutubeSesUygula(); };
                c.Navigate(YoutubeAdres);
                _webHazir = true;
            }
            catch (Exception ex)
            {
                WebDurum.Text = "YouTube Music açılamadı.\n" + ex.Message +
                                "\n\nMicrosoft Edge WebView2 Runtime yüklü olmalı (Windows 11'de hazır gelir).";
            }
        }

        System.Threading.Tasks.Task<string> Js(string kod)
        {
            return Web.CoreWebView2 != null ? Web.CoreWebView2.ExecuteScriptAsync(kod) : System.Threading.Tasks.Task.FromResult("null");
        }

        // ---------- Ses ----------

        double KayitliSes(string mod, double varsayilan) { return Yapilandirma.SayiOku("muzik.ses." + mod, varsayilan); }

        void SesKaydiriciyiGuncelle()
        {
            _sesYaziliyor = true;
            if (Youtube) SesKaydirici.Value = KayitliSes("youtube", 0.7);
            else
            {
                var v = SesOturumu.Oku("Spotify");
                SesKaydirici.Value = v.HasValue ? v.Value : KayitliSes("spotify", 1);
            }
            _sesYaziliyor = false;
            SesSimgesi();
        }

        void Ses_Degisti(object s, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_sesYaziliyor || ModYoutube == null) return;
            if (Youtube)
            {
                Veri.Yaz("muzik.ses.youtube", e.NewValue.ToString(CultureInfo.InvariantCulture));
                YoutubeSesUygula();
            }
            else
            {
                Veri.Yaz("muzik.ses.spotify", e.NewValue.ToString(CultureInfo.InvariantCulture));
                SesOturumu.Ayarla("Spotify", (float)e.NewValue);
            }
            SesSimgesi();
        }

        void SesSimgesi()
        {
            double v = SesKaydirici.Value;
            SesSimge.Text = v <= 0.001 ? "" : v < 0.34 ? "" : v < 0.67 ? "" : ""; // sessiz / düşük / orta / yüksek
        }

        /// <summary>YouTube oynatıcısının kendi ses ayarını kullanır (şarkı değişse de korunur).</summary>
        void YoutubeSesUygula()
        {
            if (!_webHazir) return;
            int yuzde = (int)Math.Round(KayitliSes("youtube", 0.7) * 100);
            Js("(function(v){var p=document.querySelector('#movie_player');" +
               "if(p&&p.setVolume){p.setVolume(v); if(v>0&&p.unMute)p.unMute();}" +
               "else{var x=document.querySelector('video'); if(x)x.volume=v/100;}})(" + yuzde + ")");
        }

        // ---------- Spotify ----------

        static bool SpotifyKurulu { get { using (var k = Registry.ClassesRoot.OpenSubKey("spotify")) return k != null; } }

        void SpotifyGuncelle()
        {
            if (SpotifyKurulu)
            {
                SpotifyBaslik.Text = "Spotify'a bağlı";
                SpotifyAciklama.Text = "Şarkıyı Spotify uygulamasında seç; buradan oynat/duraklat, şarkı geçişi ve ses ayarı yapabilirsin.";
                SpotifyDugme.Content = "Spotify'ı aç";
                SpotifyKontrol.Visibility = Visibility.Visible;
            }
            else
            {
                SpotifyBaslik.Text = "Spotify uygulaması bulunamadı";
                SpotifyAciklama.Text = "Spotify şarkıları kopya korumalı olduğu için panelin içinde çalınamıyor. Spotify uygulamasını yüklersen bu panel ona bağlanır: oynat/duraklat, sonraki şarkı, ses ve çalan şarkı buradan yönetilir.";
                SpotifyDugme.Content = "Spotify'ı yükle (Microsoft Store)";
                SpotifyKontrol.Visibility = Visibility.Collapsed;
            }
        }

        void SpotifyDugme_Tik(object s, RoutedEventArgs e)
        {
            string adres = SpotifyKurulu ? "spotify:" : "ms-windows-store://pdp/?ProductId=9NCBCSZSJRSB";
            try { Process.Start(new ProcessStartInfo(adres) { UseShellExecute = true }); } catch { }
        }

        static string SpotifyPencereBasligi()
        {
            var p = Process.GetProcessesByName("Spotify").FirstOrDefault(x => !string.IsNullOrEmpty(x.MainWindowTitle));
            return p != null ? p.MainWindowTitle : null;
        }

        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        static void MedyaTusu(byte vk) { keybd_event(vk, 0, 1, UIntPtr.Zero); keybd_event(vk, 0, 3, UIntPtr.Zero); }

        void CalDuraklat_Tik(object s, RoutedEventArgs e) { MedyaTusu(0xB3); Dispatcher.BeginInvoke(new Action(DurumuGuncelle), DispatcherPriority.Background); }
        void Sonraki_Tik(object s, RoutedEventArgs e) { MedyaTusu(0xB0); }
        void Onceki_Tik(object s, RoutedEventArgs e) { MedyaTusu(0xB1); }

        // ---------- Durum ----------

        /// <summary>Çalan şarkıyı, oynatma durumunu ve (sitede/uygulamada değiştirildiyse) ses düzeyini okur.</summary>
        async void DurumuGuncelle()
        {
            string baslik = null, sanatci = null;
            bool caliyor = false;
            if (Youtube && _webHazir)
            {
                string json = await Js(@"(function(){
                    var m = navigator.mediaSession && navigator.mediaSession.metadata;
                    var v = document.querySelector('video');
                    var p = document.querySelector('#movie_player');
                    return JSON.stringify({ t: m ? m.title : '', a: m ? m.artist : '', p: !!(v && !v.paused && !v.ended),
                                            s: (p && p.getVolume) ? p.getVolume() : -1 });
                })()");
                try
                {
                    var js = new JavaScriptSerializer();
                    var d = js.Deserialize<Dictionary<string, object>>(js.Deserialize<string>(json)); // sonuç, JSON içinde JSON
                    baslik = (string)d["t"]; sanatci = (string)d["a"]; caliyor = (bool)d["p"];
                    int ses = Convert.ToInt32(d["s"]);
                    // Kullanıcı sesi YouTube'un kendi arayüzünden değiştirdiyse kaydırıcıyı eşitle
                    if (ses >= 0 && !SesKaydirici.IsMouseCaptureWithin && Math.Abs(ses / 100.0 - SesKaydirici.Value) > 0.02)
                    {
                        _sesYaziliyor = true; SesKaydirici.Value = ses / 100.0; _sesYaziliyor = false;
                        Veri.Yaz("muzik.ses.youtube", (ses / 100.0).ToString(CultureInfo.InvariantCulture));
                        SesSimgesi();
                    }
                }
                catch { }
            }
            else if (!Youtube)
            {
                string t = SpotifyPencereBasligi();
                // Spotify çalarken pencere başlığı "Sanatçı - Şarkı" olur; duraklatılınca "Spotify ..." yazar
                caliyor = t != null && t.Contains(" - ") && !t.StartsWith("Spotify");
                if (caliyor) { int i = t.IndexOf(" - "); sanatci = t.Substring(0, i); baslik = t.Substring(i + 3); }
                CalanBaslik.Text = caliyor ? baslik : (t != null ? "Duraklatıldı" : "Şu an çalan şarkı yok");
                CalanSanatci.Text = caliyor ? sanatci : "";
                CalSimge.Text = caliyor ? "" : "";
            }

            SuAnCalan = caliyor && !string.IsNullOrEmpty(baslik) ? baslik + (string.IsNullOrEmpty(sanatci) ? "" : " — " + sanatci) : "";
            CalmaDurumu(caliyor);
        }

        static void CalmaDurumu(bool caliyor)
        {
            if (caliyor == CaliyorMu) return;
            CaliyorMu = caliyor;
            if (CalmaDegisti != null) CalmaDegisti(caliyor);
        }
    }
}
