using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Bước khép K2 (đợt nâng cấp 1): thu gọn kết quả lệnh ghi quá <see cref="ToolLimits.MaxResultChars"/> mà vẫn là JSON hợp lệ.
    /// Trước đây <c>ToolService.Limit</c> cắt chuỗi JSON giữa chừng (Claude nhận JSON hỏng dù lệnh đã chạy xong). Nay: cắt dần
    /// danh sách dài nhất (giữ các mục đầu), rồi nếu vẫn dài thì rút chuỗi dài nhất; kết quả thêm khoá <c>result_cut</c> nói rõ
    /// danh sách nào bị cắt (đã hiện bao nhiêu / tổng bao nhiêu) và lệnh đã chạy xong. Không thu gọn được nữa thì trả một object
    /// nhỏ chỉ có <c>result_cut</c>. Lệnh đọc không dùng lối này: lệnh đọc quá trần vẫn báo lỗi để Claude gọi lại với bộ lọc /
    /// trang nhỏ hơn.
    /// </summary>
    public static class ResultFit
    {
        /// <summary>Tên khoá ghi chú thêm vào kết quả đã thu gọn.</summary>
        public const string CutKey = "result_cut";

        /// <summary>Số danh sách bị cắt liệt kê trong ghi chú (số kỹ thuật, khách không thấy).</summary>
        private const int MaxListedCuts = 10;

        /// <summary>Chỗ để dành cho ghi chú (số kỹ thuật, khách không thấy).</summary>
        private const int NoteReserveChars = 2000;

        /// <summary>Chuỗi rút gọn không ngắn hơn chừng này ký tự (số kỹ thuật).</summary>
        private const int MinStringChars = 200;

        /// <summary>Số vòng thu gọn tối đa (mỗi vòng cắt đôi một danh sách hoặc một chuỗi; số kỹ thuật).</summary>
        private const int MaxRounds = 2000;

        /// <summary>Kết quả có độ dài JSON không quá <paramref name="maxChars"/>; nguyên kết quả nếu đã vừa.</summary>
        public static JsonValue Fit(JsonValue result, int maxChars)
        {
            if (result == null)
            {
                throw new ArgumentNullException(nameof(result));
            }

            int originalLength = result.ToJson().Length;
            if (originalLength <= maxChars)
            {
                return result;
            }

            JsonValue current = result.Kind == JsonKind.Object ? result : JsonValue.NewObject().Add("result", result);
            var totals = new Dictionary<string, int>(StringComparer.Ordinal);
            var shown = new Dictionary<string, int>(StringComparer.Ordinal);
            var order = new List<string>();
            int shortenedStrings = 0;
            int budget = maxChars - NoteReserveChars;
            long size;
            for (int round = 0; round < MaxRounds && budget > 0 && (size = Size(current)) > budget; round++)
            {
                List<object>? array = Largest(current, JsonKind.Array, new List<object>(), out int arraySize);
                if (array != null)
                {
                    JsonValue target = At(current, array);
                    string path = PathText(array);

                    // Giữ phần đầu vừa đủ bù phần thừa (theo tỉ lệ độ dài), và ít nhất cắt đôi để vòng lặp luôn tiến.
                    long excess = size - budget;
                    long fitting = arraySize <= 0 ? 0 : (long)target.Count * Math.Max(0, arraySize - excess) / arraySize;
                    int keep = (int)Math.Min(target.Count / 2, fitting);
                    if (!totals.ContainsKey(path))
                    {
                        totals[path] = target.Count;
                        order.Add(path);
                    }

                    shown[path] = keep;
                    current = Replace(current, array, 0, Truncate(target, keep));
                    continue;
                }

                List<object>? text = Largest(current, JsonKind.String, new List<object>(), out int length);
                if (text == null || length <= MinStringChars)
                {
                    break;
                }

                string value = At(current, text).AsString ?? string.Empty;
                int cut = Math.Max(MinStringChars, value.Length / 2);
                shortenedStrings++;
                current = Replace(current, text, 0, JsonValue.From(value.Substring(0, cut) + "… [shortened]"));
            }

            JsonValue fitted = current.Kind == JsonKind.Object ? Copy(current) : JsonValue.NewObject().Add("result", current);
            fitted.Add(CutKey, Note(originalLength, order, totals, shown, shortenedStrings));
            if (fitted.ToJson().Length <= maxChars)
            {
                return fitted;
            }

            // Không thu gọn được (vd rất nhiều khoá): chỉ gửi ghi chú, vẫn là JSON hợp lệ.
            return JsonValue.NewObject().Add(CutKey, Note(originalLength, new List<string>(), totals, shown, shortenedStrings));
        }

        private static JsonValue Note(int originalLength, List<string> order, Dictionary<string, int> totals, Dictionary<string, int> shown, int shortenedStrings)
        {
            JsonValue lists = JsonValue.NewArray();
            foreach (string path in order.Take(MaxListedCuts))
            {
                lists.Append(JsonValue.NewObject()
                    .Add("list", path)
                    .Add("shown", shown[path])
                    .Add("total", totals[path]));
            }

            var note = new StringBuilder();
            note.Append("The result was too long (").Append(originalLength.ToString(CultureInfo.InvariantCulture))
                .Append(" characters) and was shortened to stay valid JSON under ").Append(ToolLimits.MaxResultChars.ToString(CultureInfo.InvariantCulture))
                .Append(" characters: long lists keep only their first items");
            if (shortenedStrings > 0)
            {
                note.Append(" and ").Append(shortenedStrings.ToString(CultureInfo.InvariantCulture)).Append(" long text(s) were shortened");
            }

            note.Append(". The command itself completed successfully and everything was done; use a read command (e.g. list_elements) to see the model.");
            JsonValue result = JsonValue.NewObject().Add("note", note.ToString());
            if (order.Count > 0)
            {
                result.Add("lists", lists);
                if (order.Count > MaxListedCuts)
                {
                    result.Add("more_lists_cut", order.Count - MaxListedCuts);
                }
            }

            return result;
        }

        /// <summary>Độ dài JSON của một giá trị (không ghi ra chuỗi cả cây).</summary>
        private static long Size(JsonValue value)
        {
            switch (value.Kind)
            {
                case JsonKind.Array:
                    long arraySize = 2 + Math.Max(0, value.Count - 1);
                    foreach (JsonValue item in value.Items)
                    {
                        arraySize += Size(item);
                    }

                    return arraySize;
                case JsonKind.Object:
                    long objectSize = 2 + Math.Max(0, value.Count - 1);
                    foreach (KeyValuePair<string, JsonValue> property in value.Properties)
                    {
                        objectSize += JsonValue.From(property.Key).ToJson().Length + 1 + Size(property.Value);
                    }

                    return objectSize;
                default:
                    return value.ToJson().Length;
            }
        }

        /// <summary>Đường tới mảng (hoặc chuỗi) dài nhất còn cắt được; null nếu không có.</summary>
        private static List<object>? Largest(JsonValue value, JsonKind kind, List<object> path, out int length)
        {
            List<object>? best = null;
            long bestSize = 0;
            Walk(value, kind, path, ref best, ref bestSize);
            length = (int)Math.Min(int.MaxValue, bestSize);
            return best;
        }

        private static void Walk(JsonValue value, JsonKind kind, List<object> path, ref List<object>? best, ref long bestSize)
        {
            if (value.Kind == kind)
            {
                bool usable = kind == JsonKind.Array ? value.Count > 0 : (value.AsString ?? string.Empty).Length > MinStringChars;
                long size = kind == JsonKind.Array ? Size(value) : (value.AsString ?? string.Empty).Length;
                if (usable && size > bestSize && !(path.Count == 1 && Equals(path[0], CutKey)))
                {
                    best = new List<object>(path);
                    bestSize = size;
                }
            }

            if (value.Kind == JsonKind.Array)
            {
                for (int i = 0; i < value.Count; i++)
                {
                    path.Add(i);
                    Walk(value[i], kind, path, ref best, ref bestSize);
                    path.RemoveAt(path.Count - 1);
                }
            }
            else if (value.Kind == JsonKind.Object)
            {
                foreach (KeyValuePair<string, JsonValue> property in value.Properties)
                {
                    path.Add(property.Key);
                    Walk(property.Value, kind, path, ref best, ref bestSize);
                    path.RemoveAt(path.Count - 1);
                }
            }
        }

        private static JsonValue At(JsonValue value, List<object> path)
        {
            foreach (object step in path)
            {
                value = step is int index ? value[index] : value[(string)step];
            }

            return value;
        }

        /// <summary>Bản sao của <paramref name="value"/> với giá trị ở <paramref name="path"/> thay bằng <paramref name="replacement"/>.</summary>
        private static JsonValue Replace(JsonValue value, List<object> path, int depth, JsonValue replacement)
        {
            if (depth == path.Count)
            {
                return replacement;
            }

            object step = path[depth];
            if (value.Kind == JsonKind.Array)
            {
                JsonValue array = JsonValue.NewArray();
                for (int i = 0; i < value.Count; i++)
                {
                    array.Append(step is int index && index == i ? Replace(value[i], path, depth + 1, replacement) : value[i]);
                }

                return array;
            }

            JsonValue copy = JsonValue.NewObject();
            foreach (KeyValuePair<string, JsonValue> property in value.Properties)
            {
                copy.Add(property.Key, step is string key && key == property.Key ? Replace(property.Value, path, depth + 1, replacement) : property.Value);
            }

            return copy;
        }

        private static JsonValue Truncate(JsonValue array, int keep)
        {
            JsonValue result = JsonValue.NewArray();
            for (int i = 0; i < keep && i < array.Count; i++)
            {
                result.Append(array[i]);
            }

            return result;
        }

        private static JsonValue Copy(JsonValue value)
        {
            JsonValue copy = JsonValue.NewObject();
            foreach (KeyValuePair<string, JsonValue> property in value.Properties)
            {
                copy.Add(property.Key, property.Value);
            }

            return copy;
        }

        private static string PathText(List<object> path)
        {
            var builder = new StringBuilder();
            foreach (object step in path)
            {
                if (step is int index)
                {
                    builder.Append('[').Append(index.ToString(CultureInfo.InvariantCulture)).Append(']');
                }
                else
                {
                    if (builder.Length > 0)
                    {
                        builder.Append('.');
                    }

                    builder.Append(OneLineText.Flatten((string)step));
                }
            }

            return builder.Length == 0 ? "(result)" : builder.ToString();
        }
    }
}
