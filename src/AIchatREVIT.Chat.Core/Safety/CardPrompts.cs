using System;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Chat.Safety
{
    /// <summary>
    /// Đợt LV1-TB (chủ dự án dặn 11/12/2026: mọi thông báo và hỏi xác nhận của add-in nằm trong khung chat, không hiện cửa sổ ngoài): hỏi
    /// xác nhận (<see cref="Confirm"/>: xoá skill, đăng xuất, xoá lịch sử…) và báo tin (<see cref="Notify"/>) bằng THẺ của khung chat
    /// (<see cref="ApprovalCardViewModel"/>), cùng kiểu và cùng hàng đợi với thẻ của cổng an toàn. Thẻ xác nhận có hai nút (nút "Không" là
    /// mặc định); thẻ thông báo có một nút "Đóng".
    /// <list type="bullet">
    /// <item>Chỉ nút trên thẻ trả lời được. Hết giờ (<see cref="SafetyLimits.ApprovalAnswerTimeout"/>), khung chat đóng, Dừng, chưa gắn khung
    /// chat, lỗi: coi như "Không", không bao giờ tự đồng ý.</item>
    /// <item>Còn thẻ khác đang mở thì hỏi xác nhận mới bị từ chối ngay (là "Không") và thẻ cũ nhắc khách hoàn thành nó trước: mỗi lúc một
    /// việc cần khách trả lời. Thông báo thì xếp hàng sau thẻ đang mở.</item>
    /// <item>Không chạy trên luồng nền: <see cref="Confirm"/> chờ bằng <see cref="IApprovalWaiter"/> (add-in: bơm tin nhắn của luồng giao diện).</item>
    /// </list>
    /// </summary>
    public sealed class CardPrompts : IChatPrompts
    {
        private readonly object _sync = new object();
        private readonly TimeSpan _timeout;
        private ApprovalCardViewModel? _card;
        private IApprovalWaiter _waiter;

        public CardPrompts(IApprovalWaiter? waiter = null, TimeSpan? timeout = null)
        {
            _timeout = timeout ?? SafetyLimits.ApprovalAnswerTimeout;
            if (_timeout <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(timeout));
            }

            _waiter = waiter ?? new BlockingApprovalWaiter();
        }

        /// <summary>Gắn nơi hiện thẻ (khung chat) và cách chờ. Gọi với null để gỡ (khung chat đóng).</summary>
        public void Attach(ApprovalCardViewModel? card, IApprovalWaiter? waiter = null)
        {
            lock (_sync)
            {
                _card = card;
                if (waiter != null)
                {
                    _waiter = waiter;
                }
            }
        }

        /// <summary>Có khung chat để hiện thẻ không.</summary>
        public bool IsAttached
        {
            get
            {
                lock (_sync)
                {
                    return _card != null;
                }
            }
        }

        /// <summary>Còn thẻ chưa xong trong khung chat (kể cả thẻ của cổng an toàn).</summary>
        public bool HasOpenCard
        {
            get
            {
                ApprovalCardViewModel? card;
                lock (_sync)
                {
                    card = _card;
                }

                return card != null && card.HasPendingCard;
            }
        }

        /// <summary>Khách thử làm việc khác lúc thẻ còn mở: thẻ nhắc hoàn thành nó trước.</summary>
        public void NudgeOpenCard()
        {
            ApprovalCardViewModel? card;
            lock (_sync)
            {
                card = _card;
            }

            card?.Nudge();
        }

        /// <summary>
        /// Hỏi xác nhận. True chỉ khi khách bấm nút đồng ý. Không có khung chat, còn thẻ khác đang mở, hết giờ, lỗi: false.
        /// </summary>
        public bool Confirm(string title, string message, string confirmText, string cancelText)
        {
            ApprovalCardViewModel? card;
            IApprovalWaiter waiter;
            lock (_sync)
            {
                card = _card;
                waiter = _waiter;
            }

            if (card == null)
            {
                return false;
            }

            if (card.HasPendingCard)
            {
                card.Nudge(); // hoàn thành thẻ đang mở trước; việc vừa bấm chưa làm
                return false;
            }

            var request = new ApprovalRequest(string.Empty, title ?? string.Empty, message ?? string.Empty, new string[0],
                new[] { confirmText, cancelText }, declineIndex: 1);
            using (var cancel = new CancellationTokenSource())
            {
                Task<ApprovalResponse>? answer;
                try
                {
                    answer = card.Present(request, cancel.Token);
                }
                catch (Exception)
                {
                    return false;
                }

                if (answer == null)
                {
                    return false;
                }

                bool done;
                try
                {
                    done = waiter.Wait(answer, _timeout);
                }
                catch (Exception)
                {
                    done = false;
                }

                if (!done)
                {
                    try
                    {
                        cancel.Cancel(); // gỡ thẻ khỏi khung chat
                    }
                    catch (AggregateException)
                    {
                    }

                    return false;
                }

                try
                {
                    return answer.Result.Choice == 0;
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        /// <summary>
        /// Báo tin bằng thẻ một nút "Đóng", không chờ (xếp hàng sau thẻ đang mở). Trả false nếu không hiện được (chưa gắn khung chat hay
        /// khung đã đóng): nơi gọi tự quyết (nút ribbon dùng hộp của Revit khi khung chat chưa mở được).
        /// </summary>
        public bool Notify(string title, string message)
        {
            ApprovalCardViewModel? card;
            lock (_sync)
            {
                card = _card;
            }

            if (card == null)
            {
                return false;
            }

            var request = new ApprovalRequest(string.Empty, title ?? string.Empty, message ?? string.Empty, new string[0],
                new[] { ChatTexts.NoticeClose }, declineIndex: 0, isNotice: true);
            try
            {
                return card.Present(request, CancellationToken.None) != null;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
