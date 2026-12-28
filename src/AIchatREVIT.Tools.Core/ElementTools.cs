using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Ba lệnh thêm ở bước test tổng thể (chủ dự án dặn 09/12/2026):
    /// <list type="bullet">
    /// <item><c>list_elements</c> (chỉ đọc): liệt kê phần tử theo nhóm, lọc theo tầng / phần tử đang chọn, để Claude tìm được id
    /// (vd "Xóa hết cột" ở cuộc trò chuyện mới) mà không đoán;</item>
    /// <item><c>move_elements</c>, <c>copy_elements</c> (ghi): dời / sao chép theo véc-tơ mm, qua <see cref="ToolContext.Write{T}"/>
    /// như mọi lệnh ghi (cổng an toàn, ngưỡng và cộng dồn trong lượt, một Transaction, từ chối ghi).</item>
    /// </list>
    /// </summary>
    internal static class ElementTools
    {
        /// <summary>Khoảng chữ dành cho phần đầu / cuối của kết quả (số kỹ thuật): danh sách dừng trước khi chạm trần độ dài.</summary>
        private const int ResultReserveChars = 2000;

        public static ToolSpec ListElements()
        {
            ObjectSchema schema = new ObjectSchema()
                .Required("category", Schema.Name("What to list: " + string.Join(", ", ElementCatalog.Default.Listable.Select(c => c.Name))
                    + " (column includes structural; family = other loadable families)."))
                .Optional("level", Schema.Name("Only elements whose base level has this exact name (from list_levels). Not for grid or level."))
                .Optional("selected_only", new BooleanSchema("Only elements the user has currently selected in Revit.", false))
                .Optional("name_contains", new StringSchema("Only elements whose \"Family: Type\" name, name or Mark contains this text (case-insensitive).", 1, ToolLimits.MaxFilterLength))
                .Optional("limit", new NumberSchema("Maximum number of elements to return.", 1, ToolLimits.MaxListElements, integer: true, defaultValue: ToolLimits.DefaultListElements))
                .Optional("offset", new NumberSchema("Skip this many elements first (to read the next page; the list is ordered by id).", 0, int.MaxValue / 2, integer: true, defaultValue: 0));

            return new ToolSpec(
                ToolNames.ListElements,
                "List the elements placed in the model for one category, ordered by id: id, category, \"Family: Type\" name, Mark, base "
                + "level, top level, main position in mm (point, or start and end, or plan bounding box; elevation for levels), and the height "
                + "range z_min_mm / z_max_mm with base and top offsets where known. Use it to "
                + "find the ids of existing elements (for example \"delete all columns\" or \"move column C3\") instead of guessing ids. "
                + "Filter by level, by the user's selection or by name. Read-only.",
                schema,
                writes: false,
                destructive: false,
                prepare: args =>
                {
                    string categoryName = Args.Str(args, "category")!;
                    string? levelName = Args.Str(args, "level");
                    bool selectedOnly = Args.Bool(args, "selected_only", false);
                    string? filter = Args.Str(args, "name_contains");
                    int limit = Args.Int(args, "limit", ToolLimits.DefaultListElements);
                    int offset = Args.Int(args, "offset", 0);
                    return context =>
                    {
                        ElementCategoryDef category = context.Catalog.Parse(categoryName, context.Catalog.Listable);
                        if (levelName != null && !category.HasLevel)
                        {
                            throw new ToolException("Invalid arguments: " + categoryName + "s have no base level; remove \"level\". Nothing was changed.");
                        }

                        LevelInfo? level = levelName != null ? context.FindLevel(levelName, "level") : null;
                        IEnumerable<ElementSummary> query = context.Backend.ListElements(category);
                        if (level != null)
                        {
                            query = query.Where(e => e.LevelId == level.Id);
                        }

                        int selectedCount = 0;
                        if (selectedOnly)
                        {
                            IReadOnlyList<ElementInfo> selection = context.Backend.GetSelection(int.MaxValue, out selectedCount);
                            var selected = new HashSet<long>(selection.Select(e => e.Id));
                            query = query.Where(e => selected.Contains(e.Id));
                        }

                        if (filter != null)
                        {
                            query = query.Where(e => Contains(e.Name, filter) || Contains(e.Mark, filter));
                        }

                        List<ElementSummary> all = query.OrderBy(e => e.Id).ToList();
                        JsonValue items = JsonValue.NewArray();
                        int length = 0;
                        foreach (ElementSummary element in all.Skip(offset).Take(limit))
                        {
                            JsonValue item = SummaryJson(context, element);
                            length += item.ToJson().Length + 1;
                            if (length > ToolLimits.MaxResultChars - ResultReserveChars)
                            {
                                break;
                            }

                            items.Append(item);
                        }

                        int shownEnd = Math.Min(all.Count, offset) + items.Count;
                        JsonValue result = JsonValue.NewObject()
                            .Add("category", categoryName)
                            .Add("total", all.Count)
                            .Add("offset", offset)
                            .Add("returned", items.Count)
                            .Add("elements", items)
                            .Add("units", ReadTools.UnitsNote);
                        if (all.Count > shownEnd)
                        {
                            result.Add("note", Count(all.Count - shownEnd) + " more " + categoryName + " elements are not listed. Call list_elements again with "
                                + "offset=" + Count(shownEnd) + " for the next page, or narrow the list with level, name_contains or selected_only.");
                        }
                        else if (all.Count == 0)
                        {
                            result.Add("note", selectedOnly && selectedCount == 0
                                ? "Nothing is selected in Revit."
                                : "No " + categoryName + " elements" + (level != null || selectedOnly || filter != null ? " match these filters." : " in the model."));
                        }

                        return result;
                    };
                });
        }

        public static ToolSpec MoveElements()
        {
            ObjectSchema schema = new ObjectSchema()
                .Required("element_ids", new ArraySchema("Ids of the elements to move (each id once; from list_elements, get_selection or a drawing tool).",
                    Schema.ElementId("Element id."), 1, ToolLimits.MaxMoveIds))
                .Optional("dx_mm", Distance("Move along X (to the right in a plan view), in mm."))
                .Optional("dy_mm", Distance("Move along Y (up in a plan view), in mm."))
                .Optional("dz_mm", Distance("Move up (positive) or down, in mm. Usually 0."));

            return new ToolSpec(
                ToolNames.MoveElements,
                "Move existing elements by a vector in mm, all in one undo step. Hosted elements (doors and windows in a moved wall) move "
                + "with their host. Levels, types and pinned elements cannot be moved. Changing many elements asks the user to confirm in "
                + "Revit first. Returns each element's new position in mm.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    List<long> ids = DistinctIds(args, "moved");
                    Vector3 offsetMm = VectorMm(args);
                    if (Length(offsetMm) < ToolLimits.PointToleranceMm)
                    {
                        throw new ToolException("Invalid arguments: give dx_mm, dy_mm or dz_mm; the move is shorter than " + ToolContext.Text(ToolLimits.PointToleranceMm)
                            + " mm. Nothing was changed.");
                    }

                    return context =>
                    {
                        List<ElementInfo> elements = CheckExisting(context, ids, "moved", "move");
                        List<ElementSummary> summaries = context.Backend.SummarizeElements(ids).Select(s => s!).ToList();
                        List<long> pinned = summaries.Where(s => s.IsPinned).Select(s => s.Id).ToList();
                        if (pinned.Count > 0)
                        {
                            throw new ToolException("These elements are pinned in Revit and cannot be moved: " + IdList(pinned)
                                + ". Ask the user to unpin them (select, then Modify > Unpin) if they really want them moved. Nothing was changed.");
                        }

                        // Dời tường thì cửa trên tường dời theo: hỏi quyền sửa (workshared) và đếm cả các phần tử đó.
                        var requested = new HashSet<long>(ids);
                        List<long> affected = ids.Concat(elements.SelectMany(e => e.DependentIds)).Distinct().ToList();
                        int along = affected.Count - ids.Count;
                        Vector3 offset = Internal(context, offsetMm);
                        // Bước khép K1: dời riêng một cửa thì Revit sửa lỗ cắt trên tường chủ: kiểm cả tường chủ (workshared), không
                        // cộng vào số phần tử trong hộp hỏi (cùng cách của xoay / lật N1).
                        List<long> checkedIds = affected.Concat(context.Backend.HostObjectsOf(ids)).Distinct().ToList();
                        var intent = new WriteIntent(ToolNames.MoveElements, affected.Count, false,
                            "Dời " + Count(ids.Count) + " phần tử " + VectorText(offsetMm) + "."
                            + (along > 0 ? " Revit dời theo " + Count(along) + " phần tử gắn với chúng (vd cửa trên tường)." : string.Empty),
                            CountByCategory(elements), checkedIds);
                        WriteOutcome<bool> outcome = context.Write(intent, writer =>
                        {
                            writer.Move(ids, offset);
                            return true;
                        });

                        IReadOnlyList<ElementSummary?> after = context.Backend.SummarizeElements(ids);
                        return DrawTools.Result(ToolNames.MoveElements, outcome.Warnings, JsonValue.NewObject()
                            .Add("moved", ids.Count)
                            .Add("moved_along", along)
                            .Add("offset_mm", VectorJson(offsetMm))
                            .Add("elements", SummariesJson(context, after.Where(s => s != null).Select(s => s!).ToList(), out int notShown))
                            .Add("note", notShown > 0 ? Count(notShown) + " more moved elements are not listed; call list_elements to read them." : "Positions are the actual positions after the move."));
                    };
                });
        }

        public static ToolSpec CopyElements()
        {
            ObjectSchema schema = new ObjectSchema()
                .Required("element_ids", new ArraySchema("Ids of the elements to copy (each id once).", Schema.ElementId("Element id."), 1, ToolLimits.MaxCopyIds))
                .Optional("dx_mm", Distance("Offset of each copy along X from the previous one, in mm."))
                .Optional("dy_mm", Distance("Offset of each copy along Y from the previous one, in mm."))
                .Optional("dz_mm", Distance("Vertical offset of each copy, in mm. Do not combine with to_level."))
                .Optional("copies", new NumberSchema("Number of copies (an array: copy k is offset k times the vector).", 1, ToolLimits.MaxCopies, integer: true, defaultValue: 1))
                .Optional("to_level", Schema.Name("Put the single copy on this level (exact name from list_levels), keeping each element's offsets "
                    + "from its level; walls and columns attached to a level above stay attached to the level above the new one when it exists."));

            return new ToolSpec(
                ToolNames.CopyElements,
                "Copy existing elements, all in one undo step: either shifted by a vector in mm (copies > 1 makes an evenly spaced array), or "
                + "onto another level with to_level (for example copy walls from Level 1 to Level 2). Hosted doors and windows are copied with "
                + "their wall. Every new element counts toward the confirmation limit, so large copies ask the user in Revit first. Returns "
                + "the new ids and their positions in mm.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    List<long> ids = DistinctIds(args, "copied");
                    Vector3 stepMm = VectorMm(args);
                    int copies = Args.Int(args, "copies", 1);
                    string? toLevelName = Args.Str(args, "to_level");
                    if (toLevelName != null)
                    {
                        if (copies != 1)
                        {
                            throw new ToolException("Invalid arguments: to_level makes exactly one copy; remove \"copies\" or use dz_mm for an array. Nothing was changed.");
                        }

                        if (Args.Has(args, "dz_mm"))
                        {
                            throw new ToolException("Invalid arguments: to_level sets the height of the copy; do not combine it with dz_mm. Nothing was changed.");
                        }
                    }
                    else if (Length(stepMm) < ToolLimits.PointToleranceMm)
                    {
                        throw new ToolException("Invalid arguments: give dx_mm, dy_mm or dz_mm (or to_level); otherwise the copies would sit exactly on the originals. "
                            + "Nothing was changed.");
                    }

                    if ((long)ids.Count * copies > ToolLimits.MaxCopiedElements)
                    {
                        throw new ToolException("Invalid arguments: " + Count(ids.Count) + " elements × " + Count(copies) + " copies is more than "
                            + Count(ToolLimits.MaxCopiedElements) + " new elements in one call. Copy fewer elements or make fewer copies. Nothing was changed.");
                    }

                    return context =>
                    {
                        List<ElementInfo> elements = CheckExisting(context, ids, "copied", "copy");
                        LevelInfo? target = toLevelName != null ? context.FindLevel(toLevelName, "to_level") : null;
                        if (target != null)
                        {
                            List<ElementSummary> summaries = context.Backend.SummarizeElements(ids).Select(s => s!).ToList();
                            List<long> noLevel = summaries.Where(s => !s.LevelId.HasValue).Select(s => s.Id).ToList();
                            if (noLevel.Count > 0)
                            {
                                throw new ToolException("to_level: these elements have no base level (for example grids) and cannot be put on a level: " + IdList(noLevel)
                                    + ". Copy them with dx_mm / dy_mm instead. Nothing was changed.");
                            }

                            if (summaries.All(s => s.LevelId == target.Id) && Length(stepMm) < ToolLimits.PointToleranceMm)
                            {
                                throw new ToolException("to_level: every element is already on \"" + target.Name + "\"; the copies would sit exactly on the originals. "
                                    + "Choose another level or give dx_mm / dy_mm. Nothing was changed.");
                            }
                        }

                        // Revit chép kèm phần tử gắn với phần tử gốc (cửa trên tường): mỗi bản sao tạo cả các phần tử đó.
                        int perCopy = ids.Concat(elements.SelectMany(e => e.DependentIds)).Distinct().Count();
                        int created = perCopy * copies;
                        string summary = target != null
                            ? "Sao chép " + Count(ids.Count) + " phần tử lên tầng " + target.Name + (Length(stepMm) >= ToolLimits.PointToleranceMm ? ", dời " + VectorText(stepMm) : string.Empty) + "."
                            : "Sao chép " + Count(ids.Count) + " phần tử thành " + Count(copies) + " bản, mỗi bản dời " + VectorText(stepMm) + ".";
                        summary += " Tạo mới " + Count(created) + " phần tử" + (perCopy > ids.Count ? " (kể cả phần tử gắn với chúng, vd cửa trên tường)." : ".");
                        // Bước khép K1: chép riêng một cửa thì Revit đặt bản sao lên tường chủ (cắt thêm lỗ): kiểm tường chủ
                        // (workshared). Phần tử gốc không bị sửa nên không kiểm; tường chủ không cộng vào số phần tử tạo mới.
                        var intent = new WriteIntent(ToolNames.CopyElements, created, false, summary, CountByCategory(elements), context.Backend.HostObjectsOf(ids));
                        Vector3 step = Internal(context, stepMm);
                        WriteOutcome<IReadOnlyList<IReadOnlyList<long>>> outcome = context.Write(intent, writer => writer.Copy(ids, step, copies, target?.Id));

                        List<long> newIds = outcome.Value.SelectMany(c => c).ToList();
                        JsonValue perCopyJson = JsonValue.NewArray();
                        for (int i = 0; i < outcome.Value.Count; i++)
                        {
                            perCopyJson.Append(JsonValue.NewObject()
                                .Add("copy", i + 1)
                                .Add("new_ids", Args.Ids(outcome.Value[i])));
                        }

                        List<ElementSummary> after = context.Backend.SummarizeElements(newIds).Where(s => s != null).Select(s => s!).ToList();
                        JsonValue body = JsonValue.NewObject()
                            .Add("copies", outcome.Value.Count)
                            .Add("created", newIds.Count)
                            .Add("copies_detail", perCopyJson);
                        if (target != null)
                        {
                            body.Add("to_level", target.Name);
                        }

                        // Gốc không có gì gắn kèm thì không đọc lại: với hàng nghìn bản sao, lượt đọc này tốn thời gian sau khi đã ghi xong.
                        if (elements.Any(e => e.DependentIds.Count > 0))
                        {
                            AddAttachedCopies(context, newIds, body);
                        }

                        return DrawTools.Result(ToolNames.CopyElements, outcome.Warnings, body
                            .Add("offset_mm", VectorJson(stepMm))
                            .Add("elements", SummariesJson(context, after, out int notShown))
                            .Add("note", notShown > 0 ? Count(notShown) + " more new elements are not listed; call list_elements to read them." : "Positions are the actual positions of the new elements."));
                    };
                });
        }

        /// <summary>
        /// Nhận xét N1 (Revit 2024 thật, 25/12/2026): Revit chép kèm cửa trên tường nhưng không trả id của chúng, nên kết quả báo thiếu. Nêu ở mục
        /// riêng, chỉ loại, tầng và số lượng, KHÔNG có id: bước sau của run_steps tham chiếu "$bước.ids" vẫn chỉ nhận phần tử được yêu cầu chép.
        /// Chạy sau khi mô hình đã ghi xong, nên lỗi đọc ở đây không được làm trợ lý tưởng lệnh chép hỏng (rồi chép lần nữa).
        /// </summary>
        private static void AddAttachedCopies(ToolContext context, List<long> newIds, JsonValue body)
        {
            try
            {
                List<long> attached = context.Backend.DescribeElements(newIds, withDependents: true)
                    .SelectMany(e => e?.DependentIds ?? new long[0]).Distinct().Except(newIds).ToList();
                if (attached.Count == 0)
                {
                    return;
                }

                JsonValue groups = JsonValue.NewArray();
                foreach (IGrouping<(string Category, string? Level), ElementSummary> group in context.Backend.SummarizeElements(attached)
                    .Where(s => s != null).Select(s => s!).GroupBy(s => (s.Category, Level: s.LevelName)))
                {
                    JsonValue item = JsonValue.NewObject().Add("category", group.Key.Category);
                    if (group.Key.Level != null)
                    {
                        item.Add("level", group.Key.Level);
                    }

                    groups.Append(item.Add("count", group.Count()));
                }

                body.Add("also_copied_with_them", JsonValue.NewObject().Add("count", attached.Count).Add("groups", groups));
            }
            catch (Exception)
            {
                body.Add("also_copied_with_them", JsonValue.NewObject()
                    .Add("note", "The copy succeeded, but what came along with the copied elements could not be read; use list_elements to check."));
            }
        }

        /// <summary>Một phần tử ra JSON (mm).</summary>
        public static JsonValue SummaryJson(ToolContext context, ElementSummary element)
        {
            JsonValue item = JsonValue.NewObject()
                .Add("id", element.Id)
                .Add("category", element.Category)
                .Add("name", element.Name);
            if (!string.IsNullOrEmpty(element.Mark))
            {
                item.Add("mark", element.Mark);
            }

            if (element.LevelName != null)
            {
                item.Add("level", element.LevelName);
            }

            if (element.TopLevelName != null)
            {
                item.Add("top_level", element.TopLevelName);
            }

            if (element.Point.HasValue)
            {
                item.Add("location", Args.PointJson(context, element.Point.Value));
            }

            if (element.Start.HasValue && element.End.HasValue)
            {
                item.Add("start", Args.PointJson(context, element.Start.Value)).Add("end", Args.PointJson(context, element.End.Value));
            }

            if (element.Min.HasValue && element.Max.HasValue)
            {
                item.Add("plan_min", Args.PointJson(context, element.Min.Value)).Add("plan_max", Args.PointJson(context, element.Max.Value));
            }

            if (element.Elevation.HasValue)
            {
                item.Add("elevation_mm", context.MmJson(element.Elevation.Value));
            }

            AddZ(context, item, element.Z);
            if (element.IsPinned)
            {
                item.Add("pinned", true);
            }

            return item;
        }

        /// <summary>Đợt LV1 (L1): cao độ thấp nhất / cao nhất của phần tử (hộp bao Z) và độ lệch chân / đỉnh so với tầng, nếu biết.</summary>
        internal static void AddZ(ToolContext context, JsonValue item, ZExtent? z)
        {
            if (z == null)
            {
                return;
            }

            item.Add("z_min_mm", context.MmJson(z.MinZ)).Add("z_max_mm", context.MmJson(z.MaxZ));
            if (z.BaseOffset.HasValue)
            {
                item.Add("base_offset_mm", context.MmJson(z.BaseOffset.Value));
            }

            if (z.TopOffset.HasValue)
            {
                item.Add("top_offset_mm", context.MmJson(z.TopOffset.Value));
            }
        }

        private static JsonValue SummariesJson(ToolContext context, IReadOnlyList<ElementSummary> elements, out int notShown)
        {
            JsonValue items = JsonValue.NewArray();
            int length = 0;
            foreach (ElementSummary element in elements.Take(ToolLimits.MaxListElements))
            {
                JsonValue item = SummaryJson(context, element);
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

        /// <summary>Phần tử phải có, không phải loại hay tầng; đọc kèm phần tử phụ thuộc (cửa trên tường).</summary>
        private static List<ElementInfo> CheckExisting(ToolContext context, List<long> ids, string verb, string action)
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
                    + "_elements; change a level's height with set_parameter (Elevation) or add a level with create_level. Nothing was " + verb + ".");
            }

            return elements;
        }

        private static List<long> DistinctIds(JsonValue args, string verb)
        {
            List<long> ids = args["element_ids"].Items.Select(v => v.AsInt64 ?? 0).ToList();
            List<long> repeated = ids.GroupBy(id => id).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            if (repeated.Count > 0)
            {
                throw new ToolException("Invalid arguments: element_ids lists the same id more than once: " + IdList(repeated) + ". Nothing was " + verb + ".");
            }

            return ids;
        }

        private static NumberSchema Distance(string description) =>
            new NumberSchema(description, -ToolLimits.MaxCoordinateMm, ToolLimits.MaxCoordinateMm, defaultValue: 0);

        private static Vector3 VectorMm(JsonValue args) => new Vector3(Args.Num(args, "dx_mm"), Args.Num(args, "dy_mm"), Args.Num(args, "dz_mm"));

        private static Vector3 Internal(ToolContext context, Vector3 mm) => new Vector3(context.Units.Mm(mm.X), context.Units.Mm(mm.Y), context.Units.Mm(mm.Z));

        private static double Length(Vector3 v) => Math.Sqrt((v.X * v.X) + (v.Y * v.Y) + (v.Z * v.Z));

        private static JsonValue VectorJson(Vector3 mm) => JsonValue.NewObject()
            .Add("dx_mm", JsonValue.From(UnitConverterExtensions.Round(mm.X, 1)))
            .Add("dy_mm", JsonValue.From(UnitConverterExtensions.Round(mm.Y, 1)))
            .Add("dz_mm", JsonValue.From(UnitConverterExtensions.Round(mm.Z, 1)));

        /// <summary>"(dx 500, dy 0, dz 0 mm)" cho hộp xác nhận.</summary>
        private static string VectorText(Vector3 mm) =>
            "(dx " + ToolContext.Text(mm.X) + ", dy " + ToolContext.Text(mm.Y) + ", dz " + ToolContext.Text(mm.Z) + " mm)";

        private static List<string> CountByCategory(IEnumerable<ElementInfo> elements) => elements
            .GroupBy(e => e.Category, StringComparer.Ordinal)
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => g.Key + ": " + g.Count().ToString(CultureInfo.InvariantCulture))
            .ToList();

        private static bool Contains(string? text, string filter) => text != null && text.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;

        private static string IdList(IEnumerable<long> ids)
        {
            List<long> list = ids.ToList();
            string text = string.Join(", ", list.Take(40).Select(id => id.ToString(CultureInfo.InvariantCulture)));
            return list.Count > 40 ? text + " and " + Count(list.Count - 40) + " more" : text;
        }

        private static string Count(int count) => DrawTools.Count(count);
    }
}
