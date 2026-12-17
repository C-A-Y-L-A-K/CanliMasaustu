using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace LiveDesktop.Core
{
    /// <summary>
    /// Opened copies. "Open" decrypts an entry into a hidden temporary folder so a normal program can use it.
    /// Changes made there (an edited document, a new file in an opened folder...) are encrypted back into the vault
    /// a moment after they happen. Once the copy is no longer in use, it is deleted from the temporary folder.
    ///
    /// Each copy keeps its own copy of the key, so saving keeps working after the vault window locks. That is not a
    /// weaker lock: while the copy is open, its contents are on disk unencrypted anyway.
    /// </summary>
    static partial class Vault
    {
        /// <summary>Taken by every operation that writes vault files (adding, extracting, deleting, saving copies).</summary>
        static readonly object FileLock = new object();

        /// <summary>Next to each copy's folder: "&lt;folder&gt;.giris" holds the id of the vault entry it belongs to.</summary>
        const string MarkerExtension = ".giris";

        class OpenCopy
        {
            public string EntryId, Dir, Path;   // Dir: the copy's own temporary folder; Path: the file/folder inside it
            public bool IsFolder;
            public byte[] EncKey, MacKey;
            public string Fingerprint;          // what was last saved into the vault
            public DateTime OpenedUtc, LastChangeUtc;
            public FileSystemWatcher Watcher;
            public Timer SaveSoon;
        }

        static readonly List<OpenCopy> Copies = new List<OpenCopy>();
        static Timer _sweep;
        static int _sweeping;

        static readonly TimeSpan GraceAfterOpen = TimeSpan.FromSeconds(30);   // programs take a while to open a file
        static readonly TimeSpan QuietBeforeDelete = TimeSpan.FromSeconds(15); // no deleting right after a change

        static string PathOfId(string id) { return System.IO.Path.Combine(Folder, id + ".kasa"); }

        /// <summary>Decrypts an entry into a temporary folder and opens it. Changes are saved back into the vault.</summary>
        public static void Open(VaultEntry entry)
        {
            OpenCopy copy;
            lock (Copies) copy = Copies.FirstOrDefault(c => c.EntryId == entry.Id && (File.Exists(c.Path) || Directory.Exists(c.Path)));
            if (copy == null)
            {
                string dir = System.IO.Path.Combine(TempFolder, Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(TempFolder).Attributes |= FileAttributes.Hidden;
                Directory.CreateDirectory(dir);
                File.WriteAllText(dir + MarkerExtension, entry.Id);
                string path = Extract(entry, dir, false);
                copy = new OpenCopy
                {
                    EntryId = entry.Id, Dir = dir, Path = path, IsFolder = entry.IsFolder,
                    EncKey = (byte[])_encKey.Clone(), MacKey = (byte[])_macKey.Clone(),
                    OpenedUtc = DateTime.UtcNow, LastChangeUtc = DateTime.UtcNow
                };
                copy.Fingerprint = Fingerprint(copy);
                Track(copy);
            }
            else copy.OpenedUtc = DateTime.UtcNow; // opened again: give the program time before checking "in use"
            Launch(copy.Path);
        }

        /// <summary>Opens the copy with its program (replaced in tests).</summary>
        internal static Action<string> Launch = path =>
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });

        static void Track(OpenCopy copy)
        {
            copy.SaveSoon = new Timer(_ => SaveCopy(copy));
            Watch(copy);
            lock (Copies)
            {
                Copies.Add(copy);
                if (_sweep == null) _sweep = new Timer(_ => Sweep(), null, 10000, 10000);
            }
        }

        /// <summary>A change in the copy is saved 2 seconds later (after the program has finished writing).</summary>
        static void Watch(OpenCopy copy)
        {
            try
            {
                copy.Watcher = new FileSystemWatcher(copy.Dir) { IncludeSubdirectories = true, InternalBufferSize = 32768 };
                FileSystemEventHandler changed = (s, e) =>
                {
                    copy.LastChangeUtc = DateTime.UtcNow;
                    try { copy.SaveSoon.Change(2000, Timeout.Infinite); } catch (ObjectDisposedException) { }
                };
                copy.Watcher.Changed += changed; copy.Watcher.Created += changed; copy.Watcher.Deleted += changed;
                copy.Watcher.Renamed += (s, e) => changed(s, e);
                copy.Watcher.EnableRaisingEvents = true;
            }
            catch { /* the sweep below still saves changes, just a little later */ }
        }

        /// <summary>
        /// A snapshot of the copy (names, sizes, change times). Null while the file is missing, e.g. in the middle of
        /// a program saving it as "write a new file, then swap".
        /// </summary>
        static string Fingerprint(OpenCopy c)
        {
            try
            {
                if (!c.IsFolder)
                {
                    var f = new FileInfo(c.Path);
                    return f.Exists ? f.Length + "|" + f.LastWriteTimeUtc.Ticks : null;
                }
                var d = new DirectoryInfo(c.Path);
                if (!d.Exists) return null;
                var sb = new StringBuilder();
                foreach (var i in d.EnumerateFileSystemInfos("*", SearchOption.AllDirectories)
                                   .Where(i => !IsScratchFile(i)).OrderBy(i => i.FullName, StringComparer.OrdinalIgnoreCase))
                {
                    sb.Append(i.FullName.Substring(d.FullName.Length)).Append('|');
                    var f = i as FileInfo;
                    sb.Append(f != null ? f.Length + "|" + f.LastWriteTimeUtc.Ticks : "D").Append('\n');
                }
                return sb.ToString();
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        /// <summary>Lock files programs create next to an open document (Office's "~$name"): not saved into the vault.</summary>
        static bool IsScratchFile(FileSystemInfo i) { return i is FileInfo && i.Name.StartsWith("~$"); }

        /// <summary>Encrypts the copy back into the vault if it changed. False = could not save now (try again later).</summary>
        static bool SaveCopy(OpenCopy c)
        {
            // Always FileLock first, then the copy (the same order everywhere, so two threads never wait on each other)
            lock (FileLock)
            {
                lock (c)
                {
                    if (c.EncKey == null) return true; // already discarded
                    string now = Fingerprint(c);
                    if (now == null || now == c.Fingerprint) return true;
                    string target = PathOfId(c.EntryId);
                    if (!File.Exists(target)) return true; // deleted or taken out of the vault meanwhile: nothing to save into
                    string fresh = target + ".yeni", zip = null;
                    try
                    {
                        string source = c.Path;
                        if (c.IsFolder) { zip = System.IO.Path.Combine(TempFolder, Guid.NewGuid().ToString("N") + ".zip"); ZipFolder(c.Path, zip); source = zip; }
                        // Read even while the program that has it open is writing to it (Word, for example, keeps it open)
                        using (var i = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                        using (var o = File.Create(fresh)) Encrypt(i, o, c.EncKey, c.MacKey);
                        try { File.Replace(fresh, target, null); }
                        catch (IOException) { File.Copy(fresh, target, true); File.Delete(fresh); }
                        c.Fingerprint = now;
                        return true;
                    }
                    catch (IOException) { return false; }
                    catch (UnauthorizedAccessException) { return false; }
                    finally
                    {
                        try { if (File.Exists(fresh)) File.Delete(fresh); } catch { }
                        try { if (zip != null) File.Delete(zip); } catch { }
                    }
                }
            }
        }

        /// <summary>Like ZipFile.CreateFromDirectory, but reads files other programs still have open, and keeps empty folders.</summary>
        static void ZipFolder(string folder, string zipPath)
        {
            var root = new DirectoryInfo(folder);
            using (var z = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            {
                foreach (var i in root.EnumerateFileSystemInfos("*", SearchOption.AllDirectories))
                {
                    string name = i.FullName.Substring(root.FullName.Length + 1).Replace('\\', '/');
                    if (i is DirectoryInfo)
                    {
                        if (!((DirectoryInfo)i).EnumerateFileSystemInfos().Any()) z.CreateEntry(name + "/");
                        continue;
                    }
                    if (IsScratchFile(i)) continue;
                    var e = z.CreateEntry(name, CompressionLevel.Fastest);
                    e.LastWriteTime = i.LastWriteTime;
                    using (var src = new FileStream(i.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var dst = e.Open()) src.CopyTo(dst);
                }
            }
        }

        /// <summary>Every 10 seconds: save what changed, delete the copies no program is using any more.</summary>
        static void Sweep()
        {
            if (Interlocked.Exchange(ref _sweeping, 1) == 1) return;
            try
            {
                List<OpenCopy> all;
                lock (Copies) all = Copies.ToList();
                foreach (var c in all)
                {
                    bool saved = SaveCopy(c);
                    if (!Directory.Exists(c.Dir)) { Discard(c); continue; }
                    var now = DateTime.UtcNow;
                    if (saved && now - c.OpenedUtc > GraceAfterOpen && now - c.LastChangeUtc > QuietBeforeDelete && !InUse(c))
                        Discard(c);
                }
            }
            catch { }
            finally { Interlocked.Exchange(ref _sweeping, 0); }
        }

        /// <summary>Forgets a copy: deletes its temporary folder and wipes its key.</summary>
        static void Discard(OpenCopy c)
        {
            lock (c)
            {
                if (c.EncKey == null) return;
                if (c.Watcher != null) { c.Watcher.Dispose(); c.Watcher = null; }
                if (Directory.Exists(c.Dir))
                {
                    // Renamed first: that fails while any program holds a file in it, and then nothing is touched.
                    // (Deleting straight away could delete half the files and then stop at an open one.)
                    string gone = c.Dir + ".sil";
                    try { Directory.Move(c.Dir, gone); }
                    catch { Watch(c); return; } // still in use: keep it, try again on the next sweep
                    try { Directory.Delete(gone, true); } catch { /* no marker any more: removed on the next start */ }
                }
                if (c.SaveSoon != null) c.SaveSoon.Dispose();
                try { File.Delete(c.Dir + MarkerExtension); } catch { }
                if (c.EncKey != null) { Array.Clear(c.EncKey, 0, c.EncKey.Length); Array.Clear(c.MacKey, 0, c.MacKey.Length); }
                c.EncKey = c.MacKey = null;
            }
            lock (Copies) Copies.Remove(c);
        }

        /// <summary>Saves the copies of one entry right now (before it is taken out of the vault).</summary>
        static void SaveOpenCopies(string entryId)
        {
            List<OpenCopy> mine;
            lock (Copies) mine = Copies.Where(c => c.EntryId == entryId).ToList();
            foreach (var c in mine) SaveCopy(c);
        }

        /// <summary>The entry left the vault (deleted or extracted): its opened copies are not saved any more.</summary>
        static void ForgetOpenCopies(string entryId)
        {
            List<OpenCopy> mine;
            lock (Copies) mine = Copies.Where(c => c.EntryId == entryId).ToList();
            foreach (var c in mine) Discard(c);
        }

        // ---------- Is a copy still in use? ----------

        delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr l);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        static readonly uint OurProcess = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;

        /// <summary>
        /// A copy is in use if a program holds one of its files open, or if a window title shows one of its names
        /// (Notepad, Paint, photo viewers... read the file and close it, but show its name; Explorer shows the folder's).
        /// When unsure, it counts as in use: deleting too late is harmless, too early would lose work.
        /// </summary>
        static bool InUse(OpenCopy c)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var files = new List<string>();
            try
            {
                if (c.IsFolder)
                {
                    names.Add(System.IO.Path.GetFileName(c.Path));
                    foreach (var i in new DirectoryInfo(c.Path).EnumerateFileSystemInfos("*", SearchOption.AllDirectories).Take(2000))
                    {
                        AddNames(names, i.Name, i is FileInfo);
                        if (i is FileInfo) files.Add(i.FullName);
                    }
                }
                else
                {
                    if (File.Exists(c.Path)) AddNames(names, System.IO.Path.GetFileName(c.Path), true);
                    files.AddRange(Directory.GetFiles(c.Dir)); // with the lock file a program may put next to it
                }
                names.Add(System.IO.Path.GetFileName(c.Dir));
            }
            catch { return true; }

            foreach (var f in files)
            {
                if (IsScratchFile(new FileInfo(f))) return true; // Office's lock file: the document is open
                try { using (new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.None)) { } }
                catch (IOException) { return true; }          // another program has it open
                catch (UnauthorizedAccessException) { }
            }

            bool shown = false;
            EnumWindows((h, l) =>
            {
                if (!IsWindowVisible(h)) return true;
                uint pid; GetWindowThreadProcessId(h, out pid);
                if (pid == OurProcess) return true;
                var sb = new StringBuilder(512);
                if (GetWindowText(h, sb, 512) == 0) return true;
                string title = sb.ToString();
                foreach (var n in names)
                    if (ShowsName(title, n)) { shown = true; return false; }
                return true;
            }, IntPtr.Zero);
            return shown;
        }

        /// <summary>Does the title contain the name as a whole word ("rapor" in "rapor.docx - Word", not in "raporlar")?</summary>
        static bool ShowsName(string title, string name)
        {
            return System.Text.RegularExpressions.Regex.IsMatch(title, @"(?<!\w)" + System.Text.RegularExpressions.Regex.Escape(name) + @"(?!\w)",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
        }

        static void AddNames(HashSet<string> names, string name, bool isFile)
        {
            if (name.Length >= 3) names.Add(name);
            if (isFile)
            {
                string bare = System.IO.Path.GetFileNameWithoutExtension(name);
                if (bare.Length >= 3) names.Add(bare); // many programs show the name without the extension
            }
        }

        // ---------- Program start / exit / unlock ----------

        /// <summary>
        /// On program start. Temporary folders with a marker may hold changes not yet saved (the program was closed
        /// while they were in use): they are kept until the vault is next unlocked. Everything else is deleted.
        /// </summary>
        public static void CleanTemp()
        {
            try
            {
                if (!Directory.Exists(TempFolder)) return;
                foreach (var d in Directory.GetDirectories(TempFolder))
                {
                    if (File.Exists(d + MarkerExtension)) continue;
                    if (d.EndsWith(".sil")) { try { Directory.Delete(d, true); } catch { } continue; } // already saved, half deleted
                    // Copies from versions before 2.0.1 (no marker): changes made in them were never saved into the
                    // vault, so they go to the Recycle Bin instead of being deleted for good
                    try
                    {
                        Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(d, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                            Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin, Microsoft.VisualBasic.FileIO.UICancelOption.DoNothing);
                    }
                    catch { }
                }
                foreach (var m in Directory.GetFiles(TempFolder, "*" + MarkerExtension))
                    if (!Directory.Exists(m.Substring(0, m.Length - MarkerExtension.Length))) try { File.Delete(m); } catch { }
                foreach (var z in Directory.GetFiles(TempFolder, "*.zip")) try { File.Delete(z); } catch { }
                if (!Directory.EnumerateFileSystemEntries(TempFolder).Any()) Directory.Delete(TempFolder);
            }
            catch { }
        }

        /// <summary>After unlocking: copies left from the last run are tracked again (saved into the vault, then deleted).</summary>
        static void AdoptLeftovers()
        {
            try
            {
                if (!Directory.Exists(TempFolder)) return;
                foreach (var m in Directory.GetFiles(TempFolder, "*" + MarkerExtension))
                {
                    string dir = m.Substring(0, m.Length - MarkerExtension.Length);
                    lock (Copies) if (Copies.Any(c => string.Equals(c.Dir, dir, StringComparison.OrdinalIgnoreCase))) continue;
                    string id = File.ReadAllText(m).Trim();
                    var inside = Directory.Exists(dir) ? Directory.GetFileSystemEntries(dir) : new string[0];
                    if (inside.Length != 1 || !File.Exists(PathOfId(id)))
                    {
                        // Not a copy we can put back (the entry left the vault): it is no longer needed
                        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); File.Delete(m); } catch { }
                        continue;
                    }
                    var copy = new OpenCopy
                    {
                        EntryId = id, Dir = dir, Path = inside[0], IsFolder = Directory.Exists(inside[0]),
                        EncKey = (byte[])_encKey.Clone(), MacKey = (byte[])_macKey.Clone(),
                        Fingerprint = "", // unknown: save it once
                        OpenedUtc = DateTime.UtcNow, LastChangeUtc = DateTime.UtcNow
                    };
                    Track(copy);
                    ThreadPool.QueueUserWorkItem(_ => SaveCopy(copy));
                }
            }
            catch { }
        }

        /// <summary>
        /// On program exit: saves every copy into the vault and deletes the ones no longer in use. Copies still open in
        /// a program stay (with their marker) and are saved again after the next unlock.
        /// </summary>
        public static void CloseOpenCopies()
        {
            lock (Copies) { if (_sweep != null) { _sweep.Dispose(); _sweep = null; } }
            List<OpenCopy> all;
            lock (Copies) all = Copies.ToList();
            foreach (var c in all)
            {
                if (SaveCopy(c) && !InUse(c)) Discard(c);
                else lock (c) { if (c.Watcher != null) c.Watcher.Dispose(); }
            }
            CleanTemp();
        }
    }
}
