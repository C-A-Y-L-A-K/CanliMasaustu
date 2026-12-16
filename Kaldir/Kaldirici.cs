using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace Kaldir
{
    /// <summary>
    /// Canlı Masaüstü'nü ve tüm verilerini kaldırır. Yollar dışarıdan verilebilir (test için sahte kurulum kullanılabilir).
    /// Program klasöründe SADECE programın kendi dosyaları silinir; kullanıcının oraya koyduğu başka dosyalara dokunulmaz.
    /// </summary>
    class Kaldirici
    {
        public string VeriKlasoru = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CanliMasaustu");
        public string GeciciKlasor = Path.Combine(Path.GetTempPath(), "CanliMasaustu_kasa");
        public string ProgramKlasoru = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
        public string Masaustu = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        public string RunAnahtari = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public string RunAdi = "CanliMasaustu";
        public string KaldirAnahtari = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\CanliMasaustu";
        public bool KendiniSil = true;
        public bool ProgramiKapatsin = true; // test için kapatılabilir

        /// <summary>Programın dağıtım paketindeki kendi dosyaları (program klasöründe yalnızca bunlar silinir).</summary>
        static readonly string[] ProgramDosyalari =
        {
            "CanliMasaustu.exe", "CanliMasaustu.exe.config", "Wallpaper.exe", "Wallpaper.exe.config",
            "Microsoft.Web.WebView2.Core.dll", "Microsoft.Web.WebView2.WinForms.dll", "Microsoft.Web.WebView2.Wpf.dll",
            "Uninstall.exe.config", "Uninstall.pdb", "CanliMasaustu.pdb", "Wallpaper.pdb"
        };

        public event Action<string> Ilerleme;
        void Yaz(string m) { if (Ilerleme != null) Ilerleme(m); }

        // ---------- Kaldırmadan önce bilgi ----------

        public string CepKlasoru { get { return Path.Combine(VeriKlasoru, "Cep"); } }

        public int CeptekiOgeSayisi
        {
            get { return Directory.Exists(CepKlasoru) ? Directory.EnumerateFileSystemEntries(CepKlasoru).Count() : 0; }
        }

        /// <summary>Kasadaki şifreli öğe sayısı (dizin dosyası hariç).</summary>
        public int KasadakiOgeSayisi
        {
            get
            {
                string k = Path.Combine(VeriKlasoru, "Kasa");
                return Directory.Exists(k) ? Directory.GetFiles(k, "*.kasa", SearchOption.AllDirectories).Count(f => !f.EndsWith("indeks.kasa", StringComparison.OrdinalIgnoreCase)) : 0;
            }
        }

        public bool NotVar
        {
            get
            {
                string n = Path.Combine(VeriKlasoru, "notlar.txt"), g = Path.Combine(VeriKlasoru, "yapilacaklar.txt");
                return (File.Exists(n) && new FileInfo(n).Length > 0) || (File.Exists(g) && new FileInfo(g).Length > 0);
            }
        }

        // ---------- Kaldırma ----------

        /// <summary>Kaldırır. Geriye silinemeyen öğelerin listesini döndürür (boşsa her şey temizlendi).</summary>
        public List<string> Kaldir(bool cepiMasaustuneTasi, bool notlariKaydet)
        {
            var kalanlar = new List<string>();

            Yaz("Canlı Masaüstü kapatılıyor…");
            if (ProgramiKapatsin) ProgramiKapat();

            if (cepiMasaustuneTasi && CeptekiOgeSayisi > 0)
            {
                Yaz("Gizli cepteki dosyalar masaüstüne taşınıyor…");
                CepiTasi(kalanlar);
            }
            if (notlariKaydet && NotVar)
            {
                Yaz("Notlar ve yapılacaklar masaüstüne kaydediliyor…");
                NotlariKaydet();
            }

            Yaz("Windows başlangıç ve Uygulamalar kayıtları siliniyor…");
            Dene(() => { using (var k = Registry.CurrentUser.OpenSubKey(RunAnahtari, true)) if (k != null && k.GetValue(RunAdi) != null) k.DeleteValue(RunAdi); }, "Başlangıç kaydı", kalanlar);
            Dene(() => Registry.CurrentUser.DeleteSubKeyTree(KaldirAnahtari, false), "Uygulamalar kaydı", kalanlar);

            Yaz("Ayarlar ve veriler siliniyor (AppData)…");
            KlasoruSil(VeriKlasoru, kalanlar);
            KlasoruSil(GeciciKlasor, kalanlar);

            Yaz("Program dosyaları siliniyor…");
            ProgramDosyalariniSil(kalanlar);

            Yaz("Duvar kağıdı yenileniyor…");
            DuvarKagidiniYenile();
            return kalanlar;
        }

        void ProgramiKapat()
        {
            foreach (var p in Process.GetProcessesByName("CanliMasaustu").Concat(Process.GetProcessesByName("Wallpaper")))
            {
                try
                {
                    // "Wallpaper" adı yaygın olabilir: sadece bu klasördeki ya da bizim programımız olan süreci kapat
                    string yol = p.MainModule.FileName;
                    bool bizim = p.ProcessName == "CanliMasaustu" || string.Equals(Path.GetDirectoryName(yol), ProgramKlasoru, StringComparison.OrdinalIgnoreCase);
                    if (!bizim) continue;
                    p.Kill();
                    p.WaitForExit(5000);
                }
                catch { }
            }
            Thread.Sleep(800); // gömülü tarayıcı (WebView2) süreçleri de kapansın, dosyalar serbest kalsın
        }

        void CepiTasi(List<string> kalanlar)
        {
            string hedef = Path.Combine(Masaustu, "Gizli Cepten Çıkanlar");
            Directory.CreateDirectory(hedef);
            foreach (var oge in Directory.EnumerateFileSystemEntries(CepKlasoru).ToList())
            {
                string ad = Path.GetFileName(oge), yeni = Path.Combine(hedef, ad);
                for (int n = 2; File.Exists(yeni) || Directory.Exists(yeni); n++)
                    yeni = Path.Combine(hedef, Path.GetFileNameWithoutExtension(ad) + " (" + n + ")" + Path.GetExtension(ad));
                Dene(() =>
                {
                    if (Directory.Exists(oge)) Microsoft.VisualBasic.FileIO.FileSystem.MoveDirectory(oge, yeni);
                    else Microsoft.VisualBasic.FileIO.FileSystem.MoveFile(oge, yeni);
                }, "Cepteki " + ad, kalanlar);
            }
        }

        void NotlariKaydet()
        {
            var sb = new StringBuilder();
            string n = Path.Combine(VeriKlasoru, "notlar.txt"), g = Path.Combine(VeriKlasoru, "yapilacaklar.txt");
            if (File.Exists(n) && new FileInfo(n).Length > 0)
                sb.AppendLine("=== NOTLAR ===").AppendLine(File.ReadAllText(n, Encoding.UTF8)).AppendLine();
            if (File.Exists(g) && new FileInfo(g).Length > 0)
            {
                sb.AppendLine("=== YAPILACAKLAR ===");
                foreach (var satir in File.ReadAllLines(g, Encoding.UTF8).Where(s => s.Length > 2))
                    sb.AppendLine((satir[0] == '1' ? "[x] " : "[ ] ") + satir.Substring(2));
            }
            string dosya = Path.Combine(Masaustu, "Canlı Masaüstü - Notlarım.txt");
            for (int i = 2; File.Exists(dosya); i++) dosya = Path.Combine(Masaustu, "Canlı Masaüstü - Notlarım (" + i + ").txt");
            File.WriteAllText(dosya, sb.ToString(), Encoding.UTF8);
        }

        /// <summary>Gizli/salt okunur öznitelikleri kaldırıp klasörü siler; kilitliyse birkaç kez dener.</summary>
        static void KlasoruSil(string klasor, List<string> kalanlar)
        {
            if (!Directory.Exists(klasor)) return;
            for (int deneme = 0; deneme < 5; deneme++)
            {
                try
                {
                    foreach (var f in Directory.EnumerateFileSystemEntries(klasor, "*", SearchOption.AllDirectories))
                        File.SetAttributes(f, FileAttributes.Normal);
                    new DirectoryInfo(klasor).Attributes = FileAttributes.Normal;
                    Directory.Delete(klasor, true);
                    return;
                }
                catch (Exception) { Thread.Sleep(700); }
            }
            if (Directory.Exists(klasor)) kalanlar.Add(klasor);
        }

        void ProgramDosyalariniSil(List<string> kalanlar)
        {
            // Programın kendi klasöründe değilsek (ör. Visual Studio'dan test) program dosyalarına dokunma
            if (!File.Exists(Path.Combine(ProgramKlasoru, "CanliMasaustu.exe")) && !File.Exists(Path.Combine(ProgramKlasoru, "Wallpaper.exe"))) return;

            foreach (var ad in ProgramDosyalari)
            {
                string f = Path.Combine(ProgramKlasoru, ad);
                if (File.Exists(f)) Dene(() => { File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); }, ad, kalanlar);
            }
            KlasoruSil(Path.Combine(ProgramKlasoru, "runtimes"), kalanlar);
            KlasoruSil(Path.Combine(ProgramKlasoru, "CanliMasaustu.exe.WebView2"), kalanlar);
            KlasoruSil(Path.Combine(ProgramKlasoru, "Wallpaper.exe.WebView2"), kalanlar);

            KendiniSilmeli = KendiniSil;
        }

        bool KendiniSilmeli;

        /// <summary>
        /// Program kapanırken çağrılır. Çalışan bir program kendini silemez: komut satırı, Uninstall.exe kapanana kadar
        /// bekleyip (silme başarılı olana dek dener) onu siler; klasör boşaldıysa klasörü de kaldırır.
        /// (rmdir /s KULLANILMAZ: kullanıcının kendi dosyaları varsa klasör yerinde kalır.)
        /// </summary>
        public void KapanistaKendiniSil()
        {
            if (!KendiniSilmeli) return;
            string ben = Path.Combine(ProgramKlasoru, "Uninstall.exe");
            string komut = "/c for /l %i in (1,1,30) do (if exist \"" + ben + "\" (ping 127.0.0.1 -n 2 > nul & del /f /q \"" + ben + "\" 2>nul)) & rmdir \"" + ProgramKlasoru + "\" 2>nul";
            Process.Start(new ProcessStartInfo("cmd.exe", komut) { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
        }

        static void Dene(Action is_, string ad, List<string> kalanlar)
        {
            try { is_(); } catch { kalanlar.Add(ad); }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SystemParametersInfo(uint a, uint b, StringBuilder c, uint d);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SystemParametersInfo(uint a, uint b, string c, uint d);

        /// <summary>Video duvar kağıdı kapandıktan sonra Windows'un kendi duvar kağıdını yeniden çizdirir.</summary>
        static void DuvarKagidiniYenile()
        {
            var sb = new StringBuilder(520);
            SystemParametersInfo(0x73, 520, sb, 0);
            SystemParametersInfo(0x14, 0, sb.ToString(), 0);
        }
    }
}
