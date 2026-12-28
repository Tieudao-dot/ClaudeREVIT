using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Ghi nhật ký lệnh (giai đoạn 4) cho lệnh của nơi khác <see cref="ToolService"/>: hai lệnh đọc Skill vẽ <c>list_skills</c>,
    /// <c>read_skill</c> (giai đoạn 5, chạy thẳng trên luồng nền của MCP server, không qua cổng an toàn vì không đụng mô hình).
    /// Mỗi lần gọi một dòng như lệnh Revit: tên lệnh, tham số Claude gửi (với <c>read_skill</c> chỉ là tên skill), kết quả, câu
    /// lỗi, thời gian. <b>Không</b> ghi câu trả lời, nên nội dung skill không vào nhật ký. Bước gộp giai đoạn 4, 5, 6 thêm.
    /// </summary>
    public sealed class CommandLoggedTools : IMcpToolProvider
    {
        private readonly IMcpToolProvider _inner;
        private readonly ICommandLog? _log;

        public CommandLoggedTools(IMcpToolProvider inner, ICommandLog? log)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            _log = log;
        }

        public IReadOnlyList<McpToolDefinition> ListTools() => _inner.ListTools();

        public async Task<McpToolResult> CallToolAsync(string name, JsonValue arguments, CancellationToken cancellation)
        {
            Stopwatch clock = Stopwatch.StartNew();
            string argumentsJson = (arguments ?? JsonValue.NewObject()).ToJson();
            McpToolResult result;
            try
            {
                result = await _inner.CallToolAsync(name, arguments ?? JsonValue.NewObject(), cancellation).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Diagnose(name, ex);
                Record(name, argumentsJson, CommandOutcome.Error, ex.GetType().Name, clock.Elapsed);
                throw;
            }

            CommandOutcome outcome = !result.IsError
                ? CommandOutcome.Success
                : cancellation.IsCancellationRequested ? CommandOutcome.Cancelled : CommandOutcome.Error;
            Record(name, argumentsJson, outcome, result.IsError ? result.Text : null, clock.Elapsed);
            return result;
        }

        private void Diagnose(string name, Exception error)
        {
            try
            {
                (_log as IErrorLog)?.Capture(name, error)?.Invoke();
            }
            catch (Exception)
            {
                // Chẩn đoán không bao giờ làm hỏng lệnh.
            }
        }

        private void Record(string name, string argumentsJson, CommandOutcome outcome, string? message, TimeSpan duration)
        {
            if (_log == null)
            {
                return;
            }

            try
            {
                _log.Record(new CommandLogEntry(DateTimeOffset.Now, name ?? string.Empty, argumentsJson, outcome, null, message, duration));
            }
            catch (Exception)
            {
                // Nhật ký không bao giờ làm hỏng lệnh.
            }
        }
    }
}
