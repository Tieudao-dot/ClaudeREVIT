using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Đợt LV1, luồng L2 "Thông minh": phần giả của biên phòng kèm tường bao, đếm vùng kín chưa có phòng, tạo trần, tạo phòng tự động và
    /// chiều mở cửa. Biên phòng giả lấy từ vùng kín của phòng (tim tường); mỗi cạnh gắn với tường chứa nó. Hướng cửa giả theo cùng quy ước
    /// của Revit thật trong mã (mặt trước mặc định quay về bên TRÁI chiều tường, cánh mở ngược mặt trước).
    /// </summary>
    internal sealed partial class FakeRevit
    {
        public const string Lv1L2CeilingCategory = "Ceilings";

        /// <summary>true: Revit giả không đếm được số vùng kín (<c>Lv1L2CountOpenRoomCircuits</c> trả null).</summary>
        public bool Lv1L2CountReturnsNull { get; set; }

        /// <summary>Cộng thêm vào số vùng kín báo cho lệnh (giả bộ đếm báo thấp hơn thật để thử đối chiếu kế hoạch): âm = báo thiếu.</summary>
        public int Lv1L2CountBias { get; set; }

        /// <summary>true: phòng của <c>Lv1L2CreateRoomsAuto</c> có thêm một phòng ma diện tích 0 (Revit thật có thể làm vậy ở vùng hở).</summary>
        public bool Lv1L2AutoMakesOpenRoom { get; set; }

        /// <summary>Lỗi S9: phòng ma diện tích 0 được tạo (và đánh số) TRƯỚC các phòng kín.</summary>
        public bool FbOpenRoomFirst { get; set; }

        /// <summary>true: <c>Nc1CreateRoom</c> trả phòng diện tích 0 (vùng hở) dù có vùng kín: giả cảnh Revit tạo phòng không kín trong một lệnh gộp.</summary>
        public bool Lv1L2ForceOpenRoomResult { get; set; }

        public IReadOnlyList<Lv1L2RoomBoundary> Lv1L2RoomBoundaries(long? levelId)
        {
            Touch("Lv1L2RoomBoundaries");
            var result = new List<Lv1L2RoomBoundary>();
            foreach (FakeElement room in ElementsOf(Nc1RoomCategory).Where(r => !levelId.HasValue || r.LevelId == levelId.Value))
            {
                if (Nc1Flag(room, "nc1.unplaced") || room.Boundary.Count < 3)
                {
                    continue;
                }

                var boundary = new Lv1L2RoomBoundary(room.Id, room.Name, Convert.ToString(room.Extra.TryGetValue("nc1.number", out object? n) ? n : string.Empty) ?? string.Empty,
                    room.LevelId ?? 0, Math.Abs(PlanGeometry.SignedArea(room.Boundary)));
                var segments = new List<Lv1L2BoundarySegment>();
                for (int i = 0; i < room.Boundary.Count; i++)
                {
                    XY a = room.Boundary[i];
                    XY b = room.Boundary[(i + 1) % room.Boundary.Count];
                    segments.Add(new Lv1L2BoundarySegment(a, b, Lv1L2WallContaining(room.LevelId, a, b)));
                }

                boundary.Outer = segments;
                result.Add(boundary);
            }

            return result;
        }

        private long? Lv1L2WallContaining(long? levelId, XY a, XY b)
        {
            double eps = Mm(ToolLimits.PointToleranceMm) * 2;
            foreach (FakeElement wall in ElementsOf("Walls").Where(w => w.LevelId == levelId))
            {
                if (DistanceToSegment(a, wall.Start, wall.End) <= eps && DistanceToSegment(b, wall.Start, wall.End) <= eps)
                {
                    return wall.Id;
                }
            }

            return null;
        }

        private static double DistanceToSegment(XY p, XY a, XY b)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y;
            double l2 = (dx * dx) + (dy * dy);
            double t = l2 < 1e-18 ? 0 : Math.Max(0, Math.Min(1, (((p.X - a.X) * dx) + ((p.Y - a.Y) * dy)) / l2));
            return p.DistanceTo(new XY(a.X + (t * dx), a.Y + (t * dy)));
        }

        public int? Lv1L2CountOpenRoomCircuits(long levelId)
        {
            Touch("Lv1L2CountOpenRoomCircuits");
            if (Lv1L2CountReturnsNull)
            {
                return null;
            }

            return Math.Max(0, Lv1L2OpenFaces(levelId).Count + Lv1L2CountBias);
        }

        /// <summary>Vùng kín của tầng chưa có phòng đặt trong đó.</summary>
        private List<List<XY>> Lv1L2OpenFaces(long levelId)
        {
            var faces = new List<List<XY>>();
            Nc1EnclosedRegion(levelId, new XY(double.MinValue / 4, double.MinValue / 4), faces);
            return faces.Where(f => ElementsOf(Nc1RoomCategory).All(r => r.LevelId != levelId || Nc1Flag(r, "nc1.unplaced") || r.Boundary.Count < 3
                || !Nc1Inside(f, Lv1L2Interior(r.Boundary)))).ToList();
        }

        private static XY Lv1L2Interior(IReadOnlyList<XY> polygon) => new XY(polygon.Average(p => p.X), polygon.Average(p => p.Y));

        public AutoRooms Lv1L2CreateRoomsAuto(long levelId)
        {
            WriteOp();
            var before = new HashSet<long>(ElementsOf(Nc1RoomCategory).Select(r => r.Id));
            var created = new List<Nc1CreatedRoom>();
            List<List<XY>> faces = Lv1L2OpenFaces(levelId);
            if (Lv1L2AutoMakesOpenRoom && FbOpenRoomFirst)
            {
                Lv1L2AddOpenRoom(levelId, created);
            }

            foreach (List<XY> face in faces)
            {
                XY centre = Lv1L2Interior(face);
                FakeElement room = AddElement(Nc1RoomCategory, "Room", levelId, centre, centre);
                room.InListElements = false;
                room.Boundary = face;
                room.Extra["nc1.number"] = Nc1NextNumber();
                Nc1RoomInfo info = Nc1RoomInfoOf(room);
                created.Add(new Nc1CreatedRoom { Id = room.Id, Name = info.Name, Number = info.Number, Area = info.Area, Perimeter = info.Perimeter, Location = centre });
            }

            if (Lv1L2AutoMakesOpenRoom && !FbOpenRoomFirst)
            {
                Lv1L2AddOpenRoom(levelId, created);
            }

            RoomAutoCleanup cleanup = RoomAutoCleanup.Plan(created, before);
            _elements.RemoveAll(e => cleanup.Remove.Contains(e.Id));
            created.RemoveAll(r => cleanup.Remove.Contains(r.Id));
            foreach (KeyValuePair<long, string> change in cleanup.Renumber)
            {
                Find(change.Key)!.Extra["nc1.number"] = change.Value;
                created.First(r => r.Id == change.Key).Number = change.Value;
            }

            return new AutoRooms(created, cleanup.Remove.Count);
        }

        private void Lv1L2AddOpenRoom(long levelId, List<Nc1CreatedRoom> created)
        {
            var spot = new XY(Mm(-123456), Mm(-123456));
            FakeElement open = AddElement(Nc1RoomCategory, "Room", levelId, spot, spot);
            open.InListElements = false;
            open.Extra["nc1.number"] = Nc1NextNumber();
            Nc1RoomInfo info = Nc1RoomInfoOf(open);
            created.Add(new Nc1CreatedRoom { Id = open.Id, Name = info.Name, Number = info.Number, Area = 0, Perimeter = 0, Location = spot });
        }

        public Lv1L2CreatedCeiling Lv1L2CreateCeiling(Lv1L2CeilingRequest request)
        {
            WriteOp();
            TypeInfo type = Type(request.TypeId, TypeKind.Ceiling);
            FakeElement ceiling = AddElement(Lv1L2CeilingCategory, type.FullName, Level(request.LevelId).Id, null, null, null, type.Id);
            ceiling.Boundary = request.Boundary.ToList();
            ceiling.Value = request.HeightAboveLevel;
            ceiling.Extra["lv1l2.height"] = request.HeightAboveLevel;
            return new Lv1L2CreatedCeiling { Id = ceiling.Id, Area = Math.Abs(PlanGeometry.SignedArea(request.Boundary.ToList())), HeightAboveLevel = request.HeightAboveLevel };
        }

        /// <summary>Hướng mặt trước và tay nắm của một cửa giả (đọc lại từ phần tử), hoặc null nếu phần tử không có.</summary>
        public (XY Facing, XY Hand)? Lv1L2Orientation(long id)
        {
            FakeElement? e = Find(id);
            if (e == null || !e.Extra.TryGetValue("lv1l2.facing", out object? f) || !e.Extra.TryGetValue("lv1l2.hand", out object? h))
            {
                return null;
            }

            return ((XY)f!, (XY)h!);
        }

        /// <summary>Đặt hướng cho cửa vừa tạo (mặc định: mặt trước bên trái chiều tường, tay nắm theo chiều tường), rồi áp yêu cầu lật.</summary>
        private void Lv1L2Orient(FakeElement opening, FakeElement wall, OpeningRequest request, out XY facing, out XY hand)
        {
            double length = wall.Start.DistanceTo(wall.End);
            var direction = new XY((wall.End.X - wall.Start.X) / length, (wall.End.Y - wall.Start.Y) / length);
            facing = new XY(-direction.Y, direction.X);
            hand = direction;
            if (request.SwingToward.HasValue)
            {
                XY swing = request.SwingToward.Value;
                if (((facing.X * swing.X) + (facing.Y * swing.Y)) > 0)
                {
                    facing = new XY(-facing.X, -facing.Y);
                }
            }

            if (request.FlipFacing)
            {
                facing = new XY(-facing.X, -facing.Y);
            }

            if (request.FlipHand)
            {
                hand = new XY(-hand.X, -hand.Y);
            }

            opening.Extra["lv1l2.facing"] = facing;
            opening.Extra["lv1l2.hand"] = hand;
        }
    }
}
