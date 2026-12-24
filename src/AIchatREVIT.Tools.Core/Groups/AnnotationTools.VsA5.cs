using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Vẽ shop A5: <c>create_dimensions</c> trên mặt cắt / mặt đứng. Ngang (dọc phương phải của view): trục, tường; đứng: cao độ
    /// tầng, mặt trên / dưới của sàn, dầm, mái. Toạ độ view là [dọc, cao].
    /// </summary>
    internal static partial class AnnotationTools
    {
        private static JsonValue SectionDimensionsRun(ToolContext context, JsonValue args, List<DimensionItem> items, Nc3ViewInfo view)
        {
            long? typeId = ShopDimensionTools.DimensionType(context, Args.Str(args, "dimension_type"), out string? typeName);
            VsA5Frame frame = context.Backend.VsA5ViewFrame(view.Id);
            if (ShopViews.IsFlat(frame))
            {
                throw new ToolException("View \"" + view.Name + "\" looks straight down; dimension it from a plan view. Nothing was changed.");
            }

            double tolerance = context.Units.Mm(ToolLimits.PointToleranceMm);
            var requests = new List<VsA5DimensionRequest>();
            var expected = new List<IReadOnlyList<double>>();
            var labels = new List<KeyValuePair<string, JsonValue>>();
            foreach (DimensionItem item in items)
            {
                if (item.Through == null)
                {
                    throw new ToolException(item.Path + ".through: is required in a section or elevation view ([distance along the view, height] mm). Nothing was changed.");
                }

                double along = context.Units.Mm(item.Through.Value.X);
                double height = context.Units.Mm(item.Through.Value.Y);
                bool vertical = item.Levels != null || item.ElementIds != null;
                Vec3 axis = vertical ? new Vec3(0, 0, 1) : frame.Right;
                List<Nc4DimensionReference> references;
                KeyValuePair<string, JsonValue> label;
                if (item.Grids != null)
                {
                    references = SectionGrids(context, item, frame);
                    label = new KeyValuePair<string, JsonValue>("grids", JsonValue.ArrayOf(item.Grids));
                }
                else if (item.WallIds != null)
                {
                    references = SectionWalls(context, item, frame);
                    label = new KeyValuePair<string, JsonValue>("wall_ids", Args.Ids(item.WallIds));
                }
                else if (item.Levels != null)
                {
                    references = item.Levels.Select(name => context.FindLevel(name, item.Path + ".levels"))
                        .Select(l => new Nc4DimensionReference(l.Id, Nc4ReferenceKind.Level, l.ProjectElevation)).ToList();
                    label = new KeyValuePair<string, JsonValue>("levels", JsonValue.ArrayOf(item.Levels));
                }
                else
                {
                    references = SectionFaces(context, item);
                    label = new KeyValuePair<string, JsonValue>("element_ids", Args.Ids(item.ElementIds!));
                }

                references = PlanDimensionLayout.Distinct(references, tolerance);
                if (references.Count < 2)
                {
                    throw new ToolException(item.Path + ": fewer than two different positions to dimension. Nothing was changed.");
                }

                double first = references[0].Position;
                double last = references[references.Count - 1].Position;
                Vec3 origin = frame.Direction * frame.Origin.Dot(frame.Direction);
                Vec3 start = vertical ? origin + (frame.Right * along) + new Vec3(0, 0, first) : origin + (frame.Right * first) + new Vec3(0, 0, height);
                Vec3 end = vertical ? origin + (frame.Right * along) + new Vec3(0, 0, last) : origin + (frame.Right * last) + new Vec3(0, 0, height);
                requests.Add(new VsA5DimensionRequest
                {
                    ViewId = view.Id,
                    TypeId = typeId,
                    LineStart = start,
                    LineEnd = end,
                    Axis = axis,
                    References = references,
                    Tolerance = tolerance,
                });
                expected.Add(Enumerable.Range(1, references.Count - 1).Select(i => references[i].Position - references[i - 1].Position).ToList());
                labels.Add(label);
            }

            var intent = new WriteIntent(CreateDimensions, requests.Count, false,
                "Ghi " + DrawTools.Count(requests.Count) + " đường kích thước ở view \"" + view.Name + "\".");
            WriteOutcome<List<VsA5CreatedDimension>> outcome = WriteDimensions(context, intent, requests, (writer, request, i) =>
            {
                VsA5CreatedDimension created = writer.VsA5CreateDimension(request);
                ShopDimensionTools.Verify(context, CreateDimensions, expected[i], created, tolerance);
                return created;
            });

            JsonValue list = JsonValue.NewArray();
            int length = 0;
            int shown = 0;
            for (int i = 0; i < requests.Count; i++)
            {
                VsA5CreatedDimension created = outcome.Value[i];
                JsonValue segments = JsonValue.NewArray();
                foreach (double value in created.Values)
                {
                    segments.Append(context.MmJson(value));
                }

                JsonValue entry = JsonValue.NewObject().Add("id", created.Id).Add(labels[i].Key, labels[i].Value)
                    .Add("segments_mm", segments)
                    .Add("total_mm", context.MmJson(created.Values.Sum()))
                    .Add("revit_text", JsonValue.ArrayOf(created.Texts));
                length += entry.ToJson().Length + 1;
                if (length > ToolLimits.MaxResultChars / 2)
                {
                    break;
                }

                list.Append(entry);
                shown++;
            }

            JsonValue body = JsonValue.NewObject()
                .Add("created", outcome.Value.Count)
                .Add("view", ViewRef(view))
                .Add("dimension_type", typeName)
                .Add("dimensions", list);
            if (shown < outcome.Value.Count)
            {
                body.Add("note", "Only the first " + DrawTools.Count(shown) + " of " + DrawTools.Count(outcome.Value.Count) + " dimensions are listed; all were created.");
            }

            return DrawTools.Result(CreateDimensions, outcome.Warnings, body);
        }

        private static List<Nc4DimensionReference> SectionGrids(ToolContext context, DimensionItem item, VsA5Frame frame)
        {
            IReadOnlyList<Nc4Grid> all = context.Backend.Nc4ListGrids();
            return item.Grids!.Select(name =>
            {
                Nc4Grid grid = all.FirstOrDefault(g => string.Equals(g.Name, name, StringComparison.OrdinalIgnoreCase))
                    ?? throw new ToolException(item.Path + ".grids: " + ToolErrors.NotFound("grid", name, all.Select(g => g.Name)) + " Nothing was changed.");
                if (!grid.IsStraight || !Along(context, frame.Direction, Unit(grid.Start, grid.End)))
                {
                    throw new ToolException(item.Path + ".grids: grid \"" + grid.Name + "\" does not cross this view at a right angle, so it has no single position in it. Nothing was changed.");
                }

                return new Nc4DimensionReference(grid.Id, Nc4ReferenceKind.Grid, Dot(grid.Start, new XY(frame.Right.X, frame.Right.Y)));
            }).ToList();
        }

        private static List<Nc4DimensionReference> SectionWalls(ToolContext context, DimensionItem item, VsA5Frame frame)
        {
            IReadOnlyList<Nc4Wall?> walls = context.Backend.Nc4DescribeWalls(item.WallIds!);
            var references = new List<Nc4DimensionReference>();
            var axis = new XY(frame.Right.X, frame.Right.Y);
            for (int i = 0; i < walls.Count; i++)
            {
                Nc4Wall wall = walls[i] ?? throw new ToolException(item.Path + ".wall_ids: element " + item.WallIds![i].ToString(CultureInfo.InvariantCulture) + " is not a wall. Nothing was changed.");
                if (wall.Problem != null || !wall.IsStraight || !Along(context, frame.Direction, Unit(wall.Start, wall.End)))
                {
                    throw new ToolException(item.Path + ".wall_ids: wall " + wall.Id.ToString(CultureInfo.InvariantCulture)
                        + (wall.Problem != null ? ": " + wall.Problem : " is not cut at a right angle by this view.") + " Nothing was changed.");
                }

                double center = Dot(wall.Start, axis);
                if (string.Equals(item.Measure, "faces", StringComparison.Ordinal))
                {
                    references.Add(new Nc4DimensionReference(wall.Id, Nc4ReferenceKind.WallFace, center - (wall.Width / 2)));
                    references.Add(new Nc4DimensionReference(wall.Id, Nc4ReferenceKind.WallFace, center + (wall.Width / 2)));
                }
                else
                {
                    references.Add(new Nc4DimensionReference(wall.Id, Nc4ReferenceKind.WallCenter, center));
                }
            }

            return references;
        }

        private static List<Nc4DimensionReference> SectionFaces(ToolContext context, DimensionItem item)
        {
            IReadOnlyList<VsA5Extent?> extents = context.Backend.VsA5Extents(item.ElementIds!);
            var references = new List<Nc4DimensionReference>();
            for (int i = 0; i < extents.Count; i++)
            {
                VsA5Extent extent = extents[i] ?? throw new ToolException(item.Path + ".element_ids: element " + item.ElementIds![i].ToString(CultureInfo.InvariantCulture)
                    + " does not exist or has no geometry. Nothing was changed.");
                references.Add(new Nc4DimensionReference(item.ElementIds![i], Nc4ReferenceKind.HorizontalFace, extent.Min.Z));
                references.Add(new Nc4DimensionReference(item.ElementIds![i], Nc4ReferenceKind.HorizontalFace, extent.Max.Z));
            }

            return references;
        }

        /// <summary>Đường (trên mặt bằng) song song với phương nhìn của view: trong view nó là một đường đứng.</summary>
        private static bool Along(ToolContext context, Vec3 direction, XY line)
        {
            double sine = Math.Abs((direction.X * line.Y) - (direction.Y * line.X));
            return sine <= Math.Sin(context.Units.ToInternal(ToolLimits.DimensionParallelToleranceDeg, Quantity.Angle));
        }
    }
}
