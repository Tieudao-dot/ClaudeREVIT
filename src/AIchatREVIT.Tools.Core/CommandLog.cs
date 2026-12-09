using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Kết quả một lệnh, như nhật ký ghi.</summary>
    public enum CommandOutcome
    {
        /// <summary>Lệnh chạy xong, Claude nhận kết quả.</summary>
        Success,

        /// <summary>Lệnh lỗi (tham số sai, Revit từ chối…); lệnh ghi thì đã rollback, mô hình không đổi.</summary>
        Error,

        /// <summary>Người dùng bấm Không ở hộp xác nhận; mô hình không đổi.</summary>
        DeclinedByUser,

        /// <summary>Luật an toàn từ chối ghi (tài liệu chỉ đọc, family editor, phần tử người khác giữ…); mô hình không đổi.</summary>
        Refused,

        /// <summary>Revit không nhận lệnh trong thời gian chờ ("Revit đang bận"); lệnh bị huỷ hẳn, mô hình không đổi.</summary>
        Busy,

        /// <summary>Claude Code huỷ trước khi Revit bắt đầu lệnh; mô hình không đổi.</summary>
        Cancelled,

        /// <summary>Bên chờ thôi chờ khi Revit có thể vẫn đang chạy lệnh (quá giờ, huỷ giữa chừng): chưa rõ kết quả.</summary>
        Unknown,

        /// <summary>Dòng ghi thêm: lệnh đã "chưa rõ kết quả" nay chạy xong trong Revit thành công.</summary>
        FinishedLateSuccess,

        /// <summary>Dòng ghi thêm: lệnh đã "chưa rõ kết quả" nay kết thúc trong Revit với lỗi (mô hình không đổi).</summary>
        FinishedLateError,
    }

    /// <summary>Một dòng nhật ký lệnh. Không có nội dung chat, thông tin đăng nhập hay mã Bearer.</summary>
    public sealed class CommandLogEntry
    {
        public CommandLogEntry(DateTimeOffset time, string tool, string arguments, CommandOutcome outcome, int? elementCount, string? message, TimeSpan duration)
        {
            Time = time;
            Tool = tool ?? string.Empty;
            Arguments = arguments ?? string.Empty;
            Outcome = outcome;
            ElementCount = elementCount;
            Message = message;
            Duration = duration;
        }

        public DateTimeOffset Time { get; }

        public string Tool { get; }

        /// <summary>Tham số lệnh (JSON gọn) như Claude gửi; bộ ghi file che chữ nhạy cảm và cắt bớt.</summary>
        public string Arguments { get; }

        public CommandOutcome Outcome { get; }

        /// <summary>Số phần tử lệnh ghi định thay đổi (theo <see cref="WriteIntent.ElementCount"/>); null với lệnh đọc.</summary>
        public int? ElementCount { get; }

        /// <summary>Câu lỗi gửi Claude (nếu có).</summary>
        public string? Message { get; }

        /// <summary>Thời gian từ lúc nhận lệnh tới lúc trả lời.</summary>
        public TimeSpan Duration { get; }
    }

    /// <summary>Nơi nhận dòng nhật ký. Không được ném lỗi ra ngoài, không được chặn lâu.</summary>
    public interface ICommandLog
    {
        void Record(CommandLogEntry entry);
    }

    /// <summary>Gom nhiều nơi nhận (file nhật ký + thông báo trong khung chat); một nơi lỗi không làm hỏng nơi khác.</summary>
    public sealed class CommandLogFanOut : ICommandLog
    {
        private readonly IReadOnlyList<ICommandLog> _targets;

        public CommandLogFanOut(params ICommandLog[] targets)
        {
            _targets = (targets ?? new ICommandLog[0]).Where(t => t != null).ToList();
        }

        public void Record(CommandLogEntry entry)
        {
            foreach (ICommandLog target in _targets)
            {
                try
                {
                    target.Record(entry);
                }
                catch (Exception)
                {
                    // Nhật ký không bao giờ làm hỏng lệnh.
                }
            }
        }
    }

    /// <summary>Phát sự kiện cho mỗi dòng nhật ký (add-in dùng để báo "Revit đang bận" trong khung chat).</summary>
    public sealed class CommandEvents : ICommandLog
    {
        public event Action<CommandLogEntry>? Recorded;

        public void Record(CommandLogEntry entry)
        {
            Action<CommandLogEntry>? handlers = Recorded;
            if (handlers == null)
            {
                return;
            }

            foreach (Action<CommandLogEntry> handler in handlers.GetInvocationList().Cast<Action<CommandLogEntry>>())
            {
                try
                {
                    handler(entry);
                }
                catch (Exception)
                {
                    // Bên nghe lỗi không làm hỏng lệnh.
                }
            }
        }
    }

    /// <summary>
    /// Nhật ký lệnh ra file, trong <c>%LocalAppData%\AIchatREVIT\logs\</c> trên máy thật: mỗi lệnh một dòng chữ (đọc được
    /// bằng Notepad). File đang ghi là <see cref="CurrentFileName"/>; quá <see cref="SafetyLimits.LogMaxFileBytes"/> thì đổi
    /// tên thành <c>commands-&lt;thời điểm&gt;.log</c> và mở file mới; chỉ giữ <see cref="SafetyLimits.LogMaxFiles"/> file mới
    /// nhất. Tham số và câu lỗi đi qua bộ che chữ nhạy cảm rồi mới cắt ngắn.
    /// <para>
    /// Ghi lỗi (đĩa đầy, file bị khoá, không có quyền) thì bỏ qua dòng đó, nhớ lỗi ở <see cref="LastError"/>; không bao giờ
    /// ném ra ngoài, không thử lại, không chờ: lệnh và Revit không bị ảnh hưởng. Hai Revit cùng ghi một thư mục được (mở file
    /// cho phép chia sẻ, mỗi dòng ghi một lần).
    /// </para>
    /// </summary>
    public sealed class CommandLogFile : ICommandLog
    {
        public const string CurrentFileName = "commands.log";
        public const string FilePrefix = "commands";
        public const string FileExtension = ".log";

        /// <summary>Dòng đầu mỗi file: giải thích các cột cho người đọc.</summary>
        public const string Header =
            "# Nhật ký lệnh AIchatREVIT. Cột: thời điểm | tiến trình Revit | lệnh | kết quả | số phần tử | thời gian chạy | tham số | chi tiết. "
            + "Không ghi nội dung chat, tài khoản hay mã đăng nhập.";

        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
        private readonly object _gate = new object();
        private readonly Func<string, string> _redact;
        private readonly long _maxFileBytes;
        private readonly int _maxFiles;

        /// <param name="directory">Thư mục nhật ký (tạo nếu chưa có).</param>
        /// <param name="redact">Bộ che chữ nhạy cảm (add-in dùng <c>SensitiveText.Redact</c>). Bắt buộc.</param>
        public CommandLogFile(string directory, Func<string, string> redact, long maxFileBytes = SafetyLimits.LogMaxFileBytes, int maxFiles = SafetyLimits.LogMaxFiles)
        {
            if (string.IsNullOrEmpty(directory))
            {
                throw new ArgumentException("Cần thư mục nhật ký.", nameof(directory));
            }

            if (maxFileBytes < 1024 || maxFiles < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(maxFileBytes));
            }

            Directory = directory;
            _redact = redact ?? throw new ArgumentNullException(nameof(redact));
            _maxFileBytes = maxFileBytes;
            _maxFiles = maxFiles;
        }

        public string Directory { get; }

        public string CurrentPath => Path.Combine(Directory, CurrentFileName);

        /// <summary>Lỗi ghi gần nhất (để chẩn đoán / test), hoặc null.</summary>
        public Exception? LastError { get; private set; }

        public void Record(CommandLogEntry entry)
        {
            if (entry == null)
            {
                return;
            }

            try
            {
                string line = Format(entry, _redact);
                lock (_gate)
                {
                    System.IO.Directory.CreateDirectory(Directory);
                    byte[] bytes = Utf8.GetBytes(line + "\r\n");
                    RotateIfNeeded(bytes.Length);
                    bool fresh = !File.Exists(CurrentPath);
                    using (var stream = new FileStream(CurrentPath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
                    {
                        if (fresh || stream.Length == 0)
                        {
                            byte[] header = Utf8.GetBytes(Header + "\r\n");
                            stream.Write(header, 0, header.Length);
                        }

                        stream.Write(bytes, 0, bytes.Length);
                    }
                }
            }
            catch (Exception ex)
            {
                // Đĩa đầy, file bị khoá, thư mục không ghi được…: bỏ dòng này, không làm hỏng lệnh.
                LastError = ex;
            }
        }

        /// <summary>Một dòng nhật ký (không có xuống dòng). Che chữ nhạy cảm TRƯỚC khi cắt, để không lộ nửa mã bị cắt dở.</summary>
        public static string Format(CommandLogEntry entry, Func<string, string> redact)
        {
            if (entry == null)
            {
                throw new ArgumentNullException(nameof(entry));
            }

            if (redact == null)
            {
                throw new ArgumentNullException(nameof(redact));
            }

            var parts = new List<string>
            {
                entry.Time.ToString("yyyy-MM-dd HH:mm:ss.fff zzz", CultureInfo.InvariantCulture),
                "pid " + CurrentProcessId.Value.ToString(CultureInfo.InvariantCulture),
                OneLine(entry.Tool, 100),
                SafetyTexts.OutcomeLabel(entry.Outcome),
                entry.ElementCount.HasValue ? entry.ElementCount.Value.ToString(CultureInfo.InvariantCulture) + " phần tử" : "-",
                ((long)entry.Duration.TotalMilliseconds).ToString(CultureInfo.InvariantCulture) + " ms",
                "tham số: " + Clean(entry.Arguments, redact, SafetyLimits.LogMaxArgumentChars),
                string.IsNullOrEmpty(entry.Message) ? "-" : Clean(entry.Message!, redact, SafetyLimits.LogMaxMessageChars),
            };
            return string.Join(" | ", parts);
        }

        private static string Clean(string text, Func<string, string> redact, int max)
        {
            string redacted = redact(text ?? string.Empty) ?? string.Empty;
            return OneLine(redacted, max);
        }

        private static string OneLine(string text, int max)
        {
            var builder = new StringBuilder(text.Length);
            foreach (char c in text)
            {
                builder.Append(char.IsControl(c) ? ' ' : c);
            }

            string flat = builder.ToString().Replace(" | ", " / ");
            return flat.Length <= max ? flat : flat.Substring(0, max) + "… [cắt, dài " + flat.Length.ToString(CultureInfo.InvariantCulture) + " ký tự]";
        }

        private void RotateIfNeeded(int incoming)
        {
            var current = new FileInfo(CurrentPath);
            if (!current.Exists || current.Length + incoming <= _maxFileBytes)
            {
                return;
            }

            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            string target = Path.Combine(Directory, FilePrefix + "-" + stamp + FileExtension);
            for (int i = 2; File.Exists(target); i++)
            {
                target = Path.Combine(Directory, FilePrefix + "-" + stamp + "-" + i.ToString(CultureInfo.InvariantCulture) + FileExtension);
            }

            try
            {
                File.Move(CurrentPath, target);
            }
            catch (IOException)
            {
                // Revit khác vừa đổi tên trước: ghi tiếp vào file mới của nó.
            }

            DeleteOldFiles();
        }

        private void DeleteOldFiles()
        {
            List<FileInfo> old = new DirectoryInfo(Directory).GetFiles(FilePrefix + "-*" + FileExtension)
                .OrderByDescending(f => f.Name, StringComparer.Ordinal)
                .ToList();

            // Giữ _maxFiles file kể cả file đang ghi.
            foreach (FileInfo file in old.Skip(Math.Max(0, _maxFiles - 1)))
            {
                try
                {
                    file.Delete();
                }
                catch (IOException)
                {
                    // Đang mở ở chỗ khác: để lần sau.
                }
                catch (UnauthorizedAccessException)
                {
                    // Không có quyền: bỏ qua.
                }
            }
        }

        private static readonly Lazy<int> CurrentProcessId = new Lazy<int>(ProcessId);

        private static int ProcessId()
        {
            try
            {
                using (System.Diagnostics.Process process = System.Diagnostics.Process.GetCurrentProcess())
                {
                    return process.Id;
                }
            }
            catch (Exception)
            {
                return 0;
            }
        }
    }
}
