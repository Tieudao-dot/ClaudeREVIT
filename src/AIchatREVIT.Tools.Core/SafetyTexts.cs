using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Lời văn một thẻ xác nhận trong khung chat (đợt LV1: trước đây là hộp TaskDialog của Revit).</summary>
    public sealed class ConfirmationText
    {
        public ConfirmationText(string title, string instruction, string content, IReadOnlyList<string>? lines = null)
        {
            Title = title;
            Instruction = instruction;
            Content = content;
            Lines = lines ?? new string[0];
        }

        /// <summary>Đợt LV1: danh sách kế hoạch ("24 tường", "3 sàn"…), mỗi dòng một mục; rỗng với thẻ thường.</summary>
        public IReadOnlyList<string> Lines { get; }

        /// <summary>Tiêu đề cửa sổ.</summary>
        public string Title { get; }

        /// <summary>Dòng chữ lớn (MainInstruction).</summary>
        public string Instruction { get; }

        /// <summary>Phần giải thích (MainContent), kết thúc bằng câu hỏi; nút mặc định là "Không".</summary>
        public string Content { get; }
    }

    /// <summary>
    /// Chữ tiếng Việt của phần an toàn (giai đoạn 4) mà khách thấy: hộp xác nhận trong Revit, nhãn kết quả trong nhật ký,
    /// thông báo trong khung chat. Lời văn là đề xuất, chờ chủ dự án duyệt (mục "Lời văn chờ duyệt" của docs/ban-giao/gd4.md).
    /// Câu gửi Claude (tiếng Anh) vẫn ở <see cref="ToolErrors"/>.
    /// </summary>
    public static class SafetyTexts
    {
        public const string DialogTitle = "AIchatREVIT";

        /// <summary>Nút đồng ý của thẻ xác nhận trong khung chat (đợt LV1; thay nút "Có" của TaskDialog).</summary>
        public const string ConfirmYes = "Đồng ý";

        /// <summary>Nút từ chối của thẻ xác nhận (nút mặc định: Enter hay đóng thẻ cũng là Không).</summary>
        public const string ConfirmNo = "Không";

        /// <summary>Số dòng chi tiết tối đa trong hộp xác nhận (số kỹ thuật: hộp không dài quá màn hình).</summary>
        private const int MaxDetailLines = 12;

        /// <summary>Lời văn hộp xác nhận cho một lệnh ghi mà cổng an toàn phải hỏi.</summary>
        public static ConfirmationText Confirmation(WriteIntent intent)
        {
            if (intent == null)
            {
                throw new ArgumentNullException(nameof(intent));
            }

            // Bước khép K2: câu tóm tắt và dòng chi tiết có thể chứa tên do Claude đặt; mỗi cái giữ đúng một dòng (OneLineText).
            string details = DetailLines(intent.Details);
            if (intent.IsProjectData)
            {
                return new ConfirmationText(
                    DialogTitle,
                    "AIchatREVIT muốn ghi vào sổ của dự án: " + OneLineText.Flatten(intent.Summary),
                    "Đây là dữ liệu dự án lưu trên máy này (không đổi mô hình Revit, Ctrl+Z không hoàn tác được). Muốn sửa dòng nào thì bấm Không "
                    + "rồi nói cho mình.\n\nBạn có đồng ý ghi không?",
                    intent.DataLines);
            }

            if (intent.IsExport)
            {
                return ExportConfirmation(intent, details);
            }

            string flatSummary = OneLineText.Flatten(intent.Summary);
            if (intent.Plan != null && !intent.Destructive)
            {
                return PlanConfirmation(intent, flatSummary, details);
            }

            if (intent.IrreversibleWarning != null && !intent.Destructive)
            {
                return new ConfirmationText(
                    DialogTitle,
                    intent.CautionHeadline ?? "AIchatREVIT muốn đánh dấu lần sửa là ĐÃ PHÁT HÀNH.",
                    (string.IsNullOrEmpty(flatSummary) ? string.Empty : flatSummary + "\n\n")
                    + details
                    + intent.IrreversibleWarning + "\n\n" + (intent.CautionQuestion ?? "Bạn có đồng ý phát hành không?"));
            }

            if (intent.Destructive)
            {
                return new ConfirmationText(
                    DialogTitle,
                    flatSummary,
                    details
                    + "Các phần tử phụ thuộc (vd cửa nằm trên tường bị xoá) cũng bị xoá theo. Xoá xong vẫn hoàn tác được bằng Ctrl+Z.\n\n"
                    + "Bạn có đồng ý xoá không?");
            }

            string count = intent.ElementCount.ToString(CultureInfo.InvariantCulture);
            string summary = string.IsNullOrEmpty(flatSummary) ? string.Empty : flatSummary + "\n\n";
            const string Undo = " Mỗi lệnh là một bước hoàn tác: làm xong vẫn quay lại được bằng Ctrl+Z.\n\n";
            if (intent.EarlierInTurn > 0)
            {
                // Bước test tổng thể: cộng dồn trong một lượt chat. Nói rõ là cộng dồn cả lượt, không phải riêng lệnh này.
                string earlier = intent.EarlierInTurn.ToString(CultureInfo.InvariantCulture);
                string total = intent.TurnTotal.ToString(CultureInfo.InvariantCulture);
                return new ConfirmationText(
                    DialogTitle,
                    "AIchatREVIT muốn thay đổi thêm " + count + " phần tử (lệnh \"" + DisplayName(intent.ToolName) + "\"); cộng dồn cả lượt chat này là "
                    + total + " phần tử.",
                    summary
                    + details
                    + "Trong lượt chat này (từ tin nhắn bạn gửi tới khi mình trả lời xong) mình đã thay đổi " + earlier
                    + " phần tử mà bạn chưa xác nhận. Mình cộng dồn số phần tử của mọi lệnh trong một lượt và hỏi lại khi tổng vượt "
                    + SafetyLimits.ConfirmAboveTurnElementCount.ToString(CultureInfo.InvariantCulture)
                    + " phần tử. Bấm Đồng ý: làm lệnh này và đếm lại từ đầu. Bấm Không: lệnh này không làm gì, các thay đổi trước vẫn giữ."
                    + Undo
                    + "Bạn có đồng ý cho mình làm tiếp không?");
            }

            return new ConfirmationText(
                DialogTitle,
                "AIchatREVIT muốn thay đổi " + count + " phần tử cùng lúc (lệnh \"" + DisplayName(intent.ToolName) + "\").",
                summary
                + details
                + "Lệnh này thay đổi nhiều hơn " + SafetyLimits.ConfirmAboveElementCount.ToString(CultureInfo.InvariantCulture)
                + " phần tử nên mình hỏi lại trước khi làm. Cả lệnh là một bước hoàn tác: làm xong vẫn quay lại được bằng Ctrl+Z.\n\n"
                + "Bạn có đồng ý cho mình làm không?");
        }

        /// <summary>
        /// Đợt LV1 (Q2 phương án b): thẻ kế hoạch tạo mới của lệnh gộp / <c>run_steps</c>: "sẽ tạo 24 tường, 3 sàn, 9 cửa". Khách đồng ý
        /// MỘT lần cho cả phần tạo mới; xoá / sửa cái có sẵn hỏi riêng. Lời văn chờ chủ dự án duyệt (bảng trong docs/ban-giao/lv1-at.md).
        /// </summary>
        private static ConfirmationText PlanConfirmation(WriteIntent intent, string flatSummary, string details)
        {
            CreationPlan plan = intent.Plan!;
            IReadOnlyList<string> lines = plan.Items.Select(i => i.Count.ToString(CultureInfo.InvariantCulture) + " " + i.Label).ToList();
            string summary = string.IsNullOrEmpty(flatSummary) ? string.Empty : flatSummary + "\n\n";
            return new ConfirmationText(
                DialogTitle,
                "AIchatREVIT muốn dựng " + plan.Total.ToString(CultureInfo.InvariantCulture) + " phần tử mới (lệnh \"" + DisplayName(intent.ToolName) + "\"):",
                summary
                + details
                + "Đồng ý một lần là mình tạo mọi phần tử trong danh sách trên, không hỏi lại giữa chừng. Cả lệnh là một bước hoàn tác: "
                + "làm xong vẫn quay lại được bằng Ctrl+Z. Xoá hay sửa phần tử đã có trong mô hình không nằm trong kế hoạch này và vẫn được hỏi riêng.\n\n"
                + "Bạn có đồng ý cho mình dựng theo kế hoạch này không?",
                lines);
        }

        /// <summary>
        /// Đợt nâng cấp 2 (M0, Đ1): hộp hỏi trước khi xuất lớn (quá <see cref="ToolLimits.ConfirmAboveExportItems"/> mục) hoặc xuất
        /// IFC (luôn hỏi). Nói rõ xuất KHÔNG đổi mô hình (khác hộp hỏi của lệnh ghi), file đi đâu, Revit sẽ bận. Mặc định "Không".
        /// Lời văn chờ chủ dự án duyệt (bảng "Lời văn chờ duyệt" trong docs/ban-giao/m0.md).
        /// </summary>
        private static ConfirmationText ExportConfirmation(WriteIntent intent, string details)
        {
            string summary = (intent.Summary ?? string.Empty).TrimEnd('.');
            string what = summary.StartsWith("Xuất ", StringComparison.Ordinal) ? "xuất " + summary.Substring("Xuất ".Length) : summary;
            string why = intent.Scope == WriteScope.ExportTemporaryTransaction
                ? "Xuất IFC đọc toàn bộ mô hình nên thường lâu nhất; mình luôn hỏi trước khi xuất IFC."
                : "Lần này xuất nhiều hơn " + ToolLimits.ConfirmAboveExportItems.ToString(CultureInfo.InvariantCulture)
                    + " mục nên mình hỏi lại trước khi làm.";
            return new ConfirmationText(
                DialogTitle,
                "AIchatREVIT muốn " + what + " vào thư mục " + intent.ExportFolder + ".",
                details
                + "Revit sẽ bận trong lúc xuất (có thể vài phút). " + why + "\n\n"
                + "Xuất file không thay đổi mô hình và không tạo bước hoàn tác. Mỗi lần xuất là một thư mục mới, không ghi đè file nào.\n\n"
                + "Xuất không?");
        }

        /// <summary>Nhãn kết quả trong file nhật ký.</summary>
        public static string OutcomeLabel(CommandOutcome outcome)
        {
            switch (outcome)
            {
                case CommandOutcome.Success: return "Thành công";
                case CommandOutcome.Error: return "Lỗi";
                case CommandOutcome.DeclinedByUser: return "Người dùng từ chối";
                case CommandOutcome.CardNotAsked: return "Chưa hỏi được người dùng";
                case CommandOutcome.Refused: return "Từ chối ghi";
                case CommandOutcome.Busy: return "Revit đang bận";
                case CommandOutcome.Cancelled: return "Đã huỷ trước khi chạy";
                case CommandOutcome.Unknown: return "Chưa rõ kết quả";
                case CommandOutcome.FinishedLateSuccess: return "Chạy xong muộn (thành công)";
                case CommandOutcome.FinishedLateError: return "Chạy xong muộn (lỗi, không đổi gì)";
                case CommandOutcome.CancelledByUser: return "Người dùng huỷ giữa chừng (đã hoàn tác)";
                default: return outcome.ToString();
            }
        }

        /// <summary>
        /// Thông báo trong khung chat cho các kết quả người dùng cần biết ngay (Revit đang bận, chưa rõ kết quả), hoặc null.
        /// Các kết quả khác Claude tự kể lại trong câu trả lời.
        /// </summary>
        public static string? ChatNotice(CommandLogEntry entry)
        {
            if (entry == null)
            {
                return null;
            }

            string name = DisplayName(entry.Tool);
            switch (entry.Outcome)
            {
                case CommandOutcome.Busy:
                    return "Revit đang bận nên chưa làm lệnh \"" + name + "\": có thể đang mở một hộp thoại, đang ở giữa một lệnh khác "
                        + "hoặc thẻ xác nhận của AIchatREVIT ở cửa sổ riêng đang chờ bạn. Mô hình không đổi. Hãy đóng hộp thoại hoặc bấm Esc để thoát lệnh "
                        + "đang làm, rồi nhờ mình thử lại.";
                case CommandOutcome.CancelledByUser:
                    return "Đã dừng lệnh \"" + name + "\" theo ý bạn. Mô hình đã trở về như trước lệnh này (không có phần tử nào được giữ lại).";
                case CommandOutcome.Unknown when entry.Message == ToolErrors.CancelledWhileRunning:
                    // Người dùng bấm Dừng (hoặc Claude Code thôi chờ) khi lệnh đã bắt đầu trong Revit, vd hộp xác nhận đang mở: không
                    // phải "chạy quá lâu", và Claude đã dừng nên không tự đọc lại mô hình (bước test giai đoạn 4).
                    return "Lệnh \"" + name + "\" đã bắt đầu trong Revit trước khi lượt chat dừng (có thể thẻ xác nhận ở cửa sổ riêng vẫn đang "
                        + "chờ bạn), nên chưa rõ kết quả. Nếu thẻ xác nhận còn mở, bạn vẫn chọn Đồng ý / Không như bình thường; xem lại mô hình "
                        + "trước khi nhờ AIchatREVIT làm tiếp.";
                case CommandOutcome.Unknown:
                    return "Lệnh \"" + name + "\" chạy quá lâu (có thể thẻ xác nhận ở cửa sổ riêng vẫn đang chờ bạn), nên chưa rõ kết quả. "
                        + "AIchatREVIT sẽ đọc lại mô hình trước khi làm tiếp. Nếu thẻ xác nhận còn mở, bạn vẫn chọn Đồng ý / Không như bình thường.";
                case CommandOutcome.Error when entry.Message == ToolErrors.NoDocument:
                case CommandOutcome.Refused when entry.Message == ToolErrors.NoDocument:
                    // Giai đoạn 7: khách cần biết ngay phải làm gì trong Revit, không chỉ dựa vào câu Claude tự kể lại.
                    return NoDocumentNotice;
                case CommandOutcome.Error when entry.Message == ToolErrors.FamilyDocument:
                case CommandOutcome.Refused when entry.Message == ToolErrors.FamilyDocument:
                    return FamilyDocumentNotice;
                case CommandOutcome.Refused when entry.Message == ToolErrors.ReadOnlyDocument:
                    return ReadOnlyDocumentNotice;
                case CommandOutcome.FinishedLateSuccess:
                    // Bước test giai đoạn 7: ghi giờ chạy xong, để hai lệnh cùng tên chạy xong muộn là hai thông báo khác nhau. Khung
                    // chat gộp thông báo giống hệt (giai đoạn 7), mà mỗi lệnh chạy muộn là một bước Ctrl+Z riêng, khách phải thấy đủ.
                    return "Lệnh \"" + name + "\" vừa chạy xong trong Revit lúc " + entry.Time.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture)
                        + " (sau khi AIchatREVIT đã thôi chờ). Nếu không muốn giữ thay đổi, bấm Ctrl+Z.";
                default:
                    return null;
            }
        }

        /// <summary>Lệnh gặp lúc Revit không có dự án nào đang mở (giai đoạn 7).</summary>
        public const string NoDocumentNotice =
            "Revit chưa mở dự án nào nên AIchatREVIT chưa đọc hay vẽ được gì. Hãy mở hoặc tạo một dự án trong Revit (File > New > Project), "
            + "rồi gửi lại yêu cầu.";

        /// <summary>Lệnh gặp lúc đang ở Family Editor (giai đoạn 7).</summary>
        public const string FamilyDocumentNotice =
            "Revit đang mở một family (Family Editor), không phải dự án, nên AIchatREVIT không làm được. Hãy chuyển sang cửa sổ của "
            + "dự án rồi gửi lại yêu cầu.";

        /// <summary>Lệnh ghi gặp tài liệu chỉ đọc (giai đoạn 7).</summary>
        public const string ReadOnlyDocumentNotice =
            "Dự án đang mở ở chế độ chỉ đọc nên AIchatREVIT không sửa được mô hình. Hãy mở một bản sửa được (Save As ra file mới) rồi gửi "
            + "lại yêu cầu.";

        /// <summary>Thông báo trong khung chat khi kết nối giữa Claude và Revit (MCP server) đã dừng.</summary>
        public const string McpStopped =
            "Kết nối giữa AIchatREVIT và Revit đã dừng, nên mình chưa thao tác được mô hình. Hãy lưu bài, đóng và mở lại Revit. "
            + "Nếu vẫn bị, gửi thư mục nhật ký cho người hỗ trợ.";

        /// <summary>Tên tiếng Việt của lệnh (từ <see cref="ToolNames.DisplayNames"/>), hoặc tên gốc.</summary>
        public static string DisplayName(string tool) =>
            tool != null && ToolNames.DisplayNames.TryGetValue(tool, out string? name) ? name : (tool ?? string.Empty);

        private static string DetailLines(IReadOnlyList<string> details)
        {
            if (details == null || details.Count == 0)
            {
                return string.Empty;
            }

            // Bước khép K2: tên do Claude đặt (tường, view, sheet…) có ký tự xuống dòng thì không chèn được dòng "•" giả vào hộp hỏi.
            IEnumerable<string> shown = details.Take(MaxDetailLines).Select(d => "• " + OneLineText.Flatten(d));
            string text = string.Join("\n", shown);
            if (details.Count > MaxDetailLines)
            {
                text += "\n• … và " + (details.Count - MaxDetailLines).ToString(CultureInfo.InvariantCulture) + " dòng nữa";
            }

            return text + "\n\n";
        }
    }
}
