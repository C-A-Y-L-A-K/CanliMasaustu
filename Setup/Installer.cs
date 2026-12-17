using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using Microsoft.Win32;

namespace LiveDesktop.Setup
{
    /// <summary>
    /// Installs Live Desktop for the current user (no admin rights), or updates an existing installation in place:
    /// the running copy is closed, the files are replaced, files of older versions are removed, shortcuts and the
    /// Apps list entry are updated. Settings, the hidden pocket and the vault live in AppData and are not touched.
    /// </summary>
    class Installer
    {
        public string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\CanliMasaustu";
        public string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public string RunName = "CanliMasaustu";
        public string StartMenu = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        public string Desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        public bool CloseRunning = true; // can be turned off for testing

        public const string ShortcutName = "Live Desktop.lnk";
        public const string ExeName = "LiveDesktop.exe";
        /// <summary>Exe names of older versions (v1 was CanliMasaustu.exe).</summary>
        static readonly string[] OldExeNames = { "CanliMasaustu" };
        /// <summary>Set by the program (2.0.1+): asks the running copy to exit properly.</summary>
        const string ExitEventName = @"Local\CanliMasaustu_Kapat";

        public static readonly Version NewVersion = typeof(Installer).Assembly.GetName().Version;
        public static string NewVersionText { get { return NewVersion.Major + "." + NewVersion.Minor + "." + NewVersion.Build; } }

        public static string DefaultFolder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Live Desktop"); }
        }

        // ---------- Is it already installed? ----------

        /// <summary>Folder of the existing installation (null = not installed).</summary>
        public string ExistingFolder;
        /// <summary>Its version, e.g. "2.0.0" (null if unknown).</summary>
        public string ExistingVersion;

