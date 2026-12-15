using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualBasic.FileIO;

namespace Wallpaper.Core
{
    /// <summary>Ayarlar, pin listesi ve gizli cep klasörü.</summary>
    static class Veri
    {
        public static readonly string Klasor = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CanliMasaustu");
        public static readonly string CepKlasoru = Path.Combine(Klasor, "Cep");
        static readonly string AyarDosyasi = Path.Combine(Klasor, "ayarlar.txt");
        static readonly string PinDosyasi = Path.Combine(Klasor, "pinler.txt");

        static Veri()
        {
            Directory.CreateDirectory(Klasor);
            var cep = Directory.CreateDirectory(CepKlasoru);
            cep.Attributes |= FileAttributes.Hidden; // Explorer'da görünmesin
        }

        static readonly object Kilit = new object();

        // ----- Ayarlar (anahtar=değer) -----
        public static string Oku(string anahtar)
        {
            lock (Kilit) return OkuKilitsiz(anahtar);
        }

        static string OkuKilitsiz(string anahtar)
        {
            if (!File.Exists(AyarDosyasi)) return null;
            foreach (var satir in File.ReadAllLines(AyarDosyasi))
            {
                int i = satir.IndexOf('=');
                if (i > 0 && satir.Substring(0, i) == anahtar) return satir.Substring(i + 1);
            }
            return null;
        }

        public static void Yaz(string anahtar, string deger)
        {
            lock (Kilit) YazKilitsiz(anahtar, deger);
        }

        static void YazKilitsiz(string anahtar, string deger)
        {
            var satirlar = File.Exists(AyarDosyasi)
                ? File.ReadAllLines(AyarDosyasi).Where(s => !s.StartsWith(anahtar + "=")).ToList()
                : new List<string>();
            satirlar.Add(anahtar + "=" + deger);
            File.WriteAllLines(AyarDosyasi, satirlar);
        }

        // ----- Pinler -----
        public static List<string> Pinler()
        {
            return File.Exists(PinDosyasi) ? File.ReadAllLines(PinDosyasi).Where(s => s.Length > 0).ToList() : new List<string>();
        }

        public static void PinleriKaydet(IEnumerable<string> yollar) { File.WriteAllLines(PinDosyasi, yollar); }

        // ----- Dosya taşıma (farklı sürücüler arasında da çalışır) -----
        public static string Tasi(string kaynak, string hedefKlasor)
        {
            kaynak = kaynak.TrimEnd('\\');
            string hedef = BenzersizYol(hedefKlasor, Path.GetFileName(kaynak));

            if (Directory.Exists(kaynak)) FileSystem.MoveDirectory(kaynak, hedef);
            else FileSystem.MoveFile(kaynak, hedef);
            return hedef;
        }

        /// <summary>Aynı adda dosya varsa "ad (2).uzantı" gibi boş bir ad bulur.</summary>
        public static string BenzersizYol(string klasor, string ad)
        {
            string hedef = Path.Combine(klasor, ad);
            for (int n = 2; File.Exists(hedef) || Directory.Exists(hedef); n++)
                hedef = Path.Combine(klasor, Path.GetFileNameWithoutExtension(ad) + " (" + n + ")" + Path.GetExtension(ad));
            return hedef;
        }

        public static bool IcindeMi(string yol, string klasor)
        {
            return Path.GetFullPath(yol).StartsWith(Path.GetFullPath(klasor).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>Panellerde gösterilen bir dosya/klasör.</summary>
    class Oge
    {
        public string Yol { get; set; }
        public string Ad { get; set; }
        public System.Windows.Media.ImageSource Ikon { get; set; }
        public double Saydamlik { get; set; } = 1;

        public static Oge Olustur(string yol)
        {
            bool var = File.Exists(yol) || Directory.Exists(yol);
            string ad = Path.GetFileName(yol.TrimEnd('\\'));
            return new Oge { Yol = yol, Ad = string.IsNullOrEmpty(ad) ? yol : ad, Ikon = Yerel.Simge(yol), Saydamlik = var ? 1 : 0.4 };
        }

        public void Ac()
        {
            if (File.Exists(Yol) || Directory.Exists(Yol))
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Yol) { UseShellExecute = true });
        }
    }
}
