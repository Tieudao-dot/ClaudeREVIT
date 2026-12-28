using System;
using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Cổng an toàn của MỘT bước trong <c>run_steps</c> (đợt LV1, gộp bước). Mỗi bước vẫn tự gọi <see cref="ToolContext.Write{T}"/> của nó, nên
    /// vẫn qua đủ việc kiểm workshared và qua cổng này; cổng này không bao giờ cho qua điều gì mà cổng thật (<see cref="SafetyPolicyGate"/>,
    /// bọc xem trước) sẽ không cho:
    /// <list type="bullet">
    /// <item><b>Bước sửa / xoá</b> (<see cref="StepKind.Edit"/>, <see cref="StepKind.Delete"/>), và MỌI ý định phá (xoá) của bất kỳ bước nào: chuyển
    /// nguyên cho cổng thật, y như gọi lệnh đó riêng (xoá luôn hỏi; quá ngưỡng thì hỏi; cộng dồn trong lượt). Khách bấm Không thì lệnh
    /// <c>run_steps</c> bị từ chối và cả nhóm hoàn tác.</item>
    /// <item><b>Bước tạo mới</b> (<see cref="StepKind.Create"/>): phần TẠO MỚI đã được duyệt MỘT lần ở cấp cả nhóm (kế hoạch gộp của mọi bước
    /// tạo mới, <c>ForCreationPlan</c> → thẻ danh sách một lần, trần cứng). Ở đây chỉ trừ vào kế hoạch đó: bước nào tạo nhiều hơn phần còn
    /// lại của kế hoạch thì bị từ chối (cả nhóm hoàn tác). Phần SỬA cái có sẵn của một bước tạo mới (nếu có) vẫn đi cổng thật.</item>
    /// <item><b>Lượt chạy thử</b> (<see cref="Recording"/>): chỉ ghi lại ý định của bước tạo mới để đếm; không cho xoá, không cho sửa cái có sẵn.
    /// Lượt chạy thử luôn hoàn tác nên mô hình không đổi; cổng thật chưa bị hỏi (chưa có gì để duyệt).</item>
    /// </list>
    /// Chỉ cổng này đọc <see cref="StepKind"/> của bước đang chạy (<see cref="CurrentKind"/> do bộ chạy đặt trước mỗi bước).
    /// </summary>
    internal sealed class RunStepsGate : ISafetyGate
    {
        private readonly ISafetyGate _inner;
        private readonly bool _recording;
        private int _remaining;

        private RunStepsGate(ISafetyGate inner, bool recording, int remaining)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            _recording = recording;
            _remaining = remaining;
        }

        /// <summary>Cổng của lượt chạy thử: ghi lại, không cho xoá, không hỏi.</summary>
        public static RunStepsGate Recording(ISafetyGate inner) => new RunStepsGate(inner, recording: true, remaining: int.MaxValue);

        /// <summary>Cổng của lượt chạy thật, với số phần tử tạo mới còn được phép (đã được khách duyệt).</summary>
        public static RunStepsGate Running(ISafetyGate inner, int approvedNewElements) =>
            new RunStepsGate(inner, recording: false, remaining: Math.Max(0, approvedNewElements));

        /// <summary>Loại của bước đang chạy (bộ chạy đặt trước mỗi bước bằng <see cref="BeginStep"/>).</summary>
        public StepKind CurrentKind { get; private set; }

        /// <summary>Bắt đầu một bước loại <paramref name="kind"/>: xoá ý định của bước trước.</summary>
        public void BeginStep(StepKind kind)
        {
            CurrentKind = kind;
            LastIntent = null;
        }

        /// <summary>Ý định bước đang chạy đã gửi tới cổng (bộ chạy đọc sau mỗi bước ở lượt chạy thử).</summary>
        public WriteIntent? LastIntent { get; private set; }

        /// <summary>Số phần tử tạo mới còn trong kế hoạch đã duyệt (lượt chạy thật).</summary>
        public int Remaining => _remaining;

        public SafetyDecision Review(WriteIntent intent)
        {
            if (intent == null)
            {
                throw new ArgumentNullException(nameof(intent));
            }

            LastIntent = intent;
            if (intent.IsExport || intent.Scope == WriteScope.Group || intent.Scope == WriteScope.GroupTemporary)
            {
                return SafetyDecision.Refuse(RunStepsErrors.StepNotAllowedKind);
            }

            if (_recording)
            {
                // Lượt chạy thử chỉ có bước tạo mới (bộ chạy không chạy bước sửa / xoá ở đây). Bước tạo mới mà đòi xoá thì lệnh sai: từ chối.
                return CurrentKind == StepKind.Create && !intent.Destructive && intent.IrreversibleWarning == null
                    ? SafetyDecision.Allow
                    : SafetyDecision.Refuse(RunStepsErrors.StepNotAllowedKind);
            }

            // Việc khó đảo (A8: phát hành lần sửa) không bao giờ nằm trong kế hoạch đã duyệt: luôn đi cổng thật để hỏi.
            if (CurrentKind != StepKind.Create || intent.Destructive || intent.IrreversibleWarning != null)
            {
                return _inner.Review(intent);
            }

            // Bước tạo mới. Phần sửa cái có sẵn (nếu có) đi đường cũ; phần tạo mới trừ vào kế hoạch đã duyệt.
            int created = intent.Plan != null ? intent.Plan.Total : intent.ElementCount;
            if (intent.Plan != null && intent.EditedCount > 0)
            {
                SafetyDecision edits = _inner.Review(intent.EditPart());
                if (!edits.Allowed)
                {
                    return edits;
                }
            }

            if (created < 0 || created > _remaining)
            {
                return SafetyDecision.Refuse(RunStepsErrors.StepOverPlan(created, _remaining));
            }

            _remaining -= created;
            return SafetyDecision.Allow;
        }
    }
}
