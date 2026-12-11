using System.Globalization;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Câu lỗi tiếng Anh của <c>run_steps</c> gửi Claude (đợt LV1, gộp bước): luôn nêu bước SỐ MẤY và nói rõ cả nhóm đã hoàn tác, mô hình không đổi,
    /// để Claude sửa đúng bước đó rồi gọi lại.
    /// </summary>
    internal static class RunStepsErrors
    {
        public const string NothingChanged = " The whole run_steps call was rolled back; nothing was changed.";

        public const string StepNotAllowedKind =
            "run_steps refused this step: it asked for something a step of its kind may not do (delete, export, or open its own group). Nothing was changed.";

        public static string StepOverPlan(int created, int remaining) =>
            "A step would create " + created.ToString(CultureInfo.InvariantCulture) + " new elements but only " + remaining.ToString(CultureInfo.InvariantCulture)
            + " are left in the plan the user approved. The whole run_steps call was rolled back; nothing was changed.";

        /// <summary>Gắn "step N (lệnh): " vào câu lỗi của một bước.</summary>
        public static string AtStep(int index, string tool, string message) =>
            "Step " + index.ToString(CultureInfo.InvariantCulture) + " (" + tool + "): " + message;

        public static string AtStepRolledBack(int index, string tool, string message) =>
            AtStep(index, tool, message) + (message.Contains("nothing was changed") || message.Contains("Nothing was changed") ? string.Empty : NothingChanged);

        public static string Planning(string message) =>
            message + " (This happened in the preview pass that counts what the steps would create; that pass is always undone.)";

        public const string EditCreatedElements =
            "A step that edits existing elements created new elements, which are not in the plan the user approved. The whole run_steps call was rolled back; nothing was changed. "
            + "Use a separate create step for new elements.";

        public const string PreviewChanged =
            "The preview setting changed while run_steps was starting. Nothing was changed; call run_steps again.";
    }
}
