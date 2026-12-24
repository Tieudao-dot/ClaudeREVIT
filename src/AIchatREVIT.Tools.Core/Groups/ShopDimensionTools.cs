using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Vẽ shop A5: tự ghi kích thước mặt bằng. Lớp lệnh xếp chuỗi (<see cref="PlanDimensionLayout"/>, hàm thuần), Revit tạo từng
    /// đường; số Revit đo khác số tính từ hình học thì cả lệnh hoàn tác.
    /// </summary>
    internal static class ShopDimensionTools
    {
        public const string AutoDimensionPlan = "auto_dimension_plan";

        private static readonly string[] SideNames = { "bottom", "top", "left", "right" };
        private static readonly string[] StringNames = { "openings", "walls", "grids", "overall" };

        public static readonly IToolGroup Group = new ToolGroup(
            "shop-a5-dimension",
            new ToolEntry(AutoDimensionPlan, "Tự ghi kích thước mặt bằng", Spec));

        private static ToolSpec Spec()
        {
            ObjectSchema schema = ShopViews.WithView(new ObjectSchema())
                .Optional("sides", new ArraySchema("Default all four.", new StringSchema(null, allowed: SideNames), 1, SideNames.Length))
                .Optional("strings", new ArraySchema("Chains, inner to outer: door/window openings, walls and columns, grids, overall. Default all.",
                    new StringSchema(null, allowed: StringNames), 1, StringNames.Length))
                .Optional("first_offset_mm", new NumberSchema("On paper: first chain from the building.", 0, ToolLimits.MaxCoordinateMm,
                    defaultValue: ToolDefaults.DimensionFirstOffsetPaperMm, exclusiveMinimum: true))
                .Optional("spacing_mm", new NumberSchema("On paper: between chains.", 0, ToolLimits.MaxCoordinateMm,
                    defaultValue: ToolDefaults.DimensionSpacingPaperMm, exclusiveMinimum: true))
                .Optional("dimension_type", Schema.Name("Linear dimension type (list_types kind=dimension)."));

            return new ToolSpec(
                AutoDimensionPlan,
                "Dimension a plan view automatically around the building (straight walls along X or Y; the project rules decide the standard). Paper distances are multiplied by the view scale. "
                + "Returns each chain with side, segments and total in mm; check them against the model. One undo step.",
                schema,
                writes: true,
                destructive: false,
                prepare: args => context => Run(context, args));
        }

        private static JsonValue Run(ToolContext context, JsonValue args)
        {
            Args.NotBoth(args, "view", "view_id");
            Nc3ViewInfo view = ShopViews.Resolve(context, args, ShopViews.Plans);
            List<DimensionSide> sides = Args.Has(args, "sides")
                ? args["sides"].Items.Select(v => (DimensionSide)Array.IndexOf(SideNames, v.AsString)).Distinct().ToList()
                : new List<DimensionSide> { DimensionSide.Bottom, DimensionSide.Top, DimensionSide.Left, DimensionSide.Right };
            List<DimensionString> strings = Args.Has(args, "strings")
                ? args["strings"].Items.Select(v => (DimensionString)Array.IndexOf(StringNames, v.AsString)).Distinct().ToList()
                : new List<DimensionString> { DimensionString.Openings, DimensionString.Walls, DimensionString.Grids, DimensionString.Overall };
            long? typeId = DimensionType(context, Args.Str(args, "dimension_type"), out string? typeName);

            VsA5Frame frame = context.Backend.VsA5ViewFrame(view.Id);
            double scale = Math.Max(1, frame.Scale);
            double tolerance = context.Units.Mm(ToolLimits.PointToleranceMm);
            VsA5PlanModel model = context.Backend.VsA5PlanElements(view.Id);
            double maxSine = Math.Sin(context.Units.ToInternal(ToolLimits.DimensionParallelToleranceDeg, Quantity.Angle));
            List<Nc4Grid> grids = context.Backend.Nc4ListGrids()
                .Where(g => model.VisibleGridIds == null || model.VisibleGridIds.Contains(g.Id)).ToList();
            List<Nc4Grid> squareGrids = grids.Where(g => g.IsStraight && PlanDimensionLayout.IsSquare(g.Start, g.End, maxSine)).ToList();
            List<DimColumn> columns = model.Columns.Where(c => PlanDimensionLayout.IsSquare(new XY(0, 0), c.Facing, maxSine)).ToList();
            List<long> slanted = model.Walls.Where(w => !PlanDimensionLayout.IsSquare(w.Start, w.End, maxSine)).Select(w => w.Id).ToList();
            List<string> left = NotDimensioned(model.SkippedWalls, slanted, model.Columns.Count - columns.Count, grids.Count - squareGrids.Count);
            var input = new DimensionLayoutInput
            {
                Walls = model.Walls,
                Openings = model.Openings,
                Columns = columns,
                Grids = squareGrids.Select(g => new DimGrid(g.Id, g.Start, g.End)).ToList(),
                FirstOffset = context.Units.Mm(Args.Num(args, "first_offset_mm", ToolDefaults.DimensionFirstOffsetPaperMm) * scale),
                Spacing = context.Units.Mm(Args.Num(args, "spacing_mm", ToolDefaults.DimensionSpacingPaperMm) * scale),
                SideBand = context.Units.Mm(ToolDefaults.SideBandMm),
                Tolerance = tolerance,
                MaxSine = maxSine,
            };
            IReadOnlyList<DimensionChain> chains = PlanDimensionLayout.Arrange(input, sides, strings);
            if (chains.Count == 0)
            {
                throw new ToolException("Nothing to dimension in view \"" + view.Name + "\" on these sides: it needs straight walls along X or Y, columns or grids visible in the view. "
                    + string.Concat(left.Select(n => n + " ")) + "Nothing was changed.");
            }

            double shortSegment = context.Units.Mm(ToolDefaults.ShortSegmentPaperMm * scale);
            List<VsA5DimensionRequest> requests = chains.Select(c => new VsA5DimensionRequest
            {
                ViewId = view.Id,
                TypeId = typeId,
                LineStart = new Vec3(c.LineStart.X, c.LineStart.Y, frame.PlanZ),
                LineEnd = new Vec3(c.LineEnd.X, c.LineEnd.Y, frame.PlanZ),
                Axis = new Vec3(c.Axis.X, c.Axis.Y, 0),
                References = c.References,
                Tolerance = tolerance,
                ShortSegment = shortSegment,
                TextShift = context.Units.Mm(ToolDefaults.ShortSegmentShiftPaperMm * scale),
            }).ToList();

            var intent = new WriteIntent(AutoDimensionPlan, requests.Count, false,
                "Tự ghi " + DrawTools.Count(requests.Count) + " đường kích thước ở view \"" + view.Name + "\".");
            WriteOutcome<List<VsA5CreatedDimension>> outcome = context.Write(intent, writer => context.Steps(requests, (request, i) =>
            {
                VsA5CreatedDimension created = writer.VsA5CreateDimension(request);
                Verify(context, AutoDimensionPlan, chains[i].Segments, created, tolerance);
                return created;
            }));

            JsonValue list = JsonValue.NewArray();
            int length = 0;
            int shown = 0;
            for (int i = 0; i < chains.Count; i++)
            {
                DimensionChain chain = chains[i];
                VsA5CreatedDimension created = outcome.Value[i];
                JsonValue segments = JsonValue.NewArray();
                foreach (double value in created.Values)
                {
                    segments.Append(context.MmJson(value));
                }

                JsonValue item = JsonValue.NewObject()
                    .Add("id", created.Id)
                    .Add("side", SideNames[(int)chain.Side])
                    .Add("string", StringNames[(int)chain.Kind])
                    .Add("segments_mm", segments)
                    .Add("total_mm", context.MmJson(created.Values.Sum()));
                length += item.ToJson().Length + 1;
                if (length > ToolLimits.MaxResultChars / 2)
                {
                    break;
                }

                list.Append(item);
                shown++;
            }

            JsonValue body = JsonValue.NewObject()
                .Add("created", outcome.Value.Count)
                .Add("view", ShopViews.ViewRef(view))
                .Add("dimension_type", typeName)
                .Add("dimensions", list)
                .Add("text_moved", outcome.Value.Sum(d => d.Shifted));
            var notes = new List<string>(left);

            if (shown < outcome.Value.Count)
            {
                notes.Add("Only the first " + DrawTools.Count(shown) + " chains are listed; all were created.");
            }

            if (notes.Count > 0)
            {
                body.Add("note", string.Join(" ", notes));
            }

            return DrawTools.Result(AutoDimensionPlan, outcome.Warnings, body);
        }

        /// <summary>Phần tự ghi không làm được, để trợ lý nói lại cho người dùng (không bỏ im lặng).</summary>
        private static List<string> NotDimensioned(int skippedWalls, IReadOnlyList<long> slantedWalls, int rotatedColumns, int otherGrids)
        {
            var notes = new List<string>();
            if (skippedWalls > 0)
            {
                notes.Add(DrawTools.Count(skippedWalls) + " walls were skipped (curved, curtain, or no flat faces).");
            }

            if (slantedWalls.Count > 0)
            {
                notes.Add(DrawTools.Count(slantedWalls.Count) + " walls not along X or Y are not dimensioned (ids "
                    + string.Join(", ", slantedWalls.Take(10).Select(i => i.ToString(CultureInfo.InvariantCulture)))
                    + (slantedWalls.Count > 10 ? ", …" : string.Empty) + "); add their dimensions by hand.");
            }

            if (rotatedColumns > 0)
            {
                notes.Add(DrawTools.Count(rotatedColumns) + " rotated columns are not dimensioned.");
            }

            if (otherGrids > 0)
            {
                notes.Add(DrawTools.Count(otherGrids) + " grids that are curved or not along X or Y are not dimensioned.");
            }

            return notes;
        }

        internal static long? DimensionType(ToolContext context, string? wanted, out string? name)
        {
            name = null;
            if (string.IsNullOrEmpty(wanted) && !context.Backend.GetDefaultTypeId(TypeKind.Dimension).HasValue)
            {
                return null;
            }

            TypeInfo type = context.FindType(TypeKind.Dimension, wanted, "dimension_type", "Call list_types with kind=dimension.");
            name = type.FullName;
            return type.Id;
        }

        /// <summary>Revit phải đo đúng các khoảng đã tính từ hình học; khác là tham chiếu sai: lỗi, cả lệnh rollback.</summary>
        internal static void Verify(ToolContext context, string tool, IReadOnlyList<double> expected, VsA5CreatedDimension created, double tolerance)
        {
            List<double> want = expected.OrderBy(v => v).ToList();
            List<double> got = created.Values.OrderBy(v => v).ToList();
            if (want.Count != got.Count || !want.Zip(got, (a, b) => Math.Abs(a - b) <= tolerance).All(ok => ok))
            {
                throw new ToolException(tool + ": Revit measured " + string.Join(", ", created.Values.Select(v => ToolContext.Text(context.Mm(v))))
                    + " mm but the geometry gives " + string.Join(", ", expected.Select(v => ToolContext.Text(context.Mm(v))))
                    + " mm (layered or joined walls picked another reference). The whole command was rolled back; nothing was changed. Ask the user to dimension by hand.");
            }
        }
    }
}
