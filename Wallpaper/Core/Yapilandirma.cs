using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using Microsoft.Win32;

namespace Wallpaper.Core
{
    /// <summary>Kurulumda seçilen özellikler ve alanlar. %LOCALAPPDATA%\CanliMasaustu\ayarlar.txt içinde saklanır.</summary>
    class Yapilandirma
    {
        public bool Cep, Kasa, Pin, Klasor, Oyun, Koruyucu; // Pin = yan panel (pinler, yapılacaklar, notlar, radyo)
        public Sekil CepAlani, KasaAlani, KlasorAlani, OyunAlani; // ekrana oranla (0..1); null = seçilmedi
        public List<string> Klasorler = new List<string>();
        public string Video;            // boşsa Windows'un kendi duvar kağıdı kullanılır
        public double VideoSes;         // 0 = sessiz, 1 = tam
        public int KoruyucuDakika = 10; // ekran koruyucu kaç dakika boşta kalınca açılsın
        public bool WindowsIleBaslat;
        public string Tema = Temalar.Varsayilan;
        public double Saydamlik = 0.85;

        public static bool KurulumYapildi { get { return Veri.Oku("kurulum.tamam") == "1"; } }

        public static Yapilandirma Yukle()
        {
            var y = new Yapilandirma
            {
                Cep = Bayrak("ozellik.cep"), Kasa = Bayrak("ozellik.kasa"), Pin = Bayrak("ozellik.pin"),
                Klasor = Bayrak("ozellik.klasor"), Oyun = Bayrak("ozellik.oyun"), Koruyucu = Bayrak("ozellik.koruyucu"),
                CepAlani = Sekil.Coz(Veri.Oku("alan.cep")), KasaAlani = Sekil.Coz(Veri.Oku("alan.kasa")),
                KlasorAlani = Sekil.Coz(Veri.Oku("alan.klasor")), OyunAlani = Sekil.Coz(Veri.Oku("alan.oyun")),
                Video = Veri.Oku("video"),
                VideoSes = SayiOku("video.ses", 0),
                KoruyucuDakika = (int)SayiOku("koruyucu.dakika", 10),
                WindowsIleBaslat = BaslangictaMi(),
                Tema = string.IsNullOrEmpty(Veri.Oku("tema")) ? Temalar.Varsayilan : Veri.Oku("tema"),
                Saydamlik = SayiOku("tema.saydamlik", 0.85)
            };
            var klasorler = Veri.Oku("klasorler");
            if (!string.IsNullOrEmpty(klasorler)) y.Klasorler = klasorler.Split('|').Where(k => k.Length > 0).ToList();
            else if (!string.IsNullOrEmpty(Veri.Oku("klasor.yol"))) y.Klasorler.Add(Veri.Oku("klasor.yol")); // eski sürüm: tek klasör
            return y;
        }

        public void Kaydet()
        {
            Veri.Yaz("ozellik.cep", Cep ? "1" : "0");
            Veri.Yaz("ozellik.kasa", Kasa ? "1" : "0");
            Veri.Yaz("ozellik.pin", Pin ? "1" : "0");
            Veri.Yaz("ozellik.klasor", Klasor ? "1" : "0");
            Veri.Yaz("ozellik.oyun", Oyun ? "1" : "0");
            Veri.Yaz("ozellik.koruyucu", Koruyucu ? "1" : "0");
            Veri.Yaz("alan.cep", CepAlani != null ? CepAlani.Yazi() : "");
            Veri.Yaz("alan.kasa", KasaAlani != null ? KasaAlani.Yazi() : "");
            Veri.Yaz("alan.klasor", KlasorAlani != null ? KlasorAlani.Yazi() : "");
            Veri.Yaz("alan.oyun", OyunAlani != null ? OyunAlani.Yazi() : "");
            Veri.Yaz("klasorler", string.Join("|", Klasorler)); // "|" Windows yollarında kullanılamaz
            Veri.Yaz("klasor.yol", "");
            Veri.Yaz("video", Video ?? "");
            Veri.Yaz("video.ses", VideoSes.ToString(CultureInfo.InvariantCulture));
            Veri.Yaz("koruyucu.dakika", KoruyucuDakika.ToString(CultureInfo.InvariantCulture));
            Veri.Yaz("tema", Tema);
            Veri.Yaz("tema.saydamlik", Saydamlik.ToString(CultureInfo.InvariantCulture));
            Veri.Yaz("kurulum.tamam", "1");
            BaslangicaEkle(WindowsIleBaslat);
        }

        static bool Bayrak(string k) { return Veri.Oku(k) == "1"; }

        public static double SayiOku(string k, double varsayilan)
        {
            double d;
            return double.TryParse(Veri.Oku(k), NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : varsayilan;
        }

        // ----- Ekran ↔ oran dönüşümü (çözünürlük değişse de alanlar yerinde kalsın) -----
        static Rect Ekran { get { return new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight); } }

        public static Point Orana(Point p) { var e = Ekran; return new Point((p.X - e.X) / e.Width, (p.Y - e.Y) / e.Height); }
        public static Point Ekrana(Point p) { var e = Ekran; return new Point(e.X + p.X * e.Width, e.Y + p.Y * e.Height); }
        public static Rect Ekrana(Rect r) { return new Rect(Ekrana(r.TopLeft), Ekrana(r.BottomRight)); }
        public static Sekil Orana(Sekil s) { return s.Donustur(Orana); }
        public static Sekil Ekrana(Sekil s) { return s.Donustur(Ekrana); }

        // ----- Windows ile başlat -----
        const string RunAnahtari = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunAdi = "CanliMasaustu";

        static bool BaslangictaMi()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunAnahtari)) return k != null && k.GetValue(RunAdi) != null;
        }

        static void BaslangicaEkle(bool ekle)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunAnahtari, true))
            {
                if (k == null) return;
                if (ekle) k.SetValue(RunAdi, "\"" + System.Reflection.Assembly.GetExecutingAssembly().Location + "\"");
                else if (k.GetValue(RunAdi) != null) k.DeleteValue(RunAdi);
            }
        }
    }
}
