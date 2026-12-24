using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using Xunit;

namespace AIchatREVIT.Tests.Chat.History
{
    /// <summary>
    /// Đợt sửa nhỏ 23/12/2026: (i) "Chỉ gỡ cuộc đó": xoá một cuộc chỉ gỡ đúng cuộc đó khỏi bản giữ; (ii) file chính hỏng mà cuộc
    /// chưa từng lên đĩa thì vẫn xoá được; (iii) mỗi file hỏng chỉ báo một lần.
    /// </summary>
    public sealed partial class LichSuF5Tests
    {
        private static readonly DateTimeOffset T0 = new DateTimeOffset(2026, 12, 23, 8, 0, 0, TimeSpan.Zero);

        private string Tmp => Json + ".0a1b2c3d.tmp";

        private string Notices => Path.Combine(Path.Combine(_temp.Path, ChatHistorySettingsFile.FolderName), ChatHistoryStore.NoticeFileName);

        private static ChatHistoryMessage[] Talk(int? minute, params string[] texts) => texts
            .Select((t, i) => new ChatHistoryMessage(i % 2 == 0 ? HistoryRole.User : HistoryRole.Assistant, t, false,
                minute.HasValue ? T0.AddMinutes(minute.Value).AddSeconds(i) : (DateTimeOffset?)null))
            .ToArray();

        private static ArchivedConversation Filed(string title, ChatHistoryMessage[] messages, string? session = null)
        {
            var one = new ArchivedConversation(Guid.NewGuid().ToString("N"), title, T0) { SessionId = session };
            one.Messages.AddRange(messages);
            return one;
        }

        private static byte[] Bytes(string guid, ChatHistoryMessage[] active, params ArchivedConversation[] archived)
        {
            var record = new ChatHistoryRecord { CreationGuid = guid, LastOpened = DateTimeOffset.UtcNow };
            record.Messages.AddRange(active);
            record.Archived.AddRange(archived);
            return ChatHistoryStore.Serialize(record);
        }

