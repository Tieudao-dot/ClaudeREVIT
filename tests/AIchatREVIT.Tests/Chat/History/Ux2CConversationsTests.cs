using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Json;
using AIchatREVIT.Tests.Agent;
using Xunit;

namespace AIchatREVIT.Tests.Chat.History
{
    /// <summary>Đợt UX 2, đợt C: U16 (nhiều cuộc trò chuyện mỗi file) và U12 (nút "Tiếp tục việc dở").</summary>
    public sealed class Ux2CConversationsTests : IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();
        private readonly ProjectIdentity _a = Docs.File("doc:1", @"C:\Du an\Nha A.rvt");
        private DateTimeOffset _now = DateTimeOffset.UtcNow;

        public void Dispose() => _temp.Dispose();

        private HistoryChat Open(FakeSessionBackend? backend = null) => new HistoryChat(_temp.Path, backend, null, () => _now, null);

        private sealed class FakeExport : IConversationExportTarget
        {
            public string? Path { get; set; }

            public int Asked { get; private set; }

            public string? ChoosePath(string suggestedFileName)
            {
                Asked++;
                return Path;
            }
        }

        // ---------------- cất và mở lại ----------------

        [Fact]
        public async Task OpenArchived_SwapsWithTheCurrentOne_AndClaudeRemembersIt()
        {
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            await revit.SayAsync("vẽ tường nhà A");
            revit.Chat.NewConversation();
            await revit.SayAsync("thêm cửa");
            Assert.Equal(1, revit.History.ArchivedCount);

            revit.History.Conversations.IsOpen = true;
            ConversationRowViewModel archivedRow = revit.History.Conversations.Rows.Single(r => !r.IsCurrent);
            revit.History.OpenConversation(archivedRow.Id);

            Assert.Contains("U:vẽ tường nhà A", revit.Shown);
            Assert.DoesNotContain("U:thêm cửa", revit.Shown);
            Assert.Equal(1, revit.History.ArchivedCount); // cuộc "thêm cửa" đã được cất
            Assert.Equal("phien-1", revit.Backend.CurrentSessionId); // Claude nhớ cuộc cũ

            await revit.SayAsync("tiếp");
            Assert.Equal("phien-1", revit.Backend.ResumedWith.Last());
            Assert.False(revit.History.Conversations.IsOpen);
        }

        [Fact]
        public async Task OpenArchived_WhenTheResumeCodeChanged_ShowsHistoryButClaudeStartsFresh()
        {
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            await revit.SayAsync("vẽ trục");
            revit.Chat.NewConversation();
            revit.Backend.ResumeCode = "ma-khac";

            revit.History.Conversations.IsOpen = true;
            revit.History.OpenConversation(revit.History.Conversations.Rows.Single().Id);

            Assert.Contains("U:vẽ trục", revit.Shown);
            Assert.Null(revit.Backend.CurrentSessionId);
            Assert.Contains("S:" + ChatTexts.ConversationNotRemembered, revit.Shown);
        }

        [Fact]
        public async Task ArchivedConversations_SurviveClosingAndReopeningRevit()
        {
            HistoryChat first = Open();
            first.History.ActivateDocument(_a);
            await first.SayAsync("câu một");
            first.Chat.NewConversation();
            await first.SayAsync("câu hai");
            first.History.Flush();

            HistoryChat second = Open(new FakeSessionBackend());
            second.History.ActivateDocument(_a);
            second.History.Conversations.IsOpen = true;

            Assert.Equal(2, second.History.Conversations.Rows.Count);
            Assert.True(second.History.Conversations.Rows[0].IsCurrent);
            Assert.Contains("câu một", second.History.Conversations.Rows[1].Line);
        }

