using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp N5 (kiểm lỗi mô hình, lệnh <c>check_model</c>): phần đọc Revit mới, chỉ đọc. Bản thật ở
    /// <c>Tools/RevitBackend.Nc5.cs</c>, bản giả ở <c>tests/…/Tools/FakeRevit.Nc5.cs</c>. Tên có tiền tố <c>Nc5</c> để không trùng
    /// phương thức các đợt chạy song song. Phòng đọc bằng hàm riêng <see cref="Nc5ListRooms"/> (không dùng chung
    /// <c>Nc1ListRooms</c> của đợt N1, theo kế hoạch: hai đợt không chạm cùng file; bước khép có thể gom lại).
    /// <para>
    /// Backend chỉ trả dữ kiện (đầu tường có nối không, chủ của cửa, diện tích phòng, cảnh báo của Revit); cách kiểm và ngưỡng
    /// (<see cref="ToolLimits.WallGapMaxMm"/>, <see cref="ToolLimits.DuplicateToleranceMm"/>) nằm ở lớp lệnh
    /// (<c>Groups/CheckTools.cs</c>) để test chạy được trên Revit giả. <c>levelId</c> null là mọi tầng; có tầng thì backend lọc
    /// ngay khi đọc (mô hình lớn: đọc ít hơn trên luồng chính). Số đo là đơn vị nội bộ.
    /// </para>
    /// </summary>
    public partial interface IRevitBackend
    {
        /// <summary>Tường (đặt theo tầng chân), kèm đường định vị, bề dày và đầu nào đã nối với phần tử khác.</summary>
        IReadOnlyList<Nc5Wall> Nc5ListWalls(long? levelId);

        /// <summary>Phần tử đặt trong mô hình dùng cho kiểm trùng: tường và family đặt theo điểm hoặc theo đường (cột, cửa, dầm, đồ đạc…).</summary>
        IReadOnlyList<Nc5Placed> Nc5ListPlaced(long? levelId);

        /// <summary>Cửa đi và cửa sổ, kèm phần tử chủ (host).</summary>
        IReadOnlyList<Nc5DoorWindow> Nc5ListDoorsAndWindows(long? levelId);

        /// <summary>Phòng (kể cả phòng chưa đặt: không có vị trí; phòng chưa đặt không có tầng thì chỉ có khi không lọc tầng).</summary>
        IReadOnlyList<Nc5Room> Nc5ListRooms(long? levelId);

        /// <summary>
        /// Cảnh báo của chính Revit (<c>Document.GetWarnings</c>) thuộc hai loại kiểm: phần tử trùng
        /// (<c>BuiltInFailures.OverlapFailures.DuplicateInstances</c>), phòng không kín (<c>RoomFailures.RoomNotEnclosed</c>) và phòng
        /// dư thừa (<c>RoomFailures.RoomsInSameRegion</c>). Id gồm cả phần tử lỗi và phần tử kèm theo của cảnh báo.
        /// </summary>
        IReadOnlyList<Nc5Warning> Nc5GetWarnings();
    }

    /// <summary>Một tường (đơn vị nội bộ).</summary>
    public sealed class Nc5Wall
    {
        public Nc5Wall(long id, long? levelId, IReadOnlyList<XY> path, double width)
        {
            Id = id;
            LevelId = levelId;
            Path = path;
            Width = width;
        }

        public long Id { get; }

        public long? LevelId { get; }

        /// <summary>Đường định vị: hai đầu (tường thẳng) hoặc các điểm chia nhỏ (tường cong), ít nhất hai điểm, theo chiều tường.</summary>
        public IReadOnlyList<XY> Path { get; }

        /// <summary>Bề dày tường.</summary>
        public double Width { get; }

        /// <summary>Đầu đầu (điểm đầu của <see cref="Path"/>) đã nối với phần tử khác (Revit: <c>LocationCurve.ElementsAtJoin(0)</c> có phần tử khác).</summary>
        public bool JoinedAtStart { get; set; }

        /// <summary>Đầu cuối đã nối (<c>ElementsAtJoin(1)</c>).</summary>
        public bool JoinedAtEnd { get; set; }
    }

    /// <summary>Một phần tử đặt trong mô hình, cho kiểm trùng (đơn vị nội bộ).</summary>
    public sealed class Nc5Placed
    {
        public Nc5Placed(long id, string category, string name, string typeKey, long? levelId, XY start)
        {
            Id = id;
            Category = category;
            Name = name;
            TypeKey = typeKey;
            LevelId = levelId;
            Start = start;
        }

        public long Id { get; }

        /// <summary>Tên nhóm Revit hiển thị (vd "Structural Columns").</summary>
        public string Category { get; }

        /// <summary>"Family: Type".</summary>
        public string Name { get; }

        /// <summary>Khoá của loại (id loại); hai phần tử cùng khoá là cùng loại.</summary>
        public string TypeKey { get; }

        public long? LevelId { get; }

        /// <summary>Điểm đặt (family đặt theo điểm) hoặc đầu đường định vị (tường, dầm).</summary>
        public XY Start { get; }

        /// <summary>Cuối đường định vị (tường, dầm), hoặc null nếu đặt theo điểm.</summary>
        public XY? End { get; set; }

        /// <summary>Điểm giữa đường định vị (phân biệt hai đường cong cùng hai đầu), hoặc null.</summary>
        public XY? Mid { get; set; }

        /// <summary>
        /// Cao độ đáy của phần tử (đáy khung bao, đơn vị nội bộ), hoặc null nếu Revit không cho khung bao. Hai phần tử cùng toạ độ mặt
        /// bằng mà khác cao độ (cửa sổ chồng nhau trên một tường cao nhiều tầng, tường nằm trên tường) không phải phần tử trùng.
        /// </summary>
        public double? Z { get; set; }

        /// <summary>
        /// Phương án thiết kế (Design Option) chứa phần tử, hoặc null nếu thuộc mô hình chính. Hai phần tử ở hai phương án khác nhau
        /// không cùng hiện một lúc nên không phải phần tử trùng; phần tử ở phương án và phần tử ở mô hình chính vẫn có thể trùng.
        /// </summary>
        public long? DesignOptionId { get; set; }

        /// <summary>
        /// Bộ phận của phần tử khác (thanh lan can, đố / tấm của tường kính, family lồng bên trong family): Revit sinh ra, không xoá riêng được và
        /// có thể báo cùng một điểm đặt cho mọi bộ phận, nên không kiểm trùng (S7, dùng thử 24/12/2026).
        /// </summary>
        public bool IsPart { get; set; }
    }

    /// <summary>Một cửa đi / cửa sổ và phần tử chủ của nó (đơn vị nội bộ).</summary>
    public sealed class Nc5DoorWindow
    {
        public Nc5DoorWindow(long id, bool isDoor, string name, long? levelId)
        {
            Id = id;
            IsDoor = isDoor;
            Name = name;
            LevelId = levelId;
        }

        public long Id { get; }

        /// <summary>Cửa đi (true) hay cửa sổ (false).</summary>
        public bool IsDoor { get; }

        public string Name { get; }

        public long? LevelId { get; }

        public XY? Point { get; set; }

        /// <summary>Phần tử chủ (<c>FamilyInstance.Host</c>), hoặc null nếu không có.</summary>
        public long? HostId { get; set; }

        /// <summary>Tên nhóm Revit của phần tử chủ (vd "Roofs"), nếu có.</summary>
        public string? HostCategory { get; set; }

        /// <summary>Phần tử chủ là tường.</summary>
        public bool HostIsWall { get; set; }
    }

    /// <summary>Một phòng (đơn vị nội bộ). Đọc riêng cho N5, không dùng <c>Nc1RoomInfo</c>.</summary>
    public sealed class Nc5Room
    {
        public Nc5Room(long id, string name, string number, long? levelId)
        {
            Id = id;
            Name = name;
            Number = number;
            LevelId = levelId;
        }

        public long Id { get; }

        public string Name { get; }

        public string Number { get; }

        public long? LevelId { get; }

        /// <summary>Diện tích Revit tính; 0 nếu phòng không kín hoặc chưa đặt.</summary>
        public double Area { get; set; }

        /// <summary>Điểm đặt, hoặc null nếu phòng chưa đặt.</summary>
        public XY? Location { get; set; }
    }

    /// <summary>Loại cảnh báo Revit mà <c>check_model</c> đọc.</summary>
    public enum Nc5WarningKind
    {
        /// <summary>"There are identical instances in the same place."</summary>
        DuplicateInstances,

        /// <summary>"Room is not in a properly enclosed region."</summary>
        RoomNotEnclosed,

        /// <summary>
        /// "Multiple Rooms are in the same enclosed region" (<c>RoomFailures.RoomsInSameRegion</c> / <c>RoomsInSameRegionRooms</c>):
        /// các phòng sau phòng đầu thành "Redundant Room", diện tích 0 (bước test N5).
        /// </summary>
        RoomsInSameRegion,
    }

    /// <summary>Một cảnh báo của Revit: loại, các phần tử liên quan, câu Revit hiện.</summary>
    public sealed class Nc5Warning
    {
        public Nc5Warning(Nc5WarningKind kind, IReadOnlyList<long> elementIds, string text)
        {
            Kind = kind;
            ElementIds = elementIds;
            Text = text;
        }

        public Nc5WarningKind Kind { get; }

        public IReadOnlyList<long> ElementIds { get; }

        public string Text { get; }
    }
}
