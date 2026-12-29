using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualBasic.FileIO;

namespace LiveDesktop.Core
{
    /// <summary>
    /// Settings, the pin list and the hidden pocket folder, all under %LOCALAPPDATA%\CanliMasaustu.
    /// Folder, file and setting names on disk are kept as they were in v1 so existing installs keep working.
    /// </summary>
    static class Storage
    {
        public static readonly string Folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CanliMasaustu");
        public static readonly string PocketFolder = Path.Combine(Folder, "Cep");
        static readonly string SettingsFile = Path.Combine(Folder, "ayarlar.txt");
        static readonly string PinsFile = Path.Combine(Folder, "pinler.txt");

        static Storage()
        {
            Directory.CreateDirectory(Folder);
            var pocket = Directory.CreateDirectory(PocketFolder);
            pocket.Attributes |= FileAttributes.Hidden; // keep it out of sight in Explorer
        }

        static readonly object Sync = new object();

        // ----- Settings (key=value) -----
        // The file is read once and kept in memory. Changes are written together after a short delay, atomically
        // (temp file first), so dragging a volume slider does not hit the disk dozens of times per second.
        // Pending changes are written immediately when the app exits (Flush).
        static Dictionary<string, string> _settings;
        static bool _dirty;
        static readonly System.Threading.Timer _saveTimer = new System.Threading.Timer(_ => Flush());

        static Dictionary<string, string> Settings
        {
            get
            {
                if (_settings != null) return _settings;
                _settings = new Dictionary<string, string>();
                try
                {
                    if (File.Exists(SettingsFile))
                        foreach (var line in File.ReadAllLines(SettingsFile))
                        {
                            int i = line.IndexOf('=');
                            if (i > 0 && !_settings.ContainsKey(line.Substring(0, i))) _settings[line.Substring(0, i)] = line.Substring(i + 1);
                        }
                }
                catch (IOException) { /* unreadable: continue with defaults */ }
                return _settings;
            }
        }

        public static string Get(string key)
        {
            lock (Sync) { string v; return Settings.TryGetValue(key, out v) ? v : null; }
        }

        public static void Set(string key, string value)
        {
            value = (value ?? "").Replace("\r", " ").Replace("\n", " "); // one value per line
            lock (Sync)
            {
                string old;
                if (Settings.TryGetValue(key, out old) && old == value) return; // unchanged: nothing to write
                Settings[key] = value;
                _dirty = true;
                _saveTimer.Change(400, System.Threading.Timeout.Infinite);
            }
        }

        /// <summary>Writes pending setting changes to disk now.</summary>
        public static void Flush()
        {
            lock (Sync)
            {
                if (!_dirty) return;
                try
                {
                    WriteAtomic(SettingsFile, string.Join("\r\n", _settings.Select(a => a.Key + "=" + a.Value)) + "\r\n");
                    _dirty = false;
                }
                catch (Exception) { _saveTimer.Change(2000, System.Threading.Timeout.Infinite); } // file busy: retry
            }
        }

        /// <summary>
        /// Writes to a temporary copy first, then swaps it in. A power cut or crash in the middle of a write can
        /// never leave a half-written settings, notes or to-do file behind.
        /// </summary>
        public static void WriteAtomic(string path, string text)
        {
            string temp = path + ".yeni";
            File.WriteAllText(temp, text, new System.Text.UTF8Encoding(false));
            if (File.Exists(path))
            {
                File.SetAttributes(path, FileAttributes.Normal);
                try { File.Replace(temp, path, null, true); }
                catch (IOException) { File.Copy(temp, path, true); File.Delete(temp); } // e.g. antivirus holds the file
            }
            else File.Move(temp, path);
        }

        // ----- Pins -----
        public static List<string> LoadPins()
        {
            return File.Exists(PinsFile) ? File.ReadAllLines(PinsFile).Where(s => s.Length > 0).ToList() : new List<string>();
        }

        public static void SavePins(IEnumerable<string> paths)
        {
            try { WriteAtomic(PinsFile, string.Join("\r\n", paths) + "\r\n"); }
            catch (Exception) { /* busy: written on the next change */ }
        }

        // ----- Moving files (works across drives too) -----
        public static string Move(string source, string targetFolder)
        {
            source = source.TrimEnd('\\');
            string target = UniquePath(targetFolder, Path.GetFileName(source));

            if (Directory.Exists(source)) FileSystem.MoveDirectory(source, target);
            else FileSystem.MoveFile(source, target);
            ProtectWallpaper();
            return target;
        }

        /// <summary>
        /// The wallpaper picture may have been moved, here or outside the program: then a copy is kept in the data
        /// folder, or the desktop would be black after the next sign-in. Runs in the background.
        /// </summary>
        public static void ProtectWallpaper()
        {
            System.Threading.Tasks.Task.Run(() =>
            {
                try { WindowsWallpaper.Protect(Folder, "duvar-kagidi"); }
                catch (Exception ex) { App.LogError(ex); }
            });
        }

        /// <summary>If the name is taken, finds a free one like "name (2).ext".</summary>
        public static string UniquePath(string folder, string name)
        {
            string target = Path.Combine(folder, name);
            for (int n = 2; File.Exists(target) || Directory.Exists(target); n++)
                target = Path.Combine(folder, Path.GetFileNameWithoutExtension(name) + " (" + n + ")" + Path.GetExtension(name));
            return target;
        }

        public static bool IsInside(string path, string folder)
        {
            return Path.GetFullPath(path).StartsWith(Path.GetFullPath(folder).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>A file or folder shown in the panels.</summary>
    class Item
    {
        public string FilePath { get; set; }
        public string Name { get; set; }
        public System.Windows.Media.ImageSource Icon { get; set; }
        public double Opacity { get; set; } = 1;

        public static Item Create(string path)
        {
            bool exists = File.Exists(path) || Directory.Exists(path);
            string name = Path.GetFileName(path.TrimEnd('\\'));
            return new Item { FilePath = path, Name = string.IsNullOrEmpty(name) ? path : name, Icon = Native.Icon(path), Opacity = exists ? 1 : 0.4 };
        }

        public void Open()
        {
            if (File.Exists(FilePath) || Directory.Exists(FilePath))
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(FilePath) { UseShellExecute = true });
        }
    }
}
