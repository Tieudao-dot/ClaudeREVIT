using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;

namespace AIchatREVIT.Chat.Safety
{
    /// <summary>
    /// Đợt nâng cấp N10: phía khung chat của chế độ "Xem trước". Add-in nối với cổng xem trước của lệnh Revit
    /// (<c>PreviewGate</c> trong <c>AIchatREVIT.Tools.Core</c>, dự án này không tham chiếu) bằng <see cref="DelegateChatPreviewSession"/>.
    /// </summary>
    public interface IChatPreviewSession
    {
        /// <summary>Một lượt chat bắt đầu (đã qua màn hình lần chạy đầu): <paramref name="preview"/> = khách đang bật "Xem trước".</summary>
        void StartChatTurn(bool preview);

        /// <summary>Lấy (và xoá) các dòng "Sẽ làm" của lượt xem trước vừa xong: mỗi lệnh ghi bị chặn một dòng, đã làm phẳng.</summary>
        IReadOnlyList<string> TakePlanLines();
    }

    /// <summary>Bản <see cref="IChatPreviewSession"/> gọi hai hàm truyền vào (add-in: hai hàm của <c>PreviewGate</c>).</summary>
    public sealed class DelegateChatPreviewSession : IChatPreviewSession
    {
        private readonly Action<bool> _startChatTurn;
        private readonly Func<IReadOnlyList<string>> _takePlanLines;

        public DelegateChatPreviewSession(Action<bool> startChatTurn, Func<IReadOnlyList<string>> takePlanLines)
        {
            _startChatTurn = startChatTurn ?? throw new ArgumentNullException(nameof(startChatTurn));
            _takePlanLines = takePlanLines ?? throw new ArgumentNullException(nameof(takePlanLines));
        }

        public void StartChatTurn(bool preview) => _startChatTurn(preview);

        public IReadOnlyList<string> TakePlanLines() => _takePlanLines() ?? new string[0];
    }

    /// <summary>
    /// Đợt nâng cấp N10: báo cổng xem trước khi một lượt bắt đầu, theo cờ <see cref="ChatTurnRequest.Preview"/> của lượt. Add-in
    /// đặt lớp này BÊN TRONG <see cref="GuardedChatBackend"/> (<c>SafetyServices.Guard</c>): chưa đồng ý màn hình lần chạy đầu thì
    /// không tới đây, không gửi gì. Báo trước khi gửi gì tới Claude; báo lỗi thì lượt không chạy (chặt hơn, không lỏng hơn).
    /// Không tắt chế độ khi lượt xong: lệnh tới muộn của lượt xem trước vẫn bị chặn tới khi lượt sau bắt đầu.
    /// </summary>
    public sealed class PreviewChatBackend : IChatBackend
    {
        private readonly IChatBackend _inner;
        private readonly IChatPreviewSession _session;

        public PreviewChatBackend(IChatBackend inner, IChatPreviewSession session)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            _session = session ?? throw new ArgumentNullException(nameof(session));
        }

        public string ModeDescription => _inner.ModeDescription;

        public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            _session.StartChatTurn(request.Preview);
            return _inner.RunTurnAsync(request, sink, cancellationToken);
        }

        public void ResetConversation() => _inner.ResetConversation();
    }

    /// <summary>Đợt nâng cấp N10: con số khách gặp của chế độ "Xem trước" (số đề xuất, chờ chủ dự án duyệt; kế hoạch mục 6, số 42, 43).</summary>
    public static class PreviewLimits
    {
        /// <summary>Nút "Xem trước" mặc định tắt (Đ9).</summary>
        public const bool PreviewEnabledByDefault = false;

        /// <summary>Thẻ "Sẽ làm" hiện tối đa từng này dòng; còn lại ghi "… và N bước nữa".</summary>
        public const int MaxPreviewLines = 50;
    }
}
