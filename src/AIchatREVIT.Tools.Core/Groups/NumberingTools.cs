using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M1: tự đánh số phòng (số phòng), cửa đi, cửa sổ (Mark). Đăng ký ở <see cref="ToolGroups"/>
    /// (<c>// m1</c>).
    /// <list type="bullet">
    /// <item>Thứ tự theo điểm đặt trên mặt bằng (<see cref="Numbering.Order"/>): theo hàng, theo cột, hay theo thứ tự id đưa vào.</item>
    /// <item>Cửa đi / cửa sổ phải nói rõ kiểu (Đ6): số chạy (<c>sequence</c>) hoặc theo phòng (<c>by_room</c>: số phòng + A, B…;
    /// phòng "To Room", không có thì "From Room", theo giai đoạn cuối của dự án). Cửa không thuộc phòng nào thì bỏ, liệt kê.</item>
    /// <item>Số mới trùng số của phần tử cùng nhóm không được đánh lại lần này thì từ chối cả lệnh (Đ7).</item>
    /// <item>Phòng chưa đặt (không có vị trí) bỏ, liệt kê. Phần tử giữ nguyên số không tính vào số phần tử khai cho cổng.</item>
    /// </list>
    /// </summary>
    internal static class NumberingTools
    {
        public const string RenumberElements = "renumber_elements";

        /// <summary>Khoảng chữ dành cho phần đầu / cuối của kết quả (số kỹ thuật).</summary>
        private const int ResultReserveChars = 2000;

        private static readonly M1Category[] Targets = { M1Category.Room, M1Category.Door, M1Category.Window };

        public static readonly IToolGroup Group = new ToolGroup(
            "m1-numbering",
            new ToolEntry(RenumberElements, "Đánh số lại", Renumber));

        private static ToolSpec Renumber()
        {
            ObjectSchema schema = new ObjectSchema()
                .Required("element_ids", new ArraySchema("Ids from find_elements.", Schema.ElementId("Id."), 1, ToolLimits.MaxRenumberElements))
                .Optional("mode", new StringSchema("Required for door / window.", allowed: Numbering.Modes))
                .Optional("order", new StringSchema("rows: top to bottom.", allowed: Numbering.Orders, defaultValue: ToolDefaults.NumberingOrder))
                .Optional("prefix", new StringSchema("Text before.", 1, ToolLimits.MaxNumberChars))
                .Optional("suffix", new StringSchema("Text after.", 1, ToolLimits.MaxNumberChars))
                .Optional("start", new NumberSchema("First number.", 0, ToolLimits.MaxNumberingStart, integer: true, defaultValue: ToolDefaults.NumberingStart))
                .Optional("step", new NumberSchema("Step.", 1, ToolLimits.MaxNumberingStep, integer: true, defaultValue: ToolDefaults.NumberingStep))
                .Optional("digits", new NumberSchema("Min digits (pads 0).", 1, ToolLimits.MaxNumberingDigits, integer: true, defaultValue: ToolDefaults.NumberingDigits));
            return new ToolSpec(
                RenumberElements,
                "Renumber rooms (Number) or doors / windows (Mark), all of one category, by plan position, one undo step. Doors / windows "
                + "need mode (ask the user): sequence, or by_room (room number + A, B; doors in no room skipped). Fails if a new number is "
                + "used outside the set.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    List<long> ids = args["element_ids"].Items.Select(v => v.AsInt64 ?? 0).ToList();
                    string? givenMode = Args.Str(args, "mode");
                    string order = Args.Str(args, "order") ?? ToolDefaults.NumberingOrder;
                    if (givenMode == Numbering.ByRoom && (Args.Has(args, "start") || Args.Has(args, "step") || Args.Has(args, "digits")))
                    {
                        throw new ToolException("Invalid arguments: start, step and digits are for mode \"sequence\"; by_room uses the room number and letters. "
                            + "Nothing was changed.");
                    }

                    string prefix = Affix(args, "prefix");
                    string suffix = Affix(args, "suffix");
                    int start = Args.Int(args, "start", ToolDefaults.NumberingStart);
                    int step = Args.Int(args, "step", ToolDefaults.NumberingStep);
                    int digits = Args.Int(args, "digits", ToolDefaults.NumberingDigits);
                    return context =>
                    {
                        string[] none = new string[0];
                        List<M1Element> elements = ElementFilter.ByIds(context, ids, none, Targets);
                        List<M1Category> kinds = elements.Select(e => e.Kind!.Value).Distinct().ToList();
                        if (kinds.Count > 1)
                        {
                            throw new ToolException("Invalid arguments: element_ids mixes " + string.Join(", ", kinds.Select(k => ElementFilter.NameOf(k).Name + "s"))
                                + ". Renumber one category per call (rooms, doors or windows). Nothing was changed.");
                        }

                        ElementFilter.CategoryName category = ElementFilter.NameOf(kinds[0]);
                        bool room = category.Category == M1Category.Room;
                        string mode = Mode(category, givenMode);
                        ElementFilter.RefuseGrouped(elements);

                        // Bỏ (và liệt kê) phần tử không xếp được: phòng chưa đặt; cửa không thuộc phòng nào khi đánh theo phòng.
                        var skipped = new List<KeyValuePair<M1Element, string>>();
                        var usable = new List<M1Element>();
                        foreach (M1Element element in elements)
                        {
                            if (element.Point == null && (room || order != Numbering.AsListed))
                            {
                                skipped.Add(new KeyValuePair<M1Element, string>(element, room ? "room is not placed" : "has no location"));
                            }
                            else if (mode == Numbering.ByRoom && string.IsNullOrWhiteSpace(element.RoomNumber))
                            {
                                skipped.Add(new KeyValuePair<M1Element, string>(element, "not in a room (To Room and From Room are empty)"));
                            }
                            else
                            {
                                usable.Add(element);
                            }
                        }

                        if (usable.Count == 0)
                        {
                            throw new ToolException("None of the " + BulkText.Count(elements.Count) + " " + category.Name + "s can be numbered: "
                                + SkippedText(skipped) + ". Nothing was changed.");
                        }

                        List<M1Element> ordered = Numbering.Order(usable, order, context.Units.Mm(ToolLimits.RowToleranceMm));
                        List<string> numbers = mode == Numbering.ByRoom
                            ? Numbering.ByRoomNumbers(ordered, prefix, suffix)
                            : Numbering.SequenceNumbers(ordered.Count, prefix, suffix, start, step, digits);
                        string? tooLong = numbers.FirstOrDefault(n => n.Length > ToolLimits.MaxNumberChars);
                        if (tooLong != null)
                        {
                            throw new ToolException("The new number " + BulkText.Quote(tooLong) + " is longer than " + BulkText.Count(ToolLimits.MaxNumberChars)
                                + " characters. Use a shorter prefix or suffix, or fewer digits. Nothing was changed.");
                        }

                        // Hai phần tử trong tập cùng một số mới (chỉ gặp với by_room, vd phòng "1" có 27 cửa và phòng "1A": cả hai ra
                        // "1AA"): từ chối như Đ7, không tạo số trùng (bước test M1).
                        List<KeyValuePair<string, long>> twice = Numbering.Repeated(numbers, ordered);
                        if (twice.Count > 0)
                        {
                            throw new ToolException("These new numbers would be given to more than one " + category.Name + ": "
                                + string.Join(", ", twice.Take(ToolLimits.MaxIdsInBulkError).Select(c => BulkText.Quote(c.Key) + " (id " + Id(c.Value) + ")"))
                                + (twice.Count > ToolLimits.MaxIdsInBulkError ? " and " + BulkText.Count(twice.Count - ToolLimits.MaxIdsInBulkError) + " more" : string.Empty)
                                + ". Nothing was changed. Use mode \"sequence\", or ask the user to renumber those rooms first.");
                        }

                        // Đ7: số mới trùng số đang có của phần tử cùng nhóm không được đánh lại lần này (kể cả phần tử bị bỏ) thì từ chối.
                        var numbered = new HashSet<long>(ordered.Select(e => e.Id));
                        List<M1Element> others = context.Backend.M1ListElements(category.Category, none).Where(e => !numbered.Contains(e.Id)).ToList();
                        List<KeyValuePair<string, long>> conflicts = Numbering.Conflicts(numbers, others);
                        if (conflicts.Count > 0)
                        {
                            throw new ToolException("These new numbers are already used by other " + category.Name + "s that are not being renumbered: "
                                + string.Join(", ", conflicts.Take(ToolLimits.MaxIdsInBulkError).Select(c => BulkText.Quote(c.Key) + " (id " + Id(c.Value) + ")"))
                                + (conflicts.Count > ToolLimits.MaxIdsInBulkError ? " and " + BulkText.Count(conflicts.Count - ToolLimits.MaxIdsInBulkError) + " more" : string.Empty)
                                + ". Nothing was changed. Tell the user and ask how to proceed (another start or prefix, or renumber those too).");
                        }

                        var changes = new List<KeyValuePair<M1Element, string>>();
                        for (int i = 0; i < ordered.Count; i++)
                        {
                            if (!string.Equals((ordered[i].Number ?? string.Empty).Trim(), numbers[i], StringComparison.Ordinal))
                            {
                                changes.Add(new KeyValuePair<M1Element, string>(ordered[i], numbers[i]));
                            }
                        }

                        JsonValue body = JsonValue.NewObject();
                        WriteOutcome<List<string>>? outcome = null;
                        if (changes.Count > 0)
                        {
                            string range = BulkText.ForQuestion(changes[0].Value) + (changes.Count > 1 ? " … " + BulkText.ForQuestion(changes[changes.Count - 1].Value) : string.Empty);
                            var intent = new WriteIntent(RenumberElements, changes.Count, false,
                                "Đánh số lại " + BulkText.Count(changes.Count) + " " + category.Vietnamese + ": " + range + ".",
                                null,
                                changes.Select(c => c.Key.Id).ToList());
                            outcome = context.Write(intent, writer => changes.Select(c => writer.M1SetNumber(c.Key.Id, c.Value)).ToList());
                        }

                        JsonValue table = JsonValue.NewArray();
                        int length = 0;
                        for (int i = 0; i < changes.Count; i++)
                        {
                            JsonValue row = JsonValue.NewObject()
                                .Add("id", changes[i].Key.Id)
                                .Add("old", changes[i].Key.Number ?? string.Empty)
                                .Add("new", outcome!.Value[i]);
                            length += row.ToJson().Length + 1;
                            if (length > ToolLimits.MaxResultChars - ResultReserveChars)
                            {
                                break;
                            }

                            table.Append(row);
                        }

                        body.Add("renumbered", changes.Count)
                            .Add("unchanged", ordered.Count - changes.Count)
                            .Add("mode", mode)
                            .Add("order", order)
                            .Add("numbers", table);
                        if (table.Count < changes.Count)
                        {
                            body.Add("note", BulkText.Count(changes.Count - table.Count) + " more renumbered elements are not listed; read them with find_elements.");
                        }

                        if (skipped.Count > 0)
                        {
                            body.Add("skipped", SkippedText(skipped));
                        }

                        return changes.Count > 0 ? DrawTools.Result(RenumberElements, outcome!.Warnings, body) : body.Add("warnings", JsonValue.NewArray());
                    };
                });
        }

        /// <summary>Kiểu đánh số: cửa đi / cửa sổ phải nói rõ (Đ6); phòng chỉ có số chạy.</summary>
        private static string Mode(ElementFilter.CategoryName category, string? mode)
        {
            if (category.Category == M1Category.Room)
            {
                if (mode == Numbering.ByRoom)
                {
                    throw new ToolException("Invalid arguments: mode \"by_room\" is for doors and windows; rooms use \"sequence\". Nothing was changed.");
                }

                return Numbering.Sequence;
            }

            return mode ?? throw new ToolException("Invalid arguments: mode is required for " + category.Name + "s. Ask the user which numbering they want: "
                + "\"sequence\" (for example D01, D02...) or \"by_room\" (for example 101A, 101B). Nothing was changed.");
        }

        /// <summary>
        /// Tiền tố / hậu tố: không được có ký tự xuống dòng, ký tự điều khiển hay ký tự định dạng vô hình (Mark và số phòng là một dòng;
        /// ký tự đảo chiều chữ làm "D01" hiện thành "10D" trên bản vẽ).
        /// </summary>
        private static string Affix(JsonValue args, string key)
        {
            string? text = args[key].AsString;
            if (text == null)
            {
                return string.Empty;
            }

            if (BulkText.HasControl(text))
            {
                throw new ToolException("Invalid arguments: " + key + " must not contain line breaks, control characters or invisible formatting characters "
                    + "(such as U+202E or U+200B). Nothing was changed.");
            }

            return text;
        }

        private static string SkippedText(IReadOnlyList<KeyValuePair<M1Element, string>> skipped) =>
            string.Join("; ", skipped.GroupBy(s => s.Value, StringComparer.Ordinal)
                .Select(g => g.Key + ": " + BulkText.IdList(g.Select(s => s.Key.Id))));

        private static string Id(long id) => id.ToString(CultureInfo.InvariantCulture);
    }
}
