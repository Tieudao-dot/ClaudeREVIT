using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Lệnh sửa và xoá.</summary>
    internal static class EditTools
    {
        public static ToolSpec SetParameter()
        {
            ObjectSchema change = new ObjectSchema("One parameter change.")
                .Required("element_id", Schema.ElementId("Element id."))
                .Required("parameter", Schema.Name("Instance parameter name exactly as shown in Revit's Properties palette."))
                .Required("value", new ScalarSchema("New value. Lengths in mm, angles in degrees, areas in m², volumes in m³ (numbers); "
                    + "Yes/No as true/false; text as a string; element-id parameters as the id number."));
            ObjectSchema schema = new ObjectSchema()
                .Required("changes", new ArraySchema("Parameter changes, applied together.", change, 1, ToolLimits.MaxParameterChanges));

            return new ToolSpec(
                ToolNames.SetParameter,
                "Change instance parameters of existing elements, all in one undo step. Every change is checked first; if any is invalid "
                + "(unknown parameter, read-only, wrong value type) nothing is changed. Units: lengths mm, angles degrees, areas m², volumes m³. "
                + "Returns the old and new values as Revit shows them.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    List<JsonValue> changes = args["changes"].Items.ToList();
                    return context =>
                    {
                        // Không sửa thông số của loại (type): đổi một loại là đổi mọi phần tử dùng loại đó. Chặn cả khi Claude đưa
                        // thẳng id của loại (không chỉ khi tên tham số là tham số loại của một phần tử).
                        List<long> ids = changes.Select(c => c["element_id"].AsInt64 ?? 0).ToList();
                        IReadOnlyList<ElementInfo?> elements = context.Backend.DescribeElements(ids);
                        for (int i = 0; i < ids.Count; i++)
                        {
                            ElementInfo? element = i < elements.Count ? elements[i] : null;
                            if (element != null && element.IsType)
                            {
                                throw new ToolException(Args.Path("changes", i) + ".element_id: " + ids[i].ToString(CultureInfo.InvariantCulture) + " is a type (\""
                                    + element.Name + "\", " + element.Category + "), not an element placed in the model. set_parameter only changes instance "
                                    + "parameters, because changing a type changes every element of that type. Nothing was changed.");
                            }
                        }

                        var planned = new List<PlannedChange>();
                        for (int i = 0; i < changes.Count; i++)
                        {
                            string path = Args.Path("changes", i);
                            long id = ids[i];
                            string name = Args.Str(changes[i], "parameter")!;
                            ParameterInfo info = context.Backend.DescribeParameter(id, name);
                            if (info.IsReadOnly)
                            {
                                throw new ToolException(path + ": parameter \"" + info.Name + "\" of element " + id.ToString(CultureInfo.InvariantCulture)
                                    + " is read-only (it is computed by Revit or controlled by another parameter). Nothing was changed.");
                            }

                            ParameterSetting value = ParameterConversion.Convert(info, changes[i]["value"], context.Units, path + ".value");
                            planned.Add(new PlannedChange(id, info, value));
                        }

                        // Ngưỡng hỏi lại (giai đoạn 4) đếm số PHẦN TỬ khác nhau bị sửa, không đếm số thông số: sửa 3 thông số của
                        // một bức tường vẫn là 1 phần tử.
                        var affected = new HashSet<long>(planned.Select(p => p.ElementId));
                        int edited = affected.Count;
                        // Giai đoạn 7: đổi một thông số chiều dài của tầng (cao độ) làm dời mọi phần tử gắn với tầng đó (tường, sàn,
                        // cột, view…). Đếm cả các phần tử đó, để đổi cao độ một tầng có 60 bức tường vẫn bị hỏi lại như sửa 60 bức
                        // tường. Chỉ làm ngưỡng chặt hơn, không nới.
                        List<long> movedLevels = planned
                            .Where(p => p.Info.Kind == ParameterKind.Length)
                            .Select(p => p.ElementId)
                            .Distinct()
                            .Where(id => elements[ids.IndexOf(id)]?.IsLevel == true)
                            .ToList();
                        if (movedLevels.Count > 0)
                        {
                            foreach (ElementInfo? level in context.Backend.DescribeElements(movedLevels, withDependents: true))
                            {
                                foreach (long dependent in level?.DependentIds ?? new long[0])
                                {
                                    affected.Add(dependent);
                                }
                            }

                            // Bước test tổng thể: phần tử chỉ có ĐỈNH gắn tầng (tường có Top Constraint, cột có Top Level ở tầng này)
                            // không nằm trong danh sách phụ thuộc của tầng (xoá tầng không xoá chúng) nhưng vẫn đổi chiều cao khi tầng
                            // đổi cao độ: đếm cả chúng.
                            var levelSet = new HashSet<long>(movedLevels);
                            foreach (ElementCategoryDef category in new[] { context.Catalog["wall"], context.Catalog["column"] })
                            {
                                foreach (ElementSummary element in context.Backend.ListElements(category))
                                {
                                    if (element.TopLevelId.HasValue && levelSet.Contains(element.TopLevelId.Value))
                                    {
                                        affected.Add(element.Id);
                                    }
                                }
                            }
                        }

                        int elementCount = affected.Count;
                        var intent = new WriteIntent(ToolNames.SetParameter, elementCount, false,
                            "Sửa " + DrawTools.Count(planned.Count) + " thông số của " + DrawTools.Count(edited) + " phần tử."
                            + (elementCount > edited
                                ? " Đổi cao độ tầng làm dời theo " + DrawTools.Count(elementCount - edited) + " phần tử gắn với tầng đó."
                                : string.Empty),
                            elementIds: planned.Select(p => p.ElementId).Distinct().ToList());
                        WriteOutcome<List<string>> outcome = context.Write(intent, writer =>
                            context.Steps(planned, p => writer.SetParameter(p.ElementId, p.Info.Name, p.Value)));

                        JsonValue list = JsonValue.NewArray();
                        for (int i = 0; i < planned.Count; i++)
                        {
                            list.Append(JsonValue.NewObject()
                                .Add("element_id", planned[i].ElementId)
                                .Add("parameter", planned[i].Info.Name)
                                .Add("old_value", planned[i].Info.CurrentValue)
                                .Add("new_value", outcome.Value[i]));
                        }

                        return DrawTools.Result(ToolNames.SetParameter, outcome.Warnings, JsonValue.NewObject()
                            .Add("changed", planned.Count)
                            .Add("changes", list));
                    };
                });
        }

        public static ToolSpec DeleteElements()
        {
            ObjectSchema schema = new ObjectSchema()
                .Required("element_ids", new ArraySchema("Ids of the elements to delete (each id once).", Schema.ElementId("Element id."), 1, ToolLimits.MaxDeleteIds));

            return new ToolSpec(
                ToolNames.DeleteElements,
                "Delete elements by id, in one undo step. Revit first shows the user a confirmation dialog listing what will be deleted; "
                + "if the user declines, nothing is deleted and this tool returns an error. Elements that depend on a deleted element "
                + "(for example doors in a deleted wall) are deleted too. Returns how many elements Revit deleted in total.",
                schema,
                writes: true,
                destructive: true,
                prepare: args =>
                {
                    List<long> ids = args["element_ids"].Items.Select(v => v.AsInt64 ?? 0).ToList();
                    List<long> repeated = ids.GroupBy(id => id).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
                    if (repeated.Count > 0)
                    {
                        throw new ToolException("Invalid arguments: element_ids lists the same id more than once: "
                            + string.Join(", ", repeated.Select(id => id.ToString(CultureInfo.InvariantCulture))) + ". Nothing was deleted.");
                    }

                    return context =>
                    {
                        IReadOnlyList<ElementInfo?> found = context.Backend.DescribeElements(ids, withDependents: true);
                        List<long> missing = ids.Where((id, i) => i >= found.Count || found[i] == null).ToList();
                        if (missing.Count > 0)
                        {
                            throw new ToolException("These element ids do not exist in the model: "
                                + string.Join(", ", missing.Take(40).Select(id => id.ToString(CultureInfo.InvariantCulture)))
                                + ". Nothing was deleted. Check the ids with get_selection.");
                        }

                        CheckDeletable(context, ids);

                        List<ElementInfo> elements = found.Select(e => e!).ToList();
                        List<string> categories = CountByCategory(elements, " (type)");
                        List<string> details = CountByCategory(elements, " (loại)");

                        // Hộp xác nhận phải nói đúng số phần tử sẽ mất: xoá một tầng xoá cả tường, view trên tầng đó; xoá một loại xoá mọi
                        // phần tử dùng loại đó. Revit cho biết trước danh sách phần tử phụ thuộc (không kể các id đã yêu cầu).
                        var requested = new HashSet<long>(ids);
                        int dependents = elements.SelectMany(e => e.DependentIds).Where(d => !requested.Contains(d)).Distinct().Count();
                        string summary = "AIchatREVIT muốn xoá " + DrawTools.Count(ids.Count) + " phần tử khỏi mô hình.";
                        if (dependents > 0)
                        {
                            summary = "AIchatREVIT muốn xoá " + DrawTools.Count(ids.Count) + " phần tử; Revit sẽ xoá theo " + DrawTools.Count(dependents)
                                + " phần tử phụ thuộc (tổng " + DrawTools.Count(ids.Count + dependents) + ").";
                        }

                        if (elements.Any(e => e.IsType))
                        {
                            details.Add("Có loại (type) trong danh sách: xoá một loại là xoá mọi phần tử đang dùng loại đó.");
                        }

                        // Kiểm quyền sửa (workshared) cả phần tử phụ thuộc: Revit xoá chúng theo, người khác giữ thì không xoá được.
                        // Bước khép K1: xoá riêng một cửa thì Revit lấp lỗ cắt trên tường chủ: kiểm cả tường chủ, không cộng vào số
                        // phần tử bị xoá trong hộp hỏi.
                        List<long> affected = ids.Concat(elements.SelectMany(e => e.DependentIds)).Concat(context.Backend.HostObjectsOf(ids)).Distinct().ToList();
                        var intent = new WriteIntent(ToolNames.DeleteElements, ids.Count + dependents, true, summary, details, affected);
                        WriteOutcome<int> outcome = context.Write(intent, writer => writer.Delete(ids));

                        return DrawTools.Result(ToolNames.DeleteElements, outcome.Warnings, JsonValue.NewObject()
                            .Add("requested", ids.Count)
                            .Add("deleted_total", outcome.Value)
                            .Add("deleted", JsonValue.ArrayOf(categories))
                            .Add("note", outcome.Value > ids.Count
                                ? "Revit also deleted dependent elements (for example doors, windows or tags hosted by the deleted elements)."
                                : "Only the requested elements were deleted."));
                    };
                });
        }

        /// <summary>
        /// Lỗi dùng thử S8: có id Revit không cho xoá thì dừng TRƯỚC khi hỏi khách, chưa xoá gì. Cũng được <c>run_steps</c> gọi trước
        /// mọi thẻ. Không xoá gì ở đây.
        /// </summary>
        internal static void CheckDeletable(ToolContext context, IReadOnlyList<long> ids)
        {
            IReadOnlyList<UndeletableElement> blocked = context.Backend.FbCannotDelete(ids);
            if (blocked.Count == 0)
            {
                return;
            }

            IEnumerable<string> lines = blocked.Take(ToolLimits.MaxNamesInBulkError).Select(b =>
                "element " + b.Id.ToString(CultureInfo.InvariantCulture) + " (" + OneLineText.Flatten(b.Category) + ")"
                + (b.HostId.HasValue ? ", part of element " + b.HostId.Value.ToString(CultureInfo.InvariantCulture) : string.Empty));
            string more = blocked.Count > ToolLimits.MaxNamesInBulkError ? "; and " + DrawTools.Count(blocked.Count - ToolLimits.MaxNamesInBulkError) + " more" : string.Empty;
            throw new ToolException("Revit does not allow deleting these elements: they cannot be deleted on their own (for example a panel or mullion of a curtain wall, "
                + "or a part nested in another family): " + string.Join("; ", lines) + more + ". Nothing was deleted and the user was not asked. Leave those ids out; if the "
                + "user wants such a part gone, ask whether to delete or edit the element it belongs to (deleting it removes all of its parts).");
        }

        /// <summary>"Walls: 3", "Doors (type): 1"… theo số lượng giảm dần.</summary>
        private static List<string> CountByCategory(IEnumerable<ElementInfo> elements, string typeSuffix) => elements
            .GroupBy(e => e.Category + (e.IsType ? typeSuffix : string.Empty), StringComparer.Ordinal)
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => g.Key + ": " + g.Count().ToString(CultureInfo.InvariantCulture))
            .ToList();

        private sealed class PlannedChange
        {
            public PlannedChange(long elementId, ParameterInfo info, ParameterSetting value)
            {
                ElementId = elementId;
                Info = info;
                Value = value;
            }

            public long ElementId { get; }

            public ParameterInfo Info { get; }

            public ParameterSetting Value { get; }
        }
    }

    /// <summary>Đổi giá trị Claude gửi sang giá trị đặt được vào tham số Revit (đơn vị nội bộ), theo loại tham số.</summary>
    public static class ParameterConversion
    {
        public static ParameterSetting Convert(ParameterInfo info, JsonValue value, IUnitConverter units, string path)
        {
            switch (info.Kind)
            {
                case ParameterKind.Length:
                    return ParameterSetting.ForDouble(info.Kind, units.ToInternal(Number(info, value, path, "a number of millimetres"), Quantity.Length));
                case ParameterKind.Angle:
                    return ParameterSetting.ForDouble(info.Kind, units.ToInternal(Number(info, value, path, "a number of degrees"), Quantity.Angle));
                case ParameterKind.Area:
                    return ParameterSetting.ForDouble(info.Kind, units.ToInternal(Number(info, value, path, "a number of square metres"), Quantity.Area));
                case ParameterKind.Volume:
                    return ParameterSetting.ForDouble(info.Kind, units.ToInternal(Number(info, value, path, "a number of cubic metres"), Quantity.Volume));
                case ParameterKind.Number:
                    return ParameterSetting.ForDouble(info.Kind, Number(info, value, path, "a number"));
                case ParameterKind.OtherDouble:
                    if (value.Kind != JsonKind.String)
                    {
                        throw new ToolException(path + ": parameter \"" + info.Name + "\" uses a unit AIchatREVIT does not convert; give the value as text in the "
                            + "project's display units (for example \"" + (info.CurrentValue ?? "1:50") + "\"). Nothing was changed.");
                    }

                    return ParameterSetting.ForText(info.Kind, value.AsString!);
                case ParameterKind.YesNo:
                    if (value.Kind == JsonKind.Boolean)
                    {
                        return ParameterSetting.ForInteger(info.Kind, value.AsBoolean!.Value ? 1 : 0);
                    }

                    if (value.AsInt64 == 0 || value.AsInt64 == 1)
                    {
                        return ParameterSetting.ForInteger(info.Kind, value.AsInt64!.Value);
                    }

                    throw new ToolException(path + ": parameter \"" + info.Name + "\" is Yes/No; give true or false. Nothing was changed.");
                case ParameterKind.Integer:
                case ParameterKind.ElementId:
                    if (value.AsInt64 == null)
                    {
                        throw new ToolException(path + ": parameter \"" + info.Name + "\" needs " + (info.Kind == ParameterKind.ElementId ? "an element id" : "a whole number")
                            + ", got " + Shown(value) + ". Nothing was changed.");
                    }

                    return ParameterSetting.ForInteger(info.Kind, value.AsInt64.Value);
                case ParameterKind.Text:
                    if (value.Kind == JsonKind.String)
                    {
                        return ParameterSetting.ForText(info.Kind, value.AsString!);
                    }

                    if (value.Kind == JsonKind.Number)
                    {
                        return ParameterSetting.ForText(info.Kind, value.NumberText!);
                    }

                    throw new ToolException(path + ": parameter \"" + info.Name + "\" is text; give a string. Nothing was changed.");
                default:
                    throw new ToolException(path + ": parameter \"" + info.Name + "\" cannot be set by AIchatREVIT. Nothing was changed.");
            }
        }

        private static double Number(ParameterInfo info, JsonValue value, string path, string expected)
        {
            if (value.Kind != JsonKind.Number || value.AsDouble == null)
            {
                throw new ToolException(path + ": parameter \"" + info.Name + "\" needs " + expected + ", got " + Shown(value) + ". Nothing was changed.");
            }

            return value.AsDouble.Value;
        }

        private static string Shown(JsonValue value)
        {
            string text = value.ToJson();
            return text.Length <= 60 ? text : text.Substring(0, 60) + "…";
        }
    }
}
