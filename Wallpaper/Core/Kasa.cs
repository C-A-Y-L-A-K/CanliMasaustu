using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Wallpaper.Core
{
    class KasaOgesi
    {
        public string Id;
        public string Ad;
        public bool Klasor;
    }

    /// <summary>
    /// Şifreli kasa. Her dosya AES-256 ile şifrelenir ve HMAC-SHA256 ile kurcalanmaya karşı korunur.
    /// Anahtar şifreden PBKDF2 (200.000 tur) ile türetilir; şifrenin kendisi hiçbir yerde saklanmaz.
    /// Dosya adları da şifreli bir dizinde tutulur, diskte yalnızca rastgele adlı .kasa dosyaları görünür.
    /// Klasörler önce zip'lenip sonra şifrelenir.
    /// </summary>
    static class Kasa
    {
        public static readonly string Klasor = Path.Combine(Veri.Klasor, "Kasa");
        static readonly string Indeks = Path.Combine(Klasor, "indeks.kasa");
        // Tuz + doğrulama değeri kasanın KENDİ klasöründe durur (ayar dosyası silinse de kasa sıfırlanamaz)
        static readonly string BilgiDosyasi = Path.Combine(Klasor, "kasa.bilgi");
        public static readonly string GeciciKlasor = Path.Combine(Path.GetTempPath(), "CanliMasaustu_kasa");
        static readonly byte[] DogrulamaMetni = Encoding.UTF8.GetBytes("CanliMasaustu-kasa-v1");

        static byte[] _sifreAnahtari, _macAnahtari;

        static Kasa()
        {
            Directory.CreateDirectory(Klasor).Attributes |= FileAttributes.Hidden;

            // Eski sürümden geçiş: bilgiler ayarlar.txt içindeyse kasa klasörüne taşı
            string tuz = Veri.Oku("kasa.tuz"), dog = Veri.Oku("kasa.dogrulama");
            if (!File.Exists(BilgiDosyasi) && !string.IsNullOrEmpty(tuz) && !string.IsNullOrEmpty(dog))
                File.WriteAllLines(BilgiDosyasi, new[] { tuz, dog });
            if (tuz != null) { Veri.Yaz("kasa.tuz", ""); Veri.Yaz("kasa.dogrulama", ""); }
        }

        static string[] Bilgi() { return File.Exists(BilgiDosyasi) ? File.ReadAllLines(BilgiDosyasi) : null; }

        /// <summary>Kasa klasöründe bilgi dosyası olmadan kalmış şifreli dosya var mı? (bilgi dosyası elle silinmiş)</summary>
        public static bool SahipsizDosyaVar
        {
            get { return !File.Exists(BilgiDosyasi) && Directory.GetFiles(Klasor, "*.kasa").Length > 0; }
        }

        public static bool Kurulu { get { var b = Bilgi(); return b != null && b.Length >= 2; } }
        public static bool Acik { get { return _sifreAnahtari != null; } }

        static void Turet(string sifre, byte[] tuz)
        {
            using (var k = new Rfc2898DeriveBytes(sifre, tuz, 200000, HashAlgorithmName.SHA256))
            {
                var b = k.GetBytes(64);
                _sifreAnahtari = b.Take(32).ToArray();
                _macAnahtari = b.Skip(32).ToArray();
            }
        }

        static byte[] Imza(byte[] veri) { using (var h = new HMACSHA256(_macAnahtari)) return h.ComputeHash(veri); }

        /// <summary>İlk kullanım: şifre belirler.</summary>
        public static void Kur(string sifre)
        {
            var tuz = new byte[16];
            using (var r = RandomNumberGenerator.Create()) r.GetBytes(tuz);
            if (Kurulu) throw new InvalidOperationException("Kasa zaten kurulu; şifre yeniden belirlenemez.");

            // Bilgi dosyası silinmiş ama eski şifreli dosyalar duruyorsa: üstlerine yazma, kenara al
            if (SahipsizDosyaVar)
            {
                string eski = Path.Combine(Klasor, "eski_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
                Directory.CreateDirectory(eski);
                foreach (var f in Directory.GetFiles(Klasor, "*.kasa")) File.Move(f, Path.Combine(eski, Path.GetFileName(f)));
            }

            Turet(sifre, tuz);
            File.WriteAllLines(BilgiDosyasi, new[] { Convert.ToBase64String(tuz), Convert.ToBase64String(Imza(DogrulamaMetni)) });
            File.SetAttributes(BilgiDosyasi, FileAttributes.Hidden | FileAttributes.ReadOnly);
            IndeksiYaz(new List<KasaOgesi>());
        }

        /// <summary>Şifreyi dener; doğruysa kasa açılır.</summary>
        public static bool KilidiAc(string sifre)
        {
            var b = Bilgi();
            Turet(sifre, Convert.FromBase64String(b[0]));
            var beklenen = Convert.FromBase64String(b[1]);
            if (EsitMi(Imza(DogrulamaMetni), beklenen)) return true;
            Kilitle();
            return false;
        }

        public static void Kilitle()
        {
            if (_sifreAnahtari != null) Array.Clear(_sifreAnahtari, 0, 32);
            if (_macAnahtari != null) Array.Clear(_macAnahtari, 0, 32);
            _sifreAnahtari = _macAnahtari = null;
        }

        /// <summary>Açılıp okunmak için çözülen geçici kopyaları siler (uygulama açılış/kapanışında).</summary>
        public static void GeciciTemizle()
        {
            try { if (Directory.Exists(GeciciKlasor)) Directory.Delete(GeciciKlasor, true); } catch { /* açık dosya varsa sonra */ }
        }

        static bool EsitMi(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            int fark = 0;
            for (int i = 0; i < a.Length; i++) fark |= a[i] ^ b[i];
            return fark == 0;
        }

        // ---------- Şifreleme biçimi: [HMAC 32][IV 16][AES-CBC şifreli veri] ----------

        static void Sifrele(Stream girdi, Stream cikti)
        {
            cikti.Write(new byte[32], 0, 32);
            using (var aes = Aes.Create())
            {
                aes.Key = _sifreAnahtari;
                aes.GenerateIV();
                cikti.Write(aes.IV, 0, 16);
                using (var cs = new CryptoStream(cikti, aes.CreateEncryptor(), CryptoStreamMode.Write, true))
                {
                    girdi.CopyTo(cs);
                    cs.FlushFinalBlock();
                }
            }
            cikti.Position = 32;
            byte[] etiket;
            using (var h = new HMACSHA256(_macAnahtari)) etiket = h.ComputeHash(cikti);
            cikti.Position = 0;
            cikti.Write(etiket, 0, 32);
        }

        static void Coz(Stream girdi, Stream cikti)
        {
            var etiket = new byte[32];
            girdi.Read(etiket, 0, 32);
            byte[] hesaplanan;
            using (var h = new HMACSHA256(_macAnahtari)) hesaplanan = h.ComputeHash(girdi);
            if (!EsitMi(etiket, hesaplanan)) throw new CryptographicException("Dosya bozuk ya da değiştirilmiş.");

            girdi.Position = 32;
            var iv = new byte[16];
            girdi.Read(iv, 0, 16);
            using (var aes = Aes.Create())
            {
                aes.Key = _sifreAnahtari;
                aes.IV = iv;
                using (var cs = new CryptoStream(girdi, aes.CreateDecryptor(), CryptoStreamMode.Read, true))
                    cs.CopyTo(cikti);
            }
        }

        // ---------- Dizin (şifreli dosya adları) ----------

        public static List<KasaOgesi> Liste()
        {
            if (!File.Exists(Indeks)) return new List<KasaOgesi>();
            using (var g = File.OpenRead(Indeks))
            using (var m = new MemoryStream())
            {
                Coz(g, m);
                return Encoding.UTF8.GetString(m.ToArray())
                    .Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Split(new[] { '|' }, 3))
                    .Select(p => new KasaOgesi { Id = p[0], Klasor = p[1] == "1", Ad = p[2] })
                    .ToList();
            }
        }

        static void IndeksiYaz(List<KasaOgesi> liste)
        {
            var metin = string.Join("\n", liste.Select(o => o.Id + "|" + (o.Klasor ? "1" : "0") + "|" + o.Ad));
            using (var g = new MemoryStream(Encoding.UTF8.GetBytes(metin)))
            using (var c = File.Create(Indeks)) Sifrele(g, c);
        }

        static string Yol(KasaOgesi o) { return Path.Combine(Klasor, o.Id + ".kasa"); }

        // ---------- İşlemler ----------

        /// <summary>Dosya/klasörü şifreleyip kasaya koyar, ardından aslını siler.</summary>
        public static void Ekle(string kaynak)
        {
            kaynak = kaynak.TrimEnd('\\');
            bool klasor = Directory.Exists(kaynak);
            var oge = new KasaOgesi { Id = Guid.NewGuid().ToString("N"), Ad = Path.GetFileName(kaynak), Klasor = klasor };

            string okunacak = kaynak, geciciZip = null;
            if (klasor)
            {
                geciciZip = Path.Combine(Path.GetTempPath(), oge.Id + ".zip");
                ZipFile.CreateFromDirectory(kaynak, geciciZip);
                okunacak = geciciZip;
            }
            try
            {
                using (var g = File.OpenRead(okunacak))
                using (var c = File.Create(Yol(oge))) Sifrele(g, c);
            }
            finally { if (geciciZip != null) File.Delete(geciciZip); }

            var liste = Liste();
            liste.Add(oge);
            IndeksiYaz(liste);

            if (klasor) Directory.Delete(kaynak, true); else File.Delete(kaynak);
        }

        /// <summary>Öğeyi çözüp hedef klasöre yazar. sil=true ise kasadan çıkarır.</summary>
        public static string Cikar(KasaOgesi oge, string hedefKlasor, bool sil)
        {
            Directory.CreateDirectory(hedefKlasor);
            string hedef = Veri.BenzersizYol(hedefKlasor, oge.Ad);
            string yazilacak = oge.Klasor ? Path.Combine(Path.GetTempPath(), oge.Id + ".zip") : hedef;

            using (var g = File.OpenRead(Yol(oge)))
            using (var c = File.Create(yazilacak)) Coz(g, c);

            if (oge.Klasor)
            {
                try { ZipFile.ExtractToDirectory(yazilacak, hedef); }
                finally { File.Delete(yazilacak); }
            }

            if (sil)
            {
                File.Delete(Yol(oge));
                IndeksiYaz(Liste().Where(o => o.Id != oge.Id).ToList());
            }
            return hedef;
        }

        /// <summary>Öğeyi çözmeden kalıcı olarak siler.</summary>
        public static void Sil(KasaOgesi oge)
        {
            File.Delete(Yol(oge));
            IndeksiYaz(Liste().Where(o => o.Id != oge.Id).ToList());
        }

        /// <summary>Öğeyi geçici bir klasöre çözüp açar (kasada şifreli hali kalır).</summary>
        public static void Ac(KasaOgesi oge)
        {
            var dizin = Directory.CreateDirectory(Path.Combine(GeciciKlasor, Guid.NewGuid().ToString("N")));
            dizin.Parent.Attributes |= FileAttributes.Hidden;
            string yol = Cikar(oge, dizin.FullName, false);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(yol) { UseShellExecute = true });
        }
    }
}
