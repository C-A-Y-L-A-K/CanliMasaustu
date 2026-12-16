using System;
using System.IO;
using System.Windows;

namespace Kaldir
{
    public partial class App : Application
    {
        Kaldirici _k;

        protected override void OnExit(ExitEventArgs e)
        {
            if (_k != null) _k.KapanistaKendiniSil(); // pencere kapandıktan sonra Uninstall.exe silinir
            base.OnExit(e);
        }

        /// <summary>
        /// Normalde pencereyle çalışır. Test için: --veri, --gecici, --program, --masaustu, --kayit-ek ile yollar
        /// değiştirilebilir; --sessiz ile pencere açmadan kaldırır ve --rapor dosyasına sonucu yazar.
        /// </summary>
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            var k = _k = new Kaldirici();
            bool sessiz = false, otomatik = false; string rapor = null;
            for (int i = 0; i < e.Args.Length; i++)
            {
                string a = e.Args[i], d = i + 1 < e.Args.Length ? e.Args[i + 1] : null;
                switch (a)
                {
                    case "--veri": k.VeriKlasoru = d; i++; break;
                    case "--gecici": k.GeciciKlasor = d; i++; break;
                    case "--program": k.ProgramKlasoru = d.TrimEnd('\\'); i++; break;
                    case "--masaustu": k.Masaustu = d; i++; break;
                    case "--kayit-ek": k.RunAdi += d; k.KaldirAnahtari += d; i++; break;
                    case "--kendini-silme": k.KendiniSil = false; break;
                    case "--programi-kapatma": k.ProgramiKapatsin = false; break;
                    case "--sessiz": sessiz = true; break;
                    case "--otomatik": otomatik = true; break; // test: pencere açılır, Kaldır'a kendisi basar, bitince kapanır
                    case "--rapor": rapor = d; i++; break;
                }
            }
            if (sessiz)
            {
                var kalan = k.Kaldir(true, true);
                if (rapor != null) File.WriteAllText(rapor, kalan.Count == 0 ? "TAMAM" : "KALAN: " + string.Join(" | ", kalan));
                Shutdown();
                return;
            }
            var w = new KaldirPenceresi(k);
            w.Show();
            if (otomatik) w.OtomatikKaldir();
        }
    }
}
