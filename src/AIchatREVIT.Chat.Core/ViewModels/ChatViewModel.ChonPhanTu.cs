using System;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Selection;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>
    /// Đợt UX 2, đợt B (U2): nhãn "Đang chọn N phần tử" trên ô nhập. Chủ dự án chốt (15/12/2026): mặc định KHÔNG gửi phần chọn cho Claude; khách bấm vào
    /// nhãn thì CHỈ tin sắp gửi mới kèm một câu bối cảnh do chính add-in viết (<see cref="ChatTexts.SelectionContextForClaude"/>), gồm tối đa
    /// <see cref="Ux2BLimits.SelectionMaxIds"/> mã phần tử (quá thì chỉ số lượng). Gửi xong thì nhãn tự trở về trạng thái không gửi. Bối cảnh
    /// chỉ chứa số và mã phần tử của mô hình, không có chữ từ máy chủ hay từ khách.
    /// </summary>
    public sealed partial class ChatViewModel
    {
        private ISelectionSource? _selection;
        private bool _useSelection;
        private RelayCommand? _toggleSelectionCommand;
        private string? _queuedSelectionContext;

        public bool HasSelectionSource => _selection != null;

        /// <summary>Có phần đang chọn để hiện nhãn.</summary>
        public bool ShowSelectionChip => !_disposed && _selection != null && _selection.Current.Count > 0;

        /// <summary>Khách đã bấm nhãn: tin sắp gửi sẽ kèm phần chọn.</summary>
        public bool UseSelectionForNextMessage => _useSelection && ShowSelectionChip;

        public string SelectionChipText
        {
            get
            {
                SelectionSnapshot snapshot = _selection?.Current ?? SelectionSnapshot.Empty;
                return _useSelection ? ChatTexts.SelectionChipOn(snapshot.Describe()) : ChatTexts.SelectionChipOff(snapshot.Describe());
            }
        }

        public string SelectionChipToolTip => ChatTexts.SelectionChipToolTip;

        public RelayCommand ToggleSelectionCommand => _toggleSelectionCommand ?? (_toggleSelectionCommand = new RelayCommand(ToggleSelection, () => ShowSelectionChip));

        /// <summary>Gắn nguồn phần chọn (add-in thật). Khung chat đóng thì thôi nghe.</summary>
        public void AttachSelection(ISelectionSource source)
        {
            if (_selection != null)
            {
                _selection.Changed -= OnSelectionChanged;
            }

            _selection = source ?? throw new ArgumentNullException(nameof(source));
            source.Changed += OnSelectionChanged;
            RaiseSelectionState();
            RefreshSelectionSuggestions();
        }

        private void ToggleSelection()
        {
            if (!ShowSelectionChip)
            {
                return;
            }

            _useSelection = !_useSelection;
            RaiseSelectionState();
        }

        private void OnSelectionChanged(object? sender, EventArgs e)
        {
            _dispatcher.Post(() =>
            {
                if (_disposed)
                {
                    return;
                }

                if (_selection == null || _selection.Current.Count == 0)
                {
                    _useSelection = false; // bỏ chọn hết thì nhãn về trạng thái mặc định
                }

                RaiseSelectionState();
                RefreshSelectionSuggestions();
            });
        }

        private void RaiseSelectionState()
        {
            OnPropertyChanged(nameof(ShowSelectionChip));
            OnPropertyChanged(nameof(UseSelectionForNextMessage));
            OnPropertyChanged(nameof(SelectionChipText));
            _toggleSelectionCommand?.RaiseCanExecuteChanged();
        }

        /// <summary>
        /// Lấy câu bối cảnh phần chọn cho một tin sắp gửi (và đưa nhãn về trạng thái không gửi); null nếu khách không bấm nhãn hay không còn gì được chọn.
        /// </summary>
        private string? TakeSelectionContext()
        {
            if (!UseSelectionForNextMessage)
            {
                return null;
            }

            SelectionSnapshot snapshot = _selection!.Current;
            _useSelection = false;
            RaiseSelectionState();
            return ChatTexts.SelectionContextForClaude(snapshot.Count, snapshot.Ids, snapshot.Describe());
        }

        /// <summary>Đợt B (U2): câu gợi ý đổi theo phần đang chọn (chỉ là chữ điền vào ô nhập, không gửi gì).</summary>
        private System.Collections.Generic.IEnumerable<string> SelectionSuggestions()
        {
            SelectionSnapshot snapshot = _selection?.Current ?? SelectionSnapshot.Empty;
            if (snapshot.Count == 0)
            {
                return new string[0];
            }

            return snapshot.HasWalls
                ? new[] { ChatTexts.SuggestSelectionWallHeight, ChatTexts.SuggestSelectionWhat }
                : new[] { ChatTexts.SuggestSelectionWhat };
        }

        private string SelectionSuggestionKey()
        {
            SelectionSnapshot snapshot = _selection?.Current ?? SelectionSnapshot.Empty;
            return snapshot.Count == 0 ? string.Empty : (snapshot.HasWalls ? "w" : "x");
        }

        private void RefreshSelectionSuggestions() => RefreshPromptSuggestions();

        private static string WithContext(string? context, string sent) => context == null ? sent : context + "\n\n" + sent;
    }
}
