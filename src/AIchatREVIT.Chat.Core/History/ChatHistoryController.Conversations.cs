using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using AIchatREVIT.Chat.Mvvm;

namespace AIchatREVIT.Chat.History
{
    /// <summary>
    /// Đợt UX 2, đợt C (U16): nhiều cuộc trò chuyện mỗi file dự án. "Cuộc trò chuyện mới" cất cuộc đang mở vào danh sách của file (thay vì xoá);
    /// danh sách "Các cuộc trò chuyện của file này" cho mở lại, tìm theo chữ, xuất ra file .md / .txt, xoá từng cuộc. Giữ nguyên các ràng buộc của lịch sử:
    /// cùng một file <c>history\&lt;mã băm&gt;.json</c> cho mỗi file dự án (không đường dẫn hay tên file dự án), không đi qua lối tắt, nối lại phiên Claude
    /// chỉ khi <see cref="IChatSessionMemory.ResumeCode"/> khớp và phiên chưa quá hạn, tin hệ thống đã che bằng <c>SensitiveText.Redact</c>.
    /// <see cref="HistoryLimits.MaxConversationsPerFile"/> cuộc mỗi file: chỉ lúc khách gửi tin đầu của cuộc mới mới bỏ, mỗi lần một cuộc.
    /// </summary>
    public sealed partial class ChatHistoryController
    {
        private ConversationListViewModel? _list;
        private IConversationExportTarget? _exportTarget;
        private RelayCommand? _openConversationsCommand;
        private bool _suppressArchive;
        private int _screenChanges;

        /// <summary>Dấu của cuộc trò chuyện đang hiện (đổi file, mở lại cuộc khác, cuộc mới, Save As đều làm dấu đổi).</summary>
        internal (int Changes, string? Code) ScreenMark => (_screenChanges, _active.Identity.HistoryCode);

        /// <summary>Danh sách các cuộc trò chuyện của file đang theo (DataContext của bảng trong khung chat).</summary>
        public ConversationListViewModel Conversations => _list ?? (_list = new ConversationListViewModel(OnListOpenChanged, RefreshConversationList));

        /// <summary>Mục "Các cuộc trò chuyện của file này…" của menu Lịch sử.</summary>
        public RelayCommand OpenConversationsCommand =>
            _openConversationsCommand ?? (_openConversationsCommand = new RelayCommand(() => Conversations.IsOpen = true, () => _surface != null));

        /// <summary>Bảng danh sách đang mở (Esc đóng bảng này trước khi Dừng).</summary>
        internal bool IsListOpen => _list != null && _list.IsOpen;

        internal void CloseList()
        {
            if (_list != null)
            {
                _list.IsOpen = false;
            }
        }

        /// <summary>
        /// Đợt UX 3 (ý 3): bảng khác mở nên bảng này tự đóng. Đang đổi tên dở thì nhớ chữ đã gõ để mở lại còn nguyên (chữ ở ô tìm
        /// vốn đã được giữ).
        /// </summary>
        internal void SwitchAwayFromList()
        {
            if (_list == null || !_list.IsOpen)
            {
                return;
            }

            ConversationRowViewModel? row = _list.Rows.FirstOrDefault(r => r.IsRenaming);
            _keptRename = row == null ? null : new KeptRename(_active, row.Id, row.Title, row.EditText);
            _list.IsOpen = false;
        }

        private sealed class KeptRename
        {
            public KeptRename(Conversation file, string id, string title, string text)
            {
                File = file;
                Id = id;
                Title = title;
                Text = text;
            }

            public Conversation File { get; }

            public string Id { get; }

            public string Title { get; }

            public string Text { get; }
        }

        private KeptRename? _keptRename;

        /// <summary>Gắn hộp "Lưu cuộc trò chuyện" (add-in). Không gắn thì nút Xuất báo chưa xuất được.</summary>
        public void AttachExportTarget(IConversationExportTarget target) => _exportTarget = target ?? throw new ArgumentNullException(nameof(target));

