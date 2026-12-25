using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>Cửa sổ thẻ đang phải hiện gì.</summary>
    public enum CardDeskContent
    {
        None,

        /// <summary>Thẻ xác nhận, câu hỏi hay thông báo (<see cref="ApprovalCardViewModel"/>).</summary>
        Card,

        /// <summary>Thẻ "Sẽ làm" sau một lượt xem trước.</summary>
        Preview,
    }

    /// <summary>
    /// Feedback cụm 1 (F1, F3): thẻ xác nhận, câu hỏi, thông báo và thẻ "Sẽ làm" hiện ở cửa sổ riêng thay cho phía trên ô nhập. Thẻ hoàn tác
    /// không vào cửa sổ: nó ở lại khung chat (<see cref="ApprovalRequest.InChatPane"/>). Lớp này
    /// quyết định cửa sổ hiện gì và việc gì xảy ra khi khách đóng nó; không đổi luật nào của thẻ (chỉ nút trên thẻ đồng ý được). Đóng cửa sổ =
    /// "Không" / "Đóng" / "Thôi"; không hiện được cửa sổ = "Không". Cũng giữ cửa sổ báo cáo "những điều đã tự chọn". Không dính WPF.
    /// </summary>
    public sealed class CardDeskViewModel : ObservableObject
    {
        private static readonly string[] NoChoices = new string[0];

        private readonly ChatViewModel _chat;
        private readonly RelayCommand _openCommand;
        private readonly RelayCommand _showReportCommand;
        private ApprovalCardViewModel? _approval;
        private CardDeskContent _content;
        private IReadOnlyList<string> _report = NoChoices;
        private ChoiceLog? _log;

        internal CardDeskViewModel(ChatViewModel chat)
        {
            _chat = chat;
            _openCommand = new RelayCommand(() => ShowWindowRequested?.Invoke(this, EventArgs.Empty), () => IsWaiting);
            _showReportCommand = new RelayCommand(() => ReportRequested?.Invoke(this, EventArgs.Empty), () => HasReport);
            chat.PropertyChanged += OnChatChanged;
            chat.Messages.CollectionChanged += OnMessagesChanged;
        }

        /// <summary>Nội dung cửa sổ đổi (cả khi thẻ kế tiếp thay thẻ cũ thì <see cref="ApprovalCardViewModel"/> tự báo cho giao diện).</summary>
        public event EventHandler? ContentChanged;

        /// <summary>Khách bấm "Mở cửa sổ", hay vừa thử gửi tin lúc thẻ còn mở: đưa cửa sổ ra trước.</summary>
        public event EventHandler? ShowWindowRequested;

        /// <summary>Một thẻ hay câu hỏi bắt đầu chờ: nháy biểu tượng Revit; <c>true</c> là kèm tiếng báo (khách không tắt).</summary>
        public event Action<bool>? AttentionRequested;

        /// <summary>Mở cửa sổ báo cáo (hết lượt có điều tự chọn, hay khách bấm "Xem lại lựa chọn").</summary>
        public event EventHandler? ReportRequested;

        /// <summary>Báo cáo hết nghĩa (đổi cuộc trò chuyện): cửa sổ báo cáo đang mở phải đóng, không để trống.</summary>
        public event EventHandler? ReportCleared;

        public CardDeskContent Content => _content;

        /// <summary>Còn thẻ chờ khách: khung chat hiện dòng nhắc.</summary>
        public bool IsWaiting => _content != CardDeskContent.None;

        public RelayCommand OpenWindowCommand => _openCommand;

        public bool HasReport => _report.Count > 0;

        /// <summary>Những điều trợ lý tự chọn ở lượt gần nhất có tự chọn (chữ trơn, đã giới hạn ở lệnh).</summary>
        public IReadOnlyList<string> ReportLines => _report;

        public RelayCommand ShowReportCommand => _showReportCommand;

        /// <summary>Khung chat hiện dòng nhắc hay nút xem lại.</summary>
        public bool ShowBar => IsWaiting || HasReport;

        /// <summary>Gắn sổ ghi điều tự chọn (add-in).</summary>
        public void AttachChoices(ChoiceLog log) => _log = log ?? throw new ArgumentNullException(nameof(log));

        /// <summary>
        /// Khách đóng cửa sổ (nút X, Alt+F4, Esc): thẻ đang hiện là "Không" / "Đóng"; thẻ "Sẽ làm" là "Thôi". Không bao giờ là đồng ý.
        /// </summary>
        public void CloseRequested()
        {
            switch (_content)
            {
                case CardDeskContent.Card:
                    _approval?.Dismiss();
                    break;
                case CardDeskContent.Preview:
                    if (_chat.DismissPreviewCommand.CanExecute(null))
                    {
                        _chat.DismissPreviewCommand.Execute(null);
                    }

                    break;
            }
        }

        /// <summary>
        /// Cửa sổ bị Windows / Revit đóng, không phải khách đóng: thẻ là "Không" nhưng tính là chưa hỏi được.
        /// </summary>
        public void WindowLost()
        {
            if (_content == CardDeskContent.Card && _approval != null)
            {
                _approval.DeclineWindowCards(CardEnd.WindowClosedExternally);
            }
            else
            {
                CloseRequested();
            }
        }

        /// <summary>
        /// Không hiện được cửa sổ: mọi thẻ đang chờ là "Không" (không bao giờ tự đồng ý). Thẻ "Sẽ làm" không chạy gì khi không ai bấm
        /// nên được giữ; khách bấm "Mở cửa sổ" để thử lại.
        /// </summary>
        public void WindowFailed()
        {
            if (_content != CardDeskContent.Card || _approval == null)
            {
                return;
            }

            // Chỉ có một tin báo (không thẻ hỏi nào chờ): đưa chính tin đó vào khung chat để không mất; còn lại: câu "tính là Không".
            string line = _approval.ShowingOnlyNotice
                ? (_approval.Instruction + "\n" + _approval.Content).Trim()
                : ChatTexts.CardWindowFailed;
            _approval.DeclineWindowCards();
            _chat.AddCardWindowFailedLine(line);
        }

        internal void Watch(ApprovalCardViewModel approval)
        {
            if (_approval != null)
            {
                _approval.CardShown -= OnCardShown;
                _approval.Nudged -= OnNudged;
                _approval.PropertyChanged -= OnCardChanged;
            }

            _approval = approval;
            approval.CardShown += OnCardShown;
            approval.Nudged += OnNudged;
            approval.PropertyChanged += OnCardChanged;
            Refresh();
        }

        /// <param name="continues">Lượt tự làm tiếp của cùng tin: danh sách tự chọn gộp với lượt trước.</param>
        internal void TurnStarted(bool continues = false)
        {
            _carried = continues ? _lastTurnItems : NoChoices;
            _log?.OpenList();
        }

        private IReadOnlyList<string> _carried = NoChoices;
        private IReadOnlyList<string> _lastTurnItems = NoChoices;

        /// <summary>Số điều tự chọn của tin vừa đóng (gộp cả lượt nối; không phải của báo cáo đang giữ từ tin trước).</summary>
        internal int LastTurnChoiceCount => _lastTurnItems.Count;

        /// <summary>Lượt kết thúc (xong, Dừng, lỗi). <paramref name="showWindow"/> false khi khung chat đang đóng hẳn.</summary>
        internal void TurnEnded(bool showWindow)
        {
            IReadOnlyList<string> own = _log?.CloseList() ?? NoChoices;
            var items = new List<string>(_carried);
            items.AddRange(own);
            _lastTurnItems = items;
            if (!showWindow || own.Count == 0 && items.Count == 0)
            {
                return;
            }

            SetReport(items);
            if (own.Count == 0)
            {
                return; // chỉ còn điều của lượt trước, đã mở cửa sổ rồi
            }

            ReportRequested?.Invoke(this, EventArgs.Empty);
        }

        private void OnCardShown(object? sender, ApprovalRequest request)
        {
            Refresh();
            if (!request.IsNotice && !request.InChatPane)
            {
                AttentionRequested?.Invoke(_chat.Settings.AnswerSoundEnabled);
            }
        }

        private void OnCardChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ApprovalCardViewModel.IsOpen))
            {
                Refresh();
            }
        }

        // Mỗi lần thử làm việc khác (không chỉ lần đầu) cửa sổ lại ra trước.
        // Thẻ của khung chat (hoàn tác) đang chờ thì không kéo cửa sổ nào ra trước.
        private void OnNudged(object? sender, EventArgs e)
        {
            if (_approval?.ShowsInPane != true)
            {
                ShowWindowRequested?.Invoke(this, EventArgs.Empty);
            }
        }

        private void OnChatChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ChatViewModel.HasPreviewCard))
            {
                Refresh();
            }
        }

        private void OnMessagesChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.Action == NotifyCollectionChangedAction.Reset)
            {
                SetReport(NoChoices); // cuộc trò chuyện khác: báo cáo cũ hết nghĩa
                ReportCleared?.Invoke(this, EventArgs.Empty);
            }
        }

        private void SetReport(IReadOnlyList<string> items)
        {
            _report = items;
            OnPropertyChanged(nameof(ReportLines));
            OnPropertyChanged(nameof(HasReport));
            OnPropertyChanged(nameof(ShowBar));
            _showReportCommand.RaiseCanExecuteChanged();
        }

        private void Refresh()
        {
            CardDeskContent next = _approval?.ShowsInWindow == true ? CardDeskContent.Card
                : _chat.HasPreviewCard ? CardDeskContent.Preview
                : CardDeskContent.None;
            if (next == _content)
            {
                return;
            }

            _content = next;
            OnPropertyChanged(nameof(Content));
            OnPropertyChanged(nameof(IsWaiting));
            OnPropertyChanged(nameof(ShowBar));
            _openCommand.RaiseCanExecuteChanged();
            ContentChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