        [Fact]
        public async Task AtMostTwentyConversationsPerFile_OldestIsDropped()
        {
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            for (int i = 1; i <= HistoryLimits.MaxConversationsPerFile + 3; i++)
            {
                await revit.SayAsync("câu số " + i);
                revit.Chat.NewConversation();
            }

            await revit.SayAsync("cuộc đang mở");
            Assert.Equal(HistoryLimits.MaxConversationsPerFile - 1, revit.History.ArchivedCount);
            ChatHistoryRecord record = revit.Record(_a);
            Assert.Equal(HistoryLimits.MaxConversationsPerFile - 1, record.Archived.Count);
            Assert.DoesNotContain(record.Archived, a => a.Title == "câu số 1");
            Assert.Equal("câu số " + (HistoryLimits.MaxConversationsPerFile + 3), record.Archived[0].Title);
        }

        [Fact]
        public async Task NewConversation_WithoutAUserMessage_ArchivesNothing()
        {
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            revit.Chat.NewConversation();
            Assert.Equal(0, revit.History.ArchivedCount);
        }

        [Fact]
        public async Task ClearProject_DeletesTheArchivedOnesToo()
        {
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            await revit.SayAsync("cũ");
            revit.Chat.NewConversation();
            await revit.SayAsync("mới");
            Assert.True(File.Exists(revit.Store.PathOf(_a.HistoryCode!)));

            revit.Prompts.Answer = true;
            revit.History.ClearProjectCommand.Execute(null);

            Assert.False(File.Exists(revit.Store.PathOf(_a.HistoryCode!)));
            Assert.Equal(0, revit.History.ArchivedCount);
        }

        [Fact]
        public async Task ClearAll_DeletesTheArchivedOnesToo()
        {
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            await revit.SayAsync("cũ");
            revit.Chat.NewConversation();
            revit.Prompts.Answer = true;
            revit.History.ClearAllCommand.Execute(null);
            Assert.False(File.Exists(revit.Store.PathOf(_a.HistoryCode!)));
            Assert.Equal(0, revit.History.ArchivedCount);
        }

        [Fact]
        public async Task HistoryOff_KeepsArchivedInMemoryOnly()
        {
            var settings = new MemoryChatHistorySettings(false);
            var revit = new HistoryChat(_temp.Path, null, null, () => _now, settings);
            revit.History.ActivateDocument(_a);
            await revit.SayAsync("không lưu");
            revit.Chat.NewConversation();
            Assert.Equal(1, revit.History.ArchivedCount);
            Assert.False(File.Exists(revit.Store.PathOf(_a.HistoryCode!)));
        }

        // ---------------- tìm, xoá, xuất ----------------

        [Fact]
        public async Task Search_IgnoresCaseAndVietnameseAccents_InTitleAndBody()
        {
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            await revit.SayAsync("Vẽ TƯỜNG bao");
            revit.Chat.NewConversation();
            await revit.SayAsync("đặt cửa sổ");
            revit.Chat.NewConversation();

            ConversationListViewModel list = revit.History.Conversations;
            list.IsOpen = true;
            Assert.Equal(2, list.Rows.Count);

            list.Query = "tuong";
            Assert.Single(list.Rows);
            Assert.Contains("Vẽ TƯỜNG bao", list.Rows[0].Line);

            list.Query = "dat cua";
            Assert.Single(list.Rows);

            list.Query = "Đã nghe: đặt"; // chữ trong câu trả lời của Claude
            Assert.Single(list.Rows);

            list.Query = "không có chữ này";
            Assert.Empty(list.Rows);
            Assert.Equal(ChatTexts.ConversationsNothingFound, list.EmptyText);

            list.Query = string.Empty;
            Assert.Equal(2, list.Rows.Count);
        }