        /// <summary>Số cuộc đã cất của file đang theo (để test).</summary>
        internal int ArchivedCount => _active.Archived.Count;

        /// <summary>
        /// Khung chat sắp xoá màn hình cho "Cuộc trò chuyện mới": cất cuộc đang mở (nếu khách đã nói câu nào) vào danh sách của file.
        /// Không cất khi đang xoá hẳn lịch sử (<see cref="RunWithoutArchive"/>).
        /// </summary>
        internal void BeforeNewConversation()
        {
            if (_surface == null || _suppressArchive)
            {
                return;
            }

            _screenChanges++;
            Capture(_active);
            ArchiveCurrent(_active);
            _active.AwaitingFirstMessage = true; // chưa bỏ gì: chờ khách gửi tin đầu tiên (DropOldestForFirstMessage)
            RefreshConversationList();
        }

        /// <summary>
        /// Chỗ duy nhất bỏ cuộc theo số cuộc (chốt 22/12/2026, "giữ hết, bỏ dần có báo"): khách gửi tin đầu tiên trong cuộc vừa tạo bằng
        /// "Cuộc mới" mà số cuộc đã cất đã đủ thì bỏ tối đa một cuộc cũ nhất và báo (trong bảng danh sách nếu đang mở, không thì một dòng
        /// sau tin của khách). Đang dư (sau khi gộp) thì giữ mức dư. Gọi lúc một lượt vừa bắt đầu.
        /// </summary>
        private void DropOldestForFirstMessage()
        {
            Conversation conversation = _active;
            if (!conversation.AwaitingFirstMessage)
            {
                return;
            }

            conversation.AwaitingFirstMessage = false;
            if (conversation.Archived.Count < HistoryLimits.MaxConversationsPerFile)
            {
                return;
            }

            conversation.Archived.RemoveAt(conversation.Archived.Count - 1);
            if (_list != null && _list.IsOpen)
            {
                _list.Feedback = ChatTexts.ConversationFull;
                RefreshConversationList();
            }
            else
            {
                AddNoticeBeforeAnswer(ChatTexts.ConversationFull);
            }
        }

        private void RunWithoutArchive(Action action)
        {
            _suppressArchive = true;
            try
            {
                action();
            }
            finally
            {
                _suppressArchive = false;
            }
        }

        /// <summary>Đưa cuộc đang mở lên đầu danh sách đã cất, rồi làm trống nó. False nếu chưa có câu nào của khách (không có gì để cất).</summary>
        private bool ArchiveCurrent(Conversation conversation)
        {
            if (!conversation.Messages.Any(m => m.Role == HistoryRole.User))
            {
                return false;
            }

            var archived = new ArchivedConversation(Guid.NewGuid().ToString("N"), CurrentTitle(conversation), Now)
            {
                SessionId = conversation.SessionId,
                SessionCode = conversation.SessionId == null ? null : _memory?.ResumeCode,
                SessionAt = conversation.SessionId == null ? null : conversation.SessionAt,
            };
            archived.Messages.AddRange(conversation.Messages.Skip(Math.Max(0, conversation.Messages.Count - HistoryLimits.HistoryMaxMessages)));
            conversation.Archived.Insert(0, archived);
            conversation.Messages.Clear();
            conversation.CustomTitle = null;
            conversation.SessionId = null;
            conversation.SessionAt = null;
            return true;
        }

        private void OnListOpenChanged(bool open)
        {
            if (open)
            {
                _list!.Feedback = string.Empty;
                if (_surface != null)
                {
                    Capture(_active);
                }
            }

            RefreshConversationList();
        }

