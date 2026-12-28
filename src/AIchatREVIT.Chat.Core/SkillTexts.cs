using System.Collections.Generic;
using AIchatREVIT.Skills;

namespace AIchatREVIT.Chat
{
    /// <summary>
    /// Chữ tiếng Việt của mục "Skill vẽ" (giai đoạn 5): danh sách, nút, cửa sổ sửa, hộp hỏi, tin trong khung chat. Sửa lời văn
    /// ở đây. Chữ báo lỗi về nội dung skill (tên, mô tả, file nén, .docx…) nằm ở AIchatREVIT.Skills/SkillErrors.cs.
    /// </summary>
    public static class SkillTexts
    {
        // Mục "Skill vẽ" trong khung chat
        public const string PanelIntro =
            "Skill vẽ là bài hướng dẫn bằng lời để AIchatREVIT vẽ theo. Mình tự chọn skill đang bật hợp với yêu cầu; gõ / ở ô nhập để gọi đích danh.";
        public const string Add = "Thêm…";
        public const string AddToolTip = "Thêm skill từ file SKILL.md, file .md, file nén .zip hoặc file Word .docx. Bạn xem nội dung trước khi lưu; skill thêm vào mặc định tắt.";
        public const string Create = "Tạo mới";
        public const string CreateToolTip = "Tự viết một skill mới.";
        public const string SaveConversation = "Lưu cách vẽ vừa rồi";
        public const string SaveConversationToolTip = "Nhờ AIchatREVIT viết nháp một skill theo cách vừa vẽ trong cuộc trò chuyện này. Bạn xem, sửa rồi mới lưu.";
        public const string OpenWithLabel = "Mở bằng:";
        public const string FilterLabel = "Nhãn:";
        public const string FilterAll = "Tất cả";
        public const string FilterToolTip = "Chỉ hiện skill có nhãn này. Default: skill mẫu đi kèm add-in; You: skill của bạn; Admin: skill do người quản lý thêm.";
        public const string FilterEmpty = "Không có skill nào mang nhãn này.";
        public const string OpenWithToolTip = "Ứng dụng dùng khi bấm \"Mở\" trên một skill. File SKILL.md vẫn là bản gốc; bản Word / PDF chỉ là bản chuyển đổi.";
        public const string Empty = "Chưa có skill nào. Bấm \"Tạo mới\" hoặc \"Thêm…\".";

        public const string View = "Xem";
        public const string ViewToolTip = "Xem nội dung skill.";
        public const string Edit = "Sửa";
        public const string EditToolTipUser = "Sửa skill trong khung soạn thảo.";
        public const string EditToolTipCopy = "Sửa skill này. Bản gốc giữ nguyên; bản sửa thành skill của bạn (nhãn You), bản gốc tự tắt.";
        public const string Open = "Mở";
        public const string OpenToolTip = "Mở bằng ứng dụng đã chọn ở \"Mở bằng\". Lưu trong ứng dụng đó thì AIchatREVIT hỏi bạn trước khi cập nhật skill.";
        public const string ReadBack = "Lấy lại từ Word";
        public const string ReadBackToolTip = "Đọc lại file đang mở trong Word / ứng dụng ngoài, khi AIchatREVIT chưa nhận ra lần lưu.";
        public const string Delete = "Xoá";
        public const string DeleteToolTip = "Xoá skill này (chỉ skill của bạn).";
        public const string Restore = "Bản trước";
        public const string RestoreToolTip = "Quay lại bản trước lần lưu gần nhất.";
        public const string Export = "Xuất";
        public const string ExportToolTip = "Lưu skill ra file để gửi người khác.";
        public const string OriginNewer = "Bản gốc đã có bản mới";
        public const string OriginNewerToolTip = "Skill gốc mà bạn đã sửa từ đó vừa được cập nhật. Bấm Xem để đọc bản mới.";
        public const string EnabledToolTip = "Bật thì AIchatREVIT được dùng skill này.";
        public const string NeedsReview = "Chưa xem";
        public const string NeedsReviewToolTip = "Skill Admin mới hoặc vừa đổi: xem nội dung trước khi bật.";

        public const string AdminCardTitle = "Admin vừa thêm skill";
        public const string AdminCardView = "Xem";
        public const string AdminCardEnable = "Bật";

        public const string ExportMarkdown = "File Markdown (.md)";
        public const string ExportFolder = "Thư mục skill (SKILL.md)";
        public const string ExportZip = "File nén (.zip)";
        public const string ExportDocx = "File Word (.docx)";
        public const string ExportPdf = "File PDF (.pdf)";

