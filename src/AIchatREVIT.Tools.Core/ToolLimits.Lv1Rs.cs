using System;

namespace AIchatREVIT.Tools.Core
{
    // ===================================================================================================================
    // ĐỢT LV1, LUỒNG "GỘP BƯỚC" (11/12/2026): run_steps, hạn chờ thẻ không tính vào hạn lệnh, đối chiếu "tạo thừa" theo id.
    // Số đề xuất, chờ chủ dự án duyệt (bảng "Con số chờ chủ dự án duyệt" trong docs/ban-giao/lv1-rs.md). Đổi số thì đổi ở đây.
    // ===================================================================================================================

    public static partial class ToolLimits
    {
        /// <summary>Số bước tối thiểu của một <c>run_steps</c> (một bước thì gọi thẳng lệnh đó).</summary>
        public const int MinRunSteps = 2;

        /// <summary>Số bước tối đa của một <c>run_steps</c> (kế hoạch chi tiết mục 4.2: 40).</summary>
        public const int MaxRunSteps = 40;

        /// <summary>
        /// Hạn chạy riêng của <c>run_steps</c> (lệnh thường vẫn <see cref="FinishTimeout"/>): tính từ lúc Revit nhận lệnh, KHÔNG gồm thời gian
        /// khách đọc thẻ (xem <see cref="ApprovalPauseBudget"/>). Gồm cả lượt chạy thử để đếm phần tử (hoàn tác). Đề xuất 8 phút.
        /// </summary>
        public static readonly TimeSpan RunStepsTimeout = TimeSpan.FromMinutes(8);

        /// <summary>
        /// Thời gian khách đọc thẻ xác nhận tối đa không tính vào hạn chờ lệnh (<see cref="FinishTimeout"/>, <see cref="RunStepsTimeout"/>)
        /// của MỘT lệnh: ba thẻ (<see cref="SafetyLimits.ApprovalAnswerTimeout"/> mỗi thẻ). Khách đọc thẻ lâu thì Claude không nhận
        /// "chưa rõ kết quả"; quá mức này thì thời gian bắt đầu tính vào hạn như thường. Số này cũng cộng vào <see cref="ClaudeToolTimeout"/>.
        /// </summary>
        public static TimeSpan ApprovalPauseBudget => TimeSpan.FromTicks(SafetyLimits.ApprovalAnswerTimeout.Ticks * 3);

        /// <summary>Nhãn một bước hiện ở tiến độ và thẻ "Sẽ làm" (tối đa chừng này ký tự).</summary>
        public const int MaxStepLabelChars = 60;

        /// <summary>Tên đặt cho một bước (<c>as</c>): chữ thường, số, gạch dưới, tối đa chừng này ký tự.</summary>
        public const int MaxStepNameChars = 24;

        /// <summary>Tham chiếu tới kết quả bước trước: tối đa chừng này đoạn (<c>.khoá</c> hoặc <c>[số]</c>) sau <c>ids</c> / <c>result</c>.</summary>
        public const int MaxRefSegments = 6;

        /// <summary>Số thứ tự tối đa trong một tham chiếu <c>[số]</c>.</summary>
        public const int MaxRefIndex = 9999;

        /// <summary>Số id tối đa giữ lại từ kết quả của MỘT bước để các bước sau tham chiếu (<c>$tên.ids[n]</c>).</summary>
        public const int MaxStepIdsKept = 5000;

        /// <summary>Số id tối đa in lại trong kết quả gửi Claude cho mỗi bước (kèm tổng số nếu nhiều hơn).</summary>
        public const int MaxStepIdsShown = 50;

        /// <summary>Tham số <c>args</c> của một bước dài tối đa chừng này ký tự JSON (chặn bước chứa khối dữ liệu khổng lồ).</summary>
        public const int MaxStepArgsChars = 60000;

        /// <summary>Số dòng tối đa của thẻ "Sẽ làm" mà <c>run_steps</c> đóng góp (mỗi bước một dòng; chỉ để hiện).</summary>
        public const int MaxStepLinesShown = 40;
    }
}