        [Fact]
        public async Task Delete_AsksFirst_ThenRemovesOnlyThatConversation()
        {
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            await revit.SayAsync("một");
            revit.Chat.NewConversation();
            await revit.SayAsync("hai");
            revit.Chat.NewConversation();
            revit.History.Conversations.IsOpen = true;
            ConversationRowViewModel first = revit.History.Conversations.Rows.Single(r => r.Line.Contains("một"));

            revit.Prompts.Answer = false;
            first.DeleteCommand.Execute(null);
            Assert.Equal(2, revit.History.ArchivedCount);

            revit.Prompts.Answer = true;
            first.DeleteCommand.Execute(null);
            Assert.Equal(1, revit.History.ArchivedCount);
            Assert.Single(revit.Record(_a).Archived);
            Assert.Equal("hai", revit.Record(_a).Archived[0].Title);
            Assert.Equal(new[] { ChatTexts.ConversationDeleteTitle, ChatTexts.ConversationDeleteTitle }, revit.Prompts.Asked);
        }

        [Fact]
        public async Task CurrentConversation_CannotBeOpenedOrDeletedFromTheList()
        {
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            await revit.SayAsync("đang mở");
            revit.History.Conversations.IsOpen = true;
            ConversationRowViewModel row = revit.History.Conversations.Rows.Single();
            Assert.True(row.IsCurrent);
            Assert.False(row.CanOpenOrDelete);
            Assert.False(row.OpenCommand.CanExecute(null));
            Assert.False(row.DeleteCommand.CanExecute(null));
            Assert.True(row.ExportCommand.CanExecute(null));
        }

        [Fact]
        public async Task Export_WritesMarkdownOrText_WithoutProjectNameOrPath()
        {
            HistoryChat revit = Open();
            var target = new FakeExport();
            revit.History.AttachExportTarget(target);
            revit.History.ActivateDocument(_a);
            await revit.SayAsync("vẽ tường bao");
            revit.Chat.NewConversation();
            revit.History.Conversations.IsOpen = true;
            ConversationRowViewModel row = revit.History.Conversations.Rows.Single();

            target.Path = Path.Combine(_temp.Path, "xuat.md");
            row.ExportCommand.Execute(null);
            string markdown = File.ReadAllText(target.Path, Encoding.UTF8);
            Assert.Contains("# " + ChatTexts.ExportHeaderConversation, markdown);
            Assert.Contains("**" + ChatTexts.ExportRoleUser + ":**", markdown);
            Assert.Contains("vẽ tường bao", markdown);
            Assert.Contains("Đã nghe: vẽ tường bao", markdown);
            Assert.DoesNotContain("Nha A", markdown);
            Assert.DoesNotContain("Du an", markdown);
            Assert.Equal(ChatTexts.ExportDone("xuat.md"), revit.History.Conversations.Feedback);

            target.Path = Path.Combine(_temp.Path, "xuat.txt");
            row.ExportCommand.Execute(null);
            string text = File.ReadAllText(target.Path, Encoding.UTF8);
            Assert.DoesNotContain("**", text);
            Assert.DoesNotContain("# ", text);
            Assert.Contains(ChatTexts.ExportRoleUser + ":", text);
        }

        [Fact]
        public async Task Export_CancelledOrUnavailableOrUnwritable_ReportsAndNeverThrows()
        {
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            await revit.SayAsync("a");
            revit.Chat.NewConversation();
            revit.History.Conversations.IsOpen = true;
            ConversationRowViewModel row = revit.History.Conversations.Rows.Single();

            row.ExportCommand.Execute(null); // chưa gắn hộp lưu file
            Assert.Equal(ChatTexts.ExportUnavailable, revit.History.Conversations.Feedback);

            var target = new FakeExport();
            revit.History.AttachExportTarget(target);
            revit.History.Conversations.Feedback = string.Empty;
            row.ExportCommand.Execute(null); // khách bấm Huỷ
            Assert.Equal(1, target.Asked);
            Assert.Equal(string.Empty, revit.History.Conversations.Feedback);

            target.Path = Path.Combine(_temp.Path, "khong-co-thu-muc", "x.md");
            row.ExportCommand.Execute(null);
            Assert.Equal(ChatTexts.ExportFailed, revit.History.Conversations.Feedback);
        }

