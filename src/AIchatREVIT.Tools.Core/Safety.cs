using System;
using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Một lệnh ghi sắp chạy, mô tả cho cổng an toàn.</summary>
    public sealed class WriteIntent
    {
        public WriteIntent(string toolName, int elementCount, bool destructive, string summary, IReadOnlyList<string>? details = null)
        {
            ToolName = toolName;
            ElementCount = elementCount;
            Destructive = destructive;
            Summary = summary;
            Details = details ?? new string[0];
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

    /// <summary>Cổng giai đoạn 3: lệnh phá thì hỏi; người dùng từ chối thì lệnh trả lỗi và mô hình không đổi.</summary>
    public sealed class ConfirmDestructiveGate : ISafetyGate
    {
        private readonly IUserConfirmation _confirmation;

        public ConfirmDestructiveGate(IUserConfirmation confirmation)
        {
            _confirmation = confirmation ?? throw new ArgumentNullException(nameof(confirmation));
        }

        public SafetyDecision Review(WriteIntent intent)
        {
            if (intent == null)
            {
                throw new ArgumentNullException(nameof(intent));
            }

            if (!intent.Destructive)
            {
                return SafetyDecision.Allow;
            }

            return _confirmation.Confirm(intent) ? SafetyDecision.Allow : SafetyDecision.Refuse(ToolErrors.DeleteDeclined);
        }
    }
}
