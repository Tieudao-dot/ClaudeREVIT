using System;
using System.ComponentModel;
using AIchatREVIT.Chat.Safety;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>
    /// Đợt LV1: thẻ xác nhận của cổng an toàn trong khung chat (<see cref="ApprovalCardViewModel"/>). Có thẻ đang mở thì khách phải bấm
    /// Đồng ý / Không trước: nút Gửi tắt, và tin khách gõ rồi gửi (Enter, "Làm thật", gợi ý, "Lưu cách vẽ") KHÔNG được gửi cho Claude, khung
    /// chat nhắc hoàn thành thẻ trước (nội dung ô nhập giữ nguyên). Dừng, cuộc trò chuyện mới, đóng khung chat: thẻ coi như "Không".
    /// </summary>
    public sealed partial class ChatViewModel
    {
        private ApprovalCardViewModel? _approval;

        /// <summary>Thẻ xác nhận (add-in gắn bằng <see cref="AttachApproval"/>); null khi không gắn.</summary>
        public ApprovalCardViewModel? Approval => _approval;

        public bool HasApproval => _approval != null;

        /// <summary>Có thẻ xác nhận đang chờ khách.</summary>
        public bool IsApprovalPending => _approval?.IsOpen ?? false;

        /// <summary>Gắn thẻ xác nhận (add-in: cùng đối tượng đã đưa cho <c>ApprovalBroker</c>).</summary>
        public void AttachApproval(ApprovalCardViewModel approval)
        {
            if (_approval != null)
            {
                _approval.PropertyChanged -= OnApprovalChanged;
            }

            _approval = approval ?? throw new ArgumentNullException(nameof(approval));
            approval.PropertyChanged += OnApprovalChanged;
            Desk.Watch(approval); // thẻ hiện ở cửa sổ riêng (feedback F1)
            OnPropertyChanged(nameof(Approval));
            OnPropertyChanged(nameof(HasApproval));
            OnApprovalOpenChanged();
        }

        private void OnApprovalChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ApprovalCardViewModel.IsOpen))
            {
                OnApprovalOpenChanged();
            }
        }

        private void OnApprovalOpenChanged()
        {
            OnPropertyChanged(nameof(IsApprovalPending));
            OnPropertyChanged(nameof(CanSend));
            RefreshCommands();
        }

        /// <summary>
        /// Khách muốn gửi tin mà còn thẻ đang mở: nhắc hoàn thành thẻ trước và báo "chưa gửi". Trả true nếu đang chờ thẻ (tin bị chặn).
        /// Mọi đường bắt đầu một lượt (<see cref="StartTurn"/>) đều qua đây.
        /// </summary>
        private bool BlockedByApproval()
        {
            if (!IsApprovalPending)
            {
                return false;
            }

            _approval!.Nudge();
            return true;
        }

        /// <summary>Dừng, cuộc trò chuyện mới, đóng khung chat: mọi thẻ coi như "Không".</summary>
        private void DeclineApprovals()
        {
            try
            {
                _approval?.DeclineAll();
            }
            catch (Exception)
            {
                // Thẻ lỗi không được làm Dừng hỏng; lệnh sẽ hết giờ và coi như Không.
            }
        }
    }
}
