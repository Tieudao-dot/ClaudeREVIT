using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Chat.History
{
    /// <summary>
    /// Khách bấm xoá thì xoá thật, và chỉ nói đã xoá khi đúng là đã xoá (việc riêng "Lịch sử trò chuyện", đợt 1): ba nút xoá, nhận ra
    /// lịch sử đã bị xoá ở cửa sổ Revit khác, và dọn bản ghi mà Claude Code tự giữ.
    /// </summary>
    public sealed partial class ChatHistoryController
    {
        private IAssistantDataCleaner? _cleaner;
        private ICommandLog? _log;
        private bool _cleaning;

        /// <summary>
        /// Mọi tin mà cửa sổ này biết là đã (hoặc có thể đã) nằm trên đĩa: đọc được từ file, hoặc đã đem đi ghi. Chỉ thêm, không
        /// bỏ. Một cuộc không có tin nào ở đây thì chắc chắn chưa từng nằm trên đĩa, vì cửa sổ Revit khác chỉ lấy được nó từ đĩa.
        /// </summary>
        private readonly HashSet<string> _everOnDisk = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Lần dọn bản ghi của phần mềm nền gần nhất (test chờ).</summary>
        internal Task CleanupTask { get; private set; } = Task.CompletedTask;

        /// <summary>Gắn phần dọn bản ghi mà Claude Code tự giữ ("Xoá toàn bộ lịch sử"). <paramref name="log"/> chỉ nhận kết quả, không có nội dung chat.</summary>
        public void AttachAssistantData(IAssistantDataCleaner? cleaner, ICommandLog? log = null)
        {
            _cleaner = cleaner;
            _log = log;
        }

        private bool IsUndoing => _surface != null && _surface.IsUndoing;

        private void Report(string text)
        {
            if (_list != null && _list.IsOpen)
            {
                _list.Feedback = text;
            }
            else
            {
                AddNotice(text);
            }
        }

        private static string DeleteFailure(Exception ex) =>
            ex is HistoryDeleteException delete && delete.Linked ? ChatTexts.HistoryDeleteLinked : ChatTexts.HistoryDeleteBusy;

        // ---- Xoá một cuộc ----

        private void DeleteConversation(string id)
        {
            IHistoryChatSurface? surface = _surface;
            if (surface == null || surface.IsRunning || surface.IsUndoing)
            {
                return;
            }

            Conversation asked = _active;
            string? code = asked.Identity.HistoryCode;
            if (!asked.Archived.Any(a => string.Equals(a.Id, id, StringComparison.Ordinal))
                || !surface.Confirm(ChatTexts.ConversationDeleteTitle, ChatTexts.ConversationDeleteMessage, ChatTexts.HistoryDeleteButton, ChatTexts.CancelButton)
                || !StillAskedAbout(asked, code)
                || surface.IsRunning || surface.IsUndoing)
            {
                return;
            }

            // Tìm lại theo mã sau khi hỏi: vị trí trong danh sách có thể đã đổi.
            ArchivedConversation? target = asked.Archived.FirstOrDefault(a => string.Equals(a.Id, id, StringComparison.Ordinal));
            if (target == null)
            {
                return;
            }

            var listed = new HashSet<string>(asked.Archived.Where(a => a != target).Select(a => a.Id), StringComparer.Ordinal);
            Capture(asked);
            HistoryRemoval removal = default;
            bool stored = _store != null && asked.Identity.IsSaved;
            HashSet<Conversation>? gone = null;
            if (stored)
            {
                gone = AlreadyDeletedElsewhere(code!); // xem trước khi mình sửa file
                // Ghi xuống đĩa trước (kể cả khi đang tắt lưu), được rồi mới bỏ khỏi danh sách. Không xếp hàng xoá ngầm.
                try
                {
                    removal = _store!.RemoveConversation(code!, record => Strip(record, target, listed, asked.Messages),
                        record => StripCopy(record, target, listed, asked.Messages), record => HoldsWordsOf(record, target));
                }
                catch (HistoryDeleteException ex) when (ex.Damaged && NeverOnDisk(target))
                {
                    stored = false; // file hỏng để nguyên; cuộc này không nằm trong đó nên chỉ bỏ khỏi bộ nhớ
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    Report(DeleteFailure(ex));
                    return;
                }

                // File của bản mới hơn mà cuộc này từng đọc / ghi ở đó: không sửa được nên không thể nói là đã xoá.
                if (removal.Newer && string.Equals(asked.StampCode, code, StringComparison.Ordinal))
                {
                    Report(ChatTexts.HistoryDeleteBusy);
                    return;
                }
            }

            asked.Archived.Remove(target);
            if (stored && !removal.Newer && removal.After == ChatHistoryStore.NoFile)
            {
                DetachMovedFrom(code!, gone!);
            }

            foreach (Conversation other in _conversations.Values.Concat(_unsaved).Distinct().ToList())
            {
                if (stored && string.Equals(other.StampCode, code, StringComparison.Ordinal) && !removal.Newer
                    && string.Equals(other.Stamp, removal.Before, StringComparison.Ordinal))
                {
                    other.Stamp = removal.After;
                    if (removal.After == ChatHistoryStore.NoFile)
                    {
                        other.FileId = null;
                        other.SeenAt = null;
                    }
                }

                if (other != asked && code != null && string.Equals(other.Identity.HistoryCode, code, StringComparison.Ordinal))
                {
                    var copy = new ChatHistoryRecord();
                    copy.Messages.AddRange(other.Messages);
                    copy.Archived.AddRange(other.Archived);
                    if (Strip(copy, target, listed, new ChatHistoryMessage[0]))
                    {
                        other.Messages.Clear();
                        other.Messages.AddRange(copy.Messages);
                        other.Archived.Clear();
                        other.Archived.AddRange(copy.Archived);
                    }
                }
            }

            Save(_active);
            Conversations.Feedback = string.Empty;
            RefreshConversationList();
        }

        /// <summary>
        /// Bỏ khỏi <paramref name="record"/> mọi bản của cuộc <paramref name="target"/>: đúng mã; hoặc (cuộc đang mở trong file chưa có
        /// mã, hay mã cũ không còn trong danh sách) đúng nội dung. Cuộc còn nằm trong danh sách dưới mã khác (<paramref name="listed"/>)
        /// và cuộc đang hiện trên màn hình (<paramref name="screen"/>) không bị bỏ nhầm.
        /// </summary>
        private static bool Strip(ChatHistoryRecord record, ArchivedConversation target, ISet<string> listed, IReadOnlyList<ChatHistoryMessage> screen)
        {
            bool Same(string? id, IReadOnlyList<ChatHistoryMessage> messages)
            {
                if (string.Equals(id, target.Id, StringComparison.Ordinal))
                {
                    return true;
                }

                if ((id != null && listed.Contains(id)) || !messages.Any(m => m.Role == HistoryRole.User))
                {
                    return false;
                }

                if (messages.Count == target.Messages.Count && IsSliceAt(target.Messages, messages, 0))
                {
                    return true;
                }

                if (screen.Count >= messages.Count && IsSliceAt(screen, messages, 0))
                {
                    return false;
                }

                // Bản cũ hơn (phần đầu) hay bản đã cắt bớt tin cũ cho vừa cỡ file (một đoạn liền; phải có giờ để không nhầm).
                for (int offset = 0; offset + messages.Count <= target.Messages.Count; offset++)
                {
                    if ((offset == 0 || messages[0].Time.HasValue) && IsSliceAt(target.Messages, messages, offset))
                    {
                        return true;
                    }
                }

                return false;
            }

            bool changed = false;
            if (Same(null, record.Messages))
            {
                record.Messages.Clear();
                record.Title = null;
                record.SessionId = null;
                record.SessionCode = null;
                record.SessionAt = null;
                changed = true;
            }

            return record.Archived.RemoveAll(a => Same(a.Id, a.Messages)) > 0 || changed;
        }

        /// <summary>Trong <paramref name="record"/> còn câu nào của khách thuộc <paramref name="target"/> không.</summary>
        private static bool HoldsWordsOf(ChatHistoryRecord record, ArchivedConversation target)
        {
            var words = new HashSet<string>(target.Messages.Where(m => m.Role == HistoryRole.User).Select(Key), StringComparer.Ordinal);
            return record.Messages.Concat(record.Archived.SelectMany(a => a.Messages)).Any(m => words.Contains(Key(m)));
        }

        private bool NeverOnDisk(ArchivedConversation conversation) => !conversation.Messages.Any(m => _everOnDisk.Contains(Key(m)));

        private void NoteOnDisk(ChatHistoryRecord record) =>
            _everOnDisk.UnionWith(record.Messages.Concat(record.Archived.SelectMany(a => a.Messages)).Select(Key));

        /// <summary>
        /// Như <see cref="Strip"/> nhưng cho bản giữ, nơi có thể còn cuộc khác của khách: chỉ bỏ cuộc chắc chắn là
        /// <paramref name="target"/> — đúng mã; hoặc giống hệt; hoặc khớp liền nhau (phần đầu, đoạn giữa, hay còn tin cũ đã bị cắt ở
        /// <paramref name="target"/>) mà phần khớp có câu của khách mang cùng giờ tới giây; hoặc (tin không có giờ) là phần đầu và
        /// cùng mã phiên trợ lý. GIỮ cuộc không có giờ, không cùng phiên mà chỉ trùng mấy tin đầu; và cuộc còn tin SAU tin cuối của
        /// <paramref name="target"/> (nói tiếp ở nơi khác: tin đó khách chưa hề xoá).
        /// </summary>
        private static bool StripCopy(ChatHistoryRecord record, ArchivedConversation target, ISet<string> listed, IReadOnlyList<ChatHistoryMessage> screen)
        {
            bool Same(string? id, string? session, IReadOnlyList<ChatHistoryMessage> messages)
            {
                if (string.Equals(id, target.Id, StringComparison.Ordinal))
                {
                    return true;
                }

                if ((id != null && listed.Contains(id)) || !messages.Any(m => m.Role == HistoryRole.User))
                {
                    return false;
                }

                if (messages.Count == target.Messages.Count && IsSliceAt(target.Messages, messages, 0))
                {
                    return true;
                }

                if (screen.Count >= messages.Count && IsSliceAt(screen, messages, 0))
                {
                    return false;
                }

                if (SharesTimedMessages(target.Messages, messages))
                {
                    return true;
                }

                return session != null && string.Equals(session, target.SessionId, StringComparison.Ordinal)
                    && messages.Count < target.Messages.Count && IsSliceAt(target.Messages, messages, 0);
            }

            bool changed = false;
            if (Same(null, record.SessionId, record.Messages))
            {
                record.Messages.Clear();
                record.Title = null;
                record.SessionId = null;
                record.SessionCode = null;
                record.SessionAt = null;
                changed = true;
            }

            return record.Archived.RemoveAll(a => Same(a.Id, a.SessionId, a.Messages)) > 0 || changed;
        }

        /// <summary>
        /// Đặt <paramref name="other"/> lệch so với <paramref name="whole"/> mà không thò quá cuối: mọi tin trong phần chồng nhau
        /// giống hệt, và trong đó có ít nhất một câu của khách mang giờ.
        /// </summary>
        private static bool SharesTimedMessages(IReadOnlyList<ChatHistoryMessage> whole, IReadOnlyList<ChatHistoryMessage> other)
        {
            for (int offset = 1 - other.Count; offset + other.Count <= whole.Count; offset++)
            {
                bool same = true;
                bool timed = false;
                for (int i = Math.Max(0, -offset); same && i < other.Count && i + offset < whole.Count; i++)
                {
                    same = string.Equals(Key(other[i]), Key(whole[i + offset]), StringComparison.Ordinal);
                    timed |= same && other[i].Role == HistoryRole.User && other[i].Time.HasValue;
                }

                if (same && timed)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsSliceAt(IReadOnlyList<ChatHistoryMessage> whole, IReadOnlyList<ChatHistoryMessage> part, int offset)
        {
            for (int i = 0; i < part.Count; i++)
            {
                if (!string.Equals(Key(part[i]), Key(whole[offset + i]), StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Danh tính một tin: vai, giờ (tới giây, như trong file) và chữ.</summary>
        private static string Key(HistoryRole role, DateTimeOffset? time, string text) =>
            ((int)role).ToString(CultureInfo.InvariantCulture) + "|"
            + (time.HasValue ? time.Value.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture) : string.Empty) + "|" + text;

        private static string Key(ChatHistoryMessage message) => Key(message.Role, message.Time, message.Text);

        // ---- Hai nút xoá lớn ----

        private void ClearProject()
        {
            IHistoryChatSurface? surface = _surface;
            if (surface == null || surface.IsRunning || surface.IsUndoing || _active.Identity.IsNone)
            {
                return;
            }

            // Nhớ trước khi hỏi: thẻ còn mở thì khách vẫn đổi view, đóng file, Save As được.
            Conversation conversation = _active;
            string? code = conversation.Identity.HistoryCode;
            if (!surface.Confirm(ChatTexts.HistoryClearProjectTitle, ChatTexts.HistoryClearProjectMessage, ChatTexts.HistoryDeleteButton, ChatTexts.CancelButton)
                || !StillAskedAbout(conversation, code)
                || surface.IsRunning || surface.IsUndoing)
            {
                return;
            }

            if (_store != null && code != null)
            {
                HashSet<Conversation> gone = AlreadyDeletedElsewhere(code);
                try
                {
                    _store.DeleteProject(code); // khách đã bấm xoá: xoá dù chưa đọc được
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    AddNotice(DeleteFailure(ex)); // còn trên đĩa: màn hình và bộ nhớ giữ nguyên
                    RefreshState();
                    return;
                }

                _unsaved.RemoveAll(c => string.Equals(c.Identity.HistoryCode, code, StringComparison.Ordinal));
                DetachMovedFrom(code, gone);
            }

            Empty(conversation);
            RunWithoutArchive(surface.NewConversation); // xoá hẳn: không cất cuộc đang mở vào danh sách
            RefreshState();
        }

        private void ClearAll()
        {
            IHistoryChatSurface? surface = _surface;
            if (surface == null || surface.IsRunning || surface.IsUndoing || _cleaning || _store == null
                || !surface.Confirm(ChatTexts.HistoryClearAllTitle, ChatTexts.HistoryClearAllMessage, ChatTexts.HistoryDeleteButton, ChatTexts.CancelButton)
                || surface.IsRunning || surface.IsUndoing)
            {
                return;
            }

            bool failed = false;
            bool linked = false;
            bool nothing = false;
            ISet<string>? remaining = null;
            try
            {
                _store.DeleteAll();
            }
            catch (HistoryDeleteException ex)
            {
                failed = true;
                linked = ex.Linked;
                remaining = ex.Remaining;
                nothing = remaining == null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                failed = true;
                nothing = true;
            }

            if (!nothing)
            {
                bool Gone(Conversation c) => remaining == null || c.Identity.HistoryCode == null || !remaining.Contains(c.Identity.HistoryCode);

                _unsaved.RemoveAll(Gone);
                foreach (Conversation conversation in _conversations.Values.Where(Gone).ToList())
                {
                    Empty(conversation);
                }

                if (Gone(_active))
                {
                    RunWithoutArchive(surface.NewConversation);
                }
            }

            string? notice = !failed ? null : linked ? ChatTexts.HistoryDeleteLinked : ChatTexts.HistoryClearFailed;
            if (_cleaner == null)
            {
                AddNotice(notice ?? ChatTexts.HistoryAllCleared);
            }
            else
            {
                if (notice != null)
                {
                    AddNotice(notice);
                }

                _cleaning = true;
                ForgetSessions();
                CleanupTask = CleanAssistantCopyAsync(_cleaner, surface, report: notice == null);
            }

            RefreshState();
        }

        /// <summary>Cuộc đã đọc / ghi ở file <paramref name="code"/> mà file đó đã bị xoá ở cửa sổ khác trước cả khi cửa sổ này đụng tới.</summary>
        private HashSet<Conversation> AlreadyDeletedElsewhere(string code) =>
            new HashSet<Conversation>(_conversations.Values.Concat(_unsaved)
                .Where(c => string.Equals(c.StampCode, code, StringComparison.Ordinal) && LastFileWasDeleted(c)));

        /// <summary>
        /// Chính cửa sổ này vừa xoá file <paramref name="code"/>: cuộc nào đọc / ghi ở đó nhưng nay đã thuộc tên file khác (Save As mà
        /// tên mới chưa ghi được) thì không coi là "bị xoá ở nơi khác", vì khách chỉ xoá lịch sử dưới tên đó. Trừ cuộc trong
        /// <paramref name="gone"/>: cửa sổ khác đã xoá từ trước, nội dung đó không được quay lại.
        /// </summary>
        private void DetachMovedFrom(string code, ISet<Conversation> gone)
        {
            foreach (Conversation moved in _conversations.Values.Concat(_unsaved))
            {
                if (string.Equals(moved.StampCode, code, StringComparison.Ordinal) && !string.Equals(moved.Identity.HistoryCode, code, StringComparison.Ordinal)
                    && !gone.Contains(moved))
                {
                    moved.SeenAt = null;
                }
            }
        }

        private void Empty(Conversation conversation)
        {
            AllowOverwrite(conversation);
            conversation.Messages.Clear();
            conversation.Archived.Clear();
            conversation.CustomTitle = null;
            conversation.SessionId = null;
            conversation.SessionAt = null;
        }

        // ---- Bản ghi Claude Code tự giữ ----

        private async Task CleanAssistantCopyAsync(IAssistantDataCleaner cleaner, IHistoryChatSurface surface, bool report)
        {
            DateTimeOffset started = Now;
            LocalDataCleanup result = LocalDataCleanup.Failed;
            try
            {
                result = await cleaner.CleanAsync(CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Hỏng kiểu gì cũng là "chưa xoá hết".
            }

            surface.Post(() =>
            {
                _cleaning = false;
                ForgetSessions(); // lượt chạy trong lúc dọn: phiên của nó cũng có thể đã bị dọn
                if (report)
                {
                    AddNotice(result == LocalDataCleanup.Cleaned ? ChatTexts.HistoryAllCleared
                        : result == LocalDataCleanup.ClaudeTooOld ? ChatTexts.HistoryCopyNeedsUpdate : ChatTexts.HistoryCopyRemains);
                }

                _log?.Record(new CommandLogEntry(started, "history_purge", "{}",
                    result == LocalDataCleanup.Cleaned ? CommandOutcome.Success : CommandOutcome.Error, null,
                    result == LocalDataCleanup.Cleaned ? null : result.ToString(), Now - started));
                RefreshCommands();
            });
        }

        /// <summary>Sau khi dọn (hay đã thử dọn), mã phiên cũ không còn đáng tin: mọi cuộc bắt đầu phiên mới.</summary>
        private void ForgetSessions()
        {
            IHistoryChatSurface? surface = _surface;
            _memory?.Restore(null);
            foreach (Conversation conversation in _conversations.Values.Concat(_unsaved).Distinct().ToList())
            {
                conversation.SessionId = null;
                conversation.SessionAt = null;
                foreach (ArchivedConversation archived in conversation.Archived)
                {
                    archived.SessionId = null;
                    archived.SessionCode = null;
                    archived.SessionAt = null;
                }

                if (surface != null && !surface.IsRunning && HasContent(conversation))
                {
                    Capture(conversation);
                    Save(conversation);
                }
            }
        }

        // ---- Cửa sổ Revit thứ hai: lịch sử đã bị xoá ở nơi khác ----

        /// <summary>Lần đọc lại <paramref name="result"/> cho thấy file mà cuộc này từng đọc / ghi đã bị khách xoá.</summary>
        private bool WasDeletedElsewhere(Conversation conversation, string code, HistoryLoadResult result)
        {
            if (conversation.SeenAt == null)
            {
                return false;
            }

            DateTimeOffset seen = conversation.SeenAt.Value;
            if (result.Status == HistoryLoadStatus.NotFound)
            {
                return conversation.Stamp != ChatHistoryStore.NoFile && _store!.ConfirmedDeleted(code, seen, record => StillHolds(record, conversation));
            }

            string? fileId = result.Record?.FileId;
            return result.Status == HistoryLoadStatus.Loaded && conversation.FileId != null && fileId != null
                && !string.Equals(fileId, conversation.FileId, StringComparison.Ordinal) && !StillHolds(result.Record!, conversation)
                && _store!.ConfirmedReplaced(code, seen, record => StillHolds(record, conversation));
        }

        /// <summary>
        /// Trong <paramref name="record"/> còn tin mà cuộc này từng thấy trên đĩa: file đổi mã không phải vì khách xoá (bản add-in cũ ghi
        /// lại làm mất khoá "file", cửa sổ sau cấp mã mới). Bản cũ hơn đợt UX 3 còn bỏ cả giờ của tin: khi đó nhận theo nguyên văn câu
        /// trả lời (câu khách hay gõ lại được, câu trả lời thì gần như không trùng).
        /// </summary>
        private static bool StillHolds(ChatHistoryRecord record, Conversation conversation) =>
            record.Messages.Concat(record.Archived.SelectMany(a => a.Messages)).Any(m =>
                m.Time.HasValue ? m.Role != HistoryRole.System && conversation.Saved.Contains(Key(m))
                    : m.Role == HistoryRole.Assistant && conversation.SavedReplies.Contains(m.Text));

        /// <summary>
        /// File cuộc này đọc / ghi lần cuối (mã <see cref="Conversation.StampCode"/>) đã bị khách xoá ở nơi khác. Xem nhanh, không chắc
        /// thì false.
        /// </summary>
        private bool LastFileWasDeleted(Conversation conversation)
        {
            if (_store == null || conversation.StampCode == null || conversation.SeenAt == null || conversation.Stamp == ChatHistoryStore.NoFile)
            {
                return false;
            }

            try
            {
                return _store.DeletedElsewhere(conversation.StampCode, conversation.Stamp, conversation.FileId, conversation.SeenAt.Value, record => StillHolds(record, conversation));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return false;
            }
        }

        /// <summary>
        /// Khách đã xoá lịch sử ở cửa sổ khác: bỏ mọi tin đã từng nằm trên đĩa, chỉ giữ tin gõ sau đó; phiên trợ lý cũ không dùng lại.
        /// </summary>
        private void Forget(Conversation conversation)
        {
            HashSet<string> saved = conversation.Saved;
            bool Gone(ChatHistoryMessage m) => saved.Contains(Key(m));

            IHistoryChatSurface? surface = _surface;
            bool onScreen = surface != null && ReferenceEquals(conversation, _active);
            if (onScreen)
            {
                // Để lần đọc màn hình sau không lấy lại chúng, cả khi chưa vẽ lại được.
                foreach (ChatMessageViewModel message in surface!.Messages)
                {
                    string text = message.Role == ChatRole.System ? SensitiveText.Redact(message.Text) : message.Text;
                    if (saved.Contains(Key(ToHistoryRole(message.Role), message.Time, text)))
                    {
                        _transient.Add(message);
                    }
                }
            }

            conversation.Messages.RemoveAll(Gone);
            if (!conversation.Messages.Any(m => m.Role == HistoryRole.User))
            {
                conversation.Messages.Clear();
            }

            for (int i = conversation.Archived.Count - 1; i >= 0; i--)
            {
                ArchivedConversation archived = conversation.Archived[i];
                List<ChatHistoryMessage> left = archived.Messages.Where(m => !Gone(m)).ToList();
                if (left.Count == archived.Messages.Count)
                {
                    continue;
                }

                conversation.Archived.RemoveAt(i);
                if (left.Any(m => m.Role == HistoryRole.User))
                {
                    var rest = new ArchivedConversation(archived.Id, TitleOf(left), archived.Updated);
                    rest.Messages.AddRange(left);
                    conversation.Archived.Insert(i, rest);
                }
            }

            conversation.CustomTitle = null;
            if (!conversation.FreshSession)
            {
                conversation.SessionId = null;
                conversation.SessionAt = null;
            }

            conversation.FreshSession = false;
            conversation.Stamp = ChatHistoryStore.NoFile;
            conversation.FileId = null;
            conversation.SeenAt = null;
            saved.Clear();
            conversation.SavedReplies.Clear();

            if (onScreen)
            {
                _memory?.Restore(conversation.SessionId);
                if (!surface!.IsRunning && !surface.IsClosed && !_leaving)
                {
                    Show(conversation, new List<string>(), new List<string>());
                }
            }
        }

        /// <summary>Đầu một lượt: lịch sử đã bị xoá ở cửa sổ khác thì lượt này mở phiên trợ lý mới.</summary>
        private void DropSessionIfDeletedElsewhere()
        {
            Conversation conversation = _active;
            string? code = conversation.Identity.HistoryCode;
            if (code == null || !string.Equals(conversation.StampCode, code, StringComparison.Ordinal) || !LastFileWasDeleted(conversation))
            {
                return;
            }

            conversation.SessionId = null;
            conversation.SessionAt = null;
            conversation.FreshSession = true;
            _memory?.Restore(null);
        }

        private void Remember(Conversation conversation, IEnumerable<ChatHistoryMessage> messages, IEnumerable<ArchivedConversation> archived)
        {
            List<ChatHistoryMessage> all = messages.Concat(archived.SelectMany(a => a.Messages)).ToList();
            _everOnDisk.UnionWith(all.Select(Key));
            conversation.Saved.UnionWith(all.Select(Key));
            conversation.SavedReplies.UnionWith(all.Where(m => m.Role == HistoryRole.Assistant).Select(m => m.Text));
        }
    }
}
