using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using AIchatREVIT.Chat.History;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>
    /// Phần lịch sử trò chuyện theo từng file dự án của khung chat (đợt N7; lõi ở <see cref="ChatHistoryController"/>). Tách file
    /// để đợt N8 sửa song song phần khác của khung chat mà không chồng nhau.
    /// </summary>
    public sealed partial class ChatViewModel
    {
        private ChatHistoryController? _history;

        /// <summary>Lịch sử trò chuyện (DataContext của thanh "Lịch sử"); null khi không gắn.</summary>
        public ChatHistoryController? History => _history;

        public bool HasHistory => _history != null;

        /// <summary>Gắn lịch sử trò chuyện. Gắn một lần.</summary>
        public void AttachHistory(ChatHistoryController history)
        {
            if (history == null)
            {
                throw new ArgumentNullException(nameof(history));
            }

            if (_history != null)
            {
                throw new InvalidOperationException("Khung chat đã có lịch sử.");
            }

            _history = history;
            history.PropertyChanged += OnHistoryPropertyChanged; // đợt cải thiện UX: đổi file thì tính lại lời chào
            _settingsPanel.HistoryAttached(history);
            history.Conversations.PropertyChanged += OnConversationListChanged; // đợt UX 3 (ý 3)
            history.Attach(new HistorySurface(this));
            OnPropertyChanged(nameof(History));
            OnPropertyChanged(nameof(HasHistory));
            RefreshGreetingContext();
        }

        /// <summary>Phần khung chat mà lịch sử dùng: tin nhắn, trạng thái chạy, thay cuộc trò chuyện đang hiện.</summary>
        private sealed class HistorySurface : IHistoryChatSurface
        {
            private readonly ChatViewModel _owner;

            public HistorySurface(ChatViewModel owner)
            {
                _owner = owner;
                owner.PropertyChanged += OnOwnerPropertyChanged;
            }

            public event EventHandler? RunningChanged;

            public event EventHandler? UndoingChanged;

            public bool IsUndoing => _owner.IsUndoWorking;

            public ObservableCollection<ChatMessageViewModel> Messages => _owner.Messages;

            public bool IsRunning => _owner.IsRunning;

            public bool IsClosed => _owner._disposed;

            public DateTimeOffset MessageNow => _owner.MessageClock();

            public string WelcomeText => WelcomeLine(_owner._backend);

            public void ShowConversation(IReadOnlyList<ChatMessageViewModel> messages)
            {
                if (_owner._disposed)
                {
                    return; // Khung chat đã đóng. (Lịch sử chỉ gọi hàm này khi không có lượt đang chạy.)
                }

                string[] before = Said();
                _owner.Messages.Clear();
                _owner.HideContinueCard(); // đợt UX 2, đợt C (U12): thẻ "Tiếp tục việc dở" thuộc cuộc trò chuyện vừa rời đi
                // Bước NT: thẻ "Sẽ làm" thuộc cuộc trò chuyện (và file) vừa rời đi. Để lại thì "Làm thật" gửi kế hoạch của file trước
                // vào phiên Claude của file này, trong khi mô hình đang mở là file này.
                _owner.ClosePreviewCard();
                _owner.AddWelcome();
                foreach (ChatMessageViewModel message in messages)
                {
                    _owner.Messages.Add(message);
                }

                // Feedback F2: cuộc khác hiện lên thì file chờ gửi của cuộc cũ không đi theo (nạp lại đúng cuộc này thì giữ).
                if (!before.SequenceEqual(Said()))
                {
                    _owner.DropAttachmentsOfPreviousConversation();
                }

                _owner.StatusText = ChatTexts.StatusReady;
            }

            private string[] Said() =>
                _owner.Messages.Where(m => m.Role != ChatRole.System).Select(m => m.Role + "\n" + m.Text).ToArray();

            public void NewConversation() => _owner.NewConversation();

            public bool Confirm(string title, string message, string confirmText, string cancelText) =>
                _owner._prompts != null && _owner._prompts.Confirm(title, message, confirmText, cancelText); // không hỏi được thì không làm (bước gộp LV1)

            public void Post(Action action) => _owner._dispatcher.Post(action);

            private void OnOwnerPropertyChanged(object? sender, PropertyChangedEventArgs e)
            {
                if (e.PropertyName == nameof(IsRunning))
                {
                    RunningChanged?.Invoke(this, EventArgs.Empty);
                }
                else if (e.PropertyName == nameof(CanSend))
                {
                    UndoingChanged?.Invoke(this, EventArgs.Empty); // khung chat báo CanSend khi bắt đầu / xong hoàn tác
                }
            }
        }
    }
}
