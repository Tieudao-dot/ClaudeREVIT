using System;
using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Một lệnh ghi sắp chạy, mô tả cho cổng an toàn.</summary>
    public sealed class WriteIntent
    {
        public WriteIntent(string toolName, int elementCount, bool destructive, string summary, IReadOnlyList<string>? details = null, IReadOnlyList<long>? elementIds = null)
        {
            ToolName = toolName;
            ElementCount = elementCount;
            Destructive = destructive;
            Summary = summary;
            Details = details ?? new string[0];
            ElementIds = elementIds ?? new long[0];
        }

        public string ToolName { get; }

        /// <summary>Số phần tử lệnh định tạo / sửa / xoá.</summary>
        public int ElementCount { get; }

        /// <summary>Lệnh phá (xoá) — luôn phải hỏi người dùng.</summary>
        public bool Destructive { get; }

        /// <summary>Câu tóm tắt tiếng Việt (hiện trong hộp xác nhận).</summary>
        public string Summary { get; }

        /// <summary>Các dòng chi tiết tiếng Việt (vd "2 Walls", "1 Doors").</summary>
        public IReadOnlyList<string> Details { get; }

        /// <summary>
        /// Id các phần tử ĐÃ CÓ mà lệnh sẽ sửa hoặc xoá (kể cả phần tử Revit xoá kèm, tường nhận cửa). Giai đoạn 4: trước khi
        /// hỏi và trước khi mở Transaction, <see cref="ToolContext.Write{T}"/> kiểm các phần tử này trong tài liệu workshared
        /// (người khác đang giữ thì từ chối). Lệnh chỉ tạo mới thì rỗng.
        /// </summary>
        public IReadOnlyList<long> ElementIds { get; }
    }

    public sealed class SafetyDecision
    {
        private SafetyDecision(bool allowed, string? reason)
        {
            Allowed = allowed;
            Reason = reason;
        }

        public static SafetyDecision Allow { get; } = new SafetyDecision(true, null);

        public bool Allowed { get; }

        /// <summary>Lý do từ chối, tiếng Anh, gửi Claude.</summary>
        public string? Reason { get; }

        public static SafetyDecision Refuse(string reason) => new SafetyDecision(false, reason);

        /// <summary>Người dùng bấm Không ở hộp xác nhận (khác với bị luật từ chối): nhật ký ghi "người dùng từ chối".</summary>
        public bool DeclinedByUser { get; private set; }

        public static SafetyDecision Declined(string reason) => new SafetyDecision(false, reason) { DeclinedByUser = true };
    }

    /// <summary>
    /// CỔNG AN TOÀN DUY NHẤT: mọi lệnh ghi đi qua <see cref="Review"/> ngay trước khi mở Transaction (trên luồng chính).
    /// Giai đoạn 3: lệnh phá phải được người dùng xác nhận. Giai đoạn 4 gắn thêm vào đây (ngưỡng số phần tử, nhật ký lệnh,
    /// từ chối ghi phần tử workshared người khác giữ…) mà không phải sửa từng lệnh.
    /// </summary>
    public interface ISafetyGate
    {
        SafetyDecision Review(WriteIntent intent);
    }

    /// <summary>Hỏi người dùng trong Revit (hộp thoại kiểu Revit). Gọi trên luồng chính; chặn tới khi người dùng chọn.</summary>
    public interface IUserConfirmation
    {
        bool Confirm(WriteIntent intent);
    }

    /// <summary>
    /// Tên cũ của cổng (giai đoạn 3), giữ để mã và test viết theo tên này vẫn chạy. Từ giai đoạn 4 nó áp dụng ĐỦ chính sách
    /// của <see cref="SafetyPolicyGate"/> (xoá luôn hỏi; mọi lệnh ghi quá ngưỡng số phần tử cũng hỏi): không còn cổng nào yếu
    /// hơn để lỡ tay dùng nhầm.
    /// </summary>
    public sealed class ConfirmDestructiveGate : ISafetyGate
    {
        private readonly SafetyPolicyGate _policy;

        public ConfirmDestructiveGate(IUserConfirmation confirmation)
        {
            _policy = new SafetyPolicyGate(confirmation);
        }

        public SafetyDecision Review(WriteIntent intent) => _policy.Review(intent);
    }
}
