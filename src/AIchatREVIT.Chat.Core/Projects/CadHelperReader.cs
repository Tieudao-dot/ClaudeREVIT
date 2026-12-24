using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using AIchatREVIT.Agent.Processes;

namespace AIchatREVIT.Chat.Projects
{
    /// <summary>Điểm cắm bộ đọc DWG, DXF. Nhận byte đã kiểm đường dẫn và cỡ; không nhận đường dẫn.</summary>
    public interface ICadTextReader
    {
        DocumentContent Read(byte[] content, ISuspectTextDetector suspect, CancellationToken token);
    }

    /// <summary>
    /// Đọc DWG, DXF bằng chương trình phụ <c>cad\AIchatREVIT.CadReader.exe</c> cạnh add-in, cùng khuôn với
    /// <see cref="PdfHelperReader"/>: nội dung qua stdin, dữ liệu qua stdout, chạy ẩn trong Job Object có trần bộ nhớ. Sập, quá
    /// hạn, trả sai định dạng chỉ là lỗi của file đó.
    /// </summary>
    public sealed class CadHelperReader : ICadTextReader
    {
        internal const string HelperFolder = "cad";

        internal const string HelperFile = "AIchatREVIT.CadReader.exe";

        private readonly string _fileName;
        private readonly IReadOnlyList<string> _arguments;
        private readonly IProcessLauncher _launcher;

        internal CadHelperReader(string fileName, IReadOnlyList<string>? arguments = null, IProcessLauncher? launcher = null)
        {
            _fileName = fileName;
            _arguments = arguments ?? new string[0];
            _launcher = launcher ?? new SystemProcessLauncher();
        }

        /// <summary>Test đặt ngắn.</summary>
        internal TimeSpan Timeout { get; set; } = CadLimits.ReadTimeout;

        /// <summary>Chương trình phụ đi cùng bản add-in đang chạy; null nếu thiếu (khi đó DWG, DXF báo chưa đọc được).</summary>
        public static CadHelperReader? ForAddinFolder() => ForFolder(Path.GetDirectoryName(typeof(CadHelperReader).Assembly.Location));

        internal static CadHelperReader? ForFolder(string? addinFolder)
        {
            if (string.IsNullOrEmpty(addinFolder) || !Path.IsPathRooted(addinFolder))
            {
                return null;
            }

            string path = Path.Combine(addinFolder!, HelperFolder, HelperFile);
            return File.Exists(path) ? new CadHelperReader(path) : null;
        }

        public DocumentContent Read(byte[] content, ISuspectTextDetector suspect, CancellationToken token)
        {
            if (content == null)
            {
                throw new ArgumentNullException(nameof(content));
            }

            token.ThrowIfCancellationRequested();
            if (!File.Exists(_fileName))
            {
                return DocumentContent.Unreadable(ReadReason.CadNotAvailable);
            }

            (ReadReason reason, byte[]? output) = PdfHelperReader.Exchange(
                _launcher, _fileName, _arguments, content, Timeout, CadLimits.HelperMemoryBytes, CadLimits.MaxOutputBytes, token);
            return output == null ? DocumentContent.Unreadable(reason) : CadHelperOutput.Parse(output, suspect, token);
        }
    }
}
