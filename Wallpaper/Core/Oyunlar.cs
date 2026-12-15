using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Wallpaper.Core
{
    class OyunBilgisi
    {
        public string Ad { get; set; }
        public string Kaynak { get; set; }   // "Steam" / "Epic"
        public string Adres;                 // steam://... veya com.epicgames.launcher://...
        public ImageSource Kapak { get; set; }  // dikey kapak resmi (varsa)
        public ImageSource Ikon { get; set; }   // kapak yoksa exe simgesi
        public bool KapakVar { get { return Kapak != null; } }

        public void Baslat()
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Adres) { UseShellExecute = true });
        }
    }

    /// <summary>Steam ve Epic Games'te yüklü oyunları bulur.</summary>
    static class Oyunlar
    {
        static readonly HashSet<string> SteamAraclari = new HashSet<string> { "228980", "1070560", "1391110", "1628350", "1493710" }; // redist, runtime'lar

        public static List<OyunBilgisi> Bul()
        {
            var liste = new List<OyunBilgisi>();
            try { liste.AddRange(Steam()); } catch { }
            try { liste.AddRange(Epic()); } catch { }
            return liste.OrderBy(o => o.Ad, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        // ---------- Steam ----------
        static IEnumerable<OyunBilgisi> Steam()
        {
            string steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
            if (string.IsNullOrEmpty(steam)) yield break;
            steam = steam.Replace('/', '\\');

            // Tüm kütüphane klasörleri (C:\..., D:\SteamLibrary ...)
            var kutuphaneler = new List<string> { steam };
            string vdf = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
            if (File.Exists(vdf))
                foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                    kutuphaneler.Add(m.Groups[1].Value.Replace(@"\\", @"\"));

            var gorulen = new HashSet<string>();
            foreach (var kut in kutuphaneler.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string apps = Path.Combine(kut, "steamapps");
                if (!Directory.Exists(apps)) continue;
                foreach (var acf in Directory.GetFiles(apps, "appmanifest_*.acf"))
                {
                    string metin = File.ReadAllText(acf);
                    string id = Deger(metin, "appid"), ad = Deger(metin, "name");
                    if (id == null || ad == null || SteamAraclari.Contains(id) || !gorulen.Add(id)) continue;
                    if (ad.StartsWith("Steamworks") || ad.StartsWith("Proton") || ad.StartsWith("Steam Linux")) continue;
                    yield return new OyunBilgisi
                    {
                        Ad = ad, Kaynak = "Steam", Adres = "steam://rungameid/" + id,
                        Kapak = Resim(SteamKapak(steam, id))
                    };
                }
            }
        }

        static string Deger(string acf, string anahtar)
        {
            var m = Regex.Match(acf, "\"" + anahtar + "\"\\s+\"([^\"]*)\"", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value : null;
        }

        static string SteamKapak(string steam, string id)
        {
            string cache = Path.Combine(steam, @"appcache\librarycache");
            // Eski düzen: dosyalar doğrudan librarycache içinde
            foreach (var ad in new[] { "_library_600x900.jpg", "_header.jpg" })
                if (File.Exists(Path.Combine(cache, id + ad))) return Path.Combine(cache, id + ad);

            // Yeni düzen: librarycache\<appid>\[hash\]dosya. Önce dikey kapaklar, sonra yatay başlık.
            string klasor = Path.Combine(cache, id);
            if (!Directory.Exists(klasor)) return null;
            foreach (var ad in new[] { "library_600x900.jpg", "library_capsule.jpg", "library_header.jpg", "header.jpg" })
            {
                var bulunan = Directory.GetFiles(klasor, ad, SearchOption.AllDirectories).FirstOrDefault();
                if (bulunan != null) return bulunan;
            }
            return null;
        }

        // ---------- Epic Games ----------
        static IEnumerable<OyunBilgisi> Epic()
        {
            string klasor = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                @"Epic\EpicGamesLauncher\Data\Manifests");
            if (!Directory.Exists(klasor)) yield break;
            var json = new JavaScriptSerializer();
            foreach (var dosya in Directory.GetFiles(klasor, "*.item"))
            {
                Dictionary<string, object> d;
                try { d = json.Deserialize<Dictionary<string, object>>(File.ReadAllText(dosya)); } catch { continue; }
                Func<string, string> al = k => d.ContainsKey(k) && d[k] != null ? d[k].ToString() : "";
                if (al("bIsApplication") == "False") continue;
                string ns = al("CatalogNamespace"), item = al("CatalogItemId"), app = al("AppName");
                string kurulum = al("InstallLocation");
                string exe = Path.Combine(kurulum, al("LaunchExecutable"));
                if (!File.Exists(exe) && Directory.Exists(kurulum))
                    exe = Directory.GetFiles(kurulum, "*.exe").FirstOrDefault() ?? exe;
                yield return new OyunBilgisi
                {
                    Ad = al("DisplayName"), Kaynak = "Epic",
                    Adres = "com.epicgames.launcher://apps/" + ns + "%3A" + item + "%3A" + app + "?action=launch&silent=true",
                    Ikon = File.Exists(exe) ? Yerel.Simge(exe) : null
                };
            }
        }

        static ImageSource Resim(string yol)
        {
            if (yol == null) return null;
            try
            {
                var b = new BitmapImage();
                b.BeginInit();
                b.UriSource = new Uri(yol);
                b.DecodePixelWidth = 220; // bellek dostu
                b.CacheOption = BitmapCacheOption.OnLoad;
                b.EndInit();
                b.Freeze();
                return b;
            }
            catch { return null; }
        }
    }
}
