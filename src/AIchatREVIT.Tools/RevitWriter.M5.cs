using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M5: đặt family gắn chủ và nạp family từ thư viện. Mọi thao tác chạy trong Transaction do
    /// <c>RevitTransactions</c> mở (qua <c>ToolContext.Write</c>); lỗi thì ném <see cref="ToolException"/> và cả lệnh rollback.
    /// <c>NewFamilyInstance</c> (điểm + chủ + tầng; Reference + điểm + hướng), <c>HostObjectUtils.GetSideFaces</c> / <c>GetTopFaces</c> /
    /// <c>GetBottomFaces</c>, <c>Face.Project</c>, <c>Document.LoadFamily</c> / <c>LoadFamilySymbol</c> có cùng chữ ký ở cả bốn đời
    /// 2024–2027 (RevitAPI.xml của gói Nice3point, kiểm 10/12/2026). Hành vi thật chưa thử trên Revit.
    /// </summary>
    internal sealed partial class RevitWriter
    {
        public CreatedHostedInstance PlaceHostedInstance(HostedInstanceRequest request)
        {
            FamilySymbol symbol = GetSymbol(request.TypeId);
            Element host = RevitBackend.FindElement(_doc, request.HostId);
            FamilyInstance instance = request.HostKind == PlacementHostKind.Wall
                ? PlaceOnWall(request, symbol, host)
                : PlaceOnFloorOrCeiling(request, symbol, host);

            _doc.Regenerate();
            XYZ? actual = (instance.Location as LocationPoint)?.Point;
            return new CreatedHostedInstance
            {
                Id = RevitCompat.IdValue(instance.Id),
                Location = actual == null ? request.Point : new XY(actual.X, actual.Y),
                Z = actual?.Z ?? 0,
            };
        }

        public LoadedFamily LoadLibraryFamily(FamilyLoadRequest request)
        {
            var options = new NoOverwriteFamilyLoadOptions();
            Family? family = null;
            if (request.TypeNames.Count == 0)
            {
                if (!_doc.LoadFamily(request.FullPath, options, out family) || family == null)
                {
                    throw new ToolException("Revit did not load family \"" + request.FamilyName + "\" (the file may be damaged, or a family with this name "
                        + "is already in the project). Nothing was changed.");
                }
            }
            else
            {
                foreach (string typeName in request.TypeNames)
                {
                    if (!_doc.LoadFamilySymbol(request.FullPath, typeName, options, out FamilySymbol loaded) || loaded == null)
                    {
                        throw new ToolException("Type \"" + typeName + "\" was not found in family \"" + request.FamilyName + "\" (type names are listed in "
                            + "its type catalog .txt file). Nothing was changed.");
                    }

                    family = loaded.Family;
                }
            }

            if (family == null)
            {
                throw new ToolException("Revit did not load family \"" + request.FamilyName + "\". Nothing was changed.");
            }

            List<FamilySymbol> symbols = family.GetFamilySymbolIds().Select(id => _doc.GetElement(id)).OfType<FamilySymbol>().ToList();
            return new LoadedFamily
            {
                Id = RevitCompat.IdValue(family.Id),
                FamilyName = family.Name,
                Category = family.FamilyCategory?.Name ?? string.Empty,
                Placement = symbols.Count == 0 ? PlacementKind.Other : RevitBackend.M5PlacementOf(symbols[0]),
                TypeNames = symbols.Select(s => s.Name).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList(),
            };
        }

        private FamilyInstance PlaceOnWall(HostedInstanceRequest request, FamilySymbol symbol, Element host)
        {
            if (!(host is Wall wall) || !((wall.Location as LocationCurve)?.Curve is Line line))
            {
                throw new ToolException("Element " + RevitBackend.Id(request.HostId) + " is no longer a straight wall. Nothing was changed.");
            }

            double baseZ = RevitBackend.WallBaseZ(_doc, wall);
            XYZ onLine = line.Evaluate(Math.Min(1, request.Along / line.Length), true);
            XYZ outward = request.Side == HostFaceSide.Exterior ? wall.Orientation : wall.Orientation.Negate();
            var point = new XYZ(onLine.X, onLine.Y, baseZ + request.AboveBase);

            if (request.Placement == PlacementKind.WorkPlane)
            {
                ShellLayerType layer = request.Side == HostFaceSide.Exterior ? ShellLayerType.Exterior : ShellLayerType.Interior;
                Reference face = FaceAt(wall, HostObjectUtils.GetSideFaces(wall, layer), point + outward * (wall.Width / 2), out XYZ onFace)
                    ?? throw new ToolException("Wall " + RevitBackend.Id(request.HostId) + " has no flat " + (request.Side == HostFaceSide.Exterior ? "exterior" : "interior")
                        + " face at along_mm " + Mm(request.Along) + ", elevation_mm " + Mm(request.AboveBase) + ". Nothing was changed.");
                return _doc.Create.NewFamilyInstance(face, onFace, line.Direction, symbol);
            }

            Level level = GetLevel(RevitCompat.IdValue(wall.LevelId));
            FamilyInstance instance = _doc.Create.NewFamilyInstance(point + outward * (wall.Width / 2), symbol, wall, level, StructuralType.NonStructural);
            Parameter? elevation = Writable(instance, BuiltInParameter.INSTANCE_ELEVATION_PARAM);
            if (elevation != null)
            {
                elevation.Set(point.Z - BaseZ(level));
            }

            _doc.Regenerate();
            if (instance.CanFlipFacing && instance.FacingOrientation.DotProduct(outward) < 0)
            {
                instance.flipFacing();
            }

            return instance;
        }

        private FamilyInstance PlaceOnFloorOrCeiling(HostedInstanceRequest request, FamilySymbol symbol, Element host)
        {
            bool isFloor = request.HostKind == PlacementHostKind.Floor;
            IList<Reference> faces;
            if (isFloor && host is Floor floor)
            {
                faces = HostObjectUtils.GetTopFaces(floor);
            }
            else if (!isFloor && host is Ceiling ceiling)
            {
                faces = HostObjectUtils.GetBottomFaces(ceiling);
            }
            else
            {
                throw new ToolException("Element " + RevitBackend.Id(request.HostId) + " is no longer a " + (isFloor ? "floor" : "ceiling") + ". Nothing was changed.");
            }

            Reference face = FaceAt(host, faces, new XYZ(request.Point.X, request.Point.Y, 0), out XYZ onFace)
                ?? throw new ToolException("Point (x_mm " + Mm(request.Point.X) + ", y_mm " + Mm(request.Point.Y) + ") is not on a flat "
                    + (isFloor ? "top face of floor " : "bottom face of ceiling ") + RevitBackend.Id(request.HostId) + ". Nothing was changed.");

            if (request.Placement == PlacementKind.WorkPlane)
            {
                var direction = new XYZ(Math.Cos(request.Rotation), Math.Sin(request.Rotation), 0);
                return _doc.Create.NewFamilyInstance(face, onFace, direction, symbol);
            }

            Level level = GetLevel(RevitCompat.IdValue(host.LevelId));
            FamilyInstance instance = _doc.Create.NewFamilyInstance(onFace, symbol, host, level, StructuralType.NonStructural);
            Rotate(instance, onFace, request.Rotation);
            return instance;
        }

        /// <summary>
        /// Mặt phẳng chứa điểm (chiếu theo phương đứng với sàn, trần; theo pháp tuyến với mặt tường). Trả điểm trên mặt; không có
        /// mặt nào chứa điểm thì null.
        /// </summary>
        private static Reference? FaceAt(Element host, IList<Reference> faces, XYZ point, out XYZ onFace)
        {
            onFace = point;
            Reference? best = null;
            double bestDistance = double.MaxValue;
            foreach (Reference reference in faces)
            {
                if (!(host.GetGeometryObjectFromReference(reference) is PlanarFace face))
                {
                    continue;
                }

                XYZ probe = point;
                if (Math.Abs(face.FaceNormal.Z) > 0.5)
                {
                    // Mặt nằm (sàn, trần): đưa điểm lên đúng mặt phẳng theo phương đứng.
                    double z = face.Origin.Z - ((point.X - face.Origin.X) * face.FaceNormal.X + (point.Y - face.Origin.Y) * face.FaceNormal.Y) / face.FaceNormal.Z;
                    probe = new XYZ(point.X, point.Y, z);
                }

                IntersectionResult? projected = face.Project(probe);
                if (projected == null || !face.IsInside(projected.UVPoint))
                {
                    continue;
                }

                double distance = projected.XYZPoint.DistanceTo(probe);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = reference;
                    onFace = projected.XYZPoint;
                }
            }

            return best;
        }
    }
}
