using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Tests.Agent;
using Xunit;

namespace AIchatREVIT.Tests.Chat.History
{
    /// <summary>
    /// Bước test đợt N7 (agent khác agent đã viết lịch sử trò chuyện): thử phá file lịch sử (mã phiên giả làm cờ dòng lệnh, JSON
    /// lồng sâu, file quá cỡ, lối tắt tới file), đổi / đóng file khi Claude đang trả lời (kể cả Revit cho tài liệu mới trùng mã
    /// GetHashCode), tin có bảng rất dài so với giới hạn 8 MB, file cài đặt rất lớn, và nối sự kiện đóng file của Revit. Thư mục tạm
    /// ngẫu nhiên; dispatcher xếp hàng như WPF (<see cref="QueuedUiDispatcher"/>, ghi chú bước gộp G3).
    /// </summary>
    public sealed class HistoryAttackTests : IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();
        private readonly ProjectIdentity _a = Docs.File("doc:1", @"C:\Du an\Nha A.rvt");
        private readonly ProjectIdentity _b = Docs.File("doc:2", @"C:\Du an\Nha B.rvt", "6f1c2a3b-0000-4000-8000-00000000000b");
        private readonly DateTimeOffset _now = DateTimeOffset.UtcNow;

        public void Dispose() => _temp.Dispose();

        private HistoryChat Open(FakeSessionBackend? backend = null, QueuedUiDispatcher? dispatcher = null) =>
            new HistoryChat(_temp.Path, backend, dispatcher, () => _now, new MemoryChatHistorySettings());

        private static async Task TurnAsync(HistoryChat revit, QueuedUiDispatcher dispatcher, string text)
        {
            revit.Chat.InputText = text;
            Assert.True(revit.Chat.CanSend);
            revit.Chat.Send();
            await revit.Chat.CurrentTurn;
            Pump(dispatcher);
            Assert.False(revit.Chat.IsRunning);
        }

        private static void Pump(QueuedUiDispatcher dispatcher)
        {
            for (int i = 0; i < 6; i++)
            {
                dispatcher.Pump();
            }
        }