        /// <summary>Dựng lại các dòng của danh sách (chỉ khi bảng đang mở): cuộc đang mở trước, rồi các cuộc đã cất, lọc theo chữ tìm.</summary>
        private void RefreshConversationList()
        {
            ConversationListViewModel? list = _list;
            if (list == null || !list.IsOpen)
            {
                return;
            }

            // Lối tắt, bản mới hơn: dùng câu của tình huống đó (không nói "sẽ thử lại").
            list.StateText = IsActiveBlocked
                    ? (_active.BlockedText == ChatTexts.HistoryBusy ? ChatTexts.ConversationsBusy : _active.BlockedText ?? string.Empty)
                    : IsActiveSaved ? string.Empty : ChatTexts.ConversationsNotSaved;
            string query = list.Query.Trim();
            string folded = Fold(query);
            bool running = _surface != null && _surface.IsRunning;
            var rows = new List<ConversationRowViewModel>();
            Conversation current = _active;
            if (current.Messages.Any(m => m.Role == HistoryRole.User) && Matches(CurrentTitle(current), current.Messages, folded))
            {
                string id = "current";
                rows.Add(MakeRow(id, CurrentTitle(current), Now, current.Messages.Count, true, running));
            }

            foreach (ArchivedConversation archived in current.Archived)
            {
                if (Matches(archived.Title, archived.Messages, folded))
                {
                    rows.Add(MakeRow(archived.Id, archived.Title, archived.Updated, archived.Messages.Count, false, running));
                }
            }

            list.SetRows(rows);
            KeptRename? kept = _keptRename;
            if (kept != null)
            {
                _keptRename = null;
                // Đúng file, đúng cuộc, tên chưa đổi: "cuộc đang mở" có thể đã là cuộc khác thì bỏ chữ đang gõ.
                if (ReferenceEquals(kept.File, current))
                {
                    rows.FirstOrDefault(r => r.Id == kept.Id && r.Title == kept.Title)?.ResumeRename(kept.Text);
                }
            }
            list.EmptyText = rows.Count > 0 ? string.Empty : query.Length > 0 ? ChatTexts.ConversationsNothingFound : ChatTexts.ConversationsEmpty;
        }

        private ConversationRowViewModel MakeRow(string id, string title, DateTimeOffset when, int count, bool isCurrent, bool running)
        {
            string date = when.ToLocalTime().DateTime.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
            var open = new RelayCommand(() => OpenConversation(id), () => !isCurrent && !running && _surface != null);
            var export = new RelayCommand(() => ExportConversation(id));
            var delete = new RelayCommand(() => DeleteConversation(id), () => !isCurrent && !running && _surface != null && !IsUndoing);
            return new ConversationRowViewModel(id, ChatTexts.ConversationLine(title, date, count, isCurrent), isCurrent, open, export, delete, title, newTitle => RenameConversation(id, newTitle), IsActiveSaved);
        }

        /// <summary>Cuộc đang theo có được ghi ra đĩa không (lịch sử bật, file đã lưu, lịch sử trên đĩa đã đọc được).</summary>
        private bool IsActiveSaved =>
            IsEnabled && _active.Identity.IsSaved && string.Equals(_active.ReadCode, _active.Identity.HistoryCode, StringComparison.Ordinal);

        /// <summary>Tên đang hiện của cuộc đang mở: tên khách đã đặt, không có thì tên tự đặt từ câu đầu.</summary>
        private static string CurrentTitle(Conversation conversation) => conversation.CustomTitle ?? TitleOf(conversation.Messages);

        /// <summary>
        /// Đổi tên một cuộc trò chuyện (đợt UX 2, đợt C): chữ gọn thành một dòng, cắt ở <see cref="HistoryLimits.TitleMaxChars"/> ký tự; trống thì giữ tên cũ.
        /// Chỉ đổi tên, không đổi tin, mã phiên hay ngày. Trả về false nếu không đổi.
        /// </summary>
        internal bool RenameConversation(string id, string? text)
        {
            if (!IsActiveSaved)
            {
                return false; // lịch sử tắt, file chưa lưu hay lịch sử chưa đọc được: không đổi tên (không đổi trong bộ nhớ)
            }


            string name = CleanTitle(text ?? string.Empty, HistoryLimits.TitleMaxChars);
            if (name.Length == 0)
            {
                return false;
            }

            if (id == "current")
            {
                if (!_active.Messages.Any(m => m.Role == HistoryRole.User))
                {
                    return false;
                }

                _active.CustomTitle = name;
            }
            else
            {
                ArchivedConversation? archived = _active.Archived.FirstOrDefault(a => string.Equals(a.Id, id, StringComparison.Ordinal));
                if (archived == null)
                {
                    return false;
                }

                archived.Title = name;
            }

            Capture(_active);
            Save(_active);
            Conversations.Feedback = ChatTexts.ConversationRenamed(name);
            RefreshConversationList();
            return true;
        }