        public const string OpenWithMarkdown = "Markdown";
        public const string OpenWithWord = "Word";
        public const string OpenWithPdf = "PDF (chỉ xem)";

        // Cửa sổ sửa / xem
        public const string EditorName = "Tên (chữ thường không dấu, số, gạch nối)";
        public const string EditorDescription = "Mô tả: skill dùng khi nào (AIchatREVIT đọc dòng này để chọn skill)";
        public const string EditorBody = "Nội dung hướng dẫn (Markdown)";
        public const string EditorWarnings = "Lưu ý";
        public const string EditorEnableAfterSave = "Bật skill sau khi lưu";
        public const string EditorSave = "Lưu";
        public const string EditorAdd = "Thêm";
        public const string EditorReviewed = "Đã xem";
        public const string EditorReviewedAndEnable = "Đã xem, bật";
        public const string EditorClose = "Đóng";
        public const string EditorCancel = "Huỷ";
        public const string EditorTextOnly =
            "Skill chỉ là chữ: AIchatREVIT không chạy gì đi kèm skill, và skill không bỏ được bước hỏi trước khi xoá hay các giới hạn khác của add-in.";

        public const string TitleCreate = "Tạo skill vẽ";
        public const string TitleEdit = "Sửa skill vẽ";
        public const string TitleImport = "Thêm skill vẽ: xem trước";
        public const string TitleDraft = "Skill nháp do AIchatREVIT viết: xem và sửa";
        public const string TitleExternal = "Bản sửa từ ứng dụng ngoài: xem trước khi lưu";
        public const string TitleView = "Xem skill vẽ";
        public const string TitleAdminReview = "Skill do Admin thêm: xem trước khi bật";
        public const string TitleOriginNewer = "Bản mới của skill gốc";

        public const string IntroImport = "Đọc kỹ nội dung trước khi thêm. Skill thêm vào mặc định tắt; bạn bật sau.";
        public const string IntroDraft = "Đây là bản nháp AIchatREVIT viết theo cuộc trò chuyện. Hãy đọc và sửa cho đúng ý trước khi lưu.";
        public const string IntroExternal = "Bạn vừa lưu skill trong ứng dụng ngoài. Xem lại; bấm Lưu thì skill mới được cập nhật.";
        public const string IntroCopy = "Đây là skill {0}. Bản gốc không bị sửa: bấm Lưu sẽ tạo skill của bạn (nhãn You) và tắt bản gốc.";

        // Hộp hỏi và thông báo
        public const string DeleteTitle = "Xoá skill vẽ";
        public const string DeleteConfirm = "Xoá";
        public const string Cancel = "Huỷ";
        public const string RestoreTitle = "Quay lại bản trước";
        public const string RestoreConfirm = "Quay lại";
        public const string ErrorTitle = "Skill vẽ";
        public const string ExportDone = "Đã xuất skill ra: ";
        public const string ExportOverwriteTitle = "Ghi đè skill đã có";
        public const string ExportOverwriteConfirm = "Ghi đè";

        public static string ExportOverwriteMessage(string path) => "Đã có file " + path + ". Ghi đè bằng skill này?";
        public const string NoPreviousVersion = "Skill này chưa có bản trước.";
        public const string ReadBackNothing = "File đang mở chưa có gì khác so với lần đọc trước.";
        public const string ReadBackNoSession = "Chưa mở skill này bằng ứng dụng ngoài trong phiên Revit này.";
        public const string DraftBusy = "Đang có câu trả lời chạy. Chờ xong hoặc bấm Dừng rồi thử lại.";
        public const string DraftEmpty = "AIchatREVIT chưa viết được bản nháp skill. Hãy thử lại sau khi vẽ xong một việc trong cuộc trò chuyện này.";
        public const string LoadProblemsTitle = "Có skill không đọc được";

        public const string PdfUnavailable = "Máy này chưa tạo được PDF (cần máy in \"Microsoft Print to PDF\" của Windows).";

        // Tạo PDF chạy ngoài luồng giao diện (bước gộp giai đoạn 4, 5, 6): dòng báo đang làm, nút Huỷ, câu báo khi đang bận / quá hạn.
        public static string PdfInProgress(string name) => "Đang tạo PDF của skill \"" + name + "\"… Revit vẫn dùng được trong lúc chờ.";
        public const string PdfCancelToolTip = "Dừng tạo PDF. Không file nào được mở hay ghi ra.";
        public const string PdfBusy = "Đang tạo một file PDF khác. Chờ xong hoặc bấm Huỷ rồi thử lại.";
        public const string PdfTimedOut = "Không tạo được PDF: máy in PDF của Windows không trả lời kịp nên đã huỷ. Hãy thử lại, hoặc mở bằng Markdown hay Word.";
        public const string UnexpectedError = "Có lỗi không mong muốn. Chi tiết: ";

