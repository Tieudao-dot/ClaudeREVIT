using System.IO;
using System.Linq;
using AIchatREVIT.Chat.History;
using Xunit;

namespace AIchatREVIT.Tests.Chat.History
{
    /// <summary>Test độc lập đợt sửa nhỏ 23/12/2026.</summary>
    public sealed partial class LichSuF5Tests
    {
        /// <summary>
        /// File tạm của file chính (ghi hụt giữa chừng) không phải bản giữ: cuộc đã xoá không được còn lại trong đó, nhất là khi file
        /// chính bị xoá (lần đọc sau đưa bản tạm về làm file chính).
        /// </summary>
        [Theory]
        [InlineData(1, false)]
        [InlineData(null, false)]
        [InlineData(1, true)]
        [InlineData(null, true)]
        public void DeleteTheOnlyOne_WithALeftoverTemporaryHoldingALongerVersion_NeverBringsItBack(int? minute, bool savingOff)
        {
            ChatHistoryMessage[] target = Talk(minute, "xoa", "a");
            Put(Json, Bytes(Old, new ChatHistoryMessage[0], Filed("xoa", target)));
            Put(Tmp, Bytes(Old, target.Concat(Talk(3, "noi tiep truoc khi ghi hut", "e")).ToArray()));
            File.SetLastWriteTimeUtc(Tmp, System.DateTime.UtcNow.AddHours(-1));

            var settings = new MemoryChatHistorySettings();
            var window = new HistoryChat(_temp.Path, dispatcher: _queue, settings: settings);
            Go(window, Doc(Old));
            _queue.Pump();
            settings.SetEnabled(!savingOff);
            DeleteTalk(window, "xoa");
            Assert.False(File.Exists(Tmp) && Has(Tmp, "xoa"));
            HistoryChat again = Opened(Old);

            Assert.False(Has(Json, "xoa"));
            Assert.DoesNotContain(again.Chat.Messages, m => m.Text == "xoa");
        }

        /// <summary>Dạng mơ hồ "nhánh khác" (hai cửa sổ nói tiếp hai hướng): bản giữ được để nguyên.</summary>
        [Fact]
        public void DeleteOne_KeepsAnotherBranchOfTheConversation()
        {
            ChatHistoryMessage[] shared = Talk(1, "xoa", "a");
            Healthy(shared.Concat(Talk(3, "huong mot", "b")).ToArray());
            Put(Kept, Bytes(Third, shared.Concat(Talk(4, "huong hai", "c")).ToArray()));
            byte[] before = File.ReadAllBytes(Kept);

            DeleteTalk(Opened(Old), "xoa");

            Assert.Equal(before, File.ReadAllBytes(Kept));
        }

        /// <summary>Bản giữ chép đủ lịch sử, cuộc đang xoá đã bị cắt tin cũ: gỡ cuộc đó, cuộc trùng tin đầu khác giờ thì còn.</summary>
        [Fact]
        public void DeleteOne_TrimmedTarget_RemovesTheFullOlderCopyOnly()
        {
            ChatHistoryMessage[] full = Talk(1, "dau", "a", "giua", "b", "cuoi", "c");
            Healthy(full.Skip(2).ToArray());
            Put(Kept, Bytes(Third, full.Take(4).ToArray(), Filed("dau", Talk(30, "dau", "a"))));

            DeleteTalk(Opened(Old), "giua");

            Assert.Equal(new[] { "dau+a" }, Talks(Kept));
        }

        /// <summary>Cuộc còn trong danh sách (đúng mã) thì bản giữ của nó không bị gỡ, dù nội dung là phần đầu của cuộc đang xoá.</summary>
        [Fact]
        public void DeleteOne_KeepsTheCopyOfAConversationStillListed()
        {
            ChatHistoryMessage[] target = Talk(1, "xoa", "a", "xoa tiep", "b");
            ArchivedConversation listed = Filed("xoa", target.Take(2).ToArray());
            ArchivedConversation deleted = Filed("xoa dai", target);
            Put(Json, Bytes(Old, Talk(50, "o lai", "vang"), deleted, listed));
            Put(Kept, Bytes(Third, Talk(20, "giu", "d"), listed));
            byte[] before = File.ReadAllBytes(Kept);

            DeleteTalk(Opened(Old), "xoa dai");

            Assert.Equal(before, File.ReadAllBytes(Kept));
        }

        /// <summary>Mất file chính mà chỉ còn file tạm của BẢN GIỮ (ghi hụt lúc gỡ): không đưa nó về làm lịch sử của file.</summary>
        [Fact]
        public void ATemporaryOfTheKeptCopy_IsNeverRestoredAsTheHistory()
        {
            Put(Kept + ".0a1b2c3d.tmp", Bytes(Third, Talk(20, "cua ban giu", "d")));

            HistoryChat window = Opened(Old);

            Assert.False(File.Exists(Json));
            Assert.DoesNotContain(window.Chat.Messages, m => m.Text == "cua ban giu");
        }
    }
}
