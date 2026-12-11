using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M1 (sửa hàng loạt, tự đánh số): phần đọc / ghi Revit mới. Bản thật ở
    /// <c>Tools/RevitBackend.M1.cs</c> / <c>Tools/RevitWriter.M1.cs</c>, bản giả ở <c>tests/…/Tools/FakeRevit.M1.cs</c>. Tên có tiền
    /// tố <c>M1</c> để không trùng các bước chạy song song. Số đo vào / ra là đơn vị nội bộ.
    /// </summary>
    public partial interface IRevitBackend
    {
        /// <summary>
        /// Mọi phần tử đặt trong mô hình (không phải loại) thuộc một nhóm, kèm giá trị các thông số có tên trong
        /// <paramref name="parameterNames"/> (thông số của phần tử trước, không có thì thông số của loại). Lớp lệnh lọc tiếp.
        /// </summary>
        IReadOnlyList<M1Element> M1ListElements(M1Category category, IReadOnlyList<string> parameterNames);

        /// <summary>Như <see cref="M1ListElements"/> nhưng theo id (nhóm bất kỳ); phần tử không có trong mô hình thì null ở vị trí đó.</summary>
        IReadOnlyList<M1Element?> M1DescribeElements(IReadOnlyList<long> ids, IReadOnlyList<string> parameterNames);

        /// <summary>Tên các thông số của phần tử (của phần tử và của loại), để gợi ý khi Claude đưa tên sai.</summary>
        M1ParameterNames M1ParameterNamesOf(long elementId);

        /// <summary>
        /// Các loại gán được cho CẢ tập phần tử (Revit: <c>Element.GetValidTypes(Document, ICollection&lt;ElementId&gt;)</c>); rỗng nếu
        /// các phần tử không chung được loại nào (khác nhóm, hoặc phần tử không có loại như phòng).
        /// </summary>
        IReadOnlyList<M1TypeOption> M1ValidTypes(IReadOnlyList<long> ids);
    }

    /// <summary>Đợt nâng cấp 2, bước M1: thao tác ghi mới (chỉ dùng bên trong <see cref="IRevitBackend.RunWrite{T}"/>).</summary>
    public partial interface IRevitWriter
    {
        /// <summary>
        /// Đổi loại của mọi phần tử trong một lần gọi (Revit: <c>Element.ChangeTypeId(Document, ICollection&lt;ElementId&gt;, ElementId)</c>).
        /// Trả các cặp (id cũ, id mới) khi Revit thay phần tử bằng phần tử mới (tấm tường kính ↔ tường thường); thường rỗng.
        /// Loại không hợp lệ, phần tử trong nhóm (group) hay trong family đã nạp: ném lỗi, cả lệnh rollback.
        /// </summary>
        IReadOnlyList<M1Replacement> M1ChangeTypes(IReadOnlyList<long> ids, long typeId);

        /// <summary>
        /// Đặt số mới: phòng thì số phòng (<c>Number</c>), cửa đi / cửa sổ thì thông số Mark. Trả giá trị sau khi đặt. Không đặt
        /// được thì ném lỗi, cả lệnh rollback.
        /// </summary>
        string M1SetNumber(long elementId, string number);
    }

    /// <summary>Nhóm phần tử mà bộ lọc của M1 nhận (không có tầng, trục: đổi chúng làm dời phần tử khác).</summary>
    public enum M1Category
    {
        Wall,

        /// <summary>Tường kính (<c>WallType.Kind == Curtain</c>); <see cref="Wall"/> không gồm tường kính.</summary>
        CurtainWall,
        Floor,
        Ceiling,
        Roof,

        /// <summary>Cột kiến trúc và cột kết cấu.</summary>
        Column,

        /// <summary>Dầm (Structural Framing).</summary>
        Beam,
        Door,
        Window,
        Room,
        Stairs,
        Railing,

        /// <summary>Family nạp được khác (đồ đạc, thiết bị…), trừ cửa đi, cửa sổ, cột, dầm.</summary>
        Family,
    }

    /// <summary>Thông số tìm thấy ở phần tử hay ở loại của nó.</summary>
    public enum M1ParameterSource
    {
        Instance,
        Type,
    }

    /// <summary>Một thông số của một phần tử, đọc cho bộ lọc / lệnh sửa (đơn vị nội bộ).</summary>
    public sealed class M1Parameter
    {
        public M1Parameter(string name, M1ParameterSource source, ParameterKind kind, bool isReadOnly, int sameNameCount)
        {
            Name = name;
            Source = source;
            Kind = kind;
            IsReadOnly = isReadOnly;
            SameNameCount = sameNameCount;
        }

        /// <summary>Tên thật trong Revit (bảng Properties).</summary>
        public string Name { get; }

        public M1ParameterSource Source { get; }

        public ParameterKind Kind { get; }

        public bool IsReadOnly { get; }

        /// <summary>
        /// Số thông số cùng tên trên phần tử (hoặc trên loại). Lớn hơn 1: một thông số dùng chung / thông số dự án trùng tên với
        /// thông số có sẵn; lệnh không đoán được thông số nào, báo lỗi.
        /// </summary>
        public int SameNameCount { get; }

        /// <summary>Thông số có giá trị (Revit: <c>Parameter.HasValue</c>; id rỗng coi như không có).</summary>
        public bool HasValue { get; set; }

        /// <summary>Giá trị số thực, đơn vị nội bộ (thông số kiểu số thực).</summary>
        public double? Number { get; set; }

        /// <summary>Giá trị số nguyên (Yes/No: 0 / 1; id phần tử: số id).</summary>
        public long? Integer { get; set; }

        /// <summary>Giá trị chữ (thông số kiểu chữ).</summary>
        public string? Text { get; set; }

        /// <summary>Giá trị như Revit hiển thị.</summary>
        public string? Display { get; set; }

        /// <summary>Dạng <see cref="ParameterInfo"/> để đổi giá trị bằng <see cref="ParameterConversion"/>.</summary>
        public ParameterInfo ToInfo() => new ParameterInfo(Name, Kind, IsReadOnly, Display);
    }

    /// <summary>Một phần tử cho bộ lọc / lệnh sửa hàng loạt / đánh số (đơn vị nội bộ).</summary>
    public sealed class M1Element
    {
        public M1Element(long id, string category, string name)
        {
            Id = id;
            Category = category;
            Name = name;
        }

        public long Id { get; }

        /// <summary>Tên nhóm Revit hiển thị (vd "Doors").</summary>
        public string Category { get; }

        /// <summary>"Family: Type" (hoặc tên phần tử nếu không có loại, vd phòng).</summary>
        public string Name { get; }

        /// <summary>Nhóm theo cách của M1, hoặc null nếu phần tử không thuộc nhóm nào M1 nhận (tầng, trục, view…).</summary>
        public M1Category? Kind { get; set; }

        /// <summary>Phần tử là một loại (type).</summary>
        public bool IsType { get; set; }

        public long? TypeId { get; set; }

        /// <summary>Tên loại (không kèm tên family), hoặc null.</summary>
        public string? TypeName { get; set; }

        public long? LevelId { get; set; }

        public string? LevelName { get; set; }

        /// <summary>Điểm để xếp thứ tự trên mặt bằng (điểm đặt; tường: giữa đường định vị), hoặc null (phòng chưa đặt).</summary>
        public XY? Point { get; set; }

        /// <summary>Đợt LV1 (L1): hộp bao Z của phần tử (đơn vị nội bộ), nếu đọc được.</summary>
        public ZExtent? Z { get; set; }

        /// <summary>Phần tử nằm trong một nhóm (group) của Revit.</summary>
        public bool InGroup { get; set; }

        /// <summary>Số hiện có: số phòng (phòng) hoặc Mark (phần tử khác); null nếu trống.</summary>
        public string? Number { get; set; }

        /// <summary>Cửa đi / cửa sổ: số của phòng "To Room" (không có thì "From Room"), theo giai đoạn cuối của dự án; null nếu không thuộc phòng nào.</summary>
        public string? RoomNumber { get; set; }

        /// <summary>Thông số đã đọc, theo tên Claude đưa (không phân biệt hoa thường); không có thì không có khoá.</summary>
        public IDictionary<string, M1Parameter> Parameters { get; } = new Dictionary<string, M1Parameter>(System.StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Tên thông số của một phần tử (gợi ý khi tên sai).</summary>
    public sealed class M1ParameterNames
    {
        public M1ParameterNames(IReadOnlyList<string> instance, IReadOnlyList<string> type)
        {
            Instance = instance;
            Type = type;
        }

        /// <summary>Thông số của phần tử (instance).</summary>
        public IReadOnlyList<string> Instance { get; }

        /// <summary>Thông số của loại (type).</summary>
        public IReadOnlyList<string> Type { get; }
    }

    /// <summary>Một loại gán được (đổi loại hàng loạt).</summary>
    public sealed class M1TypeOption
    {
        public M1TypeOption(long id, string familyName, string typeName)
        {
            Id = id;
            FamilyName = familyName;
            TypeName = typeName;
        }

        public long Id { get; }

        public string FamilyName { get; }

        public string TypeName { get; }

        public string FullName => string.IsNullOrEmpty(FamilyName) ? TypeName : FamilyName + ": " + TypeName;
    }

    /// <summary>Phần tử bị Revit thay bằng phần tử mới khi đổi loại.</summary>
    public sealed class M1Replacement
    {
        public M1Replacement(long oldId, long newId)
        {
            OldId = oldId;
            NewId = newId;
        }

        public long OldId { get; }

        public long NewId { get; }
    }
}