        /// <summary>
        /// Mở lại một cuộc đã cất: cuộc đang mở (nếu có câu của khách) được cất vào danh sách, cuộc được chọn lên khung chat. Claude nhớ tiếp chỉ khi mã phiên
        /// còn "nối lại được" (cùng quy tắc với mở lại file); không thì báo rõ "Claude không còn nhớ cuộc này".
        /// </summary>
        internal void OpenConversation(string id)
        {
            IHistoryChatSurface? surface = _surface;
            if (surface == null || surface.IsRunning)
            {
                return;
            }

            Conversation conversation = _active;
            int index = conversation.Archived.FindIndex(a => string.Equals(a.Id, id, StringComparison.Ordinal));
            if (index < 0)
            {
                return;
            }

            _screenChanges++;
            conversation.AwaitingFirstMessage = false; // chat tiếp ở cuộc cũ không phải tạo cuộc mới
            Capture(conversation);
            ArchivedConversation chosen = conversation.Archived[index];
            conversation.Archived.RemoveAt(index);
            ArchiveCurrent(conversation); // cuộc đang mở (nếu có) vào đầu danh sách; mở lại không bao giờ bỏ cuộc nào

            conversation.Messages.Clear();
            conversation.Messages.AddRange(chosen.Messages);
            conversation.CustomTitle = chosen.Title;
            bool sameCode = _memory != null && chosen.SessionCode != null && string.Equals(chosen.SessionCode, _memory.ResumeCode, StringComparison.Ordinal);
            bool fresh = chosen.SessionAt.HasValue && Now - chosen.SessionAt.Value <= HistoryLimits.KeepPeriod;
            bool resumable = chosen.SessionId != null && sameCode && fresh;
            conversation.SessionId = resumable ? chosen.SessionId : null;
            conversation.SessionAt = resumable ? chosen.SessionAt : null;

            var top = new List<string> { ChatTexts.ConversationOpened(chosen.Title) };
            var bottom = new List<string>();
            if (!resumable)
            {
                bottom.Add(ChatTexts.ConversationNotRemembered);
            }

            Show(conversation, top, bottom);
            Save(conversation);
            Conversations.Feedback = string.Empty;
            Conversations.IsOpen = false;
        }

        private void ExportConversation(string id)
        {
            ConversationListViewModel list = Conversations;
            IConversationExportTarget? target = _exportTarget;
            if (target == null)
            {
                list.Feedback = ChatTexts.ExportUnavailable;
                return;
            }

            string title;
            DateTimeOffset when;
            List<ChatHistoryMessage> messages;
            if (id == "current")
            {
                Capture(_active);
                messages = _active.Messages.ToList();
                title = CurrentTitle(_active);
                when = Now;
            }
            else
            {
                ArchivedConversation? archived = _active.Archived.FirstOrDefault(a => string.Equals(a.Id, id, StringComparison.Ordinal));
                if (archived == null)
                {
                    return;
                }

                messages = archived.Messages.ToList();
                title = archived.Title;
                when = archived.Updated;
            }

            string? path = target.ChoosePath(ChatTexts.ExportSuggestedName(Now.ToLocalTime().DateTime.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture)));
            if (string.IsNullOrEmpty(path))
            {
                return; // khách bấm Huỷ
            }

            bool markdown = !string.Equals(Path.GetExtension(path), ".txt", StringComparison.OrdinalIgnoreCase);
            try
            {
                File.WriteAllText(path, RenderExport(title, when, messages, markdown), new UTF8Encoding(true));
                list.Feedback = ChatTexts.ExportDone(Path.GetFileName(path));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException)
            {
                list.Feedback = ChatTexts.ExportFailed;
            }
        }

