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
        private IFirstRunStore? _adminMemory;
        private string _adminSavedSet = string.Empty;
        private bool _paneShown;

        /// <summary>Gắn nơi nhớ các skill Admin đã được nhắc. Không gắn thì chỉ nhớ tới khi đóng Revit.</summary>
        public void AttachAdminCardMemory(IFirstRunStore memory)
        {
            _adminMemory = memory ?? throw new ArgumentNullException(nameof(memory));
            try
            {
                _adminSeenBefore.UnionWith(memory.Load().Keys);
            }
            catch (Exception)
            {
                // Không đọc được: nhắc thêm một lần.
            }

            OnPropertyChanged(nameof(ShowAdminSkillCard));
            SaveAdminCardIfShown();
        }

        /// <summary>
        /// Thẻ một dòng ở đầu khung chat: có skill Admin chờ xem mà máy chưa được nhắc lần nào, và mục Skill vẽ đang đóng. Chỉ hiện
        /// tên skill; nội dung chỉ xem trong hộp xem skill.
        /// </summary>
        public bool ShowAdminSkillCard => !_isSkillsPanelOpen && AdminWaiting.Any(k => !_adminSeenBefore.Contains(k) && !_adminDismissed.Contains(k));

        public string AdminSkillCardText => _skills == null || !_skills.HasAdminCard ? string.Empty : SkillTexts.AdminCardLine(_skills.AdminWaitingNames);

        private IReadOnlyList<string> AdminWaiting => _skills?.AdminWaitingKeys ?? (IReadOnlyList<string>)Array.Empty<string>();

        private void NotePaneShown()
        {
            _paneShown = true;
            _greeting?.MarkShown();
            SaveAdminCardIfShown();
        }

        private void DismissAdminCard() => _adminDismissed.UnionWith(AdminWaiting);

        private void SaveAdminCardIfShown()
        {
            if (!_paneShown || _adminMemory == null || !ShowAdminSkillCard)
            {
                return;
            }

            // Chỉ giữ bộ đang chờ: skill đã xem hay đã gỡ rời khỏi file, gán lại thì được nhắc lại.
            Dictionary<string, int> waiting = AdminWaiting.Distinct(StringComparer.Ordinal).ToDictionary(k => k, k => 1, StringComparer.Ordinal);
            string set = string.Join("\n", waiting.Keys.OrderBy(k => k, StringComparer.Ordinal));
            if (set == _adminSavedSet)
            {
                return;
            }

            _adminSavedSet = set;
            try
            {
                _adminMemory.Save(waiting);
            }
            catch (Exception)
            {
                // Không ghi được: lần mở Revit sau nhắc lại.
            }
        }
    }
}