        private void Put(string path, byte[] bytes)
        {
            Directory.CreateDirectory(Store.Directory);
            File.WriteAllBytes(path, bytes);
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-10));
        }

        /// <summary>Các cuộc trong một file: mỗi cuộc là các câu nối bằng "+", cuộc đang mở trước.</summary>
        private static List<string> Talks(string path)
        {
            Assert.True(AIchatREVIT.Json.JsonParser.TryParse(File.ReadAllText(path), (int)HistoryLimits.MaxReadBytes, out var root));
            ChatHistoryRecord record = ChatHistoryRecord.FromJson(root)!;
            return new[] { record.Messages }.Concat(record.Archived.Select(a => a.Messages))
                .Where(m => m.Count > 0).Select(m => string.Join("+", m.Select(x => x.Text))).ToList();
        }

        private void DeleteTalk(HistoryChat window, string title)
        {
            window.History.Conversations.IsOpen = true;
            window.History.Conversations.Rows.Single(r => r.Title == title).DeleteCommand.Execute(null);
            _queue.Pump();
        }

        private HistoryChat Opened(string guid)
        {
            HistoryChat window = Window();
            Go(window, Doc(guid));
            _queue.Pump();
            return window;
        }

        /// <summary>File chính lành: cuộc "xoa" đã cất, cuộc đang mở "o lai".</summary>
        private ArchivedConversation Healthy(ChatHistoryMessage[] target, string? session = null)
        {
            ArchivedConversation filed = Filed(target[0].Text, target, session);
            Put(Json, Bytes(Old, Talk(50, "o lai", "vang"), filed));
            return filed;
        }

        // ---- (i) Chỉ gỡ cuộc đó ----

        [Theory]
        [InlineData("same-id")]
        [InlineData("open-in-copy")]
        [InlineData("shorter")]
        [InlineData("trimmed")]
        public async Task DeleteOne_RemovesOnlyThatConversationFromTheKeptCopyAndTemporaryFiles(string shape)
        {
            ChatHistoryMessage[] target = Talk(1, "xoa", "a", "xoa tiep", "b");
            ArchivedConversation filed = Healthy(target);
            ChatHistoryMessage[] one = Talk(10, "giu mot", "c");
            ChatHistoryMessage[] two = Talk(20, "giu hai", "d");
            ChatHistoryMessage[] older = Talk(0, "truoc", "f").Concat(target.Take(2)).ToArray();
            byte[] copy = shape == "same-id"
                ? Bytes(Third, one, filed, Filed("giu hai", two))
                : Bytes(Third, shape == "shorter" ? target.Take(2).ToArray() : shape == "trimmed" ? older : target,
                    Filed("giu mot", one), Filed("giu hai", two));
            Put(Kept, copy);
            Put(Tmp, copy);
            File.SetLastWriteTimeUtc(Tmp, DateTime.UtcNow.AddHours(-1)); // quá một ngày thì lúc mở khung chat đã dọn
            DateTime keptAt = File.GetLastWriteTimeUtc(Kept), tmpAt = File.GetLastWriteTimeUtc(Tmp);

            DeleteTalk(Opened(Old), "xoa");
            await Task.CompletedTask;

            Assert.Equal(new[] { "giu mot+c", "giu hai+d" }, Talks(Kept));
            Assert.Equal(new[] { "giu mot+c", "giu hai+d" }, Talks(Tmp));
            Assert.Equal(keptAt, File.GetLastWriteTimeUtc(Kept));
            Assert.Equal(tmpAt, File.GetLastWriteTimeUtc(Tmp));
            Assert.Equal(new[] { "o lai+vang" }, Talks(Json));
        }

        [Fact]
        public void DeleteOne_KeepsALongerContinuationUnderAnotherId()
        {
            ChatHistoryMessage[] target = Talk(1, "xoa", "a");
            Healthy(target);
            Put(Kept, Bytes(Third, target.Concat(Talk(3, "noi tiep o noi khac", "e")).ToArray()));
            byte[] before = File.ReadAllBytes(Kept);

            DeleteTalk(Opened(Old), "xoa");

            Assert.Equal(before, File.ReadAllBytes(Kept));
        }

        [Theory]
        [InlineData(1, null, false)] // có giờ, khác phiên: cuộc khác chỉ trùng câu chào thì còn
        [InlineData(null, null, false)] // không giờ, không phiên: không kết luận được nên GIỮ
        [InlineData(null, "3f2b6c1a-0000-4000-8000-000000000001", true)] // không giờ, cùng phiên trợ lý: là bản cũ của cuộc đó
        public void DeleteOne_WhenOnlyTheOpeningWordsMatch(int? minute, string? session, bool removed)
        {
            Healthy(Talk(minute, "chao", "chao ban", "xoa tiep", "b"), session);
            ChatHistoryMessage[] other = Talk(minute + 30, "chao", "chao ban");
            Put(Kept, Bytes(Third, Talk(20, "giu", "d"), Filed("chao", other, session)));

            DeleteTalk(Opened(Old), "chao");

            Assert.Equal(removed ? new[] { "giu+d" } : new[] { "giu+d", "chao+chao ban" }, Talks(Kept));
        }

        [Theory]
        [InlineData(1)]
        [InlineData(null)]
        public void DeleteOne_LeavesAKeptCopyWithoutThatConversationByteForByte(int? minute)
        {
            Healthy(Talk(minute, "xoa", "a"));
            Put(Kept, Encoding.UTF8.GetBytes("  " + Encoding.UTF8.GetString(Bytes(Third, Talk(20, "giu", "d"), Filed("xoa khac", Talk(minute, "xoa", "khac"))))));
            byte[] before = File.ReadAllBytes(Kept);
            DateTime at = File.GetLastWriteTimeUtc(Kept);

            DeleteTalk(Opened(Old), "xoa");

            Assert.Equal(before, File.ReadAllBytes(Kept));
            Assert.Equal(at, File.GetLastWriteTimeUtc(Kept));
            Assert.DoesNotContain("\"a\"", Read(Json));
        }

        [Fact]
        public void DeleteOne_WhenTheCopyHoldsNothingElse_DeletesTheCopy()
        {
            ChatHistoryMessage[] target = Talk(1, "xoa", "a");
            Healthy(target);
            Put(Kept, Bytes(Third, target));

            DeleteTalk(Opened(Old), "xoa");

            Assert.False(File.Exists(Kept));
        }

        [Theory]
        [InlineData("junk")]
        [InlineData("partly")]
        [InlineData("too-large")]
        [InlineData("newer")]
        [InlineData("empty")]
        public void DeleteOne_WhenTheCopyCannotBeReadWhole_DeletesTheWholeCopy(string kind)
        {
            Healthy(Talk(1, "xoa", "a"));
            string content = kind == "junk" ? BrokenJson
                : kind == "partly" ? Partly(Third, Message("user", "cau doc duoc"), Message("user", "hong"))
                : kind == "too-large" ? new string('x', (int)HistoryLimits.MaxReadBytes + 1)
                : kind == "newer" ? "{\"format\":2,\"messages\":[]}" : string.Empty;
            Put(Kept, Encoding.UTF8.GetBytes(content));
            var lines = new List<string>();
            HistoryChat window = Window();
            window.History.AttachJournal(new HistoryJournal(lines.Add));
            Go(window, Doc(Old));

            DeleteTalk(window, "xoa");

            Assert.False(File.Exists(Kept));
            string why = kind == "partly" || kind == "newer" ? kind : "unreadable";
            Assert.Equal("kept-deleted | key=" + Doc(Old).HistoryCode + " | why=" + why, Assert.Single(lines, l => l.StartsWith("kept-", StringComparison.Ordinal)));
        }

        [Fact]
        public void DeleteOne_JournalsAStrippedCopy_WithoutAnyText()
        {
            ChatHistoryMessage[] target = Talk(1, "xoa", "a");
            Healthy(target);
            Put(Kept, Bytes(Third, target, Filed("giu", Talk(20, "giu", "d"))));
            var lines = new List<string>();
            HistoryChat window = Window();
            window.History.AttachJournal(new HistoryJournal(lines.Add));
            Go(window, Doc(Old));

            DeleteTalk(window, "xoa");

            Assert.Equal("kept-stripped | key=" + Doc(Old).HistoryCode + " | why=conversation", Assert.Single(lines, l => l.StartsWith("kept-", StringComparison.Ordinal)));
        }

        [Fact]
        public void DeleteOne_WhileTheCopyIsHeld_ChangesNothing_AndWorksOnceItIsFree()
        {
            ChatHistoryMessage[] target = Talk(1, "xoa", "a");
            Healthy(target);
            Put(Kept, Bytes(Third, target, Filed("giu", Talk(20, "giu", "d"))));
            byte[] main = File.ReadAllBytes(Json);
            HistoryChat window = Opened(Old);
            main = File.ReadAllBytes(Json);
            using (new FileStream(Kept, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                DeleteTalk(window, "xoa");

                Assert.Contains(window.History.Conversations.Rows, r => r.Title == "xoa");
                Assert.Equal(ChatTexts.HistoryDeleteBusy, window.History.Conversations.Feedback);
                Assert.Equal(main, File.ReadAllBytes(Json));
            }

            DeleteTalk(window, "xoa");

            Assert.Equal(new[] { "giu+d" }, Talks(Kept));
            Assert.Equal(new[] { "o lai+vang" }, Talks(Json));
        }

        [Fact]
        public async Task DeleteOne_AfterTheCreationCodeChanged_LeavesTheReplacedHistoryAlone()
        {
            await Session(Old, "cau cu");
            HistoryChat window = Window();
            Go(window, Doc(New));
            await Say(window, "cau moi");
            window.Chat.NewConversation();
            _queue.Pump();
            await Say(window, "cau khac");
            byte[] before = File.ReadAllBytes(Kept);

            DeleteTalk(window, "cau moi");

            Assert.Equal(before, File.ReadAllBytes(Kept));
            Assert.False(Has(Json, "cau moi"));
            Assert.True(Has(Json, "cau khac"));
        }

        [Fact]
        public async Task DeleteOne_WhileSavingIsOff_AlsoStripsTheCopy()
        {
            var settings = new MemoryChatHistorySettings();
            var window = new HistoryChat(_temp.Path, dispatcher: _queue, settings: settings);
            Go(window, Doc(Old));
            await Say(window, "cau bi mat");
            window.Chat.NewConversation();
            _queue.Pump();
            await Say(window, "cau giu lai");
            File.Copy(Json, Kept);
            settings.SetEnabled(false);

            DeleteTalk(window, "cau bi mat");

            Assert.True(Has(Kept, "cau giu lai"));
            Assert.DoesNotContain("cau bi mat", Read(Kept) + Read(Json));
        }

        [Fact]
        public async Task DeleteTheLastOne_WithAnotherHistoryKept_TheOtherWindowStillForgetsIt()
        {
            await Session(Old, "cau cu");
            HistoryChat a = Window();
            Go(a, Doc(New));
            await Say(a, "cau bi mat");
            HistoryChat b = Opened(New);
            a.Chat.NewConversation();
            _queue.Pump();

            DeleteTalk(a, "cau bi mat");
            b.History.Flush();
            _queue.Pump();

            Assert.True(Has(Kept, "cau cu"));
            Assert.DoesNotContain("cau bi mat", File.Exists(Json) ? Read(Json) : string.Empty);
        }

        // ---- (ii) File chính hỏng ----

        /// <summary>Cuộc đang mở "da luu" lên đĩa, rồi (tắt lưu) một cuộc chỉ ở bộ nhớ, rồi file chính hỏng.</summary>
        private async Task<(HistoryChat Window, MemoryChatHistorySettings Settings)> MemoryOnlyConversation()
        {
            var settings = new MemoryChatHistorySettings();
            var window = new HistoryChat(_temp.Path, dispatcher: _queue, settings: settings);
            Go(window, Doc(Old));
            await Say(window, "da luu");
            settings.SetEnabled(false);
            window.Chat.NewConversation();
            _queue.Pump();
            await Say(window, "chi o bo nho");
            window.Chat.NewConversation();
            _queue.Pump();
            return (window, settings);
        }

        [Theory]
        [InlineData("junk")]
        [InlineData("too-large")]
        [InlineData("blank")]
        public async Task DeleteOne_NeverOnDisk_WithABrokenMainFile_IsRemoved_AndNothingOnDiskChanges(string kind)
        {
            (HistoryChat window, _) = await MemoryOnlyConversation();
            WriteJson(kind == "junk" ? BrokenJson : kind == "blank" ? "  " : new string('x', (int)HistoryLimits.MaxReadBytes + 1));
            File.WriteAllText(Kept, "ban giu");
            byte[] main = File.ReadAllBytes(Json);

            DeleteTalk(window, "chi o bo nho");

            Assert.DoesNotContain(window.History.Conversations.Rows, r => r.Title == "chi o bo nho");
            Assert.Contains(window.History.Conversations.Rows, r => r.Title == "da luu");
            Assert.Equal(string.Empty, window.History.Conversations.Feedback);
            Assert.Equal(main, File.ReadAllBytes(Json));
            Assert.Equal("ban giu", Read(Kept));
        }

        [Theory]
        [InlineData("saved")]
        [InlineData("partly-saved")]
        public async Task DeleteOne_ThatWasEverOnDisk_WithABrokenMainFile_StaysAsBefore(string kind)
        {
            (HistoryChat window, _) = await MemoryOnlyConversation();
            if (kind == "partly-saved")
            {
                window.History.Conversations.IsOpen = true;
                window.History.OpenConversation(window.History.Conversations.Rows.Single(r => r.Title == "da luu").Id);
                _queue.Pump();
                await Say(window, "noi them khi tat");
                window.Chat.NewConversation();
                _queue.Pump();
            }

            WriteJson(BrokenJson);

            DeleteTalk(window, "da luu");

            Assert.Contains(window.History.Conversations.Rows, r => r.Title == "da luu");
            Assert.Equal(ChatTexts.HistoryDeleteBusy, window.History.Conversations.Feedback);
            Assert.Equal(BrokenJson, Read(Json));
        }

        [Theory]
        [InlineData("held")]
        [InlineData("newer")]
        public async Task DeleteOne_NeverOnDisk_WithAHeldOrNewerFile_StaysAsBefore(string kind)
        {
            (HistoryChat window, _) = await MemoryOnlyConversation();
            if (kind == "newer")
            {
                WriteJson("{\"format\":2,\"messages\":[]}");
                byte[] before = File.ReadAllBytes(Json);
                DeleteTalk(window, "chi o bo nho");
                Assert.Equal(before, File.ReadAllBytes(Json)); // file của bản mới hơn: không đụng (hành vi sẵn có)
                return;
            }

            using (new FileStream(Json, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                DeleteTalk(window, "chi o bo nho");

                Assert.Contains(window.History.Conversations.Rows, r => r.Title == "chi o bo nho");
                Assert.Equal(ChatTexts.HistoryDeleteBusy, window.History.Conversations.Feedback);
            }
        }

        // ---- (iii) Mỗi file hỏng chỉ báo một lần ----

        private bool Damaged(HistoryChat window) => Shows(window, ChatTexts.HistoryDamaged) || Shows(window, ChatTexts.HistoryDamagedOlderCopy);

        [Theory]
        [InlineData("junk")]
        [InlineData("too-large")]
        public async Task ABrokenFileLeftInPlace_IsReportedOnce_AndAgainWhenItChanges(string kind)
        {
            await AgedCopy();
            WriteBroken(kind);

            Assert.True(Damaged(await Session(New)));
            Assert.False(Damaged(await Session(New)));
            Assert.False(Damaged(await Session(New)));

            WriteJson(BrokenJson + "khac");
            Assert.True(Damaged(await Session(New)));
            Assert.False(Damaged(await Session(New)));
        }

        [Fact]
        public async Task TheNoticeMemory_HoldsOnlyHashes_AndNeverTouchesTheSaveSwitch()
        {
            await AgedCopy();
            new ChatHistorySettingsFile(_temp.Path).SetEnabled(true);
            string setting = new ChatHistorySettingsFile(_temp.Path).Path;
            byte[] before = File.ReadAllBytes(setting);
            WriteBroken("junk");

            await Session(New);

            Assert.Matches("^\\{\"" + Doc(Old).HistoryCode + "\":\"[0-9]+:[0-9a-f]{16}\"\\}$", Read(Notices));
            Assert.Equal(before, File.ReadAllBytes(setting));
        }

        [Theory]
        [InlineData("project")]
        [InlineData("all")]
        public async Task TheDeleteButtons_ForgetTheNotice(string button)
        {
            await AgedCopy();
            WriteBroken("junk");
            HistoryChat window = await Session(New);
            Assert.True(File.Exists(Notices));

            (button == "all" ? window.History.ClearAllCommand : window.History.ClearProjectCommand).Execute(null);

            Assert.DoesNotContain(Doc(Old).HistoryCode!, File.Exists(Notices) ? Read(Notices) : string.Empty);
        }

        [Fact]
        public async Task WhenTheHistoryFileIsGone_ItsNoticeIsDroppedAtTheNextStart()
        {
            await AgedCopy();
            WriteBroken("junk");
            await Session(New);
            File.Delete(Json);

            await Session(New);

            Assert.DoesNotContain(Doc(Old).HistoryCode!, Read(Notices));
        }

        [Theory]
        [InlineData("folder")]
        [InlineData("junk")]
        public async Task WhenTheNoticeMemoryCannotBeUsed_EverythingStillWorks(string kind)
        {
            await AgedCopy();
            Directory.CreateDirectory(Path.GetDirectoryName(Notices)!);
            if (kind == "folder")
            {
                Directory.CreateDirectory(Notices);
            }
            else
            {
                File.WriteAllText(Notices, "rac{");
            }

            WriteBroken("junk");

            Assert.True(Damaged(await Session(New)));
            HistoryChat again = await Session(New);
            Assert.Equal(kind == "folder", Damaged(again));
            await again.SayAsync("cau sau");
            again.History.Flush();
            Assert.True(Has(Json, "cau sau"));
        }

        [Fact]
        public async Task ANoticeAddedWhileRevitCloses_IsNotCountedAsShown()
        {
            await AgedCopy();
            WriteBroken("junk");
            HistoryChat window = Window();
            using (new FileStream(Json, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Go(window, Doc(New));
                _queue.Pump();
            }

            window.History.Flush(); // lần đầu đọc được là lúc đang đóng Revit

            Assert.False(File.Exists(Notices));
            Assert.True(Damaged(await Session(New)));
        }

        [Fact]
        public async Task ABrokenFileFoundAfterABusyOpen_IsStillOnScreen()
        {
            await AgedCopy();
            WriteBroken("junk");
            HistoryChat window = Window();
            using (new FileStream(Json, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Go(window, Doc(New));
                _queue.Pump();
            }

            Go(window, Doc(New, "doc:2")); // đổi sang tài liệu khác rồi quay lại: đọc lại file
            Go(window, Doc(New));
            _queue.Pump();
            await Say(window, "cau sau");

            Assert.True(Damaged(window));
        }
    }
}
