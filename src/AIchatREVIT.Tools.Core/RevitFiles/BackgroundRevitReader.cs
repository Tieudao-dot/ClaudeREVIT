using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Thông tin đầu file theo chính Revit (<c>BasicFileInfo</c>), đọc không cần mở.</summary>
    public sealed class RevitFileInfo
    {
        public RevitFileInfo(bool readable, int year, bool newerThanRunning, bool workshared, bool central)
        {
            Readable = readable;
            Year = year;
            NewerThanRunning = newerThanRunning;
            Workshared = workshared;
            Central = central;
        }

        public bool Readable { get; }

        public int Year { get; }

        public bool NewerThanRunning { get; }

        public bool Workshared { get; }

        public bool Central { get; }
    }

    /// <summary>Phần Revit của việc mở ngầm (bản thật ở <c>AIchatREVIT.Tools</c>, test dùng bản giả).</summary>
    public interface IBackgroundRevit
    {
        /// <summary>File này (bản gốc của khách) đang mở trong Revit.</summary>
        bool IsOpenInRevit(string originalPath);

        RevitFileInfo Inspect(string path);

        /// <summary>Đặt mọi file liên kết của bản tạm thành "không nạp" (chỉ ghi lên bản tạm). Trả về tên file liên kết.</summary>
        IReadOnlyList<string> UnloadLinks(string tempPath);

        /// <summary>Mở ngầm: tách khỏi trung tâm, đóng workset, không audit, không hiện view.</summary>
        IBackgroundRevitDocument Open(string tempPath, bool workshared);
    }

    public interface IBackgroundRevitDocument
    {
        RevitModelFacts Extract();

        /// <summary>Đóng và KHÔNG lưu. False là Revit không đóng được.</summary>
        bool CloseWithoutSaving();
    }

    /// <summary>Có file liên kết không đặt được thành "không nạp"; <see cref="Links"/> là tên các file liên kết đã thấy.</summary>
    public sealed class RevitLinksPartlyLoadedException : Exception
    {
        public RevitLinksPartlyLoadedException(IReadOnlyList<string> links)
            : base("links")
        {
            Links = links;
        }

        public IReadOnlyList<string> Links { get; }
    }

    /// <summary>Revit nói file hỏng.</summary>
    public sealed class RevitFileDamagedException : Exception
    {
        public RevitFileDamagedException(string message)
            : base(message)
        {
        }
    }

    public enum RevitReadStatus
    {
        Ok,
        NewerVersion,
        Damaged,
        OpenFailed,
    }

    public sealed class RevitReadOutcome
    {
        public RevitReadStatus Status { get; set; }

        public RevitFileInfo? Info { get; set; }

        public RevitModelFacts? Facts { get; set; }

        public IReadOnlyList<string> Links { get; set; } = new string[0];

        /// <summary>Không đặt được file liên kết thành "không nạp".</summary>
        public bool LinksNotUnloaded { get; set; }

        public bool CloseFailed { get; set; }

        public bool OriginalOpenInRevit { get; set; }

        /// <summary>Số hộp thoại Revit hiện trong lúc mở mà add-in đã đóng.</summary>
        public int DialogsDismissed { get; set; }
    }

    /// <summary>
    /// Trình tự mở ngầm, chạy trên luồng chính của Revit: xem đầu file, bỏ nạp liên kết, mở, đọc, LUÔN đóng không lưu. Mọi sự
    /// kiện Revit trong lúc này bị các chỗ nghe của add-in bỏ qua (<see cref="BackgroundDocumentScope"/>).
    /// </summary>
    public static class BackgroundRevitReader
    {
        public static RevitReadOutcome Read(IBackgroundRevit revit, string tempPath, string originalPath)
        {
            var outcome = new RevitReadOutcome();
            using (BackgroundDocumentScope.Enter())
            {
                outcome.OriginalOpenInRevit = Try(() => revit.IsOpenInRevit(originalPath));

                RevitFileInfo info;
                try
                {
                    info = revit.Inspect(tempPath);
                }
                catch (Exception)
                {
                    outcome.Status = RevitReadStatus.Damaged;
                    return outcome;
                }

                outcome.Info = info;
                if (!info.Readable)
                {
                    outcome.Status = RevitReadStatus.Damaged;
                    return outcome;
                }

                if (info.NewerThanRunning)
                {
                    outcome.Status = RevitReadStatus.NewerVersion;
                    return outcome;
                }

                try
                {
                    // Family không liên kết được file nào khác.
                    if (!tempPath.EndsWith(".rfa", StringComparison.OrdinalIgnoreCase))
                    {
                        outcome.Links = revit.UnloadLinks(tempPath);
                    }
                }
                catch (RevitLinksPartlyLoadedException ex)
                {
                    outcome.Links = ex.Links;
                    outcome.LinksNotUnloaded = true;
                }
                catch (Exception)
                {
                    outcome.LinksNotUnloaded = true;
                }

                IBackgroundRevitDocument? document = null;
                try
                {
                    document = revit.Open(tempPath, info.Workshared);
                    outcome.Facts = document.Extract();
                    outcome.Status = RevitReadStatus.Ok;
                }
                catch (RevitFileDamagedException)
                {
                    outcome.Status = RevitReadStatus.Damaged;
                }
                catch (Exception)
                {
                    outcome.Status = RevitReadStatus.OpenFailed;
                }
                finally
                {
                    if (document != null && !Try(document.CloseWithoutSaving))
                    {
                        outcome.CloseFailed = true;
                    }
                }
            }

            return outcome;
        }

        private static bool Try(Func<bool> action)
        {
            try
            {
                return action();
            }
            catch (Exception)
            {
                return false;
            }
        }
    }

    /// <summary>
    /// Một yêu cầu đọc đã chép xong bản tạm. Việc chạy trên luồng chính giữ quyền dọn bản tạm; bên chờ chỉ dọn khi việc chưa
    /// bao giờ bắt đầu, nên không xoá file Revit đang giữ và không để việc "chạy xong muộn" còn file.
    /// </summary>
    public sealed class RevitReadRequest
    {
        private readonly Action _cleanup;
        private int _started;

        public RevitReadRequest(string tempPath, string originalPath, Action cleanup)
        {
            TempPath = tempPath;
            OriginalPath = originalPath;
            _cleanup = cleanup ?? throw new ArgumentNullException(nameof(cleanup));
        }

        public string TempPath { get; }

        public string OriginalPath { get; }

        public bool Started => Volatile.Read(ref _started) != 0;

        /// <summary>Chỉ gọi trên luồng chính của Revit.</summary>
        public RevitReadOutcome Execute(IBackgroundRevit revit)
        {
            Volatile.Write(ref _started, 1);
            try
            {
                return BackgroundRevitReader.Read(revit, TempPath, OriginalPath);
            }
            finally
            {
                Cleanup();
            }
        }

        public void Cleanup() => _cleanup();
    }

    /// <summary>Chuyển một yêu cầu đọc sang luồng chính của Revit.</summary>
    public interface IRevitFileHost
    {
        /// <summary>Đời Revit đang chạy, ví dụ 2024; 0 là không biết.</summary>
        int RunningYear { get; }

        /// <summary>
        /// Ném <see cref="ToolException"/> (Revit bận, đang đóng, chạy quá lâu) hoặc <see cref="OperationCanceledException"/> như
        /// <see cref="MainThreadDispatcher{TContext}"/>.
        /// </summary>
        Task<RevitReadOutcome> ReadAsync(RevitReadRequest request, CancellationToken cancellation);
    }
}
