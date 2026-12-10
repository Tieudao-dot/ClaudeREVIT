using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M4: phần giả của tường kính, mái đùn, đường phân phòng (cài phần <see cref="IRevitBackend"/> /
    /// <see cref="IRevitWriter"/> khai ở <c>Backend.M4.cs</c>). Đọc gọi <c>Touch</c> đầu tiên, ghi gọi <c>WriteOp</c> đầu tiên.
    /// <list type="bullet">
    /// <item>Tường kính: phần tử "Walls" (<c>Extra["m4.curtain"]</c>), mỗi đường lưới một phần tử "Curtain Grids", mỗi đố một phần tử
    /// "Curtain Wall Mullions", cả hai gắn chủ là tường (<see cref="FakeElement.HostId"/>). Loại tự chia lưới: <see cref="M4AutoGrid"/>.</item>
    /// <item>Mái đùn: một "Reference Planes" tên "AIchatREVIT roof N" và một "Roofs"; biên dạng, đùn (dương = bên trái, như lệnh gửi) ở <c>Extra</c>.</item>
    /// <item>Đường phân phòng: một "Sketch Planes" và mỗi đường một "Room Separation Lines" (không hiện trong <c>list_elements</c>).
    /// Vùng kín của phòng giả (<see cref="Nc1EnclosedRegion"/>) tính cả các đường này, như Revit thật.</item>
    /// </list>
    /// </summary>
    internal sealed partial class FakeRevit
    {
        public const string M4RoomSeparationCategory = "Room Separation Lines";

        /// <summary>Loại tường kính tự chia lưới theo loại (id loại → mô tả), để thử lệnh từ chối <c>grid</c>.</summary>
        public Dictionary<long, string> M4AutoGrid { get; } = new Dictionary<long, string>();

        /// <summary>Giả Revit tạo thêm một đố so với số lệnh tính (lệnh phải lỗi và rollback).</summary>
        public bool M4ExtraMullion { get; set; }

        /// <summary>Yêu cầu mái đùn cuối cùng phần giả nhận (để test so biên dạng, phía đùn).</summary>
        public ExtrusionRoofRequest? M4LastRoof { get; private set; }

        public string? M4CurtainAutoGrid(long typeId)
        {
            Touch("M4CurtainAutoGrid");
            return M4AutoGrid.TryGetValue(typeId, out string? text) ? text : null;
        }

        public CreatedCurtainWall CreateCurtainWall(CurtainWallRequest request)
        {
            WriteOp();
            WallRequest w = request.Wall;
            LevelInfo level = Level(w.LevelId);
            TypeInfo type = Type(w.TypeId, TypeKind.CurtainWall);
            double height = w.TopLevelId.HasValue ? Level(w.TopLevelId.Value).Elevation - (level.Elevation + w.BaseOffset) : w.Height;
            FakeElement wall = AddElement("Walls", type.FullName, level.Id, w.Start, w.End, typeId: type.Id);
            wall.TopLevelId = w.TopLevelId;
            wall.Value = height;
            wall.Extra["m4.curtain"] = true;
            wall.Params["Comments"] = new FakeParam(ParameterKind.Text, false, null);
            wall.Params["Unconnected Height"] = new FakeParam(ParameterKind.Length, w.TopLevelId.HasValue, height);
            wall.Params["Base Offset"] = new FakeParam(ParameterKind.Length, false, w.BaseOffset);
            double length = w.Start.DistanceTo(w.End);
            foreach (double d in request.VerticalLines)
            {
                FakeElement line = AddElement("Curtain Grids", "Curtain Grid", level.Id, hostId: wall.Id);
                line.InListElements = false;
                line.Extra["m4.along"] = d;
            }

            foreach (double h in request.HorizontalLines)
            {
                FakeElement line = AddElement("Curtain Grids", "Curtain Grid", level.Id, hostId: wall.Id);
                line.InListElements = false;
                line.Extra["m4.height"] = h;
            }

            int mullions = 0;
            if (request.MullionTypeId.HasValue)
            {
                TypeInfo mullionType = Type(request.MullionTypeId.Value, TypeKind.Mullion);
                int count = (request.VerticalLines.Count * (request.HorizontalLines.Count + 1)) + (request.HorizontalLines.Count * (request.VerticalLines.Count + 1))
                    + (M4ExtraMullion ? 1 : 0);
                for (int i = 0; i < count; i++)
                {
                    FakeElement mullion = AddElement("Curtain Wall Mullions", mullionType.FullName, level.Id, hostId: wall.Id, typeId: mullionType.Id);
                    mullion.InListElements = false;
                }

                mullions = count;
                if (mullions > request.MaxMullions)
                {
                    throw new ToolException("Revit created " + mullions + " mullions, more than the " + request.MaxMullions + " asked for. The whole command was rolled back; nothing was changed.");
                }
            }

            return new CreatedCurtainWall
            {
                Id = wall.Id,
                Length = length,
                Height = height,
                VerticalLines = request.VerticalLines.Count,
                HorizontalLines = request.HorizontalLines.Count,
                Mullions = mullions,
            };
        }

        public CreatedExtrusionRoof CreateExtrusionRoof(ExtrusionRoofRequest request)
        {
            WriteOp();
            LevelInfo level = Level(request.LevelId);
            TypeInfo type = Type(request.TypeId, TypeKind.Roof);
            M4LastRoof = request;
            int next = ElementsOf("Reference Planes")
                .Select(p => p.Name.StartsWith(request.PlaneNamePrefix, StringComparison.Ordinal)
                    && int.TryParse(p.Name.Substring(request.PlaneNamePrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : 0)
                .DefaultIfEmpty(0).Max() + 1;
            FakeElement plane = AddElement("Reference Planes", request.PlaneNamePrefix + next.ToString(CultureInfo.InvariantCulture), level.Id, request.PlaneStart, request.PlaneEnd);
            plane.InListElements = false;

            FakeElement roof = AddElement("Roofs", type.FullName, level.Id, request.PlaneStart, request.PlaneEnd, typeId: type.Id);
            roof.InListElements = false; // như mái của N2: list_elements không liệt kê mái
            roof.Extra["m4.leftFrom"] = request.ExtrudeFrom;
            roof.Extra["m4.leftTo"] = request.ExtrudeTo;
            roof.Extra["m4.profile"] = string.Join(";", request.Profile.Select(c => (c.IsArc ? "A" : "L") + c.Start + c.End));
            roof.Extra["m4.plane"] = plane.Id;
            return new CreatedExtrusionRoof { Id = roof.Id, PlaneId = plane.Id, PlaneName = plane.Name, Thickness = Mm(400) };
        }

        public CreatedRoomSeparation CreateRoomSeparationLines(RoomSeparationRequest request)
        {
            WriteOp();
            LevelInfo level = Level(request.LevelId);
            FakeElement view = Find(request.ViewId) ?? throw new InvalidOperationException("Không có view " + request.ViewId);
            var result = new CreatedRoomSeparation { RoomsBefore = M4Rooms(level.Id), OpenBefore = M4OpenRegions(level.Id) };
            FakeElement sketch = AddElement("Sketch Planes", level.Name, level.Id);
            sketch.InListElements = false;
            var ids = new List<long>();
            for (int i = 0; i < request.Starts.Count; i++)
            {
                FakeElement line = AddElement(M4RoomSeparationCategory, "Room Separation", level.Id, request.Starts[i], request.Ends[i], hostId: null);
                line.InListElements = false;
                line.Extra["m4.view"] = view.Id;
                ids.Add(line.Id);
            }

            // Revit tự tính lại biên phòng khi có đường phân phòng mới.
            foreach (FakeElement room in ElementsOf(Nc1RoomCategory).Where(r => r.LevelId == level.Id && !r.Extra.ContainsKey("nc1.unplaced")))
            {
                room.Boundary = Nc1EnclosedRegion(level.Id, room.Start) ?? new List<XY>();
            }

            result.LineIds = ids;
            result.SketchPlaneId = sketch.Id;
            result.RoomsAfter = M4Rooms(level.Id);
            result.OpenAfter = M4OpenRegions(level.Id);
            return result;
        }

        private List<M4RoomArea> M4Rooms(long levelId) => ElementsOf(Nc1RoomCategory)
            .Where(r => r.LevelId == levelId && !r.Extra.ContainsKey("nc1.unplaced"))
            .Select(r => new M4RoomArea(r.Id, Convert.ToString(r.Extra.TryGetValue("nc1.number", out object? n) ? n : string.Empty, CultureInfo.InvariantCulture) ?? string.Empty,
                r.Name, r.Boundary.Count >= 3 ? Math.Abs(PlanGeometry.SignedArea(r.Boundary)) : 0))
            .ToList();

        /// <summary>
        /// Như PlanTopology của Revit: mọi vùng kín trên tầng (tìm bằng cách dò hai bên giữa mỗi tường / đường phân phòng) mà chưa có
        /// phòng nào đặt bên trong. Điểm trả về là trọng tâm gần đúng (trung bình đỉnh) nếu nằm trong vùng, không thì điểm dò.
        /// </summary>
        private List<M4Region> M4OpenRegions(long levelId)
        {
            double eps = Mm(ToolLimits.PointToleranceMm) * 5;
            var faces = new List<List<XY>>();
            var probes = new List<XY>();
            foreach (FakeElement segment in _elements.Where(e => !e.IsType && e.LevelId == levelId && (e.Category == "Walls" || e.Category == M4RoomSeparationCategory)))
            {
                double length = segment.Start.DistanceTo(segment.End);
                if (length <= eps)
                {
                    continue;
                }

                XY mid = new XY((segment.Start.X + segment.End.X) / 2, (segment.Start.Y + segment.End.Y) / 2);
                double nx = -(segment.End.Y - segment.Start.Y) / length, ny = (segment.End.X - segment.Start.X) / length;
                foreach (int side in new[] { 1, -1 })
                {
                    XY probe = new XY(mid.X + (side * nx * eps), mid.Y + (side * ny * eps));
                    List<XY>? face = Nc1EnclosedRegion(levelId, probe);
                    if (face != null && !faces.Any(f => M4SameFace(f, face)))
                    {
                        faces.Add(face);
                        probes.Add(probe);
                    }
                }
            }

            var regions = new List<M4Region>();
            List<FakeElement> rooms = ElementsOf(Nc1RoomCategory).Where(r => r.LevelId == levelId && !r.Extra.ContainsKey("nc1.unplaced")).ToList();
            for (int i = 0; i < faces.Count; i++)
            {
                List<XY> face = faces[i];
                if (rooms.Any(r => M4Inside(face, r.Start)))
                {
                    continue;
                }

                XY centre = new XY(face.Average(p => p.X), face.Average(p => p.Y));
                regions.Add(new M4Region(Math.Abs(PlanGeometry.SignedArea(face)), M4Inside(face, centre) ? centre : probes[i]));
            }

            return regions;
        }

        private static bool M4SameFace(List<XY> a, List<XY> b) =>
            a.Count == b.Count && Math.Abs(PlanGeometry.SignedArea(a) - PlanGeometry.SignedArea(b)) < 1e-9 && a.All(p => b.Any(q => q.DistanceTo(p) < 1e-9));

        private static bool M4Inside(List<XY> polygon, XY point)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
            {
                XY p = polygon[i], q = polygon[j];
                if ((p.Y > point.Y) != (q.Y > point.Y) && point.X < ((q.X - p.X) * (point.Y - p.Y) / (q.Y - p.Y)) + p.X)
                {
                    inside = !inside;
                }
            }

            return inside;
        }
    }
}
