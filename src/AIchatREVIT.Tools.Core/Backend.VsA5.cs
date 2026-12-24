using System;
using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Vẽ shop, việc A5 (bản vẽ 2D): phần đọc Revit mới. Bản thật ở <c>Tools/RevitBackend.VsA5.cs</c>, bản giả ở
    /// <c>tests/…/Tools/FakeRevit.VsA5.cs</c>. Tên có tiền tố <c>VsA5</c>. Số đo vào / ra là đơn vị nội bộ.
    /// </summary>
    public partial interface IRevitBackend
    {
        /// <summary>Hệ trục của view (gốc, phương phải, phương nhìn), tỷ lệ, mẫu view và phần mẫu đang khoá.</summary>
        VsA5Frame VsA5ViewFrame(long viewId);

        /// <summary>Mọi mẫu view của dự án.</summary>
        IReadOnlyList<VsA5Template> VsA5Templates();

        /// <summary>Kiểu / loại có sẵn theo nhóm (kiểu chữ, vùng tô, kiểu nét, chi tiết, cao độ, loại view).</summary>
        IReadOnlyList<VsA5Named> VsA5Styles(VsA5StyleKind kind);

        /// <summary>Tường thẳng, cửa và cột đang thấy trong view mặt bằng.</summary>
        VsA5PlanModel VsA5PlanElements(long viewId);

        /// <summary>Hộp bao trong mô hình của từng phần tử (null: không có hoặc không có hình).</summary>
        IReadOnlyList<VsA5Extent?> VsA5Extents(IReadOnlyList<long> ids);
    }

    /// <summary>Vẽ shop A5: thao tác ghi (chỉ dùng bên trong <see cref="IRevitBackend.RunWrite{T}"/>).</summary>
    public partial interface IRevitWriter
    {
        void VsA5SetView(VsA5ViewChange change);

        /// <summary>Mẫu view mới lấy từ view; trả id của mẫu.</summary>
        long VsA5CreateTemplate(long viewId, string name);

        VsA5VisibilityResult VsA5SetVisibility(VsA5Visibility change);

        long VsA5CreateTextNote(VsA5TextNote note);

        VsA5CreatedSpot VsA5CreateSpot(VsA5Spot spot);

        long VsA5CreateDetailLine(long viewId, Vec3 start, Vec3 end, long? styleId);

        long VsA5CreateRegion(long viewId, long typeId, IReadOnlyList<Vec3> boundary);

        long VsA5PlaceDetail(long viewId, long typeId, Vec3 point, double rotation);

        /// <summary>
        /// Đường kích thước trong mặt bằng, mặt cắt hay mặt đứng. Không lấy được tham chiếu đúng chỗ đã tính thì ném
        /// <see cref="ToolException"/> (cả lệnh rollback).
        /// </summary>
        VsA5CreatedDimension VsA5CreateDimension(VsA5DimensionRequest request);

        Nc3CreatedView VsA5CreateCeilingPlan(long viewTypeId, long levelId, string? name);

        /// <summary>Mặt đứng: dấu mặt đứng ở <paramref name="at"/> đặt trên mặt bằng <paramref name="planViewId"/>, nhìn theo <paramref name="facing"/>.</summary>
        Nc3CreatedView VsA5CreateElevation(long viewTypeId, long planViewId, XY at, XY facing, int scale, string? name);

        /// <summary>Chi tiết phóng to (callout) trên view cha giữa hai góc đối (toạ độ dự án).</summary>
        Nc3CreatedView VsA5CreateCallout(long parentViewId, long viewTypeId, Vec3 first, Vec3 second, string? name);
    }

    /// <summary>Phần view mà mẫu view đang khoá.</summary>
    [Flags]
    public enum VsA5Locked
    {
        None = 0,
        Scale = 1,
        DetailLevel = 2,
        Style = 4,
        Crop = 8,
        Visibility = 16,
    }

    public enum VsA5Detail
    {
        Coarse,
        Medium,
        Fine,
    }

    public sealed class VsA5Frame
    {
        public long ViewId { get; set; }

        /// <summary>Một điểm của mặt phẳng view (mặt cắt, mặt đứng) hoặc gốc dự án (mặt bằng).</summary>
        public Vec3 Origin { get; set; }

        /// <summary>Phương phải của view (véc-tơ đơn vị nằm ngang).</summary>
        public Vec3 Right { get; set; } = new Vec3(1, 0, 0);

        /// <summary>Phương nhìn, từ mắt vào trang (véc-tơ đơn vị).</summary>
        public Vec3 Direction { get; set; } = new Vec3(0, 0, -1);

        /// <summary>Cao độ hình học của tầng của mặt bằng (0 với view khác).</summary>
        public double PlanZ { get; set; }

        public int Scale { get; set; } = 100;

        public long? TemplateId { get; set; }

        public string? TemplateName { get; set; }

        public VsA5Locked Locked { get; set; }
    }

    public sealed class VsA5Template
    {
        public VsA5Template(long id, string name, Nc3ViewKind kind)
        {
            Id = id;
            Name = name;
            Kind = kind;
        }

        public long Id { get; }

        public string Name { get; }

        public Nc3ViewKind Kind { get; }
    }

    public enum VsA5StyleKind
    {
        TextNote,
        FilledRegion,
        LineStyle,
        DetailComponent,
        SpotElevation,
        ElevationView,
        DetailView,
        CeilingPlanView,
    }

    public sealed class VsA5Named
    {
        public VsA5Named(long id, string name)
        {
            Id = id;
            Name = name;
        }

        public long Id { get; }

        public string Name { get; }

        public bool IsDefault { get; set; }
    }

    public sealed class VsA5PlanModel
    {
        public IReadOnlyList<DimWall> Walls { get; set; } = new DimWall[0];

        public IReadOnlyList<DimOpening> Openings { get; set; } = new DimOpening[0];

        public IReadOnlyList<DimColumn> Columns { get; set; } = new DimColumn[0];

        /// <summary>Số tường bỏ qua (cong, tường kính, không lấy được mặt).</summary>
        public int SkippedWalls { get; set; }

        /// <summary>Id các trục đang thấy trong view; null = mọi trục.</summary>
        public IReadOnlyList<long>? VisibleGridIds { get; set; }
    }

    public sealed class VsA5Extent
    {
        public VsA5Extent(Vec3 min, Vec3 max)
        {
            Min = min;
            Max = max;
        }

        public Vec3 Min { get; }

        public Vec3 Max { get; }
    }

    public sealed class VsA5ViewChange
    {
        public long ViewId { get; set; }

        public string? Name { get; set; }

        public int? Scale { get; set; }

        public VsA5Detail? Detail { get; set; }

        public Lv1L3Style? Style { get; set; }

        /// <summary>Mẫu view cần áp; <see cref="ClearTemplate"/> thì bỏ mẫu.</summary>
        public long? TemplateId { get; set; }

        public bool ClearTemplate { get; set; }

        /// <summary>Hai góc vùng cắt theo toạ độ dự án (mặt bằng: XY; mặt cắt / đứng: điểm trên mặt phẳng view).</summary>
        public Vec3? CropFirst { get; set; }

        public Vec3? CropSecond { get; set; }

        public bool? CropOn { get; set; }

        public bool? CropVisible { get; set; }
    }

    public sealed class VsA5Override
    {
        /// <summary>Category (chuỗi <c>OST_…</c>) bị đổi nét.</summary>
        public IReadOnlyList<string> Categories { get; set; } = new string[0];

        public IReadOnlyList<long> Ids { get; set; } = new long[0];

        /// <summary>0xRRGGBB, hoặc null.</summary>
        public int? Color { get; set; }

        public int? LineWeight { get; set; }

        public bool? Halftone { get; set; }

        /// <summary>Xoá mọi ghi đè nét / màu (không đổi ẩn hiện).</summary>
        public bool Reset { get; set; }
    }

    public sealed class VsA5Visibility
    {
        public long ViewId { get; set; }

        public IReadOnlyList<string> HideCategories { get; set; } = new string[0];

        public IReadOnlyList<string> ShowCategories { get; set; } = new string[0];

        public IReadOnlyList<long> HideIds { get; set; } = new long[0];

        public IReadOnlyList<long> ShowIds { get; set; } = new long[0];

        public VsA5Override? Override { get; set; }
    }

    public sealed class VsA5VisibilityResult
    {
        /// <summary>Category Revit không cho ẩn trong view này.</summary>
        public IReadOnlyList<string> Refused { get; set; } = new string[0];

        /// <summary>Phần tử Revit không cho ẩn trong view này.</summary>
        public IReadOnlyList<long> RefusedIds { get; set; } = new long[0];
    }

    public sealed class VsA5TextNote
    {
        public long ViewId { get; set; }

        public Vec3 At { get; set; }

        public string Text { get; set; } = string.Empty;

        public long TypeId { get; set; }

        /// <summary>Đầu mũi tên đường dẫn, hoặc null.</summary>
        public Vec3? LeaderEnd { get; set; }
    }

    public sealed class VsA5Spot
    {
        public long ViewId { get; set; }

        public long ElementId { get; set; }

        public bool Bottom { get; set; }

        /// <summary>Chỗ đặt ký hiệu (toạ độ dự án); Z bỏ qua.</summary>
        public Vec3 At { get; set; }

        public long? TypeId { get; set; }

        public bool Leader { get; set; }

        /// <summary>Đầu đường dẫn khi <see cref="Leader"/>, khoảng cách tính bằng đơn vị nội bộ.</summary>
        public double LeaderLength { get; set; }
    }

    public sealed class VsA5CreatedSpot
    {
        public long Id { get; set; }

        /// <summary>Cao độ của điểm được ghi (hệ <c>Level.ProjectElevation</c>).</summary>
        public double Elevation { get; set; }
    }

    public sealed class VsA5DimensionRequest
    {
        public long ViewId { get; set; }

        public long? TypeId { get; set; }

        public Vec3 LineStart { get; set; }

        public Vec3 LineEnd { get; set; }

        /// <summary>Phương đo.</summary>
        public Vec3 Axis { get; set; }

        /// <summary>Tham chiếu theo vị trí (tích vô hướng với <see cref="Axis"/>) tăng dần.</summary>
        public IReadOnlyList<Nc4DimensionReference> References { get; set; } = new Nc4DimensionReference[0];

        public double Tolerance { get; set; }

        /// <summary>Đoạn ngắn hơn chừng này thì dời chữ so le <see cref="TextShift"/>; 0 = không dời.</summary>
        public double ShortSegment { get; set; }

        public double TextShift { get; set; }
    }

    public sealed class VsA5CreatedDimension
    {
        public long Id { get; set; }

        public IReadOnlyList<double> Values { get; set; } = new double[0];

        public IReadOnlyList<string> Texts { get; set; } = new string[0];

        /// <summary>Số đoạn ngắn đã dời chữ.</summary>
        public int Shifted { get; set; }
    }
}
