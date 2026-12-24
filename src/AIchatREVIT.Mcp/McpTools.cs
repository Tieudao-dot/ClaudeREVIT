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

    /// <summary>
    /// Nơi cung cấp lệnh cài thêm giao diện này nếu có lệnh tạm không liệt kê (gói lệnh chưa bật): trả câu tiếng Anh giải thích cho trợ lý
    /// thay cho "Unknown tool", hoặc null nếu tên không phải lệnh như vậy.
    /// </summary>
    public interface IMcpUnlistedToolExplainer
    {
        string? ExplainUnlisted(string name);

        /// <summary>Mọi lệnh có thể tạm không liệt kê, để lớp bọc ngoài vẫn biết chúng (vd lệnh nào ghi mô hình).</summary>
        IReadOnlyList<McpToolDefinition> HiddenTools { get; }
    }

    /// <summary>Mô tả một lệnh trong <c>tools/list</c>.</summary>
    public sealed class McpToolDefinition
    {
        public McpToolDefinition(string name, string title, string description, JsonValue inputSchema, bool readOnly, bool destructive, JsonValue? compactInputSchema = null)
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
            CompactInputSchema = compactInputSchema;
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

        /// <summary>
        /// Schema gọn (điểm mặt bằng viết <c>[x, y]</c>) dùng trong chế độ nạp lệnh theo nhu cầu; null nếu không khác
        /// <see cref="InputSchema"/>. Bộ kiểm tham số nhận cả hai dạng.
        /// </summary>
        public JsonValue? CompactInputSchema { get; }

        /// <summary>Mục trong kết quả <c>tools/list</c> (chế độ nạp hết, như từ trước đến nay).</summary>
        public JsonValue ToJson() => ToJson(false, false);

        /// <summary>
        /// Mục trong <c>tools/list</c>. <paramref name="onDemand"/>: chế độ nạp theo nhu cầu (dùng schema gọn);
        /// <paramref name="alwaysLoad"/>: đánh dấu <c>_meta["anthropic/alwaysLoad"] = true</c> để Claude Code nạp sẵn lệnh này.
        /// Hai cờ cùng false thì kết quả giống từng ký tự <see cref="ToJson()"/> cũ.
        /// </summary>
        public JsonValue ToJson(bool onDemand, bool alwaysLoad)
        {
            JsonValue annotations = JsonValue.NewObject()
                .Add("title", Title)
                .Add("readOnlyHint", ReadOnly)
                .Add("destructiveHint", Destructive)
                .Add("idempotentHint", ReadOnly)
                .Add("openWorldHint", false);

            JsonValue result = JsonValue.NewObject()
                .Add("name", Name)
                .Add("title", Title)
                .Add("description", Description)
                .Add("inputSchema", onDemand && CompactInputSchema != null ? CompactInputSchema : InputSchema)
                .Add("annotations", annotations);
            if (alwaysLoad)
            {
                result.Add("_meta", JsonValue.NewObject().Add(AlwaysLoadMetaKey, true));
            }

            return result;
        }

        /// <summary>Khoá trong <c>_meta</c> của lệnh (tài liệu MCP của Claude Code, đọc 11/12/2026, cần Claude Code 2.1.285 trở lên).</summary>
        public const string AlwaysLoadMetaKey = "anthropic/alwaysLoad";
    }

    /// <summary>
    /// Kết quả một lệnh: một khối chữ (thường là JSON) và cờ lỗi; đợt nâng cấp N6: có thể kèm một ảnh (khối
    /// <c>{"type":"image","data":&lt;base64&gt;,"mimeType":…}</c> sau khối chữ, theo mục "Images in tool results" của tài liệu MCP
    /// của Claude Code). Kết quả lỗi không bao giờ có ảnh.
    /// </summary>
    public sealed class McpToolResult
    {
        private McpToolResult(string text, bool isError, IReadOnlyList<McpToolImage>? images)
        {
            Text = text ?? string.Empty;
            IsError = isError;
            Images = images ?? new McpToolImage[0];
        }

        public string Text { get; }

        public bool IsError { get; }

        /// <summary>Ảnh đầu tiên đi kèm (chỉ với kết quả thành công), hoặc null.</summary>
        public McpToolImage? Image => Images.Count > 0 ? Images[0] : null;

        /// <summary>Mọi ảnh đi kèm, theo thứ tự (đợt LV1: <c>get_view_image</c> với nhiều góc trả nhiều ảnh); rỗng nếu không có.</summary>
        public IReadOnlyList<McpToolImage> Images { get; }

        public static McpToolResult Success(string text) => new McpToolResult(text, false, null);

        /// <summary>Kết quả thành công có một dòng chữ và một ảnh.</summary>
        public static McpToolResult Success(string text, McpToolImage image) =>
            new McpToolResult(text, false, new[] { image ?? throw new ArgumentNullException(nameof(image)) });

        /// <summary>Kết quả thành công có một dòng chữ và nhiều ảnh (mỗi ảnh một khối ảnh sau khối chữ).</summary>
        public static McpToolResult Success(string text, IReadOnlyList<McpToolImage> images) =>
            new McpToolResult(text, false, images ?? throw new ArgumentNullException(nameof(images)));

        public static McpToolResult Error(string text) => new McpToolResult(text, true, null);

        public JsonValue ToJson()
        {
            JsonValue content = JsonValue.NewArray().Append(JsonValue.NewObject().Add("type", "text").Add("text", Text));
            foreach (McpToolImage image in Images)
            {
                content.Append(JsonValue.NewObject().Add("type", "image").Add("data", image.Base64()).Add("mimeType", image.MimeType));
            }

            return JsonValue.NewObject().Add("content", content).Add("isError", IsError);
        }
    }

    /// <summary>Một ảnh trong kết quả lệnh (đợt nâng cấp N6). Giữ byte gốc; chỉ đổi sang base64 lúc gửi.</summary>
    public sealed class McpToolImage
    {
        public McpToolImage(byte[] data, string mimeType)
        {
            if (data == null || data.Length == 0)
            {
                throw new ArgumentException("Ảnh rỗng.", nameof(data));
            }

            if (string.IsNullOrEmpty(mimeType))
            {
                throw new ArgumentException("Cần kiểu ảnh.", nameof(mimeType));
            }

            _data = (byte[])data.Clone();
            MimeType = mimeType;
        }

        private readonly byte[] _data;

        public string MimeType { get; }

        public int Length => _data.Length;

        public byte[] GetBytes() => (byte[])_data.Clone();

        public string Base64() => Convert.ToBase64String(_data);
    }
}
