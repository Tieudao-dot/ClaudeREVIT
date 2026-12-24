using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;

namespace AIchatREVIT.Tools
{
    /// <summary>Vẽ shop A5 (bản vẽ 2D): phần đọc Revit. Chỉ đọc, chỉ trên luồng chính. CHƯA THỬ trên Revit thật.</summary>
    public sealed partial class RevitBackend
    {
        public VsA5Frame VsA5ViewFrame(long viewId)
        {
            Document doc = Doc;
            View view = doc.GetElement(RevitCompat.ToId(viewId)) as View
                ?? throw new ToolException("View " + viewId + " no longer exists. Call list_views.");
            var frame = new VsA5Frame { ViewId = viewId, Scale = view.ViewType == ViewType.DrawingSheet ? 1 : Math.Max(1, view.Scale) };
            if (view.ViewType == ViewType.DrawingSheet)
            {
                return frame;
            }

            XYZ right = view.RightDirection;
            XYZ toward = view.ViewDirection;
            XYZ origin = view.Origin;
            if (right != null && toward != null && origin != null)
            {
                frame.Right = new Vec3(right.X, right.Y, right.Z);
                frame.Direction = new Vec3(-toward.X, -toward.Y, -toward.Z);
                frame.Origin = new Vec3(origin.X, origin.Y, origin.Z);
            }

            frame.PlanZ = view.GenLevel?.ProjectElevation ?? 0;

            if (view.ViewTemplateId != ElementId.InvalidElementId && doc.GetElement(view.ViewTemplateId) is View template)
            {
                frame.TemplateId = RevitCompat.IdValue(template.Id);
                frame.TemplateName = template.Name;
                var controlled = new HashSet<long>(template.GetTemplateParameterIds().Select(RevitCompat.IdValue));
                foreach (ElementId free in template.GetNonControlledTemplateParameterIds())
                {
                    controlled.Remove(RevitCompat.IdValue(free));
                }

                bool Has(params BuiltInParameter[] parameters) => parameters.Any(p => controlled.Contains(RevitCompat.IdValue(new ElementId(p))));
                if (Has(BuiltInParameter.VIEW_SCALE, BuiltInParameter.VIEW_SCALE_PULLDOWN_METRIC, BuiltInParameter.VIEW_SCALE_PULLDOWN_IMPERIAL))
                {
                    frame.Locked |= VsA5Locked.Scale;
                }

                if (Has(BuiltInParameter.VIEW_DETAIL_LEVEL))
                {
                    frame.Locked |= VsA5Locked.DetailLevel;
                }

                if (Has(BuiltInParameter.MODEL_GRAPHICS_STYLE))
                {
                    frame.Locked |= VsA5Locked.Style;
                }

                if (Has(BuiltInParameter.VIS_GRAPHICS_MODEL, BuiltInParameter.VIS_GRAPHICS_ANNOTATION))
                {
                    frame.Locked |= VsA5Locked.Visibility;
                }
            }

            return frame;
        }

        public IReadOnlyList<VsA5Template> VsA5Templates() =>
            new FilteredElementCollector(Doc).OfClass(typeof(View)).Cast<View>()
                .Where(v => v.IsTemplate && Nc3KindOf(v) != null)
                .Select(v => new VsA5Template(RevitCompat.IdValue(v.Id), v.Name, Nc3KindOf(v)!.Value))
                .ToList();

        public IReadOnlyList<VsA5Named> VsA5Styles(VsA5StyleKind kind)
        {
            Document doc = Doc;
            switch (kind)
            {
                case VsA5StyleKind.TextNote:
                    return VsA5Types(doc, new FilteredElementCollector(doc).OfClass(typeof(TextNoteType)).Cast<ElementType>(), ElementTypeGroup.TextNoteType, false);
                case VsA5StyleKind.FilledRegion:
                    return VsA5Types(doc, new FilteredElementCollector(doc).OfClass(typeof(FilledRegionType)).Cast<ElementType>(), ElementTypeGroup.FilledRegionType, false);
                case VsA5StyleKind.SpotElevation:
                    return VsA5Types(doc, new FilteredElementCollector(doc).OfClass(typeof(SpotDimensionType)).Cast<ElementType>()
                        .Where(t => t.Category != null && RevitCompat.IsCategory(t.Category, BuiltInCategory.OST_SpotElevations)), ElementTypeGroup.SpotElevationType, false);
                case VsA5StyleKind.DetailComponent:
                    return VsA5Types(doc, new FilteredElementCollector(doc).OfClass(typeof(FamilySymbol)).OfCategory(BuiltInCategory.OST_DetailComponents)
                        .Cast<ElementType>(), null, true);
                case VsA5StyleKind.LineStyle:
                {
                    var result = new List<VsA5Named>();
                    foreach (Category sub in doc.Settings.Categories.get_Item(BuiltInCategory.OST_Lines).SubCategories)
                    {
                        GraphicsStyle? style = sub.GetGraphicsStyle(GraphicsStyleType.Projection);
                        if (style != null)
                        {
                            result.Add(new VsA5Named(RevitCompat.IdValue(style.Id), sub.Name));
                        }
                    }

                    return result;
                }

                default:
                {
                    ViewFamily family = kind == VsA5StyleKind.ElevationView ? ViewFamily.Elevation
                        : kind == VsA5StyleKind.DetailView ? ViewFamily.Detail : ViewFamily.CeilingPlan;
                    ElementTypeGroup group = kind == VsA5StyleKind.ElevationView ? ElementTypeGroup.ViewTypeElevation
                        : kind == VsA5StyleKind.DetailView ? ElementTypeGroup.ViewTypeDetailView : ElementTypeGroup.ViewTypeCeilingPlan;
                    return VsA5Types(doc, new FilteredElementCollector(doc).OfClass(typeof(ViewFamilyType)).Cast<ViewFamilyType>()
                        .Where(t => t.ViewFamily == family).Cast<ElementType>(), group, false);
                }
            }
        }

