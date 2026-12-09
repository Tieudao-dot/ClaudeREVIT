using System;

namespace AIchatREVIT.Skills
{
    /// <summary>
    /// Mọi con số của Skill vẽ mà khách gặp, một chỗ (giai đoạn 5, 09/12/2026). Đều là số đề xuất, ghi trong bảng
    /// "Con số chờ chủ dự án duyệt" của docs/ban-giao/gd5.md; đổi số nào thì sửa ở đây.
    /// </summary>
    public static class SkillLimits
    {
        /// <summary>Số skill <c>You</c> tối đa (tạo, thêm, bản sửa). Nhiều hơn thì danh sách gửi Claude dài, khó chọn đúng.</summary>
        public const int MaxUserSkills = 50;

        /// <summary>Số skill <c>Default</c> / <c>Admin</c> tối đa được nạp mỗi nhãn (Admin: 20 mỗi máy theo phần D).</summary>
        public const int MaxDefaultSkills = 50;

        public const int MaxAdminSkills = 20;

        /// <summary>Độ dài tối đa phần nội dung của một skill (ký tự). Bằng giới hạn skill Admin của phần D (40.000).</summary>
        public const int MaxBodyChars = 40000;

        /// <summary>Độ dài tối đa của mô tả "dùng khi nào" (ký tự). Claude Code cắt mô tả trong danh sách ở 1.536 ký tự.</summary>
        public const int MaxDescriptionChars = 1024;

        /// <summary>Độ dài tối đa của tên skill (ký tự): chữ thường không dấu, số, gạch nối, theo kiểu tên skill của Claude.</summary>
        public const int MaxNameLength = 64;

        /// <summary>Cỡ tối đa của file .md hay SKILL.md đưa vào (byte).</summary>
        public const int MaxMarkdownFileBytes = 512 * 1024;

        /// <summary>Cỡ tối đa của file nén (.zip) đưa vào (byte).</summary>
        public const long MaxArchiveBytes = 5L * 1024 * 1024;

        /// <summary>Số mục tối đa trong file nén đưa vào.</summary>
        public const int MaxArchiveEntries = 200;

        /// <summary>Tổng cỡ sau giải nén tối đa của các mục add-in đọc trong file nén (byte). Chặn bom nén.</summary>
        public const long MaxArchiveUncompressedBytes = 20L * 1024 * 1024;

        /// <summary>Cỡ tối đa của file .docx đưa vào (byte): 5 MB theo kế hoạch.</summary>
        public const long MaxDocxBytes = 5L * 1024 * 1024;

        /// <summary>Tổng cỡ sau giải nén tối đa của các phần .docx add-in đọc (byte). Chặn bom nén.</summary>
        public const long MaxDocxUncompressedBytes = 20L * 1024 * 1024;

        /// <summary>Số mục tối đa trong một file .docx.</summary>
        public const int MaxDocxEntries = 1000;

        /// <summary>Chờ yên sau lần ghi cuối của Word rồi mới đọc file (kế hoạch: 2 giây).</summary>
        public static readonly TimeSpan WordSaveQuietTime = TimeSpan.FromSeconds(2);

        /// <summary>Số bản trước của một skill <c>You</c> được giữ để hoàn lại (kế hoạch: 1).</summary>
        public const int KeptPreviousVersions = 1;

        /// <summary>Thư mục tạm của Revit đã đóng mà còn sót lại lâu hơn số giờ này thì dọn lúc Revit khởi động.</summary>
        public static readonly TimeSpan StaleTempAge = TimeSpan.FromHours(24);

        /// <summary>Chờ máy in PDF của Windows tạo xong file PDF tối đa bấy nhiêu, quá thì huỷ và báo lỗi.</summary>
        public static readonly TimeSpan PdfRenderTimeout = TimeSpan.FromSeconds(60);

        /// <summary>Số skill tối đa hiện trong danh sách gợi ý khi gõ / ở ô nhập.</summary>
        public const int MaxSlashSuggestions = 8;
    }
}
