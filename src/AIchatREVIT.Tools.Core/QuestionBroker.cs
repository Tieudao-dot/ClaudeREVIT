using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Feedback F3: đưa câu hỏi của trợ lý (lệnh <c>ask_user</c>) lên cùng nơi hiện thẻ xác nhận. Tách khỏi <see cref="ApprovalBroker"/>:
    /// câu trả lời ở đây chỉ là chữ gửi lại cho trợ lý, KHÔNG là đồng ý cho bất kỳ lệnh nào; không có đường nào từ đây tới cổng an toàn.
    /// Chạy trên luồng nền của MCP server: không đụng luồng chính của Revit, không chặn nó. Chờ tối đa
    /// <see cref="SafetyLimits.ApprovalAnswerTimeout"/> (ngắn hơn hạn Claude Code chờ một lệnh, <see cref="ToolLimits.ClaudeToolTimeout"/>).
    /// </summary>
    public sealed class QuestionBroker
    {
        private readonly TimeSpan _timeout;
        private readonly string _closeText;
        private readonly object _sync = new object();
        private IApprovalSurface? _surface;

        /// <param name="closeText">Chữ nút đóng mà không trả lời (khung chat giữ chữ này).</param>
        public QuestionBroker(string closeText, TimeSpan? timeout = null)
        {
            _closeText = closeText ?? throw new ArgumentNullException(nameof(closeText));
            _timeout = timeout ?? SafetyLimits.ApprovalAnswerTimeout;
            if (_timeout <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(timeout));
            }
        }

        /// <summary>Gắn nơi hiện câu hỏi; null là gỡ.</summary>
        public void Attach(IApprovalSurface? surface)
        {
            lock (_sync)
            {
                _surface = surface;
            }
        }

        /// <summary>
        /// Hỏi và chờ. Trả số thứ tự lựa chọn (0…n-1), hoặc -1 khi không có câu trả lời: hết giờ, khách đóng, Dừng, không hiện được,
        /// yêu cầu bị huỷ, lỗi.
        /// </summary>
        public async Task<int> AskAsync(string question, IReadOnlyList<string> options, CancellationToken cancellation)
        {
            if (question == null)
            {
                throw new ArgumentNullException(nameof(question));
            }

            if (options == null || options.Count == 0)
            {
                throw new ArgumentException("A question needs options.", nameof(options));
            }

            IApprovalSurface? surface;
            lock (_sync)
            {
                surface = _surface;
            }

            if (surface == null || cancellation.IsCancellationRequested)
            {
                return -1;
            }

            int declinedAll = (surface as IApprovalDismissals)?.DeclinedAllCount ?? 0;
            var choices = new List<string>(options) { _closeText };
            var request = new ApprovalRequest(string.Empty, question, string.Empty, new string[0], choices, declineIndex: choices.Count - 1, isQuestion: true);
            using (var cancel = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
            {
                cancel.CancelAfter(_timeout);
                try
                {
                    Task<ApprovalResponse>? answer = surface.Present(request, cancel.Token);
                    if (answer == null)
                    {
                        return -1;
                    }

                    // Dừng rơi vào khe ngay trước Present thì câu hỏi không có trong hàng đã bị gạt: gỡ nó, không chờ (xem ApprovalBroker).
                    if (((surface as IApprovalDismissals)?.DeclinedAllCount ?? 0) != declinedAll)
                    {
                        cancel.Cancel();
                        return -1;
                    }

                    ApprovalResponse response = await answer.ConfigureAwait(false);
                    return response != null && response.Choice >= 0 && response.Choice < options.Count ? response.Choice : -1;
                }
                catch (Exception)
                {
                    return -1;
                }
            }
        }
    }
}
