using System;
using System.Collections.Generic;
using AIchatREVIT.Agent;
using AIchatREVIT.Tools.Core;
using System.Threading;
using AIchatREVIT.Chat.Mvvm;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>
    /// Đợt UX 2, đợt B (U1): xếp hàng tin nhắn khi Claude đang làm. Gõ và bấm Gửi (hoặc Enter) lúc đang chạy thì tin vào hàng chờ (tối đa
    /// <see cref="Ux2BLimits.QueueMaxMessages"/> tin), hiện nhãn "Sẽ gửi sau khi Claude xong: …" có nút Bỏ; lượt xong bình thường thì tự gửi.
    /// Dừng, lượt lỗi, cuộc trò chuyện mới, hay quá <see cref="Ux2BLimits.QueueExpiry"/> thì tin không tự gửi (Dừng / lỗi / quá hạn trả nội
    /// dung lại ô nhập để khách không mất chữ). Tin chờ đi cùng đường với tin thường (<see cref="StartTurn"/>): thẻ xác nhận, hoàn tác, khoá
    /// thiết bị vẫn áp dụng; hàng chờ không mở đường nào qua cổng an toàn hay thẻ xác nhận.
    /// </summary>
    public sealed partial class ChatViewModel
    {
        private RelayCommand? _queueCommand;
        private RelayCommand? _cancelQueuedCommand;
        private string? _queuedText;
        private DateTimeOffset _queuedAt;
        private IReadOnlyList<TurnAttachment> _queuedAttachments = Array.Empty<TurnAttachment>();
        private string _queuedDocument = string.Empty;
        private TurnDocument? _queuedTurnDocument;
        private bool _queuedAuto;
        private Timer? _queueTimer;

        /// <summary>Đồng hồ cho hạn của tin chờ (test thay bằng đồng hồ giả).</summary>
        internal Func<DateTimeOffset> QueueClock { get; set; } = () => DateTimeOffset.UtcNow;

        /// <summary>Hạn của tin chờ (test đổi cho ngắn).</summary>
        internal TimeSpan QueueExpiry { get; set; } = Ux2BLimits.QueueExpiry;

        public bool HasQueuedMessage => _queuedText != null;

        /// <summary>Chữ của nhãn "Sẽ gửi sau khi Claude xong: …".</summary>
        public string QueuedChipText => _queuedText == null ? string.Empty : ChatTexts.QueuedChip(Preview(_queuedText)) + (_queuedAttachments.Count > 0 ? ChatTexts.QueuedFiles(_queuedAttachments.Count) : string.Empty);

        /// <summary>Nội dung tin đang chờ (null nếu không có).</summary>
        internal string? QueuedText => _queuedText;

        /// <summary>Nút "Gửi sau": hiện khi Claude đang làm.</summary>
        public RelayCommand QueueCommand => _queueCommand ?? (_queueCommand = new RelayCommand(QueueFromInput, () => CanQueue));

        public RelayCommand CancelQueuedCommand => _cancelQueuedCommand ?? (_cancelQueuedCommand = new RelayCommand(CancelQueued, () => HasQueuedMessage));

        /// <summary>Xếp được tin vào hàng chờ: đang chạy, ô nhập có chữ, chưa có tin chờ, không bị thẻ / khoá / hoàn tác chặn.</summary>
        public bool CanQueue =>
            !_disposed && IsRunning && !IsInputLocked && !IsApprovalPending && !IsUndoWorking && !HasQueuedMessage && !IsReadingAttachments && !string.IsNullOrWhiteSpace(InputText);

        /// <summary>Hiện nút "Gửi sau" (đang chạy).</summary>
        public bool ShowQueueButton => !_disposed && IsRunning;

        private void QueueFromInput()
        {
            if (_disposed || !IsRunning || string.IsNullOrWhiteSpace(InputText))
            {
                return;
            }

            if (HasQueuedMessage)
            {
                SetPromptNotice(ChatTexts.QueueAlreadyFull, true);
                return;
            }

            if (IsInputLocked || IsApprovalPending || IsUndoWorking || IsReadingAttachments)
            {
                return;
            }

            _queuedText = InputText.Trim();
            _queuedSelectionContext = TakeSelectionContext(); // phần chọn tính tại lúc xếp hàng, không phải lúc gửi
            InputText = string.Empty;
            _queuedAttachments = TakeAttachments(); // feedback F2: file đi cùng tin chờ
            _queuedDocument = CurrentDocumentKey;
            _queuedAuto = IsAutoMode; // trạng thái lúc bấm gửi
            _queuedTurnDocument = CaptureDocument(); // file lúc bấm gửi, không phải lúc tin tự đi
            _queuedAt = QueueClock();
            StartQueueTimer();
            SetPromptNotice(string.Empty, false);
            RaiseQueueState();
        }

        private void CancelQueued()
        {
            if (!HasQueuedMessage)
            {
                return;
            }

            ReturnQueuedToInput(null);
        }

        /// <summary>Quá hạn: trả nội dung về ô nhập, báo một dòng. Hàm gọi từ bộ hẹn giờ (qua luồng giao diện) và từ test.</summary>
        internal void ExpireQueuedIfDue()
        {
            if (_disposed || _queuedText == null)
            {
                return;
            }

            if (QueueClock() - _queuedAt >= QueueExpiry)
            {
                ReturnQueuedToInput(ChatTexts.QueueExpired);
            }
        }

        /// <summary>Bỏ tin chờ và trả chữ về ô nhập (ô đang có chữ thì chữ cũ đứng trước một dòng trống). <paramref name="notice"/> null = không báo.</summary>
        private void ReturnQueuedToInput(string? notice)
        {
            string? text = _queuedText;
            if (text == null)
            {
                return;
            }

            IReadOnlyList<TurnAttachment> attachments = _queuedAttachments;
            string document = _queuedDocument;
            ClearQueue();
            InputText = InputText.Trim().Length == 0 ? text : text + "\n\n" + InputText;
            if (notice != null)
            {
                SetPromptNotice(notice, false);
            }

            RestoreAttachments(attachments, document); // feedback F2
        }

        /// <summary>Bỏ hẳn tin chờ, không trả lại (cuộc trò chuyện mới, đóng khung chat, hay đang gửi đi).</summary>
        private void ClearQueue()
        {
            Timer? timer = _queueTimer;
            _queueTimer = null;
            _queuedSelectionContext = null;
            _queuedAttachments = Array.Empty<TurnAttachment>();
            _queuedTurnDocument = null;
            timer?.Dispose();
            if (_queuedText != null)
            {
                _queuedText = null;
                RaiseQueueState();
            }
        }

        /// <summary>Lượt vừa xong bình thường: gửi tin chờ nếu còn gửi được, không thì trả về ô nhập.</summary>
        private void SendQueuedAfterTurn(bool previewTurn)
        {
            string? text = _queuedText;
            if (text == null)
            {
                return;
            }

            if (previewTurn)
            {
                // Lượt xem trước vừa xong: gửi tin chờ sẽ đóng thẻ "Sẽ làm" của lượt đó, khách mất kế hoạch. Trả chữ về ô nhập.
                ReturnQueuedToInput(ChatTexts.QueueNotSentAfterPreview);
                return;
            }

            if (_disposed || IsInputLocked || IsApprovalPending || IsUndoWorking)
            {
                ReturnQueuedToInput(ChatTexts.QueueNotSent);
                return;
            }

            if (_queuedAttachments.Count > 0 && !_queuedReady)
            {
                // Feedback F2: lịch sử đổi file (nếu đang chờ) chạy sau lượt, qua luồng giao diện; gửi tin có file sau việc đó để
                // không gửi file sang dự án khác.
                _queuedReady = true;
                _dispatcher.Post(() =>
                {
                    if (!_disposed && !IsRunning)
                    {
                        SyncAttachmentDocument();
                        SendQueuedAfterTurn(previewTurn);
                    }

                    _queuedReady = false;
                });
                return;
            }

            string? context = _queuedSelectionContext;
            IReadOnlyList<TurnAttachment> attachments = _queuedAttachments;
            TurnDocument? document = _queuedTurnDocument;
            bool auto = _queuedAuto;
            ClearQueue();
            _sendingAuto = auto;
            StartTurn(text, WithContext(context, _skills?.PrepareMessage(text) ?? text), null, attachments, document);
        }

        private bool _queuedReady;

        private void StartQueueTimer()
        {
            _queueTimer?.Dispose();
            TimeSpan due = QueueExpiry;
            _queueTimer = new Timer(_ =>
            {
                try
                {
                    _dispatcher.Post(ExpireQueuedIfDue);
                }
                catch (Exception)
                {
                    // Khung chat đã đóng: bỏ qua.
                }
            }, null, due, Timeout.InfiniteTimeSpan);
        }

        private void RaiseQueueState()
        {
            OnPropertyChanged(nameof(HasQueuedMessage));
            OnPropertyChanged(nameof(QueuedChipText));
            OnPropertyChanged(nameof(CanQueue));
            OnPropertyChanged(nameof(ShowQueueButton));
            _queueCommand?.RaiseCanExecuteChanged();
            _cancelQueuedCommand?.RaiseCanExecuteChanged();
            _sendCommand.RaiseCanExecuteChanged();
        }

        private static string Preview(string text)
        {
            string flat = text.Replace('\r', ' ').Replace('\n', ' ').Trim();
            return flat.Length <= 80 ? flat : flat.Substring(0, 80) + "…";
        }
    }
}
