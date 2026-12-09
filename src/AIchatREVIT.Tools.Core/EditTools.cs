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
                        var planned = new List<PlannedChange>();
                        for (int i = 0; i < changes.Count; i++)
                        {
                            string path = Args.Path("changes", i);
                            long id = changes[i]["element_id"].AsInt64 ?? 0;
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

                        int elementCount = planned.Select(p => p.ElementId).Distinct().Count();
                        var intent = new WriteIntent(ToolNames.SetParameter, elementCount, false,
                            "Sửa " + DrawTools.Count(planned.Count) + " thông số của " + DrawTools.Count(elementCount) + " phần tử.");
                        WriteOutcome<List<string>> outcome = context.Write(intent, writer =>
                            planned.Select(p => writer.SetParameter(p.ElementId, p.Info.Name, p.Value)).ToList());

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
                        IReadOnlyList<ElementInfo?> found = context.Backend.DescribeElements(ids);
                        List<long> missing = ids.Where((id, i) => i >= found.Count || found[i] == null).ToList();
                        if (missing.Count > 0)
                        {
                            throw new ToolException("These element ids do not exist in the model: "
                                + string.Join(", ", missing.Take(40).Select(id => id.ToString(CultureInfo.InvariantCulture)))
                                + ". Nothing was deleted. Check the ids with get_selection.");
                        }

                        List<ElementInfo> elements = found.Select(e => e!).ToList();
                        List<string> details = elements.GroupBy(e => e.Category, StringComparer.Ordinal)
                            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
                            .Select(g => g.Key + ": " + g.Count().ToString(CultureInfo.InvariantCulture))
                            .ToList();
                        var intent = new WriteIntent(ToolNames.DeleteElements, ids.Count, true,
                            "Claude muốn xoá " + DrawTools.Count(ids.Count) + " phần tử khỏi mô hình.", details);
                        WriteOutcome<int> outcome = context.Write(intent, writer => writer.Delete(ids));

                        return DrawTools.Result(ToolNames.DeleteElements, outcome.Warnings, JsonValue.NewObject()
                            .Add("requested", ids.Count)
                            .Add("deleted_total", outcome.Value)
                            .Add("deleted", JsonValue.ArrayOf(details))
                            .Add("note", outcome.Value > ids.Count
                                ? "Revit also deleted dependent elements (for example doors, windows or tags hosted by the deleted elements)."
                                : "Only the requested elements were deleted."));
                    };
                });
        }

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
