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
    /// <summary>Danh mục 13 lệnh theo thứ tự của kế hoạch. Không có lệnh chạy mã tuỳ ý.</summary>
    public static class ToolCatalog
    {
        public static IReadOnlyList<ToolSpec> CreateAll() => new[]
        {
            ReadTools.GetModelInfo(),
            ReadTools.ListLevels(),
            ReadTools.ListTypes(),
            ReadTools.GetSelection(),
            DrawTools.CreateLevel(),
            DrawTools.CreateGrids(),
            DrawTools.CreateWalls(),
            DrawTools.CreateFloor(),
            PlaceTools.PlaceColumns(),
            PlaceTools.PlaceDoorWindow(),
            PlaceTools.PlaceFamilyInstance(),
            EditTools.SetParameter(),
            EditTools.DeleteElements(),
        };
    }

    /// <summary>
    /// Nối MCP server với Revit: kiểm tham số trên luồng nền, rồi chuyển việc sang luồng chính qua
    /// <see cref="MainThreadDispatcher{TContext}"/>. Mọi lỗi trả về Claude bằng kết quả <c>isError</c>, không ném.
    /// </summary>
    public sealed class ToolService : IMcpToolProvider
    {
        private readonly MainThreadDispatcher<IRevitBackend> _dispatcher;
        private readonly ISafetyGate _gate;
        private readonly IReadOnlyList<ToolSpec> _tools;
        private readonly IReadOnlyList<McpToolDefinition> _definitions;

        public ToolService(MainThreadDispatcher<IRevitBackend> dispatcher, ISafetyGate gate, IReadOnlyList<ToolSpec>? tools = null)
        {
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            _gate = gate ?? throw new ArgumentNullException(nameof(gate));
            _tools = tools ?? ToolCatalog.CreateAll();
            _definitions = _tools.Select(t => t.ToDefinition()).ToList();
        }

        public IReadOnlyList<ToolSpec> Tools => _tools;

        public IReadOnlyList<McpToolDefinition> ListTools() => _definitions;

        public async Task<McpToolResult> CallToolAsync(string name, JsonValue arguments, CancellationToken cancellation)
        {
            ToolSpec? spec = _tools.FirstOrDefault(t => t.Name == name);
            if (spec == null)
            {
                return McpToolResult.Error("Unknown tool \"" + name + "\". Available tools: " + string.Join(", ", _tools.Select(t => t.Name)) + ".");
            }

            try
            {
                Schema.Check(spec.Schema, arguments ?? JsonValue.NewObject());
                Func<ToolContext, JsonValue> work = spec.Prepare(arguments ?? JsonValue.NewObject());
                JsonValue result = await _dispatcher.InvokeAsync(backend =>
                {
                    string? problem = backend.DocumentProblem(spec.Writes);
                    if (problem != null)
                    {
                        throw new ToolException(problem);
                    }

                    return work(new ToolContext(backend, _gate));
                }, cancellation).ConfigureAwait(false);

                return McpToolResult.Success(Limit(spec, result.ToJson()));
            }
            catch (ToolException ex)
            {
                return McpToolResult.Error(ex.Message);
            }
            catch (OperationCanceledException)
            {
                return McpToolResult.Error(ToolErrors.Cancelled);
            }
            catch (Exception ex)
            {
                return McpToolResult.Error(ToolErrors.Unexpected(spec.Name, ex));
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
}
