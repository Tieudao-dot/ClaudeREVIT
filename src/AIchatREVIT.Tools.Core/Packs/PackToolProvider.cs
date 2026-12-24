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
    /// Lớp thêm lệnh của gói đang bật vào <c>tools/list</c> và khai thêm bước của gói trong <c>run_steps</c>. Danh sách được hỏi lại mỗi lần, mà
    /// mỗi tin nhắn chạy một tiến trình Claude Code mới, nên mỗi lượt lấy lại. Đặt TRONG lớp thư mục dự án (<c>McpToolChain.Compose</c>) để luật
    /// "đọc quy tắc dự án trước khi ghi" áp cả cho lệnh của gói. Lệnh của gói chưa bật không liệt kê, gọi thì <see cref="ToolService"/> từ chối
    /// kèm cách mở. Chưa gói nào có lệnh thì lớp này trả đúng danh sách bên trong.
    /// </summary>
    public sealed class PackToolProvider : IMcpToolProvider, IMcpUnlistedToolExplainer
    {
        private readonly IMcpToolProvider _inner;
        private readonly ToolService _tools;

        public PackToolProvider(IMcpToolProvider inner, ToolService tools)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            _tools = tools ?? throw new ArgumentNullException(nameof(tools));
            HiddenTools = tools.PackDefinitions();

            // Trùng tên với lệnh đọc Skill vẽ hay lệnh hỏi đáp thì lệnh của gói sẽ che mất lệnh kia.
            string? clash = inner.ListTools().Select(t => t.Name).FirstOrDefault(tools.Packs.IsPackTool);
            if (clash != null)
            {
                throw new InvalidOperationException("Lệnh " + clash + " của gói trùng tên với một lệnh khác của add-in.");
            }
        }

        public IReadOnlyList<McpToolDefinition> HiddenTools { get; }

        public IReadOnlyList<McpToolDefinition> ListTools()
        {
            IReadOnlyList<McpToolDefinition> core = _inner.ListTools();
            IReadOnlyList<ToolPack> active = _tools.ActivePacks();
            if (active.Count == 0)
            {
                return core;
            }

            McpToolDefinition? runSteps = _tools.RunStepsDefinition(active);
            var shown = core.Select(t => runSteps != null && string.Equals(t.Name, RunStepsTools.RunSteps, StringComparison.Ordinal) ? runSteps : t).ToList();
            var names = new HashSet<string>(active.SelectMany(p => p.ToolNames), StringComparer.Ordinal);
            shown.AddRange(HiddenTools.Where(t => names.Contains(t.Name)).Select(Compact));
            return shown;
        }

        /// <summary>
        /// Lệnh của gói luôn khai dạng gọn (điểm <c>[x, y]</c>), không cần ToolSearch; bộ kiểm tham số nhận cả hai dạng. Tiết kiệm chữ mỗi lượt.
        /// </summary>
        private static McpToolDefinition Compact(McpToolDefinition tool) =>
            tool.CompactInputSchema == null
                ? tool
                : new McpToolDefinition(tool.Name, tool.Title, tool.Description, tool.CompactInputSchema, tool.ReadOnly, tool.Destructive, tool.CompactInputSchema);

        public Task<McpToolResult> CallToolAsync(string name, JsonValue arguments, CancellationToken cancellation) =>
            _tools.Packs.IsPackTool(name)
                ? _tools.CallToolAsync(name, arguments, cancellation)
                : _inner.CallToolAsync(name, arguments, cancellation);

        public string? ExplainUnlisted(string name) => _tools.InactivePackReason(name);
    }
}
