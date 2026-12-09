using System;
using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Một lệnh ghi sắp chạy, mô tả cho cổng an toàn.</summary>
    public sealed class WriteIntent
    {
        /// <param name="scope">
        /// Đợt nâng cấp N0: cách mở bước hoàn tác. Mặc định <see cref="WriteScope.Normal"/> (một Transaction); chỉ lệnh cầu thang
        /// (đợt N2) dùng <see cref="WriteScope.StairsEdit"/>. Không đổi gì ở cổng an toàn: cổng vẫn hỏi như mọi lệnh ghi.
        /// </param>
        public WriteIntent(string toolName, int elementCount, bool destructive, string summary, IReadOnlyList<string>? details = null, IReadOnlyList<long>? elementIds = null,
            WriteScope scope = WriteScope.Normal)
            : this(toolName, elementCount, destructive, summary, details, elementIds, 0, scope)
        {
        }

        private WriteIntent(string toolName, int elementCount, bool destructive, string summary, IReadOnlyList<string>? details, IReadOnlyList<long>? elementIds, int earlierInTurn,
            WriteScope scope)
        {
            if (!Enum.IsDefined(typeof(WriteScope), scope))
            {
                throw new ArgumentOutOfRangeException(nameof(scope));
            }

            Scope = scope;
            EarlierInTurn = earlierInTurn;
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

        /// <summary>Đợt nâng cấp N0: cách mở bước hoàn tác (<see cref="IRevitBackend.RunWrite{T}"/> nhận đúng giá trị này).</summary>
        public WriteScope Scope { get; }

        /// <summary>
        /// Bước test tổng thể: số phần tử các lệnh ghi TRƯỚC lệnh này trong cùng lượt chat đã thay đổi mà khách chưa xác nhận.
        /// Chỉ cổng an toàn đặt (bản sao gửi hộp xác nhận, <see cref="WithEarlierInTurn"/>); lệnh không đặt được.
        /// </summary>
        public int EarlierInTurn { get; }

        /// <summary>Tổng cộng dồn trong lượt nếu lệnh này chạy: <see cref="EarlierInTurn"/> + <see cref="ElementCount"/>.</summary>
        public long TurnTotal => (long)EarlierInTurn + Math.Max(0, ElementCount);

        /// <summary>Bản sao kèm số phần tử đã đổi trước đó trong lượt (để hộp xác nhận nói rõ là cộng dồn).</summary>
        internal WriteIntent WithEarlierInTurn(int earlier) =>
            new WriteIntent(ToolName, ElementCount, Destructive, Summary, Details, ElementIds, Math.Max(0, earlier), Scope);
    }

    /// <summary>
    /// Bước test tổng thể: cổng an toàn biết lúc một lượt chat bắt đầu (khách bấm Gửi), để cộng dồn số phần tử trong lượt.
    /// </summary>
    public interface ITurnAwareGate
    {
        /// <summary>Lượt chat mới bắt đầu: số phần tử cộng dồn về 0. Gọi được từ luồng bất kỳ.</summary>
        void BeginTurn();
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
    public sealed class ConfirmDestructiveGate : ISafetyGate, ITurnAwareGate
    {
        private readonly SafetyPolicyGate _policy;

        public ConfirmDestructiveGate(IUserConfirmation confirmation)
        {
            _policy = new SafetyPolicyGate(confirmation);
        }

        public SafetyDecision Review(WriteIntent intent) => _policy.Review(intent);

        public void BeginTurn() => _policy.BeginTurn();
    }
}