        private static List<VsA5Named> VsA5Types(Document doc, IEnumerable<ElementType> types, ElementTypeGroup? group, bool familyName)
        {
            ElementId? fallback = group.HasValue ? doc.GetDefaultElementTypeId(group.Value) : null;
            return types.Select(t => new VsA5Named(RevitCompat.IdValue(t.Id), familyName ? t.FamilyName + ": " + t.Name : t.Name)
            {
                IsDefault = fallback != null && fallback == t.Id,
            }).ToList();
        }

        public VsA5PlanModel VsA5PlanElements(long viewId)
        {
            Document doc = Doc;
            View view = doc.GetElement(RevitCompat.ToId(viewId)) as View
                ?? throw new ToolException("View " + viewId + " no longer exists. Call list_views.");
            double tolerance = Units.Mm(ToolLimits.PointToleranceMm);
            var walls = new List<DimWall>();
            var directions = new Dictionary<long, XYZ>();
            int skipped = 0;
            foreach (Wall wall in new FilteredElementCollector(doc, view.Id).OfClass(typeof(Wall)).Cast<Wall>())
            {
                Nc4Wall info = Nc4Describe(wall, tolerance);
                if (info.Problem != null || !info.IsStraight)
                {
                    skipped++;
                    continue;
                }

                walls.Add(new DimWall(info.Id, info.Start, info.End, info.Width));
                double length = info.Start.DistanceTo(info.End);
                directions[info.Id] = new XYZ((info.End.X - info.Start.X) / length, (info.End.Y - info.Start.Y) / length, 0);
            }

            var openings = new List<DimOpening>();
            foreach (FamilyInstance instance in VsA5Instances(doc, view, BuiltInCategory.OST_Doors, BuiltInCategory.OST_Windows))
            {
                if (instance.Host is Wall host && directions.ContainsKey(RevitCompat.IdValue(host.Id)) && instance.Location is LocationPoint at)
                {
                    double width = VsA5OpeningWidth(instance);
                    if (width > tolerance)
                    {
                        openings.Add(new DimOpening(RevitCompat.IdValue(instance.Id), RevitCompat.IdValue(host.Id), new XY(at.Point.X, at.Point.Y), width));
                    }
                }
            }

            var columns = VsA5Instances(doc, view, BuiltInCategory.OST_Columns, BuiltInCategory.OST_StructuralColumns)
                .Where(c => c.Location is LocationPoint)
                .Select(c =>
                {
                    XYZ point = ((LocationPoint)c.Location).Point;
                    XYZ facing = c.HandOrientation;
                    return new DimColumn(RevitCompat.IdValue(c.Id), new XY(point.X, point.Y), new XY(facing.X, facing.Y));
                })
                .ToList();
            var grids = new FilteredElementCollector(doc, view.Id).OfClass(typeof(Grid)).Select(g => RevitCompat.IdValue(g.Id)).ToList();
            return new VsA5PlanModel { Walls = walls, Openings = openings, Columns = columns, SkippedWalls = skipped, VisibleGridIds = grids };
        }

        private static IEnumerable<FamilyInstance> VsA5Instances(Document doc, View view, params BuiltInCategory[] categories) =>
            new FilteredElementCollector(doc, view.Id).WherePasses(new ElementMulticategoryFilter(categories)).OfClass(typeof(FamilyInstance)).Cast<FamilyInstance>();

        private static double VsA5OpeningWidth(FamilyInstance instance)
        {
            foreach (Element owner in new Element[] { instance.Symbol, instance })
            {
                foreach (BuiltInParameter id in new[] { BuiltInParameter.DOOR_WIDTH, BuiltInParameter.WINDOW_WIDTH, BuiltInParameter.FAMILY_WIDTH_PARAM })
                {
                    Parameter? parameter = owner.get_Parameter(id);
                    if (parameter != null && parameter.HasValue && parameter.AsDouble() > 0)
                    {
                        return parameter.AsDouble();
                    }
                }
            }

            return 0;
        }

        public IReadOnlyList<VsA5Extent?> VsA5Extents(IReadOnlyList<long> ids)
        {
            Document doc = Doc;
            return ids.Select(id =>
            {
                BoundingBoxXYZ? box = doc.GetElement(RevitCompat.ToId(id))?.get_BoundingBox(null);
                return box == null ? null : new VsA5Extent(new Vec3(box.Min.X, box.Min.Y, box.Min.Z), new Vec3(box.Max.X, box.Max.Y, box.Max.Z));
            }).ToList();
        }
    }
}
