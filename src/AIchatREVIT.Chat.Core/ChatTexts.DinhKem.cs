using AIchatREVIT.Chat.Attachments;

namespace AIchatREVIT.Chat
{
    /// <summary>Feedback F2: chữ của phần đính kèm file.</summary>
    public static partial class ChatTexts
    {
        public const string AttachFiles = "Đính kèm file";

        public const string AttachFilesToolTip =
            "Đính kèm ảnh (PNG, JPG) hoặc file Word (.docx) vào tin này. Bạn cũng có thể kéo file vào khung chat, hoặc dán ảnh chụp màn hình bằng Ctrl+V.";

        public const string AttachPickerTitle = "Chọn ảnh hoặc file Word để đính kèm";

        public const string AttachFileFilter = "Ảnh và Word (*.png;*.jpg;*.jpeg;*.docx)|*.png;*.jpg;*.jpeg;*.docx|Mọi file (*.*)|*.*";

        /// <summary>Dòng chủ dự án chốt: hiện khi có file đính kèm.</summary>
        public const string AttachNote = "File đính kèm được gửi tới máy chủ mô hình cùng tin nhắn.";

        public const string AttachNeedsText = "Gõ thêm lời nhắn rồi bấm Gửi.";

        public const string AttachReading = "Mình đang đọc file đính kèm…";

        public const string AttachRemove = "Bỏ";

        public static string AttachRemoveName(string name) => "Bỏ file " + name;

        public static string AttachChipImage(string name) => "Ảnh: " + name;

        public static string AttachChipDocument(string name, bool truncated) => "Word: " + name + (truncated ? " (đã cắt bớt)" : string.Empty);

        /// <summary>Dòng ghi tên file trong tin của khách (cũng là thứ lịch sử giữ lại: chỉ tên).</summary>
        public static string AttachedLine(string names) => "Đính kèm: " + names;

        public static string PastedImageName(int number) => "ảnh dán " + number + ".png";

        public static string AttachTooMany => "Mỗi tin đính kèm tối đa " + AttachmentLimits.MaxFiles + " file.";

        public static string AttachTooLarge(string name) =>
            "File " + name + " lớn quá " + (AttachmentLimits.MaxFileBytes / (1024 * 1024)) + " MB nên mình chưa đính kèm.";

        public static string AttachPdf(string name) => "Mình chưa đọc được PDF (" + name + "). Bạn gửi ảnh PNG, JPG hoặc file Word (.docx) nhé.";

        public static string AttachUnsupported(string name) => "Mình chỉ nhận ảnh PNG, JPG và file Word (.docx), chưa nhận " + name + ".";

        public static string AttachImageTooBig(string name) => "Ảnh " + name + " có kích thước quá lớn. Bạn thu nhỏ rồi gửi lại nhé.";

        public static string AttachImageBad(string name) => "Mình không mở được ảnh " + name + ". File có thể bị hỏng.";

        public static string AttachDocumentBad(string name) => "Mình không đọc được file Word " + name + ". File có thể bị hỏng hoặc quá lớn.";

        public static string AttachDocumentNoText(string name) => "File Word " + name + " không có chữ (mình chỉ đọc chữ, không đọc hình trong đó).";

        public static string AttachTruncated(string name) =>
            "File " + name + " dài quá nên mình chỉ lấy phần đầu.";

        public static string AttachDocumentFull(string name) => "Các file Word trong tin này đã dài tối đa nên mình chưa đính kèm " + name + ".";

        public static string AttachReadFailed(string name) => "Mình không đọc được file " + name + ". Bạn đóng chương trình đang mở file rồi thử lại.";

        public const string AttachDroppedDocumentChanged = "Bạn đã chuyển sang file khác nên mình bỏ file đính kèm chưa gửi.";

        public const string AttachKeptAfterError = "Mình giữ lại file đính kèm để bạn gửi lại.";

        public const string AttachNotKept = "File đính kèm của tin đó chưa được gửi. Bạn đính kèm lại nhé.";

        public static string QueuedFiles(int count) => " (kèm " + count + " file)";
    }
}
