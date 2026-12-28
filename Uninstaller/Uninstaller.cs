using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace LiveDesktop.Uninstaller
{
    /// <summary>
    /// Removes Live Desktop and all of its data. The paths can be passed in (a fake install can be used for testing).
    /// In the program folder ONLY the program's own files are deleted; other files the user put there are left alone.
    /// </summary>
    class Uninstaller
    {
        public string DataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CanliMasaustu");
        public string TempFolder = Path.Combine(Path.GetTempPath(), "CanliMasaustu_kasa");
        public string ProgramFolder = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
        public string Desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        public string StartMenu = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        public string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public string RunName = "CanliMasaustu";
        public string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\CanliMasaustu";
        public bool DeleteSelf = true;
        public bool KillProgram = true; // can be turned off for testing

        /// <summary>The program's own files from the release package (only these are deleted in the program folder).
        /// v1 shipped the exe as CanliMasaustu.exe (built as Wallpaper.exe); v2 ships LiveDesktop.exe.</summary>
        static readonly string[] ExeNames = { "LiveDesktop", "CanliMasaustu", "Wallpaper" };
        static readonly string[] OtherFiles =
        {
            "Microsoft.Web.WebView2.Core.dll", "Microsoft.Web.WebView2.WinForms.dll", "Microsoft.Web.WebView2.Wpf.dll",
            "Uninstall.exe.config", "Uninstall.pdb"
        };

        public event Action<string> Progress;
        void Report(string m) { if (Progress != null) Progress(m); }

        // ---------- Information before uninstalling ----------

        public string PocketFolder { get { return Path.Combine(DataFolder, "Cep"); } }

        public int PocketItemCount
        {
            get { return Directory.Exists(PocketFolder) ? Directory.EnumerateFileSystemEntries(PocketFolder).Count() : 0; }
        }

        /// <summary>Number of encrypted items in the vault (not counting the index file).</summary>
        public int VaultItemCount
        {
            get
            {
                string k = Path.Combine(DataFolder, "Kasa");
                return Directory.Exists(k) ? Directory.GetFiles(k, "*.kasa", SearchOption.AllDirectories).Count(f => !f.EndsWith("indeks.kasa", StringComparison.OrdinalIgnoreCase)) : 0;
            }
        }

        string NotesFile { get { return Path.Combine(DataFolder, "notlar.txt"); } }
        string TodoFile { get { return Path.Combine(DataFolder, "yapilacaklar.txt"); } }

        public bool HasNotes
        {
            get { return (File.Exists(NotesFile) && new FileInfo(NotesFile).Length > 0) || (File.Exists(TodoFile) && new FileInfo(TodoFile).Length > 0); }
        }

        public string PocketTargetName { get { return Text.T("Gizli Cepten Çıkanlar", "From the Hidden Pocket"); } }

        // ---------- Uninstall ----------

        /// <summary>Uninstalls. Returns the items that could not be deleted (empty = everything was cleaned up).</summary>
        public List<string> Run(bool movePocketToDesktop, bool saveNotes)
        {
            var left = new List<string>();

            Report(Text.T("Canlı Masaüstü kapatılıyor…", "Closing Live Desktop…"));
            if (KillProgram) CloseProgram();

            if (movePocketToDesktop && PocketItemCount > 0)
            {
                Report(Text.T("Gizli cepteki dosyalar masaüstüne taşınıyor…", "Moving the hidden pocket's files to the desktop…"));
                MovePocket(left);
            }
            if (saveNotes && HasNotes)
            {
                Report(Text.T("Notlar ve yapılacaklar masaüstüne kaydediliyor…", "Saving notes and to-dos to the desktop…"));
                SaveNotes();
            }

            Report(Text.T("Windows başlangıç ve Uygulamalar kayıtları siliniyor…", "Removing the startup and Apps list entries…"));
            Try(() => { using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true)) if (k != null && k.GetValue(RunName) != null) k.DeleteValue(RunName); }, Text.T("Başlangıç kaydı", "Startup entry"), left);
            Try(() => Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false), Text.T("Uygulamalar kaydı", "Apps list entry"), left);
            DeleteShortcuts(left);

            Report(Text.T("Ayarlar ve veriler siliniyor (AppData)…", "Deleting settings and data (AppData)…"));
            DeleteFolder(DataFolder, left);
            DeleteFolder(TempFolder, left);

            Report(Text.T("Program dosyaları siliniyor…", "Deleting program files…"));
            DeleteProgramFiles(left);

            Report(Text.T("Duvar kağıdı yenileniyor…", "Refreshing the wallpaper…"));
            RefreshWallpaper();
            return left;
        }

        void CloseProgram()
        {
            // 2.0.1+ exits properly when asked (it saves opened vault files on the way out); older versions are closed
            try
            {
                using (var e = EventWaitHandle.OpenExisting(@"Local\CanliMasaustu_Kapat"))
                {
                    e.Set();
                    for (int i = 0; i < 40 && Process.GetProcessesByName("LiveDesktop").Length > 0; i++) Thread.Sleep(250);
                }
            }
            catch { }
            foreach (var p in ExeNames.SelectMany(Process.GetProcessesByName))
            {
                try
                {
                    // "Wallpaper" is a common name: only close it if it runs from this folder
                    string path = p.MainModule.FileName;
                    bool ours = p.ProcessName != "Wallpaper" || string.Equals(Path.GetDirectoryName(path), ProgramFolder, StringComparison.OrdinalIgnoreCase);
                    if (!ours) continue;
                    p.Kill();
                    p.WaitForExit(5000);
                }
                catch { }
                finally { p.Dispose(); }
            }
            Thread.Sleep(800); // let the embedded browser (WebView2) processes exit too, so the files are released
        }

        /// <summary>Start menu / desktop shortcuts that point at the program in this folder (made by the installer or the user).</summary>
        void DeleteShortcuts(List<string> left)
        {
            foreach (var dir in new[] { StartMenu, Desktop })
            {
                if (!Directory.Exists(dir)) continue;
                foreach (var lnk in Directory.GetFiles(dir, "*.lnk"))
                {
                    string target;
                    try
                    {
                        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                        try { target = (string)shell.CreateShortcut(lnk).TargetPath; }
                        finally { Marshal.FinalReleaseComObject(shell); }
                    }
                    catch { continue; }
                    bool ours = !string.IsNullOrEmpty(target)
                                && string.Equals(Path.GetDirectoryName(target), ProgramFolder, StringComparison.OrdinalIgnoreCase)
                                && ExeNames.Any(n => string.Equals(Path.GetFileName(target), n + ".exe", StringComparison.OrdinalIgnoreCase));
                    if (ours) Try(() => File.Delete(lnk), Path.GetFileName(lnk), left);
                }
            }
        }

        void MovePocket(List<string> left)
        {
            string target = Path.Combine(Desktop, PocketTargetName);
            Directory.CreateDirectory(target);
            foreach (var item in Directory.EnumerateFileSystemEntries(PocketFolder).ToList())
            {
                string name = Path.GetFileName(item), dest = Path.Combine(target, name);
                for (int n = 2; File.Exists(dest) || Directory.Exists(dest); n++)
                    dest = Path.Combine(target, Path.GetFileNameWithoutExtension(name) + " (" + n + ")" + Path.GetExtension(name));
                Try(() =>
                {
                    if (Directory.Exists(item)) Microsoft.VisualBasic.FileIO.FileSystem.MoveDirectory(item, dest);
                    else Microsoft.VisualBasic.FileIO.FileSystem.MoveFile(item, dest);
                }, Text.T("Cepteki ", "Pocket item ") + name, left);
            }
        }

        void SaveNotes()
        {
            var sb = new StringBuilder();
            if (File.Exists(NotesFile) && new FileInfo(NotesFile).Length > 0)
                sb.AppendLine(Text.T("=== NOTLAR ===", "=== NOTES ===")).AppendLine(File.ReadAllText(NotesFile, Encoding.UTF8)).AppendLine();
            if (File.Exists(TodoFile) && new FileInfo(TodoFile).Length > 0)
            {
                sb.AppendLine(Text.T("=== YAPILACAKLAR ===", "=== TO-DO ==="));
                foreach (var line in File.ReadAllLines(TodoFile, Encoding.UTF8).Where(s => s.Length > 2))
                    sb.AppendLine((line[0] == '1' ? "[x] " : "[ ] ") + line.Substring(2));
            }
            string baseName = Text.T("Canlı Masaüstü - Notlarım", "Live Desktop - My notes");
            string file = Path.Combine(Desktop, baseName + ".txt");
            for (int i = 2; File.Exists(file); i++) file = Path.Combine(Desktop, baseName + " (" + i + ").txt");
            File.WriteAllText(file, sb.ToString(), Encoding.UTF8);
        }

        /// <summary>Clears hidden/read-only attributes and deletes the folder; retries a few times if it is locked.</summary>
        static void DeleteFolder(string folder, List<string> left)
        {
            if (!Directory.Exists(folder)) return;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try
                {
                    foreach (var f in Directory.EnumerateFileSystemEntries(folder, "*", SearchOption.AllDirectories))
                        File.SetAttributes(f, FileAttributes.Normal);
                    new DirectoryInfo(folder).Attributes = FileAttributes.Normal;
                    Directory.Delete(folder, true);
                    return;
                }
                catch (Exception) { Thread.Sleep(700); }
            }
            if (Directory.Exists(folder)) left.Add(folder);
        }

        void DeleteProgramFiles(List<string> left)
        {
            // Not in the program's own folder (e.g. testing from Visual Studio): do not touch program files
            if (!ExeNames.Any(n => File.Exists(Path.Combine(ProgramFolder, n + ".exe")))) return;

            var files = ExeNames.SelectMany(n => new[] { n + ".exe", n + ".exe.config", n + ".pdb" }).Concat(OtherFiles);
            foreach (var name in files)
            {
                string f = Path.Combine(ProgramFolder, name);
                if (File.Exists(f)) Try(() => { File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); }, name, left);
            }
            DeleteFolder(Path.Combine(ProgramFolder, "runtimes"), left);
            foreach (var n in ExeNames) DeleteFolder(Path.Combine(ProgramFolder, n + ".exe.WebView2"), left);

            _deleteSelf = DeleteSelf;
        }

        bool _deleteSelf;

        /// <summary>
        /// Called when the program exits. A running program cannot delete itself: a command prompt waits until
        /// Uninstall.exe has exited (retrying the delete until it succeeds), deletes it, and removes the folder if it is
        /// empty. (rmdir /s is NOT used: if the user keeps their own files there, the folder stays.)
        /// </summary>
        public void DeleteSelfOnExit()
        {
            if (!_deleteSelf) return;
            string me = Path.Combine(ProgramFolder, "Uninstall.exe");
            string command = "/c for /l %i in (1,1,30) do (if exist \"" + me + "\" (ping 127.0.0.1 -n 2 > nul & del /f /q \"" + me + "\" 2>nul)) & rmdir \"" + ProgramFolder + "\" 2>nul";
            Process.Start(new ProcessStartInfo("cmd.exe", command) { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
        }

        static void Try(Action work, string name, List<string> left)
        {
            try { work(); } catch { left.Add(name); }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SystemParametersInfo(uint a, uint b, StringBuilder c, uint d);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SystemParametersInfo(uint a, uint b, string c, uint d);
        [DllImport("user32.dll")] static extern bool RedrawWindow(IntPtr h, IntPtr rect, IntPtr region, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string w);

        /// <summary>After the video wallpaper is gone, makes Windows redraw its own wallpaper.</summary>
        static void RefreshWallpaper()
        {
            var sb = new StringBuilder(520);
            SystemParametersInfo(0x73, 520, sb, 0);
            // If the picture was moved or deleted, Windows shows its own saved copy. Loading the missing file again would
            // turn the desktop black, so the desktop is only repainted then.
            if (File.Exists(sb.ToString())) SystemParametersInfo(0x14, 0, sb.ToString(), 0);
            else RedrawWindow(FindWindow("Progman", null), IntPtr.Zero, IntPtr.Zero, 0x85 /* RDW_INVALIDATE | RDW_ERASE | RDW_ALLCHILDREN */);
        }
    }
}
