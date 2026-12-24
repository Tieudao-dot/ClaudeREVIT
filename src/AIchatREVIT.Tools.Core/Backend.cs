using System;
using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Mọi thứ lệnh cần từ Revit. Bản thật: <c>AIchatREVIT.Tools.RevitBackend</c> (Revit API); test: bản giả trong bộ nhớ.
    /// Mọi phương thức chỉ được gọi trên luồng chính của Revit (bên trong <see cref="MainThreadDispatcher{TContext}"/>).
    /// Số đo vào / ra ở đây là đơn vị nội bộ của Revit; lớp lệnh đổi qua <see cref="Units"/>.
    /// Lỗi có lời giải thích cho Claude thì ném <see cref="ToolException"/>.
    /// <para>
    /// Đợt nâng cấp N0: giao diện chia nhiều file (<c>partial</c>). File này giữ phần có từ trước; đợt nâng cấp N&lt;N&gt; thêm
    /// phương thức và bản ghi của mình ở <c>Backend.Nc&lt;N&gt;.cs</c>, rồi cài phần thật ở <c>Tools/RevitBackend.Nc&lt;N&gt;.cs</c>
    /// và phần giả ở <c>tests/…/Tools/FakeRevit.Nc&lt;N&gt;.cs</c> (<c>docs/nang-cap/cho-cam.md</c>).
    /// </para>
    /// </summary>
    public partial interface IRevitBackend
    {
        IUnitConverter Units { get; }

        /// <summary>Lý do không làm được (không có dự án, family editor, chỉ đọc…), hoặc null nếu được.</summary>
        string? DocumentProblem(bool forWrite);

        /// <summary>Mã (trong phiên Revit) của tài liệu mà lệnh ghi sẽ ghi vào; null khi không có tài liệu. Không đổi khi lưu hay đổi tên file.</summary>
        string? DocumentKey { get; }

        /// <summary>Tên file (Revit <c>Document.Title</c>) của tài liệu sẽ bị ghi, cho thẻ "ghi vào file này?"; null khi không có.</summary>
        string? DocumentTitle { get; }

        /// <summary>Mã của tài liệu khách đang xem, đọc TRỰC TIẾP từ Revit lúc gọi (cùng dạng với <see cref="DocumentKey"/>).</summary>
        string? ActiveDocumentKey { get; }

        ModelInfo GetModelInfo();

        IReadOnlyList<LevelInfo> GetLevels();

        IReadOnlyList<string> GetGridNames();

        IReadOnlyList<TypeInfo> GetTypes(TypeKind kind);

        /// <summary>Loại mặc định của dự án (tường, sàn), hoặc null.</summary>
        long? GetDefaultTypeId(TypeKind kind);

        IReadOnlyList<ElementInfo> GetSelection(int limit, out int total);

        /// <summary>
        /// Mô tả các phần tử theo id; phần tử không có trong mô hình thì trả null ở vị trí đó. <paramref name="withDependents"/>:
        /// điền thêm <see cref="ElementInfo.DependentIds"/> (dùng trước khi xoá, để hộp xác nhận nói đúng số phần tử mất đi).
        /// </summary>
        IReadOnlyList<ElementInfo?> DescribeElements(IReadOnlyList<long> ids, bool withDependents = false);

        /// <summary>Tham số kiểu instance của phần tử. Không có phần tử / tham số thì ném <see cref="ToolException"/> kèm gợi ý.</summary>
        ParameterInfo DescribeParameter(long elementId, string parameterName);

        /// <summary>
        /// Bước test tổng thể (lệnh <c>list_elements</c>): mọi phần tử đặt trong mô hình (không phải loại) thuộc một nhóm, kèm vị
        /// trí chính (đơn vị nội bộ). Lớp lệnh lọc theo tầng, theo phần tử đang chọn và cắt số dòng.
        /// </summary>
        IReadOnlyList<ElementSummary> ListElements(ElementCategoryDef category);

        /// <summary>
        /// Mô tả để báo lại (vị trí thực sau khi dời / sao chép) các phần tử theo id; không có thì null ở vị trí đó.
        /// </summary>
        IReadOnlyList<ElementSummary?> SummarizeElements(IReadOnlyList<long> ids);

        /// <summary>
        /// Giai đoạn 4: lý do không sửa / xoá được các phần tử đã có này (tài liệu workshared: phần tử đang do người khác giữ,
        /// hoặc đã đổi trên file trung tâm mà máy này chưa Reload Latest), hoặc null nếu được. Gọi trước khi hỏi người dùng
        /// và trước khi mở Transaction (<see cref="ToolContext.Write{T}"/>). Tài liệu không workshared thì luôn null.
        /// </summary>
        string? ElementsProblem(IReadOnlyList<long> elementIds);

        /// <summary>
        /// Phần tử chủ dạng tường, sàn, mái, trần (Revit: <c>HostObject</c>) của các phần tử gắn chủ trong danh sách (cửa đi, cửa sổ
        /// trên tường; lỗ mở), không kể phần tử chủ đã có trong danh sách, mỗi id một lần. Dời, sao chép, xoá, xoay hay lật một cửa
        /// làm Revit sửa cả lỗ cắt trên tường chủ, nên các lệnh đó đưa các id này vào <see cref="WriteIntent.ElementIds"/> để kiểm
        /// workshared trước khi hỏi; không cộng vào số phần tử trong hộp hỏi lại. Tầng của phần tử đặt theo tầng không tính (tầng
        /// thường do nhóm "Shared Levels and Grids" giữ, không bị sửa). Có từ bước test N1 (tên cũ <c>Nc1HostsOf</c>); bước khép K1
        /// đưa thành hàm chung.
        /// </summary>
        IReadOnlyList<long> HostObjectsOf(IReadOnlyList<long> ids);

        /// <summary>
        /// CHỖ DUY NHẤT mở Transaction: mở đúng một Transaction tên <see cref="ToolNames.TransactionName"/>(toolName), chạy
        /// <paramref name="work"/>, commit; lỗi giữa chừng thì rollback toàn bộ rồi ném <see cref="ToolException"/>. Cảnh báo
        /// của Revit được gom (không hiện hộp thoại) và trả về trong kết quả. <paramref name="scope"/> (đợt nâng cấp N0): cách
        /// mở bước hoàn tác, lấy từ <see cref="WriteIntent.Scope"/>; <see cref="WriteScope.StairsEdit"/> dành cho cầu thang
        /// (đợt N2), tới lúc đó bản Revit thật báo "chưa hỗ trợ". Đợt nâng cấp 2 (M0): <see cref="WriteScope.Export"/> chạy việc
        /// NGOÀI Transaction, <see cref="WriteScope.ExportTemporaryTransaction"/> mở Transaction rồi LUÔN huỷ: lệnh xuất không đổi
        /// mô hình, không có bước Ctrl+Z.
        /// </summary>
        WriteOutcome<T> RunWrite<T>(string toolName, WriteScope scope, Func<IRevitWriter, T> work);

        /// <summary>
        /// Đợt nâng cấp 2 (M0): thư mục gốc của thư mục xuất (<see cref="ExportLocations"/> đặt file ở
        /// <c>&lt;gốc&gt;\AIchatREVIT\Xuat\…</c>). Bản Revit thật: thư mục Documents của người dùng Windows; bản giả trong test:
        /// một thư mục tạm riêng, để test không bao giờ ghi vào Documents thật. Không phải lời gọi Revit API.
        /// </summary>
        string ExportBaseFolder { get; }
    }

    /// <summary>
    /// Các thao tác ghi; chỉ dùng được bên trong <see cref="IRevitBackend.RunWrite{T}"/>. Chia file như
    /// <see cref="IRevitBackend"/>: thao tác ghi của đợt nâng cấp N&lt;N&gt; khai ở <c>Backend.Nc&lt;N&gt;.cs</c>.
    /// </summary>
    public partial interface IRevitWriter
    {
        CreatedLevel CreateLevel(double elevation, string? name, bool createPlanView);

        CreatedGrid CreateGrid(XY start, XY end, string? name);

        CreatedWall CreateWall(WallRequest request);

        CreatedFloor CreateFloor(FloorRequest request);

        CreatedInstance PlaceColumn(ColumnRequest request);

        CreatedInstance PlaceOpening(OpeningRequest request);

        CreatedInstance PlaceInstance(InstanceRequest request);

        /// <summary>Đặt giá trị; trả giá trị sau khi đặt, dạng chữ Revit hiển thị.</summary>
        string SetParameter(long elementId, string parameterName, ParameterSetting value);

        /// <summary>Xoá; trả tổng số phần tử Revit đã xoá (kể cả phần tử phụ thuộc như cửa trên tường).</summary>
        int Delete(IReadOnlyList<long> ids);

        /// <summary>Bước test tổng thể (<c>move_elements</c>): dời các phần tử theo véc-tơ (đơn vị nội bộ).</summary>
        void Move(IReadOnlyList<long> ids, Vector3 offset);

        /// <summary>
        /// Bước test tổng thể (<c>copy_elements</c>): sao chép các phần tử <paramref name="copies"/> lần, bản thứ k dời k ×
        /// <paramref name="step"/> (đơn vị nội bộ). <paramref name="targetLevelId"/>: đặt bản sao lên tầng này, giữ cách đặt so
        /// với tầng như bản gốc (chỉ một bản). Trả id mới theo từng bản sao (kể cả phần tử Revit chép kèm, như cửa trên tường).
        /// </summary>
        IReadOnlyList<IReadOnlyList<long>> Copy(IReadOnlyList<long> ids, Vector3 step, int copies, long? targetLevelId);
    }

    /// <summary>Véc-tơ ba chiều (đơn vị tuỳ chỗ dùng: mm ở lớp lệnh, đơn vị nội bộ ở backend).</summary>
    public struct Vector3
    {
        public Vector3(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public double X { get; }

        public double Y { get; }

        public double Z { get; }

        public bool IsZero => X == 0 && Y == 0 && Z == 0;

        public Vector3 Times(int factor) => new Vector3(X * factor, Y * factor, Z * factor);
    }

    /// <summary>Một phần tử trong mô hình, đủ để Claude nhận ra nó (lệnh <c>list_elements</c>). Số đo là đơn vị nội bộ.</summary>
    public sealed class ElementSummary
    {
        public ElementSummary(long id, string category, string name)
        {
            Id = id;
            Category = category;
            Name = name;
        }

        public long Id { get; }

        /// <summary>Tên nhóm Revit hiển thị (vd "Structural Columns").</summary>
        public string Category { get; }

        /// <summary>"Family: Type" của phần tử, hoặc tên (trục, tầng).</summary>
        public string Name { get; }

        /// <summary>Thông số Mark (nếu có chữ).</summary>
        public string? Mark { get; set; }

        public long? LevelId { get; set; }

        public string? LevelName { get; set; }

        /// <summary>Tầng đỉnh (tường có Top Constraint, cột có Top Level), hoặc null.</summary>
        public long? TopLevelId { get; set; }

        public string? TopLevelName { get; set; }

        /// <summary>Điểm đặt (cột, cửa, family).</summary>
        public XY? Point { get; set; }

        /// <summary>Đầu và cuối đường định vị (tường, trục, cột xiên).</summary>
        public XY? Start { get; set; }

        public XY? End { get; set; }

        /// <summary>Hộp bao trên mặt bằng (sàn).</summary>
        public XY? Min { get; set; }

        public XY? Max { get; set; }

        /// <summary>Cao độ (tầng).</summary>
        public double? Elevation { get; set; }

        /// <summary>Phần tử bị ghim (Pin) trong Revit: không dời được.</summary>
        public bool IsPinned { get; set; }

        /// <summary>Đợt LV1 (L1): hộp bao Z và độ lệch chân / đỉnh so với tầng, nếu đọc được.</summary>
        public ZExtent? Z { get; set; }
    }

    /// <summary>Toạ độ mặt bằng (đơn vị tuỳ chỗ dùng: mm ở lớp lệnh, đơn vị nội bộ ở backend).</summary>
    public struct XY : IEquatable<XY>
    {
        public XY(double x, double y)
        {
            X = x;
            Y = y;
        }

        public double X { get; }

        public double Y { get; }

        public double DistanceTo(XY other)
        {
            double dx = other.X - X;
            double dy = other.Y - Y;
            return Math.Sqrt((dx * dx) + (dy * dy));
        }

        public bool Equals(XY other) => X.Equals(other.X) && Y.Equals(other.Y);

        public override bool Equals(object? obj) => obj is XY other && Equals(other);

        public override int GetHashCode() => (X.GetHashCode() * 397) ^ Y.GetHashCode();

        public override string ToString() => "(" + X.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ", "
            + Y.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ")";
    }

    /// <summary>
    /// Nhóm loại lệnh <c>list_types</c> đọc được (và <see cref="ToolContext.FindType"/> tìm được). Sáu giá trị đầu có từ giai
    /// đoạn 3. Đợt nâng cấp N0 thêm sẵn các giá trị sau <see cref="Family"/> cho các đợt N2, N3, N4 (kèm phần đọc Revit thật
    /// trong <c>RevitBackend.GetTypes</c> và phần giả trong <c>FakeRevit</c>), để các đợt đó không phải sửa enum này,
    /// <c>ReadTools.cs</c> hay <see cref="ToolContext.KindName"/>. Thêm giá trị mới thì thêm vào cuối.
    /// </summary>
    public enum TypeKind
    {
        Wall,
        Floor,
        Column,
        Door,
        Window,

        /// <summary>Mọi family nạp được (loadable family) khác cửa đi, cửa sổ, cột (kể cả dầm: <see cref="Beam"/> là danh sách riêng).</summary>
        Family,

        /// <summary>Loại dầm: family Structural Framing (đợt N2).</summary>
        Beam,

        /// <summary>Loại mái (<c>RoofType</c>, đợt N2).</summary>
        Roof,

        /// <summary>Loại cầu thang (<c>StairsType</c>, đợt N2).</summary>
        Stairs,

        /// <summary>Khung tên (family Title Blocks, đợt N3).</summary>
        TitleBlock,

        /// <summary>Loại view mặt bằng (<c>ViewFamilyType</c> có <c>ViewFamily.FloorPlan</c>, đợt N3).</summary>
        FloorPlanView,

        /// <summary>Loại view mặt cắt (<c>ViewFamilyType</c> có <c>ViewFamily.Section</c>, đợt N3).</summary>
        SectionView,

        /// <summary>Loại view 3D (<c>ViewFamilyType</c> có <c>ViewFamily.ThreeDimensional</c>, đợt N3).</summary>
        View3D,

        /// <summary>Kiểu kích thước dạng thẳng (<c>DimensionType</c> có <c>DimensionStyleType.Linear</c>, đợt N4).</summary>
        Dimension,

        /// <summary>Loại tag của cửa đi, cửa sổ, phòng, tường, cột, dầm (đợt N4).</summary>
        Tag,

        /// <summary>
        /// Đợt nâng cấp 2 (M0, cho M4): loại tường kính (<c>WallType</c> có <c>Kind == WallKind.Curtain</c>). Các loại này vẫn có
        /// trong <see cref="Wall"/> như trước; danh sách riêng để Claude chọn đúng loại tường kính.
        /// </summary>
        CurtainWall,

        /// <summary>Đợt nâng cấp 2 (M0, cho M4): loại đố của tường kính (<c>MullionType</c>).</summary>
        Mullion,

        /// <summary>Đợt LV1, luồng L1: loại trần (<c>CeilingType</c>); <c>create_type</c> nhân bản từ loại này.</summary>
        Ceiling,

        /// <summary>Đợt LV1, luồng L1: loại lan can (<c>RailingType</c>); <c>create_stairs</c> dùng để tự dựng lan can.</summary>
        Railing,

        /// <summary>
        /// Đợt LV1, luồng L1: vật liệu (<c>Material</c>), để <c>create_type</c> đặt vật liệu cho từng lớp. <see cref="TypeInfo.FamilyName"/> là
        /// "Material", <see cref="TypeInfo.TypeName"/> là tên vật liệu.
        /// </summary>
        Material,
    }

    /// <summary>
    /// Cách lệnh ghi mở bước hoàn tác (đợt nâng cấp N0, <see cref="WriteIntent.Scope"/>). <see cref="Normal"/> và
    /// <see cref="StairsEdit"/> là đúng MỘT bước Ctrl+Z tên "AIchatREVIT: &lt;tên lệnh&gt;"; hai cách của lệnh xuất (đợt nâng cấp
    /// 2, M0) KHÔNG tạo bước Ctrl+Z nào vì không đổi mô hình. Mọi cách chỉ mở sau cổng an toàn. Thêm giá trị mới thì thêm vào cuối.
    /// </summary>
    public enum WriteScope
    {
        /// <summary>Một Transaction (mọi lệnh ghi hiện có).</summary>
        Normal,

        /// <summary>
        /// Cầu thang (đợt N2): Revit chỉ cho tạo cầu thang trong <c>StairsEditScope</c>, mở khi KHÔNG có Transaction nào đang
        /// mở, và gộp các Transaction bên trong thành một bước hoàn tác. N0 chỉ giữ chỗ: bản Revit thật báo "chưa hỗ trợ".
        /// </summary>
        StairsEdit,

        /// <summary>
        /// Lệnh xuất (đợt nâng cấp 2, M0; PDF, DWG, Excel): chạy việc NGOÀI Transaction (không có Transaction nào đang mở), không
        /// đổi mô hình, không có bước Ctrl+Z. Chỉ dựng được qua <see cref="WriteIntent.ForExport"/> (0 phần tử, tên lệnh
        /// <c>export_…</c>); chỉ dùng trong <c>Groups/Export*.cs</c> (test tĩnh).
        /// </summary>
        Export,

        /// <summary>
        /// Lệnh xuất cần Transaction đang mở (IFC: <c>Document.Export(…, IFCExportOptions)</c> "requires that document is
        /// modifiable"): mở Transaction tên "AIchatREVIT: &lt;lệnh&gt;", chạy việc, rồi LUÔN huỷ (kể cả khi thành công): mô hình
        /// không đổi, không có bước Ctrl+Z. Cổng an toàn luôn hỏi khách trước. Dựng như <see cref="Export"/>.
        /// </summary>
        ExportTemporaryTransaction,

        /// <summary>
        /// Đợt LV1 (gộp bước), chỉ <c>run_steps</c>: mở MỘT <c>TransactionGroup</c> tên "AIchatREVIT: run_steps", chạy việc (mỗi bước là một
        /// lệnh có sẵn, tự mở Transaction của nó bên trong nhóm), rồi <c>Assimilate</c>: cả lượt là MỘT bước Ctrl+Z. Lỗi giữa chừng thì
        /// <c>RollBack</c> cả nhóm (mô hình về như trước lệnh). Chỉ dùng trong <c>Groups/RunStepsTools.cs</c> và <c>RunSteps/</c> (test tĩnh).
        /// </summary>
        Group,

        /// <summary>
        /// Đợt LV1 (gộp bước): như <see cref="Group"/> nhưng LUÔN <c>RollBack</c> (kể cả khi thành công): lượt chạy thử của <c>run_steps</c>
        /// để biết mỗi bước thật sự tạo bao nhiêu phần tử trước khi hỏi khách. Mô hình không đổi, không có bước Ctrl+Z.
        /// </summary>
        GroupTemporary,
    }

    /// <summary>Cách đặt của family (theo <c>FamilyPlacementType</c> của Revit).</summary>
    public enum PlacementKind
    {
        Other,
        OneLevel,
        TwoLevels,
        Hosted,
        WorkPlane,
        ViewBased,
    }

    public sealed class ModelInfo
    {
        public string Title { get; set; } = string.Empty;

        public string RevitVersion { get; set; } = string.Empty;

        public bool IsWorkshared { get; set; }

        public bool IsReadOnly { get; set; }

        public string? ActiveViewName { get; set; }

        public string? ActiveViewType { get; set; }

        /// <summary>Tên tầng của mặt bằng đang mở (nếu có).</summary>
        public string? ActiveViewLevel { get; set; }

        /// <summary>Số phần tử theo nhóm (tường, sàn, cột, cửa đi, cửa sổ, trục, tầng), khoá tiếng Anh.</summary>
        public IDictionary<string, int> Counts { get; } = new SortedDictionary<string, int>(StringComparer.Ordinal);
    }

    public sealed class LevelInfo
    {
        public LevelInfo(long id, string name, double elevation)
        {
            Id = id;
            Name = name;
            Elevation = elevation;
            ProjectElevation = elevation;
        }

        public long Id { get; }

        public string Name { get; }

        /// <summary>
        /// Cao độ như Revit hiển thị trong Properties và <c>list_levels</c> (Revit: <c>Level.Elevation</c>, đo từ "Elevation Base" của loại tầng),
        /// đơn vị nội bộ. Dùng để so tầng với nhau và để khách đọc.
        /// </summary>
        public double Elevation { get; }

        /// <summary>
        /// Đợt LV1 (L2, bước sửa test L1): cao độ trong hệ toạ độ hình học của Revit (gốc nội bộ; Revit: <c>Level.ProjectElevation</c>). Bằng
        /// <see cref="Elevation"/> khi gốc cao độ của dự án trùng gốc nội bộ. Mọi số Z báo cho Claude để so với hộp bao phần tử
        /// (<c>z_min_mm</c>, <c>z_max_mm</c>) và với phần tử đã vẽ phải tính từ số này.
        /// </summary>
        public double ProjectElevation { get; set; }
    }

    public sealed class TypeInfo
    {
        public TypeInfo(long id, TypeKind kind, string familyName, string typeName, string category)
        {
            Id = id;
            Kind = kind;
            FamilyName = familyName;
            TypeName = typeName;
            Category = category;
        }

        public long Id { get; }

        public TypeKind Kind { get; }

        public string FamilyName { get; }

        public string TypeName { get; }

        public string Category { get; }

        /// <summary>"Family: Type" — tên đầy đủ lệnh nhận.</summary>
        public string FullName => FamilyName + ": " + TypeName;

        /// <summary>Bề dày (tường, sàn), đơn vị nội bộ.</summary>
        public double? Thickness { get; set; }

        public PlacementKind Placement { get; set; } = PlacementKind.Other;

        /// <summary>Loại cột kết cấu (đặt bằng StructuralType.Column) hay cột kiến trúc.</summary>
        public bool IsStructural { get; set; }

        /// <summary>Đợt LV1 (L1): các lớp cấu tạo của loại tường / sàn / mái / trần, từ ngoài (trên) vào trong (dưới); rỗng nếu không có.</summary>
        public IReadOnlyList<LayerInfo> Layers { get; set; } = new LayerInfo[0];

        /// <summary>Đợt LV1 (L1): màu của vật liệu "#RRGGBB" (chỉ <see cref="TypeKind.Material"/>), hoặc null.</summary>
        public string? ColorHex { get; set; }

        /// <summary>Đợt LV1 (L1): độ trong của vật liệu 0–100 (chỉ <see cref="TypeKind.Material"/>), hoặc null.</summary>
        public int? TransparencyPercent { get; set; }
    }

    public sealed class ElementInfo
    {
        public ElementInfo(long id, string category, string name)
        {
            Id = id;
            Category = category;
            Name = name;
        }

        public long Id { get; }

        public string Category { get; }

        /// <summary>Tên family / loại hoặc tên phần tử.</summary>
        public string Name { get; }

        public string? LevelName { get; set; }

        /// <summary>
        /// Phần tử là một loại (type: loại tường, loại cửa…), không phải phần tử đặt trong mô hình. Sửa thông số hay xoá một
        /// loại ảnh hưởng mọi phần tử dùng loại đó.
        /// </summary>
        public bool IsType { get; set; }

        /// <summary>
        /// Phần tử là một tầng (Level). Đổi cao độ tầng làm dời mọi phần tử gắn với tầng đó, nên ngưỡng hỏi lại đếm cả các
        /// phần tử đó (giai đoạn 7).
        /// </summary>
        public bool IsLevel { get; set; }

        /// <summary>
        /// Các phần tử Revit sẽ xoá theo nếu xoá phần tử này (cửa trên tường, view của tầng, mọi phần tử của một loại…),
        /// không kể chính nó. Chỉ có khi đọc để xoá (<see cref="IRevitBackend.DescribeElements"/>); rỗng nếu không biết.
        /// </summary>
        public IReadOnlyList<long> DependentIds { get; set; } = new long[0];

        /// <summary>
        /// Revit cho xoá riêng phần tử này (<c>DocumentValidation.CanDeleteElement</c>). Chỉ có nghĩa khi đọc để xoá; không biết thì true.
        /// </summary>
        public bool CanDelete { get; set; } = true;
    }

    public enum ParameterKind
    {
        Length,
        Angle,
        Area,
        Volume,

        /// <summary>Số thực không đơn vị.</summary>
        Number,

        /// <summary>Số thực có đơn vị khác (độ dốc, tiền…): chỉ nhận chữ, Revit tự đọc theo đơn vị hiển thị của dự án.</summary>
        OtherDouble,
        YesNo,
        Integer,
        Text,
        ElementId,
        Unsupported,
    }

    public sealed class ParameterInfo
    {
        public ParameterInfo(string name, ParameterKind kind, bool isReadOnly, string? currentValue)
        {
            Name = name;
            Kind = kind;
            IsReadOnly = isReadOnly;
            CurrentValue = currentValue;
        }

        public string Name { get; }

        public ParameterKind Kind { get; }

        public bool IsReadOnly { get; }

        public string? CurrentValue { get; }
    }

    /// <summary>Giá trị đã đổi sang đơn vị nội bộ, sẵn để đặt.</summary>
    public sealed class ParameterSetting
    {
        private ParameterSetting(ParameterKind kind, double? number, long? integer, string? text)
        {
            Kind = kind;
            Number = number;
            Integer = integer;
            Text = text;
        }

        public ParameterKind Kind { get; }

        public double? Number { get; }

        public long? Integer { get; }

        public string? Text { get; }

        public static ParameterSetting ForDouble(ParameterKind kind, double value) => new ParameterSetting(kind, value, null, null);

        public static ParameterSetting ForInteger(ParameterKind kind, long value) => new ParameterSetting(kind, null, value, null);

        public static ParameterSetting ForText(ParameterKind kind, string value) => new ParameterSetting(kind, null, null, value);
    }

    public sealed class WallRequest
    {
        public XY Start { get; set; }

        public XY End { get; set; }

        public long TypeId { get; set; }

        public long LevelId { get; set; }

        /// <summary>Tường lên tới tầng này (Top Constraint), hoặc null để dùng <see cref="Height"/>.</summary>
        public long? TopLevelId { get; set; }

        /// <summary>Chiều cao không nối tầng (Unconnected Height), đơn vị nội bộ; dùng khi <see cref="TopLevelId"/> null.</summary>
        public double Height { get; set; }

        public double BaseOffset { get; set; }

        public bool Structural { get; set; }

        /// <summary>Đợt LV1 (L1): lệch đỉnh so với <see cref="TopLevelId"/> (Top Offset), đơn vị nội bộ; chỉ có nghĩa khi có tầng đỉnh.</summary>
        public double TopOffset { get; set; }

        /// <summary>Đợt LV1 (L1): tường cong, điểm thứ ba trên cung đi qua <see cref="Start"/>, điểm này và <see cref="End"/>; null = tường thẳng.</summary>
        public XY? ArcThrough { get; set; }

        /// <summary>Đợt LV1 (L1): đường định vị (tim, mép ngoài hoàn thiện…); null = để mặc định của Revit (tim tường).</summary>
        public Lv1L1LocationLine? LocationLine { get; set; }
    }

    public sealed class FloorRequest
    {
        /// <summary>Đa giác biên, ngược chiều kim đồng hồ, không lặp điểm đầu ở cuối.</summary>
        public IReadOnlyList<XY> Boundary { get; set; } = new XY[0];

        public long TypeId { get; set; }

        public long LevelId { get; set; }

        public double Offset { get; set; }

        /// <summary>Đợt LV1 (L1): các lỗ trong sàn (mỗi lỗ một đa giác, không lặp điểm đầu); rỗng = sàn đặc.</summary>
        public IReadOnlyList<IReadOnlyList<XY>> Holes { get; set; } = new IReadOnlyList<XY>[0];

        /// <summary>Đợt LV1 (L1): sàn dốc theo mũi tên từ <see cref="SlopeStart"/> (thấp) tới <see cref="SlopeEnd"/> (cao), độ dốc = tan góc.</summary>
        public XY? SlopeStart { get; set; }

        public XY? SlopeEnd { get; set; }

        public double SlopeTan { get; set; }
    }

    public sealed class ColumnRequest
    {
        public XY Point { get; set; }

        /// <summary>Góc xoay quanh trục đứng, đơn vị nội bộ (radian).</summary>
        public double Rotation { get; set; }

        public long TypeId { get; set; }

        public long BaseLevelId { get; set; }

        public double BaseOffset { get; set; }

        /// <summary>Tầng đỉnh cột (Top Level).</summary>
        public long TopLevelId { get; set; }

        /// <summary>Độ lệch đỉnh so với tầng đỉnh (Top Offset), đơn vị nội bộ.</summary>
        public double TopOffset { get; set; }
    }

    public sealed class OpeningRequest
    {
        public long WallId { get; set; }

        /// <summary>Khoảng cách từ đầu tường (điểm Start của đường định vị) tới tâm cửa, đơn vị nội bộ.</summary>
        public double OffsetAlongWall { get; set; }

        /// <summary>Cao độ bậu cửa (Sill Height), hoặc null để giữ mặc định của loại.</summary>
        public double? SillHeight { get; set; }

        public long TypeId { get; set; }

        /// <summary>Đợt LV1 (L2): lật tay nắm (bản lề bên kia) sau khi đặt.</summary>
        public bool FlipHand { get; set; }

        /// <summary>Đợt LV1 (L2): lật mặt trước của cửa (đổi phía cửa mở ra) sau khi đặt.</summary>
        public bool FlipFacing { get; set; }

        /// <summary>
        /// Đợt LV1 (L2): hướng (véc-tơ đơn vị trên mặt bằng) mà cánh cửa phải mở về phía đó; null = giữ mặc định của Revit. Lớp thật tự
        /// lật mặt trước cho đúng hướng; <see cref="FlipFacing"/> áp thêm sau đó nếu khách khai.
        /// </summary>
        public XY? SwingToward { get; set; }
    }

    public sealed class InstanceRequest
    {
        public XY Point { get; set; }

        public double Rotation { get; set; }

        public long TypeId { get; set; }

        public long LevelId { get; set; }

        /// <summary>Độ lệch so với tầng, đơn vị nội bộ.</summary>
        public double Offset { get; set; }
    }

    public sealed class CreatedLevel
    {
        public long Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public double Elevation { get; set; }

        public string? PlanViewName { get; set; }
    }

    public sealed class CreatedGrid
    {
        public long Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public double Length { get; set; }
    }

    public sealed class CreatedWall
    {
        public long Id { get; set; }

        public double Length { get; set; }

        /// <summary>Chiều cao thực đã tạo (đơn vị nội bộ).</summary>
        public double Height { get; set; }

        public double? Thickness { get; set; }
    }

    public sealed class CreatedFloor
    {
        public long Id { get; set; }

        /// <summary>Diện tích Revit tính (đơn vị nội bộ), nếu đọc được.</summary>
        public double? Area { get; set; }

        public double? Thickness { get; set; }

        /// <summary>Đợt LV1 (L1): độ dốc thực (tan góc) đọc lại từ Revit, nếu sàn dốc.</summary>
        public double? Slope { get; set; }
    }

    public sealed class CreatedInstance
    {
        public long Id { get; set; }

        /// <summary>Vị trí thực (đơn vị nội bộ).</summary>
        public XY Location { get; set; }

        /// <summary>Chiều cao thực (cột), đơn vị nội bộ.</summary>
        public double? Height { get; set; }

        /// <summary>Cao độ bậu thực (cửa sổ, cửa đi), đơn vị nội bộ.</summary>
        public double? SillHeight { get; set; }

        public string? HostName { get; set; }

        /// <summary>Đợt LV1 (L2): hướng mặt trước (<c>FacingOrientation</c>) trên mặt bằng, véc-tơ đơn vị; null nếu không đọc được hoặc không phải cửa.</summary>
        public XY? Facing { get; set; }

        /// <summary>Đợt LV1 (L2): hướng tay nắm (<c>HandOrientation</c>) trên mặt bằng, véc-tơ đơn vị; null nếu không đọc được hoặc không phải cửa.</summary>
        public XY? Hand { get; set; }
    }

    /// <summary>Kết quả một lần ghi kèm cảnh báo Revit đã gom.</summary>
    public sealed class WriteOutcome<T>
    {
        public WriteOutcome(T value, IReadOnlyList<string> warnings)
        {
            Value = value;
            Warnings = warnings ?? new string[0];
        }

        public T Value { get; }

        public IReadOnlyList<string> Warnings { get; }
    }
}
