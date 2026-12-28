using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp N1 (09/12/2026): xoay và lật đối xứng phần tử đã có. Đăng ký ở <see cref="ToolGroups"/> (<c>// nc1</c>).
    /// Cả hai lệnh đi qua <see cref="ToolContext.Write{T}"/> như mọi lệnh ghi: kiểm phần tử workshared, cổng an toàn (quá ngưỡng
    /// thì hỏi, cộng dồn trong lượt), đúng một Transaction "AIchatREVIT: &lt;lệnh&gt;", lỗi giữa chừng thì rollback cả lệnh.
    /// </summary>
    internal static class TransformTools
    {
        public const string RotateElements = "rotate_elements";
        public const string MirrorElements = "mirror_elements";

        public static readonly IToolGroup Group = new ToolGroup(
            "nc1-transform",
            new ToolEntry(RotateElements, "Xoay phần tử", Rotate),
            new ToolEntry(MirrorElements, "Lật đối xứng phần tử", Mirror));

        private static ToolSpec Rotate()
        {
            ObjectSchema schema = new ObjectSchema()
                .Required("element_ids", new ArraySchema("Ids of the elements to rotate (each id once; from list_elements, get_selection or a drawing tool).",
                    Schema.ElementId("Element id."), 1, ToolLimits.MaxTransformIds))
                .Required("angle_deg", new NumberSchema("Rotation angle in degrees; positive is counter-clockwise seen from above (plan view).",
                    -ToolLimits.MaxRotationDeg, ToolLimits.MaxRotationDeg))
                .Optional("center", Schema.Point("Point the vertical rotation axis goes through, in mm. Default: the center of the elements' "
                    + "combined plan bounding box."));

            return new ToolSpec(
                RotateElements,
                "Rotate existing elements around a vertical axis, all in one undo step. Angle in degrees (positive = counter-clockwise in "
                + "plan), center point in mm from the project's internal origin. Doors and windows in a rotated wall turn with it. Levels, "
                + "types and pinned elements cannot be rotated. Rotating many elements asks the user to confirm in Revit first. Returns "
                + "each element's new position in mm.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    List<long> ids = DistinctIds(args, "rotated");
                    double angleDeg = Args.Num(args, "angle_deg");
                    if (Math.Abs(angleDeg % ToolLimits.MaxRotationDeg) == 0)
                    {
                        throw new ToolException("Invalid arguments: angle_deg " + ToolContext.Text(angleDeg) + " leaves every element where it is. "
                            + "Give the angle to turn by, for example 90 or -45. Nothing was changed.");
                    }

                    bool hasCenter = Args.Has(args, "center");
                    if (!hasCenter && !ToolDefaults.RotateAboutSelectionCenter)
                    {
                        throw new ToolException("Invalid arguments: give \"center\" (the point to rotate about, in mm). Nothing was changed.");
                    }

                    XY? centerMm = hasCenter ? Args.PointMm(args["center"]) : (XY?)null;
                    return context =>
                    {
                        List<ElementInfo> elements = CheckExisting(context, ids, "rotated", "rotate");
                        RejectPinned(context, ids, "rotated", "rotate");
                        XY center;
                        bool defaultCenter = !centerMm.HasValue;
                        if (centerMm.HasValue)
                        {
                            center = DrawTools.ToInternal(context, centerMm.Value);
                        }
                        else
                        {
                            Nc1PlanBox? box = context.Backend.Nc1PlanBounds(ids);
                            if (box == null)
                            {
                                throw new ToolException("These elements have no extent in plan, so there is no default rotation center. Give \"center\" "
                                    + "(x_mm, y_mm). Nothing was changed.");
                            }

                            center = box.Center;
                        }

                        List<long> affected = Affected(ids, elements, out int along);
                        double angle = context.Units.ToInternal(angleDeg, Quantity.Angle);
                        var intent = new WriteIntent(RotateElements, affected.Count, false,
                            "Xoay " + Count(ids.Count) + " phần tử " + ToolContext.Text(angleDeg) + "° quanh điểm (" + ToolContext.Text(context.Mm(center.X)) + ", "
                            + ToolContext.Text(context.Mm(center.Y)) + ") mm." + AlongText(along, "xoay"),
                            CountByCategory(elements), WithHosts(context, ids, affected));
                        WriteOutcome<bool> outcome = context.Write(intent, writer =>
                        {
                            writer.Nc1Rotate(ids, center, angle);
                            return true;
                        });

                        IReadOnlyList<ElementSummary?> after = context.Backend.SummarizeElements(ids);
                        return DrawTools.Result(RotateElements, outcome.Warnings, JsonValue.NewObject()
                            .Add("rotated", ids.Count)
                            .Add("rotated_along", along)
                            .Add("angle_deg", JsonValue.From(UnitConverterExtensions.Round(angleDeg, 3)))
                            .Add("center", Args.PointJson(context, center))
                            .Add("center_source", defaultCenter ? "default: center of the elements' combined plan bounding box" : "given")
                            .Add("elements", SummariesJson(context, after.Where(s => s != null).Select(s => s!).ToList(), out int notShown))
                            .Add("note", notShown > 0 ? Count(notShown) + " more rotated elements are not listed; call list_elements to read them." : "Positions are the actual positions after the rotation."));
                    };
                });
        }

        private static ToolSpec Mirror()
        {
            ObjectSchema schema = new ObjectSchema()
                .Required("element_ids", new ArraySchema("Ids of the elements to mirror (each id once).", Schema.ElementId("Element id."), 1, ToolLimits.MaxTransformIds))
                .Optional("axis", new ObjectSchema("Mirror line in plan, two points in mm. Give either axis or axis_grid.")
                    .Required("start", Schema.Point("First point of the mirror line."))
                    .Required("end", Schema.Point("Second point of the mirror line.")))
                .Optional("axis_grid", Schema.Name("Mirror about this straight grid line (exact grid name from list_elements category=grid)."))
                .Optional("keep_original", new BooleanSchema("true: create mirrored copies and keep the originals (like Revit's Copy option). "
                    + "false: flip the elements themselves.", ToolDefaults.MirrorKeepOriginal));

            return new ToolSpec(
                MirrorElements,
                "Mirror existing elements about a vertical plane through a line in plan, all in one undo step: a line given by two points in "
                + "mm, or a grid line by name. By default the originals stay and mirrored copies are created (keep_original=true). Doors and "
                + "windows in a wall follow their wall. Annotation elements of one view cannot be mirrored together with model elements. "
                + "Every new element counts toward the confirmation limit. Returns the new (or flipped) element ids and positions in mm.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    List<long> ids = DistinctIds(args, "mirrored");
                    Args.ExactlyOne(args, "axis", "axis_grid");
                    bool keep = Args.Bool(args, "keep_original", ToolDefaults.MirrorKeepOriginal);
                    string? gridName = Args.Str(args, "axis_grid");
                    XY? startMm = null;
                    XY? endMm = null;
                    if (gridName == null)
                    {
                        startMm = Args.PointMm(args["axis"]["start"]);
                        endMm = Args.PointMm(args["axis"]["end"]);
                        if (startMm.Value.DistanceTo(endMm.Value) < ToolLimits.MinSegmentMm)
                        {
                            throw new ToolException("Invalid arguments: axis.start and axis.end are closer than " + ToolContext.Text(ToolLimits.MinSegmentMm)
                                + " mm, so they do not define a mirror line. Give two different points on the line. Nothing was changed.");
                        }
                    }

                    return context =>
                    {
                        List<ElementInfo> elements = CheckExisting(context, ids, "mirrored", "mirror");
                        if (!keep)
                        {
                            RejectPinned(context, ids, "mirrored", "mirror");
                        }

                        XY axisStart;
                        XY axisEnd;
                        string axisText;
                        if (gridName != null)
                        {
                            Nc1GridAxis grid = FindGrid(context, gridName);
                            axisStart = grid.Start;
                            axisEnd = grid.End;
                            axisText = "trục " + grid.Name;
                        }
                        else
                        {
                            axisStart = DrawTools.ToInternal(context, startMm!.Value);
                            axisEnd = DrawTools.ToInternal(context, endMm!.Value);
                            axisText = "đường (" + ToolContext.Text(startMm.Value.X) + ", " + ToolContext.Text(startMm.Value.Y) + ") → ("
                                + ToolContext.Text(endMm!.Value.X) + ", " + ToolContext.Text(endMm.Value.Y) + ") mm";
                        }

                        string? problem = context.Backend.Nc1MirrorProblem(ids);
                        if (problem != null)
                        {
                            throw new ToolException(problem + " Nothing was changed.");
                        }

                        List<long> affected = Affected(ids, elements, out int along);

                        // Giữ bản gốc: bản gốc không đổi, nhưng bản sao của một cửa đặt lên tường chủ của nó (sửa tường đó), nên vẫn kiểm
                        // workshared các tường chủ. Không giữ: kiểm mọi phần tử bị lật và tường chủ (bước test N1).
                        WriteIntent intent = keep
                            ? new WriteIntent(MirrorElements, affected.Count, false,
                                "Lật đối xứng " + Count(ids.Count) + " phần tử qua " + axisText + ", giữ bản gốc. Tạo mới " + Count(affected.Count) + " phần tử"
                                + (along > 0 ? " (kể cả phần tử gắn với chúng, vd cửa trên tường)." : "."),
                                CountByCategory(elements), context.Backend.HostObjectsOf(ids))
                            : new WriteIntent(MirrorElements, affected.Count, false,
                                "Lật đối xứng " + Count(ids.Count) + " phần tử qua " + axisText + ", không giữ bản gốc." + AlongText(along, "lật"),
                                CountByCategory(elements), WithHosts(context, ids, affected));
                        WriteOutcome<IReadOnlyList<long>> outcome = context.Write(intent, writer =>
                        {
                            IReadOnlyList<long> created = writer.Nc1Mirror(ids, axisStart, axisEnd, keep);
                            if (!keep && created.Count > 0)
                            {
                                // Lật tại chỗ mà Revit lại tạo phần tử mới: khách không xin bản sao, cổng cũng chưa đếm chúng. Ném lỗi
                                // trong Transaction để rollback cả lệnh.
                                throw new ToolException("Revit made " + Count(created.Count) + " mirrored copies instead of flipping the elements in place "
                                    + "(keep_original=false). The whole command was rolled back; nothing was changed. To get mirrored copies, call again "
                                    + "with keep_original=true.");
                            }

                            return created;
                        });

                        List<long> resultIds = keep ? outcome.Value.ToList() : ids;
                        List<ElementSummary> after = context.Backend.SummarizeElements(resultIds).Where(s => s != null).Select(s => s!).ToList();
                        JsonValue body = JsonValue.NewObject()
                            .Add("mirrored", ids.Count)
                            .Add("kept_original", keep)
                            .Add("axis_start", Args.PointJson(context, axisStart))
                            .Add("axis_end", Args.PointJson(context, axisEnd));
                        if (gridName != null)
                        {
                            body.Add("axis_grid", FindGrid(context, gridName).Name);
                        }

                        if (keep)
                        {
                            body.Add("created", outcome.Value.Count).Add("new_ids", Args.Ids(outcome.Value));
                        }
                        else
                        {
                            body.Add("mirrored_along", along);
                        }

                        return DrawTools.Result(MirrorElements, outcome.Warnings, body
                            .Add("elements", SummariesJson(context, after, out int notShown))
                            .Add("note", notShown > 0
                                ? Count(notShown) + " more elements are not listed; call list_elements to read them."
                                : keep ? "Positions are the actual positions of the new mirrored copies." : "Positions are the actual positions after mirroring."));
                    };
                });
        }

        private static Nc1GridAxis FindGrid(ToolContext context, string name)
        {
            Nc1GridAxis? grid = context.Backend.Nc1FindGrid(name);
            if (grid == null)
            {
                throw new ToolException("axis_grid: " + ToolErrors.NotFound("grid", name, context.Backend.GetGridNames())
                    + " Call list_elements with category=grid. Nothing was changed.");
            }

            if (!grid.IsStraight)
            {
                throw new ToolException("axis_grid: grid \"" + grid.Name + "\" is curved, so it is not a mirror line. Give \"axis\" with two points instead. "
                    + "Nothing was changed.");
            }

            return grid;
        }

        // ----- dùng chung trong đợt N1 (các hàm cùng tên ở ElementTools là private, nên viết lại ở đây) -----

        /// <summary>Phần tử phải có, không phải loại hay tầng; đọc kèm phần tử phụ thuộc (cửa trên tường).</summary>
        internal static List<ElementInfo> CheckExisting(ToolContext context, List<long> ids, string verb, string action)
        {
            IReadOnlyList<ElementInfo?> found = context.Backend.DescribeElements(ids, withDependents: true);
            List<long> missing = ids.Where((id, i) => i >= found.Count || found[i] == null).ToList();
            if (missing.Count > 0)
            {
                throw new ToolException("These element ids do not exist in the model: " + IdList(missing)
                    + ". Nothing was " + verb + ". Find the ids with list_elements or get_selection.");
            }

            List<ElementInfo> elements = found.Select(e => e!).ToList();
            List<ElementInfo> types = elements.Where(e => e.IsType).ToList();
            if (types.Count > 0)
            {
                throw new ToolException("These ids are types, not elements placed in the model, and cannot be " + verb + ": " + IdList(types.Select(t => t.Id))
                    + ". Nothing was " + verb + ".");
            }

            List<ElementInfo> levels = elements.Where(e => e.IsLevel).ToList();
            if (levels.Count > 0)
            {
                throw new ToolException("These ids are levels: " + IdList(levels.Select(l => l.Id)) + ". Levels cannot be " + verb + " with " + action
                    + "_elements. Nothing was " + verb + ".");
            }

            return elements;
        }

        private static void RejectPinned(ToolContext context, List<long> ids, string verb, string action)
        {
            List<long> pinned = context.Backend.SummarizeElements(ids).Where(s => s != null && s.IsPinned).Select(s => s!.Id).ToList();
            if (pinned.Count > 0)
            {
                throw new ToolException("These elements are pinned in Revit and cannot be " + verb + ": " + IdList(pinned)
                    + ". Ask the user to unpin them (select, then Modify > Unpin) if they really want to " + action + " them. Nothing was changed.");
            }
        }

        /// <summary>Phần tử gốc cộng phần tử đi theo (cửa trên tường): Revit đổi cả các phần tử đó, nên cổng đếm và kiểm workshared cả chúng.</summary>
        private static List<long> Affected(List<long> ids, List<ElementInfo> elements, out int along)
        {
            List<long> affected = ids.Concat(elements.SelectMany(e => e.DependentIds)).Distinct().ToList();
            along = affected.Count - ids.Count;
            return affected;
        }

        /// <summary>
        /// Phần tử phải kiểm workshared khi xoay / lật tại chỗ: phần tử bị đổi (kể cả phần tử đi theo) cộng tường / sàn chủ của
        /// phần tử gắn chủ được chọn riêng (xoay một cửa thì Revit sửa lỗ cắt trên tường chủ). Tường chủ không đếm vào số phần tử.
        /// </summary>
        private static List<long> WithHosts(ToolContext context, List<long> ids, List<long> affected) =>
            affected.Concat(context.Backend.HostObjectsOf(ids)).Distinct().ToList();

        private static string AlongText(int along, string verb) =>
            along > 0 ? " Revit " + verb + " theo " + Count(along) + " phần tử gắn với chúng (vd cửa trên tường)." : string.Empty;

        internal static List<long> DistinctIds(JsonValue args, string verb)
        {
            List<long> ids = args["element_ids"].Items.Select(v => v.AsInt64 ?? 0).ToList();
            List<long> repeated = ids.GroupBy(id => id).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            if (repeated.Count > 0)
            {
                throw new ToolException("Invalid arguments: element_ids lists the same id more than once: " + IdList(repeated) + ". Nothing was " + verb + ".");
            }

            return ids;
        }

        private static JsonValue SummariesJson(ToolContext context, IReadOnlyList<ElementSummary> elements, out int notShown)
        {
            JsonValue items = JsonValue.NewArray();
            int length = 0;
            foreach (ElementSummary element in elements.Take(ToolLimits.MaxListElements))
            {
                JsonValue item = ElementTools.SummaryJson(context, element);
                length += item.ToJson().Length + 1;
                if (length > ToolLimits.MaxResultChars / 2)
                {
                    break;
                }

                items.Append(item);
            }

            notShown = elements.Count - items.Count;
            return items;
        }

        internal static List<string> CountByCategory(IEnumerable<ElementInfo> elements) => elements
            .GroupBy(e => e.Category, StringComparer.Ordinal)
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => g.Key + ": " + g.Count().ToString(CultureInfo.InvariantCulture))
            .ToList();

        internal static string IdList(IEnumerable<long> ids)
        {
            List<long> list = ids.ToList();
            string text = string.Join(", ", list.Take(40).Select(id => id.ToString(CultureInfo.InvariantCulture)));
            return list.Count > 40 ? text + " and " + Count(list.Count - 40) + " more" : text;
        }

        private static string Count(int count) => DrawTools.Count(count);
    }
}
