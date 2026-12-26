using System;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>TM4: bảng "Dự án" và các thẻ của thư mục dự án. Không gửi gì cho trợ lý, không thêm vào cuộc trò chuyện.</summary>
    public sealed partial class ChatViewModel
    {
        /// <summary>Null khi không gắn được dự án: nút thư mục ẩn.</summary>
        public ProjectPanelViewModel? ProjectPanel { get; private set; }

        /// <summary>Máy được dùng tính năng dự án (quyền theo máy). Chưa gắn bảng Dự án thì giữ chữ như cũ.</summary>
        public bool ProjectFeatureAvailable => ProjectPanel?.IsAvailable ?? true;

        /// <summary>Dòng nhắc khi đang bật "Tự động": không nhắc việc đọc file dự án trên máy không được cấp.</summary>
        public string AutoReminderText => ProjectFeatureAvailable ? ChatTexts.AutoModeReminder : ChatTexts.AutoModeReminderNoProject;

        public void AttachProjects(ProjectPanelViewModel projects)
        {
            if (ProjectPanel != null)
            {
                throw new InvalidOperationException("Khung chat đã có bảng Dự án.");
            }

            ProjectPanel = projects ?? throw new ArgumentNullException(nameof(projects));
            projects.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(ProjectPanelViewModel.IsOpen) && projects.IsOpen)
                {
                    CloseOtherPanels(ChatPanel.Projects);
                }
                else if (e.PropertyName == nameof(ProjectPanelViewModel.IsAvailable))
                {
                    RefreshProjectTexts();
                }
            };
            OnPropertyChanged(nameof(ProjectPanel));
            RefreshProjectTexts();
        }

        private void RefreshProjectTexts()
        {
            _help?.ShowProjectLine(ProjectFeatureAvailable);
            OnPropertyChanged(nameof(ProjectFeatureAvailable));
            OnPropertyChanged(nameof(AutoReminderText));
        }
    }
}
