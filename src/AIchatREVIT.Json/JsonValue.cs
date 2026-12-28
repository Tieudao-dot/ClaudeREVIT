using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace AIchatREVIT.Json
{
    /// <summary>Loại của một giá trị JSON. <see cref="Missing"/>: không có (đọc khoá không tồn tại).</summary>
    public enum JsonKind
    {
        Missing,
        Null,
        Boolean,
        Number,
        String,
        Array,
        Object,
    }

    /// <summary>
    /// Một giá trị JSON đã đọc (hoặc dựng để ghi). Đọc lồng nhau không cần kiểm null: khoá không có, sai kiểu hay vượt chỉ
    /// số đều trả <see cref="Missing"/>, nên <c>v["a"]["b"].AsString</c> cho null thay vì ném lỗi.
    /// </summary>
    public sealed class JsonValue
    {
        public static readonly JsonValue Missing = new JsonValue(JsonKind.Missing);
        public static readonly JsonValue Null = new JsonValue(JsonKind.Null);
        public static readonly JsonValue True = new JsonValue(JsonKind.Boolean) { _bool = true };
        public static readonly JsonValue False = new JsonValue(JsonKind.Boolean) { _bool = false };

        private static readonly IReadOnlyList<JsonValue> NoItems = new JsonValue[0];

        private bool _bool;
        private string? _text; // chuỗi, hoặc số ở dạng gốc
        private List<JsonValue>? _items;
        private List<KeyValuePair<string, JsonValue>>? _properties;
        private Dictionary<string, int>? _positions; // khoá → vị trí trong _properties (đọc và thay khoá trùng không phải quét)

        private JsonValue(JsonKind kind)
        {
            Kind = kind;
        }

        public JsonKind Kind { get; }

        public bool IsMissing => Kind == JsonKind.Missing;

        public bool IsNull => Kind == JsonKind.Null;

        /// <summary>Có mặt và khác null.</summary>
        public bool HasValue => Kind != JsonKind.Missing && Kind != JsonKind.Null;

        /// <summary>Đọc khoá của object; không phải object hoặc không có khoá thì trả <see cref="Missing"/>.</summary>
        public JsonValue this[string key]
        {
            get
            {
                if (_positions != null && key != null && _positions.TryGetValue(key, out int position))
                {
                    return _properties![position].Value;
                }

                return Missing;
            }
        }

        /// <summary>Đọc phần tử của mảng; không phải mảng hoặc vượt chỉ số thì trả <see cref="Missing"/>.</summary>
        public JsonValue this[int index] => _items != null && index >= 0 && index < _items.Count ? _items[index] : Missing;

        /// <summary>Chuỗi; null nếu không phải chuỗi.</summary>
        public string? AsString => Kind == JsonKind.String ? _text : null;

        /// <summary>Đúng / sai; null nếu không phải kiểu boolean.</summary>
        public bool? AsBoolean => Kind == JsonKind.Boolean ? _bool : (bool?)null;

        /// <summary>Số thực; null nếu không phải số hoặc số quá lớn để thành số thực hữu hạn.</summary>
        public double? AsDouble
        {
            get
            {
                // Số tràn (vd 1e400): .NET Framework trả false, .NET 8 / 10 trả vô cực; cả hai đều thành null cho giống nhau.
                if (Kind == JsonKind.Number
                    && double.TryParse(_text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
                    && !double.IsInfinity(value)
                    && !double.IsNaN(value))
                {
                    return value;
                }

                return null;
            }
        }

        /// <summary>
        /// Số nguyên 64 bit; null nếu không phải số nguyên vừa long. Bước khép K2: số nguyên viết dạng thập phân hay mũ
        /// (<c>100.0</c>, <c>1e2</c>, <c>1.5e1</c>) cũng là số nguyên, như cách hiểu JSON thường; tính đúng từng chữ số (không qua
        /// double), nên <c>100.0000000000000000001</c> vẫn không phải số nguyên.
        /// </summary>
        public long? AsInt64
        {
            get
            {
                if (Kind != JsonKind.Number || _text == null)
                {
                    return null;
                }

                if (long.TryParse(_text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long value))
                {
                    return value;
                }

                return WholeNumber(_text);
            }
        }

        /// <summary>Số nguyên viết dạng thập phân / mũ (cú pháp số JSON) → long; null nếu có phần lẻ khác 0 hoặc tràn.</summary>
        private static long? WholeNumber(string text)
        {
            int i = 0;
            bool negative = i < text.Length && text[i] == '-';
            if (negative)
            {
                i++;
            }

            var digits = new StringBuilder();
            int integerDigits = 0;
            while (i < text.Length && text[i] >= '0' && text[i] <= '9')
            {
                digits.Append(text[i++]);
                integerDigits++;
            }

            if (i < text.Length && text[i] == '.')
            {
                i++;
                while (i < text.Length && text[i] >= '0' && text[i] <= '9')
                {
                    digits.Append(text[i++]);
                }
            }

            long exponent = 0;
            if (i < text.Length && (text[i] == 'e' || text[i] == 'E'))
            {
                i++;
                bool negativeExponent = i < text.Length && text[i] == '-';
                if (i < text.Length && (text[i] == '-' || text[i] == '+'))
                {
                    i++;
                }

                int exponentDigits = 0;
                while (i < text.Length && text[i] >= '0' && text[i] <= '9')
                {
                    // Mũ rất lớn: chỉ cần biết là lớn (chặn ở 1 000 000, xa hơn mọi long).
                    exponent = Math.Min(1000000, (exponent * 10) + (text[i++] - '0'));
                    exponentDigits++;
                }

                if (exponentDigits == 0)
                {
                    return null;
                }

                exponent = negativeExponent ? -exponent : exponent;
            }

            if (i != text.Length || digits.Length == 0)
            {
                return null;
            }

            // Bỏ số 0 đứng đầu; dấu thập phân sau mũ nằm ở vị trí point (tính từ chữ số đầu tiên khác 0).
            string all = digits.ToString();
            int leading = 0;
            while (leading < all.Length && all[leading] == '0')
            {
                leading++;
            }

            if (leading == all.Length)
            {
                return 0;
            }

            string significant = all.Substring(leading);
            long point = integerDigits - leading + exponent;
            if (point < significant.Length)
            {
                // Có chữ số sau dấu thập phân: phải toàn số 0 (đã bỏ đi thì không còn chữ số khác 0 nào ở đó).
                int keep = (int)Math.Max(0, point);
                if (significant.Substring(keep).TrimEnd('0').Length > 0 || keep == 0)
                {
                    return null;
                }

                significant = significant.Substring(0, keep);
            }
            else
            {
                if (point > 19)
                {
                    return null;
                }

                significant += new string('0', (int)(point - significant.Length));
            }

            return long.TryParse((negative ? "-" : string.Empty) + significant, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long whole)
                ? whole
                : (long?)null;
        }

        /// <summary>Số ở dạng chữ gốc (giữ nguyên khi ghi lại).</summary>
        public string? NumberText => Kind == JsonKind.Number ? _text : null;

        /// <summary>Phần tử của mảng (rỗng nếu không phải mảng).</summary>
        public IReadOnlyList<JsonValue> Items => (IReadOnlyList<JsonValue>?)_items ?? NoItems;

        /// <summary>Các khoá của object theo thứ tự đọc (rỗng nếu không phải object). Khoá trùng: giữ giá trị sau cùng.</summary>
        public IEnumerable<KeyValuePair<string, JsonValue>> Properties =>
            (IEnumerable<KeyValuePair<string, JsonValue>>?)_properties ?? new KeyValuePair<string, JsonValue>[0];

        /// <summary>Số khoá (object) hoặc số phần tử (mảng).</summary>
        public int Count => _items?.Count ?? _positions?.Count ?? 0;

        public bool ContainsKey(string key) => _positions != null && key != null && _positions.ContainsKey(key);

        public static JsonValue From(string? value)
        {
            if (value == null)
            {
                return Null;
            }

            return new JsonValue(JsonKind.String) { _text = value };
        }

        public static JsonValue From(bool value) => value ? True : False;

        public static JsonValue From(long value) => new JsonValue(JsonKind.Number) { _text = value.ToString(CultureInfo.InvariantCulture) };

        public static JsonValue From(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), "JSON không có NaN hay vô cực.");
            }

            return new JsonValue(JsonKind.Number) { _text = value.ToString("R", CultureInfo.InvariantCulture) };
        }

        /// <summary>Tạo object rỗng để thêm khoá bằng <see cref="Add"/>.</summary>
        public static JsonValue NewObject() => new JsonValue(JsonKind.Object)
        {
            _properties = new List<KeyValuePair<string, JsonValue>>(),
            _positions = new Dictionary<string, int>(StringComparer.Ordinal),
        };

        /// <summary>Tạo mảng rỗng để thêm phần tử bằng <see cref="Append"/>.</summary>
        public static JsonValue NewArray() => new JsonValue(JsonKind.Array) { _items = new List<JsonValue>() };

        public static JsonValue ArrayOf(IEnumerable<string> values)
        {
            JsonValue array = NewArray();
            foreach (string value in values)
            {
                array.Append(From(value));
            }

            return array;
        }

        /// <summary>Thêm (hoặc thay) một khoá của object. Trả chính object để viết nối tiếp.</summary>
        public JsonValue Add(string key, JsonValue value)
        {
            if (Kind != JsonKind.Object)
            {
                throw new InvalidOperationException("Chỉ thêm khoá vào object.");
            }

            if (key == null)
            {
                throw new ArgumentNullException(nameof(key));
            }

            Put(_properties!, _positions!, key, value ?? Null);
            return this;
        }

        public JsonValue Add(string key, string? value) => Add(key, From(value));

        public JsonValue Add(string key, bool value) => Add(key, From(value));

        public JsonValue Add(string key, long value) => Add(key, From(value));

        /// <summary>Thêm một phần tử vào mảng. Trả chính mảng để viết nối tiếp.</summary>
        public JsonValue Append(JsonValue value)
        {
            if (Kind != JsonKind.Array)
            {
                throw new InvalidOperationException("Chỉ thêm phần tử vào mảng.");
            }

            _items!.Add(value ?? Null);
            return this;
        }

        /// <summary>Ghi ra JSON một dòng (không xuống dòng, không thụt lề).</summary>
        public string ToJson() => JsonWriter.Write(this);

        public override string ToString() => ToJson();

        internal static JsonValue NumberFromText(string text) => new JsonValue(JsonKind.Number) { _text = text };

        internal static JsonValue ObjectFrom(List<KeyValuePair<string, JsonValue>> properties)
        {
            var positions = new Dictionary<string, int>(properties.Count, StringComparer.Ordinal);
            var unique = new List<KeyValuePair<string, JsonValue>>(properties.Count);
            foreach (KeyValuePair<string, JsonValue> property in properties)
            {
                Put(unique, positions, property.Key, property.Value);
            }

            return new JsonValue(JsonKind.Object) { _properties = unique, _positions = positions };
        }

        /// <summary>Thêm khoá, hoặc thay giá trị tại chỗ nếu khoá đã có (khoá trùng: giữ thứ tự lần đầu, giá trị sau cùng).</summary>
        private static void Put(List<KeyValuePair<string, JsonValue>> properties, Dictionary<string, int> positions, string key, JsonValue value)
        {
            if (positions.TryGetValue(key, out int position))
            {
                properties[position] = new KeyValuePair<string, JsonValue>(key, value);
            }
            else
            {
                positions[key] = properties.Count;
                properties.Add(new KeyValuePair<string, JsonValue>(key, value));
            }
        }

        internal static JsonValue ArrayFrom(List<JsonValue> items) => new JsonValue(JsonKind.Array) { _items = items };
    }

    /// <summary>Chữ đưa vào không phải JSON hợp lệ.</summary>
    public sealed class JsonParseException : FormatException
    {
        public JsonParseException(string message, int position)
            : base(message + " (vị trí " + position.ToString(CultureInfo.InvariantCulture) + ")")
        {
            Position = position;
        }

        public int Position { get; }
    }
}
