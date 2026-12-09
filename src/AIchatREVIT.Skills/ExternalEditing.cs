using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using AIchatREVIT.Skills.Docx;

namespace AIchatREVIT.Skills
{
    /// <summary>Mở file bằng ứng dụng mặc định của máy.</summary>
    public interface ISkillFileOpener
    {
        /// <summary>Máy có ứng dụng mở loại file này không (vd ".docx"); không có thì <paramref name="reason"/> giải thích.</summary>
        bool CanOpen(string extension, out string reason);

        /// <summary>Mở file. Chỉ nhận file do add-in vừa tạo trong thư mục tạm của phiên.</summary>
        void Open(string path);
    }

    /// <summary>Hỏi Windows: đuôi file này có ứng dụng mặc định không (bản Windows ở AIchatREVIT.Chat).</summary>
    public interface IDefaultAppProbe
    {
        bool HasDefaultApp(string extension);
    }

    /// <summary>
    /// CHỖ DUY NHẤT gọi <c>Process.Start</c> trong phần Skill vẽ và khung chat (test tĩnh chặn chỗ khác): mở bằng ứng dụng mặc
    /// định (<c>UseShellExecute = true</c>, ghi rõ vì giá trị mặc định khác nhau giữa .NET Framework và .NET 8 / 10). Chỉ mở
    /// file .md, .docx, .pdf nằm trong thư mục tạm của phiên này (file add-in vừa tạo); không bao giờ mở đường dẫn hay tên do
    /// Claude hoặc nội dung skill đưa tới.
    /// </summary>
    public sealed class ShellFileLauncher : ISkillFileOpener
    {
        private static readonly string[] AllowedExtensions = { ".md", ".docx", ".pdf" };
        private readonly SkillFileStore _store;
        private readonly IDefaultAppProbe? _probe;

        public ShellFileLauncher(SkillFileStore store, IDefaultAppProbe? probe)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _probe = probe;
        }

        public bool CanOpen(string extension, out string reason)
        {
            reason = string.Empty;
            if (_probe == null || extension == ".md" || _probe.HasDefaultApp(extension))
            {
                // .md chưa gắn ứng dụng nào (thường gặp trên Windows) thì mở bằng Notepad.
                return true;
            }

            reason = extension == ".docx"
                ? "Máy này chưa có ứng dụng mở file Word (.docx), vd Microsoft Word hay LibreOffice. Cài một ứng dụng như vậy rồi thử lại."
                : "Máy này chưa có ứng dụng mở file " + extension + ".";
            return false;
        }

        public void Open(string path)
        {
            if (!IsAllowed(path))
            {
                throw new SkillException("Add-in chỉ mở file do chính nó vừa tạo trong thư mục tạm.");
            }

            try
            {
                string full = Path.GetFullPath(path);
                string? notepad = _probe != null && string.Equals(Path.GetExtension(full), ".md", StringComparison.OrdinalIgnoreCase) && !_probe.HasDefaultApp(".md")
                    ? NotepadPath()
                    : null;

                // Notepad gọi bằng đường dẫn đầy đủ trong thư mục hệ thống, không qua shell: gọi trơn "notepad.exe" thì Windows
                // tìm cả thư mục hiện hành của Revit (vd thư mục dự án), nơi có thể có một notepad.exe lạ. Tên file do add-in
                // đặt (chữ thường, số, gạch nối) nằm trong ngoặc kép nên không chèn được tham số.
                ProcessStartInfo start = notepad != null
                    ? new ProcessStartInfo(notepad, "\"" + full + "\"") { UseShellExecute = false }
                    : new ProcessStartInfo(full) { UseShellExecute = true };
                using (Process.Start(start))
                {
                }
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException || ex is PlatformNotSupportedException || ex is IOException)
            {
                throw new SkillException("Không mở được file: " + ex.Message, ex);
            }
        }

        /// <summary>File được phép mở: đúng đuôi, có thật, nằm trong thư mục tạm của phiên, không phải lối tắt.</summary>
        public bool IsAllowed(string? path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }

