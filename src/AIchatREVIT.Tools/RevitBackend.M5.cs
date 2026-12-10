using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M5: phần đọc của đặt family gắn chủ và thư viện family. <c>Application.GetLibraryPaths</c>,
    /// <c>BasicFileInfo.Extract</c> / <c>Format</c> / <c>IsSavedInLaterVersion</c>, <c>HostObjectUtils.GetTopFaces</c> /
    /// <c>GetBottomFaces</c>, <c>Face.GetEdgesAsCurveLoops</c>, lớp <c>Ceiling</c> có cùng chữ ký ở cả bốn đời 2024–2027 (RevitAPI.xml
    /// của gói Nice3point 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0, kiểm 10/12/2026). Hành vi thật chưa thử trên Revit.
    /// </summary>
    public sealed partial class RevitBackend
    {
        public FamilyLibrarySession FamilyLibrary => FamilyLibrarySession.Shared;

        public IReadOnlyList<LibraryRoot> GetLibraryRoots()
        {
            IDictionary<string, string>? paths = Doc.Application.GetLibraryPaths();
            if (paths == null)
            {
                return new LibraryRoot[0];
            }

            return paths.Select(p => new LibraryRoot(p.Key, p.Value)).OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        public FamilyFileVersion ReadFamilyFileVersion(string fullPath)
        {
            try
            {
                BasicFileInfo info = BasicFileInfo.Extract(fullPath);
                return new FamilyFileVersion(true, info.Format, info.IsSavedInLaterVersion);
            }
            catch (Exception ex) when (ex is Autodesk.Revit.Exceptions.ApplicationException || ex is ArgumentException || ex is InvalidOperationException)
            {
                return new FamilyFileVersion(false, null, false);
            }
        }

        public IReadOnlyList<string> GetLoadedFamilyNames() =>
            new FilteredElementCollector(Doc).OfClass(typeof(Family)).Cast<Family>().Where(f => !f.IsInPlace).Select(f => f.Name).ToList();

        public IReadOnlyList<PlacementHost?> DescribePlacementHosts(IReadOnlyList<long> ids)
        {
            Document doc = Doc;
            var result = new List<PlacementHost?>();
            foreach (long id in ids)
            {
                Element? element = doc.GetElement(RevitCompat.ToId(id));
                result.Add(element == null ? null : DescribeHost(doc, element));
            }

            return result;
        }

        /// <summary>Đợt nâng cấp 2, bước M5: cách đặt của family (cho phần ghi nạp family).</summary>
        internal static PlacementKind M5PlacementOf(FamilySymbol symbol) => PlacementOf(symbol);

        private static PlacementHost DescribeHost(Document doc, Element element)
        {
            long id = RevitCompat.IdValue(element.Id);
            string category = element.Category?.Name ?? string.Empty;
            if (element is Wall wall)
            {
                var host = new PlacementHost(id, PlacementHostKind.Wall, category);
                Curve? curve = (wall.Location as LocationCurve)?.Curve;
                if (curve == null)
                {
                    return new PlacementHost(id, PlacementHostKind.Other, category);
                }

                XYZ start = curve.GetEndPoint(0);
                XYZ end = curve.GetEndPoint(1);
                host.Start = new XY(start.X, start.Y);
                host.End = new XY(end.X, end.Y);
                host.Length = curve.Length;
                host.IsCurved = !(curve is Line);
                host.IsCurtain = wall.WallType?.Kind == WallKind.Curtain;
                host.IsStacked = wall.WallType?.Kind == WallKind.Stacked;
                host.BaseZ = WallBaseZ(doc, wall);
                BoundingBoxXYZ? box = wall.get_BoundingBox(null);
                host.Height = box == null ? 0 : Math.Max(0, box.Max.Z - host.BaseZ);
                return host;
            }

            if (element is Floor floor)
            {
                return new PlacementHost(id, PlacementHostKind.Floor, category) { Faces = Outlines(floor, HostObjectUtils.GetTopFaces(floor)) };
            }

            if (element is Ceiling ceiling)
            {
                return new PlacementHost(id, PlacementHostKind.Ceiling, category) { Faces = Outlines(ceiling, HostObjectUtils.GetBottomFaces(ceiling)) };
            }

            return new PlacementHost(id, PlacementHostKind.Other, category);
        }

        /// <summary>Cao độ chân tường: cao độ tầng (ProjectElevation) cộng Base Offset.</summary>
        internal static double WallBaseZ(Document doc, Wall wall)
        {
            Level? level = doc.GetElement(wall.LevelId) as Level;
            Parameter? offset = wall.get_Parameter(BuiltInParameter.WALL_BASE_OFFSET);
            return (level?.ProjectElevation ?? 0) + (offset != null && offset.HasValue ? offset.AsDouble() : 0);
        }

        /// <summary>Vòng biên (chiếu lên mặt bằng) của từng mặt phẳng; mặt cong bỏ qua.</summary>
        private static IReadOnlyList<IReadOnlyList<IReadOnlyList<XY>>> Outlines(Element host, IList<Reference> faces)
        {
            var result = new List<IReadOnlyList<IReadOnlyList<XY>>>();
            foreach (Reference reference in faces)
            {
                if (!(host.GetGeometryObjectFromReference(reference) is PlanarFace face))
                {
                    continue;
                }

                var loops = new List<IReadOnlyList<XY>>();
                foreach (CurveLoop loop in face.GetEdgesAsCurveLoops())
                {
                    var points = new List<XY>();
                    foreach (Curve curve in loop)
                    {
                        IList<XYZ> tessellated = curve.Tessellate();
                        for (int i = 0; i < tessellated.Count - 1; i++)
                        {
                            points.Add(new XY(tessellated[i].X, tessellated[i].Y));
                        }
                    }

                    if (points.Count >= 3)
                    {
                        loops.Add(points);
                    }
                }

                if (loops.Count > 0)
                {
                    result.Add(loops);
                }
            }

            return result;
        }
    }
}