        [Fact]
        public void Title_IsTheFirstLineOfTheFirstUserMessage_Short_OneLine()
        {
            var messages = new List<ChatHistoryMessage>
            {
                new ChatHistoryMessage(HistoryRole.System, "chào"),
                new ChatHistoryMessage(HistoryRole.User, "  Vẽ\ttường\r\n   bao quanh\u0007 " + new string('x', 200)),
            };
            string title = ChatHistoryController.TitleOf(messages);
            Assert.StartsWith("Vẽ tường bao quanh xxx", title);
            Assert.True(title.Length <= HistoryLimits.TitleMaxChars + 1);
            Assert.True(title.IndexOf('\n') < 0 && title.IndexOf('\u0007') < 0); // so từng ký tự (so chuỗi theo văn hoá bỏ qua ký tự điều khiển)
            Assert.Equal(ChatTexts.ConversationUntitled, ChatHistoryController.TitleOf(new[] { new ChatHistoryMessage(HistoryRole.System, "x") }));
        }

        // ---------------- định dạng file và giới hạn ----------------

        [Fact]
        public void OldFormatFile_WithoutArchived_StillLoads_AndABadArchivedEntryIsSkippedNotTheWholeFile()
        {
            string oldFile = "{\"format\":1,\"creationGuid\":\"g\",\"lastOpened\":\"2026-12-01T00:00:00Z\",\"sessionId\":null,\"sessionCode\":null,\"sessionAt\":null,"
                + "\"messages\":[{\"role\":\"user\",\"text\":\"a\"}]}";
            Assert.True(JsonParser.TryParse(oldFile, 1 << 20, out JsonValue root));
            ChatHistoryRecord record = ChatHistoryRecord.FromJson(root)!;
            Assert.Single(record.Messages);
            Assert.Empty(record.Archived);

            string withBad = oldFile.TrimEnd('}') + ",\"archived\":["
                + "{\"id\":\"khong-hop-le\",\"title\":\"x\",\"updated\":\"2026-12-01T00:00:00Z\",\"messages\":[{\"role\":\"user\",\"text\":\"b\"}]},"
                + "{\"id\":\"" + new string('a', 32) + "\",\"title\":\"tốt\",\"updated\":\"2026-12-01T00:00:00Z\",\"sessionId\":\"../../etc\",\"messages\":[{\"role\":\"user\",\"text\":\"c\"}]},"
                + "{\"id\":\"" + new string('b', 32) + "\",\"title\":\"hỏng\",\"updated\":\"2026-12-01T00:00:00Z\",\"messages\":[{\"role\":\"lạ\",\"text\":\"d\"}]}"
                + "]}";
            Assert.True(JsonParser.TryParse(withBad, 1 << 20, out JsonValue root2));
            ChatHistoryRecord record2 = ChatHistoryRecord.FromJson(root2)!;
            Assert.Single(record2.Messages);
            ArchivedConversation kept = Assert.Single(record2.Archived);
            Assert.Equal("tốt", kept.Title);
            Assert.Null(kept.SessionId); // mã phiên sai định dạng bị bỏ như ở cuộc đang mở
        }

        [Fact]
        public void FileFromAnotherProgram_HostileTitles_AreCleanedToOneShortLine()
        {
            string longTitle = new string('x', 200000);
            string file = "{\"format\":1,\"creationGuid\":\"g\",\"lastOpened\":\"2026-12-01T00:00:00Z\",\"title\":\"a\\nb\\u0007c\","
                + "\"messages\":[{\"role\":\"user\",\"text\":\"a\"}],\"archived\":["
                + "{\"id\":\"" + new string('a', 32) + "\",\"title\":\"d\\r\\nong\\u0007\\u202Ehai\",\"updated\":\"2026-12-01T00:00:00Z\",\"messages\":[{\"role\":\"user\",\"text\":\"c\"}]},"
                + "{\"id\":\"" + new string('b', 32) + "\",\"title\":\"" + longTitle + "\",\"updated\":\"2026-12-01T00:00:00Z\",\"messages\":[{\"role\":\"user\",\"text\":\"c\"}]}]}";
            Assert.True(JsonParser.TryParse(file, 1 << 22, out JsonValue root));
            ChatHistoryRecord record = ChatHistoryRecord.FromJson(root)!;
            Assert.Equal("a b c", record.Title);
            Assert.Equal(2, record.Archived.Count);
            Assert.Equal("d ong hai", record.Archived[0].Title.Replace("\u202E", string.Empty));
            Assert.True(record.Archived[1].Title.Length <= HistoryLimits.TitleMaxChars + 1);
        }

