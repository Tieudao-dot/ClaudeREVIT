using AIchatREVIT.Agent;
using AIchatREVIT.Chat.Mvvm;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>
    /// Đợt UX 2, đợt C (U12): lượt vừa lỗi vì hết hạn mức thì hiện thẻ với nút "Tiếp tục việc dở". Nút gửi lại đúng một câu cố định
    /// (<see cref="ChatTexts.ContinueMessage"/>) vào cùng cuộc trò chuyện, qua đúng đường của tin thường (<c>StartTurn</c>): vẫn qua cổng an toàn,
    /// xác nhận, xem trước; không có đường nào khác tới Claude. Giờ hạn mức mở lại đã nằm trong câu báo lỗi (nếu luồng JSON có giờ).
    /// Thẻ chỉ hiện sau lỗi loại <see cref="ChatFailureKind.UsageLimit"/>; mất khi gửi tin mới, cuộc trò chuyện mới, đổi file, hay bấm Để sau.
    /// </summary>
    public sealed partial class ChatViewModel
    {
        private bool _continueOffered;
        private RelayCommand? _continueCommand;
        private RelayCommand? _continueDismissCommand;

        public bool HasContinueCard => _continueOffered;

        public RelayCommand ContinueCommand => _continueCommand ?? (_continueCommand = new RelayCommand(ContinueAfterLimit, () => _continueOffered && CanSendNow()));

        public RelayCommand ContinueDismissCommand => _continueDismissCommand ?? (_continueDismissCommand = new RelayCommand(HideContinueCard));

        private void OfferContinue(ChatFailureKind kind)
        {
            if (kind == ChatFailureKind.UsageLimit && !_disposed)
            {
                SetContinueOffered(true);
            }
        }

        private void HideContinueCard() => SetContinueOffered(false);

        private void SetContinueOffered(bool value)
        {
            if (_continueOffered == value)
            {
                return;
            }

            _continueOffered = value;
            OnPropertyChanged(nameof(HasContinueCard));
            ContinueCommand.RaiseCanExecuteChanged();
        }

        private void ContinueAfterLimit()
        {
            if (!_continueOffered || !CanSendNow())
            {
                return;
            }

            StartTurn(ChatTexts.ContinueMessage, ChatTexts.ContinueMessage, null, null, _lastTurnDocument?.FollowUp() ?? CaptureDocument());
        }
    }
}