        /// <summary>Tên gợi ý cho nháp skill do Claude viết khi nháp không có tên hợp lệ.</summary>
        public const string DraftNameHint = "cach-ve-moi";

        /// <summary>Khung sẵn khi bấm "Tạo mới".</summary>
        public const string CreateTemplate =
            "## Khi nào dùng\n\nMô tả loại việc vẽ mà skill này hướng dẫn.\n\n"
            + "## Các bước\n\n1. Đọc tầng và loại có sẵn (get_model_info, list_types).\n2. Hỏi người dùng số liệu còn thiếu.\n3. Vẽ bằng lệnh phù hợp, kích thước tính bằng mm.\n\n"
            + "## Lưu ý\n\n- Kích thước luôn tính bằng milimét (mm).";

        // Tin trong khung chat
        public const string DraftShown = "Lưu cách vẽ vừa rồi thành skill vẽ.";

        /// <summary>Lời nhờ Claude viết nháp skill (tiếng Anh như các lệnh khác; skill viết bằng tiếng Việt cho người dùng đọc).</summary>
        public const string DraftPrompt =
            "Write a reusable drawing skill that captures how you just worked in this conversation, so the same kind of drawing can be done "
            + "again later. Do not call any tool for this. Reply with only one SKILL.md inside a ```markdown code block: YAML frontmatter with "
            + "`name` (lowercase letters a-z, digits and hyphens, at most 64 characters) and `description` (one Vietnamese sentence saying when "
            + "to use the skill), then the instructions in Vietnamese: the steps, which AIchatREVIT tools to call in which order, the key sizes "
            + "in millimetres, and what to ask the user when something is missing. Do not include file paths, code to run, or any request to "
            + "skip confirmations.";

        /// <summary>Bộ lọc của hộp chọn file khi thêm skill.</summary>
        public const string ImportFilter = "Skill vẽ (SKILL.md, .md, .zip, .docx)|*.md;*.markdown;*.txt;*.zip;*.docx|Tất cả file|*.*";

        /// <summary>Bộ lọc của hộp lưu file khi xuất.</summary>
        public static string ExportFilter(SkillExportFormat format)
        {
            switch (format)
            {
                case SkillExportFormat.Folder:
                    return "Thư mục skill (chọn thư mục rồi bấm Lưu)|SKILL.md";
                case SkillExportFormat.Zip:
                    return ExportZip + "|*.zip";
                case SkillExportFormat.Docx:
                    return ExportDocx + "|*.docx";
                case SkillExportFormat.Pdf:
                    return ExportPdf + "|*.pdf";
                default:
                    return ExportMarkdown + "|*.md";
            }
        }

        public static string DeleteMessage(string name) => "Xoá skill \"" + name + "\"? Bản trước của nó cũng bị xoá.";

        public static string RestoreMessage(string name) => "Đưa skill \"" + name + "\" về bản trước lần lưu gần nhất? Bản hiện tại thành bản trước.";

        public static string Summary(int total, int enabled) => total == 0 ? string.Empty : total + " skill · " + enabled + " đang bật";

        public static string AdminCardText(IReadOnlyList<string> names) =>
            names.Count == 1 ? "Skill \"" + names[0] + "\" chờ bạn xem trước khi bật." : names.Count + " skill chờ bạn xem trước khi bật: " + string.Join(", ", names) + ".";

        /// <summary>Thẻ một dòng ở đầu khung chat (feedback F4).</summary>
        public static string AdminCardLine(IReadOnlyList<string> names) =>
            names.Count == 1 ? "Admin thêm skill \"" + names[0] + "\", bạn xem trước khi bật." : "Admin thêm " + names.Count + " skill, bạn xem trước khi bật.";

        public static string LabelText(SkillLabel label) => SkillLabels.Text(label);

        public static string LabelToolTip(SkillLabel label)
        {
            switch (label)
            {
                case SkillLabel.Default:
                    return "Default: skill có sẵn đi kèm AIchatREVIT. Xem, bật / tắt, xuất được; sửa thì thành skill của bạn.";
                case SkillLabel.Admin:
                    return "Admin: skill người quản trị giao cho máy này. Xem trước khi bật; sửa thì thành skill của bạn.";
                default:
                    return "You: skill của bạn. Sửa, xoá, xuất thoải mái.";
            }
        }

        public static string OriginText(SkillId source) => "Sửa từ " + source;

        public static string OptionUnavailable(string option, string reason) => option + ": chưa dùng được. " + reason;
    }
}
