using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AIchatREVIT.Chat
{
    /// <summary>
    /// Chữ của đợt UX 2, đợt B (U1 hàng chờ tin nhắn, U2 nhãn đang chọn, U4 thẻ "Đã tạo", U9 thiết lập 3 bước, U10 mẫu câu và "Câu của tôi",
    /// U11 "Việc đã làm"). Mọi câu ở đây là lời văn mới chờ chủ dự án duyệt (bảng trong <c>docs/ban-giao/ux2-b.md</c>).
    /// </summary>
    public static partial class ChatTexts
    {
        // ---------------- U1: hàng chờ tin nhắn ----------------

        public const string QueueButton = "Gửi sau";

        public const string QueueButtonToolTip = "AIchatREVIT đang làm việc. Tin này sẽ tự gửi khi AIchatREVIT xong (chờ được một tin).";

        public static string QueuedChip(string preview) => "Sẽ gửi sau khi AIchatREVIT xong: " + preview;

        public const string QueuedRemove = "Bỏ";

        public const string QueuedRemoveToolTip = "Bỏ tin đang chờ, tin sẽ trở lại ô nhập nếu ô đang trống.";

        public const string QueueAlreadyFull = "Đã có một tin đang chờ gửi. Bỏ tin đó (nút Bỏ) hoặc đợi AIchatREVIT xong rồi mới xếp tin khác.";

        public const string QueueExpired = "Tin đang chờ đã quá 10 phút nên chưa gửi cho AIchatREVIT. Nội dung đã trả lại ô nhập.";

        public const string QueueDroppedAfterStop = "Đã bỏ tin đang chờ vì bạn bấm Dừng. Nội dung đã trả lại ô nhập.";

        public const string QueueDroppedAfterError = "Lượt vừa rồi gặp lỗi nên tin đang chờ chưa được gửi. Nội dung đã trả lại ô nhập.";

        public const string QueueNotSent = "Tin đang chờ chưa gửi được lúc này. Nội dung đã trả lại ô nhập.";

        public const string QueueNotSentAfterPreview = "Tin đang chờ chưa gửi vì vừa xem trước. Xem thẻ “Sẽ làm” rồi bấm Gửi lại.";

        // ---------------- U2: nhãn "Đang chọn" ----------------

        public static string SelectionChipOff(string description) => "Đang chọn " + description + " (bấm để gửi kèm)";

        public static string SelectionChipOn(string description) => "Sẽ gửi kèm: đang chọn " + description + " (bấm để bỏ)";

        public const string SuggestSelectionWallHeight = "Đổi chiều cao các tường đang chọn thành 3,3 m.";

        public const string SuggestSelectionWhat = "Cho tôi biết các phần tử đang chọn là gì, kèm kích thước.";

        public const string SelectionChipToolTip =
            "Mặc định AIchatREVIT không biết bạn đang chọn gì. Bấm nhãn này thì chỉ tin sắp gửi kèm các phần tử đang chọn trong Revit.";

        public static string SelectionDescription(int count, IReadOnlyList<KeyValuePair<string, int>> kinds)
        {
            string head = Count(count) + " phần tử";
            if (kinds.Count == 0)
            {
                return head;
            }

            return head + ": " + string.Join(", ", kinds.Select(k => Count(k.Value) + " " + k.Key));
        }

        /// <summary>Câu bối cảnh add-in tự thêm vào đầu tin khi khách bấm nhãn (chỉ số và mã phần tử của mô hình, không có chữ từ máy chủ).</summary>
        public static string SelectionContextForClaude(int count, IReadOnlyList<long> ids, string description)
        {
            string context = "[Bối cảnh do add-in thêm, không phải người dùng gõ] Người dùng đang chọn trong Revit " + description + ".";
            if (ids.Count > 0)
            {
                context += " Mã các phần tử đang chọn: " + string.Join(", ", ids.Select(i => i.ToString(CultureInfo.InvariantCulture))) + ".";
            }
            else
            {
                context += " Có " + Count(count) + " phần tử, nhiều quá nên không kèm mã; hãy dùng lệnh đọc phần đang chọn.";
            }

            return context;
        }

        // ---------------- U4: thẻ "Đã tạo" ----------------

        /// <summary>"12 tường, 1 sàn, 3 cửa" (tối đa <paramref name="maxKinds"/> loại, còn lại gộp "…").</summary>
        public static string SelectionDescriptionKinds(IReadOnlyList<KeyValuePair<string, int>> kinds, int maxKinds)
        {
            string text = string.Join(", ", kinds.Take(maxKinds).Select(k => Count(k.Value) + " " + k.Key));
            return kinds.Count > maxKinds ? text + ", …" : text;
        }

        public static string CreatedTitle(string description) => "Đã tạo: " + description;

        public const string CreatedSelect = "Chọn";

        public const string CreatedSelectToolTip = "Chọn các phần tử vừa tạo trong Revit.";

        public const string CreatedZoom = "Phóng tới";

        public const string CreatedZoomToolTip = "Chọn và phóng tới các phần tử vừa tạo.";

        public const string CreatedUndo = "Hoàn tác việc này";

        public const string CreatedUndoToolTip = "Lùi cả việc vừa làm (cùng nút Hoàn tác của khung chat).";

        public const string CreatedClose = "Đóng";

        public const string CreatedFailed = "Revit không chọn được lúc này (đang bận hoặc đã đổi tài liệu).";

        public static string CreatedMissing(int shown, int total) => "Chọn được " + Count(shown) + " trong " + Count(total) + " phần tử (số còn lại không còn trong tài liệu).";

        // ---------------- U11: việc đã làm ----------------

        public static string StepsHeaderRunning(int done) => "Việc đã làm (" + Count(done) + " bước)";

        public static string StepsHeaderDone(int steps) => Count(steps) + " bước";

        public const string StepsToolTip = "Danh sách các lệnh AIchatREVIT đã gọi trong lượt này. Bấm để mở hoặc gập.";

        public static string StepsMore(int more) => "và " + Count(more) + " bước nữa";

        public const string StepRunning = "đang làm";

        public const string StepFailed = "lệnh báo lỗi";

        public const string StepMarkDone = "✓";

        public const string StepMarkRunning = "…";

        public const string StepMarkFailed = "✗";

        public const string StepMarkStopped = "■";

        public const string StepStopped = "đã dừng";

        // ---------------- U9: thiết lập lần đầu ----------------

        public const string StartTitle = "Bắt đầu với AIchatREVIT";

        public const string StartStepConsent = "① Đồng ý dữ liệu";

        public const string StartStepAccount = "② Cài và đăng nhập Claude";

        public const string StartStepTry = "③ Thử một câu";

        public const string StartPlanNote = "Gói Claude Free không dùng được; cần gói Pro, Max hoặc Ultra.";

        public const string StartInstallButton = "Cài giúp tôi";

        public const string StartLoginButton = "Đăng nhập";

        public const string StartOpenSettingsButton = "Mở Cài đặt";

        public const string StartTryButton = "Thử câu này";

        public const string StartTryToolTip = "Điền câu thử chỉ đọc vào ô nhập và gửi. Câu này không đổi gì trong mô hình.";

        public const string StartTrySentence = "Liệt kê các tầng của dự án.";

        public const string StartDismiss = "Để sau";

        public const string StartDismissToolTip = "Ẩn thẻ này. Bạn vẫn dùng Cài đặt để cài hoặc đăng nhập.";

        public const string StartBusy = "Đang làm…";

        public const string StartDone = "đã xong";

        // ---------------- U10: mẫu câu và "Câu của tôi" ----------------

        public const string TemplateFill = "Điền";

        public const string TemplateFillToolTip = "Ghép các số vào câu rồi điền vào ô nhập (chưa gửi).";

        public const string TemplateCancel = "Huỷ";

        public const string TemplateLengthLabel = "Dài (m)";

        public const string TemplateWidthLabel = "Rộng (m)";

        public const string TemplateHeightLabel = "Cao (m)";

        public const string TemplateLevelLabel = "Tầng";

        public const string TemplateInvalid = "Điền số lớn hơn 0 vào các ô số.";

        public const string TemplateHint = "Câu có chỗ trống: bấm để điền số.";

        public const string SavedPromptsHeader = "Câu của tôi";

        public const string SavePrompt = "☆";

        public const string SavePromptToolTip = "Lưu câu này vào Câu của tôi.";

        public const string SavedPromptRemove = "Xoá";

        public const string SavedPromptRemoveToolTip = "Xoá câu này khỏi Câu của tôi.";

        public const string SavedPromptUseToolTip = "Điền câu này vào ô nhập (chưa gửi).";

        public const string SavedPromptSaved = "Đã lưu vào Câu của tôi.";

        public const string SavedPromptDuplicate = "Câu này đã có trong Câu của tôi.";

        public const string SavedPromptTooLong = "Câu dài quá giới hạn lưu (500 ký tự) nên chưa lưu.";

        public const string SavedPromptFull = "Câu của tôi đã đủ 20 câu. Xoá bớt một câu rồi lưu lại.";

        public const string SavedPromptSaveFailed = "Không lưu được Câu của tôi vào máy. Câu chỉ còn tới khi đóng Revit.";
    }
}
