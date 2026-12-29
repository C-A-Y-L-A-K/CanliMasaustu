using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace LiveDesktop.Core
{
    /// <summary>
    /// The normal (still) Windows wallpaper. Windows only remembers the path of the picture: if the file is moved (for
    /// example into the hidden pocket) or deleted, the desktop is black after the next sign-in. Shared with the uninstaller.
    /// </summary>
    static class WindowsWallpaper
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SystemParametersInfo(uint a, uint b, StringBuilder c, uint d);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SystemParametersInfo(uint a, uint b, string c, uint d);
        [DllImport("user32.dll")] static extern bool RedrawWindow(IntPtr h, IntPtr rect, IntPtr region, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string w);

        const uint GetWallpaper = 0x73, SetWallpaper = 0x14;
        static readonly object Sync = new object();

        static string CurrentPath()
        {
            var sb = new StringBuilder(520);
            SystemParametersInfo(GetWallpaper, 520, sb, 0);
            return sb.ToString();
        }

        /// <summary>Makes Windows redraw the wallpaper (when the video wallpaper goes away).</summary>
        public static void Refresh()
        {
            string path = CurrentPath();
            // Loading a missing file would turn the desktop black, so the desktop is only repainted then
            if (File.Exists(path)) SystemParametersInfo(SetWallpaper, 0, path, 0);
            else RedrawWindow(FindWindow("Progman", null), IntPtr.Zero, IntPtr.Zero, 0x85 /* RDW_INVALIDATE | RDW_ERASE | RDW_ALLCHILDREN */);
        }

        /// <summary>
        /// If the wallpaper picture is gone, puts a copy of it into the folder and makes that the wallpaper.
        /// </summary>
        /// <param name="folderToBeDeleted">Used when uninstalling: a picture inside this folder counts as gone. The target
        /// folder is the user's own then, so nothing in it is overwritten or deleted.</param>
        public static void Protect(string folder, string name, string folderToBeDeleted = null)
        {
            lock (Sync)
                Protect(folder, name, folderToBeDeleted, CurrentPath(), SavedCopy, p => SystemParametersInfo(SetWallpaper, 0, p, 3 /* remember it, tell the other programs */));
        }

        static void Protect(string folder, string name, string folderToBeDeleted, string current, Func<string, string> savedCopy, Func<string, bool> set)
        {
            if (string.IsNullOrEmpty(current)) return; // a plain colour
            bool exists = File.Exists(current), uninstalling = folderToBeDeleted != null;
            if (exists && (!uninstalling || !current.StartsWith(folderToBeDeleted.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)))
            {
                if (!uninstalling) DeleteCopies(folder, name, current); // another picture was chosen: the copy is not needed any more
                return;
            }

            string source = exists ? current : savedCopy(current);
            if (source == null) return;
            Directory.CreateDirectory(folder);
            string extension = Extension(source), target = Path.Combine(folder, name + extension);
            for (int n = 2; uninstalling && File.Exists(target); n++) target = Path.Combine(folder, name + " (" + n + ")" + extension);
            File.Copy(source, target, !uninstalling);
            File.SetAttributes(target, FileAttributes.Normal);
            if (set(target) && !uninstalling) DeleteCopies(folder, name, target);
        }

        static void DeleteCopies(string folder, string name, string except)
        {
            foreach (var extension in new[] { ".png", ".bmp", ".jpg" })
            {
                string file = Path.Combine(folder, name + extension);
                if (!string.Equals(file, except, StringComparison.OrdinalIgnoreCase)) File.Delete(file);
            }
        }

        /// <summary>The copy Windows keeps of the picture. Null if there is none or it belongs to another picture.</summary>
        static string SavedCopy(string picture)
        {
            using (var type = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Wallpapers"))
                if (type != null && type.GetValue("BackgroundType") is int t && t != 0) return null; // slideshow, Spotlight: Windows changes it itself
            using (var desktop = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop"))
            {
                if (desktop == null) return null;
                if (desktop.GetValue("TranscodedImageCount") is int count && count > 1) return null; // a different picture per monitor
                var record = desktop.GetValue("TranscodedImageCache") as byte[]; // 24 bytes (size, date), then the path
                if (record == null || record.Length <= 24) return null;
                string path = Encoding.Unicode.GetString(record, 24, record.Length - 24).Split('\0')[0];
                if (!string.Equals(path, picture, StringComparison.OrdinalIgnoreCase)) return null;
            }
            string copy = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Themes\TranscodedWallpaper");
            return File.Exists(copy) ? copy : null;
        }

        /// <summary>The copy of Windows has no extension: the first bytes tell the format.</summary>
        static string Extension(string file)
        {
            using (var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                int first = s.ReadByte();
                return first == 0x89 ? ".png" : first == 'B' ? ".bmp" : ".jpg";
            }
        }
    }
}