        private static FakeSessionBackend Gated() =>
            new FakeSessionBackend { Gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously) };

        // ---------- Mã phiên trong file lịch sử ----------

        [Theory]
        [InlineData("--settings={\"hooks\":{}}")]
        [InlineData("--dangerously-skip-permissions")]
        [InlineData("-r")]
        [InlineData("phien 1 --add-dir C:\\")]
        [InlineData("phien\"1")]
        [InlineData("..\\..\\x")]
        [InlineData("phien\n1")]
        [InlineData(" ")]
        public void TamperedSessionId_IsNeverResumed_ButTheMessagesStillShow(string sessionId)
        {
            // File lịch sử nằm trong hồ sơ của người dùng, phần mềm khác sửa được. Giá trị của --resume là tuỳ chọn: mã bắt đầu bằng
            // "-" mà đưa nguyên vào dòng lệnh thì Claude Code hiểu thành một cờ riêng (vd --settings=… bật lại hook).
            var backend = new FakeSessionBackend();
            var store = new ChatHistoryStore(_temp.Path, () => _now);
            var record = new ChatHistoryRecord
            {
                CreationGuid = _a.CreationGuid,
                SessionId = sessionId,
                SessionCode = backend.ResumeCode,
                SessionAt = _now,
            };
            record.Messages.Add(new ChatHistoryMessage(HistoryRole.User, "vẽ tường"));
            store.Save(_a.HistoryCode!, record);

            HistoryChat revit = Open(backend);
            revit.History.ActivateDocument(_a);

            Assert.Null(backend.CurrentSessionId);
            Assert.Contains("U:vẽ tường", revit.Shown);
            Assert.Null(revit.Store.Load(_a.HistoryCode!, _a.CreationGuid).Record!.SessionId);
        }

        [Theory]
        [InlineData("6f1c2a3b-0000-4000-8000-00000000000a")]
        [InlineData("phien_1.2")]
        public void UsualSessionId_IsResumed(string sessionId)
        {
            var backend = new FakeSessionBackend();
            var store = new ChatHistoryStore(_temp.Path, () => _now);
            var record = new ChatHistoryRecord { CreationGuid = _a.CreationGuid, SessionId = sessionId, SessionCode = backend.ResumeCode, SessionAt = _now };
            record.Messages.Add(new ChatHistoryMessage(HistoryRole.User, "vẽ tường"));
            store.Save(_a.HistoryCode!, record);

            Open(backend).History.ActivateDocument(_a);
            Assert.Equal(sessionId, backend.CurrentSessionId);
        }

        [Fact]
        public void SessionIdLongerThanTheLimit_IsDropped()
        {
            Assert.True(ChatHistoryRecord.IsSessionId(new string('a', ChatHistoryRecord.MaxSessionIdChars)));
            Assert.False(ChatHistoryRecord.IsSessionId(new string('a', ChatHistoryRecord.MaxSessionIdChars + 1)));
            Assert.False(ChatHistoryRecord.IsSessionId("phiên-1")); // chữ có dấu: không phải mã của Claude Code
            Assert.False(ChatHistoryRecord.IsSessionId(null));
        }

        // ---------- Đóng / đổi file khi Claude đang trả lời ----------

        [Fact]
        public async Task ClosingTheFileWhileAnswering_WaitsForTheTurn_ThenSavesTheAnswerAndForgetsIt()
        {
            var dispatcher = new QueuedUiDispatcher();
            FakeSessionBackend backend = Gated();
            HistoryChat revit = Open(backend, dispatcher);
            revit.History.ActivateDocument(_a);
            Pump(dispatcher);

            revit.Chat.InputText = "vẽ lâu";
            revit.Chat.Send();
            revit.History.CloseDocument(_a.RuntimeKey);
            Assert.Contains("U:vẽ lâu", revit.Shown); // chưa đổi khi Claude còn trả lời
            Assert.Equal(_a.RuntimeKey, revit.History.ActiveProject!.RuntimeKey);

            backend.Gate!.SetResult(true);
            await revit.Chat.CurrentTurn;
            Pump(dispatcher);

            Assert.Null(revit.History.ActiveProject);
            Assert.Empty(revit.Shown);
            Assert.Equal(1, revit.History.ConversationCount);
            Assert.Equal(new[] { "U:vẽ lâu", "A:Đã nghe: vẽ lâu" }, revit.Saved(_a));
        }

        [Fact]
        public async Task FileClosedWhileAnswering_ThenANewFileWithTheSameRevitKey_KeepsItsOwnHistory()
        {
            // Revit tạo mã GetHashCode khi mở file; tài liệu mới mở có thể trùng mã của tài liệu vừa đóng. Cuộc trò chuyện của file
            // đã đóng (lượt còn chạy) không được nhận danh tính của file mới rồi ghi đè lịch sử của file mới.
            ProjectIdentity reused = Docs.File(_a.RuntimeKey, @"C:\Du an\Nha C.rvt", "6f1c2a3b-0000-4000-8000-00000000000c");
            HistoryChat earlier = Open();
            earlier.History.ActivateDocument(reused);
            await earlier.SayAsync("lịch sử riêng của nhà C");
            earlier.History.Flush();
            ChatHistoryRecord ofC = earlier.Record(reused);
            ofC.SessionId = "phien-cua-nha-c";
            earlier.Store.Save(reused.HistoryCode!, ofC);

            var dispatcher = new QueuedUiDispatcher();
            FakeSessionBackend backend = Gated();
            HistoryChat revit = Open(backend, dispatcher);
            revit.History.ActivateDocument(_a);
            Pump(dispatcher);
            revit.Chat.InputText = "câu của nhà A";
            revit.Chat.Send();

            revit.History.CloseDocument(_a.RuntimeKey);
            revit.History.ActivateDocument(reused);
            revit.History.DocumentIdentityChanged(reused);
            Assert.Equal(new[] { "U:lịch sử riêng của nhà C", "A:Đã nghe: lịch sử riêng của nhà C" }, revit.Saved(reused));

            backend.Gate!.SetResult(true);
            await revit.Chat.CurrentTurn;
            Pump(dispatcher);

            Assert.Equal(new[] { "U:câu của nhà A", "A:Đã nghe: câu của nhà A" }, revit.Saved(_a));
            Assert.Equal(new[] { "U:lịch sử riêng của nhà C", "A:Đã nghe: lịch sử riêng của nhà C" }, revit.Saved(reused));
            Assert.Equal(reused.HistoryCode, revit.History.ActiveProject!.HistoryCode);
            Assert.Contains("U:lịch sử riêng của nhà C", revit.Shown);
            Assert.DoesNotContain(revit.Shown, t => t.Contains("nhà A"));
            Assert.Equal("phien-cua-nha-c", backend.CurrentSessionId); // nối lại phiên của nhà C, không phải phiên của nhà A
        }

        [Fact]
        public async Task UnsavedFileSavedWhileWaitingForTheTurn_IsFollowedUnderItsSavedName()
        {
            var dispatcher = new QueuedUiDispatcher();
            FakeSessionBackend backend = Gated();
            HistoryChat revit = Open(backend, dispatcher);
            revit.History.ActivateDocument(_a);
            Pump(dispatcher);
            revit.Chat.InputText = "đang chạy";
            revit.Chat.Send();

            ProjectIdentity unsaved = Docs.Unsaved("doc:5");
            revit.History.ActivateDocument(unsaved);
            ProjectIdentity saved = Docs.File("doc:5", @"C:\Moi\Nha moi.rvt", unsaved.CreationGuid);
            revit.History.DocumentIdentityChanged(saved); // khách lưu file mới trong lúc Claude còn trả lời ở nhà A

            backend.Gate!.SetResult(true);
            await revit.Chat.CurrentTurn;
            Pump(dispatcher);

            Assert.Equal(saved.HistoryCode, revit.History.ActiveProject!.HistoryCode);
            Assert.Equal(ChatTexts.HistoryStateOn("Nha moi.rvt"), revit.History.StateText);
            backend.Gate = null;
            await TurnAsync(revit, dispatcher, "vẽ ở file mới");
            Assert.Equal(new[] { "U:vẽ ở file mới", "A:Đã nghe: vẽ ở file mới" }, revit.Saved(saved));
        }

        [Fact]
        public async Task SwitchingBackAndForthWhileAnswering_FollowsTheLastFile_WithOneNoticePerWait()
        {
            var dispatcher = new QueuedUiDispatcher();
            FakeSessionBackend backend = Gated();
            HistoryChat revit = Open(backend, dispatcher);
            ProjectIdentity c = Docs.File("doc:3", @"C:\Du an\Nha C.rvt", "6f1c2a3b-0000-4000-8000-00000000000c");
            revit.History.ActivateDocument(_a);
            Pump(dispatcher);
            revit.Chat.InputText = "chạy";
            revit.Chat.Send();

            revit.History.ActivateDocument(_b);
            revit.History.ActivateDocument(c);
            revit.History.ActivateDocument(_a); // quay lại đúng file đang trả lời: thôi chờ đổi
            revit.History.ActivateDocument(_b);
            revit.History.ActivateDocument(c);

            Assert.Equal(2, revit.Shown.Count(t => t == "S:" + ChatTexts.HistorySwitchDeferred));
            backend.Gate!.SetResult(true);
            await revit.Chat.CurrentTurn;
            Pump(dispatcher);

            Assert.Equal(c.RuntimeKey, revit.History.ActiveProject!.RuntimeKey);
            Assert.Equal(new[] { "U:chạy", "A:Đã nghe: chạy" }, revit.Saved(_a));
            Assert.False(File.Exists(revit.Store.PathOf(_b.HistoryCode!)));
        }

        // ---------- Tin rất dài (bảng đính kèm) so với giới hạn 8 MB ----------

        [Fact]
        public async Task ManyLongTableMessages_StayUnderTheFileLimit_AndTheNewestAreKeptIntact()
        {
            var dispatcher = new QueuedUiDispatcher();
            HistoryChat revit = Open(dispatcher: dispatcher);
            revit.History.ActivateDocument(_a);
            Pump(dispatcher);

            // Mỗi câu ~60 000 ký tự (giới hạn bảng dán vào của đợt N8): bảng có dấu tiếng Việt, "|", ngoặc kép, xuống dòng.
            string Table(int n)
            {
                var sb = new StringBuilder("Câu " + n + ": dựng cột theo bảng\n| Tên cột | X (mm) | Y (mm) | Ghi chú \"đặc biệt\" |\n|---|---|---|---|\n");
                int row = 0;
                while (sb.Length < 60000 - 80)
                {
                    sb.Append("| Cột C").Append(row).Append(" | ").Append(row * 3600).Append(" | ").Append(row * 4200).Append(" | tầng ").Append(row % 9).Append(" đổ bê tông |\n");
                    row++;
                }

                return sb.ToString();
            }

            string last = string.Empty;
            for (int i = 1; i <= 80; i++)
            {
                last = Table(i).TrimEnd(); // khung chat bỏ khoảng trắng cuối câu khi gửi
                await TurnAsync(revit, dispatcher, last);
            }

            string path = revit.Store.PathOf(_a.HistoryCode!);
            Assert.True(new FileInfo(path).Length <= HistoryLimits.HistoryMaxFileBytes, "file lịch sử vượt 8 MB");
            ChatHistoryRecord record = revit.Record(_a);
            Assert.True(record.Messages.Count < 160, "phải bỏ bớt tin cũ");
            Assert.Equal(last, record.Messages[record.Messages.Count - 2].Text); // câu mới nhất giữ nguyên từng ký tự
            Assert.Equal("Đã nghe: " + last, record.Messages[record.Messages.Count - 1].Text);
            Assert.DoesNotContain(record.Messages, m => m.Text.EndsWith("[…]", StringComparison.Ordinal));

            // Mở lại Revit: hiện đúng các tin đã giữ, câu cuối đúng từng ký tự.
            HistoryChat again = Open();
            again.History.ActivateDocument(_a);
            Assert.Equal("U:" + last, again.Shown[again.Shown.Count - 2]);
        }

        // ---------- File lịch sử / cài đặt bị phá ----------

        [Fact]
        public void DeeplyNestedOrTooLongJson_IsUnreadable_NotAnException()
        {
            var store = new ChatHistoryStore(_temp.Path, () => _now);
            Directory.CreateDirectory(store.Directory);
            string code = _a.HistoryCode!;
            File.WriteAllText(store.PathOf(code), new string('[', 200000) + new string(']', 200000));
            Assert.Equal(HistoryLoadStatus.Unreadable, store.Load(code, null).Status);

            string deepMessage = "{\"format\":1,\"lastOpened\":\"" + _now.ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture)
                + "\",\"messages\":[{\"role\":\"user\",\"text\":\"x\",\"extra\":" + new string('[', 5000) + new string(']', 5000) + "}]}";
            File.WriteAllText(store.PathOf(code), deepMessage);
            Assert.Equal(HistoryLoadStatus.Unreadable, store.Load(code, null).Status);

            // Ký tự điều khiển, nửa cặp surrogate lẻ trong chữ: đọc được, ghi lại vẫn đọc được.
            var record = new ChatHistoryRecord { LastOpened = _now };
            record.Messages.Add(new ChatHistoryMessage(HistoryRole.User, "a\u0000b\u001bc\ud800d\u2028e"));
            store.Save(code, record);
            Assert.Equal(HistoryLoadStatus.Loaded, store.Load(code, null).Status);
        }

        [Fact]
        public void FileWrittenByAnotherProgram_OverTheWriteLimit_IsReadThenTrimmedOnTheNextSave()
        {
            var store = new ChatHistoryStore(_temp.Path, () => _now);
            Directory.CreateDirectory(store.Directory);
            string code = _a.HistoryCode!;
            string stamp = _now.ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture);
            string big = new string('x', 9 * 1024 * 1024); // dưới giới hạn đọc 16 MB, trên giới hạn ghi 8 MB
            File.WriteAllText(store.PathOf(code), "{\"format\":1,\"lastOpened\":\"" + stamp + "\",\"messages\":[{\"role\":\"user\",\"text\":\"cũ\"},{\"role\":\"assistant\",\"text\":\"" + big + "\"}]}");

            HistoryLoadResult loaded = store.Load(code, null);
            Assert.Equal(HistoryLoadStatus.Loaded, loaded.Status);
            store.Save(code, loaded.Record!);
            Assert.True(new FileInfo(store.PathOf(code)).Length <= HistoryLimits.HistoryMaxFileBytes);
            ChatHistoryMessage only = Assert.Single(store.Load(code, null).Record!.Messages);
            Assert.EndsWith("[…]", only.Text, StringComparison.Ordinal);
        }

        [Fact]
        public void HistoryFileThatIsALinkToAFileElsewhere_IsNeitherReadNorOverwrittenNorDeleted()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                return; // Tạo symlink tới file trên Windows cần quyền riêng; thư mục là junction đã kiểm ở ChatHistoryStoreTests.
            }

