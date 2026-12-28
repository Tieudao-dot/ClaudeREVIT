using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt nâng cấp N6: chụp ảnh view (<c>Document.ExportImage</c>) và đọc hình của file CAD đã link / nhập
    /// (<c>ImportInstance</c>). Chỉ đọc: không mở Transaction. Các hàm Revit API dùng ở đây có cùng chữ ký ở cả bốn đời 2024–2027
    /// (kiểm RevitAPI.xml của gói Nice3point 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0, ngày 09/12/2026), nên không cần
    /// <c>RevitCompat.Nc6.cs</c>.
    /// </summary>
    public sealed partial class RevitBackend
    {
        /// <summary>Độ sâu lồng khối (block) CAD tối đa khi đọc hình (số kỹ thuật).</summary>
        private const int Nc6MaxNesting = 16;

        public void ExportNc6ViewImage(long viewId, int pixelSize, string folder)
        {
            Document doc = Doc;
            View? view = doc.GetElement(RevitCompat.ToId(viewId)) as View;
            if (view == null || view.IsTemplate)
            {
                throw new ToolException("No view has the id " + viewId + ". Call list_views to see the views.");
            }

            try
            {
                // Dựng tuỳ chọn cũng trong try (bước test N6): đặt PixelSize, FilePath, danh sách view có thể ném lỗi của Revit.
                var options = new ImageExportOptions
                {
                    ExportRange = ExportRange.SetOfViews,
                    ZoomType = ZoomFitType.FitToPage,
                    PixelSize = pixelSize,
                    FitDirection = Nc6FitDirection(view),
                    HLRandWFViewsFileType = ImageFileType.PNG,
                    ShadowViewsFileType = ImageFileType.PNG,
                    FilePath = Path.Combine(folder, "view"),
                };
                options.SetViewsAndSheets(new List<ElementId> { view.Id });
                doc.ExportImage(options);
            }
            catch (Autodesk.Revit.Exceptions.ApplicationException ex)
            {
                // Revit không cho xuất lúc này, mất thiết bị DirectX, view không xuất được…: báo, không ném ra Revit.
                throw new ToolException("Revit could not take a picture of view \"" + view.Name + "\": " + ex.Message
                    + " Try another view, or ask the user to open this view once in Revit and try again.", ex);
            }
        }

        /// <summary>Chụp theo cạnh dài: view cao hơn rộng thì đặt cỡ theo chiều đứng.</summary>
        private static FitDirectionType Nc6FitDirection(View view)
        {
            try
            {
                BoundingBoxUV outline = view.Outline;
                double width = outline.Max.U - outline.Min.U;
                double height = outline.Max.V - outline.Min.V;
                return height > width ? FitDirectionType.Vertical : FitDirectionType.Horizontal;
            }
            catch (Exception)
            {
                return FitDirectionType.Horizontal;
            }
        }

        public IReadOnlyList<Nc6CadImport> GetNc6CadImports()
        {
            Document doc = Doc;
            var result = new List<Nc6CadImport>();
            foreach (ImportInstance instance in new FilteredElementCollector(doc).OfClass(typeof(ImportInstance)).Cast<ImportInstance>())
            {
                string name = (doc.GetElement(instance.GetTypeId()) as ElementType)?.Name ?? instance.Category?.Name ?? "CAD";
                var import = new Nc6CadImport(RevitCompat.IdValue(instance.Id), name, instance.IsLinked)
                {
                    Elevation = instance.GetTransform().Origin.Z,
                };

                if (instance.LevelId != null && instance.LevelId != ElementId.InvalidElementId && doc.GetElement(instance.LevelId) is Level)
                {
                    import.LevelId = RevitCompat.IdValue(instance.LevelId);
                }

                if (instance.ViewSpecific)
                {
                    import.OwnerViewName = (doc.GetElement(instance.OwnerViewId) as View)?.Name;
                }

                Category? category = instance.Category;
                if (category != null)
                {
                    import.Layers = category.SubCategories.Cast<Category>().Select(c => c.Name).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
                }

                result.Add(import);
            }

            return result;
        }

        public Nc6CadGeometry ReadNc6CadGeometry(long importId, int maxCurves)
        {
            Document doc = Doc;
            ImportInstance instance = doc.GetElement(RevitCompat.ToId(importId)) as ImportInstance
                ?? throw new ToolException("No CAD file is placed with the id " + importId + ". Call read_cad_lines without arguments to list the CAD files.");

            var options = new Options { ComputeReferences = false, IncludeNonVisibleObjects = false };
            if (instance.ViewSpecific && doc.GetElement(instance.OwnerViewId) is View owner)
            {
                options.View = owner; // CAD chỉ nằm trong một view: Revit chỉ dựng hình theo view đó
            }

            var parts = new List<Nc6CadPart>();
            var loose = new List<Nc6CadCurve>();
            int total = 0;
            bool truncated = false;
            GeometryElement? geometry = instance.get_Geometry(options);
            if (geometry != null)
            {
                foreach (GeometryObject item in geometry)
                {
                    if (item is GeometryInstance placed)
                    {
                        // Phần chính của file CAD: nét theo toạ độ riêng của file, kèm phép đặt vào dự án (Tools.Core áp phép đặt).
                        var curves = new List<Nc6CadCurve>();
                        truncated |= Nc6Collect(doc, placed.GetSymbolGeometry(), curves, maxCurves, ref total, 0);
                        parts.Add(new Nc6CadPart(ToNc6Transform(placed.Transform), curves));
                    }
                    else
                    {
                        truncated |= Nc6Collect(doc, item, loose, maxCurves, ref total, 0);
                    }
                }
            }

            if (loose.Count > 0)
            {
                parts.Add(new Nc6CadPart(Nc6Transform.Identity, loose)); // đã ở toạ độ dự án
            }

            return new Nc6CadGeometry(parts, truncated);
        }

        /// <summary>Gom nét từ một khối hình; khối lồng (block CAD) đọc bằng GetInstanceGeometry (đã ở toạ độ khối chứa).</summary>
        private static bool Nc6Collect(Document doc, GeometryObject? item, List<Nc6CadCurve> curves, int maxCurves, ref int total, int depth)
        {
            if (item == null || depth > Nc6MaxNesting)
            {
                return false;
            }

            if (item is GeometryElement element)
            {
                bool cut = false;
                foreach (GeometryObject child in element)
                {
                    cut |= Nc6Collect(doc, child, curves, maxCurves, ref total, depth + 1);
                    if (total >= maxCurves)
                    {
                        return true;
                    }
                }

                return cut;
            }

            if (item is GeometryInstance nested)
            {
                return Nc6Collect(doc, nested.GetInstanceGeometry(), curves, maxCurves, ref total, depth + 1);
            }

            Nc6CadCurve? curve = Nc6Curve(doc, item);
            if (curve == null)
            {
                return false;
            }

            if (total >= maxCurves)
            {
                return true;
            }

            curves.Add(curve);
            total += curve.Kind == Nc6CurveKind.Polyline ? Math.Max(1, curve.Points.Count - 1) : 1; // polyline tính từng đoạn (bước test N6)
            return false;
        }

        private static Nc6CadCurve? Nc6Curve(Document doc, GeometryObject item)
        {
            string layer = (doc.GetElement(item.GraphicsStyleId) as GraphicsStyle)?.GraphicsStyleCategory?.Name ?? string.Empty;
            switch (item)
            {
                case Line line when line.IsBound:
                    return new Nc6CadCurve(layer, Nc6CurveKind.Line, new[] { ToNc6Point(line.GetEndPoint(0)), ToNc6Point(line.GetEndPoint(1)) });
                case Arc arc when !arc.IsBound:
                    return new Nc6CadCurve(layer, Nc6CurveKind.Circle, new[] { ToNc6Point(arc.Center) }, arc.Radius);
                case Arc arc:
                    return new Nc6CadCurve(layer, Nc6CurveKind.Arc,
                        new[] { ToNc6Point(arc.GetEndPoint(0)), ToNc6Point(arc.Evaluate(0.5, true)), ToNc6Point(arc.GetEndPoint(1)) });
                case PolyLine polyline:
                    return new Nc6CadCurve(layer, Nc6CurveKind.Polyline, polyline.GetCoordinates().Select(ToNc6Point).ToList());
                case Curve other:
                    // Spline, ellipse…: Revit chia thành đoạn thẳng.
                    return new Nc6CadCurve(layer, Nc6CurveKind.Polyline, other.Tessellate().Select(ToNc6Point).ToList(), approximated: true);
                default:
                    return null; // mặt, khối, chữ: không phải đường nét
            }
        }

        private static Nc6Point ToNc6Point(XYZ p) => new Nc6Point(p.X, p.Y, p.Z);

        private static Nc6Transform ToNc6Transform(Transform t) =>
            new Nc6Transform(ToNc6Point(t.Origin), ToNc6Point(t.BasisX), ToNc6Point(t.BasisY), ToNc6Point(t.BasisZ));
    }
}
