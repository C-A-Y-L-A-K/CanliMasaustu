using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace LiveDesktop.Core
{
    class VaultEntry
    {
        public string Id;
        public string Name;
        public bool IsFolder;
    }

    /// <summary>
    /// Encrypted vault. Every file is encrypted with AES-256 and protected against tampering with HMAC-SHA256.
    /// File names are kept in an encrypted index too; on disk only randomly named .kasa files are visible.
    /// Folders are zipped first, then encrypted.
    ///
    /// Keys: a random 512-bit data key encrypts the files. That data key is stored twice, each copy wrapped with a
    /// key derived (PBKDF2-SHA256) from a secret: once from the password and, optionally, once from the recovery
    /// picture sequence. So a forgotten password can be replaced using the pictures, without re-encrypting the
    /// files. Neither the password nor the sequence is stored anywhere.
    /// </summary>
    static class Vault
    {
        public static readonly string Folder = Path.Combine(Storage.Folder, "Kasa");
        static readonly string IndexFile = Path.Combine(Folder, "indeks.kasa");
        // Salt + wrapped keys live in the vault's OWN folder (deleting the settings file cannot reset the vault)
        static readonly string InfoFile = Path.Combine(Folder, "kasa.bilgi");
        static readonly string AttemptsFile = Path.Combine(Folder, "kurtarma.deneme");
        public static readonly string TempFolder = Path.Combine(Path.GetTempPath(), "CanliMasaustu_kasa");
        static readonly byte[] V1Check = Encoding.UTF8.GetBytes("CanliMasaustu-kasa-v1");

        const int PasswordRounds = 200000;
        const int RecoveryRounds = 300000;       // the picture sequence has few combinations: make each guess slower than a password check
        public const int RecoveryLength = 4;     // pictures to pick, in order
        public const int RecoveryChoices = 9;    // pictures on the grid
        const int MaxRecoveryAttempts = 5;
        static readonly TimeSpan RecoveryLockout = TimeSpan.FromMinutes(5);

        static byte[] _encKey, _macKey;

        static Vault()
        {
            Directory.CreateDirectory(Folder).Attributes |= FileAttributes.Hidden;

            // Migration from very old versions: the info used to be in ayarlar.txt
            string salt = Storage.Get("kasa.tuz"), check = Storage.Get("kasa.dogrulama");
            if (!File.Exists(InfoFile) && !string.IsNullOrEmpty(salt) && !string.IsNullOrEmpty(check))
                File.WriteAllLines(InfoFile, new[] { salt, check });
            if (!string.IsNullOrEmpty(salt) || !string.IsNullOrEmpty(check)) { Storage.Set("kasa.tuz", ""); Storage.Set("kasa.dogrulama", ""); }
        }

        // ---------- Info file ----------
        // v1: [salt, check]                         key = PBKDF2(password) used directly
        // v2: ["v2", pwSalt, pwWrapped, recSalt, recWrapped]   (recovery lines empty when not set)

        class Info { public byte[] PwSalt, PwWrapped, RecSalt, RecWrapped; public byte[] V1Salt, V1Check; }

        static Info ReadInfo()
        {
            if (!File.Exists(InfoFile)) return null;
            var l = File.ReadAllLines(InfoFile);
            Func<int, byte[]> b = i => i < l.Length && l[i].Length > 0 ? Convert.FromBase64String(l[i]) : null;
            if (l.Length >= 3 && l[0] == "v2") return new Info { PwSalt = b(1), PwWrapped = b(2), RecSalt = b(3), RecWrapped = b(4) };
            if (l.Length >= 2) return new Info { V1Salt = b(0), V1Check = b(1) };
            return null;
        }

        static void WriteInfo(Info i)
        {
            Func<byte[], string> s = x => x == null ? "" : Convert.ToBase64String(x);
            if (File.Exists(InfoFile)) File.SetAttributes(InfoFile, FileAttributes.Normal);
            Storage.WriteAtomic(InfoFile, string.Join("\r\n", "v2", s(i.PwSalt), s(i.PwWrapped), s(i.RecSalt), s(i.RecWrapped)) + "\r\n");
            File.SetAttributes(InfoFile, FileAttributes.Hidden | FileAttributes.ReadOnly);
        }

        /// <summary>Are there encrypted files in the vault folder but no info file (it was deleted by hand)?</summary>
        public static bool HasOrphanFiles
        {
            get { return !File.Exists(InfoFile) && Directory.GetFiles(Folder, "*.kasa").Length > 0; }
        }

        public static bool IsSetUp { get { return ReadInfo() != null; } }
        public static bool IsUnlocked { get { return _encKey != null; } }
        public static bool HasRecovery { get { var i = ReadInfo(); return i != null && i.RecWrapped != null; } }

        static byte[] Derive(string secret, byte[] salt, int rounds)
        {
            using (var k = new Rfc2898DeriveBytes(secret, salt, rounds, HashAlgorithmName.SHA256)) return k.GetBytes(64);
        }

        static byte[] Random(int n) { var b = new byte[n]; using (var r = RandomNumberGenerator.Create()) r.GetBytes(b); return b; }

        static void Load(byte[] dataKey)
        {
            Lock();
            _encKey = dataKey.Take(32).ToArray();
            _macKey = dataKey.Skip(32).Take(32).ToArray();
        }

        static byte[] DataKey { get { return _encKey.Concat(_macKey).ToArray(); } }

        /// <summary>Encrypts the 64-byte data key with a key derived from a secret.</summary>
        static byte[] Wrap(byte[] kek, byte[] dataKey)
        {
            using (var i = new MemoryStream(dataKey)) using (var o = new MemoryStream())
            {
                Encrypt(i, o, kek.Take(32).ToArray(), kek.Skip(32).ToArray());
                return o.ToArray();
            }
        }

        /// <summary>Returns the data key, or null if the secret was wrong (the HMAC does not match).</summary>
        static byte[] Unwrap(byte[] kek, byte[] wrapped)
        {
            try
            {
                using (var i = new MemoryStream(wrapped)) using (var o = new MemoryStream())
                {
                    Decrypt(i, o, kek.Take(32).ToArray(), kek.Skip(32).ToArray());
                    var key = o.ToArray();
                    return key.Length == 64 ? key : null;
                }
            }
            catch (CryptographicException) { return null; }
        }

        /// <summary>First use: sets the password and creates an empty vault.</summary>
        public static void Setup(string password)
        {
            if (IsSetUp) throw new InvalidOperationException("The vault is already set up; its password cannot be set again.");

            // The info file was deleted but old encrypted files remain: do not overwrite them, move them aside
            if (HasOrphanFiles)
            {
                string old = Path.Combine(Folder, "eski_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
                Directory.CreateDirectory(old);
                foreach (var f in Directory.GetFiles(Folder, "*.kasa")) File.Move(f, Path.Combine(old, Path.GetFileName(f)));
            }

            var dataKey = Random(64);
            var salt = Random(16);
            WriteInfo(new Info { PwSalt = salt, PwWrapped = Wrap(Derive(password, salt, PasswordRounds), dataKey) });
            Load(dataKey);
            WriteIndex(new List<VaultEntry>());
        }

        /// <summary>Tries the password; if it is right the vault is unlocked. A v1 vault is upgraded on the way.</summary>
        public static bool Unlock(string password)
        {
            var info = ReadInfo();
            if (info == null) return false;
            if (info.PwWrapped != null)
            {
                var key = Unwrap(Derive(password, info.PwSalt, PasswordRounds), info.PwWrapped);
                if (key == null) { Lock(); return false; }
                Load(key);
                return true;
            }

            // v1: the key derived from the password is the data key itself
            var derived = Derive(password, info.V1Salt, PasswordRounds);
            byte[] tag;
            using (var h = new HMACSHA256(derived.Skip(32).ToArray())) tag = h.ComputeHash(V1Check);
            if (!SameBytes(tag, info.V1Check)) { Lock(); return false; }
            Load(derived);
            var salt = Random(16);
            WriteInfo(new Info { PwSalt = salt, PwWrapped = Wrap(Derive(password, salt, PasswordRounds), derived) }); // upgrade to v2
            return true;
        }

        /// <summary>Sets a new password (vault must be unlocked, e.g. right after recovery).</summary>
        public static void ChangePassword(string password)
        {
            if (!IsUnlocked) throw new InvalidOperationException("Vault is locked.");
            var info = ReadInfo();
            info.PwSalt = Random(16);
            info.PwWrapped = Wrap(Derive(password, info.PwSalt, PasswordRounds), DataKey);
            info.V1Salt = info.V1Check = null;
            WriteInfo(info);
        }

        // ---------- Recovery pictures ----------

        static string SequenceSecret(IList<int> sequence) { return "kurtarma:" + string.Join(",", sequence); }

        /// <summary>Stores the recovery picture sequence (vault must be unlocked).</summary>
        public static void SetRecovery(IList<int> sequence)
        {
            if (!IsUnlocked) throw new InvalidOperationException("Vault is locked.");
            if (sequence.Count != RecoveryLength || sequence.Distinct().Count() != RecoveryLength) throw new ArgumentException("sequence");
            var info = ReadInfo();
            info.RecSalt = Random(16);
            info.RecWrapped = Wrap(Derive(SequenceSecret(sequence), info.RecSalt, RecoveryRounds), DataKey);
            WriteInfo(info);
        }

        /// <summary>How long recovery is blocked after too many wrong sequences (zero = not blocked).</summary>
        public static TimeSpan RecoveryBlockedFor
        {
            get
            {
                int count; DateTime until;
                ReadAttempts(out count, out until);
                var left = until - DateTime.UtcNow;
                return left > TimeSpan.Zero ? left : TimeSpan.Zero;
            }
        }

        public static int RecoveryAttemptsLeft
        {
            get { int count; DateTime until; ReadAttempts(out count, out until); return MaxRecoveryAttempts - count; }
        }

        static void ReadAttempts(out int count, out DateTime until)
        {
            count = 0; until = DateTime.MinValue;
            try
            {
                if (!File.Exists(AttemptsFile)) return;
                var p = File.ReadAllText(AttemptsFile).Trim().Split('|');
                count = int.Parse(p[0]);
                until = new DateTime(long.Parse(p[1]), DateTimeKind.Utc);
            }
            catch { }
        }

        static void WriteAttempts(int count, DateTime until)
        {
            try { Storage.WriteAtomic(AttemptsFile, count + "|" + until.Ticks); } catch { }
        }

        /// <summary>
        /// Tries the recovery sequence. If it is right the vault is unlocked (then call ChangePassword).
        /// After 5 wrong sequences recovery is blocked for 5 minutes.
        /// </summary>
        public static bool Recover(IList<int> sequence)
        {
            if (RecoveryBlockedFor > TimeSpan.Zero) return false;
            var info = ReadInfo();
            if (info == null || info.RecWrapped == null) return false;
            var key = Unwrap(Derive(SequenceSecret(sequence), info.RecSalt, RecoveryRounds), info.RecWrapped);
            if (key != null)
            {
                WriteAttempts(0, DateTime.MinValue);
                Load(key);
                return true;
            }
            int count; DateTime until;
            ReadAttempts(out count, out until);
            count++;
            if (count >= MaxRecoveryAttempts) WriteAttempts(0, DateTime.UtcNow + RecoveryLockout);
            else WriteAttempts(count, DateTime.MinValue);
            return false;
        }

        public static void Lock()
        {
            if (_encKey != null) Array.Clear(_encKey, 0, _encKey.Length);
            if (_macKey != null) Array.Clear(_macKey, 0, _macKey.Length);
            _encKey = _macKey = null;
        }

        /// <summary>Deletes decrypted temporary copies that were opened for viewing (on app start/exit).</summary>
        public static void CleanTemp()
        {
            try { if (Directory.Exists(TempFolder)) Directory.Delete(TempFolder, true); } catch { /* a file is still open: next time */ }
        }

        static bool SameBytes(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        // ---------- Encrypted format: [HMAC 32][IV 16][AES-CBC data] ----------

        static void Encrypt(Stream input, Stream output) { Encrypt(input, output, _encKey, _macKey); }
        static void Decrypt(Stream input, Stream output) { Decrypt(input, output, _encKey, _macKey); }

        static void Encrypt(Stream input, Stream output, byte[] encKey, byte[] macKey)
        {
            if (encKey == null) throw new InvalidOperationException("Vault is locked.");
            output.Write(new byte[32], 0, 32);
            using (var aes = Aes.Create())
            {
                aes.Key = encKey;
                aes.GenerateIV();
                output.Write(aes.IV, 0, 16);
                using (var cs = new CryptoStream(output, aes.CreateEncryptor(), CryptoStreamMode.Write, true))
                {
                    input.CopyTo(cs);
                    cs.FlushFinalBlock();
                }
            }
            output.Position = 32;
            byte[] tag;
            using (var h = new HMACSHA256(macKey)) tag = h.ComputeHash(output);
            output.Position = 0;
            output.Write(tag, 0, 32);
        }

        static void Decrypt(Stream input, Stream output, byte[] encKey, byte[] macKey)
        {
            if (encKey == null) throw new InvalidOperationException("Vault is locked.");
            var tag = new byte[32];
            if (input.Read(tag, 0, 32) != 32) throw new CryptographicException("The file is damaged.");
            byte[] computed;
            using (var h = new HMACSHA256(macKey)) computed = h.ComputeHash(input);
            if (!SameBytes(tag, computed)) throw new CryptographicException(Lang.T("Dosya bozuk ya da değiştirilmiş.", "The file is damaged or was modified."));

            input.Position = 32;
            var iv = new byte[16];
            input.Read(iv, 0, 16);
            using (var aes = Aes.Create())
            {
                aes.Key = encKey;
                aes.IV = iv;
                using (var cs = new CryptoStream(input, aes.CreateDecryptor(), CryptoStreamMode.Read, true))
                    cs.CopyTo(output);
            }
        }

        // ---------- Index (encrypted file names) ----------

        public static List<VaultEntry> List()
        {
            if (!File.Exists(IndexFile)) return new List<VaultEntry>();
            using (var i = File.OpenRead(IndexFile))
            using (var m = new MemoryStream())
            {
                Decrypt(i, m);
                return Encoding.UTF8.GetString(m.ToArray())
                    .Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Split(new[] { '|' }, 3))
                    .Select(p => new VaultEntry { Id = p[0], IsFolder = p[1] == "1", Name = p[2] })
                    .ToList();
            }
        }

        static void WriteIndex(List<VaultEntry> entries)
        {
            var text = string.Join("\n", entries.Select(o => o.Id + "|" + (o.IsFolder ? "1" : "0") + "|" + o.Name));
            using (var i = new MemoryStream(Encoding.UTF8.GetBytes(text)))
            using (var o = File.Create(IndexFile)) Encrypt(i, o);
        }

        static string PathOf(VaultEntry e) { return Path.Combine(Folder, e.Id + ".kasa"); }

        // ---------- Operations ----------

        /// <summary>Encrypts a file/folder into the vault, then deletes the original.</summary>
        public static void Add(string source)
        {
            source = source.TrimEnd('\\');
            bool folder = Directory.Exists(source);
            var entry = new VaultEntry { Id = Guid.NewGuid().ToString("N"), Name = Path.GetFileName(source), IsFolder = folder };

            string toRead = source, tempZip = null;
            if (folder)
            {
                tempZip = Path.Combine(Path.GetTempPath(), entry.Id + ".zip");
                ZipFile.CreateFromDirectory(source, tempZip);
                toRead = tempZip;
            }
            try
            {
                using (var i = File.OpenRead(toRead))
                using (var o = File.Create(PathOf(entry))) Encrypt(i, o);
            }
            finally { if (tempZip != null) File.Delete(tempZip); }

            var entries = List();
            entries.Add(entry);
            WriteIndex(entries);

            if (folder) Directory.Delete(source, true); else File.Delete(source);
        }

        /// <summary>Decrypts an entry into the target folder. remove = true takes it out of the vault.</summary>
        public static string Extract(VaultEntry entry, string targetFolder, bool remove)
        {
            Directory.CreateDirectory(targetFolder);
            string target = Storage.UniquePath(targetFolder, entry.Name);
            string toWrite = entry.IsFolder ? Path.Combine(Path.GetTempPath(), entry.Id + ".zip") : target;

            using (var i = File.OpenRead(PathOf(entry)))
            using (var o = File.Create(toWrite)) Decrypt(i, o);

            if (entry.IsFolder)
            {
                try { ZipFile.ExtractToDirectory(toWrite, target); }
                finally { File.Delete(toWrite); }
            }

            if (remove)
            {
                File.Delete(PathOf(entry));
                WriteIndex(List().Where(o => o.Id != entry.Id).ToList());
            }
            return target;
        }

        /// <summary>Deletes an entry permanently without decrypting it.</summary>
        public static void Delete(VaultEntry entry)
        {
            File.Delete(PathOf(entry));
            WriteIndex(List().Where(o => o.Id != entry.Id).ToList());
        }

        /// <summary>Decrypts an entry into a temporary folder and opens it (the vault keeps the encrypted copy).</summary>
        public static void Open(VaultEntry entry)
        {
            var dir = Directory.CreateDirectory(Path.Combine(TempFolder, Guid.NewGuid().ToString("N")));
            dir.Parent.Attributes |= FileAttributes.Hidden;
            string path = Extract(entry, dir.FullName, false);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
        }
    }
}