        [Fact]
        public void Fit_DropsTheOldestArchivedFirst_WhenTheFileIsTooBig_AndKeepsTheActiveOne()
        {
            var record = new ChatHistoryRecord { CreationGuid = "g", LastOpened = DateTimeOffset.UtcNow };
            record.Messages.Add(new ChatHistoryMessage(HistoryRole.User, "đang mở"));
            string big = new string('x', 700 * 1024);
            for (int i = 0; i < 15; i++) // 15 x 700 KB = 10,5 MB, trên giới hạn 8 MB
            {
                var archived = new ArchivedConversation(new string((char)('a' + i), 32), "cuộc " + i, DateTimeOffset.UtcNow);
                archived.Messages.Add(new ChatHistoryMessage(HistoryRole.User, big));
                record.Archived.Add(archived);
            }

            ChatHistoryRecord fitted = ChatHistoryStore.Fit(record);
            Assert.True(ChatHistoryStore.Serialize(fitted).Length <= HistoryLimits.HistoryMaxFileBytes);
            Assert.Single(fitted.Messages);
            Assert.Equal("đang mở", fitted.Messages[0].Text);
            Assert.True(fitted.Archived.Count > 0 && fitted.Archived.Count < 15);
            Assert.Equal("cuộc 0", fitted.Archived[0].Title); // giữ cái mới nhất (đầu danh sách), bỏ cái cũ nhất (cuối danh sách)
        }

        [Fact]
        public void Store_KeepsAFileWithOnlyArchivedConversations_ButDeletesAnEmptyOne()
        {
            var store = new ChatHistoryStore(_temp.Path, () => _now);
            string code = _a.HistoryCode!;
            var onlyArchived = new ChatHistoryRecord { CreationGuid = "g" };
            var archived = new ArchivedConversation(new string('c', 32), "t", _now);
            archived.Messages.Add(new ChatHistoryMessage(HistoryRole.User, "x"));
            onlyArchived.Archived.Add(archived);
            store.Save(code, onlyArchived);
            Assert.True(File.Exists(store.PathOf(code)));

            store.Save(code, new ChatHistoryRecord { CreationGuid = "g" });
            Assert.False(File.Exists(store.PathOf(code)));
        }

        [Fact]
        public async Task OpenList_UsesNoLinkAndOnlyTheOneHistoryFilePerProject()
        {
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            await revit.SayAsync("a");
            revit.Chat.NewConversation();
            await revit.SayAsync("b");
            revit.Chat.NewConversation();
            string[] files = Directory.GetFiles(revit.Store.Directory);
            Assert.Single(files); // một file duy nhất cho file dự án, không file riêng từng cuộc
            string json = File.ReadAllText(files[0], Encoding.UTF8);
            Assert.DoesNotContain("Nha A", json);
            Assert.DoesNotContain("Du an", json);
        }

        [Fact]
        public async Task Esc_ClosesTheList_BeforeStopping()
        {
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            revit.History.Conversations.IsOpen = true;
            bool used = revit.Chat.HandleShortcut(ChatShortcutKey.Escape, false, false, false, false, false);
            Assert.True(used);
            Assert.False(revit.History.Conversations.IsOpen);
        }

        // ---------------- U12: Tiếp tục việc dở ----------------

