using System;

namespace AIchatREVIT.Chat.Progress
{
    /// <summary>Tiến độ lệnh hàng loạt đang chạy (đợt cải thiện UX, nhóm D). Chỉ lệnh đủ lớn mới được báo (add-in lọc theo ngưỡng).</summary>
    public sealed class ToolProgressSnapshot
    {
        public ToolProgressSnapshot(int done, int total, string? label = null, bool countsSteps = false)
        {
            Done = done;
            Total = total;
            Label = label;
            CountsSteps = countsSteps;
        }

        public int Done { get; }

        public int Total { get; }

        /// <summary>Đợt LV1 (gộp bước): nhãn việc đang làm (tên bước của <c>run_steps</c>), hoặc null.</summary>
        public string? Label { get; }

        /// <summary>Đếm theo bước (<c>run_steps</c>): hiện "Đang chạy bước 3/12: nhãn" thay cho "Đang làm 12/40".</summary>
        public bool CountsSteps { get; }
    }

    /// <summary>
    /// Nguồn tiến độ lệnh và đường huỷ lệnh, do add-in nối (khung chat không biết Revit hay MCP). <see cref="Changed"/> có thể gọi từ
    /// luồng bất kỳ (khung chat tự chuyển về luồng giao diện); null là lệnh đã kết thúc. <see cref="RequestCancel"/> báo lệnh đang chạy
    /// dừng ở điểm an toàn kế tiếp và hoàn tác nguyên lệnh; trả false nếu không có lệnh nào đang chạy.
    /// </summary>
    public interface IToolProgressFeed
    {
        event Action<ToolProgressSnapshot?>? Changed;

        bool RequestCancel();
    }
}
