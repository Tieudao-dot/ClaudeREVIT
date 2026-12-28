using System;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using AIchatREVIT.Json;
using Xunit;

namespace AIchatREVIT.Tests.Agent
{
    /// <summary>
    /// Bộ đọc JSON chạy trong tiến trình Revit (giai đoạn 2 đọc luồng của Claude Code, giai đoạn 3 đọc yêu cầu HTTP của
    /// MCP): đầu vào xấu không được làm sập Revit (tràn ngăn xếp), không được chạy lâu bất thường, và phải cho cùng kết quả
    /// trên .NET Framework 4.8 lẫn .NET 8 / 10. Bước test giai đoạn 2.
    /// </summary>
    public sealed class JsonHardeningTests
    {
        /// <summary>Chạy trên một luồng có ngăn xếp nhỏ (256 KB): tràn ngăn xếp là sập cả tiến trình test, không bắt được.</summary>
        private static T OnSmallStack<T>(Func<T> work)
        {
            T result = default!;
            Exception? error = null;
            var thread = new Thread(
                () =>
                {
                    try
                    {
                        result = work();
                    }
                    catch (Exception ex)
                    {
                        error = ex;
                    }
                },
                256 * 1024);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "Đọc JSON quá 30 giây.");
            if (error != null)
            {
                throw error;
            }

            return result;
        }

        [Theory]
        [InlineData("[", "]")]
        [InlineData("{\"a\":", "}")]
        [InlineData("[{\"a\":", "}]")]
        public void VeryDeepNesting_IsRejected_WithoutStackOverflow(string open, string close)
        {
            const int depth = 200000;
            string text = string.Concat(Enumerable.Repeat(open, depth)) + "1" + string.Concat(Enumerable.Repeat(close, depth));

            bool parsed = OnSmallStack(() => JsonParser.TryParse(text, out _));

            Assert.False(parsed);
        }

        [Fact]
        public void NestingAtTheLimit_IsAccepted()
        {
            string text = new string('[', JsonParser.MaxDepth) + new string(']', JsonParser.MaxDepth);
            Assert.True(OnSmallStack(() => JsonParser.TryParse(text, out _)));
            string tooDeep = "[" + text + "]";
            Assert.False(JsonParser.TryParse(tooDeep, out _));
        }