        private sealed class LimitBackend : IChatBackend
        {
            public bool Fail { get; set; } = true;

            public List<string> Texts { get; } = new List<string>();

            public string ModeDescription => "thử";

            public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
            {
                Texts.Add(request.Text);
                if (Fail)
                {
                    throw new ChatBackendException(AgentTexts.UsageLimit(null), ChatFailureKind.UsageLimit);
                }

                sink.AppendText("xong");
                return Task.CompletedTask;
            }

            public void ResetConversation()
            {
            }
        }

        private static async Task SayAsync(ChatViewModel chat, string text)
        {
            chat.InputText = text;
            chat.Send();
            await chat.CurrentTurn;
        }

        [Fact]
        public async Task UsageLimit_ShowsContinueCard_AndTheButtonSendsTheFixedSentenceAsANormalTurn()
        {
            var backend = new LimitBackend();
            var chat = new ChatViewModel(backend, new InlineUiDispatcher(), null, new HistoryPrompts());
            Assert.False(chat.HasContinueCard);

            await SayAsync(chat, "dựng nhà");
            Assert.True(chat.HasContinueCard);
            Assert.True(chat.ContinueCommand.CanExecute(null));

            backend.Fail = false;
            chat.ContinueCommand.Execute(null);
            await chat.CurrentTurn;

            Assert.Equal(new[] { "dựng nhà", ChatTexts.ContinueMessage }, backend.Texts);
            Assert.Equal("Hãy tiếp tục việc vừa dang dở.", ChatTexts.ContinueMessage);
            Assert.False(chat.HasContinueCard);
            Assert.Contains(chat.Messages, m => m.Role == ChatRole.User && m.Text == ChatTexts.ContinueMessage);
        }

        [Fact]
        public async Task ContinueCard_GoesAwayOnDismissNewTurnAndNewConversation_AndOtherErrorsNeverShowIt()
        {
            var backend = new LimitBackend();
            var chat = new ChatViewModel(backend, new InlineUiDispatcher(), null, new HistoryPrompts());
            await SayAsync(chat, "a");
            chat.ContinueDismissCommand.Execute(null);
            Assert.False(chat.HasContinueCard);

            await SayAsync(chat, "b");
            Assert.True(chat.HasContinueCard);
            backend.Fail = false;
            await SayAsync(chat, "c");
            Assert.False(chat.HasContinueCard);

            backend.Fail = true;
            await SayAsync(chat, "d");
            Assert.True(chat.HasContinueCard);
            chat.NewConversation();
            Assert.False(chat.HasContinueCard);

            var other = new ThrowingBackend();
            var chat2 = new ChatViewModel(other, new InlineUiDispatcher(), null, new HistoryPrompts());
            await SayAsync(chat2, "x");
            Assert.False(chat2.HasContinueCard);
        }

        private sealed class ThrowingBackend : IChatBackend
        {
            public string ModeDescription => "thử";

            public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken) =>
                throw new ChatBackendException(AgentTexts.ServerBusy);

