using System.Collections.Generic;
using System.Text;

namespace AIchatREVIT.Json
{
    /// <summary>
    /// Đọc JSON theo RFC 8259, chặt: không chú thích, không dấu phẩy thừa, không ký tự điều khiển trần trong chuỗi.
    /// Chạy trong tiến trình Revit nên có giới hạn: độ sâu lồng nhau (tràn ngăn xếp là sập Revit, không bắt được bằng
    /// try/catch) và độ dài chữ đưa vào. Thời gian chạy tỉ lệ thuận với độ dài (kể cả khi object có nhiều khoá trùng).
    /// Bỏ qua BOM ở đầu.
    /// </summary>
    public static class JsonParser
    {
        /// <summary>Độ sâu lồng nhau tối đa (số kỹ thuật, khách không thấy).</summary>
        public const int MaxDepth = 128;

        /// <summary>
        /// Độ dài tối đa (ký tự) mặc định của chữ đưa vào <see cref="Parse(string)"/> (số kỹ thuật, khách không thấy): bằng
        /// giới hạn một dòng của luồng JSON Claude Code. Nơi nhận dữ liệu từ ngoài (MCP server, giai đoạn 3) nên truyền giới
        /// hạn nhỏ hơn bằng <see cref="Parse(string, int)"/>.
        /// </summary>
        public const int DefaultMaxLength = 16 * 1024 * 1024;

        public static JsonValue Parse(string text) => Parse(text, DefaultMaxLength);

        /// <summary>Đọc JSON; chữ dài quá <paramref name="maxLength"/> ký tự thì báo lỗi, không đọc.</summary>
        public static JsonValue Parse(string text, int maxLength)
        {
            if (text == null)
            {
                throw new JsonParseException("Không có chữ để đọc", 0);
            }

            if (text.Length > maxLength)
            {
                throw new JsonParseException("Chữ JSON dài quá giới hạn", 0);
            }

            var reader = new Reader(text);
            reader.SkipBom();
            reader.SkipWhitespace();
            JsonValue value = reader.ReadValue(0);
            reader.SkipWhitespace();
            if (!reader.AtEnd)
            {
                throw reader.Error("Còn chữ thừa sau giá trị JSON");
            }

            return value;
        }

        /// <summary>Đọc thử; chữ hỏng thì trả false, không ném lỗi.</summary>
        public static bool TryParse(string? text, out JsonValue value) => TryParse(text, DefaultMaxLength, out value);

        /// <summary>Đọc thử với giới hạn độ dài; chữ hỏng hoặc quá dài thì trả false, không ném lỗi.</summary>
        public static bool TryParse(string? text, int maxLength, out JsonValue value)
        {
            if (text == null)
            {
                value = JsonValue.Missing;
                return false;
            }

            try
            {
                value = Parse(text, maxLength);
                return true;
            }
            catch (JsonParseException)
            {
                value = JsonValue.Missing;
                return false;
            }
        }

        private sealed class Reader
        {
            private readonly string _text;
            private int _pos;

            public Reader(string text)
            {
                _text = text;
            }

            public bool AtEnd => _pos >= _text.Length;

            public void SkipBom()
            {
                if (_pos < _text.Length && _text[_pos] == '﻿')
                {
                    _pos++;
                }
            }

            public void SkipWhitespace()
            {
                while (_pos < _text.Length)
                {
                    char c = _text[_pos];
                    if (c == ' ' || c == '\t' || c == '\n' || c == '\r')
                    {
                        _pos++;
                    }
                    else
                    {
                        break;
                    }
                }
            }

            public JsonParseException Error(string message) => new JsonParseException(message, _pos);

            public JsonValue ReadValue(int depth)
            {
                if (AtEnd)
                {
                    throw Error("Hết chữ khi đang chờ một giá trị");
                }

                char c = _text[_pos];
                switch (c)
                {
                    case '{':
                        return ReadObject(depth + 1);
                    case '[':
                        return ReadArray(depth + 1);
                    case '"':
                        return JsonValue.From(ReadString());
                    case 't':
                        ExpectWord("true");
                        return JsonValue.True;
                    case 'f':
                        ExpectWord("false");
                        return JsonValue.False;
                    case 'n':
                        ExpectWord("null");
                        return JsonValue.Null;
                    default:
                        if (c == '-' || (c >= '0' && c <= '9'))
                        {
                            return ReadNumber();
                        }

                        throw Error("Ký tự không mong đợi '" + c + "'");
                }
            }

            private void CheckDepth(int depth)
            {
                if (depth > MaxDepth)
                {
                    throw Error("JSON lồng quá sâu");
                }
            }

            private JsonValue ReadObject(int depth)
            {
                CheckDepth(depth);
                _pos++; // {
                var properties = new List<KeyValuePair<string, JsonValue>>();
                SkipWhitespace();
                if (Peek() == '}')
                {
                    _pos++;
                    return JsonValue.ObjectFrom(properties);
                }

                while (true)
                {
                    SkipWhitespace();
                    if (Peek() != '"')
                    {
                        throw Error("Khoá của object phải là chuỗi");
                    }

                    string key = ReadString();
                    SkipWhitespace();
                    if (Peek() != ':')
                    {
                        throw Error("Thiếu dấu ':' sau khoá");
                    }

                    _pos++;
                    SkipWhitespace();
                    JsonValue value = ReadValue(depth);
                    properties.Add(new KeyValuePair<string, JsonValue>(key, value));
                    SkipWhitespace();
                    char next = Peek();
                    if (next == ',')
                    {
                        _pos++;
                        continue;
                    }

                    if (next == '}')
                    {
                        _pos++;
                        return JsonValue.ObjectFrom(properties);
                    }

                    throw Error("Thiếu ',' hoặc '}' trong object");
                }
            }

