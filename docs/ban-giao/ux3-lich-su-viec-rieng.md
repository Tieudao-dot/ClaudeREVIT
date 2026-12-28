# UX 3, lịch sử trò chuyện: việc riêng (không sửa trong UX 3)

Lượt test độc lập thứ hai (`rvt/ux3-test`, `ux3-test.md`) tìm ra H3, H4; chủ dự án chốt 22/12/2026: không sửa trong UX 3. Mô
tả và phương án ở mục "Giới hạn đã biết, để việc riêng" của [`ux3.md`](ux3.md).

## Mã tái hiện H3, H4

Chép thành `tests/AIchatREVIT.Tests/Chat/History/ViecRiengTests.cs` rồi chạy
`dotnet test tests/AIchatREVIT.Tests -c Release --filter FullyQualifiedName~ViecRiengTests`. Trên mã hiện tại cả 3 ca đỏ
(20 thay vì 21; 20 thay vì 40; không còn "new1"). Không để trong bộ test.

```csharp
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Tests.Agent;
using Xunit;

namespace AIchatREVIT.Tests.Chat.History
{
    /// <summary>Tái hiện H3, H4 (đỏ trên mã hiện tại). Không để trong bộ test.</summary>
    public sealed class ViecRiengTests : IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();
        private readonly ProjectIdentity _a = Docs.File("doc:1", @"C:\Du an\Nha A.rvt");
        private readonly ProjectIdentity _b = Docs.File("doc:2", @"C:\Du an\Nha B.rvt", "6f1c2a3b-0000-4000-8000-00000000000b");

        public void Dispose() => _temp.Dispose();

        private sealed class Rig
        {
            public readonly QueuedUiDispatcher Queue = new QueuedUiDispatcher();
            public readonly ChatViewModel Chat;
            public readonly ChatHistoryController History;

            public Rig(string directory)
            {
                var backend = new FakeSessionBackend();
                Chat = new ChatViewModel(backend, Queue, null, new HistoryPrompts());
                History = new ChatHistoryController(new ChatHistoryStore(directory), new MemoryChatHistorySettings(), backend);
                Chat.AttachHistory(History);
            }

            public async Task SayAsync(string text)
            {
                Chat.InputText = text;
                Chat.Send();
                await Chat.CurrentTurn;
                Queue.Pump();
            }

            public void Go(ProjectIdentity identity) { History.ActivateDocument(identity); Queue.Pump(); }

            public void New() { Chat.NewConversation(); Queue.Pump(); }
        }

        private List<string> OnDisk(ProjectIdentity identity)
        {
            HistoryLoadResult result = new ChatHistoryStore(_temp.Path).Load(identity.HistoryCode!, null);
            return result.Record!.Messages.Concat(result.Record.Archived.SelectMany(c => c.Messages))
                .Where(m => m.Role == HistoryRole.User).Select(m => m.Text).ToList();
        }

        private async Task SeedAsync(ProjectIdentity identity, string prefix, int conversations)
        {
            var rig = new Rig(_temp.Path);
            rig.Go(identity);
            for (int i = 1; i <= conversations; i++)
            {
                if (i > 1)
                {
                    rig.New();
                }

                await rig.SayAsync(prefix + i);
            }

            rig.History.Flush();
        }

        [Theory]
        [InlineData(1)]
        [InlineData(20)]
        public async Task H3_SaveAsOverAFullHistory_AfterChatting_KeepsTheTargetsConversations(int mine)
        {
            await SeedAsync(_b, "b", 20);
            var rig = new Rig(_temp.Path);
            rig.Go(_a);
            for (int i = 1; i <= mine; i++)
            {
                if (i > 1)
                {
                    rig.New();
                }

                await rig.SayAsync("a" + i);
            }

            rig.History.DocumentIdentityChanged(Docs.File("doc:1", @"C:\Du an\Nha B.rvt", _a.CreationGuid));
            rig.Queue.Pump();

            Assert.Equal(mine + 20, OnDisk(_b).Count); // khách chưa thêm gì sau khi gộp
        }

        [Fact]
        public async Task H4_NewMessagesSurvive_WhenAFileWithAnotherCreationGuidWasBusy()
        {
            await SeedAsync(_b, "old", 1);
            ProjectIdentity copied = Docs.File("doc:5", @"C:\Du an\Nha B.rvt", "6f1c2a3b-0000-4000-8000-0000000000cc");
            var rig = new Rig(_temp.Path);
            using (new FileStream(new ChatHistoryStore(_temp.Path).PathOf(_b.HistoryCode!), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                rig.Go(copied);
                await rig.SayAsync("new1");
                rig.History.CloseDocument("doc:5");
                rig.Queue.Pump();
            }

            rig.History.Flush();
            var next = new Rig(_temp.Path);
            next.Go(Docs.File("doc:7", @"C:\Du an\Nha B.rvt", copied.CreationGuid));
            await next.SayAsync("after");
            next.History.Flush();

            Assert.Contains("new1", OnDisk(_b));
        }
    }
}
```

## Thêm từ lượt test độc lập cuối (chưa sửa)

Chi tiết ở mục "Rà bản sửa thẻ xoá" của [`ux3-test.md`](ux3-test.md).

- Đang tắt "Lưu lịch sử" mà xoá một cuộc: chỉ bỏ trong bộ nhớ, trên đĩa vẫn còn, bật lại thì hiện lại; trong khi thẻ hỏi nói
  xoá khỏi máy, không lấy lại được. Có từ trước UX 3. Liên quan riêng tư của khách.
- Bấm "Cuộc mới" lúc đang trả lời, lượt xong và khung chat chuyển sang file khác khi thẻ còn mở: file kia đã đủ 20 cuộc thì có
  thể mất cuộc cũ nhất.
- Bấm "Xoá lịch sử của file này" lúc đang hoàn tác từng bước: tin trên màn hình có thể được ghi lại (đọc mã).
- Đóng rồi mở lại đúng file lúc thẻ xoá còn mở: không xoá gì (an toàn), nhưng câu "Bạn đã chuyển sang file khác…" hơi lệch nghĩa.
