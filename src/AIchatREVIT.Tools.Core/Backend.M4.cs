using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M4: phần đọc Revit mới (cài thật ở <c>Tools/RevitBackend.M4.cs</c>, giả ở <c>FakeRevit.M4.cs</c>).
    /// </summary>
    public partial interface IRevitBackend
    {
        /// <summary>
        /// Loại tường kính <paramref name="typeId"/> đã tự chia lưới theo loại (Revit: thông số "Layout" của lưới đứng / ngang khác
        /// None) thì trả mô tả ngắn tiếng Anh (vd "vertical grid: Fixed Distance"), không thì null. Lệnh từ chối <c>grid</c> khi có,
        /// vì lưới thêm sẽ chồng lên lưới của loại.
        /// </summary>
        string? M4CurtainAutoGrid(long typeId);
    }

    /// <summary>Đợt nâng cấp 2, bước M4: thao tác ghi mới (cài thật ở <c>Tools/RevitWriter.M4.cs</c>, giả ở <c>FakeRevit.M4.cs</c>).</summary>
    public partial interface IRevitWriter
    {
        /// <summary>
        /// Một tường kính (loại <c>WallKind.Curtain</c>), rồi đường lưới tại các khoảng đã tính (đứng trước, ngang sau), rồi đố trên mọi
        /// đoạn của các đường lưới vừa thêm (nếu có loại đố). Revit tạo nhiều phần tử hơn số đã khai cho cổng thì ném
        /// <see cref="ToolException"/> (rollback cả lệnh).
        /// </summary>
        CreatedCurtainWall CreateCurtainWall(CurtainWallRequest request);

        /// <summary>Một mặt phẳng tham chiếu đứng qua <see cref="ExtrusionRoofRequest.PlaneStart"/>→<see cref="ExtrusionRoofRequest.PlaneEnd"/>, rồi mái đùn trên mặt phẳng đó.</summary>
        CreatedExtrusionRoof CreateExtrusionRoof(ExtrusionRoofRequest request);

        /// <summary>
        /// Một mặt phẳng vẽ (SketchPlane) mới ở tầng, rồi các đường phân phòng trên mặt bằng của tầng. Đọc diện tích phòng và các vùng kín
        /// chưa có phòng của tầng trước và sau (trong cùng Transaction: Revit chỉ tính vùng kín khi tài liệu đang sửa được).
        /// </summary>
        CreatedRoomSeparation CreateRoomSeparationLines(RoomSeparationRequest request);
    }

    /// <summary>Đơn vị nội bộ.</summary>
    public sealed class CurtainWallRequest
    {
        public WallRequest Wall { get; set; } = new WallRequest();

        /// <summary>Vị trí các đường lưới đứng: khoảng cách đo dọc tường từ đầu tường (điểm Start).</summary>
        public IReadOnlyList<double> VerticalLines { get; set; } = new double[0];

        /// <summary>Vị trí các đường lưới ngang: độ cao đo từ chân tường (cao độ tầng + Base Offset).</summary>
        public IReadOnlyList<double> HorizontalLines { get; set; } = new double[0];

        /// <summary>Loại đố đặt trên mọi đoạn của các đường lưới vừa thêm, hoặc null (không đặt đố).</summary>
        public long? MullionTypeId { get; set; }

        /// <summary>Số đố tối đa được tạo (bằng số đã khai cho cổng); Revit tạo nhiều hơn thì lệnh lỗi và rollback.</summary>
        public int MaxMullions { get; set; }
    }

    public sealed class CreatedCurtainWall
    {
        public long Id { get; set; }

        /// <summary>Chiều dài, chiều cao thực (đơn vị nội bộ).</summary>
        public double Length { get; set; }

        public double Height { get; set; }

        /// <summary>Số đường lưới đứng / ngang đã thêm và số đố đã tạo.</summary>
        public int VerticalLines { get; set; }

        public int HorizontalLines { get; set; }

        public int Mullions { get; set; }
    }

    /// <summary>Đơn vị nội bộ.</summary>
    public sealed class ExtrusionRoofRequest
    {
        public long LevelId { get; set; }

        public long TypeId { get; set; }

        /// <summary>View truyền cho mặt phẳng tham chiếu (mặt bằng của tầng), hoặc null để Revit thật dùng view đang mở.</summary>
        public long? ViewId { get; set; }

        /// <summary>Đường trên mặt bằng; biên dạng vẽ trong mặt phẳng đứng qua đường này.</summary>
        public XY PlaneStart { get; set; }

        public XY PlaneEnd { get; set; }

        /// <summary>Biên dạng hở: mỗi đoạn có X = u (dọc đường, tính từ <see cref="PlaneStart"/>), Y = z (cao hơn tầng).</summary>
        public IReadOnlyList<PlanCurve> Profile { get; set; } = new PlanCurve[0];

        /// <summary>Đùn từ / tới, đo vuông góc mặt phẳng, dương về BÊN TRÁI hướng start → end nhìn từ trên; From &lt; To.</summary>
        public double ExtrudeFrom { get; set; }

        public double ExtrudeTo { get; set; }

        /// <summary>Đầu tên mặt phẳng tham chiếu; phần ghi thêm số nhỏ nhất chưa dùng ("AIchatREVIT roof 3").</summary>
        public string PlaneNamePrefix { get; set; } = string.Empty;
    }

    public sealed class CreatedExtrusionRoof
    {
        public long Id { get; set; }

        public long PlaneId { get; set; }

        public string PlaneName { get; set; } = string.Empty;

        /// <summary>Bề dày mái theo loại, nếu đọc được.</summary>
        public double? Thickness { get; set; }
    }

    /// <summary>Đơn vị nội bộ.</summary>
    public sealed class RoomSeparationRequest
    {
        public long LevelId { get; set; }

        /// <summary>Mặt bằng của tầng (đường phân phòng thuộc view này).</summary>
        public long ViewId { get; set; }

        public IReadOnlyList<XY> Starts { get; set; } = new XY[0];

        public IReadOnlyList<XY> Ends { get; set; } = new XY[0];
    }

    public sealed class CreatedRoomSeparation
    {
        public IReadOnlyList<long> LineIds { get; set; } = new long[0];

        public long SketchPlaneId { get; set; }

        /// <summary>Phòng (đã đặt) trên tầng trước và sau khi thêm đường.</summary>
        public IReadOnlyList<M4RoomArea> RoomsBefore { get; set; } = new M4RoomArea[0];

        public IReadOnlyList<M4RoomArea> RoomsAfter { get; set; } = new M4RoomArea[0];

        /// <summary>Vùng kín chưa có phòng trên tầng trước và sau khi thêm đường.</summary>
        public IReadOnlyList<M4Region> OpenBefore { get; set; } = new M4Region[0];

        public IReadOnlyList<M4Region> OpenAfter { get; set; } = new M4Region[0];
    }

    /// <summary>Một phòng và diện tích (đơn vị nội bộ; 0 = phòng không kín).</summary>
    public sealed class M4RoomArea
    {
        public M4RoomArea(long id, string number, string name, double area)
        {
            Id = id;
            Number = number;
            Name = name;
            Area = area;
        }

        public long Id { get; }

        public string Number { get; }

        public string Name { get; }

        public double Area { get; }
    }

    /// <summary>Một vùng kín trên mặt bằng (đơn vị nội bộ): diện tích và một điểm nằm trong.</summary>
    public sealed class M4Region
    {
        public M4Region(double area, XY point)
        {
            Area = area;
            Point = point;
        }

        public double Area { get; }

        public XY Point { get; }
    }
}
