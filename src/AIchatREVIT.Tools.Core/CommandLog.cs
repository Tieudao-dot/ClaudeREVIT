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

        /// <summary>Đợt UX nhóm D: người dùng bấm Dừng khi lệnh hàng loạt đang chạy; lệnh đã rollback nguyên, mô hình không đổi.</summary>
        CancelledByUser,

        /// <summary>Thẻ hỏi không hiện được hay không ai trả lời được (không phải khách từ chối); mô hình không đổi.</summary>
        CardNotAsked,
    }

    /// <summary>Một dòng nhật ký lệnh. Không có nội dung chat, thông tin đăng nhập hay mã Bearer.</summary>
    public sealed class CommandLogEntry
    {
        public CommandLogEntry(DateTimeOffset time, string tool, string arguments, CommandOutcome outcome, int? elementCount, string? message, TimeSpan duration,
            IReadOnlyList<CardEnd>? cards = null)
        {
            Cards = cards ?? new CardEnd[0];
            Time = time;
            Tool = tool ?? string.Empty;
            Arguments = arguments ?? string.Empty;
            Outcome = outcome;
            ElementCount = elementCount;
            Message = message;
            Duration = duration;
        }

        /// <summary>Thẻ hỏi của lệnh này kết thúc vì sao (rỗng: không có thẻ).</summary>
        public IReadOnlyList<CardEnd> Cards { get; }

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
    public sealed class CommandLogFanOut : ICommandLog, IErrorLog
    {
        private readonly IReadOnlyList<ICommandLog> _targets;

        public CommandLogFanOut(params ICommandLog[] targets)
        {
            _targets = (targets ?? new ICommandLog[0]).Where(t => t != null).ToList();
        }

        /// <summary>Lỗi S12: chuyển lỗi cho các nơi nhận chẩn đoán trong danh sách.</summary>
        public Action? Capture(string tool, Exception error)
        {
            Action? all = null;
            foreach (ICommandLog target in _targets)
            {
                try
                {
                    all += (target as IErrorLog)?.Capture(tool, error);
                }
                catch (Exception)
                {
                    // Chẩn đoán không bao giờ làm hỏng lệnh.
                }
            }

            return all;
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
        public CommandLogFile(string directory, Func<string, string> redact, long maxFileBytes = SafetyLimits.LogMaxFileBytes, int maxFiles = SafetyLimits.LogMaxFiles,
            string filePrefix = FilePrefix, string header = Header)
        {
            _prefix = filePrefix;
            _header = header;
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
            _crossProcess = CreateCrossProcessLock(directory);
        }

        /// <summary>Chờ khoá dùng chung giữa các Revit tối đa ngần này rồi ghi luôn (số kỹ thuật).</summary>
        private static readonly TimeSpan CrossProcessWait = TimeSpan.FromSeconds(2);

        private readonly System.Threading.Mutex? _crossProcess;

        public string Directory { get; }

        private readonly string _prefix;
        private readonly string _header;

        public string CurrentPath => Path.Combine(Directory, _prefix + FileExtension);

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
                Write(Format(entry, _redact));
            }
            catch (Exception ex)
            {
                // Đĩa đầy, file bị khoá, thư mục không ghi được…: bỏ dòng này, không làm hỏng lệnh.
                LastError = ex;
            }
        }

        /// <summary>
        /// Thêm một dòng nhật ký khác (chẩn đoán lịch sử, file riêng theo <c>filePrefix</c>): kèm thời điểm và tiến trình; cùng giới
        /// hạn cỡ / số file, không bao giờ ném ra ngoài. Nơi gọi tự bảo đảm dòng không có gì nhạy cảm.
        /// </summary>
        public void AppendLine(string text)
        {
            try
            {
                Write(DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz", CultureInfo.InvariantCulture) + " | pid "
                    + CurrentProcessId.Value.ToString(CultureInfo.InvariantCulture) + " | " + OneLineText.Flatten(text));
            }
            catch (Exception ex)
            {
                LastError = ex;
            }
        }

        /// <summary>
        /// Thêm một khối nhiều dòng đã dựng sẵn (chẩn đoán lỗi, <see cref="ErrorLogFile"/>) trong một lần ghi: hai Revit không xen
        /// dòng vào nhau. Không bao giờ ném ra ngoài. Nơi gọi tự bảo đảm khối không có gì nhạy cảm.
        /// </summary>
        internal void AppendBlock(string block)
        {
            try
            {
                Write(block);
            }
            catch (Exception ex)
            {
                LastError = ex;
            }
        }

        private void Write(string line)
        {
            lock (_gate)
            {
                bool held = AcquireCrossProcess();
                try
                {
                    WriteLine(line);
                }
                finally
                {
                    if (held)
                    {
                        _crossProcess!.ReleaseMutex();
                    }
                }
            }
        }

        /// <summary>
        /// Chờ khoá dùng chung giữa các tiến trình (tối đa <see cref="CrossProcessWait"/>). Hai Revit cùng ghi một file: không có
        /// khoá này, hai dòng ghi cùng lúc đè lên nhau và mất dòng (lỗi của bước test giai đoạn 4). Không lấy được khoá thì vẫn
        /// ghi (không bao giờ chờ mãi).
        /// </summary>
        private bool AcquireCrossProcess()
        {
            if (_crossProcess == null)
            {
                return false;
            }

            try
            {
                return _crossProcess.WaitOne(CrossProcessWait);
            }
            catch (System.Threading.AbandonedMutexException)
            {
                return true; // Revit khác chết khi đang giữ khoá: khoá nay thuộc về mình.
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Khoá có tên theo thư mục nhật ký (băm đường dẫn đầy đủ, không phân biệt hoa thường), hoặc null nếu hệ không hỗ trợ.</summary>
        private static System.Threading.Mutex? CreateCrossProcessLock(string directory)
        {
            try
            {
                string key = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).ToUpperInvariant();
                using (var sha = System.Security.Cryptography.SHA256.Create())
                {
                    byte[] hash = sha.ComputeHash(Utf8.GetBytes(key));
                    string name = "Local\\AIchatREVIT-log-" + BitConverter.ToString(hash, 0, 12).Replace("-", string.Empty);
                    return new System.Threading.Mutex(false, name);
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        private void WriteLine(string line)
        {
            System.IO.Directory.CreateDirectory(Directory);
            byte[] bytes = Utf8.GetBytes(line + "\r\n");
            RotateIfNeeded(bytes.Length);
            bool fresh = !File.Exists(CurrentPath);
            using (var stream = new FileStream(CurrentPath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
            {
                if (fresh || stream.Length == 0)
                {
                    byte[] header = Utf8.GetBytes(_header + "\r\n");
                    stream.Write(header, 0, header.Length);
                }

                stream.Write(bytes, 0, bytes.Length);
            }
        }

        /// <summary>Đầu cột "thẻ kết thúc vì sao", chỉ có ở dòng của lệnh đã hỏi.</summary>
        public const string CardColumnPrefix = "thẻ: ";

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
            if (entry.Cards.Count > 0)
            {
                // Cột riêng, trước tham số: gói báo lỗi giữ được cột này mà không phải giữ tham số.
                parts.Insert(6, CardColumnPrefix + string.Join(", ", entry.Cards));
            }

            return string.Join(" | ", parts);
        }

        /// <summary>
        /// Phần chữ dư giữ lại sau chỗ cắt trước khi che (số kỹ thuật): đủ dài để một mã / khoá nằm vắt qua chỗ cắt vẫn được che
        /// trọn, mà không phải chạy bộ che trên cả tham số dài gần 1 MB (bộ che có mẫu chạy rất lâu trên chữ dài dạng
        /// "ab-cd_ab-cd_…": lỗi của bước test giai đoạn 4, một dòng nhật ký treo luồng trả lời Claude nhiều phút).
        /// </summary>
        private const int RedactMargin = 1024;

        private static string Clean(string text, Func<string, string> redact, int max)
        {
            text = text ?? string.Empty;
            int length = text.Length;
            string window = length > max + RedactMargin ? text.Substring(0, max + RedactMargin) : text;
            string redacted = redact(WithoutImageData(window)) ?? string.Empty;
            return OneLine(HideUserNames(redacted), max, length > window.Length ? length : (int?)null);
        }

        /// <summary>
        /// Đợt nâng cấp N6: dữ liệu ảnh dạng base64 (PNG, JPEG, GIF, WebP; có hay không có tiền tố <c>data:image/…;base64,</c>)
        /// thay bằng "[dữ liệu ảnh đã bỏ, N ký tự]". Kết quả có ảnh của <c>get_view_image</c> vốn không vào nhật ký (chỉ dòng "ảnh
        /// PNG W×H, N KB"); đây là lưới an toàn cuối cho tham số hay câu lỗi lỡ chứa ảnh: nhật ký không bao giờ giữ nội dung ảnh
        /// view (có thể có tên dự án, ghi chú riêng).
        /// </summary>
        public static string WithoutImageData(string text)
        {
            return string.IsNullOrEmpty(text)
                ? string.Empty
                : ImageData.Replace(text, m => "[dữ liệu ảnh đã bỏ, " + m.Length.ToString(CultureInfo.InvariantCulture) + " ký tự]");
        }

        /// <summary>Đầu base64 của PNG (iVBORw0KGgo), JPEG (/9j/), GIF (R0lGOD), WebP (UklGR), theo sau ít nhất 32 ký tự base64.</summary>
        private static readonly System.Text.RegularExpressions.Regex ImageData = new System.Text.RegularExpressions.Regex(
            @"(?:data:image/[A-Za-z0-9.+-]{1,20};base64,)?(?:iVBORw0KGgo|/9j/|R0lGOD|UklGR)(?:\\/|[A-Za-z0-9+/=]){32,}",
            System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        /// <summary>
        /// Tên tài khoản trong đường dẫn (<c>C:\Users\&lt;tên&gt;\…</c>, cả dạng JSON <c>C:\\Users\\…</c>, <c>/Users/&lt;tên&gt;</c>,
        /// <c>/home/&lt;tên&gt;</c>) thay bằng <c>[người dùng]</c>: thư mục nhật ký có thể được gửi cho người hỗ trợ (bước test
        /// giai đoạn 4). Làm trước khi cắt, như bộ che chữ nhạy cảm.
        /// </summary>
        public static string HideUserNames(string text)
        {
            return string.IsNullOrEmpty(text) ? string.Empty : UserPath.Replace(text, m => m.Groups[1].Value + HiddenUserName);
        }

        /// <summary>Chữ thay cho tên tài khoản trong đường dẫn.</summary>
        public const string HiddenUserName = "[người dùng]";

        private static readonly System.Text.RegularExpressions.Regex UserPath = new System.Text.RegularExpressions.Regex(
            @"(?i)((?:\\{1,2}|/)(?:Users|Documents and Settings|home)(?:\\{1,2}|/))(?!\[người dùng\])[^\\/""'|<>:*?\r\n]+",
            System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        private static string OneLine(string text, int max, int? originalLength = null)
        {
            // Ký tự điều khiển, xuống dòng Unicode và ký tự định dạng vô hình thành dấu cách (hàm chung OneLineText, bước MG).
            string flat = OneLineText.Flatten(text).Replace(" | ", " / ");
            int shownLength = originalLength ?? flat.Length;
            return flat.Length <= max && originalLength == null
                ? flat
                : flat.Substring(0, Math.Min(max, flat.Length)) + "… [cắt, dài " + shownLength.ToString(CultureInfo.InvariantCulture) + " ký tự]";
        }

        private void RotateIfNeeded(int incoming)
        {
            var current = new FileInfo(CurrentPath);
            if (!current.Exists || current.Length + incoming <= _maxFileBytes)
            {
                return;
            }

            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            string target = Path.Combine(Directory, _prefix + "-" + stamp + FileExtension);
            for (int i = 2; File.Exists(target); i++)
            {
                target = Path.Combine(Directory, _prefix + "-" + stamp + "-" + i.ToString(CultureInfo.InvariantCulture) + FileExtension);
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

        /// <summary>Số thứ tự cuối tên file đã xoay ("commands-…-3.log" → 3; không có số → 1).</summary>
        private static int RotationNumber(string name)
        {
            string stem = Path.GetFileNameWithoutExtension(name);
            int dash = stem.LastIndexOf('-');
            string tail = dash >= 0 ? stem.Substring(dash + 1) : string.Empty;
            return tail.Length > 0 && tail.Length <= 4 && int.TryParse(tail, NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : 1;
        }

        private void DeleteOldFiles()
        {
            // Mới nhất trước theo giờ ghi cuối, rồi theo tên (số thứ tự "-2", "-3"… khi xoay nhiều lần trong một giây). Không xếp
            // theo tên thuần: "commands-…-2.log" đứng trước "commands-….log" theo thứ tự chữ, và giờ trong tên là giờ máy (lùi
            // giờ mùa hè thì tên mới nhỏ hơn tên cũ): file mới hơn bị xoá trước (lỗi của bước test giai đoạn 4).
            List<FileInfo> old = new DirectoryInfo(Directory).GetFiles(_prefix + "-*" + FileExtension)
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .ThenByDescending(f => RotationNumber(f.Name))
                .ThenByDescending(f => f.Name, StringComparer.Ordinal)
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
