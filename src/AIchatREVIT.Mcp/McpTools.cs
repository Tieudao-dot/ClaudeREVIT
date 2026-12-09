using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Json;

namespace AIchatREVIT.Mcp
{
    /// <summary>
    /// Nơi cung cấp lệnh cho MCP server. Server chỉ lo giao thức; danh mục lệnh và cách chạy nằm ở AIchatREVIT.Tools.Core.
    /// Server gọi từ luồng nền: bên cung cấp tự chuyển việc gọi Revit sang luồng chính.
    /// </summary>
    public interface IMcpToolProvider
    {
        /// <summary>Danh sách lệnh, thứ tự cố định.</summary>
        IReadOnlyList<McpToolDefinition> ListTools();

        /// <summary>
        /// Chạy một lệnh. <paramref name="arguments"/> luôn là object (rỗng nếu Claude không gửi). Lỗi của lệnh (tham số sai,
        /// Revit từ chối…) trả bằng <see cref="McpToolResult.Error"/>, không ném. <paramref name="cancellation"/> báo khi
        /// Claude Code thôi chờ (đóng kết nối, gửi huỷ): lệnh chưa bắt đầu thì không được chạy nữa.
        /// </summary>
        Task<McpToolResult> CallToolAsync(string name, JsonValue arguments, CancellationToken cancellation);
    }

    /// <summary>Mô tả một lệnh trong <c>tools/list</c>.</summary>
    public sealed class McpToolDefinition
    {
        public McpToolDefinition(string name, string title, string description, JsonValue inputSchema, bool readOnly, bool destructive)
        {
            if (string.IsNullOrEmpty(name))
            {
                throw new ArgumentException("Cần tên lệnh.", nameof(name));
            }

            Name = name;
            Title = title ?? name;
            Description = description ?? string.Empty;
            InputSchema = inputSchema ?? throw new ArgumentNullException(nameof(inputSchema));
            ReadOnly = readOnly;
            Destructive = destructive;
        }

        public string Name { get; }

        public string Title { get; }

        /// <summary>Mô tả ngắn bằng tiếng Anh cho Claude đọc.</summary>
        public string Description { get; }

        /// <summary>JSON Schema đầu vào (object).</summary>
        public JsonValue InputSchema { get; }

        /// <summary>Chỉ đọc mô hình (gợi ý <c>readOnlyHint</c>).</summary>
        public bool ReadOnly { get; }

        /// <summary>Có thể xoá / phá (gợi ý <c>destructiveHint</c>).</summary>
        public bool Destructive { get; }

        /// <summary>Mục trong kết quả <c>tools/list</c>.</summary>
        public JsonValue ToJson()
        {
            JsonValue annotations = JsonValue.NewObject()
                .Add("title", Title)
                .Add("readOnlyHint", ReadOnly)
                .Add("destructiveHint", Destructive)
                .Add("idempotentHint", ReadOnly)
                .Add("openWorldHint", false);

            return JsonValue.NewObject()
                .Add("name", Name)
                .Add("title", Title)
                .Add("description", Description)
                .Add("inputSchema", InputSchema)
                .Add("annotations", annotations);
        }
    }

    /// <summary>Kết quả một lệnh: một khối chữ (thường là JSON) và cờ lỗi.</summary>
    public sealed class McpToolResult
    {
        private McpToolResult(string text, bool isError)
        {
            Text = text ?? string.Empty;
            IsError = isError;
        }

        public string Text { get; }

        public bool IsError { get; }

        public static McpToolResult Success(string text) => new McpToolResult(text, false);

        public static McpToolResult Error(string text) => new McpToolResult(text, true);

        public JsonValue ToJson()
        {
            JsonValue content = JsonValue.NewArray().Append(JsonValue.NewObject().Add("type", "text").Add("text", Text));
            return JsonValue.NewObject().Add("content", content).Add("isError", IsError);
        }
    }
}
