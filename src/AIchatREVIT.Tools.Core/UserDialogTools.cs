using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Feedback F3: hai lệnh nói chuyện với khách, không đọc hay ghi mô hình và không chạy trên luồng chính của Revit:
    /// <c>ask_user</c> (câu hỏi kèm nút lựa chọn) và <c>record_choice</c> (ghi một điều trợ lý đã tự chọn). Chữ trợ lý gửi được làm phẳng
    /// một dòng (<see cref="OneLineText"/>) và giới hạn độ dài trước khi hiện; khung hiện chỉ hiện chữ trơn.
    /// </summary>
    public sealed class UserDialogTools : IMcpToolProvider
    {
        public const string AskUserName = "ask_user";

        public const string RecordChoiceName = "record_choice";

        /// <summary>Lời trả cho trợ lý khi không có câu trả lời (tiếng Anh cho Claude đọc).</summary>
        public const string NoAnswerText =
            "No answer: the user did not choose an option (timed out, closed the window or stopped). Do not guess and do not ask again with this tool. "
            + "Stop working on this task, write the question (and the options) in your reply as plain text, and end your turn.";

        /// <summary>Lời trả cho trợ lý ở lượt "Tự động": không hỏi khách, tự quyết và làm tiếp (tiếng Anh cho Claude đọc).</summary>
        public const string AutomaticAnswerText =
            "Automatic mode: the user asked not to be asked, so the question was not shown. Decide yourself: pick the most suitable option, "
            + "record it with mcp__aichatrevit__record_choice, and continue the task.";

        private readonly QuestionBroker _questions;
        private readonly AutoTurn? _auto;
        private readonly ChoiceLog _choices;
        private readonly ObjectSchema _askSchema;
        private readonly ObjectSchema _recordSchema;
        private readonly IReadOnlyList<McpToolDefinition> _definitions;

        public UserDialogTools(QuestionBroker questions, ChoiceLog choices, AutoTurn? auto = null)
        {
            _auto = auto;
            _questions = questions ?? throw new ArgumentNullException(nameof(questions));
            _choices = choices ?? throw new ArgumentNullException(nameof(choices));
            _askSchema = new ObjectSchema()
                .Required("question", new StringSchema("The question, short, in the user's language.", 1, ToolLimits.MaxQuestionLength))
                .Required("options", new ArraySchema(
                    "The choices, each a short button label in the user's language.",
                    new StringSchema(null, 1, ToolLimits.MaxOptionLength), ToolLimits.MinQuestionOptions, ToolLimits.MaxQuestionOptions));
            _recordSchema = new ObjectSchema()
                .Required("choice", new StringSchema("One thing you decided for the user and the value you chose, in the user's language.", 1, ToolLimits.MaxChoiceLength));
            _definitions = new[]
            {
                new McpToolDefinition(
                    AskUserName,
                    "Ask the user",
                    "Ask the user a question with choice buttons and wait for the answer. Use it when you need the user to pick between a few "
                    + "options before continuing. It never changes the model and never approves anything: the add-in's confirmations are separate.",
                    _askSchema.ToJson(),
                    readOnly: true,
                    destructive: false),
                new McpToolDefinition(
                    RecordChoiceName,
                    "Record a choice you made",
                    "Record one drawing choice you made yourself because the user asked you to decide (for example \"tự chọn đi\"). Call it once per "
                    + "choice. The add-in shows the list to the user when your turn ends. It never changes the model.",
                    _recordSchema.ToJson(),
                    readOnly: true,
                    destructive: false),
            };
        }

        public IReadOnlyList<McpToolDefinition> ListTools() => _definitions;

        public async Task<McpToolResult> CallToolAsync(string name, JsonValue arguments, CancellationToken cancellation)
        {
            JsonValue args = arguments ?? JsonValue.NewObject();
            try
            {
                switch (name)
                {
                    case AskUserName:
                        return await AskAsync(args, cancellation).ConfigureAwait(false);
                    case RecordChoiceName:
                        return Record(args);
                    default:
                        return McpToolResult.Error("Unknown tool \"" + name + "\".");
                }
            }
            catch (ToolException ex)
            {
                return McpToolResult.Error(ex.Message);
            }
        }

        private async Task<McpToolResult> AskAsync(JsonValue arguments, CancellationToken cancellation)
        {
            Schema.Check(_askSchema, arguments);
            string question = Clean(arguments["question"].AsString);
            List<string> options = arguments["options"].Items.Select(o => Clean(o.AsString)).ToList();
            if (question.Length == 0 || options.Any(o => o.Length == 0))
            {
                return McpToolResult.Error("The question and every option must contain visible text.");
            }

            if (_auto?.IsOn == true)
            {
                return McpToolResult.Success(AutomaticAnswerText);
            }

            int choice = await _questions.AskAsync(question, options, cancellation).ConfigureAwait(false);
            return choice < 0
                ? McpToolResult.Success(NoAnswerText)
                : McpToolResult.Success(JsonValue.NewObject().Add("answer", options[choice]).Add("option_number", choice + 1).ToJson());
        }

        private McpToolResult Record(JsonValue arguments)
        {
            Schema.Check(_recordSchema, arguments);
            string choice = Clean(arguments["choice"].AsString);
            if (choice.Length == 0)
            {
                return McpToolResult.Error("The choice must contain visible text.");
            }

            switch (_choices.Record(choice))
            {
                case ChoiceRecordResult.Recorded:
                    return McpToolResult.Success("Recorded.");
                case ChoiceRecordResult.Full:
                    return McpToolResult.Success("Not recorded: the list is full. Summarise the remaining choices in your reply.");
                default:
                    return McpToolResult.Error("Not recorded: no chat turn is running.");
            }
        }

        private static string Clean(string? text) => OneLineText.Flatten(text).Trim();
    }
}
