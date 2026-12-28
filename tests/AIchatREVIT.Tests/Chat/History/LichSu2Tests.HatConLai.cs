using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Json;
using Xunit;

namespace AIchatREVIT.Tests.Chat.History
{
    /// <summary>
    /// Các chuỗi thử ngẫu nhiên còn vi phạm (chạy tay 30000 hạt), rút gọn thành ca đọc được. Mỗi bài khẳng định HÀNH VI HIỆN NAY, kể cả
    /// phần mất tin: đổi hành vi thì bài đỏ, để việc đổi là có chủ ý. Tất cả sẽ xét ở việc F5 (giữ một bản trước khi thay lịch sử).
    /// Chi tiết: docs/ban-giao/lich-su2.md, "Quyết định tự chọn". Dải hạt 900001 đến 930000 thêm 928568, 905845, 916007, 918219, 921849,
    /// 926645 (cùng ca với 703831) và 920831 (cùng ca với 15459).
    /// </summary>
    public sealed partial class LichSu2Tests
    {
        /// <summary>Lỗi F5: bản <c>.json.hong</c> của <c>_b</c> mang đúng mã tạo file và đúng các câu của khách.</summary>
        private void AssertKept(string creationGuid, params string[] fromUser)
        {
            Assert.True(JsonParser.TryParse(File.ReadAllText(Store.DamagedPathOf(_b.HistoryCode!)), 1_000_000, out JsonValue root));
            ChatHistoryRecord kept = ChatHistoryRecord.FromJson(root)!;
            Assert.Equal(creationGuid, kept.CreationGuid);
            Assert.Equal(fromUser, kept.Messages.Concat(kept.Archived.SelectMany(c => c.Messages))
                .Where(m => m.Role == HistoryRole.User).Select(m => m.Text));
        }

        /// <summary>
        /// Hạt 12047. Chấp nhận (đợt 2, H4): file ở đường dẫn là file khác, khách đã chat ở đó, nên lịch sử cũ bắt đầu lại, giống khi file
        /// không bận. Sẽ xét ở việc F5 (bản giữ).
        /// </summary>
        [Fact]
        public async Task Seed12047_AStuckConversationOfTheFileNowThere_ReplacesTheCopiedOverHistory()
        {
            Rig rig = await StuckAsync();
            rig.History.Flush();

            Assert.Equal(new[] { "new1" }, OnDisk(_b)); // "old1" của file bị chép đè không còn
            AssertKept(_b.CreationGuid!, "old1"); // F5: nay còn trong bản giữ
        }

        /// <summary>
        /// Hạt 703831 (có từ trước đợt 2). Tin gõ lúc file bận, đóng file, mở lại, tắt lưu rồi đóng: tin chưa ghi được không được giữ tiếp,
        /// vì khách đã tắt lưu. Sẽ xét ở việc F5 (bản giữ).
        /// </summary>
        [Fact]
        public async Task Seed703831_AStuckChatReopenedThenClosedWithHistoryOff_IsGone()
        {
            await SeedAsync(_b, "old", 1);
            var rig = new Rig(_temp.Path);
            rig.Go(_b);
            using (Hold(_b))
            {
                await rig.SayAsync("new1");
                rig.Close("doc:2");
                rig.Go(_b);
                rig.History.ToggleEnabledCommand.Execute(null);
                rig.Queue.Pump();
                rig.Close("doc:2");
            }

            rig.History.ToggleEnabledCommand.Execute(null);
            rig.Queue.Pump();
            rig.History.Flush();

            Assert.Equal(new[] { "old1" }, OnDisk(_b));
            Assert.False(File.Exists(Store.DamagedPathOf(_b.HistoryCode!))); // F5 không che: không có mã tạo file khác nên không có bản giữ
        }

        /// <summary>
        /// Hạt 726089 (có từ trước đợt 2). File khác chép đè, mở lúc lịch sử bận, gõ, nhả file rồi đóng: lần ghi lúc đóng file thấy lịch sử
        /// của file khác và thay, đúng quy tắc "file khác chép đè thì bắt đầu lại". Sẽ xét ở việc F5 (bản giữ).
        /// </summary>
        [Fact]
        public async Task Seed726089_TypingInACopiedFileWhileBusy_ReplacesTheOldHistoryWhenItCloses()
        {
            await SeedAsync(_b, "old", 1);
            var rig = new Rig(_temp.Path);
            using (Hold(_b))
            {
                rig.Go(Copied("doc:5"));
                await rig.SayAsync("new1");
            }

            rig.Close("doc:5");

            Assert.Equal(new[] { "new1" }, OnDisk(_b));
            Assert.Equal(CopyGuid, RecordOnDisk(_b).CreationGuid);
            AssertKept(_b.CreationGuid!, "old1"); // F5
        }

        /// <summary>
        /// Hạt 729876 (có từ trước đợt 2). Mở file chép đè lúc lịch sử bận, nhả file rồi mới gõ: như trên, lịch sử cũ bị thay ở tin đó.
        /// Sẽ xét ở việc F5 (bản giữ).
        /// </summary>
        [Fact]
        public async Task Seed729876_TypingAfterTheBusyHistoryIsReleased_ReplacesTheOldHistory()
        {
            await SeedAsync(_b, "old", 1);
            var rig = new Rig(_temp.Path);
            using (Hold(_b))
            {
                rig.Go(Copied("doc:5"));
            }

            await rig.SayAsync("new1");

            Assert.Equal(new[] { "new1" }, OnDisk(_b));
            AssertKept(_b.CreationGuid!, "old1"); // F5
        }

        /// <summary>
        /// Hạt 15459 (chế độ chép đè, có từ trước đợt 2). Cuộc đang mở đã gõ lúc lịch sử bận; cửa sổ kia ghi lịch sử của file khác ở cùng
        /// đường dẫn; cuộc này ghi lại thì thay, vì khách đã gõ ở cuộc này. Cần hai cửa sổ Revit. Sẽ xét ở việc F5 (bản giữ).
        /// </summary>
        [Fact]
        public async Task Seed15459_AnOpenTypedConversation_ReplacesWhatTheOtherWindowWroteMeanwhile()
        {
            await SeedAsync(_b, "old", 1);
            var rig = new Rig(_temp.Path);
            using (Hold(_b))
            {
                rig.Go(Copied("doc:5"));
                await rig.SayAsync("new1");
            }

            var other = new Rig(_temp.Path);
            other.Go(Copied("doc:9", ThirdGuid));
            await other.SayAsync("third1");
            other.History.Flush();
            rig.History.Flush();

            Assert.Equal(new[] { "new1" }, OnDisk(_b)); // "third1" của cửa sổ kia không còn
            AssertKept(ThirdGuid, "third1"); // F5: còn trong bản giữ; "old1" (bản giữ trước đó) bị đè vì chỉ giữ một bản
        }
    }
}
