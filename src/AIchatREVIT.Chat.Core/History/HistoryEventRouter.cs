using System;
using System.Collections.Generic;

namespace AIchatREVIT.Chat.History
{
    /// <summary>
    /// Phần quyết định của lịch sử trước sự kiện Revit (lỗi F5, S3 và S4), tách khỏi Revit API để test được: nhớ điều đã đọc về từng
    /// tài liệu, không để một lần đọc hụt hạ danh tính đã biết, báo cho <see cref="ChatHistoryController"/> khi danh tính đổi.
    /// <c>HistoryHost</c> (add-in) chỉ đọc tài liệu rồi gọi sang đây. Gọi trên luồng chính của Revit.
    /// </summary>
    public sealed class HistoryEventRouter
    {
        private readonly Dictionary<string, DocumentFacts> _known = new Dictionary<string, DocumentFacts>(StringComparer.Ordinal);
        private readonly DocumentCloseTracker _closing = new DocumentCloseTracker();
        private ChatHistoryController? _controller;
        private ProjectIdentity? _lastActive;

        private readonly HistoryJournal? _journal;

        public HistoryEventRouter(HistoryJournal? journal = null) => _journal = journal;

        /// <summary>
        /// File đang xem đổi (hay đổi danh tính); null khi file đang xem đã đóng. Cho phần thư mục dự án, dùng chung danh tính với
        /// lịch sử. Người nghe lỗi thì lịch sử vẫn chạy.
        /// </summary>
        public event Action<ProjectIdentity?>? ActiveFileChanged;

        /// <summary>"Lưu thành" xong: danh tính cũ và mới của một tài liệu đã xem (phát sau khi lịch sử đã đi theo).</summary>
        public event Action<ProjectIdentity, ProjectIdentity>? SavedAs;

        /// <summary>Khung chat vừa dựng: chuyển tới file đang xem.</summary>
        public void Attach(ChatHistoryController controller)
        {
            _controller = controller ?? throw new ArgumentNullException(nameof(controller));
            if (_lastActive != null)
            {
                controller.ActivateDocument(_lastActive);
            }
        }

        /// <summary>Khách mở / chọn một view: chỗ duy nhất khung chat đổi sang file khác.</summary>
        public void ViewActivated(DocumentFacts facts)
        {
            ProjectIdentity identity = Read(facts, savedAs: false, out bool changed);
            _lastActive = identity;
            _journal?.Changed("view|" + identity.RuntimeKey, "ViewActivated", HistoryJournal.Describe(identity));
            RaiseActive(identity);
            if (changed)
            {
                _controller?.DocumentIdentityDiscovered(identity);
            }

            _controller?.ActivateDocument(identity);
        }

        /// <summary>
        /// <c>DocumentOpened</c> chạy cả với file link và file add-in khác mở ngầm: chỉ để ý tài liệu đã xem, không đổi khung chat,
        /// không nhớ tài liệu lạ.
        /// </summary>
        public void DocumentOpened(DocumentFacts facts)
        {
            bool known = _known.ContainsKey(facts.RuntimeKey);
            Reread(facts);
            ProjectIdentity identity = ProjectIdentity.From(known ? _known[facts.RuntimeKey] : facts);
            _journal?.Changed("opened|" + facts.RuntimeKey, "DocumentOpened", HistoryJournal.Describe(identity) + " | seen=" + (known ? "yes" : "no"));
        }

        /// <summary>Sự kiện mà Revit không báo thành công: chỉ ghi nhật ký.</summary>
        public void Ignored(string eventName, string status) => _journal?.Always(eventName, "status=" + status);

        /// <summary><c>DocumentSaved</c> (<paramref name="savedAs"/> false) hay <c>DocumentSavedAs</c> thành công.</summary>
        public void DocumentSaved(DocumentFacts facts, bool savedAs)
        {
            ProjectIdentity? before = _known.TryGetValue(facts.RuntimeKey, out DocumentFacts? old) ? ProjectIdentity.From(old) : null;
            ProjectIdentity identity = Read(facts, savedAs, out _);
            Follow(identity);
            _journal?.Always(savedAs ? "DocumentSavedAs" : "DocumentSaved", "status=Succeeded | " + HistoryJournal.Describe(identity));
            _controller?.DocumentIdentityChanged(identity);
            if (savedAs && before != null)
            {
                Raise("SavedAs", () => SavedAs?.Invoke(before, identity));
            }
        }

        /// <summary>Đọc lại danh tính lần cuối (còn đọc được tài liệu) rồi ghi nhớ việc đóng; việc đóng còn có thể bị huỷ.</summary>
        public void DocumentClosing(int documentId, DocumentFacts facts)
        {
            Reread(facts);
            _closing.Closing(documentId, facts.RuntimeKey);
            ProjectIdentity identity = ProjectIdentity.From(_known.TryGetValue(facts.RuntimeKey, out DocumentFacts? seen) ? seen : facts);
            _journal?.Always("DocumentClosing", HistoryJournal.Describe(identity) + " | seen=" + (seen != null ? "yes" : "no"));
        }