        [Fact]
        public void ManyDuplicateKeys_ParseInLinearTime()
        {
            // Lỗi 2: mỗi khoá trùng trước đây quét lại cả danh sách khoá (thời gian bình phương). 60 000 khoá khác nhau rồi
            // 60 000 lần lặp lại khoá cuối: bản cũ mất cỡ phút, bản mới dưới một giây.
            const int distinct = 60000;
            var sb = new StringBuilder("{");
            for (int i = 0; i < distinct; i++)
            {
                sb.Append("\"k").Append(i).Append("\":0,");
            }

            for (int i = 0; i < distinct; i++)
            {
                sb.Append("\"k").Append(distinct - 1).Append("\":").Append(i).Append(',');
            }

            sb.Append("\"end\":true}");
            var watch = Stopwatch.StartNew();

            JsonValue root = JsonParser.Parse(sb.ToString());

            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), "Đọc mất " + watch.Elapsed);
            Assert.Equal(distinct + 1, root.Count);
            Assert.Equal(distinct - 1L, root["k" + (distinct - 1)].AsInt64);
            Assert.Equal("k0", root.Properties.First().Key);
        }

        [Fact]
        public void ManyDuplicateKeys_ViaAdd_AreLinearToo()
        {
            JsonValue obj = JsonValue.NewObject();
            var watch = Stopwatch.StartNew();
            for (int i = 0; i < 60000; i++)
            {
                obj.Add("k" + i, i);
            }

            for (int i = 0; i < 60000; i++)
            {
                obj.Add("k59999", i);
            }

            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), "Thêm khoá mất " + watch.Elapsed);
            Assert.Equal(60000, obj.Count);
            Assert.Equal(59999L, obj["k59999"].AsInt64);
            Assert.Equal("k59999", obj.Properties.Last().Key);
        }

        [Fact]
        public void DuplicateKeys_KeepFirstPosition_LastValue()
        {
            JsonValue root = JsonParser.Parse("{\"a\":1,\"b\":2,\"a\":3}");
            Assert.Equal(new[] { "a", "b" }, root.Properties.Select(p => p.Key));
            Assert.Equal(3L, root["a"].AsInt64);
            Assert.Equal("{\"a\":3,\"b\":2}", root.ToJson());
        }

        [Theory]
        [InlineData("1e400")]
        [InlineData("-1e400")]
        [InlineData("123456789012345678901234567890")]
        [InlineData("1e-400")]
        public void HugeOrTinyNumbers_AreAccepted_TheSameOnEveryRuntime(string number)
        {
            // Lỗi 3: trước đây .NET Framework 4.8 từ chối cả dòng có số tràn (double.TryParse trả false) còn .NET 8 / 10 nhận,
            // nên một dòng kết quả của Claude Code có thể bị bỏ trên Revit 2024 mà không bị bỏ trên Revit 2025+.
            JsonValue root = JsonParser.Parse("{\"n\":" + number + ",\"ok\":true}");

            Assert.True(root["ok"].AsBoolean);
            Assert.Equal(number, root["n"].NumberText);
            Assert.Equal("{\"n\":" + number + ",\"ok\":true}", root.ToJson());
        }

        [Fact]
        public void OverflowingNumbers_GiveNull_NotInfinity()
        {
            JsonValue root = JsonParser.Parse("{\"big\":1e400,\"long\":123456789012345678901234567890,\"cost\":0.0123}");
            Assert.Null(root["big"].AsDouble);
            Assert.Null(root["big"].AsInt64);
            Assert.Null(root["long"].AsInt64);
            Assert.Equal(0.0123, root["cost"].AsDouble);
        }

        [Fact]
        public void HugeNumberText_IsLinear()
        {
            string digits = new string('7', 2000000);
            var watch = Stopwatch.StartNew();
            JsonValue root = JsonParser.Parse("[" + digits + "]");
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10));
            Assert.Equal(digits.Length, root[0].NumberText!.Length);
        }

        [Fact]
        public void LoneSurrogateEscapes_AreRead_AndWrittenBackAsEscapes()
        {
            // \uD800 lẻ là JSON hợp lệ theo ngữ pháp (RFC 8259 không cấm). Ghi lại phải giữ dạng \uXXXX: ghi ký tự trần rồi đổi
            // sang UTF-8 sẽ thành ký tự lỗi (lỗi 4).
            JsonValue root = JsonParser.Parse("[\"a\\ud800b\",\"\\udc00\",\"\\ud83d\\ude00\"]");
            Assert.Equal("a\ud800b", root[0].AsString);
            Assert.Equal("\udc00", root[1].AsString);
            Assert.Equal("\U0001F600", root[2].AsString);

            string written = root.ToJson();
            Assert.Equal("[\"a\\ud800b\",\"\\udc00\",\"\U0001F600\"]", written);

            // Chữ ghi ra đi qua UTF-8 mà không mất gì.
            string viaUtf8 = new UTF8Encoding(false, true).GetString(new UTF8Encoding(false, true).GetBytes(written));
            Assert.Equal(written, viaUtf8);
            Assert.Equal("a\ud800b", JsonParser.Parse(viaUtf8)[0].AsString);
        }

        [Theory]
        [InlineData("\"\\u")]
        [InlineData("\"\\u00")]
        [InlineData("\"\\uZZZZ\"")]
        [InlineData("\"\\")]
        [InlineData("\"\\'\"")]
        [InlineData("\"\\U0041\"")]
        [InlineData("\"tab\there\"")]
        [InlineData("[1,,2]")]
        [InlineData("[-]")]
        [InlineData("[+1]")]
        [InlineData("[.5]")]
        [InlineData("[1e]")]
        [InlineData("[0x10]")]
        [InlineData("[Infinity]")]
        [InlineData("{\"a\" 1}")]
        [InlineData("{\"a\":1 \"b\":2}")]
        [InlineData("[1]]")]
        [InlineData("nul")]
        [InlineData("truex")]
        [InlineData("// chú thích\n{}")]
        [InlineData("{'a':1}")]
        [InlineData("\u00A0{}")]
        public void BrokenInput_IsRejected_WithJsonParseException_Only(string text)
        {
            Assert.False(JsonParser.TryParse(text, out JsonValue value));
            Assert.True(value.IsMissing);
            Assert.Throws<JsonParseException>(() => JsonParser.Parse(text));
        }

        [Fact]
        public void LengthLimit_IsEnforced()
        {
            string text = "[\"" + new string('x', 100) + "\"]";
            Assert.True(JsonParser.TryParse(text, text.Length, out _));
            Assert.False(JsonParser.TryParse(text, text.Length - 1, out _));
            Assert.Throws<JsonParseException>(() => JsonParser.Parse(text, 10));
            Assert.True(JsonParser.DefaultMaxLength >= 16 * 1024 * 1024);
        }

        [Fact]
        public void RandomGarbage_NeverThrowsAnythingElse()
        {
            // Mẩu JSON thật bị cắt ở mọi vị trí, và mỗi ký tự bị thay bằng ký tự lạ: chỉ được trả false, không ném lỗi khác.
            string sample = "{\"type\":\"stream_event\",\"event\":{\"delta\":{\"type\":\"text_delta\",\"text\":\"Tường \\\"200\\\" mm \\ud83d\\ude00\"}},"
                + "\"n\":[1,-2.5e3,true,false,null],\"session_id\":\"s-1\"}";
            Assert.True(JsonParser.TryParse(sample, out _));
            for (int cut = 0; cut < sample.Length; cut++)
            {
                Assert.False(JsonParser.TryParse(sample.Substring(0, cut), out _));
            }

            char[] junk = { '"', '\\', '{', '}', '[', ']', ',', ':', '\0', '\u001f', '\ud800', 'e', '-', '.' };
            for (int i = 0; i < sample.Length; i++)
            {
                foreach (char c in junk)
                {
                    string mutated = sample.Substring(0, i) + c + sample.Substring(i + 1);
                    JsonParser.TryParse(mutated, out _);
                }
            }
        }
    }
}
