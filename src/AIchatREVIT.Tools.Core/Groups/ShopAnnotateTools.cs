using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Vẽ shop A5: ghi chú chữ, ký hiệu cao độ, nét và vùng tô chi tiết. Mỗi lệnh một bước Ctrl+Z.</summary>
    internal static class ShopAnnotateTools
    {
        public const string CreateTextNotes = "create_text_notes";
        public const string CreateSpotElevations = "create_spot_elevations";
        public const string CreateDetailItems = "create_detail_items";

        private static readonly string[] FaceNames = { "top", "bottom" };

        public static readonly IToolGroup Group = new ToolGroup(
            "shop-a5-note",
            new ToolEntry(CreateTextNotes, "Ghi chú chữ", TextNotes),
            new ToolEntry(CreateSpotElevations, "Ghi cao độ", Spots),
            new ToolEntry(CreateDetailItems, "Vẽ nét chi tiết", Details));

        private static readonly Nc3ViewKind[] NoteViews = ShopViews.Graphical.Where(k => k != Nc3ViewKind.ThreeD).Concat(new[] { Nc3ViewKind.Sheet }).ToArray();

        private static readonly Nc3ViewKind[] DetailViews = ShopViews.Graphical.Where(k => k != Nc3ViewKind.ThreeD).ToArray();

        // ------------------------------------------------------------------ create_text_notes

        private static ToolSpec TextNotes()
        {
            ObjectSchema note = new ObjectSchema("One note.")
                .Required("text", new StringSchema("Text; \\n for a new line.", 1, ToolLimits.MaxTextNoteChars))
                .Required("at", Schema.Point("Upper left corner."))
                .Optional("leader_to", Schema.Point("Arrow tip of a leader."));
            ObjectSchema schema = ShopViews.WithView(new ObjectSchema())
                .Optional("text_type", Schema.Name("Existing text type name. Default: project default."))
                .Required("notes", new ArraySchema("Notes.", note, 1, ToolLimits.MaxTextNotes));

            return new ToolSpec(
                CreateTextNotes,
                "Write text notes (optional leader) in a view or on a sheet. " + ShopViews.PointHelp + " One undo step.",
                schema,
                writes: true,
                destructive: false,
                prepare: args => context => TextNotesRun(context, args));
        }

        private static JsonValue TextNotesRun(ToolContext context, JsonValue args)
        {
            Args.NotBoth(args, "view", "view_id");
            Nc3ViewInfo view = ShopViews.Resolve(context, args, NoteViews);
            VsA5Frame frame = context.Backend.VsA5ViewFrame(view.Id);
            VsA5Named type = Style(context, VsA5StyleKind.TextNote, Args.Str(args, "text_type"), "text_type", "text type")!;
            var notes = new List<VsA5TextNote>();
            for (int i = 0; i < args["notes"].Count; i++)
            {
                JsonValue raw = args["notes"][i];
                string text = (Args.Str(raw, "text") ?? string.Empty).Trim();
                if (text.Length == 0)
                {
                    throw new ToolException("Invalid arguments: " + Args.Path("notes", i) + ".text is empty. Nothing was changed.");
                }

                notes.Add(new VsA5TextNote
                {
                    ViewId = view.Id,
                    TypeId = type.Id,
                    // Revit ngắt dòng bằng CR (tài liệu TextNote.Create), không phải LF.
                    Text = text.Replace("\r\n", "\n").Replace('\n', '\r'),
                    At = ShopViews.ToModel(context, frame, Args.PointMm(raw["at"])),
                    LeaderEnd = Args.Has(raw, "leader_to") ? ShopViews.ToModel(context, frame, Args.PointMm(raw["leader_to"])) : (Vec3?)null,
                });
            }

            var intent = new WriteIntent(CreateTextNotes, notes.Count, false,
                "Ghi " + DrawTools.Count(notes.Count) + " ghi chú ở view \"" + view.Name + "\".");
            WriteOutcome<List<long>> outcome = context.Write(intent, writer => context.Steps(notes, n => writer.VsA5CreateTextNote(n)));
            return DrawTools.Result(CreateTextNotes, outcome.Warnings, JsonValue.NewObject()
                .Add("created", outcome.Value.Count)
                .Add("view", ShopViews.ViewRef(view))
                .Add("text_type", type.Name)
                .Add("ids", Args.Ids(outcome.Value)));
        }

        /// <summary>Kiểu có sẵn theo tên; không có tên thì mặc định của dự án (rồi loại đầu). Không có kiểu nào thì lỗi.</summary>
        internal static VsA5Named? Style(ToolContext context, VsA5StyleKind kind, string? wanted, string path, string what, bool optional = false)
        {
            IReadOnlyList<VsA5Named> styles = context.Backend.VsA5Styles(kind);
            if (string.IsNullOrEmpty(wanted))
            {
                VsA5Named? fallback = styles.FirstOrDefault(s => s.IsDefault) ?? styles.FirstOrDefault();
                if (fallback == null && !optional)
                {
                    throw new ToolException(path + ": the project has no " + what + " loaded. Ask the user to load one in Revit. Nothing was changed.");
                }

                return fallback;
            }

            List<VsA5Named> found = styles.Where(s => string.Equals(s.Name, wanted, StringComparison.OrdinalIgnoreCase)).ToList();
            if (found.Count == 1)
            {
                return found[0];
            }

            throw new ToolException(path + ": " + (found.Count > 1
                ? "several " + what + "s are named \"" + wanted + "\"; ask the user to rename them. "
                : ToolErrors.NotFound(what, wanted!, styles.Select(s => s.Name)) + " ") + "Nothing was changed.");
        }

        // ------------------------------------------------------------------ create_spot_elevations

        private static ToolSpec Spots()
        {
            ObjectSchema target = new ObjectSchema("One elevation mark.")
                .Required("element_id", Schema.ElementId("Element whose face is marked (floor, roof, ceiling, wall, beam, foundation)."))
                .Required("at", Schema.Point("Where the mark goes, on the element."))
                .Optional("face", new StringSchema("top (default) or bottom face.", allowed: FaceNames));
            ObjectSchema schema = ShopViews.WithView(new ObjectSchema())
                .Optional("spot_type", Schema.Name("Existing spot elevation type name."))
                .Optional("leader", new BooleanSchema("Draw a leader.", false))
                .Required("targets", new ArraySchema("Marks.", target, 1, ToolLimits.MaxSpotElevations));

            return new ToolSpec(
                CreateSpotElevations,
                "Spot elevations on element faces in a plan, section or elevation. " + ShopViews.PointHelp + " Returns each id and the face's elevation in mm. One undo step.",
                schema,
                writes: true,
                destructive: false,
                prepare: args => context => SpotsRun(context, args));
        }

        private static JsonValue SpotsRun(ToolContext context, JsonValue args)
        {
            Args.NotBoth(args, "view", "view_id");
            Nc3ViewInfo view = ShopViews.Resolve(context, args, ShopViews.PlanOrVertical);
            VsA5Frame frame = context.Backend.VsA5ViewFrame(view.Id);
            VsA5Named? type = Style(context, VsA5StyleKind.SpotElevation, Args.Str(args, "spot_type"), "spot_type", "spot elevation type", optional: true);
            bool leader = Args.Bool(args, "leader", false);
            var spots = new List<VsA5Spot>();
            var ids = new List<long>();
            for (int i = 0; i < args["targets"].Count; i++)
            {
                JsonValue raw = args["targets"][i];
                long id = raw["element_id"].AsInt64!.Value;
                ids.Add(id);
                spots.Add(new VsA5Spot
                {
                    ViewId = view.Id,
                    ElementId = id,
                    Bottom = string.Equals(Args.Str(raw, "face"), "bottom", StringComparison.Ordinal),
                    At = ShopViews.ToModel(context, frame, Args.PointMm(raw["at"])),
                    TypeId = type?.Id,
                    Leader = leader,
                    LeaderLength = context.Units.Mm(ToolDefaults.DimensionFirstOffsetPaperMm) * Math.Max(1, frame.Scale),
                });
            }

            IReadOnlyList<VsA5Extent?> extents = context.Backend.VsA5Extents(ids);
            for (int i = 0; i < ids.Count; i++)
            {
                if (extents[i] == null)
                {
                    throw new ToolException(Args.Path("targets", i) + ".element_id: element " + ids[i].ToString(CultureInfo.InvariantCulture)
                        + " does not exist or has no geometry. Call list_elements. Nothing was changed.");
                }
            }

            var intent = new WriteIntent(CreateSpotElevations, spots.Count, false,
                "Ghi " + DrawTools.Count(spots.Count) + " cao độ ở view \"" + view.Name + "\".");
            WriteOutcome<List<VsA5CreatedSpot>> outcome = context.Write(intent, writer => context.Steps(spots, s => writer.VsA5CreateSpot(s)));

            JsonValue list = JsonValue.NewArray();
            for (int i = 0; i < spots.Count; i++)
            {
                list.Append(JsonValue.NewObject()
                    .Add("id", outcome.Value[i].Id)
                    .Add("element_id", spots[i].ElementId)
                    .Add("elevation_mm", context.MmJson(outcome.Value[i].Elevation)));
            }

            return DrawTools.Result(CreateSpotElevations, outcome.Warnings, JsonValue.NewObject()
                .Add("created", outcome.Value.Count)
                .Add("view", ShopViews.ViewRef(view))
                .Add("marks", list));
        }

        // ------------------------------------------------------------------ create_detail_items

        private static ToolSpec Details()
        {
            ObjectSchema line = new ObjectSchema("Line.")
                .Required("from", Schema.Point("Start."))
                .Required("to", Schema.Point("End."))
                .Optional("style", Schema.Name("Line style name."));
            ObjectSchema region = new ObjectSchema("Filled region.")
                .Required("boundary", new ArraySchema("Corners.", Schema.Point("Corner."), 3, ToolLimits.MaxRegionPoints))
                .Optional("type", Schema.Name("Filled region type name."));
            ObjectSchema component = new ObjectSchema("Detail component.")
                .Required("type", Schema.Name("Loaded detail component \"Family: Type\"."))
                .Required("at", Schema.Point("Position."))
                .Optional("rotation_deg", new NumberSchema("Rotation.", -ToolLimits.MaxRotationDeg, ToolLimits.MaxRotationDeg, defaultValue: 0));
            ObjectSchema schema = ShopViews.WithView(new ObjectSchema())
                .Optional("lines", new ArraySchema("Detail lines.", line, 1, ToolLimits.MaxDetailItems))
                .Optional("regions", new ArraySchema("Filled regions.", region, 1, ToolLimits.MaxDetailItems))
                .Optional("components", new ArraySchema("Detail components.", component, 1, ToolLimits.MaxDetailItems));

            return new ToolSpec(
                CreateDetailItems,
                "Draw detail lines, filled regions and loaded detail components in a view (only in that view, not the model). " + ShopViews.PointHelp + " One undo step.",
                schema,
                writes: true,
                destructive: false,
                prepare: args => context => DetailsRun(context, args));
        }

        private static JsonValue DetailsRun(ToolContext context, JsonValue args)
        {
            Args.NotBoth(args, "view", "view_id");
            int lines = Args.Has(args, "lines") ? args["lines"].Count : 0;
            int regions = Args.Has(args, "regions") ? args["regions"].Count : 0;
            int components = Args.Has(args, "components") ? args["components"].Count : 0;
            if (lines + regions + components == 0)
            {
                throw new ToolException("Invalid arguments: give lines, regions or components. Nothing was changed.");
            }

            Nc3ViewInfo view = ShopViews.Resolve(context, args, DetailViews);
            VsA5Frame frame = context.Backend.VsA5ViewFrame(view.Id);
            double min = context.Units.Mm(ToolLimits.MinSegmentMm);

            var linePlans = new List<(Vec3 From, Vec3 To, long? Style)>();
            for (int i = 0; i < lines; i++)
            {
                JsonValue raw = args["lines"][i];
                XY a = Args.PointMm(raw["from"]);
                XY b = Args.PointMm(raw["to"]);
                if (a.DistanceTo(b) < ToolLimits.MinSegmentMm)
                {
                    throw new ToolException("Invalid arguments: " + Args.Path("lines", i) + " is shorter than " + ToolContext.Text(ToolLimits.MinSegmentMm) + " mm. Nothing was changed.");
                }

                long? style = Args.Has(raw, "style")
                    ? Style(context, VsA5StyleKind.LineStyle, Args.Str(raw, "style"), Args.Path("lines", i) + ".style", "line style")!.Id
                    : (long?)null;
                linePlans.Add((ShopViews.ToModel(context, frame, a), ShopViews.ToModel(context, frame, b), style));
            }

            var regionPlans = new List<(long Type, List<Vec3> Boundary)>();
            for (int i = 0; i < regions; i++)
            {
                JsonValue raw = args["regions"][i];
                List<XY> points = raw["boundary"].Items.Select(Args.PointMm).ToList();
                string? problem = PolygonCheck.Problem(points, ToolLimits.MinSegmentMm);
                if (problem != null)
                {
                    throw new ToolException("Invalid arguments: " + Args.Path("regions", i) + ".boundary " + problem + ". Nothing was changed.");
                }

                long type = Style(context, VsA5StyleKind.FilledRegion, Args.Str(raw, "type"), Args.Path("regions", i) + ".type", "filled region type")!.Id;
                regionPlans.Add((type, points.Select(p => ShopViews.ToModel(context, frame, p)).ToList()));
            }

            var componentPlans = new List<(long Type, Vec3 At, double Rotation)>();
            for (int i = 0; i < components; i++)
            {
                JsonValue raw = args["components"][i];
                long type = Style(context, VsA5StyleKind.DetailComponent, Args.Str(raw, "type"), Args.Path("components", i) + ".type", "detail component")!.Id;
                componentPlans.Add((type, ShopViews.ToModel(context, frame, Args.PointMm(raw["at"])),
                    context.Units.ToInternal(Args.Num(raw, "rotation_deg", 0), Quantity.Angle)));
            }

            var intent = new WriteIntent(CreateDetailItems, lines + regions + components, false,
                "Vẽ chi tiết ở view \"" + view.Name + "\": " + DrawTools.Count(lines) + " nét, " + DrawTools.Count(regions) + " vùng tô, "
                + DrawTools.Count(components) + " chi tiết.");
            var work = new List<Func<IRevitWriter, long>>();
            work.AddRange(linePlans.Select(l => (Func<IRevitWriter, long>)(w => w.VsA5CreateDetailLine(view.Id, l.From, l.To, l.Style))));
            work.AddRange(regionPlans.Select(r => (Func<IRevitWriter, long>)(w => w.VsA5CreateRegion(view.Id, r.Type, r.Boundary))));
            work.AddRange(componentPlans.Select(c => (Func<IRevitWriter, long>)(w => w.VsA5PlaceDetail(view.Id, c.Type, c.At, c.Rotation))));
            WriteOutcome<List<long>> outcome = context.Write(intent, writer => context.Steps(work, make => make(writer)));

            return DrawTools.Result(CreateDetailItems, outcome.Warnings, JsonValue.NewObject()
                .Add("view", ShopViews.ViewRef(view))
                .Add("line_ids", Args.Ids(outcome.Value.Take(lines)))
                .Add("region_ids", Args.Ids(outcome.Value.Skip(lines).Take(regions)))
                .Add("component_ids", Args.Ids(outcome.Value.Skip(lines + regions))));
        }
    }
}
