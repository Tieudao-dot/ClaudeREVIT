using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Vẽ shop A5 (bản vẽ 2D): cài đặt view, mẫu view, ẩn hiện, ghi chú, cao độ, chi tiết, kích thước, mặt đứng, trần, callout. Số đo vào
    /// là đơn vị nội bộ. Ngoại lệ của Revit khi nó từ chối một thay đổi thành <see cref="ToolException"/> (cả lệnh rollback).
    /// CHƯA THỬ trên Revit thật.
    /// </summary>
    internal sealed partial class RevitWriter
    {
        private static XYZ VsA5Xyz(Vec3 v) => new XYZ(v.X, v.Y, v.Z);

        private View VsA5View(long id) => _doc.GetElement(RevitCompat.ToId(id)) as View
            ?? throw new ToolException("View " + id + " no longer exists. Call list_views.");

        /// <summary>Chạy một thay đổi view; Revit từ chối (mẫu view khoá, giá trị không hợp) thì báo lỗi rõ.</summary>
        private static void VsA5Try(View view, string what, Action change)
        {
            try
            {
                change();
            }
            catch (Exception ex) when (ex is Autodesk.Revit.Exceptions.ArgumentException || ex is Autodesk.Revit.Exceptions.InvalidOperationException
                || ex is Autodesk.Revit.Exceptions.ModificationForbiddenException)
            {
                throw new ToolException("Revit refused to change the " + what + " of view \"" + view.Name + "\" (" + ex.Message + "). "
                    + "A view template may control it. Nothing was changed.", ex);
            }
        }

        /// <summary>Revit từ chối việc tạo thì báo câu có gợi ý, không để ngoại lệ lạ (cả lệnh rollback).</summary>
        private static void VsA5Refused(string what, string hint, Action create)
        {
            try
            {
                create();
            }
            catch (Autodesk.Revit.Exceptions.ApplicationException ex)
            {
                throw new ToolException("Revit refused to " + what + " (" + ex.Message + "). " + hint + " Nothing was changed.", ex);
            }
        }

        public void VsA5SetView(VsA5ViewChange change)
        {
            View view = VsA5View(change.ViewId);
            if (change.ClearTemplate)
            {
                VsA5Try(view, "view template", () => view.ViewTemplateId = ElementId.InvalidElementId);
            }
            else if (change.TemplateId.HasValue)
            {
                ElementId template = RevitCompat.ToId(change.TemplateId.Value);
                if (!view.IsValidViewTemplate(template))
                {
                    throw new ToolException("Revit does not accept that view template for view \"" + view.Name + "\". Choose a matching one. Nothing was changed.");
                }

                VsA5Try(view, "view template", () => view.ViewTemplateId = template);
            }

            if (change.Scale.HasValue)
            {
                VsA5Try(view, "scale", () => view.Scale = change.Scale.Value);
            }

            if (change.Detail.HasValue)
            {
                VsA5Try(view, "detail level", () => view.DetailLevel = change.Detail.Value == VsA5Detail.Coarse ? ViewDetailLevel.Coarse
                    : change.Detail.Value == VsA5Detail.Medium ? ViewDetailLevel.Medium : ViewDetailLevel.Fine);
            }

            if (change.Style.HasValue)
            {
                VsA5Try(view, "display style", () => view.DisplayStyle = Lv1L3DisplayStyle(change.Style.Value));
            }

            if (change.CropOn.HasValue)
            {
                VsA5Try(view, "crop region", () => view.CropBoxActive = change.CropOn.Value);
            }

            if (change.CropFirst.HasValue && change.CropSecond.HasValue)
            {
                VsA5Try(view, "crop region", () =>
                {
                    view.CropBoxActive = change.CropOn ?? true;
                    BoundingBoxXYZ box = view.CropBox
                        ?? throw new ToolException("View \"" + view.Name + "\" has no rectangular crop region Revit lets the add-in change. Nothing was changed.");
                    Transform inverse = box.Transform.Inverse;
                    XYZ a = VsA5Xyz(change.CropFirst.Value);
                    XYZ b = VsA5Xyz(change.CropSecond.Value);

                    // Đủ bốn góc của hình chữ nhật: view bị xoay thì hai góc đối không đủ (vùng cắt có thể bẹp về 0).
                    List<XYZ> corners = new[] { a, b, new XYZ(a.X, a.Y, b.Z), new XYZ(b.X, b.Y, a.Z), new XYZ(a.X, b.Y, a.Z), new XYZ(b.X, a.Y, b.Z) }
                        .Select(inverse.OfPoint).ToList();
                    box.Min = new XYZ(corners.Min(p => p.X), corners.Min(p => p.Y), box.Min.Z);
                    box.Max = new XYZ(corners.Max(p => p.X), corners.Max(p => p.Y), box.Max.Z);
                    view.CropBox = box;
                });
            }

            if (change.CropVisible.HasValue)
            {
                VsA5Try(view, "crop frame", () => view.CropBoxVisible = change.CropVisible.Value);
            }

            if (change.Name != null)
            {
                Nc3Rename(view, change.Name);
            }
        }

        public long VsA5CreateTemplate(long viewId, string name)
        {
            View view = VsA5View(viewId);
            if (!view.IsViewValidForTemplateCreation())
            {
                throw new ToolException("Revit cannot create a view template from view \"" + view.Name + "\". Nothing was changed.");
            }

            View template = view.CreateViewTemplate();
            Nc3Rename(template, name);
            return RevitCompat.IdValue(template.Id);
        }

        public VsA5VisibilityResult VsA5SetVisibility(VsA5Visibility change)
        {
            View view = VsA5View(change.ViewId);
            var refused = new List<string>();
            var refusedIds = new List<long>();
            foreach (string ost in change.HideCategories.Concat(change.ShowCategories))
            {
                Category? category = VsA5Category(ost);
                bool hide = change.HideCategories.Contains(ost);
                if (category == null || !view.CanCategoryBeHidden(category.Id))
                {
                    refused.Add(ost);
                    continue;
                }

                VsA5Try(view, "category visibility", () => view.SetCategoryHidden(category.Id, hide));
            }

            var hideList = new List<ElementId>();
            foreach (long id in change.HideIds)
            {
                Element element = VsA5Element(id);
                if (element.CanBeHidden(view) && !element.IsHidden(view))
                {
                    hideList.Add(element.Id);
                }
                else if (!element.IsHidden(view))
                {
                    refusedIds.Add(id);
                }
            }

            if (hideList.Count > 0)
            {
                VsA5Try(view, "hidden elements", () => view.HideElements(hideList));
            }

            var showList = change.ShowIds.Select(VsA5Element).Where(e => e.IsHidden(view)).Select(e => e.Id).ToList();
            if (showList.Count > 0)
            {
                VsA5Try(view, "hidden elements", () => view.UnhideElements(showList));
            }

            if (change.Override != null)
            {
                VsA5Override o = change.Override;
                foreach (string ost in o.Categories)
                {
                    Category? category = VsA5Category(ost);
                    if (category == null || !view.IsCategoryOverridable(category.Id))
                    {
                        refused.Add(ost);
                        continue;
                    }

                    OverrideGraphicSettings settings = VsA5Settings(o, view.GetCategoryOverrides(category.Id));
                    VsA5Try(view, "category graphics", () => view.SetCategoryOverrides(category.Id, settings));
                }

                foreach (long id in o.Ids)
                {
                    Element element = VsA5Element(id);
                    OverrideGraphicSettings settings = VsA5Settings(o, view.GetElementOverrides(element.Id));
                    VsA5Try(view, "element graphics", () => view.SetElementOverrides(element.Id, settings));
                }
            }

            return new VsA5VisibilityResult { Refused = refused.Distinct().ToList(), RefusedIds = refusedIds };
        }

        private static OverrideGraphicSettings VsA5Settings(VsA5Override wanted, OverrideGraphicSettings current)
        {
            OverrideGraphicSettings settings = wanted.Reset ? new OverrideGraphicSettings() : current;
            if (wanted.Color.HasValue)
            {
                var color = new Color((byte)(wanted.Color.Value >> 16), (byte)(wanted.Color.Value >> 8), (byte)wanted.Color.Value);
                settings.SetProjectionLineColor(color);
                settings.SetCutLineColor(color);
            }

            if (wanted.LineWeight.HasValue)
            {
                settings.SetProjectionLineWeight(wanted.LineWeight.Value);
                settings.SetCutLineWeight(wanted.LineWeight.Value);
            }

            if (wanted.Halftone.HasValue)
            {
                settings.SetHalftone(wanted.Halftone.Value);
            }

            return settings;
        }

        private Category? VsA5Category(string ost) =>
            RevitCompat.BuiltIn(ost) is BuiltInCategory builtIn ? Category.GetCategory(_doc, builtIn) : null;

        private Element VsA5Element(long id) => _doc.GetElement(RevitCompat.ToId(id))
            ?? throw new ToolException("Element " + id + " no longer exists.");

        public long VsA5CreateTextNote(VsA5TextNote note)
        {
            TextNote created = TextNote.Create(_doc, RevitCompat.ToId(note.ViewId), VsA5Xyz(note.At), note.Text, RevitCompat.ToId(note.TypeId));
            if (note.LeaderEnd.HasValue)
            {
                View view = VsA5View(note.ViewId);
                bool left = (VsA5Xyz(note.LeaderEnd.Value) - VsA5Xyz(note.At)).DotProduct(view.RightDirection) < 0;
                Leader leader = created.AddLeader(left ? TextNoteLeaderTypes.TNLT_STRAIGHT_L : TextNoteLeaderTypes.TNLT_STRAIGHT_R);
                leader.End = VsA5Xyz(note.LeaderEnd.Value);
            }

            return RevitCompat.IdValue(created.Id);
        }

        public VsA5CreatedSpot VsA5CreateSpot(VsA5Spot spot)
        {
            View view = VsA5View(spot.ViewId);
            Element element = VsA5Element(spot.ElementId);
            XYZ wanted = VsA5Xyz(spot.At);
            List<VsA5Face> faces = VsA5Faces(element, view)
                .Where(f => spot.Bottom ? f.Normal.Z < -0.999 : f.Normal.Z > 0.999)
                .OrderBy(f => spot.Bottom ? f.Origin.Z : -f.Origin.Z)
                .ToList();
            if (faces.Count == 0)
            {
                throw new ToolException("Element " + spot.ElementId + " has no flat horizontal " + (spot.Bottom ? "bottom" : "top")
                    + " face Revit can mark here (sloped or curved). Ask the user to add this elevation by hand. Nothing was changed.");
            }

            (VsA5Face face, XYZ origin) = VsA5PointOnFace(faces, view, wanted)
                ?? throw new ToolException("The point given for element " + spot.ElementId + " is not on its " + (spot.Bottom ? "bottom" : "top")
                    + " face. Give \"at\" on the element (in sections and elevations: the distance along the view where the element is). Nothing was changed.");

            double step = Math.Max(spot.LeaderLength, 0.001);
            XYZ bend = origin + ((view.RightDirection + view.UpDirection) * (step / 2));
            XYZ end = bend + (view.RightDirection * (step / 2));
            SpotDimension? marked = null;
            VsA5Refused("mark the elevation of element " + spot.ElementId + " in view \"" + view.Name + "\"",
                "Check that the element is visible in that view, or ask the user to add this elevation by hand.",
                () => marked = _doc.Create.NewSpotElevation(view, face.Reference, origin, bend, end, origin, spot.Leader));
            SpotDimension created = marked
                ?? throw new ToolException("Revit refused to mark the elevation of element " + spot.ElementId + " in view \"" + view.Name + "\". Nothing was changed.");
            if (spot.TypeId.HasValue)
            {
                ElementId type = RevitCompat.ToId(spot.TypeId.Value);
                if (created.GetTypeId() != type)
                {
                    created.ChangeTypeId(type);
                }
            }

            return new VsA5CreatedSpot { Id = RevitCompat.IdValue(created.Id), Elevation = origin.Z };
        }

        /// <summary>
        /// Điểm ghi cao độ: đúng chỗ người dùng chỉ. Mặt cắt / mặt đứng cho [dọc, cao] nên được dời theo phương nhìn cho tới mặt
        /// của phần tử; dọc thì không bao giờ dời. Không trúng mặt nào thì null.
        /// </summary>
        private static (VsA5Face, XYZ)? VsA5PointOnFace(IReadOnlyList<VsA5Face> faces, View view, XYZ wanted)
        {
            foreach (VsA5Face face in faces)
            {
                var point = new XYZ(wanted.X, wanted.Y, face.Origin.Z);
                if (face.Contains(point))
                {
                    return (face, point);
                }
            }

            XYZ toward = view.ViewDirection;
            if (Math.Abs(toward.Z) > 0.5)
            {
                return null;
            }

            foreach (VsA5Face face in faces)
            {
                var flat = new XYZ(wanted.X, wanted.Y, face.Origin.Z);
                XYZ point = flat + (toward * (face.Middle() - flat).DotProduct(toward));
                if (face.Contains(point))
                {
                    return (face, point);
                }
            }

            return null;
        }

        private static List<VsA5Face> VsA5Faces(Element element, View view)
        {
            var options = new Options { ComputeReferences = true, View = view };
            var found = new List<VsA5Face>();
            GeometryElement? geometry = element.get_Geometry(options);
            if (geometry != null)
            {
                VsA5Collect(geometry, Transform.Identity, found);
            }

            return found;
        }

        private static void VsA5Collect(GeometryElement geometry, Transform transform, List<VsA5Face> found)
        {
            foreach (GeometryObject item in geometry)
            {
                if (item is Solid solid)
                {
                    foreach (Face face in solid.Faces)
                    {
                        if (face is PlanarFace planar && planar.Reference != null)
                        {
                            found.Add(new VsA5Face(planar, transform));
                        }
                    }
                }
                else if (item is GeometryInstance instance)
                {
                    VsA5Collect(instance.GetSymbolGeometry(), transform.Multiply(instance.Transform), found);
                }
            }
        }

        public long VsA5CreateDetailLine(long viewId, Vec3 start, Vec3 end, long? styleId)
        {
            View view = VsA5View(viewId);
            DetailCurve curve = _doc.Create.NewDetailCurve(view, Line.CreateBound(VsA5Xyz(start), VsA5Xyz(end)));
            if (styleId.HasValue && _doc.GetElement(RevitCompat.ToId(styleId.Value)) is GraphicsStyle style)
            {
                curve.LineStyle = style;
            }

            return RevitCompat.IdValue(curve.Id);
        }

        public long VsA5CreateRegion(long viewId, long typeId, IReadOnlyList<Vec3> boundary)
        {
            var loop = new CurveLoop();
            for (int i = 0; i < boundary.Count; i++)
            {
                loop.Append(Line.CreateBound(VsA5Xyz(boundary[i]), VsA5Xyz(boundary[(i + 1) % boundary.Count])));
            }

            FilledRegion region = FilledRegion.Create(_doc, RevitCompat.ToId(typeId), RevitCompat.ToId(viewId), new List<CurveLoop> { loop });
            return RevitCompat.IdValue(region.Id);
        }

        public long VsA5PlaceDetail(long viewId, long typeId, Vec3 point, double rotation)
        {
            View view = VsA5View(viewId);
            FamilySymbol symbol = _doc.GetElement(RevitCompat.ToId(typeId)) as FamilySymbol
                ?? throw new ToolException("Detail component type " + typeId + " no longer exists.");
            if (!symbol.IsActive)
            {
                symbol.Activate();
                _doc.Regenerate();
            }

            XYZ at = VsA5Xyz(point);
            FamilyInstance instance = _doc.Create.NewFamilyInstance(at, symbol, view);
            if (Math.Abs(rotation) > 1e-9)
            {
                _doc.Regenerate();
                ElementTransformUtils.RotateElement(_doc, instance.Id, Line.CreateBound(at, at + view.ViewDirection), rotation);
            }

            return RevitCompat.IdValue(instance.Id);
        }

        public VsA5CreatedDimension VsA5CreateDimension(VsA5DimensionRequest request)
        {
            View view = VsA5View(request.ViewId);
            var references = new ReferenceArray();
            foreach (Nc4DimensionReference wanted in request.References)
            {
                references.Append(VsA5Reference(view, wanted, request.Axis, request.Tolerance));
            }

            Line line = Line.CreateBound(VsA5Xyz(request.LineStart), VsA5Xyz(request.LineEnd));
            Dimension? dimension = null;
            VsA5Refused("create the dimension in view \"" + view.Name + "\"",
                "Check that the grids, levels and elements are visible in that view, or ask the user to dimension it by hand.", () =>
                {
                    if (request.TypeId.HasValue)
                    {
                        DimensionType type = _doc.GetElement(RevitCompat.ToId(request.TypeId.Value)) as DimensionType
                            ?? throw new ToolException("Dimension type " + request.TypeId.Value + " no longer exists. Call list_types with kind=dimension.");
                        dimension = _doc.Create.NewDimension(view, line, references, type);
                    }
                    else
                    {
                        dimension = _doc.Create.NewDimension(view, line, references);
                    }
                });

            if (dimension == null)
            {
                throw new ToolException("Revit refused to create the dimension in view \"" + view.Name + "\". Ask the user to dimension it by hand.");
            }

            _doc.Regenerate();
            var values = new List<double>();
            var texts = new List<string>();
            int shifted = 0;
            if (dimension.NumberOfSegments > 0)
            {
                XYZ across = view.ViewDirection.CrossProduct(VsA5Xyz(request.Axis)).Normalize();
                int side = 1;
                foreach (DimensionSegment segment in dimension.Segments)
                {
                    double value = segment.Value ?? 0;
                    values.Add(value);
                    texts.Add(segment.ValueString ?? string.Empty);
                    if (request.ShortSegment > 0 && value < request.ShortSegment)
                    {
                        try
                        {
                            // Tài liệu: TextPosition là null khi không áp dụng (kích thước theo gốc, công thức đều).
                            XYZ? text = segment.TextPosition;
                            if (text != null)
                            {
                                segment.TextPosition = text + (across * (side * request.TextShift));
                                side = -side;
                                shifted++;
                            }
                        }
                        catch (Autodesk.Revit.Exceptions.ApplicationException)
                        {
                            // Revit không cho dời chữ của đoạn này: để nguyên.
                        }
                    }
                }
            }
            else
            {
                values.Add(dimension.Value ?? 0);
                texts.Add(dimension.ValueString ?? string.Empty);
            }

            return new VsA5CreatedDimension { Id = RevitCompat.IdValue(dimension.Id), Values = values, Texts = texts, Shifted = shifted };
        }

        private Reference VsA5Reference(View view, Nc4DimensionReference wanted, Vec3 axis, double tolerance)
        {
            Element element = VsA5Element(wanted.ElementId);
            switch (wanted.Kind)
            {
                case Nc4ReferenceKind.Grid:
                case Nc4ReferenceKind.WallCenter:
                case Nc4ReferenceKind.WallFace:
                    return Nc4Reference(view, wanted, new XY(axis.X, axis.Y), tolerance);
                case Nc4ReferenceKind.Level:
                    return (element as Level)?.GetPlaneReference()
                        ?? throw new ToolException("Element " + wanted.ElementId + " is not a level.");
                case Nc4ReferenceKind.OpeningSide:
                case Nc4ReferenceKind.ColumnCenter:
                {
                    FamilyInstance instance = element as FamilyInstance
                        ?? throw new ToolException("Element " + wanted.ElementId + " is not a family instance.");
                    var direction = new XYZ(axis.X, axis.Y, axis.Z);
                    double along = instance.HandOrientation.DotProduct(direction);
                    FamilyInstanceReferenceType kind;
                    if (wanted.Kind == Nc4ReferenceKind.ColumnCenter)
                    {
                        kind = Math.Abs(along) > 0.7 ? FamilyInstanceReferenceType.CenterLeftRight : FamilyInstanceReferenceType.CenterFrontBack;
                    }
                    else
                    {
                        double center = instance.Location is LocationPoint point ? point.Point.DotProduct(direction) : wanted.Position;
                        bool low = wanted.Position < center;
                        kind = low == (along >= 0) ? FamilyInstanceReferenceType.Left : FamilyInstanceReferenceType.Right;
                    }

                    return instance.GetReferences(kind)?.FirstOrDefault()
                        ?? throw new ToolException("Revit gives no " + (wanted.Kind == Nc4ReferenceKind.ColumnCenter ? "center" : "opening side")
                            + " reference for element " + wanted.ElementId + " (the family has none). Leave out the openings string or ask the user to dimension it by hand.");
                }

                default:
                {
                    foreach (VsA5Face face in VsA5Faces(element, view))
                    {
                        if (Math.Abs(face.Normal.Z) > 0.999 && Math.Abs(face.Origin.Z - wanted.Position) <= tolerance)
                        {
                            return face.Reference;
                        }
                    }

                    throw new ToolException("Revit gives no flat horizontal face of element " + wanted.ElementId + " at the expected height (sloped or edited shape). "
                        + "Ask the user to dimension it by hand.");
                }
            }
        }

        public Nc3CreatedView VsA5CreateCeilingPlan(long viewTypeId, long levelId, string? name)
        {
            Level level = GetLevel(levelId);
            ViewPlan plan = ViewPlan.Create(_doc, RevitCompat.ToId(viewTypeId), level.Id);
            Nc3Rename(plan, name);
            return new Nc3CreatedView { Id = RevitCompat.IdValue(plan.Id), Name = plan.Name, Kind = Nc3ViewKind.CeilingPlan, LevelName = level.Name, Scale = plan.Scale };
        }

        public Nc3CreatedView VsA5CreateElevation(long viewTypeId, long planViewId, XY at, XY facing, int scale, string? name)
        {
            View plan = VsA5View(planViewId);
            var point = new XYZ(at.X, at.Y, plan.GenLevel?.ProjectElevation ?? 0);
            ElevationMarker marker = ElevationMarker.CreateElevationMarker(_doc, RevitCompat.ToId(viewTypeId), point, scale);
            ViewSection? made = null;
            VsA5Refused("create the elevation on floor plan \"" + plan.Name + "\"",
                "Put the marker (start) inside the area that plan shows, or ask the user to place the elevation by hand.",
                () => made = marker.CreateElevation(_doc, plan.Id, 0));
            ViewSection view = made!;
            _doc.Regenerate();

            // View.ViewDirection hướng về người xem: phải ngược với hướng nhìn. Không đoán chỉ số của Revit: xoay dấu mặt đứng cho khớp.
            XYZ wanted = new XYZ(-facing.X, -facing.Y, 0).Normalize();
            double angle = view.ViewDirection.AngleOnPlaneTo(wanted, XYZ.BasisZ);
            if (angle > 1e-6 && angle < (2 * Math.PI) - 1e-6)
            {
                ElementTransformUtils.RotateElement(_doc, marker.Id, Line.CreateBound(point, point + XYZ.BasisZ), angle);
                _doc.Regenerate();
            }

            if (view.ViewDirection.DotProduct(wanted) < 0.99)
            {
                throw new ToolException("Revit did not turn the elevation the requested way. Nothing was changed. Ask the user to place this elevation by hand.");
            }

            Nc3Rename(view, name);
            return new Nc3CreatedView { Id = RevitCompat.IdValue(view.Id), Name = view.Name, Kind = Nc3ViewKind.Elevation, Scale = view.Scale };
        }

        public Nc3CreatedView VsA5CreateCallout(long parentViewId, long viewTypeId, Vec3 first, Vec3 second, string? name)
        {
            View parent = VsA5View(parentViewId);
            if (!ViewSection.IsViewFamilyTypeValidForCallout(_doc, RevitCompat.ToId(viewTypeId), parent.Id))
            {
                throw new ToolException("Revit does not allow a detail callout in view \"" + parent.Name + "\". Choose a floor plan or a section. Nothing was changed.");
            }

            View view = ViewSection.CreateCallout(_doc, parent.Id, RevitCompat.ToId(viewTypeId), VsA5Xyz(first), VsA5Xyz(second));
            Nc3Rename(view, name);
            return new Nc3CreatedView { Id = RevitCompat.IdValue(view.Id), Name = view.Name, Kind = Nc3ViewKind.Detail, Scale = view.Scale };
        }
    }
}
