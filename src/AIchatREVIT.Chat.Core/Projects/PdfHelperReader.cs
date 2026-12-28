using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent.Processes;

namespace AIchatREVIT.Chat.Projects
{
    /// <summary>
    /// Đọc PDF bằng chương trình phụ <c>pdf\AIchatREVIT.PdfReader.exe</c> cạnh add-in: đưa nội dung qua stdin (chương trình phụ
    /// không biết đường dẫn, không nhận tham số), lấy chữ qua stdout. Chạy ẩn, không cửa sổ, trong Job Object (Revit đóng thì
    /// tắt theo, có trần bộ nhớ). Sập, quá hạn, trả sai định dạng chỉ là lỗi của file đó.
    /// </summary>
    public sealed class PdfHelperReader : IPdfTextReader
    {
        /// <summary>Thư mục con cạnh add-in chứa chương trình phụ và DLL của nó (Revit không nạp DLL ở đây).</summary>
        internal const string HelperFolder = "pdf";

        internal const string HelperFile = "AIchatREVIT.PdfReader.exe";

        private readonly string _fileName;
        private readonly IReadOnlyList<string> _arguments;
        private readonly IProcessLauncher _launcher;

        internal PdfHelperReader(string fileName, IReadOnlyList<string>? arguments = null, IProcessLauncher? launcher = null)
        {
            _fileName = fileName;
            _arguments = arguments ?? new string[0];
            _launcher = launcher ?? new SystemProcessLauncher();
        }

        /// <summary>Hạn chờ một file (chủ dự án duyệt: 60 giây). Test đặt ngắn.</summary>
        internal TimeSpan Timeout { get; set; } = ProjectLimits.PdfReadTimeout;

        /// <summary>
        /// Chương trình phụ đi cùng bản add-in đang chạy; null nếu thiếu (khi đó <see cref="ProjectDocumentReader"/> báo PDF chưa
        /// đọc được, các loại khác vẫn đọc).
        /// </summary>
        public static PdfHelperReader? ForAddinFolder() => ForFolder(Path.GetDirectoryName(typeof(PdfHelperReader).Assembly.Location));

        internal static PdfHelperReader? ForFolder(string? addinFolder)
        {
            if (string.IsNullOrEmpty(addinFolder) || !Path.IsPathRooted(addinFolder))
            {
                return null;
            }

            string path = Path.Combine(addinFolder!, HelperFolder, HelperFile);
            return File.Exists(path) ? new PdfHelperReader(path) : null;
        }

        public DocumentContent Read(byte[] content, CancellationToken token)
        {
            if (content == null)
            {
                throw new ArgumentNullException(nameof(content));
            }

            token.ThrowIfCancellationRequested();
            if (!File.Exists(_fileName))
            {
                return DocumentContent.Unreadable(ReadReason.PdfNotAvailable);
            }

            (ReadReason reason, byte[]? output) = Exchange(
                _launcher, _fileName, _arguments, content, Timeout, ProjectLimits.PdfHelperMemoryBytes, ProjectLimits.MaxPdfOutputBytes, token);
            return output != null ? PdfHelperOutput.Parse(output, token)
                : DocumentContent.Unreadable(reason == ReadReason.CadNotAvailable ? ReadReason.PdfNotAvailable : reason);
        }

        /// <summary>
        /// Chạy một chương trình phụ đọc file của add-in (PDF; DWG, DXF ở <see cref="CadHelperReader"/>): đưa byte qua stdin, lấy
        /// stdout. Trả về đầu ra khi thoát bình thường; null kèm lý do khi không chạy được (<see cref="ReadReason.CadNotAvailable"/>,
        /// bên gọi đổi sang lý do của mình), quá hạn, sập hay đầu ra quá trần.
        /// </summary>
        internal static (ReadReason Reason, byte[]? Output) Exchange(
            IProcessLauncher launcher,
            string fileName,
            IReadOnlyList<string> arguments,
            byte[] content,
            TimeSpan timeout,
            long memoryBytes,
            int maxOutputBytes,
            CancellationToken token)
        {
            IChildProcess process;
            try
            {
                process = launcher.Start(new ProcessStartSpec(fileName, arguments)
                {
                    WorkingDirectory = Path.GetDirectoryName(fileName),
                    KillTreeOnClose = true,
                    MemoryLimitBytes = memoryBytes,
                });
            }
            catch (Exception)
            {
                // Bị phần mềm diệt virus chặn, file hỏng...: coi như máy này chưa đọc được loại file đó.
                return (ReadReason.CadNotAvailable, null);
            }

            using (process)
            {
                try
                {
                    Task<bool> write = OnOwnThread(() =>
                    {
                        Send(process.StandardInput!, content);
                        return true;
                    });
                    Task<byte[]?> read = OnOwnThread(() => Receive(process.StandardOutput!, maxOutputBytes));
                    Task<byte[]?> errors = OnOwnThread(() => Receive(process.StandardError!, 0));
                    Task all = Task.WhenAll(write, read, errors, process.Exited);

                    // Đầu ra quá trần: dừng ngay, không chờ chương trình phụ tự thoát.
                    Task tooMuch = read.ContinueWith(t => t.Status == TaskStatus.RanToCompletion && t.Result == null ? Task.CompletedTask : all, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default).Unwrap();
                    if (!tooMuch.Wait((int)Math.Max(0, timeout.TotalMilliseconds), token))
                    {
                        return (ReadReason.TimedOut, null);
                    }

                    byte[]? output = read.Result;
                    return output == null || process.Exited.Result != 0
                        ? (ReadReason.ReaderFailed, (byte[]?)null)
                        : (ReadReason.None, output);
                }
                catch (AggregateException)
                {
                    return (ReadReason.ReaderFailed, null);
                }
                finally
                {
                    // Cả khi huỷ hay quá hạn: không để tiến trình sót lại.
                    process.KillTree();
                }
            }
        }

        /// <summary>
        /// Đọc / ghi ống là thao tác chặn, kéo dài tới khi chương trình phụ xong: chạy trên luồng riêng, không chiếm thread pool
        /// (pool cạn thì việc khác trong Revit, kể cả hẹn giờ, phải xếp hàng).
        /// </summary>
        private static Task<T> OnOwnThread<T>(Func<T> work) =>
            Task.Factory.StartNew(work, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

        private static void Send(Stream input, byte[] content)
        {
            try
            {
                using (input)
                {
                    input.Write(content, 0, content.Length);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is ObjectDisposedException)
            {
                // Chương trình phụ đã thoát: mã thoát và đầu ra cho biết vì sao.
            }
        }

        /// <summary>Đọc hết luồng, giữ tối đa <paramref name="limit"/> byte; null nếu nhiều hơn (limit 0: chỉ hút cho ống không đầy).</summary>
        private static byte[]? Receive(Stream stream, int limit)
        {
            var buffer = new MemoryStream();
            var chunk = new byte[81920];
            try
            {
                // Đóng ống ngay khi đọc xong: Process.Dispose không đóng BaseStream đã lấy ra, để đó thì handle chờ GC.
                using (stream)
                {
                    int read;
                    while ((read = stream.Read(chunk, 0, chunk.Length)) > 0)
                    {
                        if (limit == 0)
                        {
                            continue;
                        }

                        if (buffer.Length + read > limit)
                        {
                            return null;
                        }

                        buffer.Write(chunk, 0, read);
                    }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is ObjectDisposedException)
            {
            }

            return buffer.ToArray();
        }
    }
}
