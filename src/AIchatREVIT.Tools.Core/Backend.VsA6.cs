using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Vẽ shop A6 (đánh số, bảng vật tư, đặt lên tờ, đối chiếu mã): phần đọc Revit mới. Bản thật ở <c>Tools/RevitBackend.VsA6.cs</c>,
    /// bản giả ở <c>tests/…/Tools/FakeRevit.VsA6.cs</c>. Số đo là đơn vị nội bộ.
    /// </summary>
    public partial interface IRevitBackend
    {
        /// <summary>Số đo để so "giống nhau", cùng thứ tự với <paramref name="ids"/>.</summary>
        IReadOnlyList<VsA6Measure> VsA6Measures(IReadOnlyList<long> ids);

        /// <summary>Dấu hình để so hai cấu kiện có giống nhau thật, cùng thứ tự với <paramref name="ids"/>.</summary>
        IReadOnlyList<PieceShape> VsA6Shapes(IReadOnlyList<long> ids);

        /// <summary>Bảng thống kê có liệt kê cả phần tử của file liên kết không.</summary>
        bool VsA6ScheduleIncludesLinks(long scheduleId);

        /// <summary>Phần tử mà một bảng thống kê đang liệt kê (đã qua bộ lọc của bảng); null nếu id không phải bảng thống kê.</summary>
        IReadOnlyList<long>? VsA6ScheduleElements(long scheduleId);

        /// <summary>Mọi tag trong view (tag thường và tag phòng).</summary>
        IReadOnlyList<VsA6Tag> VsA6TagsInView(long viewId);
    }

    public partial interface IRevitWriter
    {
        VsA6CreatedSchedule VsA6CreateSchedule(VsA6ScheduleRequest request);

        /// <summary>Đặt view và bảng lên tờ (tạo tờ nếu cần) rồi ghi ô khung tên. Hộp nào không còn chỗ thì ném lỗi, cả lệnh rollback.</summary>
        VsA6Placed VsA6PlaceOnSheet(VsA6PlaceRequest request);
    }

    public sealed class VsA6Measure
    {
        public double? Length { get; set; }

        public double? Height { get; set; }

        public double? Area { get; set; }

        public double? Perimeter { get; set; }

        public double? Volume { get; set; }
    }

    public sealed class VsA6Tag
    {
        public long Id { get; set; }

        public long ElementId { get; set; }

        public string? Text { get; set; }
    }

    public sealed class VsA6Column
    {
        public string Name { get; set; } = string.Empty;

        public string? Heading { get; set; }

        public bool Total { get; set; }

        /// <summary>"mm", "m", "m2", "m3" hoặc null (đơn vị của dự án).</summary>
        public string? Unit { get; set; }

        public int? Decimals { get; set; }
    }

    public sealed class VsA6Filter
    {
        public string Field { get; set; } = string.Empty;

        /// <summary>equals, not_equals, contains, begins_with, greater, less.</summary>
        public string Op { get; set; } = "equals";

        public string? Text { get; set; }

        /// <summary>Số đo chiều dài, đơn vị nội bộ.</summary>
        public double? Length { get; set; }

        public long? LevelId { get; set; }
    }

    public sealed class VsA6ScheduleRequest
    {
        public ElementCategoryDef Category { get; set; } = ElementCatalog.Default["wall"];

        public string? Name { get; set; }

        /// <summary>Bảng bóc vật liệu (Material Takeoff) thay vì bảng thống kê thường.</summary>
        public bool Material { get; set; }

        public IReadOnlyList<VsA6Column> Columns { get; set; } = new VsA6Column[0];

        public IReadOnlyList<string> GroupBy { get; set; } = new string[0];

        public bool Subtotals { get; set; }

        public bool Itemize { get; set; } = true;

        public bool GrandTotal { get; set; }

        public IReadOnlyList<VsA6Filter> Filters { get; set; } = new VsA6Filter[0];
    }

    public sealed class VsA6CreatedSchedule
    {
        public long Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public IReadOnlyList<string> Fields { get; set; } = new string[0];

        public int ElementCount { get; set; }
    }

    public sealed class VsA6PlaceItem
    {
        public long ViewId { get; set; }

        public bool IsSchedule { get; set; }

        /// <summary>Tâm trên giấy, tính từ góc dưới trái khung tên; null = tự xếp.</summary>
        public XY? Center { get; set; }
    }

    public sealed class VsA6PlaceRequest
    {
        public long? SheetId { get; set; }

        public string Number { get; set; } = string.Empty;

        public string? Name { get; set; }

        public long? TitleBlockTypeId { get; set; }

        public IReadOnlyList<VsA6PlaceItem> Items { get; set; } = new VsA6PlaceItem[0];

        public double Margin { get; set; }

        /// <summary>Dải chừa thêm bên phải (cột thông tin của khung tên).</summary>
        public double ReserveRight { get; set; }

        public double Gap { get; set; }

        public double DefaultWidth { get; set; }

        public double DefaultHeight { get; set; }

        public IReadOnlyList<KeyValuePair<string, string>> Info { get; set; } = new KeyValuePair<string, string>[0];
    }

    public sealed class VsA6PlacedItem
    {
        /// <summary>Id của viewport hay của bảng đặt trên tờ.</summary>
        public long Id { get; set; }

        public long ViewId { get; set; }

        public XY Center { get; set; }

        public XY Size { get; set; }

        /// <summary>Đặt theo vị trí cho trước mà lấn ra ngoài vùng vẽ hoặc đè lên hộp khác.</summary>
        public bool Overlaps { get; set; }
    }

    public sealed class VsA6Placed
    {
        public long SheetId { get; set; }

        public string Number { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public bool Created { get; set; }

        public IReadOnlyList<VsA6PlacedItem> Items { get; set; } = new VsA6PlacedItem[0];

        /// <summary>Tên ô đã ghi và nơi ghi: "sheet", "title_block" hoặc "project_info".</summary>
        public IReadOnlyList<KeyValuePair<string, string>> Info { get; set; } = new KeyValuePair<string, string>[0];
    }
}
