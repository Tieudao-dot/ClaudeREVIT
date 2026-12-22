using System;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>TM4: bảng "Dự án" và các thẻ của thư mục dự án. Không gửi gì cho trợ lý, không thêm vào cuộc trò chuyện.</summary>
    public sealed partial class ChatViewModel
    {
        /// <summary>Null khi không gắn được dự án: nút thư mục ẩn.</summary>
        public ProjectPanelViewModel? ProjectPanel { get; private set; }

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
            };
            OnPropertyChanged(nameof(ProjectPanel));
        }
    }
}
