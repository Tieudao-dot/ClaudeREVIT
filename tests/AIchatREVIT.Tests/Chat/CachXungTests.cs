using System;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Device;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Chat
{
    /// <summary>
    /// Cách xưng (chủ dự án chốt 15/12/2026): trong một câu hay một khối thẻ, lần đầu ghi AIchatREVIT, các lần sau ghi "mình"
    /// (gọi khách là "bạn"). Test này kiểm NGUYÊN VĂN các câu đã đổi (bảng trong docs/ban-giao/ten-tro-ly.md, mục "Sửa theo chốt A–J").
    /// Câu nào chủ dự án chưa duyệt lời văn thì đổi ở đây cùng chỗ nguồn.
    /// </summary>
    public sealed class CachXungTests
    {
        [Fact]
        public void AgentNotices_SayTheNameOnce_ThenMinh()
        {
            Assert.Equal("AIchatREVIT đã 3 phút chưa gửi gì thêm. Có thể mình đang nghĩ lâu; bấm Dừng nếu không muốn chờ.", AgentTexts.NoticeStillWaiting(TimeSpan.FromMinutes(3)));
            Assert.Equal("AIchatREVIT chưa nối được với Revit (trạng thái: failed). Mình vẫn trả lời được nhưng chưa thao tác được mô hình.", AgentTexts.NoticeMcpNotConnected("failed"));
            Assert.StartsWith("AIchatREVIT chưa mở được kết nối với Revit (x). Mình vẫn trả lời được nhưng chưa thao tác được mô hình. ", AgentTexts.NoticeMcpStartFailed("x"));
            Assert.Equal("AIchatREVIT không nạp kết nối với Revit. Mình vẫn trả lời được nhưng chưa thao tác được mô hình.", AgentTexts.NoticeMcpMissing);
            Assert.Equal(AgentTexts.ResumeFailed, " Không mở lại được cuộc trò chuyện trước nên AIchatREVIT đã bắt đầu cuộc trò chuyện mới: gửi lại câu hỏi (mình không nhớ các tin trước).".Replace("nhnhớ", "nhớ"));
        }

        [Fact]
        public void ChatTexts_SayTheNameOnce_ThenMinh()
        {
            Assert.Equal("AIchatREVIT vừa được cập nhật nên mình bắt đầu cuộc trò chuyện mới: các tin ở trên chỉ để xem lại, mình không nhớ.", ChatTexts.HistoryNotResumedUpdated);
            Assert.Equal("Cuộc trò chuyện này đã lâu không dùng nên AIchatREVIT bắt đầu cuộc trò chuyện mới: các tin ở trên chỉ để xem lại, mình không nhớ.", ChatTexts.HistoryNotResumedOld);
            Assert.Equal("AIchatREVIT không còn nhớ cuộc trò chuyện này: các tin ở trên chỉ để xem lại, mình bắt đầu cuộc trò chuyện mới ở tin kế tiếp.", ChatTexts.ConversationNotRemembered);
            Assert.Equal("AIchatREVIT đang làm việc. Tin này sẽ tự gửi khi mình xong (chờ được một tin).", ChatTexts.QueueButtonToolTip);
            Assert.Equal("AIchatREVIT dừng giữa chừng vì hết hạn mức. Khi hạn mức làm mới, bấm nút này để mình làm tiếp việc đang dở.", ChatTexts.ContinueCardText);
            Assert.Equal("Skill vẽ là bài hướng dẫn bằng lời để AIchatREVIT vẽ theo. Mình tự chọn skill đang bật hợp với yêu cầu; gõ / ở ô nhập để gọi đích danh.", SkillTexts.PanelIntro);
            Assert.Contains("Nếu thấy mình không gọi được lệnh, tắt tuỳ chọn này.", ChatTexts.SettingsOnDemandToolsToggleToolTip);
            Assert.StartsWith("AIchatREVIT chỉ nạp sẵn", ChatTexts.SettingsOnDemandToolsToggleToolTip);
        }

        [Fact]
        public void ConfirmationCards_SayTheNameOnceInTheFirstLine_ThenMinh()
        {
            var big = new WriteIntent(ToolNames.MoveElements, 80, false, "Dời 80 phần tử.");
            ConfirmationText text = SafetyTexts.Confirmation(big);
            Assert.StartsWith("AIchatREVIT muốn thay đổi 80 phần tử cùng lúc", text.Instruction);
            Assert.Contains("phần tử nên mình hỏi lại trước khi làm.", text.Content);
            Assert.EndsWith("Bạn có đồng ý cho mình làm không?", text.Content);
            Assert.DoesNotContain("AIchatREVIT", text.Content);

            Assert.Contains("nên mình chưa thao tác được mô hình.", SafetyTexts.McpStopped);
            Assert.StartsWith("Kết nối giữa AIchatREVIT và Revit đã dừng,", SafetyTexts.McpStopped);
        }

        [Fact]
        public void DeviceStep_NoLongerClaimsAnEarlierStepSaidSomething()
        {
            string text = string.Join("\n", DeviceTexts.FirstRunParagraphs("MAY", "an"));
            Assert.DoesNotContain("Anthropic qua Claude Code", text);
            Assert.DoesNotContain("như đã nói ở bước trước", text);
            Assert.Contains("Không gửi: nội dung chat, tài khoản / email / gói Claude, tên file hay đường dẫn dự án Revit, dữ liệu mô hình.", text);
            Assert.Equal(2, DeviceTexts.FirstRunStepVersion); // đổi lời văn của bước thì tăng số bản (quy định sẵn có của bước này)
            Assert.Contains("Google Sheet riêng của chủ plugin (không phải Anthropic, không phải Autodesk).", text); // đoạn 1, 2 giữ nguyên
        }

        [Fact]
        public void ImageCard_HasNoSmallPrintAnyMore()
        {
            Assert.Null(typeof(ImageConsentTexts).GetMethod("Content"));
            Assert.Equal("AIchatREVIT muốn xem ảnh của view «A» để phân tích. Cho phép gửi ảnh này?", ImageConsentTexts.Instruction("A"));
        }
    }
}
