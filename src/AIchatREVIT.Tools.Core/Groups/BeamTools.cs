using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Đợt nâng cấp N2: đặt dầm (family Structural Framing). Đăng ký ở ToolGroups.cs (// nc2).</summary>
    internal static class BeamTools
    {
        public const string CreateBeams = "create_beams";

        public static readonly IToolGroup Group = new ToolGroup(
            "nc2-beam",
            new ToolEntry(CreateBeams, "Vẽ dầm", Beams));

        private static ToolSpec Beams()
        {
            ObjectSchema segment = new ObjectSchema("One beam.")
                .Required("start", Schema.Point("Start of the beam's location line."))
                .Required("end", Schema.Point("End of the beam's location line."))
                .Optional("start_offset_mm", Schema.Offset("Height of this beam's start end relative to the level, in mm. Default: z_offset_mm. Different start and end heights make a sloping beam."))
                .Optional("end_offset_mm", Schema.Offset("Height of this beam's end relative to the level, in mm. Default: z_offset_mm."));
            ObjectSchema schema = new ObjectSchema()
                .Optional("level", Schema.Name("Reference level name (exact, from list_levels). Same as base_level; give one of them."))
                .Optional("base_level", Schema.Name("Same as level."))
                .Optional("beam_type", Schema.Name("Beam type, \"Family: Type\" or the type name (from list_types kind=beam). Default: the project's default beam type, if any."))
                .Required("segments", new ArraySchema("Beams to create, one per segment.", segment, 1, ToolLimits.MaxBeams))
                .Optional("z_offset_mm", Schema.Offset("Height of both beam ends relative to the level, in mm (Start / End Level Offset). Default 0: the beam top is at the level."));

            return new ToolSpec(
                CreateBeams,
                "Create straight beams (Structural Framing family) between two points on a level, in one undo step. Coordinates in mm "
                + "from the project's internal origin. Beams need a Structural Framing family loaded in the project (list_types kind=beam). "
                + "Both ends sit at z_offset_mm above the level, or each end at its own start_offset_mm / end_offset_mm (a sloping beam). "
                + "Returns each beam's id, actual length, level offsets and start_z_mm / end_z_mm in mm.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    string baseLevelName = DrawTools.BaseLevelName(args);
                    List<(XY Start, XY End)> segments = PlanSegments(args["segments"]);
                    List<JsonValue> items = args["segments"].Items.ToList();
                    return context =>
                    {
                        LevelInfo level = context.FindLevel(baseLevelName, "level");
                        if (context.Backend.GetTypes(TypeKind.Beam).Count == 0)
                        {
                            throw new ToolException("beam_type: the project has no beam type loaded (no Structural Framing family). Ask the user to load one "
                                + "in Revit (Insert > Load Family > Structural > Framing), then call list_types kind=beam. Nothing was changed.");
                        }

                        TypeInfo type = context.FindType(TypeKind.Beam, Args.Str(args, "beam_type"), "beam_type", "Call list_types with kind=beam.");
                        double offset = context.Units.Mm(Args.Num(args, "z_offset_mm"));
                        var intent = new WriteIntent(CreateBeams, segments.Count, false, "Vẽ " + DrawTools.Count(segments.Count) + " dầm.");
                        WriteOutcome<List<CreatedBeam>> outcome = context.Write(intent, writer => context.Steps(segments, (s, index) => writer.CreateBeam(new BeamRequest
                        {
                            Start = DrawTools.ToInternal(context, s.Start),
                            End = DrawTools.ToInternal(context, s.End),
                            TypeId = type.Id,
                            LevelId = level.Id,
                            LevelOffset = offset,
                            StartOffset = Args.Has(items[index], "start_offset_mm") ? context.Units.Mm(Args.Num(items[index], "start_offset_mm")) : (double?)null,
                            EndOffset = Args.Has(items[index], "end_offset_mm") ? context.Units.Mm(Args.Num(items[index], "end_offset_mm")) : (double?)null,
                        })));

                        JsonValue list = JsonValue.NewArray();
                        for (int i = 0; i < outcome.Value.Count; i++)
                        {
                            CreatedBeam beam = outcome.Value[i];
                            JsonValue item = JsonValue.NewObject()
                                .Add("id", beam.Id)
                                .Add("start", DrawTools.PointMmJson(segments[i].Start))
                                .Add("end", DrawTools.PointMmJson(segments[i].End))
                                .Add("length_mm", context.MmJson(beam.Length));
                            if (beam.StartOffset.HasValue)
                            {
                                item.Add("start_level_offset_mm", context.MmJson(beam.StartOffset.Value))
                                    .Add("start_z_mm", context.MmJson(level.ProjectElevation + beam.StartOffset.Value));
                            }

                            if (beam.EndOffset.HasValue)
                            {
                                item.Add("end_level_offset_mm", context.MmJson(beam.EndOffset.Value))
                                    .Add("end_z_mm", context.MmJson(level.ProjectElevation + beam.EndOffset.Value));
                            }

                            list.Append(item);
                        }

                        return DrawTools.Result(CreateBeams, outcome.Warnings, JsonValue.NewObject()
                            .Add("created", outcome.Value.Count)
                            .Add("level", level.Name)
                            .Add("level_elevation_mm", context.MmJson(level.Elevation))
                            .Add("beam_type", type.FullName)
                            .Add("z_offset_mm", context.MmJson(offset))
                            .Add("beams", list));
                    };
                });
        }

        private static List<(XY Start, XY End)> PlanSegments(JsonValue segments)
        {
            var planned = new List<(XY Start, XY End)>();
            for (int i = 0; i < segments.Count; i++)
            {
                XY start = Args.PointMm(segments[i]["start"]);
                XY end = Args.PointMm(segments[i]["end"]);
                if (start.DistanceTo(end) < ToolLimits.MinSegmentMm)
                {
                    throw new ToolException("Invalid arguments: " + Args.Path("segments", i) + " is shorter than "
                        + ToolLimits.MinSegmentMm.ToString(CultureInfo.InvariantCulture) + " mm (start and end are almost the same point). Nothing was changed.");
                }

                planned.Add((start, end));
            }

            return planned;
        }
    }
}
