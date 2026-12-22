using System.Collections.ObjectModel;
using AIchatREVIT.Chat.ViewModels;
using Xunit;

namespace AIchatREVIT.Tests.Chat
{
    /// <summary>Đợt UX 3: chỉ khách tự cuộn mới làm mất việc bám cuối; vùng tin đổi cỡ thì không.</summary>
    public sealed class Ux3ScrollTests
    {
        [Fact]
        public void CardAppears_ViewportShrinks_StillFollows()
        {
            var follower = new ScrollFollower();
            // Đang ở cuối (500/500), thẻ hiện ra: vùng tin thấp đi 100, vị trí giữ nguyên, còn cuộn thêm được 100.
            Assert.True(follower.ScrollChanged(500, 600, 0, 0, -100));
            Assert.True(follower.IsFollowing);
            // Khung chat cuộn xuống: sự kiện kế tiếp chỉ đổi vị trí.
            Assert.False(follower.ScrollChanged(600, 600, 100, 0, 0));
            Assert.True(follower.IsFollowing);
        }

        [Fact]
        public void UserScrollsUp_StopsFollowing_AndCardsDoNotPullThemDown()
        {
            var follower = new ScrollFollower();
            Assert.False(follower.ScrollChanged(300, 500, -200, 0, 0));
            Assert.False(follower.IsFollowing);
            Assert.False(follower.ScrollChanged(300, 600, 0, 0, -100));
            Assert.False(follower.ScrollChanged(300, 700, 0, 100, 0));
            Assert.False(follower.IsFollowing);
        }

        [Fact]
        public void NewText_WhileFollowing_ScrollsToEnd()
        {
            var follower = new ScrollFollower();
            Assert.True(follower.ScrollChanged(500, 540, 0, 40, 0));
            Assert.True(follower.IsFollowing);
        }

        [Fact]
        public void ClampedPosition_IsNotAUserScroll()
        {
            var follower = new ScrollFollower();
            // Nội dung ngắn lại: vị trí tự bị kẹp về cuối mới.
            Assert.False(follower.ScrollChanged(400, 400, -100, -100, 0));
            Assert.True(follower.IsFollowing);
            // Vùng tin cao lên: vị trí cũng bị kẹp.
            Assert.False(follower.ScrollChanged(300, 300, -100, 0, 100));
            Assert.True(follower.IsFollowing);
            // Nội dung ngắn lại cùng lúc vùng tin thấp đi: vẫn bám, cuộn xuống cuối.
            Assert.True(follower.ScrollChanged(200, 350, -100, -50, -100));
            Assert.True(follower.IsFollowing);
        }

        [Fact]
        public void ContentShrinks_AndTheEndIsReached_FollowsAgain_AndForgetsTheUnseen()
        {
            var messages = new ObservableCollection<ChatMessageViewModel>();
            var follower = new ScrollFollower();
            follower.Watch(messages);
            // Khách cuộn trong khối "Bắt đầu nhanh", có tin hệ thống mới.
            follower.ScrollChanged(100, 500, -200, 0, 0);
            messages.Add(new ChatMessageViewModel(ChatRole.System, "tin mới"));
            Assert.True(follower.HasUnseen);

            // Khối ẩn đi: nội dung ngắn lại, vị trí bị kẹp về cuối.
            Assert.False(follower.ScrollChanged(40, 40, -60, -460, 0));

            Assert.True(follower.IsFollowing);
            Assert.False(follower.HasUnseen);
        }

        [Fact]
        public void ContentShrinks_ButTheReaderIsStillAboveTheEnd_DoesNotFollow()
        {
            var messages = new ObservableCollection<ChatMessageViewModel>();
            var follower = new ScrollFollower();
            follower.Watch(messages);
            follower.ScrollChanged(100, 500, -200, 0, 0);
            messages.Add(new ChatMessageViewModel(ChatRole.System, "tin mới"));

            Assert.False(follower.ScrollChanged(100, 300, 0, -200, 0));

            Assert.False(follower.IsFollowing);
            Assert.True(follower.HasUnseen);
        }

        [Fact]
        public void ReadingUp_ThenEndComesIntoView_FollowsAgain()
        {
            var follower = new ScrollFollower();
            follower.ScrollChanged(300, 500, -200, 0, 0);
            follower.ScrollChanged(300, 300, 0, 0, 200); // vùng tin cao lên, thấy được cuối
            Assert.True(follower.IsFollowing);
            follower.ScrollChanged(100, 500, -200, 0, 0);
            follower.ScrollChanged(0, 0, -100, -500, 0); // hết chỗ cuộn
            Assert.True(follower.IsFollowing);
        }
    }
}
