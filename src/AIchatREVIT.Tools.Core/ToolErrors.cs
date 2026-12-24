using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Lỗi của một lệnh, trả về Claude nguyên văn (tiếng Anh, cụ thể, kèm gợi ý sửa) bằng kết quả <c>isError</c>. Lệnh ghi
    /// ném lỗi này trước khi mở Transaction, hoặc bên trong Transaction (khi đó Transaction được rollback: mô hình không đổi).
    /// </summary>
    public class ToolException : Exception
    {
        public ToolException(string message)
            : base(message)
        {
        }

        public ToolException(string message, Exception inner)
            : base(message, inner)
        {
        }

        /// <summary>Ghi chú cho <see cref="ErrorJournal"/> (không gửi trợ lý): chỉ tên nhóm phần tử và số đếm, không tên hay chữ của dự án.</summary>
        public string? Diagnostic { get; set; }
    }

    /// <summary>Revit không nhận lệnh trong thời gian chờ (đang mở hộp thoại, đang trong lệnh khác); lệnh đã bị huỷ hẳn.</summary>
    public sealed class RevitBusyException : ToolException
    {
        public RevitBusyException(string message)
            : base(message)
        {
        }
    }

    /// <summary>
    /// Bên chờ đã thôi chờ trong khi Revit có thể vẫn đang chạy lệnh (quá <see cref="ToolLimits.FinishTimeout"/>, hoặc Claude
    /// Code huỷ sau khi Revit đã bắt đầu): kết quả chưa rõ. Nhật ký ghi "chưa rõ kết quả" (giai đoạn 4).
    /// </summary>
    public sealed class OutcomeUnknownException : ToolException
    {
        public OutcomeUnknownException(string message)
            : base(message)
        {
        }
    }

    /// <summary>Câu lỗi gửi Claude (tiếng Anh). Gom một chỗ để lời văn thống nhất.</summary>
    public static class ToolErrors
    {
        public static string Busy(TimeSpan waited) =>
            "Revit is busy: it did not accept the command within " + Seconds(waited) + " seconds (a dialog may be open, or the user is in the "
            + "middle of another command). The command was cancelled and will not run later; nothing was changed. Ask the user to finish "
            + "or close what they are doing in Revit, then try again.";

        public const string Closing = "Revit is closing; the command was not run and nothing was changed.";

        public const string Cancelled = "The request was cancelled before Revit started it; nothing was changed.";

        /// <summary>
        /// Đợt UX nhóm D: người dùng bấm Dừng khi lệnh ghi hàng loạt đang chạy. Lệnh đã rollback nguyên Transaction (mô hình về như
        /// trước lệnh); <paramref name="done"/> là số phần tử đã làm tới lúc huỷ (đã hoàn tác theo, không được lưu).
        /// </summary>
        public static string CancelledByUser(string toolName, int done, int total, string unit = "elements") =>
            "The user cancelled " + toolName + " (người dùng đã huỷ) after " + done.ToString(CultureInfo.InvariantCulture) + " of "
            + total.ToString(CultureInfo.InvariantCulture) + " " + unit + ". The whole command was rolled back: nothing was changed and nothing was saved. "
            + "Do not retry unless the user asks.";

        public const string CancelledWhileRunning =
            "The request was cancelled after Revit had already started the command, so it could not be stopped. Its outcome is unknown: "
            + "read the model again (get_model_info, get_selection, list_levels) before trying again.";

        public static string StillRunning(TimeSpan waited) =>
            "Revit started the command but it has not finished after " + Seconds(waited) + " seconds (for example a confirmation dialog is "
            + "still waiting for the user). Its outcome is unknown: read the model again (get_model_info, get_selection, list_levels) before "
            + "trying again.";

        public const string NoDocument = "No Revit project is open. Ask the user to open or create a project in Revit, then try again.";

        public const string FamilyDocument =
            "The active document is a family (Family Editor), not a project. AIchatREVIT only works in project documents. Ask the user to switch to a project.";

        public const string ReadOnlyDocument = "The active Revit document is read-only, so it cannot be changed. Ask the user to open an editable copy.";

        public const string NotModifiable =
            "Revit cannot change the document right now (another edit is in progress). Ask the user to finish the current command, then try again.";

        /// <summary>Vẽ shop A8: khách bấm Không ở thẻ phát hành lần sửa; cả lệnh không làm gì.</summary>
        public const string ProjectDataDeclined = "The user declined in the AIchatREVIT chat confirmation card; nothing was saved. Do not retry unless the user asks; ask what they want changed.";

        public const string IrreversibleDeclined = "The user declined in the AIchatREVIT chat confirmation card; nothing was changed, the revision was not issued. "
            + "Ask what they want instead.";

        /// <summary>Phần tử Revit không cho xoá riêng: nêu từng id, nhóm và phần tử chứa nó (nếu biết). Khách chưa bị hỏi.</summary>
        public static string CannotDelete(IReadOnlyList<KeyValuePair<ElementInfo, IReadOnlyList<long>>> locked)
        {
            const int max = 20;
            string list = string.Join(", ", locked.Take(max).Select(p => p.Key.Id.ToString(CultureInfo.InvariantCulture) + " (" + p.Key.Category
                + (p.Value.Count > 0 ? ", part of element " + p.Value[0].ToString(CultureInfo.InvariantCulture) : string.Empty) + ")"));
            if (locked.Count > max)
            {
                list += " and " + (locked.Count - max).ToString(CultureInfo.InvariantCulture) + " more";
            }

            return "Revit does not allow these elements to be deleted on their own: " + list + ". They are generated by or locked in another element "
                + "(for example a mullion of a curtain wall type). Nothing was deleted and the user was not asked. Leave these ids out, or delete the "
                + "element that contains them if the user wants that.";
        }

        /// <summary>Revit từ chối lúc xoá dù lần kiểm trước cho phép.</summary>
        public const string DeleteRefusedByRevit =
            "Revit does not allow one or more of these elements to be deleted on their own (they are generated by or locked in another element, for "
            + "example a mullion of a curtain wall type). The whole command was rolled back; nothing was deleted. Delete the elements one by one to "
            + "find which, or delete the element that contains them if the user wants that.";

        public const string DeleteDeclined = "The user declined the deletion in the AIchatREVIT chat confirmation card. Nothing was deleted.";

        /// <summary>Khách bấm Không (hoặc thẻ hết giờ, khung chat không hiện được thẻ) ở thẻ kế hoạch tạo mới của lệnh gộp.</summary>
        public static string PlanDeclined(int created) =>
            "The user declined the plan in the AIchatREVIT chat card (it would create " + created.ToString(CultureInfo.InvariantCulture)
            + " new elements). Nothing was changed. Ask the user what they want instead; do not split the plan into smaller calls to avoid the question.";

        /// <summary>Kế hoạch tạo mới vượt trần cứng: không hỏi, không làm.</summary>
        public static string PlanTooLarge(long created) =>
            "This plan would create " + created.ToString(CultureInfo.InvariantCulture) + " new elements, more than the limit of "
            + SafetyLimits.MaxPlanElements.ToString(CultureInfo.InvariantCulture)
            + " per command. Nothing was changed. Split the work into several smaller commands (for example one storey at a time); each is shown to the user separately.";

        /// <summary>Lệnh khai kế hoạch sai (không khớp số phần tử): lỗi của lệnh, không phải của khách.</summary>
        public const string PlanInvalid = "AIchatREVIT's safety rules refused this change: its creation plan is inconsistent. Nothing was changed.";

        /// <summary>Kế hoạch khai ít hơn số phần tử lệnh thật sự tạo: cả lệnh bị hoàn tác.</summary>
        public static string PlanExceeded(int declared, int actual) =>
            "The command created " + actual.ToString(CultureInfo.InvariantCulture) + " elements but its approved plan listed only "
            + declared.ToString(CultureInfo.InvariantCulture) + ". The whole command was rolled back; nothing was changed.";

        public const string WriteRefused = "AIchatREVIT's safety rules refused this change. Nothing was changed.";

        public static string NotFound(string what, string name, IEnumerable<string> available)
        {
            List<string> names = available.Distinct(StringComparer.Ordinal).ToList();
            if (names.Count == 0)
            {
                return "No " + what + " named \"" + name + "\" was found, and the model has no " + what + " at all.";
            }

            return "No " + what + " named \"" + name + "\" was found. Available: " + ListNames(names) + ". Use one of these exact names.";
        }

        public static string Ambiguous(string what, string name, IEnumerable<string> matches) =>
            "The " + what + " name \"" + name + "\" matches more than one item: " + ListNames(matches.ToList()) + ". Use the full name (\"Family: Type\").";

        public static string Unexpected(string tool, Exception ex) =>
            "Revit reported an error while running " + tool + ": " + ex.Message + " The whole command was rolled back; nothing was changed.";

        /// <summary>Liệt kê tối đa 40 tên, kèm số còn lại.</summary>
        public static string ListNames(IReadOnlyList<string> names)
        {
            const int max = 40;
            IEnumerable<string> shown = names.Take(max).Select(n => "\"" + n + "\"");
            string text = string.Join(", ", shown);
            if (names.Count > max)
            {
                text += " and " + (names.Count - max).ToString(CultureInfo.InvariantCulture) + " more";
            }

            return text;
        }

        // ----- Giai đoạn 4: an toàn -----

        public static string ManyElementsDeclined(int count) =>
            "The user declined this change in the AIchatREVIT chat confirmation card (it would change " + count.ToString(CultureInfo.InvariantCulture)
            + " elements at once, more than " + SafetyLimits.ConfirmAboveElementCount.ToString(CultureInfo.InvariantCulture)
            + "). Nothing was changed. Ask the user what they want instead; do not split the change into smaller calls to avoid the question.";

        /// <summary>Bước test tổng thể: khách bấm Không ở hộp hỏi vì cộng dồn trong lượt vượt ngưỡng.</summary>
        public static string TurnTotalDeclined(int earlier, int count) =>
            "The user declined this change in the AIchatREVIT chat confirmation card: together with the " + earlier.ToString(CultureInfo.InvariantCulture)
            + " elements already changed in this chat turn it would bring the total to " + ((long)earlier + count).ToString(CultureInfo.InvariantCulture)
            + ", more than " + SafetyLimits.ConfirmAboveTurnElementCount.ToString(CultureInfo.InvariantCulture)
            + " per turn. This call changed nothing; the earlier changes stay. Stop and ask the user what they want; do not split the change into smaller calls or wait for a new turn to avoid the question.";

        /// <summary>
        /// Revit không cho mở Transaction (đang ở chế độ sửa: sketch, sửa nhóm, sửa tại chỗ…, hoặc đang xử lý lỗi): báo rõ thay
        /// vì để lỗi của Revit lọt ra.
        /// </summary>
        public const string EditModeActive =
            "Revit cannot start a change right now: the user is probably in an edit mode (editing a sketch, a group, an in-place family "
            + "or a boundary) or Revit is still handling a previous error. Nothing was changed. Ask the user to finish or cancel that "
            + "mode (Finish / Cancel on the ribbon, or Esc), then try again.";

        /// <summary>
        /// Đợt nâng cấp N0: lệnh ghi xin mở bước hoàn tác kiểu cầu thang (<see cref="WriteScope.StairsEdit"/>) khi bản add-in chưa
        /// có phần đó (đợt N2 làm). Không lệnh nào của bản hiện tại xin kiểu này; lỗi chỉ để không bao giờ ghi lặng lẽ sai cách.
        /// </summary>
        public const string StairsScopeNotSupported =
            "This version of the add-in cannot create or edit stairs yet. Nothing was changed. Tell the user to draw the stairs by hand in Revit.";

        /// <summary>Phần tử trong tài liệu workshared đang do người khác giữ, hoặc đã đổi trên file trung tâm.</summary>
        public static string ElementsNotEditable(IReadOnlyList<string> problems, int total)
        {
            string list = string.Join("; ", problems.Take(20));
            if (total > 20)
            {
                list += "; and " + (total - 20).ToString(CultureInfo.InvariantCulture) + " more";
            }

            return "This is a workshared model and some elements cannot be edited by this user right now: " + list + ". Nothing was "
                + "changed. Ask the user to request the elements from their owner (or wait until the owner synchronizes and relinquishes "
                + "them), or to Reload Latest for elements changed in the central model, then try again; or leave those elements out.";
        }

        /// <summary>Một dòng mô tả phần tử người khác giữ (dùng cho <see cref="ElementsNotEditable"/>).</summary>
        public static string OwnedBy(long id, string? name, string? owner) =>
            "element " + id.ToString(CultureInfo.InvariantCulture) + (string.IsNullOrEmpty(name) ? string.Empty : " (\"" + name + "\")")
            + " is borrowed by " + (string.IsNullOrEmpty(owner) ? "another user" : "\"" + owner + "\"");

        /// <summary>Một dòng mô tả phần tử đã đổi trên file trung tâm, phải Reload Latest trước khi sửa.</summary>
        public static string ChangedInCentral(long id, string? name) =>
            "element " + id.ToString(CultureInfo.InvariantCulture) + (string.IsNullOrEmpty(name) ? string.Empty : " (\"" + name + "\")")
            + " was changed or deleted in the central model (Reload Latest first)";

        private static string Seconds(TimeSpan span) => Math.Round(span.TotalSeconds).ToString(CultureInfo.InvariantCulture);
    }
}
