using System;
using System.Collections.Specialized;
using System.ComponentModel;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Undo;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>
    /// Đợt LV1-HT (11/12/2026): nút Hoàn tác trong khung chat (<see cref="UndoController"/>, <c>Views/UndoBar.xaml</c>). Phần này chỉ nối bộ điều khiển
    /// với vòng đời của một lượt chat:
    /// <list type="bullet">
    /// <item>lượt bắt đầu / kết thúc thì báo bộ điều khiển (sổ bước đánh dấu bước nào của lượt nào; nút ẩn khi đang chạy lượt);</item>
    /// <item>đang hoàn tác thì Gửi tắt và không đổi cuộc trò chuyện; thẻ "Đồng ý / Hủy hoàn tác" là thẻ của <see cref="Approval"/>, nên tin khách gõ lúc
    /// thẻ mở KHÔNG gửi cho Claude, khung chat nhắc hoàn thành thẻ trước (cơ chế của <c>ChatViewModel.XacNhan.cs</c>);</item>
    /// <item>sau khi khách bấm Đồng ý, lượt kế tiếp báo cho Claude bằng một câu cố định rằng đã hoàn tác (<see cref="ChatTexts.UndoNoteForClaude"/>, do add-in viết);</item>
    /// <item>việc hoàn tác KHÔNG đi qua lệnh MCP, <c>ToolContext.Write</c> hay cổng an toàn: chỉ nút do khách bấm.</item>
    /// </list>
    /// </summary>
    public sealed partial class ChatViewModel
    {
        private UndoController? _undo;
        private bool _undoFeatureWanted;

        /// <summary>Nút Hoàn tác (add-in gắn bằng <see cref="AttachUndo"/>); null khi không gắn.</summary>
        public UndoController? Undo => _undo;

        public bool HasUndo => _undo != null;

        private bool IsUndoWorking => _undo?.IsWorking ?? false;

        /// <summary>
        /// Gắn nút Hoàn tác. Phải gắn SAU <see cref="AttachApproval"/> (thẻ xác nhận nằm trong khung chat); chưa có thẻ thì nút chỉ hướng dẫn Ctrl+Z.
        /// </summary>
        public void AttachUndo(UndoController undo)
        {
            if (_undo != null)
            {
                _undo.PropertyChanged -= OnUndoPropertyChanged;
                _undo.Notice -= OnUndoNotice;
                Messages.CollectionChanged -= OnMessagesChangedUndo;
            }

            _undo = undo ?? throw new ArgumentNullException(nameof(undo));
            undo.PropertyChanged += OnUndoPropertyChanged;
            undo.Notice += OnUndoNotice;
            Messages.CollectionChanged += OnMessagesChangedUndo;
            undo.AttachCard(_approval);
            undo.FeatureEnabled = _undoFeatureWanted;
            undo.SetChatBusy(IsRunning);
            OnPropertyChanged(nameof(Undo));
            OnPropertyChanged(nameof(HasUndo));
        }

        /// <summary>Công tắc "Nút Hoàn tác tự động" ở Cài đặt đổi (hoặc vừa đọc từ file).</summary>
        internal void SyncUndoFeature(bool enabled)
        {
            _undoFeatureWanted = enabled;
            if (_undo != null)
            {
                _undo.FeatureEnabled = enabled;
            }
        }

        private void OnUndoPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(UndoController.IsWorking))
            {
                OnPropertyChanged(nameof(CanSend));
                RefreshCommands();
            }
        }

        private void OnUndoNotice(string text, bool isError)
        {
            if (!_disposed)
            {
                Messages.Add(new ChatMessageViewModel(ChatRole.System, text, isError));
            }
        }

        /// <summary>"Cuộc trò chuyện mới" (hoặc đổi sang cuộc trò chuyện của file khác): không còn "việc vừa rồi" để hoàn tác.</summary>
        private void OnMessagesChangedUndo(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.Action == NotifyCollectionChangedAction.Reset)
            {
                _undo?.ForgetTurn();
            }
        }

        /// <summary>
        /// Đầu <see cref="StartTurn"/>: báo bộ điều khiển một lượt mới, và nếu khách vừa bấm Đồng ý ở thẻ hoàn tác thì thêm câu cố định báo cho Claude
        /// biết (mã phần tử cũ không còn đúng). Trả lời gửi Claude (đã có hoặc chưa có câu báo).
        /// </summary>
        private string UndoMarkTurnStart(string sent, out bool noteTaken)
        {
            noteTaken = false;
            UndoController? undo = _undo;
            if (undo == null)
            {
                return sent;
            }

            string? note = undo.TakeNoteForClaude();
            undo.MarkTurnStart();
            noteTaken = note != null;
            return note == null ? sent : note + "\n\n" + sent;
        }

        /// <summary>Lượt đã lấy câu báo hoàn tác nhưng không được gửi (bị chặn, Dừng sớm, lỗi): trả câu đó lại cho lượt kế tiếp (bước gộp LV1).</summary>
        private void RestoreUndoNote(TurnSink turn)
        {
            if (turn.UndoNoteTaken)
            {
                turn.UndoNoteTaken = false;
                _undo?.RestoreNoteForClaude();
            }
        }

        /// <summary>Khung chat đang hoàn tác: chưa nhận tin mới (nội dung ô nhập giữ nguyên). True nếu tin bị chặn.</summary>
        private bool BlockedByUndo()
        {
            if (!IsUndoWorking)
            {
                return false;
            }

            SetPromptNotice(ChatTexts.UndoWorking, false);
            return true;
        }
    }
}