            private JsonValue ReadArray(int depth)
            {
                CheckDepth(depth);
                _pos++; // [
                var items = new List<JsonValue>();
                SkipWhitespace();
                if (Peek() == ']')
                {
                    _pos++;
                    return JsonValue.ArrayFrom(items);
                }

                while (true)
                {
                    SkipWhitespace();
                    items.Add(ReadValue(depth));
                    SkipWhitespace();
                    char next = Peek();
                    if (next == ',')
                    {
                        _pos++;
                        continue;
                    }

                    if (next == ']')
                    {
                        _pos++;
                        return JsonValue.ArrayFrom(items);
                    }

                    throw Error("Thiếu ',' hoặc ']' trong mảng");
                }
            }

            private string ReadString()
            {
                _pos++; // "
                StringBuilder? sb = null;
                int runStart = _pos;
                while (true)
                {
                    if (AtEnd)
                    {
                        throw Error("Chuỗi chưa đóng");
                    }

                    char c = _text[_pos];
                    if (c == '"')
                    {
                        string run = _text.Substring(runStart, _pos - runStart);
                        _pos++;
                        return sb == null ? run : sb.Append(run).ToString();
                    }

                    if (c < 0x20)
                    {
                        throw Error("Ký tự điều khiển trong chuỗi");
                    }

                    if (c != '\\')
                    {
                        _pos++;
                        continue;
                    }

                    sb = sb ?? new StringBuilder();
                    sb.Append(_text, runStart, _pos - runStart);
                    _pos++; // \
                    if (AtEnd)
                    {
                        throw Error("Chuỗi kết thúc giữa ký tự thoát");
                    }

                    char e = _text[_pos++];
                    switch (e)
                    {
                        case '"':
                            sb.Append('"');
                            break;
                        case '\\':
                            sb.Append('\\');
                            break;
                        case '/':
                            sb.Append('/');
                            break;
                        case 'b':
                            sb.Append('\b');
                            break;
                        case 'f':
                            sb.Append('\f');
                            break;
                        case 'n':
                            sb.Append('\n');
                            break;
                        case 'r':
                            sb.Append('\r');
                            break;
                        case 't':
                            sb.Append('\t');
                            break;
                        case 'u':
                            sb.Append(ReadHex4());
                            break;
                        default:
                            throw Error("Ký tự thoát không hợp lệ '\\" + e + "'");
                    }

                    runStart = _pos;
                }
            }

            private char ReadHex4()
            {
                if (_pos + 4 > _text.Length)
                {
                    throw Error("Thiếu chữ số của \\u");
                }

                int value = 0;
                for (int i = 0; i < 4; i++)
                {
                    char h = _text[_pos++];
                    int digit = h >= '0' && h <= '9' ? h - '0'
                        : h >= 'a' && h <= 'f' ? h - 'a' + 10
                        : h >= 'A' && h <= 'F' ? h - 'A' + 10
                        : -1;
                    if (digit < 0)
                    {
                        throw Error("Chữ số hệ 16 không hợp lệ trong \\u");
                    }

                    value = (value * 16) + digit;
                }

                return (char)value;
            }

            private JsonValue ReadNumber()
            {
                int start = _pos;
                if (Peek() == '-')
                {
                    _pos++;
                }

                if (Peek() == '0')
                {
                    _pos++;
                }
                else if (IsDigit(Peek()))
                {
                    while (IsDigit(Peek()))
                    {
                        _pos++;
                    }
                }
                else
                {
                    throw Error("Số không hợp lệ");
                }

                if (Peek() == '.')
                {
                    _pos++;
                    if (!IsDigit(Peek()))
                    {
                        throw Error("Thiếu chữ số sau dấu chấm");
                    }

                    while (IsDigit(Peek()))
                    {
                        _pos++;
                    }
                }

                if (Peek() == 'e' || Peek() == 'E')
                {
                    _pos++;
                    if (Peek() == '+' || Peek() == '-')
                    {
                        _pos++;
                    }

                    if (!IsDigit(Peek()))
                    {
                        throw Error("Thiếu chữ số của số mũ");
                    }

                    while (IsDigit(Peek()))
                    {
                        _pos++;
                    }
                }

                // Ngữ pháp đã kiểm ở trên. Không đổi sang double ở đây: .NET Framework 4.8 từ chối số tràn (vd 1e400) còn
                // .NET 8 / 10 nhận thành vô cực, nên cả dòng JSON bị bỏ hay không sẽ khác nhau giữa các đời Revit. Số giữ
                // nguyên chữ; AsDouble / AsInt64 trả null khi không đổi được.
                return JsonValue.NumberFromText(_text.Substring(start, _pos - start));
            }

            private void ExpectWord(string word)
            {
                if (string.CompareOrdinal(_text, _pos, word, 0, word.Length) != 0)
                {
                    throw Error("Từ khoá không hợp lệ");
                }

                _pos += word.Length;
            }

            private char Peek() => _pos < _text.Length ? _text[_pos] : '\0';

            private static bool IsDigit(char c) => c >= '0' && c <= '9';
        }
    }
}
