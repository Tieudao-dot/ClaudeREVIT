using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Vẽ shop, việc A8 "lần sửa": <c>create_revisions</c> (tạo lần sửa hoặc dùng lần sửa chưa phát hành, gắn vào ĐÚNG các tờ chỉ định, vẽ
    /// mây sửa đổi, đánh dấu đã phát hành) và <c>list_revisions</c> (chỉ đọc). Không đổi cách đánh số của dự án (chỉ đọc và báo). Trong cùng
    /// bước ghi, lệnh đọc lại mọi tờ: tờ nào ngoài danh sách bị đổi thì hoàn tác cả lệnh. Phát hành là việc khó đảo: cổng luôn hỏi
    /// (<see cref="WriteIntent.RequiringConfirmation"/>).
    /// </summary>
    internal static class ShopRevisionTools
    {
        public const string CreateRevisions = "create_revisions";
        public const string ListRevisions = "list_revisions";

        public static readonly IToolGroup Group = new ToolGroup(
            "shop-a8-revisions",
            new ToolEntry(CreateRevisions, "Lần sửa và mây sửa đổi", Create),
            new ToolEntry(ListRevisions, "Xem các lần sửa", CreateList));

        /// <summary>View vẽ mây được: không có view 3D, bảng thống kê, chú giải (mây trong chú giải không làm tờ tăng lần sửa).</summary>
        private static Nc3ViewKind[] CloudViews => ShopViews.PlanOrVertical.Concat(new[] { Nc3ViewKind.Drafting }).ToArray();

        private static StringSchema Text(string? description = null) => new StringSchema(description, 1, ToolLimits.MaxRevisionTextChars);

        private static StringSchema Short(string? description = null) => new StringSchema(description, 1, ToolLimits.MaxNameLength);

        private static ToolSpec Create()
        {
            ObjectSchema cloud = new ObjectSchema("view_id or sheet (number); box (2 corners), points or element_ids. mm: plan/sheet [x,y], section [along view, z].")
                .Optional("view_id", Schema.ElementId(string.Empty))
                .Optional("sheet", Short())
                .Optional("box", new ArraySchema(null, Schema.Point(string.Empty), 2, 2))
                .Optional("points", new ArraySchema(null, Schema.Point(string.Empty), 3, ToolLimits.MaxCloudPoints))
                .Optional("element_ids", new ArraySchema(null, Schema.ElementId(string.Empty), 1, ToolLimits.MaxVisibilityElements))
                .Optional("margin_mm", new NumberSchema(null, 0, ToolLimits.MaxCoordinateMm))
                .Optional("note", Text());
            ObjectSchema schema = new ObjectSchema()
                .Optional("revision_id", Schema.ElementId("Unissued revision, instead of description."))
                .Optional("description", Text("New revision."))
                .Optional("date", Short())
                .Optional("issued_by", Short())
                .Optional("issued_to", Short())
                .Optional("sequence", Short("list_revisions."))
                .Optional("sheets", new ArraySchema("Numbers of the only sheets that change.", Short(), 1, ToolLimits.MaxRevisionSheets))
                .Optional("clouds", new ArraySchema("Needs sheets.", cloud, 1, ToolLimits.MaxRevisionClouds))
                .Optional("issue", new BooleanSchema("Only if asked."));

            return new ToolSpec(
                CreateRevisions,
                "Create (or reuse) a revision, put it on exactly the given sheets, draw revision clouds, optionally issue it. Never changes project numbering.",
                schema,
                writes: true,
                destructive: false,
                prepare: args => context => Run(context, args));
        }

        private sealed class Cloud
        {
            public long ViewId;
            public string Where = string.Empty;
            public List<Vec3> Loop = new List<Vec3>();
            public string? Note;
        }

        private static JsonValue Run(ToolContext context, JsonValue args)
        {
            Args.ExactlyOne(args, "revision_id", "description");
            bool isNew = Args.Has(args, "description");
            if (!isNew && (Args.Has(args, "date") || Args.Has(args, "issued_by") || Args.Has(args, "issued_to") || Args.Has(args, "sequence")))
            {
                throw new ToolException("Invalid arguments: date, issued_by, issued_to and sequence are only for a new revision (description). Nothing was changed.");
            }

            bool issue = Args.Bool(args, "issue", false);
            List<string> wanted = Args.Has(args, "sheets") ? args["sheets"].Items.Select(v => (v.AsString ?? string.Empty).Trim()).ToList() : new List<string>();
            if (Args.Has(args, "clouds") && wanted.Count == 0)
            {
                throw new ToolException("Invalid arguments: clouds need sheets (the sheets that get this revision). Nothing was changed.");
            }

            VsA8Revisions data = context.Backend.VsA8ReadRevisions();
            VsA8Revision? existing = null;
            if (!isNew)
            {
                long id = args["revision_id"].AsInt64!.Value;
                existing = data.Revisions.FirstOrDefault(r => r.Id == id)
                    ?? throw new ToolException("revision_id: no revision has id " + id.ToString(CultureInfo.InvariantCulture) + ". Call list_revisions. Nothing was changed.");
                if (wanted.Count == 0 && !Args.Has(args, "clouds") && !issue)
                {
                    throw new ToolException("Invalid arguments: with revision_id give sheets, clouds or issue. Nothing was changed.");
                }

                if (existing.Issued)
                {
                    throw new ToolException("Revision " + Label(existing) + " is already issued: Revit does not allow new clouds on it, and AIchatREVIT does not change an issued "
                        + "revision. Create a new revision (description) instead. Nothing was changed.");
                }
            }

            long? sequenceId = null;
            string? sequence = Args.Str(args, "sequence");
            if (sequence != null)
            {
                VsA8Sequence found = data.Sequences.FirstOrDefault(s => string.Equals(s.Name.Trim(), sequence, StringComparison.OrdinalIgnoreCase))
                    ?? throw new ToolException("sequence: " + ToolErrors.NotFound("numbering sequence", sequence, data.Sequences.Select(s => s.Name)) + " Nothing was changed.");
                sequenceId = found.Id;
            }

            List<VsA8Sheet> targets = Targets(data, wanted);
            var notes = new List<string>();
            List<Cloud> clouds = Args.Has(args, "clouds") ? Clouds(context, args["clouds"], data, targets, notes) : new List<Cloud>();

            string description = Args.Str(args, "description") ?? existing!.Description;
            string? date = Args.Str(args, "date");
            string? by = Args.Str(args, "issued_by");
            string? to = Args.Str(args, "issued_to");
            int count = (isNew ? 1 : 0) + clouds.Count + targets.Count;
            var summary = new List<string> { (isNew ? "Tạo lần sửa «" + description + "»" : "Lần sửa «" + description + "»") };
            if (targets.Count > 0)
            {
                summary.Add("gắn vào " + targets.Count.ToString(CultureInfo.InvariantCulture) + " tờ");
            }

            if (clouds.Count > 0)
            {
                summary.Add(clouds.Count.ToString(CultureInfo.InvariantCulture) + " mây sửa đổi");
            }

            if (issue)
            {
                summary.Add("đánh dấu ĐÃ PHÁT HÀNH");
            }

            var ids = targets.Select(s => s.Id).ToList();
            if (existing != null && issue)
            {
                ids.Add(existing.Id);
            }

            var intent = new WriteIntent(CreateRevisions, Math.Max(1, count), false, string.Join("; ", summary) + ".",
                targets.Select(s => "Tờ " + s.Number + " - " + s.Name).ToList(), ids);
            if (issue)
            {
                // Lần sửa có sẵn có thể đã nằm trên tờ ngoài danh sách: phát hành cũng chốt nó trên các tờ đó, nên thẻ nêu ra.
                List<string> carrying = data.Sheets.Where(s => existing != null && s.RevisionIds.Contains(existing.Id)).Select(s => s.Number)
                    .Union(targets.Select(s => s.Number)).ToList();
                intent = intent.RequiringConfirmation("Lần sửa «" + description + "»" + (carrying.Count == 0 ? " (chưa nằm trên tờ nào)" : ", trên các tờ: " + string.Join(", ", carrying))
                    + ". Sau khi phát hành sẽ không thêm được mây sửa đổi và không sửa được thông tin lần sửa này; chỉ quay lại được bằng Ctrl+Z ngay sau đó.");
            }

            var cloudIds = new List<long>();
            long revisionId = 0;
            VsA8Revisions? final = null;
            WriteOutcome<bool> outcome = context.Write(intent, writer =>
            {
                // Đọc lại mốc so sánh ngay trước khi ghi: thẻ phát hành có thể mở lâu, khách sửa gì trong lúc đó không tính cho lệnh này.
                VsA8Revisions before = context.Backend.VsA8ReadRevisions();
                revisionId = existing?.Id ?? writer.VsA8CreateRevision(description, date, by, to, sequenceId);
                foreach (Cloud cloud in clouds)
                {
                    cloudIds.Add(writer.VsA8CreateCloud(cloud.ViewId, revisionId, cloud.Loop, cloud.Note));
                }

                writer.VsA8Regenerate();
                VsA8Revisions middle = context.Backend.VsA8ReadRevisions();
                foreach (VsA8Sheet target in targets)
                {
                    if (!middle.Sheets.Any(s => s.Id == target.Id && s.RevisionIds.Contains(revisionId)))
                    {
                        writer.VsA8AddSheetRevision(target.Id, revisionId);
                    }
                }

                if (issue)
                {
                    writer.VsA8IssueRevision(revisionId);
                }

                writer.VsA8Regenerate();
                final = context.Backend.VsA8ReadRevisions();
                CheckOnlyTargetsChanged(before, final, targets, revisionId);
                return true;
            });

            VsA8Revision created = final!.Revisions.First(r => r.Id == revisionId);
            JsonValue sheets = JsonValue.NewArray();
            foreach (VsA8Sheet target in targets)
            {
                VsA8Sheet now = final.Sheets.First(s => s.Id == target.Id);
                sheets.Append(JsonValue.NewObject()
                    .Add("number", target.Number)
                    .Add("name", target.Name)
                    .Add("before", target.CurrentNumber)
                    .Add("after", now.CurrentNumber)
                    .Add("had_it_already", target.RevisionIds.Contains(revisionId)));
            }

            JsonValue body = JsonValue.NewObject()
                .Add("revision", RevisionJson(created))
                .Add("numbering", NumberingName(final.Numbering))
                .Add("sheets", sheets)
                .Add("cloud_ids", Args.Ids(cloudIds))
                .Add("other_sheets_unchanged", final.Sheets.Count - targets.Count);
            if (notes.Count > 0)
            {
                body.Add("notes", JsonValue.ArrayOf(notes.Distinct()));
            }

            return DrawTools.Result(CreateRevisions, outcome.Warnings, body);
        }

        private static List<VsA8Sheet> Targets(VsA8Revisions data, List<string> wanted)
        {
            var result = new List<VsA8Sheet>();
            foreach (string number in wanted)
            {
                VsA8Sheet sheet = data.Sheets.FirstOrDefault(s => string.Equals(s.Number.Trim(), number, StringComparison.Ordinal))
                    ?? data.Sheets.FirstOrDefault(s => string.Equals(s.Number.Trim(), number, StringComparison.OrdinalIgnoreCase))
                    ?? throw new ToolException("sheets: " + ToolErrors.NotFound("sheet", number, data.Sheets.Select(s => s.Number)) + " Give sheet numbers. Nothing was changed.");
                if (!result.Contains(sheet))
                {
                    result.Add(sheet);
                }
            }

            return result;
        }

        /// <summary>Sau khi ghi: tờ ngoài danh sách không được đổi gì; tờ trong danh sách phải mang lần sửa.</summary>
        private static void CheckOnlyTargetsChanged(VsA8Revisions before, VsA8Revisions after, List<VsA8Sheet> targets, long revisionId)
        {
            var target = new HashSet<long>(targets.Select(t => t.Id));
            Dictionary<long, VsA8Sheet> old = before.Sheets.ToDictionary(s => s.Id);
            foreach (VsA8Sheet sheet in after.Sheets)
            {
                if (target.Contains(sheet.Id))
                {
                    if (!sheet.RevisionIds.Contains(revisionId))
                    {
                        throw new ToolException("Revit did not put the revision on sheet " + sheet.Number + "; nothing was changed.");
                    }
                }
                else if (old.TryGetValue(sheet.Id, out VsA8Sheet? was)
                    && (was.CurrentNumber != sheet.CurrentNumber || !new HashSet<long>(was.RevisionIds).SetEquals(sheet.RevisionIds)))
                {
                    throw new ToolException("This would also change the revisions of sheet " + sheet.Number + ", which is not in sheets; nothing was changed. "
                        + "Add that sheet to sheets if the user wants it, or draw the cloud on the sheet instead.");
                }
            }
        }

        private static List<Cloud> Clouds(ToolContext context, JsonValue list, VsA8Revisions data, List<VsA8Sheet> targets, List<string> notes)
        {
            var result = new List<Cloud>();
            IReadOnlyList<Nc3ViewInfo> views = context.Backend.GetNc3Views();
            int index = 0;
            foreach (JsonValue item in list.Items)
            {
                string path = Args.Path("clouds", index++);
                int targetsGiven = (Args.Has(item, "view_id") ? 1 : 0) + (Args.Has(item, "sheet") ? 1 : 0);
                int shapes = (Args.Has(item, "box") ? 1 : 0) + (Args.Has(item, "points") ? 1 : 0) + (Args.Has(item, "element_ids") ? 1 : 0);
                if (targetsGiven != 1 || shapes != 1)
                {
                    throw new ToolException("Invalid arguments: " + path + " needs exactly one of view_id, sheet and exactly one of box, points, element_ids. Nothing was changed.");
                }

                var cloud = new Cloud { Note = Args.Str(item, "note") };
                bool onSheet = Args.Has(item, "sheet");
                if (onSheet)
                {
                    VsA8Sheet sheet = Targets(data, new List<string> { Args.Str(item, "sheet")! })[0];
                    if (!targets.Any(t => t.Id == sheet.Id))
                    {
                        throw new ToolException(path + ": sheet " + sheet.Number + " is not in sheets; a cloud on it would change it. Nothing was changed.");
                    }

                    if (Args.Has(item, "element_ids"))
                    {
                        throw new ToolException(path + ": element_ids only work in model views, not on a sheet. Give box or points. Nothing was changed.");
                    }

                    cloud.ViewId = sheet.Id;
                    cloud.Where = "Sheet " + sheet.Number;
                }
                else
                {
                    Nc3ViewInfo view = ShopViews.Resolve(context, item, CloudViews);
                    cloud.ViewId = view.Id;
                    cloud.Where = "View \"" + view.Name + "\"";
                    IReadOnlyList<long> showing = context.Backend.VsA8SheetsShowing(view.Id);
                    List<string> outside = showing.Where(id => !targets.Any(t => t.Id == id))
                        .Select(id => data.Sheets.FirstOrDefault(s => s.Id == id)?.Number ?? id.ToString(CultureInfo.InvariantCulture)).ToList();
                    if (outside.Count > 0)
                    {
                        throw new ToolException(path + ": view \"" + view.Name + "\" (or a dependent of it) is also on sheet(s) " + string.Join(", ", outside)
                            + ", which are not in sheets; a cloud there would change them too. Add them to sheets (if the user wants) or draw the cloud on the sheet. Nothing was changed.");
                    }

                    if (showing.Count == 0)
                    {
                        notes.Add(cloud.Where + " is not on any sheet yet, so no sheet shows this cloud.");
                    }
                }

                Outline(context, item, path, cloud);
                result.Add(cloud);
            }

            return result;
        }

        private static void Outline(ToolContext context, JsonValue item, string path, Cloud cloud)
        {
            VsA5Frame frame = context.Backend.VsA5ViewFrame(cloud.ViewId);
            double? margin = Args.OptNum(item, "margin_mm");
            var points = new List<XY>();
            if (Args.Has(item, "points"))
            {
                points = item["points"].Items.Select(p => Args.PointMm(p)).Select(p => new XY(context.Units.Mm(p.X), context.Units.Mm(p.Y))).ToList();
                if (margin.HasValue)
                {
                    throw new ToolException(path + ": margin_mm only applies to box or element_ids. Nothing was changed.");
                }
            }
            else
            {
                double minU = double.MaxValue, minV = double.MaxValue, maxU = double.MinValue, maxV = double.MinValue;
                void Include(double u, double v)
                {
                    minU = Math.Min(minU, u);
                    maxU = Math.Max(maxU, u);
                    minV = Math.Min(minV, v);
                    maxV = Math.Max(maxV, v);
                }

                double extra = context.Units.Mm(margin ?? 0);
                if (Args.Has(item, "box"))
                {
                    foreach (JsonValue p in item["box"].Items)
                    {
                        XY mm = Args.PointMm(p);
                        Include(context.Units.Mm(mm.X), context.Units.Mm(mm.Y));
                    }
                }
                else
                {
                    List<long> ids = item["element_ids"].Items.Select(v => v.AsInt64!.Value).Distinct().ToList();
                    IReadOnlyList<VsA5Extent?> extents = context.Backend.VsA5Extents(ids);
                    for (int i = 0; i < ids.Count; i++)
                    {
                        VsA5Extent extent = extents[i] ?? throw new ToolException(path + ": element " + ids[i].ToString(CultureInfo.InvariantCulture)
                            + " does not exist or has no geometry. Nothing was changed.");
                        foreach (double x in new[] { extent.Min.X, extent.Max.X })
                        {
                            foreach (double y in new[] { extent.Min.Y, extent.Max.Y })
                            {
                                if (ShopViews.IsFlat(frame))
                                {
                                    Include(x, y);
                                }
                                else
                                {
                                    double u = new Vec3(x, y, 0).Dot(frame.Right);
                                    Include(u, extent.Min.Z);
                                    Include(u, extent.Max.Z);
                                }
                            }
                        }
                    }

                    extra = context.Units.Mm(margin ?? (ToolDefaults.CloudMarginPaperMm * Math.Max(1, frame.Scale)));
                }

                points = new List<XY> { new XY(minU - extra, maxV + extra), new XY(maxU + extra, maxV + extra), new XY(maxU + extra, minV - extra), new XY(minU - extra, minV - extra) };
            }

            double smallest = context.Units.Mm(1);

            // Đỉnh trùng liền nhau (vd lặp đỉnh đầu để "khép vòng") làm Revit không dựng được đoạn thẳng: bỏ bớt.
            points = ShopSet.WithoutRepeatedPoints(points, smallest);
            if (points.Count < 3)
            {
                throw new ToolException(path + ": the cloud outline has no area: it needs at least 3 different points. Nothing was changed.");
            }

            double width = points.Max(p => p.X) - points.Min(p => p.X);
            double height = points.Max(p => p.Y) - points.Min(p => p.Y);
            if (width < smallest || height < smallest || Math.Abs(ShopSet.SignedArea(points)) < smallest * smallest)
            {
                throw new ToolException(path + ": the cloud outline has no area. Give opposite corners that differ in both directions. Nothing was changed.");
            }

            cloud.Loop = ShopSet.Clockwise(points).Select(p => ShopViews.ToModelInternal(frame, p.X, p.Y)).ToList();
        }

        private static string Label(VsA8Revision revision) =>
            (revision.Number ?? revision.Sequence.ToString(CultureInfo.InvariantCulture)) + " (\"" + revision.Description + "\")";

        private static string NumberingName(VsA8Numbering numbering) => numbering == VsA8Numbering.PerSheet ? "per_sheet" : "per_project";

        private static JsonValue RevisionJson(VsA8Revision revision)
        {
            JsonValue json = JsonValue.NewObject()
                .Add("id", revision.Id)
                .Add("seq", revision.Sequence)
                .Add("description", revision.Description)
                .Add("date", revision.Date)
                .Add("issued", revision.Issued);
            if (revision.Number != null)
            {
                json.Add("number", revision.Number);
            }

            if (revision.IssuedBy.Length > 0)
            {
                json.Add("issued_by", revision.IssuedBy);
            }

            if (revision.IssuedTo.Length > 0)
            {
                json.Add("issued_to", revision.IssuedTo);
            }

            return json;
        }

        private static ToolSpec CreateList()
        {
            return new ToolSpec(
                ListRevisions,
                "Numbering mode, sequences, revisions with their sheets.",
                new ObjectSchema(),
                writes: false,
                destructive: false,
                prepare: args => context => List(context));
        }

        private static JsonValue List(ToolContext context)
        {
            VsA8Revisions data = context.Backend.VsA8ReadRevisions();
            JsonValue sequences = JsonValue.NewArray();
            foreach (VsA8Sequence sequence in data.Sequences)
            {
                sequences.Append(JsonValue.NewObject().Add("name", sequence.Name).Add("type", sequence.Numeric ? "number" : "letter"));
            }

            JsonValue revisions = JsonValue.NewArray();
            foreach (VsA8Revision revision in data.Revisions.Reverse().Take(ToolLimits.MaxListedRevisions))
            {
                List<string> on = data.Sheets.Where(s => s.RevisionIds.Contains(revision.Id)).Select(s => s.Number).ToList();
                JsonValue json = RevisionJson(revision).Add("sheets", JsonValue.ArrayOf(on.Take(ToolLimits.MaxRevisionSheets)));
                if (on.Count > ToolLimits.MaxRevisionSheets)
                {
                    json.Add("sheet_count", on.Count);
                }

                revisions.Append(json);
            }

            JsonValue current = JsonValue.NewObject();
            List<VsA8Sheet> revised = data.Sheets.Where(s => s.CurrentId.HasValue).ToList();
            foreach (VsA8Sheet sheet in revised.Take(ToolLimits.MaxRevisionSheets))
            {
                current.Add(sheet.Number, sheet.CurrentNumber);
            }

            JsonValue body = JsonValue.NewObject()
                .Add("numbering", NumberingName(data.Numbering))
                .Add("sequences", sequences)
                .Add("total", data.Revisions.Count)
                .Add("revisions", revisions)
                .Add("current_by_sheet", current);
            if (revised.Count > ToolLimits.MaxRevisionSheets)
            {
                body.Add("revised_sheet_count", revised.Count);
            }

            // Lệnh này không có trang hay bộ lọc: quá trần thì tự cắt danh sách (kèm tổng số) thay vì báo lỗi mãi.
            return ResultFit.Fit(body, ToolLimits.MaxResultChars);
        }
    }
}
