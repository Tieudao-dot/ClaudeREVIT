using System.Collections.Generic;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Một object mà khoá bên trong do lệnh khác kiểm (đợt LV1, gộp bước): <c>args</c> của một bước <c>run_steps</c> chính là tham số của lệnh
    /// bước đó, nên lược đồ của lệnh đó kiểm sau khi các tham chiếu <c>$…</c> đã thay bằng giá trị thật (lúc bước chạy, hoặc ngay từ đầu nếu bước
    /// không có tham chiếu). Ở đây chỉ đòi là object.
    /// </summary>
    public sealed class FreeObjectSchema : SchemaNode
    {
        public FreeObjectSchema(string? description)
            : base(description)
        {
        }

        public override void Validate(JsonValue value, string path, List<string> errors)
        {
            if (value.Kind != JsonKind.Object)
            {
                errors.Add(path + ": expected an object (the arguments of that command), got " + Describe(value) + ".");
            }
        }

        protected override void WriteType(JsonValue json) => json.Add("type", "object");

        /// <summary>Nói rõ khoá bên trong tự do ở lược đồ này (lệnh con kiểm).</summary>
        protected override void WriteKeywords(JsonValue json) => json.Add("additionalProperties", JsonValue.True);
    }
}
