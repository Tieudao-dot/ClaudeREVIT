using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Một tham chiếu tới kết quả của bước trước trong <c>run_steps</c>: CHUỖI ĐÚNG MỘT GIÁ TRỊ dạng <c>"$tên.ids[0]"</c>, <c>"$tên.ids"</c>
    /// hoặc <c>"$tên.result.walls[0].id"</c>. Không có biểu thức, phép tính, hàm hay mã: chỉ đi theo đường dẫn khoá / số thứ tự. Chuỗi bắt đầu
    /// bằng <c>$$</c> là chữ thường "$…" (bỏ một dấu <c>$</c>).
    /// </summary>
    internal sealed class StepReference
    {
        /// <summary>Tên bước (đặt bằng <c>as</c>, hoặc <c>step&lt;số&gt;</c>).</summary>
        public string Step { get; }

        /// <summary>true = <c>ids</c> (danh sách id phần tử bước đã tạo); false = <c>result</c> (kết quả đầy đủ của lệnh).</summary>
        public bool IsIds { get; }

        /// <summary>Các đoạn đường dẫn sau gốc: khoá (chuỗi) hoặc số thứ tự.</summary>
        public IReadOnlyList<object> Path { get; }

        public StepReference(string step, bool isIds, IReadOnlyList<object> path)
        {
            Step = step;
            IsIds = isIds;
            Path = path;
        }

        public override string ToString() => "$" + Step + (IsIds ? ".ids" : ".result") + string.Concat(Path.Select(p => p is int i ? "[" + i.ToString(CultureInfo.InvariantCulture) + "]" : "." + p));
    }

    /// <summary>Đọc tham chiếu bước, tìm chúng trong tham số một bước, và thay bằng giá trị thật khi chạy.</summary>
    internal static class StepReferences
    {
        private static readonly Regex Whole = new Regex(@"\A\$([a-z][a-z0-9_]*)\.(ids|result)((?:\.[A-Za-z_][A-Za-z0-9_]*|\[[0-9]+\])*)\z", RegexOptions.CultureInvariant);

        private static readonly Regex Segment = new Regex(@"\.([A-Za-z_][A-Za-z0-9_]*)|\[([0-9]+)\]", RegexOptions.CultureInvariant);

        /// <summary>Tên bước hợp lệ: chữ thường, số, gạch dưới; bắt đầu bằng chữ; tối đa <see cref="ToolLimits.MaxStepNameChars"/> ký tự.</summary>
        public static bool IsValidName(string? name) =>
            !string.IsNullOrEmpty(name) && name!.Length <= ToolLimits.MaxStepNameChars && Regex.IsMatch(name, @"\A[a-z][a-z0-9_]*\z", RegexOptions.CultureInvariant);

        /// <summary>
        /// <paramref name="text"/> không bắt đầu bằng <c>$</c> thì không phải tham chiếu (trả false, <paramref name="error"/> null). Bắt đầu
        /// bằng <c>$$</c> cũng không phải. Bắt đầu bằng <c>$</c> mà sai dạng thì trả false kèm <paramref name="error"/>.
        /// </summary>
        public static bool TryParse(string text, out StepReference? reference, out string? error)
        {
            reference = null;
            error = null;
            if (text.Length == 0 || text[0] != '$' || text.StartsWith("$$", StringComparison.Ordinal))
            {
                return false;
            }

            Match match = Whole.Match(text);
            if (!match.Success)
            {
                error = "\"" + Shorten(text) + "\" is not a valid step reference. Use \"$<step name>.ids[0]\", \"$<step name>.ids\" or \"$<step name>.result.<key>[<index>]…\" (a string that is only the reference), or \"$$…\" for a text that really starts with a dollar sign.";
                return false;
            }

            bool isIds = match.Groups[2].Value == "ids";
            var path = new List<object>();
            foreach (Match segment in Segment.Matches(match.Groups[3].Value))
            {
                if (segment.Groups[1].Success)
                {
                    path.Add(segment.Groups[1].Value);
                }
                else if (int.TryParse(segment.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int index) && index <= ToolLimits.MaxRefIndex)
                {
                    path.Add(index);
                }
                else
                {
                    error = "\"" + Shorten(text) + "\": the index is larger than " + ToolLimits.MaxRefIndex.ToString(CultureInfo.InvariantCulture) + ".";
                    return false;
                }
            }

            if (path.Count > ToolLimits.MaxRefSegments)
            {
                error = "\"" + Shorten(text) + "\": a reference may have at most " + ToolLimits.MaxRefSegments.ToString(CultureInfo.InvariantCulture) + " path segments.";
                return false;
            }

            if (isIds && (path.Count > 1 || (path.Count == 1 && !(path[0] is int))))
            {
                error = "\"" + Shorten(text) + "\": after \"ids\" only one index is allowed, for example \"$" + match.Groups[1].Value + ".ids[0]\".";
                return false;
            }

            reference = new StepReference(match.Groups[1].Value, isIds, path);
            return true;
        }

        /// <summary>
        /// Mọi tham chiếu trong <paramref name="args"/> (mọi chuỗi giá trị, ở mọi độ sâu; tên khoá không bao giờ là tham chiếu). Chuỗi bắt đầu bằng
        /// <c>$</c> mà sai dạng thì ném <see cref="ToolException"/> nêu đường dẫn tới chuỗi đó.
        /// </summary>
        public static List<StepReference> Find(JsonValue args, string path)
        {
            var found = new List<StepReference>();
            Walk(args, path, found);
            return found;
        }

        private static void Walk(JsonValue value, string path, List<StepReference> found)
        {
            switch (value.Kind)
            {
                case JsonKind.String:
                    if (TryParse(value.AsString!, out StepReference? reference, out string? error))
                    {
                        found.Add(reference!);
                    }
                    else if (error != null)
                    {
                        throw new ToolException(path + ": " + error);
                    }

                    break;
                case JsonKind.Array:
                    for (int i = 0; i < value.Items.Count; i++)
                    {
                        Walk(value.Items[i], path + "[" + i.ToString(CultureInfo.InvariantCulture) + "]", found);
                    }

                    break;
                case JsonKind.Object:
                    foreach (KeyValuePair<string, JsonValue> pair in value.Properties)
                    {
                        Walk(pair.Value, path + "." + pair.Key, found);
                    }

                    break;
            }
        }

        /// <summary>
        /// Bản sao của <paramref name="args"/> với mỗi tham chiếu thay bằng giá trị thật lấy từ <paramref name="outputs"/>; chuỗi <c>$$…</c> thành
        /// <c>$…</c>. Tham chiếu không tìm thấy giá trị thì ném <see cref="ToolException"/> nêu đường dẫn và lý do.
        /// </summary>
        public static JsonValue Resolve(JsonValue args, string path, IReadOnlyDictionary<string, StepOutput> outputs)
        {
            switch (args.Kind)
            {
                case JsonKind.String:
                    string text = args.AsString!;
                    if (TryParse(text, out StepReference? reference, out string? error))
                    {
                        return Lookup(reference!, path, outputs);
                    }

                    if (error != null)
                    {
                        throw new ToolException(path + ": " + error);
                    }

                    return text.StartsWith("$$", StringComparison.Ordinal) ? JsonValue.From(text.Substring(1)) : args;
                case JsonKind.Array:
                    JsonValue array = JsonValue.NewArray();
                    for (int i = 0; i < args.Items.Count; i++)
                    {
                        array.Append(Resolve(args.Items[i], path + "[" + i.ToString(CultureInfo.InvariantCulture) + "]", outputs));
                    }

                    return array;
                case JsonKind.Object:
                    JsonValue obj = JsonValue.NewObject();
                    foreach (KeyValuePair<string, JsonValue> pair in args.Properties)
                    {
                        obj.Add(pair.Key, Resolve(pair.Value, path + "." + pair.Key, outputs));
                    }

                    return obj;
                default:
                    return args;
            }
        }

        private static JsonValue Lookup(StepReference reference, string path, IReadOnlyDictionary<string, StepOutput> outputs)
        {
            if (!outputs.TryGetValue(reference.Step, out StepOutput? output))
            {
                throw new ToolException(path + ": " + reference + " refers to step \"" + reference.Step + "\", which has not run yet or does not exist.");
            }

            if (reference.IsIds)
            {
                if (reference.Path.Count == 0)
                {
                    JsonValue all = JsonValue.NewArray();
                    foreach (long id in output.Ids)
                    {
                        all.Append(JsonValue.From(id));
                    }

                    return all;
                }

                int index = (int)reference.Path[0];
                if (index >= output.Ids.Count)
                {
                    throw new ToolException(path + ": " + reference + " has no value: step \"" + reference.Step + "\" produced only "
                        + output.Ids.Count.ToString(CultureInfo.InvariantCulture) + " element id(s).");
                }

                return JsonValue.From(output.Ids[index]);
            }

            JsonValue current = output.Result;
            foreach (object segment in reference.Path)
            {
                current = segment is int index ? current[index] : current[(string)segment];
                if (current.IsMissing)
                {
                    throw new ToolException(path + ": " + reference + " has no value: the result of step \"" + reference.Step
                        + "\" does not contain that path.");
                }
            }

            if (current.IsNull)
            {
                throw new ToolException(path + ": " + reference + " is null.");
            }

            return current;
        }

        private static string Shorten(string text) => text.Length <= 60 ? text : text.Substring(0, 60) + "…";

        /// <summary>
        /// Id phần tử trong kết quả một lệnh, theo thứ tự xuất hiện: mọi thuộc tính tên đúng <c>id</c> là số nguyên và mọi mảng tên <c>ids</c> gồm
        /// số nguyên, ở độ sâu tối đa <see cref="ToolLimits.MaxRefSegments"/>. Tối đa <see cref="ToolLimits.MaxStepIdsKept"/> id.
        /// </summary>
        public static List<long> ExtractIds(JsonValue result)
        {
            var ids = new List<long>();
            CollectIds(result, 0, ids);
            return ids;
        }

        private static void CollectIds(JsonValue value, int depth, List<long> ids)
        {
            if (depth > ToolLimits.MaxRefSegments || ids.Count >= ToolLimits.MaxStepIdsKept)
            {
                return;
            }

            if (value.Kind == JsonKind.Array)
            {
                foreach (JsonValue item in value.Items)
                {
                    CollectIds(item, depth + 1, ids);
                }

                return;
            }

            if (value.Kind != JsonKind.Object)
            {
                return;
            }

            foreach (KeyValuePair<string, JsonValue> pair in value.Properties)
            {
                if (ids.Count >= ToolLimits.MaxStepIdsKept)
                {
                    return;
                }

                if (pair.Key == "id" && pair.Value.Kind == JsonKind.Number && pair.Value.AsInt64.HasValue)
                {
                    ids.Add(pair.Value.AsInt64!.Value);
                }
                else if (pair.Key == "ids" && pair.Value.Kind == JsonKind.Array)
                {
                    foreach (JsonValue item in pair.Value.Items)
                    {
                        if (item.Kind == JsonKind.Number && item.AsInt64.HasValue && ids.Count < ToolLimits.MaxStepIdsKept)
                        {
                            ids.Add(item.AsInt64!.Value);
                        }
                    }
                }
                else
                {
                    CollectIds(pair.Value, depth + 1, ids);
                }
            }
        }
    }

    /// <summary>Kết quả một bước đã chạy, để bước sau tham chiếu.</summary>
    internal sealed class StepOutput
    {
        public StepOutput(JsonValue result, IReadOnlyList<long> ids)
        {
            Result = result;
            Ids = ids;
        }

        /// <summary>Kết quả đầy đủ của lệnh (JSON như khi gọi riêng).</summary>
        public JsonValue Result { get; }

        /// <summary>Id phần tử trong kết quả (<see cref="StepReferences.ExtractIds"/>).</summary>
        public IReadOnlyList<long> Ids { get; }
    }
}
