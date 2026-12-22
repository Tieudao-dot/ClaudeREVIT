using System;

namespace AIchatREVIT.Chat.Projects
{
    /// <summary>Lỗi của kho dự án và quy tắc. Tầng lõi chỉ trả mã; câu chữ cho khách do giao diện (TM4) đặt.</summary>
    public enum ProjectError
    {
        /// <summary>File danh sách dự án hỏng hoặc của bản mới hơn: không ghi đè.</summary>
        StoreDamaged,

        /// <summary>Không đọc / ghi được dữ liệu của add-in.</summary>
        StoreUnavailable,

        /// <summary>Phiên Revit khác đang giữ khoá quá lâu.</summary>
        StoreBusy,

        NameEmpty,
        NameInvalid,
        NameTaken,

        /// <summary>Đường dẫn thư mục không dùng được (tương đối, "..", đường thiết bị…).</summary>
        FolderInvalid,

        /// <summary>Không thấy thư mục (hoặc ổ mạng không trả lời kịp).</summary>
        FolderUnavailable,

        /// <summary>Thư mục là lối tắt (symlink / junction).</summary>
        FolderIsLink,

        /// <summary>Thư mục nằm trong OneDrive hay ổ đồng bộ đám mây: không hỗ trợ.</summary>
        FolderIsCloudSynced,

        /// <summary>Chọn cả ổ đĩa: phải chọn một thư mục cụ thể.</summary>
        FolderIsDriveRoot,

        /// <summary>Không lần ra được vị trí thật của thư mục (để xét OneDrive / ổ đồng bộ): không nhận.</summary>
        FolderUnresolved,

        /// <summary>Thư mục đã thuộc dự án khác (<see cref="ProjectException.ProjectId"/>).</summary>
        FolderInUse,

        /// <summary>Không có bản liền trước để lấy lại, hoặc danh sách hiện tại không hỏng.</summary>
        NothingToRestore,

        TooManyProjects,
        ProjectNotFound,

        /// <summary>File Revit chưa lưu nên chưa gắn được.</summary>
        FileNotSaved,

        /// <summary>File đã thuộc dự án khác.</summary>
        FileAlreadyBound,

        TooManyRules,
        RuleNotFound,
        RuleTooLong,

        /// <summary>Bản quy tắc trong dữ liệu add-in mất hoặc hỏng.</summary>
        RuleDamaged,

        /// <summary>Quy tắc đã đổi từ lúc khách mở (phiên Revit khác lưu, hay file trong thư mục đổi tiếp).</summary>
        RuleChanged,
    }

    public sealed class ProjectException : Exception
    {
        public ProjectException(ProjectError error, Exception? inner = null)
            : base(error.ToString(), inner)
        {
            Error = error;
        }

        internal ProjectException(ProjectError error, string projectId)
            : base(error.ToString())
        {
            Error = error;
            ProjectId = projectId;
        }

        /// <summary><see cref="ProjectError.FolderInUse"/>: dự án đang giữ thư mục, để giao diện mời mở.</summary>
        public string? ProjectId { get; }

        public ProjectError Error { get; }
    }
}
