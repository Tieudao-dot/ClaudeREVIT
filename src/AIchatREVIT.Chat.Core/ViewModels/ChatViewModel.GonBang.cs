using System;
using System.ComponentModel;
using AIchatREVIT.Chat.Mvvm;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>Năm "bảng" của khung chat chỉ mở một cái một lúc (đợt UX 3, ý 3).</summary>
    public enum ChatPanel
    {
        Help,
        Conversations,
        Skills,
        PromptLibrary,
        Projects,
    }

    /// <summary>
    /// Đợt UX 3, đợt B: một lúc một bảng (ý 3), khối "Bắt đầu nhanh" ở cuộc trò chuyện trống (ý 9), dòng gợi ý sau khi đã chat (ý 16).
    /// Không gửi gì cho Claude và không thêm tin nào vào cuộc trò chuyện.
    /// </summary>
    public sealed partial class ChatViewModel
    {
        private RelayCommand? _openHelpCommand;

        /// <summary>Khung chat cuộn tới khối "Bắt đầu nhanh" (nút "Mẫu câu" hay Trợ giúp trỏ về khối này).</summary>
        public event EventHandler? QuickStartRequested;

        private bool CanOfferPrompts =>
            !_disposed && !IsRunning && !IsInputLocked && InputText.Length == 0 && _pendingTable == null;

        /// <summary>Hiện khối "Bắt đầu nhanh" ở vùng tin nhắn: chưa có câu nào của khách và có thứ để đưa ra.</summary>
        public bool ShowQuickStart =>
            CanOfferPrompts && !_hasUserMessages && (_promptSuggestions.Count > 0 || HasPromptTemplates || HasSavedPrompts);

        /// <summary>Hiện dòng gợi ý trên ô nhập: đã chat rồi.</summary>
        public bool ShowSuggestionLine => CanOfferPrompts && _hasUserMessages && _promptSuggestions.Count > 0;

        public bool ShowQuickStartTemplates => ShowQuickStart && HasPromptTemplates;

        public bool ShowQuickStartSaved => ShowQuickStart && HasSavedPrompts;

        /// <summary>Câu mẫu trên ô nhập (nút "Mẫu câu"); khối "Bắt đầu nhanh" đang hiện thì câu mẫu nằm ở đó, không hiện hai nơi.</summary>
        public bool ShowPromptTemplatesInBar => ShowPromptTemplates && !ShowQuickStart;

        public bool ShowSavedPromptsInBar => ShowSavedPrompts && !ShowQuickStart;

        /// <summary>Nút "Xem trợ giúp" trong khối "Bắt đầu nhanh".</summary>
        public RelayCommand OpenHelpCommand => _openHelpCommand ?? (_openHelpCommand = new RelayCommand(() => Help.IsOpen = true));

        private void RequestQuickStart() => QuickStartRequested?.Invoke(this, EventArgs.Empty);

        private void CloseOtherPanels(ChatPanel keep)
        {
            if (keep != ChatPanel.Help && _help != null)
            {
                _help.IsOpen = false;
            }

            if (keep != ChatPanel.Conversations)
            {
                _history?.SwitchAwayFromList();
            }

            if (keep != ChatPanel.Skills)
            {
                IsSkillsPanelOpen = false;
            }

            if (keep != ChatPanel.PromptLibrary)
            {
                IsPromptLibraryOpen = false;
            }

            if (keep != ChatPanel.Projects && ProjectPanel != null)
            {
                ProjectPanel.IsOpen = false;
            }
        }

        private void OnHelpPanelChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(HelpViewModel.IsOpen) && _help != null && _help.IsOpen)
            {
                CloseOtherPanels(ChatPanel.Help);
            }
        }

        private void OnConversationListChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(AIchatREVIT.Chat.History.ConversationListViewModel.IsOpen) && _history != null && _history.IsListOpen)
            {
                CloseOtherPanels(ChatPanel.Conversations);
            }
        }

        private void RaiseQuickStartState()
        {
            // Khối "Bắt đầu nhanh" hiện lại (khách xoá ô nhập, cuộc trò chuyện mới…): câu mẫu đang mở trên ô nhập thôi, vì đã có trong khối.
            if (_promptLibraryOpen && ShowQuickStart)
            {
                _promptLibraryOpen = false;
                OnPropertyChanged(nameof(IsPromptLibraryOpen));
            }

            if (_help != null)
            {
                _help.PointsToQuickStart = ShowQuickStart;
            }

            OnPropertyChanged(nameof(ShowQuickStart));
            OnPropertyChanged(nameof(ShowSuggestionLine));
            OnPropertyChanged(nameof(ShowQuickStartTemplates));
            OnPropertyChanged(nameof(ShowQuickStartSaved));
            OnPropertyChanged(nameof(ShowPromptTemplatesInBar));
            OnPropertyChanged(nameof(ShowSavedPromptsInBar));
        }
    }
}
