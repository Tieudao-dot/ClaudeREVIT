using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace AIchatREVIT.Json
{
    /// <summary>
    /// Ghi <see cref="JsonValue"/> ra JSON một dòng. Ký tự ngoài ASCII (tiếng Việt có dấu) giữ nguyên, ký tự điều khiển,
    /// dấu nháy kép, gạch chéo ngược, hai ký tự xuống dòng U+2028 / U+2029 và nửa cặp UTF-16 đứng lẻ được thoát.
    /// </summary>
    public static class JsonWriter
    {
        public static string Write(JsonValue value)
        {
            var sb = new StringBuilder();
            WriteValue(sb, value);
            return sb.ToString();
        }

        /// <summary>Chuỗi C# thành chuỗi JSON (kèm hai dấu nháy kép).</summary>
        public static string Quote(string value)
        {
            var sb = new StringBuilder(value.Length + 2);
            WriteString(sb, value);
            return sb.ToString();
        }

        private static void WriteValue(StringBuilder sb, JsonValue value)
        {
            switch (value.Kind)
            {
                case JsonKind.Missing:
                case JsonKind.Null:
                    sb.Append("null");
                    break;
                case JsonKind.Boolean:
                    sb.Append(value.AsBoolean == true ? "true" : "false");
                    break;
                case JsonKind.Number:
                    sb.Append(value.NumberText);
                    break;
                case JsonKind.String:
                    WriteString(sb, value.AsString!);
                    break;
                case JsonKind.Array:
                    sb.Append('[');
                    for (int i = 0; i < value.Items.Count; i++)
                    {
                        if (i > 0)
                        {
                            sb.Append(',');
                        }

                        WriteValue(sb, value.Items[i]);
                    }

                    sb.Append(']');
                    break;
                case JsonKind.Object:
                    sb.Append('{');
                    bool first = true;
                    foreach (KeyValuePair<string, JsonValue> property in value.Properties)
                    {
                        if (property.Value.IsMissing)
                        {
                            continue; // Missing nghĩa là "không có khoá này".
                        }

                        if (!first)
                        {
                            sb.Append(',');
                        }

                        first = false;
                        WriteString(sb, property.Key);
                        sb.Append(':');
                        WriteValue(sb, property.Value);
                    }

                    sb.Append('}');
                    break;
            }
        }

        private static void WriteString(StringBuilder sb, string value)
        {
            sb.Append('"');
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (char.IsSurrogate(c))
                {
                    // Cặp UTF-16 đủ đôi: giữ nguyên. Nửa lẻ (chuỗi hỏng): ghi \uXXXX, vì đổi sang UTF-8 sẽ thành ký tự lỗi
                    // hoặc dấu '?', làm hỏng dữ liệu gửi đi (MCP, giai đoạn 3).
                    if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
                    {
                        sb.Append(c).Append(value[i + 1]);
                        i++;
                    }
                    else
                    {
                        sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    }

                    continue;
                }

                switch (c)
                {
                    case '"':
                        sb.Append("\\\"");
                        break;
                    case '\\':
                        sb.Append("\\\\");
                        break;
                    case '\n':
                        sb.Append("\\n");
                        break;
                    case '\r':
                        sb.Append("\\r");
                        break;
                    case '\t':
                        sb.Append("\\t");
                        break;
                    case '\b':
                        sb.Append("\\b");
                        break;
                    case '\f':
                        sb.Append("\\f");
                        break;
                    default:
                        if (c < 0x20 || c == '\u2028' || c == '\u2029')
                        {
                            sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            sb.Append(c);
                        }

                        break;
                }
            }

            sb.Append('"');
        }
    }
}
