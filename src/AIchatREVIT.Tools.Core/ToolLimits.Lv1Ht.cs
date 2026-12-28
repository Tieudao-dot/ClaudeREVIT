using System;

namespace AIchatREVIT.Tools.Core
{
    // ===================================================================================================================
    // ĐỢT LV1, LUỒNG "HOÀN TÁC" (11/12/2026): nút Hoàn tác trong khung chat (Undo / Redo thật của Revit qua PostCommand).
    // Số đề xuất, chờ chủ dự án duyệt (bảng "Con số chờ chủ dự án duyệt" trong docs/ban-giao/lv1-ht.md). Đổi số thì đổi ở đây.
    // Hoàn tác KHÔNG phải lệnh của Claude: các số này không đi vào tools/list và không có tham số nào cho Claude.
    // ===================================================================================================================

    public static partial class ToolLimits
    {
        /// <summary>
        /// Chờ Revit làm xong MỖI bước hoàn tác / làm lại (từ lúc gửi lệnh Undo / Redo tới lúc Revit báo bước đã chạy). Quá hạn thì dừng
        /// an toàn, báo "Revit đang bận", hướng dẫn bấm Ctrl+Z trong Revit. Đề xuất 20 giây (một Undo thường dưới 1 giây).
        /// </summary>
        public static readonly TimeSpan UndoStepTimeout = TimeSpan.FromSeconds(20);

        /// <summary>
        /// Số bước tối đa của MỘT lần hoàn tác tự động (một lượt chat có thể ghi nhiều bước Ctrl+Z). Nhiều hơn thì nút tắt, chỉ hướng dẫn
        /// bấm Ctrl+Z. Đề xuất 60 (cao hơn trần <see cref="MaxRunSteps"/> = 40 của một <c>run_steps</c>, vì một lượt chat gồm nhiều lệnh).
        /// </summary>
        public const int UndoMaxSteps = 60;
    }
}
