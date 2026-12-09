using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp N1 (xoay, mirror, lỗ mở, phòng): phần đọc Revit mới. Bản thật ở <c>Tools/RevitBackend.Nc1.cs</c>, bản giả ở
    /// <c>tests/…/Tools/FakeRevit.Nc1.cs</c>. Tên phương thức có tiền tố <c>Nc1</c> để không trùng phương thức các đợt chạy song
    /// song thêm vào cùng giao diện. Số đo vào / ra là đơn vị nội bộ.
    /// </summary>
    public partial interface IRevitBackend
    {
        /// <summary>
        /// Mọi phòng trong mô hình (kể cả phòng chưa đặt và phòng không kín), dùng cho lệnh <c>list_rooms</c> và kiểm số phòng
        /// trùng khi tạo phòng. Các đợt sau (N4 gắn tag phòng, N5 kiểm phòng không kín) đọc phòng qua lệnh <c>list_rooms</c>.
        /// </summary>
        IReadOnlyList<Nc1RoomInfo> Nc1ListRooms();

        /// <summary>Phòng (đã đặt) chứa điểm <paramref name="point"/> trên tầng <paramref name="levelId"/>, hoặc null.</summary>
        Nc1RoomInfo? Nc1RoomAt(long levelId, XY point);

        /// <summary>
        /// Khung bao chung trên mặt bằng của các phần tử (tâm xoay mặc định của <c>rotate_elements</c>), hoặc null nếu không phần
        /// tử nào có khung bao.
        /// </summary>
        Nc1PlanBox? Nc1PlanBounds(IReadOnlyList<long> ids);

        /// <summary>Trục lưới theo tên (không phân biệt hoa thường), hoặc null nếu không có trục đó.</summary>
        Nc1GridAxis? Nc1FindGrid(string name);

        /// <summary>
        /// Lý do Revit không lật đối xứng được các phần tử này cùng nhau (<c>ElementTransformUtils.CanMirrorElements</c> trả false,
        /// hoặc lẫn phần tử chỉ thuộc một view như ghi chú với phần tử mô hình), hoặc null nếu được.
        /// </summary>
        string? Nc1MirrorProblem(IReadOnlyList<long> ids);

        /// <summary>Phần tử chủ của lỗ mở (tường, sàn, mái, trần) theo id, hoặc null nếu không có phần tử đó.</summary>
        Nc1OpeningHost? Nc1DescribeHost(long id);

        /// <summary>
        /// Phần tử chủ dạng tường, sàn, mái, trần (Revit: <c>HostObject</c>) của các phần tử gắn chủ trong danh sách (cửa đi, cửa sổ
        /// trên tường; lỗ mở), không kể phần tử chủ đã có trong danh sách, mỗi id một lần. Xoay / lật một cửa làm Revit sửa cả lỗ cắt
        /// trên tường chủ (lật giữ bản gốc thì đặt bản sao lên tường chủ), nên lệnh kiểm workshared cả các phần tử này (bước test
        /// N1). Tầng của phần tử đặt theo tầng không tính.
        /// </summary>
        IReadOnlyList<long> Nc1HostsOf(IReadOnlyList<long> ids);
    }

    /// <summary>Đợt nâng cấp N1: thao tác ghi mới (chỉ dùng bên trong <see cref="IRevitBackend.RunWrite{T}"/>).</summary>
    public partial interface IRevitWriter
    {
        /// <summary>
        /// Xoay các phần tử quanh trục đứng qua <paramref name="center"/> góc <paramref name="angle"/> (đơn vị nội bộ, dương =
        /// ngược chiều kim đồng hồ nhìn từ trên). Phần tử gắn với chúng (cửa trên tường) xoay theo.
        /// </summary>
        void Nc1Rotate(IReadOnlyList<long> ids, XY center, double angle);

        /// <summary>
        /// Lật đối xứng các phần tử qua mặt phẳng đứng chứa đường <paramref name="axisStart"/> → <paramref name="axisEnd"/>.
        /// <paramref name="keepOriginal"/>: tạo bản đối xứng, giữ bản gốc; trả id các phần tử mới (kể cả phần tử Revit chép kèm).
        /// Không giữ bản gốc thì lật chính các phần tử và trả đúng danh sách phần tử mới Revit báo (theo tài liệu Revit API: rỗng);
        /// lớp lệnh coi danh sách khác rỗng là Revit đã tạo bản sao ngoài ý và rollback cả lệnh (bước test N1).
        /// </summary>
        IReadOnlyList<long> Nc1Mirror(IReadOnlyList<long> ids, XY axisStart, XY axisEnd, bool keepOriginal);

        /// <summary>Tạo một lỗ mở (shaft, lỗ sàn / mái / trần, lỗ chữ nhật trên tường thẳng).</summary>
        Nc1CreatedOpening Nc1CreateOpening(Nc1OpeningRequest request);

        /// <summary>
        /// Tạo một phòng tại điểm trên tầng. Điểm đã có phòng hoặc vùng không kín (Revit tạo phòng diện tích 0) thì ném
        /// <see cref="ToolException"/> (cả lệnh rollback, điểm Đ7). <paramref name="index"/>: vị trí trong danh sách để báo lỗi.
        /// </summary>
        Nc1CreatedRoom Nc1CreateRoom(long levelId, XY point, string? name, string? number, int index);
    }

    /// <summary>Một phòng (đơn vị nội bộ).</summary>
    public sealed class Nc1RoomInfo
    {
        public Nc1RoomInfo(long id, string name, string number)
        {
            Id = id;
            Name = name;
            Number = number;
        }

        public long Id { get; }

        public string Name { get; }

        public string Number { get; }

        public long? LevelId { get; set; }

        public string? LevelName { get; set; }

        /// <summary>Diện tích Revit tính (đơn vị nội bộ); 0 nếu phòng không kín hoặc chưa đặt.</summary>
        public double Area { get; set; }

        /// <summary>Chu vi (đơn vị nội bộ); 0 nếu phòng không kín hoặc chưa đặt.</summary>
        public double Perimeter { get; set; }

        /// <summary>Điểm đặt phòng, hoặc null nếu phòng chưa đặt (có trong bảng thống kê nhưng không có vị trí).</summary>
        public XY? Location { get; set; }

        /// <summary>Tên giai đoạn (phase) của phòng, nếu đọc được.</summary>
        public string? Phase { get; set; }

        public bool IsPlaced => Location.HasValue;
    }

    /// <summary>Khung bao trên mặt bằng (đơn vị nội bộ).</summary>
    public sealed class Nc1PlanBox
    {
        public Nc1PlanBox(XY min, XY max)
        {
            Min = min;
            Max = max;
        }

        public XY Min { get; }

        public XY Max { get; }

        public XY Center => new XY((Min.X + Max.X) / 2, (Min.Y + Max.Y) / 2);
    }

    /// <summary>Trục lưới: tên thật, hai đầu (đơn vị nội bộ), có thẳng không.</summary>
    public sealed class Nc1GridAxis
    {
        public Nc1GridAxis(string name, XY start, XY end, bool isStraight)
        {
            Name = name;
            Start = start;
            End = end;
            IsStraight = isStraight;
        }

        public string Name { get; }

        public XY Start { get; }

        public XY End { get; }

        public bool IsStraight { get; }
    }

    /// <summary>Loại phần tử chủ của lỗ mở.</summary>
    public enum Nc1HostKind
    {
        Other,
        Wall,
        Floor,
        Roof,
        Ceiling,
    }

    /// <summary>Phần tử chủ của lỗ mở (đơn vị nội bộ).</summary>
    public sealed class Nc1OpeningHost
    {
        public Nc1OpeningHost(long id, Nc1HostKind kind, string category, string name)
        {
            Id = id;
            Kind = kind;
            Category = category;
            Name = name;
        }

        public long Id { get; }

        public Nc1HostKind Kind { get; }

        public string Category { get; }

        public string Name { get; }

        /// <summary>Tường: đường định vị là đoạn thẳng (lỗ chữ nhật chỉ làm trên tường thẳng).</summary>
        public bool IsStraightWall { get; set; }

        /// <summary>Tường: đầu và cuối đường định vị.</summary>
        public XY Start { get; set; }

        public XY End { get; set; }

        /// <summary>Tường: chiều cao thực (từ chân tới đỉnh tường).</summary>
        public double Height { get; set; }

        /// <summary>Tường xếp chồng (stacked wall): Revit không cho lỗ chữ nhật trên tường xếp chồng xiên; báo trước.</summary>
        public bool IsStacked { get; set; }
    }

    /// <summary>Kiểu lỗ mở của <c>create_openings</c>.</summary>
    public enum Nc1OpeningKind
    {
        /// <summary>Shaft xuyên tầng: cắt sàn, trần, mái giữa hai tầng.</summary>
        Shaft,

        /// <summary>Lỗ trên một sàn, mái hoặc trần (cắt thẳng đứng).</summary>
        Floor,

        /// <summary>Lỗ chữ nhật trên một tường thẳng.</summary>
        Wall,
    }

    /// <summary>Một lỗ mở cần tạo (đơn vị nội bộ, đã kiểm ở lớp lệnh).</summary>
    public sealed class Nc1OpeningRequest
    {
        public Nc1OpeningKind Kind { get; set; }

        /// <summary>Shaft: tầng chân và tầng đỉnh.</summary>
        public long BaseLevelId { get; set; }

        public long TopLevelId { get; set; }

        /// <summary>Lỗ sàn / mái / trần: phần tử chủ. Lỗ tường: tường.</summary>
        public long HostId { get; set; }

        /// <summary>Shaft, lỗ sàn: đa giác đường bao ngược chiều kim đồng hồ, không lặp điểm đầu.</summary>
        public IReadOnlyList<XY> Boundary { get; set; } = new XY[0];

        /// <summary>Lỗ tường: khoảng cách từ đầu tường (Start) tới tâm lỗ theo phương tường.</summary>
        public double OffsetAlongWall { get; set; }

        public double Width { get; set; }

        /// <summary>Lỗ tường: cao độ mép dưới lỗ so với chân tường.</summary>
        public double Sill { get; set; }

        public double Height { get; set; }
    }

    /// <summary>Lỗ mở đã tạo (đơn vị nội bộ).</summary>
    public sealed class Nc1CreatedOpening
    {
        public long Id { get; set; }

        /// <summary>Lỗ tường: bề rộng và chiều cao thực Revit đọc lại (nếu đọc được).</summary>
        public double? Width { get; set; }

        public double? Height { get; set; }
    }

    /// <summary>Phòng đã tạo (đơn vị nội bộ).</summary>
    public sealed class Nc1CreatedRoom
    {
        public long Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public string Number { get; set; } = string.Empty;

        public double Area { get; set; }

        public double Perimeter { get; set; }

        public XY Location { get; set; }
    }
}
