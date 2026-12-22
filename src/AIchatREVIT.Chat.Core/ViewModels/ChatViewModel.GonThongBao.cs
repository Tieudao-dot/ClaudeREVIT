using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Chat.Safety;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>
    /// Feedback F4 (22/12/2026): bớt thông báo lúc mới vào dùng. Ở đây là thẻ "Admin vừa thêm skill" thu thành một dòng, mỗi bộ skill
    /// mới (tên + bản nội dung) chỉ hiện một lần. Thẻ chỉ là lời nhắc: danh sách, xem và bật skill vẫn ở mục Skill vẽ, và skill Admin
    /// vẫn chỉ bật được sau khi khách đã xem (kho skill giữ, không đổi ở đây).
    /// </summary>
    public sealed partial class ChatViewModel
    {
        private readonly HashSet<string> _adminSeenBefore = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _adminDismissed = new HashSet<string>(StringComparer.Ordinal);
        private HashSet<string> _adminStored = new HashSet<string>(StringComparer.Ordinal); // đúng những gì đang nằm trong file
        private IFirstRunStore? _adminMemory;
        private bool _paneShown;

        /// <summary>Gắn nơi nhớ các skill Admin đã được nhắc. Không gắn thì chỉ nhớ tới khi đóng Revit.</summary>
        public void AttachAdminCardMemory(IFirstRunStore memory)
        {
            _adminMemory = memory ?? throw new ArgumentNullException(nameof(memory));
            try
            {
                _adminSeenBefore.UnionWith(memory.Load().Keys);
                _adminStored = new HashSet<string>(_adminSeenBefore, StringComparer.Ordinal);
            }
            catch (Exception)
            {
                // Không đọc được: nhắc thêm một lần.
            }

            SyncAdminCard();
            OnPropertyChanged(nameof(ShowAdminSkillCard));
        }

        /// <summary>
        /// Thẻ một dòng ở đầu khung chat: có skill Admin chờ xem mà máy chưa được nhắc lần nào, và mục Skill vẽ đang đóng. Chỉ hiện
        /// tên skill; nội dung chỉ xem trong hộp xem skill.
        /// </summary>
        public bool ShowAdminSkillCard => !_isSkillsPanelOpen && AdminWaiting.Any(k => !_adminSeenBefore.Contains(k) && !_adminDismissed.Contains(k));

        public string AdminSkillCardText => _skills == null || !_skills.HasAdminCard ? string.Empty : SkillTexts.AdminCardLine(_skills.AdminWaitingNames);

        private IReadOnlyList<string> AdminWaiting => _skills?.AdminWaitingKeys ?? (IReadOnlyList<string>)Array.Empty<string>();

        /// <summary>
        /// Khung chat ẩn hay hiện lại. Đang ẩn thì không tính là khách đã được nhắc: skill Admin tải về lúc đó vẫn được nhắc khi khung
        /// chat hiện lại, kể cả ở lần mở Revit sau.
        /// </summary>
        public void NotePaneVisibility(bool visible)
        {
            if (_disposed)
            {
                return;
            }

            if (visible)
            {
                NotePaneShown();
            }
            else
            {
                _paneShown = false;
                _greeting?.MarkHidden();
            }
        }

        private void NotePaneShown()
        {
            _paneShown = true;
            _greeting?.MarkShown();
            SyncAdminCard();
        }

        private void DismissAdminCard() => _adminDismissed.UnionWith(AdminWaiting);

        /// <summary>
        /// Khớp phần "đã nhắc" với bộ skill đang chờ rồi ghi nếu đổi. Skill đã xem hay đã bị gỡ rời khỏi danh sách (cả trong file):
        /// được gán lại thì phải xem lại (Đ9) nên cũng được nhắc lại.
        /// </summary>
        private void SyncAdminCard()
        {
            if (_adminMemory == null || _skills == null)
            {
                return;
            }

            var waiting = new HashSet<string>(AdminWaiting, StringComparer.Ordinal);
            _adminSeenBefore.IntersectWith(waiting);
            _adminDismissed.IntersectWith(waiting);
            var next = new HashSet<string>(_adminStored.Where(waiting.Contains), StringComparer.Ordinal);
            if (_paneShown && ShowAdminSkillCard)
            {
                next.UnionWith(waiting);
            }

            if (next.SetEquals(_adminStored))
            {
                return;
            }

            _adminStored = next;
            try
            {
                _adminMemory.Save(next.ToDictionary(k => k, k => 1, StringComparer.Ordinal));
            }
            catch (Exception)
            {
                // Không ghi được: lần mở Revit sau nhắc lại.
            }
        }
    }
}
