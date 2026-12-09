using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Danh mục lệnh, dựng từ các nhóm đã đăng ký ở <see cref="ToolGroups"/> (đợt nâng cấp N0): 16 lệnh có từ trước (13 lệnh
    /// theo thứ tự của kế hoạch, thêm <c>list_elements</c>, <c>move_elements</c>, <c>copy_elements</c> của bước test tổng thể),
    /// rồi lệnh của các đợt nâng cấp. Không có lệnh chạy mã tuỳ ý.
    /// </summary>
    public static class ToolCatalog
    {
        public static IReadOnlyList<ToolSpec> CreateAll() => Create(ToolGroups.All);

        /// <summary>
        /// Dựng danh mục từ các nhóm cho trước, theo thứ tự nhóm rồi thứ tự lệnh trong nhóm. Tên tiếng Việt lấy từ nhóm. Lỗi
        /// đăng ký (tên lệnh trùng, lệnh dựng ra mang tên khác tên khai trong nhóm) ném <see cref="InvalidOperationException"/>:
        /// lỗi của người viết lệnh, test bắt ngay, không để tới tay khách.
        /// </summary>
        public static IReadOnlyList<ToolSpec> Create(IEnumerable<IToolGroup> groups)
        {
            if (groups == null)
            {
                throw new ArgumentNullException(nameof(groups));
            }

            var tools = new List<ToolSpec>();
            var seen = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (IToolGroup group in groups)
            {
                foreach (ToolEntry entry in group.Tools)
                {
                    if (seen.TryGetValue(entry.Name, out string? owner))
                    {
                        throw new InvalidOperationException("Lệnh " + entry.Name + " của nhóm " + group.Name + " trùng tên với lệnh của nhóm " + owner + ".");
                    }

                    seen[entry.Name] = group.Name;
                    ToolSpec spec = entry.Create() ?? throw new InvalidOperationException("Nhóm " + group.Name + ": lệnh " + entry.Name + " không dựng được.");
                    if (!string.Equals(spec.Name, entry.Name, StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException("Nhóm " + group.Name + " khai lệnh " + entry.Name + " nhưng dựng ra lệnh " + spec.Name + ".");
                    }

                    tools.Add(spec.WithTitle(entry.DisplayName));
                }
            }

            return tools;
        }
    }

    /// <summary>
    /// Nối MCP server với Revit: kiểm tham số trên luồng nền, rồi chuyển việc sang luồng chính qua
    /// <see cref="MainThreadDispatcher{TContext}"/>. Mọi lỗi trả về Claude bằng kết quả <c>isError</c>, không ném.
    /// </summary>
    public sealed class ToolService : IMcpToolProvider
    {
        private readonly MainThreadDispatcher<IRevitBackend> _dispatcher;
        private readonly ISafetyGate _gate;
        private readonly ICommandLog? _log;
        private readonly IReadOnlyList<ToolSpec> _tools;
        private readonly IReadOnlyList<McpToolDefinition> _definitions;

        /// <param name="log">Nhật ký lệnh (giai đoạn 4): mỗi lệnh một dòng, kể cả lệnh lỗi, bị từ chối, quá hạn.</param>
        public ToolService(MainThreadDispatcher<IRevitBackend> dispatcher, ISafetyGate gate, IReadOnlyList<ToolSpec>? tools = null, ICommandLog? log = null)
        {
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            _gate = gate ?? throw new ArgumentNullException(nameof(gate));
            _log = log;
            _tools = tools ?? ToolCatalog.CreateAll();
            _definitions = _tools.Select(t => t.ToDefinition()).ToList();
        }

        public IReadOnlyList<ToolSpec> Tools => _tools;

        public IReadOnlyList<McpToolDefinition> ListTools() => _definitions;

        public async Task<McpToolResult> CallToolAsync(string name, JsonValue arguments, CancellationToken cancellation)
        {
            JsonValue args = arguments ?? JsonValue.NewObject();
            var call = new CallRecord(name, args, _log);
            ToolSpec? spec = _tools.FirstOrDefault(t => t.Name == name);
            if (spec == null)
            {
                string unknown = "Unknown tool \"" + name + "\". Available tools: " + string.Join(", ", _tools.Select(t => t.Name)) + ".";
                call.Complete(CommandOutcome.Error, unknown);
                return McpToolResult.Error(unknown);
            }

            try
            {
                Schema.Check(spec.Schema, args);
                Func<ToolContext, JsonValue> work = spec.Prepare(args);
                JsonValue result = await _dispatcher.InvokeAsync(backend =>
                {
                    try
                    {
                        string? problem = backend.DocumentProblem(spec.Writes);
                        if (problem != null)
                        {
                            // Lệnh ghi bị chặn vì tài liệu (không có, family editor, chỉ đọc, đang có Transaction khác): từ chối ghi.
                            throw spec.Writes ? new SafetyRefusalException(problem, declinedByUser: false) : new ToolException(problem);
                        }

                        var context = new ToolContext(backend, _gate, spec);
                        call.Context = context;
                        JsonValue value = work(context);
                        call.FinishedInRevit(null);
                        return value;
                    }
                    catch (Exception ex)
                    {
                        call.FinishedInRevit(ex);
                        throw;
                    }
                }, cancellation).ConfigureAwait(false);

                McpToolResult success = McpToolResult.Success(Limit(spec, result.ToJson()));
                call.Complete(CommandOutcome.Success, null);
                return success;
            }
            catch (SafetyRefusalException ex)
            {
                call.Complete(ex.DeclinedByUser ? CommandOutcome.DeclinedByUser : CommandOutcome.Refused, ex.Message);
                return McpToolResult.Error(ex.Message);
            }
            catch (RevitBusyException ex)
            {
                call.Complete(CommandOutcome.Busy, ex.Message);
                return McpToolResult.Error(ex.Message);
            }
            catch (OutcomeUnknownException ex)
            {
                call.Complete(CommandOutcome.Unknown, ex.Message);
                return McpToolResult.Error(ex.Message);
            }
            catch (ToolException ex)
            {
                call.Complete(CommandOutcome.Error, ex.Message);
                return McpToolResult.Error(ex.Message);
            }
            catch (OperationCanceledException)
            {
                call.Complete(CommandOutcome.Cancelled, ToolErrors.Cancelled);
                return McpToolResult.Error(ToolErrors.Cancelled);
            }
            catch (Exception ex)
            {
                string message = ToolErrors.Unexpected(spec.Name, ex);
                call.Complete(CommandOutcome.Error, message);
                return McpToolResult.Error(message);
            }
        }

        private static string Limit(ToolSpec spec, string text)
        {
            if (text.Length <= ToolLimits.MaxResultChars)
            {
                return text;
            }

            if (!spec.Writes)
            {
                throw new ToolException("The result is too large (" + text.Length.ToString(CultureInfo.InvariantCulture) + " characters). Call "
                    + spec.Name + " again with a smaller limit or a filter.");
            }

            return text.Substring(0, ToolLimits.MaxResultChars) + "… [result cut at " + ToolLimits.MaxResultChars.ToString(CultureInfo.InvariantCulture)
                + " characters; the command itself completed successfully]";
        }
    }

    /// <summary>
    /// Ghi nhật ký cho một lần gọi lệnh (giai đoạn 4). Thường chỉ một dòng, lúc Claude nhận câu trả lời. Riêng khi bên chờ
    /// thôi chờ mà Revit vẫn đang chạy lệnh ("chưa rõ kết quả"), lúc lệnh thật sự xong trong Revit ghi thêm một dòng
    /// "chạy xong muộn" để người đọc nhật ký biết mô hình có đổi hay không. Ghi nhật ký lỗi không bao giờ làm hỏng lệnh.
    /// </summary>
    internal sealed class CallRecord
    {
        private readonly object _gate = new object();
        private readonly string _tool;
        private readonly JsonValue _arguments;
        private readonly ICommandLog? _log;
        private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
        private ToolContext? _context;
        private bool _finishedInRevit;
        private Exception? _revitError;
        private bool _waiterGaveUp;
        private bool _lateLogged;

        public CallRecord(string tool, JsonValue arguments, ICommandLog? log)
        {
            _tool = tool ?? string.Empty;
            _arguments = arguments;
            _log = log;
        }

        /// <summary>Ngữ cảnh lệnh (gán trên luồng chính), để lấy số phần tử của lệnh ghi.</summary>
        public ToolContext? Context
        {
            get => Volatile.Read(ref _context);
            set => Volatile.Write(ref _context, value);
        }

        /// <summary>Lệnh kết thúc trong Revit (luồng chính), thành công (<paramref name="error"/> null) hay lỗi.</summary>
        public void FinishedInRevit(Exception? error)
        {
            bool logLate;
            lock (_gate)
            {
                _finishedInRevit = true;
                _revitError = error;
                logLate = _waiterGaveUp && !_lateLogged;
                _lateLogged |= logLate;
            }

            if (logLate)
            {
                WriteLate();
            }
        }

        /// <summary>Claude nhận câu trả lời.</summary>
        public void Complete(CommandOutcome outcome, string? message)
        {
            bool logLate = false;
            lock (_gate)
            {
                if (outcome == CommandOutcome.Unknown)
                {
                    _waiterGaveUp = true;
                    logLate = _finishedInRevit && !_lateLogged;
                    _lateLogged |= logLate;
                }
            }

            Write(outcome, message);
            if (logLate)
            {
                WriteLate();
            }
        }

        private void WriteLate()
        {
            Exception? error;
            lock (_gate)
            {
                error = _revitError;
            }

            Write(error == null ? CommandOutcome.FinishedLateSuccess : CommandOutcome.FinishedLateError, error?.Message);
        }

        private void Write(CommandOutcome outcome, string? message)
        {
            if (_log == null)
            {
                return;
            }

            try
            {
                int? count = Context?.LastIntent?.ElementCount;
                _log.Record(new CommandLogEntry(DateTimeOffset.Now, _tool, _arguments.ToJson(), outcome, count, message, _clock.Elapsed));
            }
            catch (Exception)
            {
                // Nhật ký không bao giờ làm hỏng lệnh.
            }
        }
    }
}