            try
            {
                string full = Path.GetFullPath(path);
                return AllowedExtensions.Contains(Path.GetExtension(full))
                    && SkillNames.Check(Path.GetFileNameWithoutExtension(full)) == null
                    && SkillLocations.IsInside(_store.SessionTempDirectory, full)
                    && File.Exists(full)
                    && !SkillFileStore.PassesThroughLink(_store.SessionTempDirectory, full);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is IOException || ex is UnauthorizedAccessException || ex is SkillException)
            {
                return false;
            }
        }

        /// <summary>Notepad trong thư mục hệ thống của Windows (đường dẫn đầy đủ); null nếu không có (vd máy không phải Windows).</summary>
        internal static string? NotepadPath()
        {
            try
            {
                string system = Environment.GetFolderPath(Environment.SpecialFolder.System);
                if (string.IsNullOrEmpty(system) || !Path.IsPathRooted(system))
                {
                    return null;
                }

                string notepad = Path.Combine(system, "notepad.exe");
                return File.Exists(notepad) ? notepad : null;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is PlatformNotSupportedException || ex is IOException)
            {
                return null;
            }
        }
    }

    /// <summary>Bản sửa đọc được từ file ngoài (Word / Markdown), chờ người dùng xem lại rồi mới ghi.</summary>
    public sealed class ExternalEditEventArgs : EventArgs
    {
        public ExternalEditEventArgs(ExternalEditSession session, ImportPreview preview)
        {
            Session = session;
            Preview = preview;
        }

        public ExternalEditSession Session { get; }

        public ImportPreview Preview { get; }
    }

    /// <summary>
    /// Một lần "Mở bằng" Markdown hoặc Word: add-in ghi bản sao (.md) hay bản chuyển đổi (.docx) của skill vào một thư mục tạm
    /// riêng, mở bằng ứng dụng mặc định, rồi theo dõi cả thư mục (Created, Changed, Renamed: Word ghi file tạm rồi đổi tên).
    /// Yên <see cref="SkillLimits.WordSaveQuietTime"/> sau lần ghi cuối thì mở chỉ đọc, so mã băm; khác bản trước thì chuyển
    /// về Markdown và báo <see cref="Saved"/> để khung chat cho người dùng xem lại. Add-in KHÔNG tự ghi vào skill. Không bao
    /// giờ mở file gốc của skill (kể cả skill You), nên file gốc chỉ đổi qua bước xem lại.
    /// </summary>
    public sealed class ExternalEditSession : IDisposable
    {
        private readonly object _lock = new object();
        private readonly SkillFileStore _store;
        private readonly ISkillFileOpener _opener;
        private readonly TimeSpan _quiet;
        private FileSystemWatcher? _watcher;
        private Timer? _timer;
        private string _lastHash = string.Empty;
        private bool _disposed;

        public ExternalEditSession(SkillFileStore store, ISkillFileOpener opener, SkillEntry entry, SkillOpenWith kind, TimeSpan quiet)
        {
            if (kind == SkillOpenWith.Pdf)
            {
                throw new ArgumentException("PDF chỉ để xem, không sửa.", nameof(kind));
            }

            _store = store ?? throw new ArgumentNullException(nameof(store));
            _opener = opener ?? throw new ArgumentNullException(nameof(opener));
            Entry = entry ?? throw new ArgumentNullException(nameof(entry));
            Kind = kind;
            _quiet = quiet;
            string folder = store.NewTempFolder(entry.Name);
            string extension = kind == SkillOpenWith.Word ? ".docx" : ".md";
            byte[] content = kind == SkillOpenWith.Word
                ? DocxWriter.Write(entry.Document.ToMarkdown())
                : new UTF8Encoding(false).GetBytes(entry.Document.ToMarkdown());
            FilePath = store.WriteTemp(folder, entry.Name + extension, content);
            _lastHash = ContentHash.Of(content);
        }

        /// <summary>Skill gốc lúc mở (để biết ghi vào đâu: You thì ghi đè có bản trước, Default / Admin thì thành You mới).</summary>
        public SkillEntry Entry { get; }

        public SkillOpenWith Kind { get; }

        public string FilePath { get; }

        /// <summary>Người dùng vừa lưu trong ứng dụng ngoài và nội dung khác trước. Gọi trên luồng nền.</summary>
        public event EventHandler<ExternalEditEventArgs>? Saved;

        /// <summary>Bắt đầu theo dõi rồi mở file bằng ứng dụng mặc định.</summary>
        public void Start()
        {
            lock (_lock)
            {
                string folder = Path.GetDirectoryName(FilePath)!;
                _timer = new Timer(_ => OnQuiet(), null, Timeout.Infinite, Timeout.Infinite);
                _watcher = new FileSystemWatcher(folder)
                {
                    IncludeSubdirectories = false,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime,
                };
                _watcher.Created += OnFileEvent;
                _watcher.Changed += OnFileEvent;
                _watcher.Renamed += OnFileEvent;
                _watcher.EnableRaisingEvents = true;
            }

            _opener.Open(FilePath);
        }

        /// <summary>
        /// Đọc file ngay (nút "Lấy lại từ Word" khi add-in không bắt được lần lưu). Trả null nếu nội dung chưa đổi so với lần
        /// đọc trước. File hỏng / đang bị khoá thì ném <see cref="SkillException"/>.
        /// </summary>
        public ImportPreview? ReadNow(bool evenIfUnchanged = false)
        {
            // File trong thư mục tạm bị thay bằng lối tắt (trỏ sang file khác trên máy): không đọc qua nó.
            if (SkillFileStore.PassesThroughLink(Path.GetDirectoryName(FilePath)!, FilePath))
            {
                throw new SkillException(SkillErrors.ReadFailed(SkillErrors.LinkedPath));
            }

            byte[] bytes = SkillFileStore.ReadBytes(FilePath, Kind == SkillOpenWith.Word ? SkillLimits.MaxDocxBytes : SkillLimits.MaxMarkdownFileBytes);
            string hash = ContentHash.Of(bytes);
            lock (_lock)
            {
                if (!evenIfUnchanged && hash == _lastHash)
                {
                    return null;
                }

                _lastHash = hash;
            }

            var warnings = new System.Collections.Generic.List<string>();
            string markdown;
            if (Kind == SkillOpenWith.Word)
            {
                DocxReadResult read = DocxReader.Read(bytes);
                warnings.AddRange(read.Warnings);
                markdown = read.Markdown;
            }
            else
            {
                markdown = SkillFileStore.Utf8Decode(bytes);
            }

            // Tên giữ theo skill gốc nếu file không còn phần đầu; người dùng thấy và sửa được ở bước xem lại.
            return SkillImporter.FromMarkdown(markdown, Entry.Name, warnings, _ => false);
        }

        public void Dispose()
        {
            lock (_lock)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                if (_watcher != null)
                {
                    _watcher.EnableRaisingEvents = false;
                    _watcher.Created -= OnFileEvent;
                    _watcher.Changed -= OnFileEvent;
                    _watcher.Renamed -= OnFileEvent;
                    _watcher.Dispose();
                    _watcher = null;
                }

                _timer?.Dispose();
                _timer = null;
            }
        }

        private void OnFileEvent(object sender, FileSystemEventArgs e)
        {
            string target = Path.GetFileName(FilePath);
            bool ours = string.Equals(e.Name, target, StringComparison.OrdinalIgnoreCase)
                || (e is RenamedEventArgs renamed && string.Equals(renamed.Name, target, StringComparison.OrdinalIgnoreCase));
            if (!ours)
            {
                return;
            }

            lock (_lock)
            {
                // Mỗi lần ghi đặt lại đồng hồ: chỉ đọc khi file đã yên.
                _timer?.Change(_quiet, Timeout.InfiniteTimeSpan);
            }
        }

        private void OnQuiet()
        {
            if (_disposed)
            {
                return;
            }

            ImportPreview? preview;
            try
            {
                preview = ReadNow();
            }
            catch (SkillException)
            {
                // Word còn đang giữ file, hay file dở dang: thử lại sau một khoảng yên nữa.
                lock (_lock)
                {
                    _timer?.Change(_quiet, Timeout.InfiniteTimeSpan);
                }

                return;
            }

            if (preview != null)
            {
                try
                {
                    Saved?.Invoke(this, new ExternalEditEventArgs(this, preview));
                }
                catch (Exception)
                {
                    // Lỗi ở khung chat không được làm sập luồng nền.
                }
            }
        }
    }
}