        public void FindExisting()
        {
            ExistingFolder = ExistingVersion = null;
            // 1) The Apps list entry (written by v1.1+ and by this installer)
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(UninstallKey))
                    if (k != null)
                    {
                        string folder = k.GetValue("InstallLocation") as string;
                        if (HasProgram(folder)) { ExistingFolder = folder.TrimEnd('\\'); ExistingVersion = k.GetValue("DisplayVersion") as string; }
                    }
            }
            catch { }
            // 2) The start-with-Windows entry (v1.0 had no Apps list entry)
            if (ExistingFolder == null)
                try
                {
                    using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                    {
                        string exe = k == null ? null : (k.GetValue(RunName) as string ?? "").Trim('"');
                        if (!string.IsNullOrEmpty(exe) && HasProgram(Path.GetDirectoryName(exe))) ExistingFolder = Path.GetDirectoryName(exe);
                    }
                }
                catch { }
            // 3) A running copy
            if (ExistingFolder == null)
                foreach (var p in RunningCopies())
                    using (p)
                        try { string dir = Path.GetDirectoryName(p.MainModule.FileName); if (HasProgram(dir)) { ExistingFolder = dir; break; } } catch { }

            if (ExistingFolder != null && ExistingVersion == null)
            {
                foreach (var name in new[] { ExeName }.Concat(OldExeNames.Select(n => n + ".exe")))
                {
                    string f = Path.Combine(ExistingFolder, name);
                    if (!File.Exists(f)) continue;
                    var v = FileVersionInfo.GetVersionInfo(f);
                    ExistingVersion = v.FileMajorPart + "." + v.FileMinorPart + "." + v.FileBuildPart;
                    break;
                }
            }
        }

        static bool HasProgram(string folder)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return false;
            return File.Exists(Path.Combine(folder, ExeName)) || OldExeNames.Any(n => File.Exists(Path.Combine(folder, n + ".exe")));
        }

        /// <summary>Is the installed version newer than this installer?</summary>
        public bool ExistingIsNewer
        {
            get { Version v; return ExistingVersion != null && Version.TryParse(ExistingVersion, out v) && v > new Version(NewVersion.Major, NewVersion.Minor, NewVersion.Build); }
        }

        static IEnumerable<Process> RunningCopies()
        {
            return new[] { "LiveDesktop" }.Concat(OldExeNames).SelectMany(Process.GetProcessesByName);
        }

        // ---------- Install / update ----------

        public event Action<string> Progress;
        void Report(string m) { if (Progress != null) Progress(m); }

        /// <summary>Installs into the folder. Throws with a readable message if something fails.</summary>
        public void Install(string folder, bool desktopShortcut, bool startMenuShortcut)
        {
            folder = Path.GetFullPath(folder).TrimEnd('\\');
            if (CloseRunning)
            {
                Report(Text.T("Çalışan Canlı Masaüstü kapatılıyor…", "Closing the running Live Desktop…"));
                CloseProgram();
            }

            Report(Text.T("Dosyalar kopyalanıyor…", "Copying files…"));
            Directory.CreateDirectory(folder);
            ExtractPayload(folder);

            Report(Text.T("Eski sürümün dosyaları temizleniyor…", "Removing files of the old version…"));
            foreach (var old in OldExeNames)
                foreach (var ext in new[] { ".exe", ".exe.config", ".pdb" })
                    TryDelete(Path.Combine(folder, old + ext));

            Report(Text.T("Kısayollar ve Windows kayıtları güncelleniyor…", "Updating shortcuts and Windows entries…"));
            string exe = Path.Combine(folder, ExeName);
            UpdateShortcuts(folder, exe, desktopShortcut, startMenuShortcut);
            Register(folder, exe);
        }

        /// <summary>Asks the running copy to exit (2.0.1+ saves everything on the way out); older versions are closed.</summary>
        void CloseProgram()
        {
            var running = RunningCopies().ToList();
            if (running.Count == 0) return;
            bool asked = false;
            try { using (var e = EventWaitHandle.OpenExisting(ExitEventName)) e.Set(); asked = true; } catch { /* older version: no such signal */ }
            var deadline = DateTime.Now.AddSeconds(asked ? 10 : 0);
            foreach (var p in running)
                using (p)
                {
                    try
                    {
                        int wait = (int)Math.Max(0, (deadline - DateTime.Now).TotalMilliseconds);
                        if (!p.WaitForExit(wait)) { p.Kill(); p.WaitForExit(5000); }
                    }
                    catch { }
                }
            Thread.Sleep(800); // the embedded browser (WebView2) processes exit a moment later and release the files
        }

        void ExtractPayload(string folder)
        {
            var stream = typeof(Installer).Assembly.GetManifestResourceStream("payload.zip");
            if (stream == null) throw new InvalidOperationException(Text.T("Kurulum paketi bozuk (program dosyaları yok).", "The setup package is damaged (program files missing)."));
            using (stream)
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                foreach (var entry in zip.Entries)
                {
                    string relative = entry.FullName.Replace('/', '\\');
                    string target = Path.GetFullPath(Path.Combine(folder, relative));
                    if (!target.StartsWith(folder + "\\", StringComparison.OrdinalIgnoreCase)) continue; // never outside the folder
                    if (relative.EndsWith("\\")) { Directory.CreateDirectory(target); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    Retry(() =>
                    {
                        if (File.Exists(target)) File.SetAttributes(target, FileAttributes.Normal);
                        using (var src = entry.Open())
                        using (var dst = File.Create(target)) src.CopyTo(dst);
                        File.SetLastWriteTime(target, entry.LastWriteTime.LocalDateTime);
                    }, Path.GetFileName(target));
                }
            }
        }

        /// <summary>A file that is still in use (the program was just closed) is retried for a few seconds.</summary>
        static void Retry(Action work, string name)
        {
            for (int i = 0; ; i++)
            {
                try { work(); return; }
                catch (IOException) when (i < 20) { Thread.Sleep(500); }
                catch (UnauthorizedAccessException) when (i < 20) { Thread.Sleep(500); }
                catch (Exception ex) { throw new IOException(Text.T(name + " yazılamadı: ", "Could not write " + name + ": ") + ex.Message, ex); }
            }
        }

        static void TryDelete(string f)
        {
            try { if (File.Exists(f)) { File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); } } catch { }
        }

        // ---------- Shortcuts ----------

        void UpdateShortcuts(string folder, string exe, bool desktopShortcut, bool startMenuShortcut)
        {
            // Shortcuts the user made to an old exe in this folder (it is gone now) are pointed at the new one
            foreach (var dir in new[] { Desktop, StartMenu })
            {
                if (!Directory.Exists(dir)) continue;
                foreach (var lnk in Directory.GetFiles(dir, "*.lnk"))
                    try
                    {
                        string target = ShortcutTarget(lnk);
                        if (target != null && OldExeNames.Any(n => string.Equals(target, Path.Combine(folder, n + ".exe"), StringComparison.OrdinalIgnoreCase)))
                            CreateShortcut(lnk, exe, folder);
                    }
                    catch { }
            }
            if (startMenuShortcut) CreateShortcut(Path.Combine(StartMenu, ShortcutName), exe, folder);
            if (desktopShortcut) CreateShortcut(Path.Combine(Desktop, ShortcutName), exe, folder);
        }

        public bool HasDesktopShortcut { get { return File.Exists(Path.Combine(Desktop, ShortcutName)); } }

        static string ShortcutTarget(string lnk)
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            try { return (string)shell.CreateShortcut(lnk).TargetPath; }
            finally { System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell); }
        }

        static void CreateShortcut(string lnk, string exe, string folder)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(lnk));
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            try
            {
                dynamic s = shell.CreateShortcut(lnk);
                s.TargetPath = exe;
                s.WorkingDirectory = folder;
                s.IconLocation = exe + ",0";
                s.Description = Text.T("Etkileşimli masaüstü", "Interactive desktop");
                s.Save();
            }
            finally { System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell); }
        }

        // ---------- Windows entries ----------

        void Register(string folder, string exe)
        {
            // Apps list (Settings → Apps): "Uninstall" there runs Uninstall.exe
            using (var k = Registry.CurrentUser.CreateSubKey(UninstallKey))
            {
                long sizeKb = new DirectoryInfo(folder).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) / 1024;
                k.SetValue("DisplayName", Text.T("Canlı Masaüstü", "Live Desktop"));
                k.SetValue("DisplayVersion", NewVersionText);
                k.SetValue("Publisher", "C-A-Y-L-A-K");
                k.SetValue("DisplayIcon", exe);
                k.SetValue("InstallLocation", folder);
                k.SetValue("UninstallString", "\"" + Path.Combine(folder, "Uninstall.exe") + "\"");
                k.SetValue("URLInfoAbout", "https://github.com/C-A-Y-L-A-K/CanliMasaustu");
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                k.SetValue("EstimatedSize", (int)sizeKb, RegistryValueKind.DWord);
            }
            // "Start with Windows" stays as the user set it; only an entry pointing at an old exe is moved to the new one
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                var stored = k == null ? null : k.GetValue(RunName) as string;
                if (stored != null && !string.Equals(stored.Trim('"'), exe, StringComparison.OrdinalIgnoreCase))
                {
                    string storedPath = stored.Trim('"');
                    bool oldExeHere = string.Equals(Path.GetDirectoryName(storedPath), folder, StringComparison.OrdinalIgnoreCase);
                    if (oldExeHere || !File.Exists(storedPath)) k.SetValue(RunName, "\"" + exe + "\"");
                }
            }
        }
    }
}
