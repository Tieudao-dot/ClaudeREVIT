using System;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt vẽ shop, việc A4: mọi con số của việc đọc file Revit trong thư mục dự án, để MỘT chỗ. Số đề xuất, chờ chủ dự án
    /// duyệt (bảng trong <c>docs/ban-giao/ve-shop-a4.md</c>). Hạn chờ một lần đọc (thẻ hỏi + chép + chờ Revit + mở) phải nhỏ
    /// hơn <see cref="ToolLimits.ClaudeToolTimeout"/> (test <c>RevitFileReadTests</c> kiểm).
    /// </summary>
    public static partial class ToolLimits
    {
        /// <summary>Dung lượng tối đa một file .rvt.</summary>
        public const long MaxRevitProjectBytes = 300L * 1024 * 1024;

        /// <summary>Dung lượng tối đa một file .rfa.</summary>
        public const long MaxRevitFamilyBytes = 50L * 1024 * 1024;

        /// <summary>Số file Revit được mở trong một tin chat.</summary>
        public const int MaxRevitFilesPerMessage = 5;

        /// <summary>Chép file sang thư mục tạm (ổ mạng chậm).</summary>
        public static readonly TimeSpan RevitCopyTimeout = TimeSpan.FromMinutes(3);

        /// <summary>Chờ Revit mở, đọc và đóng. Quá thì thôi chờ; Revit vẫn mở tiếp rồi tự đóng.</summary>
        public static readonly TimeSpan RevitOpenTimeout = TimeSpan.FromMinutes(10);

        /// <summary>Đọc phần đầu file để biết đời Revit (không mở file).</summary>
        public static readonly TimeSpan RevitHeaderTimeout = TimeSpan.FromSeconds(15);

        /// <summary>Số mục mỗi phần của bản tóm tắt (view, tờ, bảng…).</summary>
        public const int MaxRevitSummaryItems = 100;

        /// <summary>Số loại mỗi category.</summary>
        public const int MaxRevitTypesPerCategory = 30;

        /// <summary>Số tên cột, tên thông số trong một dòng.</summary>
        public const int MaxRevitColumns = 40;

        /// <summary>Số loại (type) của một family.</summary>
        public const int MaxRevitFamilyTypes = 30;

        /// <summary>Độ dài một tên.</summary>
        public const int MaxRevitNameChars = 120;

        /// <summary>Số kỹ thuật, khách không thấy: chỗ đĩa trống phải dư thêm ngoài hai lần cỡ file.</summary>
        public const long RevitDiskSpareBytes = 200L * 1024 * 1024;
    }
}
