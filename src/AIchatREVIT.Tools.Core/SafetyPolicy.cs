using System;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Cổng an toàn của giai đoạn 4, gắn cho MỌI lệnh ghi (tạo, đặt, sửa thông số, xoá) qua <see cref="ToolContext.Write{T}"/>:
    /// <list type="bullet">
    /// <item>lệnh phá (xoá) luôn hỏi người dùng;</item>
    /// <item>lệnh nào thay đổi nhiều hơn <see cref="SafetyLimits.ConfirmAboveElementCount"/> phần tử một lần cũng hỏi;</item>
    /// <item>người dùng bấm Không (hoặc hộp không hiện được) thì lệnh bị từ chối, mô hình không đổi.</item>
    /// </list>
    /// Không có tham số, cờ hay chế độ nào tắt được các luật trên: ngưỡng đọc thẳng từ <see cref="SafetyLimits"/>, không nhận
    /// từ Claude, lời dặn hay skill (test <c>SafetyPolicyTests</c> kiểm).
    /// </summary>
    public sealed class SafetyPolicyGate : ISafetyGate
    {
        private readonly IUserConfirmation _confirmation;

        public SafetyPolicyGate(IUserConfirmation confirmation)
        {
            _confirmation = confirmation ?? throw new ArgumentNullException(nameof(confirmation));
        }

        /// <summary>Lý do phải hỏi người dùng, hoặc <see cref="ConfirmationReason.None"/>.</summary>
        public static ConfirmationReason ReasonFor(WriteIntent intent)
        {
            if (intent == null)
            {
                throw new ArgumentNullException(nameof(intent));
            }

            if (intent.Destructive)
            {
                return ConfirmationReason.Delete;
            }

            // Số âm (lệnh đếm sai) cũng coi là "không biết bao nhiêu": hỏi cho chắc.
            if (intent.ElementCount > SafetyLimits.ConfirmAboveElementCount || intent.ElementCount < 0)
            {
                return ConfirmationReason.ManyElements;
            }

            return ConfirmationReason.None;
        }

        public SafetyDecision Review(WriteIntent intent)
        {
            ConfirmationReason reason = ReasonFor(intent);
            if (reason == ConfirmationReason.None)
            {
                return SafetyDecision.Allow;
            }

            bool agreed;
            try
            {
                agreed = _confirmation.Confirm(intent);
            }
            catch (Exception)
            {
                // Không hỏi được (hộp thoại lỗi): coi như không đồng ý. An toàn hơn là làm mà không hỏi.
                agreed = false;
            }

            if (agreed)
            {
                return SafetyDecision.Allow;
            }

            return SafetyDecision.Declined(reason == ConfirmationReason.Delete ? ToolErrors.DeleteDeclined : ToolErrors.ManyElementsDeclined(intent.ElementCount));
        }
    }

    /// <summary>Vì sao cổng hỏi người dùng.</summary>
    public enum ConfirmationReason
    {
        None,

        /// <summary>Lệnh xoá.</summary>
        Delete,

        /// <summary>Lệnh thay đổi quá <see cref="SafetyLimits.ConfirmAboveElementCount"/> phần tử một lần.</summary>
        ManyElements,
    }

    /// <summary>
    /// Lệnh ghi bị chặn trước khi mở Transaction: người dùng bấm Không, hoặc luật an toàn từ chối (tài liệu chỉ đọc, family
    /// editor, phần tử người khác giữ…). Mô hình không đổi. Nhật ký phân biệt hai trường hợp bằng <see cref="DeclinedByUser"/>.
    /// </summary>
    public sealed class SafetyRefusalException : ToolException
    {
        public SafetyRefusalException(string message, bool declinedByUser)
            : base(message)
        {
            DeclinedByUser = declinedByUser;
        }

        public bool DeclinedByUser { get; }
    }
}