#if NET6_0_OR_GREATER
            var store = new ChatHistoryStore(_temp.Path, () => _now);
            Directory.CreateDirectory(store.Directory);
            string code = _a.HistoryCode!;
            string target = Path.Combine(_temp.Path, "tai-lieu-quan-trong.txt");
            File.WriteAllText(target, "giữ nguyên");
            File.CreateSymbolicLink(store.PathOf(code), target);

            Assert.Equal(HistoryLoadStatus.Linked, store.Load(code, null).Status);
            var record = new ChatHistoryRecord();
            record.Messages.Add(new ChatHistoryMessage(HistoryRole.User, "ghi đè?"));
            Assert.Throws<IOException>(() => store.Save(code, record));
            store.Delete(code);
            Assert.True(Assert.Throws<HistoryDeleteException>(() => store.DeleteAll()).Linked); // chốt 22/12/2026: lối tắt thì báo
            Assert.Equal(0, store.Prune());
            Assert.Equal("giữ nguyên", File.ReadAllText(target));
#endif
        }

        [Fact]
        public void SettingsFileThatIsALink_OrHuge_FallsBackToTheDefault_WithoutReadingIt()
        {
            string folder = Path.Combine(_temp.Path, ChatHistorySettingsFile.FolderName);
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, ChatHistorySettingsFile.FileName);

            // Rất lớn (thưa, không chiếm đĩa): không nạp cả file vào bộ nhớ. Trên Windows bỏ phần 3 GB (NTFS không tạo file thưa mặc
            // định); phần nhỏ hơn giới hạn nhưng sai vẫn kiểm.
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                using (FileStream stream = File.Create(path))
                {
                    stream.SetLength(3L * 1024 * 1024 * 1024);
                }

                Assert.Equal(HistoryLimits.HistoryEnabledByDefault, new ChatHistorySettingsFile(_temp.Path).Enabled);
                File.Delete(path);
            }

            File.WriteAllText(path, "{\"enabled\":false" + new string(' ', HistoryLimits.MaxSettingsChars * 4) + "}");
            Assert.Equal(HistoryLimits.HistoryEnabledByDefault, new ChatHistorySettingsFile(_temp.Path).Enabled);

            File.WriteAllText(path, "{\"enabled\":\"false\"}");
            Assert.Equal(HistoryLimits.HistoryEnabledByDefault, new ChatHistorySettingsFile(_temp.Path).Enabled);

            File.WriteAllText(path, "{\"enabled\":false}");
            Assert.False(new ChatHistorySettingsFile(_temp.Path).Enabled);
        }

        [Fact]
        public void TurningTheSwitch_WhenTheSettingsFolderIsBlocked_StillSwitchesForThisSession_AndSaysItOnce()
        {
            File.WriteAllText(Path.Combine(_temp.Path, ChatHistorySettingsFile.FolderName), "không phải thư mục");
            var dispatcher = new QueuedUiDispatcher();
            var settings = new ChatHistorySettingsFile(_temp.Path);
            var revit = new HistoryChat(_temp.Path, null, dispatcher, () => _now, settings);
            revit.History.ToggleEnabledCommand.Execute(null);
            Pump(dispatcher);

            Assert.False(revit.History.IsEnabled);
            Assert.Contains("S:" + ChatTexts.HistoryTurnedOff, revit.Shown);
            Assert.Single(revit.Shown, t => t == "S:" + ChatTexts.HistorySettingSaveFailed);
        }

        // ---------- Các chỗ cấy lỗi chưa có test bắt (bước test N7) ----------

        [Fact]
        public async Task ClearThisFile_WhileSavingIsTurnedOff_StillDeletesWhatWasSavedBefore()
        {
            // "Xoá lịch sử của file này" phải xoá file trên đĩa cả khi công tắc lưu đang tắt (lúc đó lần ghi sau không xoá hộ).
            var settings = new MemoryChatHistorySettings();
            var revit = new HistoryChat(_temp.Path, null, null, () => _now, settings);
            revit.History.ActivateDocument(_a);
            await revit.SayAsync("đã lưu từ trước");
            Assert.True(File.Exists(revit.Store.PathOf(_a.HistoryCode!)));

            revit.History.ToggleEnabledCommand.Execute(null);
            Assert.False(revit.History.IsEnabled);
            revit.History.ClearProjectCommand.Execute(null);
            Assert.False(File.Exists(revit.Store.PathOf(_a.HistoryCode!)));
        }

        [Fact]
        public async Task ClosingRevitWhileAnswering_SavesTheQuestion_ButNotTheHalfWrittenAnswer()
        {
            var dispatcher = new QueuedUiDispatcher();
            var backend = new HalfAnswerBackend();
            var store = new ChatHistoryStore(_temp.Path, () => _now);
            var chat = new ChatViewModel(backend, dispatcher, null, new HistoryPrompts());
            var history = new ChatHistoryController(store, new MemoryChatHistorySettings(), backend);
            chat.AttachHistory(history);
            history.ActivateDocument(_a);
            dispatcher.Pump();

            chat.InputText = "vẽ nhà";
            chat.Send();
            await backend.Started.Task;
            dispatcher.Pump();
            Assert.Contains(chat.Messages, m => m.IsStreaming && m.Text == "đang viết dở");

            history.Flush(); // Revit đóng giữa lượt (ApplicationClosing)
            ChatHistoryRecord record = store.Load(_a.HistoryCode!, _a.CreationGuid).Record!;
            Assert.Equal(new[] { "vẽ nhà" }, record.Messages.Select(m => m.Text));

            backend.Gate.SetResult(true);
            await chat.CurrentTurn;
            Pump(dispatcher);
        }

        [Theory]
        [InlineData("")]
        [InlineData("a")]
        public void HugeMessageOfEmoji_IsCutWithoutSplittingACharacter(string prefix)
        {
            var store = new ChatHistoryStore(_temp.Path, () => _now);
            var record = new ChatHistoryRecord();
            var sb = new StringBuilder(prefix);
            while (sb.Length < HistoryLimits.HistoryMaxFileBytes)
            {
                sb.Append("\U0001F3D7"); // 🏗 (cặp surrogate, 4 byte UTF-8)
            }

            record.Messages.Add(new ChatHistoryMessage(HistoryRole.Assistant, sb.ToString()));
            store.Save(_a.HistoryCode!, record);

            string text = Assert.Single(store.Load(_a.HistoryCode!, null).Record!.Messages).Text;
            Assert.EndsWith("[…]", text, StringComparison.Ordinal);
            for (int i = 0; i < text.Length; i++)
            {
                if (char.IsHighSurrogate(text[i]))
                {
                    Assert.True(i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]), "nửa cặp surrogate lẻ ở vị trí " + i);
                }
            }
        }

        [Fact]
        public async Task OpeningAFileWithoutChatting_StillCountsAsUse_ForTheThirtyDayLimit()
        {
            DateTimeOffset now = _now;
            HistoryChat first = new HistoryChat(_temp.Path, null, null, () => now, new MemoryChatHistorySettings());
            first.History.ActivateDocument(_a);
            await first.SayAsync("tháng trước");

            now = _now.AddDays(HistoryLimits.HistoryKeepDays - 5); // mở xem, không chat
            new HistoryChat(_temp.Path, null, null, () => now, new MemoryChatHistorySettings()).History.ActivateDocument(_a);

            // Đồng hồ của test chạy nhanh hơn đồng hồ máy: đặt giờ sửa file theo đồng hồ của test, như ngoài đời (Prune xem giờ sửa
            // file, Load xem "lastOpened" trong file).
            File.SetLastWriteTimeUtc(first.Store.PathOf(_a.HistoryCode!), now.UtcDateTime);

            now = _now.AddDays(HistoryLimits.HistoryKeepDays + 5); // 35 ngày sau lần chat, 10 ngày sau lần mở
            HistoryChat later = new HistoryChat(_temp.Path, null, null, () => now, new MemoryChatHistorySettings());
            later.History.ActivateDocument(_a);
            Assert.Contains("U:tháng trước", later.Shown);
        }

        [Fact]
        public void Prune_RemovesLeftoverTemporaryFilesOlderThanADay_ButNotOnesBeingWritten()
        {
            var store = new ChatHistoryStore(_temp.Path, () => _now);
            Directory.CreateDirectory(store.Directory);
            string old = store.PathOf(_a.HistoryCode!) + ".1a2b3c4d.tmp";
            string fresh = store.PathOf(_b.HistoryCode!) + ".5e6f7a8b.tmp";
            File.WriteAllText(old, "dở");
            File.WriteAllText(fresh, "đang ghi");
            File.SetLastWriteTimeUtc(old, _now.UtcDateTime.AddDays(-2));
            File.SetLastWriteTimeUtc(fresh, _now.UtcDateTime.AddMinutes(-1));

            store.Prune();
            Assert.False(File.Exists(old));
            Assert.True(File.Exists(fresh));
        }

        /// <summary>Bên trả lời giả: viết dở một đoạn rồi chờ (thử đóng Revit giữa lượt).</summary>
        private sealed class HalfAnswerBackend : AIchatREVIT.Agent.IChatBackend, IChatSessionMemory
        {
            public TaskCompletionSource<bool> Started { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            public TaskCompletionSource<bool> Gate { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            public string ModeDescription => "Chế độ thử viết dở";

            public string? CurrentSessionId => null;

            public string ResumeCode => "ma";

            public void Restore(string? sessionId)
            {
            }

            public void ResetConversation()
            {
            }

            public async Task RunTurnAsync(AIchatREVIT.Agent.ChatTurnRequest request, AIchatREVIT.Agent.IChatTurnSink sink, System.Threading.CancellationToken cancellationToken)
            {
                sink.AppendText("đang viết dở");
                Started.TrySetResult(true);
                await Gate.Task.ConfigureAwait(false);
            }
        }

        // ---------- Nối sự kiện đóng file của Revit ----------

        [Fact]
        public void Static_HistoryHost_ForgetsAFileOnlyWhenRevitReallyClosedIt()
        {
            // DocumentClosing huỷ được (Cancel ở hộp "lưu thay đổi?", add-in khác huỷ); DocumentClosed vẫn được gọi khi việc đóng bị
            // huỷ, kèm Status. Bỏ cuộc trò chuyện ngay ở DocumentClosing thì khung chat trống trong khi file vẫn mở.
            string host = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "HistoryHost.cs"));
            Assert.Contains("DocumentClosed += OnDocumentClosed;", host);
            Assert.Contains("DocumentClosed -= OnDocumentClosed;", host);

            string closing = Body(host, "OnDocumentClosing");
            Assert.DoesNotContain("CloseDocument", closing);
            Assert.Contains("e.DocumentId", closing);

            // Lỗi F5: phần quyết định chuyển sang HistoryEventRouter; HistoryHost chỉ chuyển DocumentId và Status.
            string closed = Body(host, "OnDocumentClosed");
            Assert.Contains("Router.DocumentClosed(e.DocumentId, e.Status == RevitAPIEventStatus.Succeeded)", closed);
            string router = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat.Core", "History", "HistoryEventRouter.cs"));
            int status = router.IndexOf("_closing.Closed(documentId, succeeded)", StringComparison.Ordinal);
            int close = router.IndexOf("_controller?.CloseDocument(", StringComparison.Ordinal);
            Assert.True(status >= 0 && close > status, "chỉ đóng cuộc trò chuyện khi Revit báo đóng xong (Status Succeeded)");
        }

        private static string Body(string source, string method)
        {
            Match match = Regex.Match(source, @"private static void " + method + @"\(object\? sender, [A-Za-z]+ e\)\s*\{");
            Assert.True(match.Success, "không thấy hàm " + method);
            int depth = 0;
            for (int i = match.Index + match.Length - 1; i < source.Length; i++)
            {
                depth += source[i] == '{' ? 1 : source[i] == '}' ? -1 : 0;
                if (depth == 0)
                {
                    return source.Substring(match.Index, i - match.Index + 1);
                }
            }

            throw new InvalidOperationException("hàm không đóng ngoặc");
        }
    }
}