        /// <summary>
        /// Chữ của file xuất: tên, ngày, rồi từng tin (Bạn / Claude / Thông báo). Không có tên file dự án, đường dẫn hay thông tin tài khoản
        /// (tin đã lưu không chứa các thứ đó; tin hệ thống đã che email, khoá, mã đăng nhập lúc lưu).
        /// </summary>
        internal static string RenderExport(string title, DateTimeOffset when, IReadOnlyList<ChatHistoryMessage> messages, bool markdown)
        {
            var text = new StringBuilder();
            string date = when.ToLocalTime().DateTime.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
            text.Append(markdown ? "# " : string.Empty).Append(ChatTexts.ExportHeaderConversation).Append("\r\n");
            text.Append(title).Append("\r\n").Append(ChatTexts.ExportDate(date)).Append("\r\n\r\n");
            foreach (ChatHistoryMessage message in messages)
            {
                string role = message.Role == HistoryRole.User ? ChatTexts.ExportRoleUser
                    : message.Role == HistoryRole.Assistant ? ChatTexts.ExportRoleAssistant : ChatTexts.ExportRoleSystem;
                text.Append(markdown ? "**" + role + ":**" : role + ":").Append("\r\n").Append(message.Text).Append("\r\n\r\n");
            }

            return text.ToString();
        }

        /// <summary>Tên cuộc trò chuyện: dòng đầu của câu đầu tiên khách gõ, gọn một dòng, tối đa <see cref="HistoryLimits.TitleMaxChars"/> ký tự.</summary>
        internal static string TitleOf(IReadOnlyList<ChatHistoryMessage> messages)
        {
            ChatHistoryMessage? first = messages.FirstOrDefault(m => m.Role == HistoryRole.User);
            if (first == null)
            {
                return ChatTexts.ConversationUntitled;
            }

            string title = CleanTitle(first.Text, int.MaxValue);
            if (title.Length == 0)
            {
                return ChatTexts.ConversationUntitled;
            }

            if (title.Length > HistoryLimits.TitleMaxChars)
            {
                title = CleanTitle(title, HistoryLimits.TitleMaxChars) + "…";
            }

            return title;
        }

        /// <summary>Gọn chữ thành một dòng (khoảng trắng và ký tự điều khiển thành một dấu cách, bỏ đầu cuối) rồi cắt ở <paramref name="max"/> ký tự, không cắt đôi cặp surrogate.</summary>
        internal static string CleanTitle(string text, int max)
        {
            var line = new StringBuilder();
            bool space = false;
            foreach (char c in text)
            {
                if (char.IsWhiteSpace(c) || char.IsControl(c))
                {
                    space = line.Length > 0;
                    continue;
                }

                if (space)
                {
                    line.Append(' ');
                    space = false;
                }

                line.Append(c);
            }

            string title = line.ToString();
            if (title.Length > max)
            {
                int keep = max;
                if (char.IsHighSurrogate(title[keep - 1]))
                {
                    keep--;
                }

                title = title.Substring(0, keep).TrimEnd();
            }

            return title;
        }

        private static bool Matches(string title, IReadOnlyList<ChatHistoryMessage> messages, string foldedQuery)
        {
            if (foldedQuery.Length == 0 || Fold(title).Contains(foldedQuery))
            {
                return true;
            }

            return messages.Any(m => Fold(m.Text).Contains(foldedQuery));
        }

        /// <summary>Đưa chữ về dạng so sánh tìm kiếm: chữ thường, bỏ dấu tiếng Việt (gõ "tuong" vẫn thấy "tường").</summary>
        internal static string Fold(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            string lower = text.ToLowerInvariant().Replace('đ', 'd');
            string decomposed = lower.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(decomposed.Length);
            foreach (char c in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                {
                    sb.Append(c);
                }
            }

            return sb.ToString();
        }
    }
}
