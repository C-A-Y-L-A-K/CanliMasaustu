using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace LiveDesktop.Core
{
    class GameInfo
    {
        public string Name { get; set; }
        public string Source { get; set; }     // "Steam" / "Epic"
        public string Uri;                     // steam://... or com.epicgames.launcher://...
        public ImageSource Cover { get; set; } // portrait cover art (if any)
        public ImageSource Icon { get; set; }  // exe icon when there is no cover
        public bool HasCover { get { return Cover != null; } }

        public void Launch()
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Uri) { UseShellExecute = true });
        }
    }

    /// <summary>Finds games installed with Steam and Epic Games.</summary>
    static class Games
    {
        static readonly HashSet<string> SteamTools = new HashSet<string> { "228980", "1070560", "1391110", "1628350", "1493710" }; // redistributables, runtimes

        public static List<GameInfo> Find()
        {
            var list = new List<GameInfo>();
            try { list.AddRange(Steam()); } catch { }
            try { list.AddRange(Epic()); } catch { }
            return list.OrderBy(o => o.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        // ---------- Steam ----------
        static IEnumerable<GameInfo> Steam()
        {
            string steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
            if (string.IsNullOrEmpty(steam)) yield break;
            steam = steam.Replace('/', '\\');

            // All library folders (C:\..., D:\SteamLibrary ...)
            var libraries = new List<string> { steam };
            string vdf = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
            if (File.Exists(vdf))
                foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                    libraries.Add(m.Groups[1].Value.Replace(@"\\", @"\"));

            var seen = new HashSet<string>();
            foreach (var lib in libraries.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string apps = Path.Combine(lib, "steamapps");
                if (!Directory.Exists(apps)) continue;
                foreach (var acf in Directory.GetFiles(apps, "appmanifest_*.acf"))
                {
                    string text;
                    try { text = File.ReadAllText(acf); } catch (IOException) { continue; } // Steam is updating it
                    catch (UnauthorizedAccessException) { continue; }
                    string id = Value(text, "appid"), name = Value(text, "name");
                    if (id == null || name == null || SteamTools.Contains(id) || !seen.Add(id)) continue;
                    if (name.StartsWith("Steamworks") || name.StartsWith("Proton") || name.StartsWith("Steam Linux")) continue;
                    yield return new GameInfo
                    {
                        Name = name, Source = "Steam", Uri = "steam://rungameid/" + id,
                        Cover = LoadImage(SteamCover(steam, id))
                    };
                }
            }
        }

        static string Value(string acf, string key)
        {
            var m = Regex.Match(acf, "\"" + key + "\"\\s+\"([^\"]*)\"", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value : null;
        }

        static string SteamCover(string steam, string id)
        {
            string cache = Path.Combine(steam, @"appcache\librarycache");
            // Old layout: files directly inside librarycache
            foreach (var name in new[] { "_library_600x900.jpg", "_header.jpg" })
                if (File.Exists(Path.Combine(cache, id + name))) return Path.Combine(cache, id + name);

            // New layout: librarycache\<appid>\[hash\]file. Portrait covers first, then the wide header.
            string folder = Path.Combine(cache, id);
            if (!Directory.Exists(folder)) return null;
            foreach (var name in new[] { "library_600x900.jpg", "library_capsule.jpg", "library_header.jpg", "header.jpg" })
            {
                var found = Directory.GetFiles(folder, name, SearchOption.AllDirectories).FirstOrDefault();
                if (found != null) return found;
            }
            return null;
        }

        // ---------- Epic Games ----------
        static IEnumerable<GameInfo> Epic()
        {
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                @"Epic\EpicGamesLauncher\Data\Manifests");
            if (!Directory.Exists(folder)) yield break;
            var json = new JavaScriptSerializer();
            foreach (var file in Directory.GetFiles(folder, "*.item"))
            {
                Dictionary<string, object> d;
                try { d = json.Deserialize<Dictionary<string, object>>(File.ReadAllText(file)); } catch { continue; }
                Func<string, string> get = k => d.ContainsKey(k) && d[k] != null ? d[k].ToString() : "";
                if (get("bIsApplication") == "False") continue;
                string ns = get("CatalogNamespace"), item = get("CatalogItemId"), app = get("AppName");
                string install = get("InstallLocation");
                string exe = "";
                try
                {
                    exe = Path.Combine(install, get("LaunchExecutable"));
                    if (!File.Exists(exe) && Directory.Exists(install))
                        exe = Directory.GetFiles(install, "*.exe").FirstOrDefault() ?? exe;
                }
                catch (Exception) { /* invalid path: show without an icon */ }
                yield return new GameInfo
                {
                    Name = get("DisplayName").Length > 0 ? get("DisplayName") : app, Source = "Epic",
                    Uri = "com.epicgames.launcher://apps/" + ns + "%3A" + item + "%3A" + app + "?action=launch&silent=true",
                    Icon = File.Exists(exe) ? Native.Icon(exe) : null
                };
            }
        }

        static ImageSource LoadImage(string path)
        {
            if (path == null) return null;
            try
            {
                var b = new BitmapImage();
                b.BeginInit();
                b.UriSource = new Uri(path);
                b.DecodePixelWidth = 220; // memory friendly
                b.CacheOption = BitmapCacheOption.OnLoad;
                b.EndInit();
                b.Freeze();
                return b;
            }
            catch { return null; }
        }
    }
}
