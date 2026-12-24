using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp N4 (kích thước, tag): phần đọc Revit mới. Bản thật ở <c>Tools/RevitBackend.Nc4.cs</c>, bản giả ở
    /// <c>tests/…/Tools/FakeRevit.Nc4.cs</c>. View đọc qua <c>GetNc3Views</c> của N3 (hợp đồng có sẵn, không đổi). Tên
    /// phương thức có tiền tố <c>Nc4</c> để không trùng phương thức các đợt chạy song song. Số đo vào / ra là đơn vị nội bộ.
    /// </summary>
    public partial interface IRevitBackend
    {
        /// <summary>Mọi trục lưới của mô hình: id, tên, hai đầu, có thẳng không.</summary>
        IReadOnlyList<Nc4Grid> Nc4ListGrids();

        /// <summary>
        /// Tường theo id (null ở vị trí phần tử không có hoặc không phải tường), kèm đường tim tính từ hai mặt bên của tường. Tường
        /// không lấy được mặt bên dùng được (tường kính, mặt bị tách không cùng mặt phẳng…) thì có <see cref="Nc4Wall.Problem"/>.
        /// </summary>
        IReadOnlyList<Nc4Wall?> Nc4DescribeWalls(IReadOnlyList<long> ids);

        /// <summary>
        /// Các phần tử gắn tag được (cửa đi, cửa sổ, phòng đã đặt, tường, cột, cột kết cấu, dầm) đang thấy trong view, kèm điểm
        /// đặt tag (tâm phần tử) và cờ đã có tag trong view đó chưa.
        /// </summary>
        IReadOnlyList<Nc4Taggable> Nc4TaggablesInView(long viewId, IReadOnlyList<TagTarget> targets);

        /// <summary>Các loại tag có trong dự án, mỗi loại kèm nhóm phần tử nó gắn được và có phải loại mặc định của nhóm không.</summary>
        IReadOnlyList<Nc4TagType> Nc4TagTypes(IReadOnlyList<TagTarget> targets);
    }

    /// <summary>Đợt nâng cấp N4: thao tác ghi mới (chỉ dùng bên trong <see cref="IRevitBackend.RunWrite{T}"/>).</summary>
    public partial interface IRevitWriter
    {
        /// <summary>
        /// Một đường kích thước thẳng trong view mặt bằng. Không lấy được tham chiếu hình học đúng vị trí đã tính (mặt tường bị tách,
        /// tường không có đường tim dùng được…) thì ném <see cref="ToolException"/>: cả lệnh rollback, không vẽ kích thước sai. Trả
        /// các số đo Revit đọc lại để lớp lệnh so với hình học.
        /// </summary>
        Nc4CreatedDimension Nc4CreateDimension(Nc4DimensionRequest request);

        /// <summary>Một tag (tag phòng cho phòng, tag thường cho phần tử khác) đặt ở <see cref="Nc4TagRequest.Point"/>.</summary>
        Nc4CreatedTag Nc4CreateTag(Nc4TagRequest request);
    }

    /// <summary>Trục lưới (đơn vị nội bộ).</summary>
    public sealed class Nc4Grid
    {
        public Nc4Grid(long id, string name, XY start, XY end, bool isStraight)
        {
            Id = id;
            Name = name;
            Start = start;
            End = end;
            IsStraight = isStraight;
        }

        public long Id { get; }

        public string Name { get; }

        public XY Start { get; }

        public XY End { get; }

        public bool IsStraight { get; }
    }

    /// <summary>Tường cho kích thước (đơn vị nội bộ).</summary>
    public sealed class Nc4Wall
    {
        public Nc4Wall(long id, string name)
        {
            Id = id;
            Name = name;
        }

        public long Id { get; }

        public string Name { get; }

        /// <summary>Đường tim của tường (giữa hai mặt bên), hai đầu theo đường định vị.</summary>
        public XY Start { get; set; }

        public XY End { get; set; }

        /// <summary>Bề dày thật: khoảng cách giữa hai mặt bên.</summary>
        public double Width { get; set; }

        public bool IsStraight { get; set; }

        /// <summary>Lý do không ghi kích thước được cho tường này (tiếng Anh, gửi Claude), hoặc null.</summary>
        public string? Problem { get; set; }
    }

    /// <summary>Loại tham chiếu của một đầu kích thước.</summary>
    public enum Nc4ReferenceKind
    {
        /// <summary>Trục lưới.</summary>
        Grid,

        /// <summary>Đường tim tường.</summary>
        WallCenter,

        /// <summary>Một mặt bên của tường (mặt nằm ở <see cref="Nc4DimensionReference.Position"/>).</summary>
        WallFace,

        /// <summary>Vẽ shop A5: mép lỗ của cửa đi / cửa sổ (mặt trái / phải của family).</summary>
        OpeningSide,

        /// <summary>Vẽ shop A5: tâm cột.</summary>
        ColumnCenter,

        /// <summary>Vẽ shop A5: cao độ tầng (mặt cắt, mặt đứng).</summary>
        Level,

        /// <summary>Vẽ shop A5: mặt ngang (trên hay dưới) của sàn, dầm, trần, mái ở cao độ <see cref="Nc4DimensionReference.Position"/>.</summary>
        HorizontalFace,
    }

    /// <summary>Một tham chiếu của đường kích thước, kèm vị trí đã tính theo phương đo.</summary>
    public sealed class Nc4DimensionReference
    {
        public Nc4DimensionReference(long elementId, Nc4ReferenceKind kind, double position)
        {
            ElementId = elementId;
            Kind = kind;
            Position = position;
        }

        public long ElementId { get; }

        public Nc4ReferenceKind Kind { get; }

        /// <summary>Vị trí đường / mặt tham chiếu theo phương đo: tích vô hướng của một điểm trên nó với <see cref="Nc4DimensionRequest.Normal"/>.</summary>
        public double Position { get; }
    }

    /// <summary>Một đường kích thước cần tạo (đơn vị nội bộ, đã kiểm ở lớp lệnh).</summary>
    public sealed class Nc4DimensionRequest
    {
        public long ViewId { get; set; }

        /// <summary>Kiểu kích thước, hoặc null để Revit dùng kiểu mặc định.</summary>
        public long? TypeId { get; set; }

        /// <summary>Hai đầu đường kích thước trên mặt bằng.</summary>
        public XY LineStart { get; set; }

        public XY LineEnd { get; set; }

        /// <summary>Phương đo (véc-tơ đơn vị, dọc đường kích thước, vuông góc với trục / tường).</summary>
        public XY Normal { get; set; }

        /// <summary>Tham chiếu theo thứ tự vị trí tăng dần.</summary>
        public IReadOnlyList<Nc4DimensionReference> References { get; set; } = new Nc4DimensionReference[0];

        /// <summary>Sai lệch cho phép khi kiểm vị trí mặt / đường tim Revit trả về.</summary>
        public double Tolerance { get; set; }
    }

    /// <summary>Đường kích thước đã tạo: số đo Revit đọc lại (đơn vị nội bộ) và chữ Revit hiện, theo thứ tự đoạn.</summary>
    public sealed class Nc4CreatedDimension
    {
        public long Id { get; set; }

        public IReadOnlyList<double> Values { get; set; } = new double[0];

        public IReadOnlyList<string> Texts { get; set; } = new string[0];
    }

    /// <summary>Một phần tử gắn tag được, đang thấy trong view.</summary>
    public sealed class Nc4Taggable
    {
        public Nc4Taggable(long id, TagTarget target, string name, XY point)
        {
            Id = id;
            Target = target;
            Name = name;
            Point = point;
        }

        public long Id { get; }

        public TagTarget Target { get; }

        public string Name { get; }

        /// <summary>Tâm phần tử trên mặt bằng (chỗ đặt tag).</summary>
        public XY Point { get; }

        /// <summary>Đã có tag trong view này.</summary>
        public bool IsTagged { get; set; }

        /// <summary>Vẽ shop A6: tâm phần tử trong không gian, chỉ điền ở view đứng (mặt cắt, mặt đứng).</summary>
        public Vec3? Center { get; set; }
    }

    /// <summary>Một loại tag có trong dự án.</summary>
    public sealed class Nc4TagType
    {
        public Nc4TagType(long id, string fullName, TagTarget target)
        {
            Id = id;
            FullName = fullName;
            Target = target;
        }

        public long Id { get; }

        /// <summary>"Family: Type".</summary>
        public string FullName { get; }

        public TagTarget Target { get; }

        /// <summary>Loại mặc định của nhóm tag này trong dự án.</summary>
        public bool IsDefault { get; set; }
    }

    /// <summary>Một tag cần tạo (đơn vị nội bộ).</summary>
    public sealed class Nc4TagRequest
    {
        public long ViewId { get; set; }

        public long ElementId { get; set; }

        public TagTarget Target { get; set; } = null!;

        public long TypeId { get; set; }

        public bool Leader { get; set; }

        public XY Point { get; set; }

        /// <summary>Vẽ shop A6: chỗ đặt tag trong view đứng (thay <see cref="Point"/>).</summary>
        public Vec3? Head { get; set; }
    }

    /// <summary>Tag đã tạo: chữ Revit hiện trên tag (nếu đọc được) và vị trí thật.</summary>
    public sealed class Nc4CreatedTag
    {
        public long Id { get; set; }

        public string? Text { get; set; }

        public XY Point { get; set; }
    }
}
