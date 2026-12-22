using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace AIchatREVIT.Agent.Processes
{
    /// <summary>Chạy tiến trình con. Bản thật: <see cref="SystemProcessLauncher"/>; test dùng bản giả.</summary>
    public interface IProcessLauncher
    {
        /// <summary>Khởi động tiến trình. Lỗi khởi động (không có file, không có quyền…) ném exception.</summary>
        IChildProcess Start(ProcessStartSpec spec);
    }

    /// <summary>Một tiến trình con đang chạy.</summary>
    public interface IChildProcess : IDisposable
    {
        int Id { get; }

        /// <summary>stdin (byte thô); null nếu chạy kiểu cửa sổ lệnh có người dùng.</summary>
        Stream? StandardInput { get; }

        /// <summary>stdout (byte thô); null nếu chạy kiểu cửa sổ lệnh có người dùng.</summary>
        Stream? StandardOutput { get; }

        /// <summary>stderr (byte thô); null nếu chạy kiểu cửa sổ lệnh có người dùng.</summary>
        Stream? StandardError { get; }

        /// <summary>Hoàn thành khi tiến trình thoát, kèm mã thoát.</summary>
        Task<int> Exited { get; }

        /// <summary>
        /// Ra lệnh tắt cả cây tiến trình (tiến trình này và mọi tiến trình con của nó). Không chờ tắt hẳn, không ném lỗi,
        /// gọi nhiều lần được.
        /// </summary>
        void KillTree();
    }

    /// <summary>Cách khởi động một tiến trình con.</summary>
    public sealed class ProcessStartSpec
    {
        public ProcessStartSpec(string fileName, IReadOnlyList<string> arguments)
        {
            FileName = fileName ?? throw new ArgumentNullException(nameof(fileName));
            Arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
        }

        public string FileName { get; }

        /// <summary>Từng tham số, chưa đặt dấu nháy (bộ chạy tự đặt theo quy tắc của Windows).</summary>
        public IReadOnlyList<string> Arguments { get; }

        public string? WorkingDirectory { get; set; }

        /// <summary>Biến môi trường đặt thêm cho tiến trình con; giá trị null nghĩa là gỡ biến đó.</summary>
        public IReadOnlyDictionary<string, string?> Environment { get; set; } = new Dictionary<string, string?>();

        /// <summary>
        /// true: mở cửa sổ lệnh cho người dùng tương tác (đăng nhập), không đọc / ghi stdin, stdout, stderr.
        /// false (mặc định): ẩn cửa sổ, đọc / ghi qua ống.
        /// </summary>
        public bool Interactive { get; set; }

        /// <summary>
        /// true: gom tiến trình và mọi tiến trình con vào một nhóm (Windows Job Object) để Dừng tắt được cả cây, và Revit
        /// đóng (kể cả đóng đột ngột) thì cả cây tắt theo. Không dùng cho lệnh đăng nhập: trình duyệt Claude Code mở ra có
        /// thể rơi vào nhóm và bị tắt theo.
        /// </summary>
        public bool KillTreeOnClose { get; set; }

        /// <summary>
        /// Trần bộ nhớ của mỗi tiến trình trong nhóm, tính theo byte; 0: không giới hạn. Chỉ có tác dụng trên Windows và khi
        /// <see cref="KillTreeOnClose"/> (Job Object).
        /// </summary>
        public long MemoryLimitBytes { get; set; }
    }
}
