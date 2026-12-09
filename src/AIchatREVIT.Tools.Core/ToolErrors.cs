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
    }

    /// <summary>Revit không nhận lệnh trong thời gian chờ (đang mở hộp thoại, đang trong lệnh khác); lệnh đã bị huỷ hẳn.</summary>
    public sealed class RevitBusyException : ToolException
    {
        public RevitBusyException(string message)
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

        public const string DeleteDeclined = "The user declined the deletion in the Revit confirmation dialog. Nothing was deleted.";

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

        private static string Seconds(TimeSpan span) => Math.Round(span.TotalSeconds).ToString(CultureInfo.InvariantCulture);
    }
}
