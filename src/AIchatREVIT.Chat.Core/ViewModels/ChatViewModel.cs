using System;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat.Mvvm;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>
    /// View model của khung chat: danh sách tin nhắn, ô nhập, nút Gửi / Dừng, dòng trạng thái, chỗ dành cho mục
    /// "Skill vẽ". Không dính WPF hay Revit. Bên trả lời là <see cref="IChatBackend"/> (giai đoạn 1: trả lời giả).
    /// </summary>
    /// <remarks>
    /// Mọi thuộc tính và danh sách tin nhắn chỉ đổi trên luồng giao diện (qua <see cref="IUiDispatcher"/>).
    /// Bấm Dừng thì giao diện trở lại sẵn sàng ngay, không chờ bên trả lời; chữ tới muộn của lượt đã dừng bị bỏ qua.
    /// Lời gọi <see cref="IChatBackend.RunTurnAsync"/> không bao giờ chồng nhau: gửi câu mới ngay sau khi Dừng thì lượt
    /// mới chờ lượt cũ trả về hẳn rồi mới gọi bên trả lời (giai đoạn 2: không chạy hai claude.exe cùng một phiên).
    /// </remarks>
    public sealed class ChatViewModel : ObservableObject, IDisposable
    {
        private readonly IChatBackend _backend;
        private readonly IUiDispatcher _dispatcher;
        private readonly RelayCommand _sendCommand;
        private readonly RelayCommand _stopCommand;
        private readonly RelayCommand _primaryCommand;
        private readonly RelayCommand _newConversationCommand;
        private readonly RelayCommand _toggleSkillsCommand;

        private TurnSink? _turn;
        private CancellationTokenSource? _cancellation;
        private Task _backendIdle = Task.CompletedTask;
        private string _inputText = string.Empty;
        private bool _isRunning;
        private string _statusText = ChatTexts.StatusReady;
        private bool _isSkillsPanelOpen;
        private bool _disposed;

        public ChatViewModel(IChatBackend backend, IUiDispatcher dispatcher)
        {
            _backend = backend ?? throw new ArgumentNullException(nameof(backend));
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));

            _sendCommand = new RelayCommand(Send, () => CanSend);
            _stopCommand = new RelayCommand(Stop, () => IsRunning);
            _primaryCommand = new RelayCommand(() =>
            {
                if (IsRunning)
                {
                    Stop();
                }
                else
                {
                    Send();
                }
            }, () => IsRunning || CanSend);
            _newConversationCommand = new RelayCommand(NewConversation, () => !_disposed);
            _toggleSkillsCommand = new RelayCommand(() => IsSkillsPanelOpen = !IsSkillsPanelOpen);

            AddWelcome();
        }

        public ObservableCollection<ChatMessageViewModel> Messages { get; } = new ObservableCollection<ChatMessageViewModel>();

        /// <summary>Chữ trong ô nhập.</summary>
        public string InputText
        {
            get => _inputText;
            set
            {
                if (SetProperty(ref _inputText, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(CanSend));
                    RefreshCommands();
                }
            }
        }

        /// <summary>Đang chờ / đang hiện câu trả lời.</summary>
        public bool IsRunning
        {
            get => _isRunning;
            private set
            {
                if (SetProperty(ref _isRunning, value))
                {
                    OnPropertyChanged(nameof(CanSend));
                    OnPropertyChanged(nameof(PrimaryActionText));
                    OnPropertyChanged(nameof(PrimaryActionToolTip));
                    RefreshCommands();
                }
            }
        }

        public bool CanSend => !_disposed && !IsRunning && !string.IsNullOrWhiteSpace(InputText);

        /// <summary>Chữ trên nút chính: "Gửi", hoặc "Dừng" khi đang chạy.</summary>
        public string PrimaryActionText => IsRunning ? ChatTexts.Stop : ChatTexts.Send;

        public string PrimaryActionToolTip => IsRunning ? ChatTexts.StopToolTip : ChatTexts.SendToolTip;

        /// <summary>Dòng trạng thái dưới cùng.</summary>
        public string StatusText
        {
            get => _statusText;
            private set => SetProperty(ref _statusText, value ?? string.Empty);
        }

        /// <summary>Mô tả chế độ đang dùng (vd "Chế độ thử: …").</summary>
        public string ModeText => _backend.ModeDescription;

        /// <summary>Mục "Skill vẽ" đang mở (giai đoạn 1 chỉ có lời giới thiệu, giai đoạn 5 làm tính năng).</summary>
        public bool IsSkillsPanelOpen
        {
            get => _isSkillsPanelOpen;
            set => SetProperty(ref _isSkillsPanelOpen, value);
        }

        public string SkillsHeader => ChatTexts.SkillsHeader;

        public string SkillsPlaceholder => ChatTexts.SkillsPlaceholder;

        /// <summary>Enter trong ô nhập: gửi nếu được (không bao giờ dừng, để Enter không vô tình dừng câu trả lời).</summary>
        public RelayCommand SendCommand => _sendCommand;

        public RelayCommand StopCommand => _stopCommand;

        /// <summary>Nút chính: Gửi khi rảnh, Dừng khi đang chạy.</summary>
        public RelayCommand PrimaryCommand => _primaryCommand;

        public RelayCommand NewConversationCommand => _newConversationCommand;

        public RelayCommand ToggleSkillsCommand => _toggleSkillsCommand;

        /// <summary>Lượt đang chạy (để test chờ cho xong).</summary>
        internal Task CurrentTurn { get; private set; } = Task.CompletedTask;

        public void Send()
        {
            if (!CanSend)
            {
                return;
            }

            string text = InputText.Trim();
            InputText = string.Empty;

            Messages.Add(new ChatMessageViewModel(ChatRole.User, text));
            var answer = new ChatMessageViewModel(ChatRole.Assistant, string.Empty) { IsStreaming = true };
            Messages.Add(answer);

            var cancellation = new CancellationTokenSource();
            var turn = new TurnSink(this, answer);
            _cancellation = cancellation;
            _turn = turn;
            StatusText = ChatTexts.StatusRunning;
            IsRunning = true;

            Task previousBackend = _backendIdle;
            CurrentTurn = RunTurnAsync(turn, text, previousBackend, cancellation.Token);

            // Lượt sau chờ cả lượt này lẫn mọi lượt trước (lượt này có thể bị Dừng khi còn đang chờ lượt trước).
            // Lượt trước đã xong thì không giữ lại, để chuỗi chờ không dài ra theo số lượt.
            _backendIdle = previousBackend.IsCompleted ? CurrentTurn : Task.WhenAll(previousBackend, CurrentTurn);
        }

        public void Stop()
        {
            TurnSink? turn = _turn;
            if (turn == null)
            {
                return;
            }

            CancelBackend();
            EndTurn(turn);

            if (turn.Answer.Text.Length == 0)
            {
                Messages.Remove(turn.Answer);
                Messages.Add(new ChatMessageViewModel(ChatRole.System, ChatTexts.NoticeStoppedEmpty));
            }
            else
            {
                Messages.Add(new ChatMessageViewModel(ChatRole.System, ChatTexts.NoticeStopped));
            }

            StatusText = ChatTexts.StatusStopped;
        }

        public void NewConversation()
        {
            if (_disposed)
            {
                return;
            }

            if (_turn != null)
            {
                CancelBackend();
                EndTurn(_turn);
            }

            Messages.Clear();
            _backend.ResetConversation();
            AddWelcome();
            StatusText = ChatTexts.StatusReady;
        }

        /// <summary>Revit đóng: huỷ lượt đang chạy, không nhận thêm gì.</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            TurnSink? turn = _turn;
            if (turn != null)
            {
                CancelBackend();
                EndTurn(turn);
            }

            OnPropertyChanged(nameof(CanSend));
            RefreshCommands();
        }

        private async Task RunTurnAsync(TurnSink turn, string text, Task previousBackend, CancellationToken cancellationToken)
        {
            Exception? error = null;
            try
            {
                if (!previousBackend.IsCompleted)
                {
                    // Lượt trước đã bị Dừng nhưng bên trả lời chưa trả về: chờ, để hai lượt không chạy chồng nhau.
                    // Bấm Dừng lượt này trong lúc chờ thì thôi, không gọi bên trả lời nữa.
                    var stopped = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    using (cancellationToken.Register(() => stopped.TrySetResult(true)))
                    {
                        await Task.WhenAny(previousBackend, stopped.Task).ConfigureAwait(false);
                    }

                    if (cancellationToken.IsCancellationRequested)
                    {
                        return;
                    }
                }

                // Chạy ngoài luồng giao diện: bên trả lời (giai đoạn 2: chạy claude.exe) không được làm đơ Revit.
                await Task.Run(() => _backend.RunTurnAsync(new ChatTurnRequest(text), turn, cancellationToken), cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Người dùng bấm Dừng: Stop() đã cập nhật giao diện.
                return;
            }
            catch (Exception ex)
            {
                error = ex;
            }

            _dispatcher.Post(() => FinishTurn(turn, error));
        }

        private void FinishTurn(TurnSink turn, Exception? error)
        {
            if (!ReferenceEquals(turn, _turn))
            {
                return; // Lượt đã bị dừng hoặc khung chat đã đóng.
            }

            EndTurn(turn);
            if (turn.Answer.Text.Length == 0)
            {
                Messages.Remove(turn.Answer);
            }

            if (error == null)
            {
                StatusText = ChatTexts.StatusReady;
                return;
            }

            string message = error is ChatBackendException
                ? ChatTexts.NoticeErrorPrefix + error.Message
                : ChatTexts.NoticeUnexpectedError + error.GetType().Name + ": " + error.Message;
            Messages.Add(new ChatMessageViewModel(ChatRole.System, message, isError: true));
            StatusText = ChatTexts.StatusError;
        }

        private void EndTurn(TurnSink turn)
        {
            turn.Answer.IsStreaming = false;
            _turn = null;
            _cancellation = null;
            IsRunning = false;
        }

        private void CancelBackend()
        {
            CancellationTokenSource? cancellation = _cancellation;
            _cancellation = null;
            try
            {
                cancellation?.Cancel();
            }
            catch (AggregateException)
            {
                // Lỗi trong hàm đăng ký huỷ của bên trả lời: bỏ qua, giao diện vẫn dừng.
            }
        }

        private void AddWelcome()
        {
            Messages.Add(new ChatMessageViewModel(ChatRole.System, _backend.ModeDescription + "."));
        }

        private void RefreshCommands()
        {
            _sendCommand.RaiseCanExecuteChanged();
            _stopCommand.RaiseCanExecuteChanged();
            _primaryCommand.RaiseCanExecuteChanged();
            _newConversationCommand.RaiseCanExecuteChanged();
        }

        /// <summary>Nhận kết quả của một lượt từ bên trả lời (luồng bất kỳ) và chuyển về luồng giao diện.</summary>
        private sealed class TurnSink : IChatTurnSink
        {
            private readonly ChatViewModel _owner;

            public TurnSink(ChatViewModel owner, ChatMessageViewModel answer)
            {
                _owner = owner;
                Answer = answer;
            }

            public ChatMessageViewModel Answer { get; }

            public void AppendText(string delta)
            {
                Post(() => Answer.Append(delta));
            }

            public void ReportStatus(string status)
            {
                Post(() => _owner.StatusText = status);
            }

            public void ReportNotice(string text)
            {
                Post(() =>
                {
                    int index = _owner.Messages.IndexOf(Answer);
                    var notice = new ChatMessageViewModel(ChatRole.System, text);
                    if (index >= 0 && Answer.Text.Length == 0)
                    {
                        _owner.Messages.Insert(index, notice);
                    }
                    else
                    {
                        _owner.Messages.Add(notice);
                    }
                });
            }

            private void Post(Action action)
            {
                _owner._dispatcher.Post(() =>
                {
                    // Chữ tới muộn của lượt đã dừng, hoặc sau khi khung chat đóng: bỏ qua.
                    if (ReferenceEquals(_owner._turn, this))
                    {
                        action();
                    }
                });
            }
        }
    }
}