        public void DocumentClosed(int documentId, bool succeeded)
        {
            string? key = _closing.Closed(documentId, succeeded);
            _journal?.Always("DocumentClosed", "succeeded=" + (succeeded ? "yes" : "no") + (key == null ? string.Empty : " | doc=" + key));
            if (key == null)
            {
                return;
            }

            _known.Remove(key);
            if (_lastActive != null && string.Equals(_lastActive.RuntimeKey, key, StringComparison.Ordinal))
            {
                _lastActive = null;
                RaiseActive(null);
            }

            _controller?.CloseDocument(key);
            _journal?.Reset(); // mở lại file trong cùng phiên thì ghi lại từ đầu
        }

        /// <summary>Revit sắp đóng: chỉ ghi. Còn hộp "lưu thay đổi?" (lưu, huỷ thoát) nên vẫn nghe tiếp.</summary>
        public void ApplicationClosing()
        {
            _journal?.Reset();
            _journal?.Always("ApplicationClosing", "flush");
            _controller?.Flush();
        }

        /// <summary>Add-in tắt hẳn: ghi lần cuối, quên mọi thứ đã đọc.</summary>
        public void Shutdown()
        {
            ApplicationClosing();
            _closing.Clear();
            _known.Clear();
        }

        private void Reread(DocumentFacts facts)
        {
            if (!_known.ContainsKey(facts.RuntimeKey))
            {
                return;
            }

            ProjectIdentity identity = Read(facts, savedAs: false, out bool changed);
            if (changed)
            {
                Follow(identity);
                _controller?.DocumentIdentityDiscovered(identity);
            }
        }

        private void Follow(ProjectIdentity identity)
        {
            if (_lastActive != null && string.Equals(_lastActive.RuntimeKey, identity.RuntimeKey, StringComparison.Ordinal))
            {
                _lastActive = identity;
                RaiseActive(identity);
            }
        }

        private void RaiseActive(ProjectIdentity? identity) => Raise("ActiveFileChanged", () => ActiveFileChanged?.Invoke(identity));

        private void Raise(string where, Action notify)
        {
            try
            {
                notify();
            }
            catch (Exception ex)
            {
                _journal?.Failed(where, ex);
            }
        }

        private ProjectIdentity Read(DocumentFacts facts, bool savedAs, out bool changed)
        {
            _known.TryGetValue(facts.RuntimeKey, out DocumentFacts? before);
            DocumentFacts now = before == null ? facts : Keep(before, facts, savedAs);
            _known[facts.RuntimeKey] = now;
            ProjectIdentity identity = ProjectIdentity.From(now);
            changed = before != null && Differs(ProjectIdentity.From(before), identity);
            return identity;
        }

        /// <summary>
        /// Trường đọc hụt (trống) giữ giá trị đã biết. Chỉ "Lưu thành" mới được đổi file cloud / file làm việc nhóm thành file
        /// thường; không lần đọc nào hạ file đã lưu về "chưa lưu".
        /// </summary>
        private static DocumentFacts Keep(DocumentFacts before, DocumentFacts read, bool savedAs)
        {
            var now = new DocumentFacts
            {
                RuntimeKey = read.RuntimeKey,
                Title = Blank(read.Title) ? before.Title : read.Title,
                PathName = Blank(read.PathName) ? before.PathName : read.PathName,
                CreationGuid = Blank(read.CreationGuid) ? before.CreationGuid : read.CreationGuid,
                IsCloud = read.IsCloud,
                CloudModelGuid = read.CloudModelGuid,
                IsWorkshared = read.IsWorkshared,
                CentralPath = read.CentralPath,
            };

            if (Blank(now.CloudModelGuid) && !Blank(before.CloudModelGuid) && before.IsCloud && (read.IsCloud || !savedAs))
            {
                now.IsCloud = true;
                now.CloudModelGuid = before.CloudModelGuid;
            }

            if (!savedAs && Blank(now.CentralPath) && !Blank(before.CentralPath) && before.IsWorkshared)
            {
                now.IsWorkshared = true;
                now.CentralPath = before.CentralPath;
            }

            return now;
        }

        private static bool Blank(string? value) => string.IsNullOrWhiteSpace(value);

        private static bool Differs(ProjectIdentity before, ProjectIdentity now) =>
            !before.SameHistoryAs(now) || before.DisplayName != now.DisplayName
            || !string.Equals(before.CreationGuid, now.CreationGuid, StringComparison.OrdinalIgnoreCase);
    }
}