            public void ResetConversation()
            {
            }
        }

        // ---------------- đổi tên cuộc trò chuyện (đợt C, chốt 15/12/2026) ----------------

        [Fact]
        public async Task Rename_Archived_PersistsAndSearchFindsTheNewName()
        {
            HistoryChat first = Open();
            first.History.ActivateDocument(_a);
            await first.SayAsync("vẽ tường nhà A");
            first.Chat.NewConversation();
            await first.SayAsync("thêm cửa");
            first.History.Conversations.IsOpen = true;
            ConversationRowViewModel row = first.History.Conversations.Rows.Single(r => !r.IsCurrent);

            row.RenameCommand.Execute(null);
            Assert.True(row.IsRenaming);
            Assert.Equal(HistoryLimits.TitleMaxChars, row.TitleMaxLength);
            row.EditText = "Phương án móng băng";
            row.ConfirmRenameCommand.Execute(null);

            Assert.Contains(first.History.Conversations.Rows, r => r.Line.StartsWith("Phương án móng băng"));
            first.History.Conversations.Query = "mong bang";
            Assert.Single(first.History.Conversations.Rows);
            first.History.Flush();

            HistoryChat second = Open(new FakeSessionBackend());
            second.History.ActivateDocument(_a);
            second.History.Conversations.IsOpen = true;
            Assert.Contains(second.History.Conversations.Rows, r => r.Line.StartsWith("Phương án móng băng"));
            // Nội dung và mã phiên không đổi.
            second.History.OpenConversation(second.History.Conversations.Rows.Single(r => r.Line.StartsWith("Phương án móng băng")).Id);
            Assert.Contains("U:vẽ tường nhà A", second.Shown);
        }

        [Fact]
        public async Task Rename_Current_PersistsInTheSameFile_AndMovesWithTheConversation()
        {
            HistoryChat first = Open();
            first.History.ActivateDocument(_a);
            await first.SayAsync("vẽ tường nhà A");
            first.History.Conversations.IsOpen = true;
            first.History.Conversations.Rows.Single().RenameCommand.Execute(null);
            first.History.Conversations.Rows.Single().EditText = "Tầng một";
            first.History.Conversations.Rows.Single().ConfirmRenameCommand.Execute(null);
            first.History.Flush();

            string json = File.ReadAllText(first.Store.PathOf(_a.HistoryCode!));
            Assert.Matches("\"title\":\\s*\"Tầng một\"", json);
            Assert.Contains("\"format\":1", json.Replace(" ", string.Empty));

            HistoryChat second = Open(new FakeSessionBackend());
            second.History.ActivateDocument(_a);
            second.History.Conversations.IsOpen = true;
            Assert.StartsWith("Tầng một", second.History.Conversations.Rows.Single().Line);

            // Cất đi thì tên đi theo.
            second.Chat.NewConversation();
            Assert.StartsWith("Tầng một", second.History.Conversations.Rows.Single().Line);
        }

        [Fact]
        public async Task Rename_EmptyKeepsTheOldName_AndLongNameIsCutAtTheLimit()
        {
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            await revit.SayAsync("vẽ tường nhà A");
            revit.History.Conversations.IsOpen = true;
            ConversationRowViewModel row = revit.History.Conversations.Rows.Single();

            row.RenameCommand.Execute(null);
            row.EditText = string.Empty;
            row.ConfirmRenameCommand.Execute(null);
            Assert.False(row.IsRenaming);
            Assert.StartsWith("vẽ tường nhà A", revit.History.Conversations.Rows.Single().Line);

            row = revit.History.Conversations.Rows.Single();
            row.RenameCommand.Execute(null);
            row.EditText = new string('x', HistoryLimits.TitleMaxChars + 30); // view model cũng cắt, không chỉ ô nhập
            Assert.Equal(HistoryLimits.TitleMaxChars, row.EditText.Length);
            Assert.False(revit.History.RenameConversation("current", new string('y', 500)) == false);
            Assert.Contains(new string('y', HistoryLimits.TitleMaxChars) + " —", revit.History.Conversations.Rows.Single().Line);
        }

        [Fact]
        public async Task Rename_IsDisabled_WhenHistoryIsOff_AndNothingChangesInMemory()
        {
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            await revit.SayAsync("vẽ tường nhà A");
            revit.History.ToggleEnabledCommand.Execute(null); // tắt lịch sử (chưa hỏi gì thêm)
            Assert.False(revit.History.IsEnabled);

            revit.History.Conversations.IsOpen = true;
            ConversationRowViewModel row = revit.History.Conversations.Rows.Single();
            Assert.False(row.CanRename);
            Assert.False(row.RenameCommand.CanExecute(null));
            Assert.Equal(ChatTexts.ConversationRenameDisabledToolTip, row.RenameToolTip);
            row.RenameCommand.Execute(null);
            Assert.False(row.IsRenaming);
            Assert.False(revit.History.RenameConversation("current", "Tên mới"));
            Assert.StartsWith("vẽ tường nhà A", revit.History.Conversations.Rows.Single().Line);
        }

        [Fact]
        public async Task Rename_IsDisabled_ForAnUnsavedRevitFile_AndEnabledOnceSaved()
        {
            HistoryChat revit = Open();
            ProjectIdentity unsaved = Docs.Unsaved("doc:7");
            revit.History.ActivateDocument(unsaved);
            await revit.SayAsync("vẽ tường");
            revit.History.Conversations.IsOpen = true;
            ConversationRowViewModel row = revit.History.Conversations.Rows.Single();
            Assert.False(row.CanRename);
            Assert.Equal(ChatTexts.ConversationRenameDisabledToolTip, row.RenameToolTip);
            Assert.False(revit.History.RenameConversation("current", "Tên mới"));
            Assert.StartsWith("vẽ tường", revit.History.Conversations.Rows.Single().Line);

            revit.History.ActivateDocument(_a);
            await revit.SayAsync("vẽ tường nhà A");
            revit.History.Conversations.IsOpen = true;
            Assert.True(revit.History.Conversations.Rows.Single().CanRename);
        }

        [Fact]
        public async Task Rename_OtherRules_DuplicateAllowed_ControlCharsCollapsed_BlankKeepsOld()
        {
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            await revit.SayAsync("vẽ tường nhà A");
            revit.Chat.NewConversation();
            await revit.SayAsync("thêm cửa");
            revit.History.Conversations.IsOpen = true;
            Assert.True(revit.History.RenameConversation("current", "Trùng tên"));
            string archivedId = revit.History.Conversations.Rows.Single(r => !r.IsCurrent).Id;
            Assert.True(revit.History.RenameConversation(archivedId, "Trùng tên"));
            Assert.Equal(2, revit.History.Conversations.Rows.Count(r => r.Line.StartsWith("Trùng tên")));
            Assert.True(revit.History.RenameConversation("current", "Dòng một\r\nDòng\thai\u0007 ba"));
            Assert.StartsWith("Dòng một Dòng hai ba", revit.History.Conversations.Rows.Single(r => r.IsCurrent).Line);
            Assert.False(revit.History.RenameConversation("current", "   \t "));
            Assert.StartsWith("Dòng một Dòng hai ba", revit.History.Conversations.Rows.Single(r => r.IsCurrent).Line);
        }

        [Fact]
        public void HistoryFile_Limit_Is8Megabytes()
        {
            Assert.Equal(8 * 1024 * 1024, HistoryLimits.HistoryMaxFileBytes);
        }

        [Fact]
        public void UsageLimitFailure_IsRecognisedByTheMapper_WithAndWithoutResetTime()
        {
            var limit = Assert.IsType<RateLimitEvent>(ClaudeStreamParser.Parse(StreamSamples.RateLimitRejected));
            TurnFailure? withTime = ClaudeErrorMapper.Map(new TurnFacts { RejectedRateLimit = limit, Result = ParseResult(StreamSamples.ResultErrorDuringExecution) });
            Assert.Equal(ChatFailureKind.UsageLimit, withTime!.Kind);
            Assert.Contains("Hạn mức làm mới lúc", withTime.Message);

            TurnFailure? credits = ClaudeErrorMapper.Map(new TurnFacts
            {
                RejectedRateLimit = Assert.IsType<RateLimitEvent>(ClaudeStreamParser.Parse(
                    "{\"type\":\"rate_limit_event\",\"rate_limit_info\":{\"status\":\"rejected\",\"errorCode\":\"credits_required\"}}")),
            });
            Assert.Equal(ChatFailureKind.Other, credits!.Kind); // hết tín dụng không phải hết hạn mức: chờ cũng không mở lại
        }

        private static ResultEvent ParseResult(string json) => Assert.IsType<ResultEvent>(ClaudeStreamParser.Parse(json));
    }
}
