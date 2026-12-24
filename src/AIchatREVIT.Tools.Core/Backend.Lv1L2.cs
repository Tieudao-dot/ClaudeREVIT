using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt LV1, luồng L2 "Thông minh": phần đọc Revit mới (biên phòng kèm tường bao, số vòng phòng chưa đặt). Bản thật ở
    /// <c>Tools/RevitBackend.Lv1L2.cs</c>, bản giả ở <c>tests/…/Tools/FakeRevit.Lv1L2.cs</c>. Số đo vào / ra là đơn vị nội bộ.
    /// </summary>
    public partial interface IRevitBackend
    {
        /// <summary>
        /// Biên của các phòng đã đặt và kín (diện tích &gt; 0) trên tầng <paramref name="levelId"/> (null = mọi tầng), theo mép trong
        /// tường (Revit: <c>SpatialElementBoundaryLocation.Finish</c>), kèm id tường ứng với từng đoạn biên. Lệnh đọc phòng của luồng L2
        /// (<c>list_rooms</c> có biên, cửa theo phòng, trần, <c>resolve_points</c>) đọc qua hàm này.
        /// </summary>
        IReadOnlyList<Lv1L2RoomBoundary> Lv1L2RoomBoundaries(long? levelId);

        /// <summary>
        /// Số vùng kín chưa có phòng trên tầng (Revit: <c>PlanTopology</c>, vòng <c>PlanCircuit</c> chưa có phòng, bỏ vòng ngoài cùng),
        /// để <c>create_rooms</c> tự động khai đúng số phần tử với cổng an toàn trước khi chạy. Null nếu không đếm được (lệnh từ chối).
        /// </summary>
        int? Lv1L2CountOpenRoomCircuits(long levelId);
    }

    /// <summary>Đợt LV1, luồng L2: thao tác ghi mới (chỉ dùng bên trong <see cref="IRevitBackend.RunWrite{T}"/>).</summary>
    public partial interface IRevitWriter
    {
        /// <summary>Tạo một trần theo đa giác biên (ngược chiều kim đồng hồ, không lặp điểm đầu) ở cao độ cho trước so với tầng.</summary>
        Lv1L2CreatedCeiling Lv1L2CreateCeiling(Lv1L2CeilingRequest request);

        /// <summary>
        /// Đặt phòng cho mọi vùng kín chưa có phòng của tầng (Revit: <c>NewRooms2(Level)</c>). S9 (chủ dự án duyệt 24/12/2026): phòng Revit vừa
        /// tạo mà diện tích 0 (khe giữa hai tường, vùng hở) thì gỡ ngay, giữ các phòng còn lại; phòng bị gỡ VẪN có trong kết quả với diện tích 0
        /// để lớp lệnh đếm và báo.
        /// </summary>
        IReadOnlyList<Nc1CreatedRoom> Lv1L2CreateRoomsAuto(long levelId);
    }

    /// <summary>Một đoạn biên phòng: hai đầu (đơn vị nội bộ) và tường tạo ra đoạn đó (null nếu là đường phân phòng, cột, hay không phải tường).</summary>
    public sealed class Lv1L2BoundarySegment
    {
        public Lv1L2BoundarySegment(XY start, XY end, long? wallId)
        {
            Start = start;
            End = end;
            WallId = wallId;
        }

        public XY Start { get; }

        public XY End { get; }

        public long? WallId { get; }

        public double Length => Start.DistanceTo(End);
    }

    /// <summary>Biên một phòng (đơn vị nội bộ): vòng ngoài là <see cref="Outer"/>, các vòng trong (cột, giếng) là <see cref="Holes"/>.</summary>
    public sealed class Lv1L2RoomBoundary
    {
        public Lv1L2RoomBoundary(long id, string name, string number, long levelId, double area)
        {
            Id = id;
            Name = name;
            Number = number;
            LevelId = levelId;
            Area = area;
        }

        public long Id { get; }

        public string Name { get; }

        public string Number { get; }

        public long LevelId { get; }

        /// <summary>Diện tích Revit tính (đơn vị nội bộ).</summary>
        public double Area { get; }

        public IReadOnlyList<Lv1L2BoundarySegment> Outer { get; set; } = new Lv1L2BoundarySegment[0];

        public IReadOnlyList<IReadOnlyList<Lv1L2BoundarySegment>> Holes { get; set; } = new IReadOnlyList<Lv1L2BoundarySegment>[0];

        /// <summary>Các đỉnh của vòng ngoài theo thứ tự (điểm đầu của từng đoạn).</summary>
        public IReadOnlyList<XY> OuterPoints
        {
            get
            {
                var points = new List<XY>();
                foreach (Lv1L2BoundarySegment segment in Outer)
                {
                    points.Add(segment.Start);
                }

                return points;
            }
        }
    }

    /// <summary>Yêu cầu tạo trần (đơn vị nội bộ, đã kiểm ở lớp lệnh).</summary>
    public sealed class Lv1L2CeilingRequest
    {
        public long LevelId { get; set; }

        public long TypeId { get; set; }

        /// <summary>Đa giác biên ngược chiều kim đồng hồ, không lặp điểm đầu.</summary>
        public IReadOnlyList<XY> Boundary { get; set; } = new XY[0];

        /// <summary>Cao độ của mặt dưới trần so với tầng <see cref="LevelId"/> (Height Offset From Level).</summary>
        public double HeightAboveLevel { get; set; }
    }

    /// <summary>Trần đã tạo (đơn vị nội bộ).</summary>
    public sealed class Lv1L2CreatedCeiling
    {
        public long Id { get; set; }

        /// <summary>Diện tích Revit tính, nếu đọc được.</summary>
        public double? Area { get; set; }

        /// <summary>Cao độ thật so với tầng, đọc lại từ Revit nếu đọc được.</summary>
        public double? HeightAboveLevel { get; set; }
    }
}
