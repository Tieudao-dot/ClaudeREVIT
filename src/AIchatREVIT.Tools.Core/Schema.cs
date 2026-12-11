using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Một nút JSON Schema dùng cho cả hai việc: ghi ra JSON Schema (gửi Claude trong <c>tools/list</c>) và kiểm tham số
    /// nhận được. Một nguồn duy nhất, nên schema Claude đọc và bộ kiểm luôn khớp nhau.
    /// Chỉ dùng các từ khoá JSON Schema 2020-12 cơ bản: type, description, properties, required, additionalProperties,
    /// items, minItems, maxItems, minimum, maximum, minLength, maxLength, enum, default.
    /// </summary>
    public abstract class SchemaNode
    {
        protected SchemaNode(string? description)
        {
            Description = description;
        }

        public string? Description { get; }

        public JsonValue ToJson() => ToJson(false);

        /// <summary>
        /// Ghi ra JSON Schema. <paramref name="compactPoints"/> = true (bước 0 của đợt nâng cấp lệnh vẽ, chế độ nạp lệnh theo nhu
        /// cầu): điểm mặt bằng (<see cref="ObjectSchema.IsPoint"/>) quảng cáo dạng mảng <c>[x, y]</c> thay cho
        /// <c>{x_mm, y_mm}</c>, ngắn hơn khoảng một nửa. Bộ kiểm vẫn nhận cả hai dạng.
        /// </summary>
        public JsonValue ToJson(bool compactPoints)
        {
            JsonValue json = JsonValue.NewObject();
            if (compactPoints && IsCompactPoint)
            {
                WriteCompactPoint(json);
                return json;
            }

            WriteType(json);
            if (!string.IsNullOrEmpty(Description))
            {
                json.Add("description", Description);
            }

            if (compactPoints)
            {
                WriteCompactKeywords(json);
            }
            else
            {
                WriteKeywords(json);
            }

            return json;
        }

        /// <summary>Điểm mặt bằng quảng cáo gọn được (chỉ <see cref="ObjectSchema"/> đánh dấu <see cref="ObjectSchema.IsPoint"/>).</summary>
        internal virtual bool IsCompactPoint => false;

        private void WriteCompactPoint(JsonValue json)
        {
            string description = string.IsNullOrEmpty(Description) ? "Point" : Description!.TrimEnd();
            json.Add("type", "array")
                .Add("description", description + (description.EndsWith(".", StringComparison.Ordinal) ? " " : ". ") + "[x, y] in mm.")
                .Add("items", JsonValue.NewObject().Add("type", "number"))
                .Add("minItems", 2)
                .Add("maxItems", 2);
        }

        /// <summary>
        /// Đổi các điểm viết dạng mảng <c>[x, y]</c> thành <c>{x_mm, y_mm}</c> (dạng các lệnh đọc), theo đúng chỗ schema khai là điểm.
        /// Giá trị nào không phải điểm hợp lệ thì giữ nguyên để <see cref="Validate"/> báo lỗi. Trả chính <paramref name="value"/>
        /// nếu không có gì để đổi.
        /// </summary>
        public virtual JsonValue Normalize(JsonValue value) => value;

        /// <summary>Kiểm một giá trị; ghi lỗi (đường dẫn + lý do, tiếng Anh) vào <paramref name="errors"/>.</summary>
        public abstract void Validate(JsonValue value, string path, List<string> errors);

        protected abstract void WriteType(JsonValue json);

        protected virtual void WriteKeywords(JsonValue json)
        {
        }

        protected virtual void WriteCompactKeywords(JsonValue json) => WriteKeywords(json);

        protected static string Describe(JsonValue value)
        {
            switch (value.Kind)
            {
                case JsonKind.Null: return "null";
                case JsonKind.Boolean: return "a boolean";
                case JsonKind.Number: return "a number";
                case JsonKind.String: return "a string";
                case JsonKind.Array: return "an array";
                case JsonKind.Object: return "an object";
                default: return "nothing";
            }
        }

        protected static string Num(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
    }

    /// <summary>Số thực (hoặc số nguyên khi <see cref="Integer"/>), có khoảng cho phép.</summary>
    public sealed class NumberSchema : SchemaNode
    {
        public NumberSchema(string? description, double? minimum = null, double? maximum = null, bool integer = false, double? defaultValue = null, bool exclusiveMinimum = false)
            : base(description)
        {
            Minimum = minimum;
            Maximum = maximum;
            Integer = integer;
            Default = defaultValue;
            ExclusiveMinimum = exclusiveMinimum;
        }

        public double? Minimum { get; }

        public double? Maximum { get; }

        public bool Integer { get; }

        public double? Default { get; }

        public bool ExclusiveMinimum { get; }

        public override void Validate(JsonValue value, string path, List<string> errors)
        {
            if (value.Kind != JsonKind.Number)
            {
                errors.Add(path + ": expected " + (Integer ? "an integer" : "a number") + ", got " + Describe(value) + ".");
                return;
            }

            double? number = value.AsDouble;
            if (number == null)
            {
                errors.Add(path + ": the number is too large.");
                return;
            }

            if (Integer && (value.AsInt64 == null || Math.Floor(number.Value) != number.Value))
            {
                errors.Add(path + ": expected an integer, got " + value.NumberText + ".");
                return;
            }

            if (Minimum.HasValue && (ExclusiveMinimum ? number.Value <= Minimum.Value : number.Value < Minimum.Value))
            {
                errors.Add(path + ": must be " + (ExclusiveMinimum ? "greater than " : "at least ") + Num(Minimum.Value) + ", got " + value.NumberText + ".");
            }

            if (Maximum.HasValue && number.Value > Maximum.Value)
            {
                errors.Add(path + ": must be at most " + Num(Maximum.Value) + ", got " + value.NumberText + ".");
            }
        }

        protected override void WriteType(JsonValue json) => json.Add("type", Integer ? "integer" : "number");

        protected override void WriteKeywords(JsonValue json)
        {
            if (Minimum.HasValue)
            {
                json.Add(ExclusiveMinimum ? "exclusiveMinimum" : "minimum", JsonValue.From(Minimum.Value));
            }

            if (Maximum.HasValue)
            {
                json.Add("maximum", JsonValue.From(Maximum.Value));
            }

            if (Default.HasValue)
            {
                json.Add("default", JsonValue.From(Default.Value));
            }
        }
    }

    /// <summary>Chuỗi, có độ dài và (tuỳ chọn) danh sách giá trị cho phép.</summary>
    public sealed class StringSchema : SchemaNode
    {
        public StringSchema(string? description, int minLength = 1, int maxLength = 200, IReadOnlyList<string>? allowed = null, string? defaultValue = null)
            : base(description)
        {
            MinLength = minLength;
            MaxLength = maxLength;
            Allowed = allowed;
            Default = defaultValue;
        }

        public int MinLength { get; }

        public int MaxLength { get; }

        public IReadOnlyList<string>? Allowed { get; }

        public string? Default { get; }

        public override void Validate(JsonValue value, string path, List<string> errors)
        {
            string? text = value.AsString;
            if (text == null)
            {
                errors.Add(path + ": expected a string, got " + Describe(value) + ".");
                return;
            }

            if (Allowed != null)
            {
                if (!Allowed.Contains(text))
                {
                    errors.Add(path + ": must be one of " + string.Join(", ", Allowed.Select(a => "\"" + a + "\"")) + ", got \"" + Short(text) + "\".");
                }

                return;
            }

            if (text.Trim().Length < MinLength)
            {
                errors.Add(path + ": must not be empty.");
            }
            else if (text.Length > MaxLength)
            {
                errors.Add(path + ": must be at most " + MaxLength.ToString(CultureInfo.InvariantCulture) + " characters long.");
            }
        }

        protected override void WriteType(JsonValue json) => json.Add("type", "string");

        protected override void WriteKeywords(JsonValue json)
        {
            if (Allowed != null)
            {
                json.Add("enum", JsonValue.ArrayOf(Allowed));
            }
            else
            {
                json.Add("minLength", MinLength).Add("maxLength", MaxLength);
            }

            if (Default != null)
            {
                json.Add("default", Default);
            }
        }

        private static string Short(string text) => text.Length <= 40 ? text : text.Substring(0, 40) + "…";
    }

    public sealed class BooleanSchema : SchemaNode
    {
        public BooleanSchema(string? description, bool? defaultValue = null)
            : base(description)
        {
            Default = defaultValue;
        }

        public bool? Default { get; }

        public override void Validate(JsonValue value, string path, List<string> errors)
        {
            if (value.Kind != JsonKind.Boolean)
            {
                errors.Add(path + ": expected true or false, got " + Describe(value) + ".");
            }
        }

        protected override void WriteType(JsonValue json) => json.Add("type", "boolean");

        protected override void WriteKeywords(JsonValue json)
        {
            if (Default.HasValue)
            {
                json.Add("default", Default.Value);
            }
        }
    }

    /// <summary>Giá trị tham số: số, chuỗi hoặc true / false (kiểu đúng do lệnh tự kiểm theo tham số của Revit).</summary>
    public sealed class ScalarSchema : SchemaNode
    {
        public ScalarSchema(string? description)
            : base(description)
        {
        }

        public override void Validate(JsonValue value, string path, List<string> errors)
        {
            if (value.Kind == JsonKind.Number)
            {
                if (value.AsDouble == null)
                {
                    errors.Add(path + ": the number is too large.");
                }

                return;
            }

            if (value.Kind == JsonKind.String)
            {
                if (value.AsString!.Length > ToolLimits.MaxTextValueLength)
                {
                    errors.Add(path + ": the text is longer than " + ToolLimits.MaxTextValueLength.ToString(CultureInfo.InvariantCulture) + " characters.");
                }

                return;
            }

            if (value.Kind != JsonKind.Boolean)
            {
                errors.Add(path + ": expected a number, a string or a boolean, got " + Describe(value) + ".");
            }
        }

        protected override void WriteType(JsonValue json) => json.Add("type", JsonValue.ArrayOf(new[] { "number", "string", "boolean" }));
    }

    /// <summary>Mảng có số phần tử cho phép.</summary>
    public sealed class ArraySchema : SchemaNode
    {
        public ArraySchema(string? description, SchemaNode items, int minItems, int maxItems)
            : base(description)
        {
            Items = items ?? throw new ArgumentNullException(nameof(items));
            MinItems = minItems;
            MaxItems = maxItems;
        }

        public SchemaNode Items { get; }

        public int MinItems { get; }

        public int MaxItems { get; }

        public override void Validate(JsonValue value, string path, List<string> errors)
        {
            if (value.Kind != JsonKind.Array)
            {
                errors.Add(path + ": expected an array, got " + Describe(value) + ".");
                return;
            }

            if (value.Count < MinItems)
            {
                errors.Add(path + ": needs at least " + MinItems.ToString(CultureInfo.InvariantCulture) + " item(s), got " + value.Count.ToString(CultureInfo.InvariantCulture) + ".");
                return;
            }

            if (value.Count > MaxItems)
            {
                errors.Add(path + ": at most " + MaxItems.ToString(CultureInfo.InvariantCulture) + " items per call, got "
                    + value.Count.ToString(CultureInfo.InvariantCulture) + ". Split the work into several calls.");
                return;
            }

            for (int i = 0; i < value.Count && errors.Count < Schema.MaxErrors; i++)
            {
                Items.Validate(value[i], path + "[" + i.ToString(CultureInfo.InvariantCulture) + "]", errors);
            }
        }

        protected override void WriteType(JsonValue json) => json.Add("type", "array");

        protected override void WriteKeywords(JsonValue json)
        {
            json.Add("items", Items.ToJson()).Add("minItems", MinItems).Add("maxItems", MaxItems);
        }

        protected override void WriteCompactKeywords(JsonValue json)
        {
            json.Add("items", Items.ToJson(true)).Add("minItems", MinItems).Add("maxItems", MaxItems);
        }

        public override JsonValue Normalize(JsonValue value)
        {
            if (value.Kind != JsonKind.Array)
            {
                return value;
            }

            JsonValue? result = null;
            for (int i = 0; i < value.Count; i++)
            {
                JsonValue item = value[i];
                JsonValue changed = Items.Normalize(item);
                if (result == null && !ReferenceEquals(changed, item))
                {
                    result = JsonValue.NewArray();
                    for (int j = 0; j < i; j++)
                    {
                        result.Append(value[j]);
                    }
                }

                result?.Append(changed);
            }

            return result ?? value;
        }
    }

    /// <summary>Object với các khoá khai trước; khoá lạ bị từ chối (dễ bắt lỗi gõ sai tên như "heigth_mm").</summary>
    public sealed class ObjectSchema : SchemaNode
    {
        private readonly List<Property> _properties = new List<Property>();

        public ObjectSchema(string? description = null)
            : base(description)
        {
        }

        public IReadOnlyList<Property> Properties => _properties;

        /// <summary>
        /// Đây là điểm mặt bằng (<see cref="Schema.Point"/>): ngoài <c>{x_mm, y_mm}</c> còn nhận mảng <c>[x, y]</c> (mm), và có thể
        /// quảng cáo gọn dạng mảng (<see cref="SchemaNode.ToJson(bool)"/>).
        /// </summary>
        public bool IsPoint { get; private set; }

        internal override bool IsCompactPoint => IsPoint;

        internal ObjectSchema AsPoint()
        {
            IsPoint = true;
            return this;
        }

        public ObjectSchema Required(string name, SchemaNode schema) => AddProperty(name, schema, true);

        public ObjectSchema Optional(string name, SchemaNode schema) => AddProperty(name, schema, false);

        public override void Validate(JsonValue value, string path, List<string> errors)
        {
            if (IsPoint && value.Kind == JsonKind.Array)
            {
                ValidatePointArray(value, path, errors);
                return;
            }

            if (value.Kind != JsonKind.Object)
            {
                errors.Add(path + ": expected " + (IsPoint ? "a point [x, y] (mm) or {x_mm, y_mm}" : "an object") + ", got " + Describe(value) + ".");
                return;
            }

            foreach (KeyValuePair<string, JsonValue> pair in value.Properties)
            {
                if (_properties.All(p => p.Name != pair.Key))
                {
                    string allowed = _properties.Count == 0 ? "none" : string.Join(", ", _properties.Select(p => p.Name));
                    errors.Add(Join(path, pair.Key) + ": unknown property. Allowed properties: " + allowed + ".");
                }
            }

            foreach (Property property in _properties)
            {
                JsonValue item = value[property.Name];
                if (item.IsMissing || item.IsNull)
                {
                    if (property.IsRequired)
                    {
                        errors.Add(Join(path, property.Name) + ": is required.");
                    }

                    continue;
                }

                property.Schema.Validate(item, Join(path, property.Name), errors);
            }
        }

        private static void ValidatePointArray(JsonValue value, string path, List<string> errors)
        {
            if (value.Count != 2)
            {
                errors.Add(path + ": a point is [x, y] in mm (exactly 2 numbers), got " + value.Count.ToString(CultureInfo.InvariantCulture) + " item(s).");
                return;
            }

            string[] names = { "x", "y" };
            for (int i = 0; i < 2; i++)
            {
                JsonValue item = value[i];
                string itemPath = path + "[" + i.ToString(CultureInfo.InvariantCulture) + "]";
                if (item.Kind != JsonKind.Number)
                {
                    errors.Add(itemPath + ": expected a number (" + names[i] + " in mm), got " + Describe(item) + ".");
                }
                else
                {
                    Schema.Coordinate(names[i] + " coordinate in mm").Validate(item, itemPath, errors);
                }
            }
        }

        /// <summary>Mảng <c>[x, y]</c> hợp lệ (hai số) thành <c>{x_mm, y_mm}</c>; điểm sai dạng giữ nguyên để <see cref="Validate"/> báo lỗi.</summary>
        public override JsonValue Normalize(JsonValue value)
        {
            if (IsPoint)
            {
                if (value.Kind == JsonKind.Array && value.Count == 2 && value[0].Kind == JsonKind.Number && value[1].Kind == JsonKind.Number)
                {
                    return JsonValue.NewObject().Add("x_mm", value[0]).Add("y_mm", value[1]);
                }

                return value;
            }

            if (value.Kind != JsonKind.Object)
            {
                return value;
            }

            List<KeyValuePair<string, JsonValue>>? changedProperties = null;
            foreach (Property property in _properties)
            {
                JsonValue item = value[property.Name];
                if (item.IsMissing || item.IsNull)
                {
                    continue;
                }

                JsonValue changed = property.Schema.Normalize(item);
                if (!ReferenceEquals(changed, item))
                {
                    changedProperties ??= new List<KeyValuePair<string, JsonValue>>();
                    changedProperties.Add(new KeyValuePair<string, JsonValue>(property.Name, changed));
                }
            }

            if (changedProperties == null)
            {
                return value;
            }

            JsonValue result = JsonValue.NewObject();
            foreach (KeyValuePair<string, JsonValue> pair in value.Properties)
            {
                JsonValue replaced = pair.Value;
                foreach (KeyValuePair<string, JsonValue> change in changedProperties)
                {
                    if (change.Key == pair.Key)
                    {
                        replaced = change.Value;
                    }
                }

                result.Add(pair.Key, replaced);
            }

            return result;
        }

        protected override void WriteType(JsonValue json) => json.Add("type", "object");

        protected override void WriteKeywords(JsonValue json) => WriteObjectKeywords(json, false);

        protected override void WriteCompactKeywords(JsonValue json) => WriteObjectKeywords(json, true);

        private void WriteObjectKeywords(JsonValue json, bool compactPoints)
        {
            JsonValue properties = JsonValue.NewObject();
            foreach (Property property in _properties)
            {
                properties.Add(property.Name, property.Schema.ToJson(compactPoints));
            }

            json.Add("properties", properties);
            string[] required = _properties.Where(p => p.IsRequired).Select(p => p.Name).ToArray();
            if (required.Length > 0)
            {
                json.Add("required", JsonValue.ArrayOf(required));
            }

            json.Add("additionalProperties", false);
        }

        private ObjectSchema AddProperty(string name, SchemaNode schema, bool required)
        {
            if (_properties.Any(p => p.Name == name))
            {
                throw new ArgumentException("Trùng khoá " + name, nameof(name));
            }

            _properties.Add(new Property(name, schema ?? throw new ArgumentNullException(nameof(schema)), required));
            return this;
        }

        private static string Join(string path, string name) => string.IsNullOrEmpty(path) ? name : path + "." + name;

        public sealed class Property
        {
            public Property(string name, SchemaNode schema, bool isRequired)
            {
                Name = name;
                Schema = schema;
                IsRequired = isRequired;
            }

            public string Name { get; }

            public SchemaNode Schema { get; }

            public bool IsRequired { get; }
        }
    }

    /// <summary>Các mẫu schema dùng lại (điểm mặt bằng, chiều dài, tên…).</summary>
    public static class Schema
    {
        /// <summary>Số lỗi tối đa báo một lần (đủ để Claude sửa mà không ngập chữ).</summary>
        public const int MaxErrors = 10;

        public static NumberSchema Coordinate(string description) =>
            new NumberSchema(description, -ToolLimits.MaxCoordinateMm, ToolLimits.MaxCoordinateMm);

        /// <summary>
        /// Điểm trên mặt bằng {x_mm, y_mm} theo gốc toạ độ nội bộ của dự án. Từ bước 0 của đợt nâng cấp lệnh vẽ còn nhận mảng
        /// <c>[x, y]</c> (<see cref="SchemaNode.Normalize"/> đổi về dạng object trước khi lệnh đọc).
        /// </summary>
        public static ObjectSchema Point(string description) => new ObjectSchema(description)
            .Required("x_mm", Coordinate("X coordinate in millimetres (mm), from the project's internal origin."))
            .Required("y_mm", Coordinate("Y coordinate in millimetres (mm), from the project's internal origin."))
            .AsPoint();

        public static NumberSchema PositiveLength(string description, double maximum) =>
            new NumberSchema(description, 0, maximum, exclusiveMinimum: true);

        public static NumberSchema Offset(string description) =>
            new NumberSchema(description, -ToolLimits.MaxHeightMm, ToolLimits.MaxHeightMm, defaultValue: 0);

        public static StringSchema Name(string description) => new StringSchema(description, 1, ToolLimits.MaxNameLength);

        public static NumberSchema ElementId(string description) => new NumberSchema(description, 1, long.MaxValue / 2, integer: true);

        /// <summary>Kiểm <paramref name="arguments"/>; có lỗi thì ném <see cref="ToolException"/> liệt kê lỗi.</summary>
        public static void Check(ObjectSchema schema, JsonValue arguments)
        {
            var errors = new List<string>();
            schema.Validate(arguments, string.Empty, errors);
            if (errors.Count > 0)
            {
                IEnumerable<string> shown = errors.Take(MaxErrors);
                throw new ToolException("Invalid arguments: " + string.Join(" ", shown) + " Fix the arguments and call the tool again. Nothing was changed.");
            }
        }
    }
}
