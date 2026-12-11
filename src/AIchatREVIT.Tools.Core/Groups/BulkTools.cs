using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M1: sửa hàng loạt. Đăng ký ở <see cref="ToolGroups"/> (<c>// m1</c>).
    /// <list type="bullet">
    /// <item><c>find_elements</c> (chỉ đọc): phần tử khớp bộ lọc (<see cref="ElementFilter"/>), tổng số khớp và giá trị các thông số
    /// trong <c>where</c>, và mọi id khớp (tối đa <see cref="ToolLimits.MaxBulkElements"/>) để Claude nói trước với khách "sẽ đổi 35
    /// cửa" rồi đưa đúng các id đó cho lệnh ghi. Ba lệnh ghi của M1 chỉ nhận <c>element_ids</c> (xem <see cref="IdsSchema"/>).</item>
    /// <item><c>change_types</c> (ghi): đổi loại hàng loạt trong một lần gọi Revit (một bước Ctrl+Z).</item>
    /// <item><c>set_parameters_by_filter</c> (ghi): cùng giá trị cho mọi phần tử (chỉ thông số của phần tử; thông số của loại thì
    /// không, Đ8). Kiểm mọi phần tử trước; một phần tử sai thì không sửa gì.</item>
    /// </list>
    /// Hai lệnh ghi khai cho cổng an toàn đúng số phần tử bị đổi và id của chúng (kiểm phần tử workshared); quá 50 thì hỏi, cộng dồn
    /// trong lượt chat. Phần tử trong nhóm (group) bị từ chối trước khi hỏi.
    /// </summary>
    internal static class BulkTools
    {
        public const string FindElements = "find_elements";
        public const string ChangeTypes = "change_types";
        public const string SetParametersByFilter = "set_parameters_by_filter";

        /// <summary>Khoảng chữ dành cho phần đầu / cuối của kết quả (số kỹ thuật, như list_elements).</summary>
        private const int ResultReserveChars = 2000;

        public static readonly IToolGroup Group = new ToolGroup(
            "m1-bulk",
            new ToolEntry(FindElements, "Tìm phần tử", Find),
            new ToolEntry(ChangeTypes, "Đổi loại hàng loạt", Change),
            new ToolEntry(SetParametersByFilter, "Đổi thông số hàng loạt", SetByFilter));

        private static ToolSpec Find()
        {
            ObjectSchema schema = ElementFilter.FilterSchema();
            return new ToolSpec(
                FindElements,
                "Find elements by category, level, type, selection and parameter conditions (mm, degrees, m2; text ignores case). "
                + "Returns the count and all ids for the bulk commands; tell the user the count first.",
                schema,
                writes: false,
                destructive: false,
                prepare: args =>
                {
                    ElementFilter.Spec spec = ElementFilter.ParseSpec(args);
                    return context =>
                    {
                        List<string> names = ElementFilter.ParameterNames(spec);
                        List<M1Element> all = ElementFilter.Select(context, spec, names);
                        JsonValue ids = JsonValue.NewArray();
                        if (all.Count <= ToolLimits.MaxBulkElements)
                        {
                            foreach (M1Element element in all)
                            {
                                ids.Append(JsonValue.From(element.Id));
                            }
                        }

                        JsonValue items = JsonValue.NewArray();
                        int length = ids.ToJson().Length;
                        foreach (M1Element element in all.Take(ToolLimits.DefaultListElements))
                        {
                            JsonValue item = ElementJson(context, element, names);
                            length += item.ToJson().Length + 1;
                            if (length > ToolLimits.MaxResultChars - ResultReserveChars)
                            {
                                break;
                            }

                            items.Append(item);
                        }

                        JsonValue result = JsonValue.NewObject()
                            .Add("category", spec.Category.Name)
                            .Add("total", all.Count)
                            .Add("returned", items.Count)
                            .Add("elements", items);
                        if (all.Count > ToolLimits.MaxBulkElements)
                        {
                            result.Add("ids_note", "More than " + BulkText.Count(ToolLimits.MaxBulkElements) + " elements match, too many for one bulk change: "
                                + "ids are not listed. Narrow the filter (level, type, where).");
                        }
                        else
                        {
                            result.Add("ids", ids);
                        }

                        if (all.Count > items.Count)
                        {
                            result.Add("note", "Details of the first " + BulkText.Count(items.Count) + " only. Narrow the filter (level, type, where) to see "
                                + "the others, or read them with list_elements.");
                        }
                        else if (all.Count == 0)
                        {
                            result.Add("note", "No " + spec.Category.Name + " elements match.");
                        }

                        if (all.Any(e => e.InGroup))
                        {
                            result.Add("groups", BulkText.Count(all.Count(e => e.InGroup)) + " matching elements are inside Revit groups (in_group); bulk commands refuse them.");
                        }

                        return result;
                    };
                });
        }

        private static ToolSpec Change()
        {
            ObjectSchema schema = new ObjectSchema()
                .Required("element_ids", IdsSchema())
                .Required("new_type", Schema.Name("\"Family: Type\" or type name."));
            return new ToolSpec(
                ChangeTypes,
                "Change the type of many elements (ids from find_elements), one undo step. For a type not valid for all of them the "
                + "error lists the valid types.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    List<long> ids = args["element_ids"].Items.Select(v => v.AsInt64 ?? 0).ToList();
                    string wanted = Args.Str(args, "new_type")!;
                    return context =>
                    {
                        List<M1Element> elements = ElementFilter.ByIds(context, ids, new string[0]);
                        ElementFilter.RefuseGrouped(elements);
                        List<long> all = elements.Select(e => e.Id).ToList();
                        M1TypeOption type = FindValidType(context, all, wanted);
                        List<M1Element> changing = elements.Where(e => e.TypeId != type.Id).ToList();
                        string what = What(changing);
                        if (changing.Count == 0)
                        {
                            return JsonValue.NewObject()
                                .Add("changed", 0)
                                .Add("new_type", type.FullName)
                                .Add("note", "All " + BulkText.Count(elements.Count) + " elements already have this type. Nothing was changed.");
                        }

                        List<long> changingIds = changing.Select(e => e.Id).ToList();
                        List<KeyValuePair<string, int>> byOldType = changing.GroupBy(e => e.Name, StringComparer.Ordinal)
                            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
                            .Select(g => new KeyValuePair<string, int>(g.Key, g.Count())).ToList();

                        // Đổi loại cửa làm Revit sửa lỗ cắt trên tường chủ; đổi loại tường làm Revit dựng lại cửa trên tường: kiểm quyền
                        // sửa (workshared) cả các phần tử đó, không cộng vào số phần tử trong hộp hỏi (cùng cách của xoay / dời).
                        List<long> checkedIds = changingIds
                            .Concat(context.Backend.HostObjectsOf(changingIds))
                            .Concat(context.Backend.DescribeElements(changingIds, withDependents: true).SelectMany(e => e?.DependentIds ?? new long[0]))
                            .Distinct().ToList();
                        var intent = new WriteIntent(ChangeTypes, changing.Count, false,
                            "Đổi loại " + what + " sang " + BulkText.ForQuestion(type.FullName) + ".",
                            byOldType.Select(p => "Loại cũ " + BulkText.ForQuestion(p.Key) + ": " + BulkText.Count(p.Value)).ToList(),
                            checkedIds);
                        WriteOutcome<IReadOnlyList<M1Replacement>> outcome = context.Write(intent, writer => writer.M1ChangeTypes(changingIds, type.Id));

                        JsonValue from = JsonValue.NewArray();
                        foreach (KeyValuePair<string, int> pair in byOldType)
                        {
                            from.Append(JsonValue.NewObject().Add("old_type", pair.Key).Add("count", pair.Value));
                        }

                        JsonValue body = JsonValue.NewObject()
                            .Add("changed", changing.Count)
                            .Add("new_type", type.FullName)
                            .Add("from", from);
                        if (elements.Count > changing.Count)
                        {
                            body.Add("already_this_type", elements.Count - changing.Count);
                        }

                        if (outcome.Value.Count > 0)
                        {
                            JsonValue replaced = JsonValue.NewArray();
                            foreach (M1Replacement pair in outcome.Value)
                            {
                                replaced.Append(JsonValue.NewObject().Add("old_id", pair.OldId).Add("new_id", pair.NewId));
                            }

                            body.Add("replaced", replaced).Add("note", "Revit replaced some elements by new ones (new ids above).");
                        }

                        return DrawTools.Result(ChangeTypes, outcome.Warnings, body);
                    };
                });
        }

        private static ToolSpec SetByFilter()
        {
            ObjectSchema change = new ObjectSchema("Change.")
                .Required("parameter", Schema.Name("Parameter."))
                .Required("value", new ScalarSchema("mm, degrees, m2, text or true/false."));
            ObjectSchema schema = new ObjectSchema()
                .Required("element_ids", IdsSchema())
                .Required("changes", new ArraySchema("Changes.", change, 1, ToolLimits.MaxBulkParameterChanges));
            return new ToolSpec(
                SetParametersByFilter,
                "Set instance parameters to the same values on many elements (ids from find_elements), one undo step. All are checked "
                + "first: any error, no change.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    List<long> ids = args["element_ids"].Items.Select(v => v.AsInt64 ?? 0).ToList();
                    List<JsonValue> changes = args["changes"].Items.ToList();
                    List<string> parameters = changes.Select(c => Args.Str(c, "parameter")!).ToList();
                    string? twice = parameters.GroupBy(p => p, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key).FirstOrDefault();
                    if (twice != null)
                    {
                        throw new ToolException("Invalid arguments: changes sets " + BulkText.Quote(twice) + " more than once. Nothing was changed.");
                    }

                    return context =>
                    {
                        List<M1Element> elements = ElementFilter.ByIds(context, ids, parameters);
                        ElementFilter.RefuseGrouped(elements);

                        // Kiểm MỌI phần tử, mọi thông số trước khi mở bước hoàn tác: một chỗ sai thì không sửa gì và nêu đúng chỗ đó.
                        var planned = new List<KeyValuePair<long, List<KeyValuePair<string, ParameterSetting>>>>();
                        foreach (M1Element element in elements)
                        {
                            var settings = new List<KeyValuePair<string, ParameterSetting>>();
                            for (int i = 0; i < changes.Count; i++)
                            {
                                string path = Args.Path("changes", i);
                                M1Parameter parameter = EditableParameter(context, element, parameters[i], path);
                                settings.Add(new KeyValuePair<string, ParameterSetting>(parameter.Name,
                                    ParameterConversion.Convert(parameter.ToInfo(), changes[i]["value"], context.Units, path + ".value (element " + Id(element.Id) + ")")));
                            }

                            planned.Add(new KeyValuePair<long, List<KeyValuePair<string, ParameterSetting>>>(element.Id, settings));
                        }

                        List<long> edited = elements.Select(e => e.Id).ToList();
                        List<string> details = changes.Select((c, i) => BulkText.ForQuestion(parameters[i]) + " = " + BulkText.ForQuestion(Shown(c["value"]))).ToList();
                        var intent = new WriteIntent(SetParametersByFilter, edited.Count, false,
                            "Đặt " + BulkText.Count(changes.Count) + " thông số cho " + What(elements) + ".",
                            details,
                            edited.Concat(context.Backend.HostObjectsOf(edited)).Distinct().ToList());
                        WriteOutcome<List<string>> outcome = context.Write(intent, writer =>
                            context.Steps(planned.SelectMany(p => p.Value.Select(s => (Id: p.Key, Item: s))).ToList(), x => writer.SetParameter(x.Id, x.Item.Key, x.Item.Value)));

                        // Giá trị Revit hiển thị sau khi đặt, gom theo thông số (thường mỗi thông số một giá trị).
                        JsonValue result = JsonValue.NewArray();
                        for (int i = 0; i < changes.Count; i++)
                        {
                            List<string> shown = Enumerable.Range(0, planned.Count).Select(k => outcome.Value[(k * changes.Count) + i])
                                .Distinct(StringComparer.Ordinal).Take(ToolLimits.MaxNamesInBulkError).ToList();
                            result.Append(JsonValue.NewObject()
                                .Add("parameter", planned[0].Value[i].Key)
                                .Add("new_values", JsonValue.ArrayOf(shown)));
                        }

                        return DrawTools.Result(SetParametersByFilter, outcome.Warnings, JsonValue.NewObject()
                            .Add("changed_elements", edited.Count)
                            .Add("changes", result));
                    };
                });
        }

        /// <summary>
        /// Id các phần tử cần sửa (thường lấy từ <c>find_elements</c>, để tập bị sửa đúng là tập khách đã nghe nói tới). Lệnh ghi
        /// không nhận bộ lọc trực tiếp: ba lần chép lược đồ bộ lọc vượt phần <c>tools/list</c> của M1 (Quyết định tự chọn trong
        /// bàn giao M1).
        /// </summary>
        private static ArraySchema IdsSchema() =>
            new ArraySchema("Ids from find_elements.", Schema.ElementId("Id."), 1, ToolLimits.MaxBulkElements);

        /// <summary>Loại đích: phải nằm trong các loại gán được cho CẢ tập (Revit <c>GetValidTypes</c>); sai thì liệt kê loại hợp lệ.</summary>
        private static M1TypeOption FindValidType(ToolContext context, IReadOnlyList<long> ids, string wanted)
        {
            List<M1TypeOption> valid = context.Backend.M1ValidTypes(ids).ToList();
            if (valid.Count == 0)
            {
                throw new ToolException("new_type: these elements cannot share one type (different categories, or elements without a type such as rooms). "
                    + "Change one category at a time. Nothing was changed.");
            }

            List<M1TypeOption> exact = valid.Where(t => ElementFilter.SameText(t.FullName, wanted)).ToList();
            List<M1TypeOption> byName = exact.Count > 0 ? exact : valid.Where(t => ElementFilter.SameText(t.TypeName, wanted)).ToList();
            if (byName.Count == 1)
            {
                return byName[0];
            }

            if (byName.Count > 1)
            {
                throw new ToolException("new_type: " + ToolErrors.Ambiguous("type", BulkText.OneLine(wanted), byName.Select(t => t.FullName)) + " Nothing was changed.");
            }

            throw new ToolException("new_type: " + BulkText.Quote(wanted) + " is not a type these elements can take. Valid types: "
                + BulkText.Names(valid.Select(t => t.FullName).OrderBy(n => n, StringComparer.OrdinalIgnoreCase))
                + ". If the type is missing, ask the user to create or load it in Revit. Nothing was changed.");
        }

        /// <summary>Thông số sửa được của phần tử, hoặc lỗi rõ (không có, của loại, chỉ đọc, trùng tên).</summary>
        private static M1Parameter EditableParameter(ToolContext context, M1Element element, string name, string path)
        {
            if (!element.Parameters.TryGetValue(name, out M1Parameter? parameter))
            {
                M1ParameterNames names = context.Backend.M1ParameterNamesOf(element.Id);
                throw new ToolException(path + ".parameter: element " + Id(element.Id) + " (" + BulkText.OneLine(element.Name) + ") has no instance parameter named "
                    + BulkText.Quote(name) + ". Its instance parameters: " + BulkText.Names(names.Instance)
                    + ". Names follow the language of the user's Revit. Nothing was changed.");
            }

            if (parameter.Source == M1ParameterSource.Type)
            {
                throw new ToolException(path + ".parameter: " + BulkText.Quote(parameter.Name) + " is a type parameter of element " + Id(element.Id)
                    + "; changing it would change every element of that type, which AIchatREVIT does not do in bulk. Use change_types to give the "
                    + "elements another type, or ask the user to edit the type in Revit. Nothing was changed.");
            }

            if (parameter.SameNameCount > 1)
            {
                throw new ToolException(path + ".parameter: element " + Id(element.Id) + " has " + BulkText.Count(parameter.SameNameCount) + " parameters named "
                    + BulkText.Quote(parameter.Name) + " (a shared or project parameter has the same name as another one); AIchatREVIT cannot tell which one "
                    + "to change. Ask the user to rename one of them in Revit. Nothing was changed.");
            }

            if (parameter.Kind == ParameterKind.ElementId)
            {
                // "Không nhận tầng" (kế hoạch M1): thông số trỏ tới phần tử khác (tầng, giai đoạn…) đổi hàng loạt làm phần tử nhảy
                // tầng / đổi giai đoạn; để khách làm trong Revit, hoặc từng phần tử bằng set_parameter.
                throw new ToolException(path + ".parameter: " + BulkText.Quote(parameter.Name) + " points to another element (a level, phase or similar); "
                    + "changing it in bulk can move elements to another level, so set_parameters_by_filter does not change it. Ask the user to do it in "
                    + "Revit, or use set_parameter on single elements. Nothing was changed.");
            }

            if (parameter.IsReadOnly)
            {
                throw new ToolException(path + ".parameter: " + BulkText.Quote(parameter.Name) + " of element " + Id(element.Id)
                    + " is read-only (computed by Revit or controlled by another parameter). Nothing was changed.");
            }

            return parameter;
        }

        private static JsonValue ElementJson(ToolContext context, M1Element element, IReadOnlyList<string> names)
        {
            JsonValue item = JsonValue.NewObject()
                .Add("id", element.Id)
                .Add("name", element.Name);
            if (element.LevelName != null)
            {
                item.Add("level", element.LevelName);
            }

            if (!string.IsNullOrEmpty(element.Number))
            {
                item.Add(element.Kind == M1Category.Room ? "number" : "mark", element.Number);
            }

            if (element.InGroup)
            {
                item.Add("in_group", true);
            }

            ElementTools.AddZ(context, item, element.Z);
            if (names.Count > 0)
            {
                JsonValue values = JsonValue.NewObject();
                foreach (string name in names)
                {
                    if (element.Parameters.TryGetValue(name, out M1Parameter? parameter) && !values.ContainsKey(parameter.Name))
                    {
                        values.Add(parameter.Name, ValueJson(context, parameter));
                    }
                }

                item.Add("values", values);
            }

            return item;
        }

        /// <summary>Giá trị thông số cho Claude: số đổi sang mm / độ / m² / m³, còn lại chữ Revit hiển thị.</summary>
        private static JsonValue ValueJson(ToolContext context, M1Parameter parameter)
        {
            if (!parameter.HasValue)
            {
                return JsonValue.Null;
            }

            switch (parameter.Kind)
            {
                case ParameterKind.Length:
                case ParameterKind.Angle:
                case ParameterKind.Area:
                case ParameterKind.Volume:
                case ParameterKind.Number:
                    return parameter.Number.HasValue
                        ? JsonValue.From(UnitConverterExtensions.Round(ElementFilter.InUserUnits(context.Units, parameter.Kind, parameter.Number.Value), 3))
                        : JsonValue.From(parameter.Display);
                case ParameterKind.YesNo:
                    return parameter.Integer.HasValue ? JsonValue.From(parameter.Integer.Value != 0) : JsonValue.Null;
                default:
                    return JsonValue.From(parameter.Display ?? parameter.Text);
            }
        }

        /// <summary>"60 cửa đi" (cùng một nhóm) hoặc "60 phần tử" (nhiều nhóm) cho hộp hỏi.</summary>
        private static string What(IReadOnlyCollection<M1Element> elements)
        {
            List<M1Category?> kinds = elements.Select(e => e.Kind).Distinct().ToList();
            string noun = kinds.Count == 1 && kinds[0].HasValue ? ElementFilter.NameOf(kinds[0]!.Value).Vietnamese : "phần tử";
            return BulkText.Count(elements.Count) + " " + noun;
        }

        private static string Shown(JsonValue value) => value.AsString ?? value.ToJson();

        private static string Id(long id) => id.ToString(CultureInfo.InvariantCulture);
    }
}
