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
            // The rewritten launcher (December 2026) keeps its records in its own data folder; the old one used ProgramData.
            // Old records can stay behind after the move, so they come second and only count while the game is still there.
            string data = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Epic Games\EpicGamesLauncher", "AppDataPath", null) as string;
            if (string.IsNullOrEmpty(data))
                data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "com.epicgames.eglv2");
            var catalog = EpicCatalog(data);

            var seen = new HashSet<string>();
            foreach (var d in EpicInstallations(data).Concat(EpicManifests()))
            {
                string app = Text(d, "artifactId") ?? Text(d, "AppName"), dir = Text(d, "dir") ?? Text(d, "InstallLocation");
                if (app == null || dir == null || !Directory.Exists(dir) || !seen.Add(app)) continue;
                string ns = Text(d, "namespace") ?? Text(d, "CatalogNamespace"), item = Text(d, "itemId") ?? Text(d, "CatalogItemId");
                var info = item == null ? null : Child(Child(catalog, item), "item");
                string cover = EpicCover(data, info);
                yield return new GameInfo
                {
                    Name = Text(d, "DisplayName") ?? Text(info, "title") ?? Path.GetFileName(dir.TrimEnd('\\', '/')), Source = "Epic",
                    Uri = "com.epicgames.launcher://apps/" + ns + "%3A" + item + "%3A" + app + "?action=launch&silent=true",
                    Cover = LoadImage(cover),
                    Icon = EpicIcon(dir, Text(d, "launchExecutable") ?? Text(d, "LaunchExecutable"))
                };
            }
        }

        /// <summary>New launcher: a log with one JSON record per line; the last line of an installation is its current state.</summary>
        static List<Dictionary<string, object>> EpicInstallations(string data)
        {
            var last = new Dictionary<string, Dictionary<string, object>>();
            foreach (var line in (ReadShared(Path.Combine(data, "installations.jsonl")) ?? "").Split('\n'))
            {
                var d = Parse(line);
                string id = Text(d, "installationId");
                if (id != null) last[id] = d; // (a removal line has no folder, so the game drops out)
            }
            // "version" is missing until the first download has finished; Fab assets and add-ons are not games
            return last.Values.Where(d => Text(d, "version") != null && Text(d, "isFab") != "True" && Text(d, "parentInstallationId") == null).ToList();
        }

        /// <summary>Old launcher: one .item file per game.</summary>
        static List<Dictionary<string, object>> EpicManifests()
        {
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                @"Epic\EpicGamesLauncher\Data\Manifests");
            if (!Directory.Exists(folder)) return new List<Dictionary<string, object>>();
            return Directory.GetFiles(folder, "*.item").Select(f => Parse(ReadShared(f)))
                .Where(d => d != null && Text(d, "bIsApplication") != "False").ToList();
        }

        /// <summary>Names and artwork the new launcher has cached, by catalog item id.</summary>
        static Dictionary<string, object> EpicCatalog(string data)
        {
            return Child(Parse(ReadShared(Path.Combine(data, @"cache\prod\catalog-cache.json"))), "items");
        }

        // The launcher stores its covers as images\<md5 of the original>.jpg. Portrait first, then the wide one.
        static string EpicCover(string data, Dictionary<string, object> info)
        {
            object list;
            if (info == null || !info.TryGetValue("keyImages", out list) || !(list is System.Collections.IEnumerable)) return null;
            var images = ((System.Collections.IEnumerable)list).OfType<Dictionary<string, object>>().ToList();
            return new[] { "DieselGameBoxTall", "DieselGameBox" }
                .SelectMany(type => images.Where(i => Text(i, "type") == type && Text(i, "md5") != null))
                .Select(i => Path.Combine(data, "images", Text(i, "md5") + ".jpg")).FirstOrDefault(File.Exists);
        }

        static ImageSource EpicIcon(string dir, string launch)
        {
            try
            {
                string exe = Path.Combine(dir, launch ?? "");
                if (!File.Exists(exe)) exe = Directory.GetFiles(dir, "*.exe").FirstOrDefault();
                return exe == null ? null : Native.Icon(exe);
            }
            catch (Exception) { return null; } // invalid path or no access: show without an icon
        }

        static Dictionary<string, object> Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Dictionary<string, object>>(json); }
            catch (Exception) { return null; } // half-written or unknown format
        }

        static Dictionary<string, object> Child(Dictionary<string, object> d, string key)
        {
            object v;
            return d != null && d.TryGetValue(key, out v) ? v as Dictionary<string, object> : null;
        }

        static string Text(Dictionary<string, object> d, string key)
        {
            object v;
            return d != null && d.TryGetValue(key, out v) && v != null && v.ToString().Length > 0 ? v.ToString() : null;
        }

        /// <summary>Reads a file the launcher may be writing to right now, without getting in its way.</summary>
        static string ReadShared(string path)
        {
            try
            {
                using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var r = new StreamReader(f)) return r.ReadToEnd();
            }
            catch (Exception) { return null; }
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
