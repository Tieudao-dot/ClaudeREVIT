using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace AIchatREVIT.Skills
{
    /// <summary>
    /// CHỖ DUY NHẤT của Skill vẽ ghi, xoá file trên đĩa (test tĩnh <c>SkillStaticRulesTests</c> chặn chỗ khác). Mỗi lần ghi
    /// kiểm đích nằm đúng thư mục được phép:
    /// <list type="bullet">
    /// <item>skill <c>You</c>, bản trước, file cài đặt: trong <c>%AppData%\AIchatREVIT\</c> (không bao giờ trong
    /// <c>skills-admin\</c> hay thư mục <c>Default</c>);</item>
    /// <item>file tạm (Word, PDF, bản sao .md): trong thư mục tạm của phiên này;</item>
    /// <item>xuất: nơi người dùng chọn trong hộp Lưu, trừ thư mục của add-in và thư mục <c>.claude</c>.</item>
    /// </list>
    /// Không chạy, không mở file nào (mở bằng ứng dụng mặc định ở <see cref="ShellFileLauncher"/>).
    /// </summary>
    public sealed class SkillFileStore
    {
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
        private readonly SkillLocations _locations;
        private readonly object _tempLock = new object();
        private string? _sessionTemp;

        public SkillFileStore(SkillLocations locations)
        {
            _locations = locations ?? throw new ArgumentNullException(nameof(locations));
        }

        public SkillLocations Locations => _locations;

        // ---------------- đọc ----------------

        /// <summary>Đọc chữ UTF-8 của một file, tối đa <paramref name="maxBytes"/> byte (quá thì báo lỗi, không đọc tiếp).</summary>
        public static string ReadText(string path, int maxBytes)
        {
            return Utf8Decode(ReadBytes(path, maxBytes));
        }

        public static byte[] ReadBytes(string path, long maxBytes)
        {
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (stream.Length > maxBytes)
                    {
                        throw new SkillException(maxBytes == SkillLimits.MaxDocxBytes ? SkillErrors.DocxTooLarge
                            : maxBytes == SkillLimits.MaxArchiveBytes ? SkillErrors.ArchiveTooLarge : SkillErrors.FileTooLarge);
                    }

                    var buffer = new byte[stream.Length];
                    int offset = 0;
                    while (offset < buffer.Length)
                    {
                        int read = stream.Read(buffer, offset, buffer.Length - offset);
                        if (read <= 0)
                        {
                            break;
                        }

                        offset += read;
                    }

                    return offset == buffer.Length ? buffer : buffer.Take(offset).ToArray();
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException || ex is ArgumentException)
            {
                throw new SkillException(SkillErrors.ReadFailed(ex.Message), ex);
            }
        }

        /// <summary>
        /// Chữ của một file: UTF-8 (có hay không có BOM), hoặc UTF-16 khi có BOM (Notepad cũ lưu "Unicode" kiểu này). Byte không
        /// hợp lệ trong UTF-8 (file lưu ANSI / Windows-1258…) thì báo lỗi thay vì thay bằng ký tự lạ làm hỏng dấu tiếng Việt.
        /// </summary>
        internal static string Utf8Decode(byte[] bytes)
        {
            try
            {
                if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
                {
                    return new UnicodeEncoding(false, false, true).GetString(bytes, 2, bytes.Length - 2);
                }

                if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
                {
                    return new UnicodeEncoding(true, false, true).GetString(bytes, 2, bytes.Length - 2);
                }

                int start = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
                return StrictUtf8.GetString(bytes, start, bytes.Length - start);
            }
            catch (DecoderFallbackException ex)
            {
                throw new SkillException(SkillErrors.NotUtf8, ex);
            }
        }

        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

        /// <summary>
        /// Đường dẫn thật của một file sau khi Windows đi hết lối tắt (symlink, junction): hỏi bằng
        /// <c>GetFinalPathNameByHandle</c> trên chính file đã mở. Để biết file người dùng chọn có thật ra nằm trong thư mục
        /// <c>.claude</c> của Claude Code không. Không phải Windows, hay không hỏi được, thì trả null (người gọi vẫn kiểm đường
        /// dẫn chữ như cũ). Chỉ mở để đọc thuộc tính, không đọc nội dung.
        /// </summary>
        internal static string? FinalPathOf(string path)
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                return null;
            }

            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    var buffer = new StringBuilder(1024);
                    int length = NativeMethods.GetFinalPathNameByHandle(stream.SafeFileHandle, buffer, buffer.Capacity, 0);
                    if (length <= 0 || length >= buffer.Capacity)
                    {
                        return null;
                    }

                    string result = buffer.ToString(0, length);
                    if (result.StartsWith(@"\\?\UNC\", StringComparison.Ordinal))
                    {
                        return @"\\" + result.Substring(8);
                    }

                    return result.StartsWith(@"\\?\", StringComparison.Ordinal) ? result.Substring(4) : result;
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException
                || ex is DllNotFoundException || ex is EntryPointNotFoundException)
            {
                return null;
            }
        }

        private static class NativeMethods
        {
            [DllImport("kernel32.dll", EntryPoint = "GetFinalPathNameByHandleW", CharSet = CharSet.Unicode, SetLastError = true)]
            [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            public static extern int GetFinalPathNameByHandle(Microsoft.Win32.SafeHandles.SafeFileHandle file, StringBuilder path, int length, int flags);
        }

        // ---------------- skill You ----------------

        public void WriteUserSkill(string name, string markdown)
        {
            string path = _locations.UserSkillFile(name);
            Guard(path, _locations.UserDirectory);
            WriteAtomic(path, Utf8.GetBytes(markdown));
        }

        /// <summary>Xoá SKILL.md của skill You; thư mục của nó bị xoá nếu không còn gì (file khác người dùng tự để thì giữ).</summary>
        public void DeleteUserSkill(string name)
        {
            string path = _locations.UserSkillFile(name);
            Guard(path, _locations.UserDirectory);
            Wrap(() =>
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }

                string folder = Path.GetDirectoryName(path)!;
                if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
                {
                    Directory.Delete(folder);
                }
            });
        }

        public void WriteBackup(string name, string markdown)
        {
            string path = _locations.BackupFile(name);
            Guard(path, _locations.BackupDirectory);
            WriteAtomic(path, Utf8.GetBytes(markdown));
        }

        public void DeleteBackup(string name)
        {
            string path = _locations.BackupFile(name);
            Guard(path, _locations.BackupDirectory);
            Wrap(() =>
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }

                string folder = Path.GetDirectoryName(path)!;
                if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
                {
                    Directory.Delete(folder);
                }
            });
        }

        public void WriteSettings(string json)
        {
            Guard(_locations.SettingsFile, _locations.DataDirectory);
            WriteAtomic(_locations.SettingsFile, Utf8.GetBytes(json));
        }

        // ---------------- file tạm ----------------

        /// <summary>Thư mục tạm của phiên này: <c>skill-temp\&lt;pid&gt;-&lt;ngẫu nhiên&gt;\</c>.</summary>
        public string SessionTempDirectory
        {
            get
            {
                lock (_tempLock)
                {
                    if (_sessionTemp == null)
                    {
                        string folder = Path.Combine(_locations.TempRoot,
                            Process.GetCurrentProcess().Id.ToString(CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N").Substring(0, 8));
                        Wrap(() => Directory.CreateDirectory(folder));
                        _sessionTemp = folder;
                    }

                    return _sessionTemp;
                }
            }
        }

        /// <summary>Tạo một thư mục con mới trong thư mục tạm của phiên (mỗi lần mở bằng Word / Markdown một thư mục).</summary>
        public string NewTempFolder(string hint)
        {
            string safe = SkillNames.Suggest(hint);
            string folder = Path.Combine(SessionTempDirectory, safe + "-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Guard(folder, _locations.TempRoot);
            Wrap(() => Directory.CreateDirectory(folder));
            return folder;
        }

        /// <summary>Ghi file trong thư mục tạm của phiên. Tên file do add-in đặt (tên skill + đuôi), không lấy từ ngoài.</summary>
        public string WriteTemp(string folder, string fileName, byte[] content)
        {
            string path = Path.Combine(folder, fileName);
            Guard(path, SessionTempDirectory);
            if (Path.GetFileName(path) != fileName)
            {
                throw new SkillException(SkillErrors.WriteFailed("tên file tạm không hợp lệ."));
            }

            WriteAtomic(path, content);
            return path;
        }

        /// <summary>
        /// Xoá một thư mục tạm do <see cref="NewTempFolder"/> tạo (PDF bị huỷ, quá hạn hay đã chép xong). Chỉ nhận thư mục nằm trong
        /// thư mục tạm của phiên này; file còn đang mở thì để lại, Revit đóng hay lần khởi động sau dọn.
        /// </summary>
        public void DiscardTempFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder))
            {
                return;
            }

            string session = SessionTempDirectory;
            try
            {
                Guard(folder, session);
            }
            catch (SkillException)
            {
                return; // ngoài thư mục tạm của phiên, hay đi qua lối tắt: không xoá gì
            }

            if (string.Equals(Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                    Path.GetFullPath(session).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
            {
                return; // cả thư mục tạm của phiên chỉ xoá khi Revit đóng
            }

            TryDeleteTree(folder);
        }

        /// <summary>Revit đóng: xoá thư mục tạm của phiên này (file đang mở trong Word thì để lại, lần sau dọn).</summary>
        public void CleanSessionTemp()
        {
            string? folder;
            lock (_tempLock)
            {
                folder = _sessionTemp;
                _sessionTemp = null;
            }

            if (folder != null)
            {
                TryDeleteTree(folder);
            }
        }

        /// <summary>Dọn thư mục tạm của các phiên Revit cũ (đã quá <see cref="SkillLimits.StaleTempAge"/> và tiến trình đã tắt).</summary>
        public void CleanStaleTemp(DateTime nowUtc)
        {
            if (!Directory.Exists(_locations.TempRoot))
            {
                return;
            }

            foreach (string folder in SafeEnumerateDirectories(_locations.TempRoot))
            {
                if (_sessionTemp != null && string.Equals(folder, _sessionTemp, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string name = Path.GetFileName(folder);
                int dash = name.IndexOf('-');
                bool running = dash > 0 && int.TryParse(name.Substring(0, dash), NumberStyles.Integer, CultureInfo.InvariantCulture, out int pid) && IsRunning(pid);
                DateTime written;
                try
                {
                    written = Directory.GetLastWriteTimeUtc(folder);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    continue;
                }

                if (!running && nowUtc - written > SkillLimits.StaleTempAge)
                {
                    TryDeleteTree(folder);
                }
            }
        }

        // ---------------- xuất ----------------

        /// <summary>Ghi file xuất ra nơi người dùng chọn. Không cho ghi vào thư mục của add-in hay của Claude Code.</summary>
        public void WriteExport(string path, byte[] content)
        {
            GuardExport(path);
            WriteAtomic(path, content);
        }

        /// <summary>Xuất dạng thư mục: <c>&lt;nơi chọn&gt;\&lt;tên&gt;\SKILL.md</c>.</summary>
        public string WriteExportFolder(string folder, string markdown)
        {
            string path = Path.Combine(folder, SkillLocations.SkillFileName);
            GuardExport(path);
            WriteAtomic(path, Utf8.GetBytes(markdown));
            return path;
        }

        private void GuardExport(string path)
        {
            string full = Path.GetFullPath(path);
            bool forbidden = SkillLocations.IsInside(_locations.DataDirectory, full)
                || (_locations.DefaultDirectory != null && SkillLocations.IsInside(_locations.DefaultDirectory, full))
                || SkillLocations.IsInside(_locations.TempRoot, full)
                || SkillLocations.IsClaudeCodeDirectory(full);
            if (forbidden)
            {
                throw new SkillException(SkillErrors.WriteFailed("không xuất vào thư mục riêng của add-in hay của Claude Code; hãy chọn thư mục khác (vd Tài liệu)."));
            }
        }

        // ---------------- skill Admin (phần D, chỉ AdminSkillFolder gọi) ----------------

        /// <summary>Ghi <c>SKILL.md</c> của một skill Admin (thay nguyên file). Đích phải nằm trong <paramref name="adminDirectory"/>, không qua lối tắt.</summary>
        internal static void WriteAdminSkillFile(string adminDirectory, string path, byte[] content)
        {
            string full = Path.GetFullPath(path);
            if (!SkillLocations.IsInside(adminDirectory, full) || !string.Equals(Path.GetFileName(full), SkillLocations.SkillFileName, StringComparison.Ordinal)
                || SkillLocations.IsClaudeCodeDirectory(full) || PassesThroughLink(adminDirectory, full))
            {
                throw new SkillException(SkillErrors.WriteFailed("đích ghi nằm ngoài thư mục được phép."));
            }

            WriteAtomic(full, content);
        }

        /// <summary>
        /// Xoá <c>SKILL.md</c> (và file tạm của add-in) của một thư mục skill Admin, rồi xoá thư mục nếu đã trống. File khác thì để yên.
        /// Trả true nếu đã xoá <c>SKILL.md</c>.
        /// </summary>
        internal static bool DeleteAdminSkillFolder(string adminDirectory, string folder)
        {
            string full = Path.GetFullPath(folder);
            if (!SkillLocations.IsInside(adminDirectory, full) || PassesThroughLink(adminDirectory, full))
            {
                return false;
            }

            bool had = false;
            Wrap(() =>
            {
                string path = Path.Combine(full, SkillLocations.SkillFileName);
                had = File.Exists(path);
                if (had)
                {
                    File.Delete(path);
                }

                foreach (string temporary in Directory.GetFiles(full, SkillLocations.SkillFileName + ".*.tmp"))
                {
                    File.Delete(temporary);
                }

                if (!Directory.EnumerateFileSystemEntries(full).Any())
                {
                    Directory.Delete(full);
                }
            });
            return had;
        }

        // ---------------- nội bộ ----------------

        private void Guard(string path, string root)
        {
            string full = Path.GetFullPath(path);
            bool ok = SkillLocations.IsInside(root, full)
                && !SkillLocations.IsInside(_locations.AdminDirectory, full)
                && (_locations.DefaultDirectory == null || !SkillLocations.IsInside(_locations.DefaultDirectory, full))
                && !SkillLocations.IsClaudeCodeDirectory(full);
            if (!ok)
            {
                throw new SkillException(SkillErrors.WriteFailed("đích ghi nằm ngoài thư mục được phép."));
            }

            if (PassesThroughLink(root, full))
            {
                throw new SkillException(SkillErrors.WriteFailed(SkillErrors.LinkedPath));
            }
        }

        /// <summary>
        /// Từ thư mục <paramref name="root"/> (kể cả nó) xuống tới <paramref name="full"/>, có chặng nào là lối tắt (symlink,
        /// junction: thuộc tính ReparsePoint) không. Thư mục của add-in do add-in tự tạo nên không bao giờ là lối tắt; gặp lối
        /// tắt (vd ai đó trỏ <c>skills\x</c> sang thư mục <c>Default</c> hay <c>.claude</c>) thì không ghi, không đọc qua nó.
        /// Kiểm đường dẫn chữ không đủ vì đích thật của lối tắt nằm chỗ khác.
        /// </summary>
        internal static bool PassesThroughLink(string root, string full)
        {
            try
            {
                string fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string current = Path.GetFullPath(full);
                while (current.Length >= fullRoot.Length)
                {
                    if ((File.Exists(current) || Directory.Exists(current)) && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                    {
                        return true;
                    }

                    if (string.Equals(current.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), fullRoot, StringComparison.OrdinalIgnoreCase))
                    {
                        break;
                    }

                    string? parent = Path.GetDirectoryName(current);
                    if (parent == null || parent.Length >= current.Length)
                    {
                        break;
                    }

                    current = parent;
                }

                return false;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException)
            {
                return true;
            }
        }

        private static void WriteAtomic(string path, byte[] content)
        {
            Wrap(() =>
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                string temporary = path + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp";
                File.WriteAllBytes(temporary, content);
                try
                {
                    if (File.Exists(path))
                    {
                        File.Replace(temporary, path, null);
                    }
                    else
                    {
                        File.Move(temporary, path);
                    }
                }
                finally
                {
                    if (File.Exists(temporary))
                    {
                        File.Delete(temporary);
                    }
                }
            });
        }

        private static void Wrap(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException)
            {
                throw new SkillException(SkillErrors.WriteFailed(ex.Message), ex);
            }
        }

        private static void TryDeleteTree(string folder)
        {
            try
            {
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, true);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // File còn đang mở (vd Word): để lại, lần khởi động sau dọn.
            }
        }

        private static string[] SafeEnumerateDirectories(string folder)
        {
            try
            {
                return Directory.GetDirectories(folder);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return Array.Empty<string>();
            }
        }

        private static bool IsRunning(int pid)
        {
            try
            {
                using (Process process = Process.GetProcessById(pid))
                {
                    return !process.HasExited;
                }
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception || ex is NotSupportedException)
            {
                return false;
            }
        }
    }
}
