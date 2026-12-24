using System;
using System.Collections.Generic;
using System.Globalization;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Một lệnh: tên, mô tả tiếng Anh, schema (vừa gửi Claude vừa dùng để kiểm), và cách chạy.
    /// <see cref="Prepare"/> chạy trên luồng nền (chỉ đọc tham số, không đụng Revit) và trả về việc cần làm trên luồng chính.
    /// </summary>
    public sealed class ToolSpec
    {
        public ToolSpec(string name, string description, ObjectSchema schema, bool writes, bool destructive, Func<JsonValue, Func<ToolContext, JsonValue>> prepare)
            : this(name, ToolNames.DisplayNames.TryGetValue(name, out string? title) ? title : name, description, schema, writes, destructive, prepare)
        {
        }

        private ToolSpec(string name, string title, string description, ObjectSchema schema, bool writes, bool destructive, Func<JsonValue, Func<ToolContext, JsonValue>> prepare)
        {
            Name = name;
            Title = title;
            Description = description;
            Schema = schema;
            Writes = writes;
            Destructive = destructive;
            Prepare = prepare;
        }

        public string Name { get; }

        /// <summary>Tên tiếng Việt (tiêu đề lệnh, dòng trạng thái).</summary>
        public string Title { get; }

        public string Description { get; }

        public ObjectSchema Schema { get; }

        public bool Writes { get; }

        public bool Destructive { get; }

        public Func<JsonValue, Func<ToolContext, JsonValue>> Prepare { get; }

        /// <summary>Vẽ shop B1: tham số đưa vào nhật ký khi không được ghi nguyên văn (vd lời góp ý lấy từ tài liệu); null = nguyên văn.</summary>
        public Func<JsonValue, JsonValue>? LogArguments { get; set; }

        /// <summary>
        /// Bản sao mang tên tiếng Việt khác (đợt nâng cấp N0): <see cref="ToolCatalog"/> lấy tên tiếng Việt từ nhóm lệnh, kể cả
        /// nhóm không đăng ký ở <see cref="ToolGroups"/> (nhóm thử trong test).
        /// </summary>
        public ToolSpec WithTitle(string title) =>
            string.Equals(title, Title, StringComparison.Ordinal) ? this : new ToolSpec(Name, title, Description, Schema, Writes, Destructive, Prepare) { LogArguments = LogArguments };

        public McpToolDefinition ToDefinition()
        {
            JsonValue full = Schema.ToJson();
            JsonValue compact = Schema.ToJson(true);

            // Chỉ giữ bản gọn khi nó khác bản đầy đủ (lệnh có điểm mặt bằng); chế độ nạp theo nhu cầu dùng bản này.
            return new McpToolDefinition(Name, Title, Description, full, !Writes, Destructive, full.ToJson() == compact.ToJson() ? null : compact);
        }
    }

    /// <summary>Đọc tham số đã qua kiểm schema.</summary>
    internal static class Args
    {
        public static string? Str(JsonValue obj, string key)
        {
            string? text = obj[key].AsString;
            return text == null ? null : text.Trim();
        }

        public static double Num(JsonValue obj, string key, double fallback = 0) => obj[key].AsDouble ?? fallback;

        public static double? OptNum(JsonValue obj, string key) => obj[key].AsDouble;

        public static int Int(JsonValue obj, string key, int fallback) => (int)(obj[key].AsInt64 ?? fallback);

        public static bool Bool(JsonValue obj, string key, bool fallback) => obj[key].AsBoolean ?? fallback;

        public static bool Has(JsonValue obj, string key) => obj[key].HasValue;

        /// <summary>Điểm mặt bằng tính bằng mm; nhận cả <c>{x_mm, y_mm}</c> lẫn <c>[x, y]</c> (<see cref="PointForms"/>).</summary>
        public static XY PointMm(JsonValue point) => PointForms.Read(point);

        public static string Path(string array, int index) => array + "[" + index.ToString(CultureInfo.InvariantCulture) + "]";

        /// <summary>Đúng một trong hai khoá phải có.</summary>
        public static void ExactlyOne(JsonValue obj, string first, string second)
        {
            bool a = Has(obj, first);
            bool b = Has(obj, second);
            if (a == b)
            {
                throw new ToolException("Invalid arguments: give exactly one of \"" + first + "\" or \"" + second + "\"" + (a ? ", not both" : "") + ". Nothing was changed.");
            }
        }

        /// <summary>Không được có cả hai khoá.</summary>
        public static void NotBoth(JsonValue obj, string first, string second)
        {
            if (Has(obj, first) && Has(obj, second))
            {
                throw new ToolException("Invalid arguments: give either \"" + first + "\" or \"" + second + "\", not both. Nothing was changed.");
            }
        }

        public static JsonValue PointJson(ToolContext context, XY internalPoint) => JsonValue.NewObject()
            .Add("x_mm", context.MmJson(internalPoint.X))
            .Add("y_mm", context.MmJson(internalPoint.Y));

        public static JsonValue Ids(IEnumerable<long> ids)
        {
            JsonValue array = JsonValue.NewArray();
            foreach (long id in ids)
            {
                array.Append(JsonValue.From(id));
            }

            return array;
        }
    }
}
