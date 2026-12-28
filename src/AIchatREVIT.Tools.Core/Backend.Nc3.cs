using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Đợt nâng cấp N3 (view, sheet, bảng thống kê): phần đọc Revit mới.</summary>
    public partial interface IRevitBackend
    {
        /// <summary>
        /// Mọi view người dùng thấy trong Project Browser (mặt bằng, mặt cắt, 3D, sheet, bảng thống kê…), không kể view mẫu
        /// (template) và view nội bộ của Revit. Lớp lệnh lọc, sắp và cắt trang (<c>list_views</c>).
        /// </summary>
        IReadOnlyList<Nc3ViewInfo> GetNc3Views();
    }

    /// <summary>Đợt nâng cấp N3: thao tác ghi mới (chạy bên trong <see cref="IRevitBackend.RunWrite{T}"/>).</summary>
    public partial interface IRevitWriter
    {
        /// <summary>Mặt bằng của một tầng. <paramref name="name"/> null: Revit tự đặt tên.</summary>
        Nc3CreatedView CreateNc3FloorPlan(long viewTypeId, long levelId, string? name);

        Nc3CreatedView CreateNc3Section(Nc3SectionRequest request);

        Nc3CreatedView CreateNc3View3D(Nc3View3DRequest request);

        /// <summary>Một sheet, kèm đặt các view lên sheet và xếp chúng thành lưới không chồng nhau.</summary>
        Nc3CreatedSheet CreateNc3Sheet(Nc3SheetRequest request);

        /// <summary>
        /// Một bảng thống kê. Tên cột không có trong danh sách cột Revit cho phép thì ném <see cref="ToolException"/> kèm tên có
        /// sẵn (Revit chỉ cho biết danh sách cột sau khi bảng đã tạo, nên kiểm bên trong bước ghi; lỗi thì rollback cả lệnh).
        /// </summary>
        Nc3CreatedSchedule CreateNc3Schedule(Nc3ScheduleRequest request);
    }

    /// <summary>Loại view (<c>kind</c> của <c>list_views</c>).</summary>
    public enum Nc3ViewKind
    {
        FloorPlan,
        CeilingPlan,
        StructuralPlan,
        AreaPlan,
        Elevation,
        Section,
        Detail,
        ThreeD,
        Drafting,
        Legend,
        Sheet,
        Schedule,
        Other,
    }

    /// <summary>Sheet mà một view đang nằm trên.</summary>
    public sealed class Nc3SheetRef
    {
        public Nc3SheetRef(long id, string number, string name)
        {
            Id = id;
            Number = number;
            Name = name;
        }

        public long Id { get; }

        public string Number { get; }

        public string Name { get; }
    }

    /// <summary>Một view (kể cả sheet, bảng thống kê) cho <c>list_views</c>.</summary>
    public sealed class Nc3ViewInfo
    {
        public Nc3ViewInfo(long id, string name, Nc3ViewKind kind)
        {
            Id = id;
            Name = name;
            Kind = kind;
        }

        public long Id { get; }

        public string Name { get; }

        public Nc3ViewKind Kind { get; }

        /// <summary>Tầng của mặt bằng (GenLevel), hoặc null.</summary>
        public long? LevelId { get; set; }

        public string? LevelName { get; set; }

        /// <summary>Mẫu số tỉ lệ (100 nghĩa là 1:100); null với sheet, bảng thống kê.</summary>
        public int? Scale { get; set; }

        /// <summary>Đang mở (view hiện hành của Revit).</summary>
        public bool IsActive { get; set; }

        /// <summary>Các sheet đang đặt view này (thường không quá một; chú giải, bảng thống kê có thể nhiều).</summary>
        public IReadOnlyList<Nc3SheetRef> OnSheets { get; set; } = new Nc3SheetRef[0];

        /// <summary>Số hiệu sheet (chỉ với sheet).</summary>
        public string? SheetNumber { get; set; }

        /// <summary>Số view đang đặt trên sheet (chỉ với sheet).</summary>
        public int? PlacedViewCount { get; set; }
    }

    /// <summary>Cao độ tính từ một tầng: cao độ của tầng (đo như Revit dựng hình) cộng <see cref="Offset"/> (đơn vị nội bộ).</summary>
    public struct Nc3Height
    {
        public Nc3Height(long levelId, double offset)
        {
            LevelId = levelId;
            Offset = offset;
        }

        public long LevelId { get; }

        public double Offset { get; }
    }

    /// <summary>Mặt cắt theo đường <see cref="Start"/> → <see cref="End"/> (đơn vị nội bộ), nhìn sang trái của đường.</summary>
    public sealed class Nc3SectionRequest
    {
        public long ViewTypeId { get; set; }

        public string? Name { get; set; }

        public XY Start { get; set; }

        public XY End { get; set; }

        /// <summary>Chiều sâu nhìn (far clip) tính từ mặt cắt.</summary>
        public double Depth { get; set; }

        public Nc3Height Bottom { get; set; }

        public Nc3Height Top { get; set; }
    }

    /// <summary>View 3D trục đo; có <see cref="BoxBottom"/> thì bật hộp cắt quanh mô hình giữa hai cao độ đó.</summary>
    public sealed class Nc3View3DRequest
    {
        public long ViewTypeId { get; set; }

        public string? Name { get; set; }

        public Nc3Height? BoxBottom { get; set; }

        public Nc3Height? BoxTop { get; set; }

        /// <summary>Lề mặt bằng quanh mô hình của hộp cắt (đơn vị nội bộ).</summary>
        public double BoxMargin { get; set; }
    }

    public sealed class Nc3CreatedView
    {
        public long Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public Nc3ViewKind Kind { get; set; }

        public string? LevelName { get; set; }

        public int? Scale { get; set; }

        /// <summary>Mặt cắt: chiều dài đường cắt, chiều cao vùng cắt, chiều sâu nhìn thực (đơn vị nội bộ).</summary>
        public double? Width { get; set; }

        public double? Height { get; set; }

        public double? Depth { get; set; }

        /// <summary>View 3D: hộp cắt đã bật.</summary>
        public bool SectionBox { get; set; }
    }

    /// <summary>Một sheet cần tạo. Số đo trên giấy, đơn vị nội bộ.</summary>
    public sealed class Nc3SheetRequest
    {
        public string Number { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        /// <summary>Loại khung tên, hoặc null: sheet không có khung tên.</summary>
        public long? TitleBlockTypeId { get; set; }

        public IReadOnlyList<long> ViewIds { get; set; } = new long[0];

        /// <summary>Lề trong khung tên.</summary>
        public double Margin { get; set; }

        /// <summary>Khoảng hở giữa hai view.</summary>
        public double Gap { get; set; }

        /// <summary>Khổ xếp view khi không có khung tên (hoặc không đọc được khung tên).</summary>
        public double DefaultWidth { get; set; }

        public double DefaultHeight { get; set; }
    }

    public sealed class Nc3CreatedViewport
    {
        public long Id { get; set; }

        public long ViewId { get; set; }

        public string ViewName { get; set; } = string.Empty;

        /// <summary>Tâm và kích thước hộp view trên giấy (đơn vị nội bộ).</summary>
        public XY Center { get; set; }

        public XY Size { get; set; }
    }

    public sealed class Nc3CreatedSheet
    {
        public long Id { get; set; }

        public string Number { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public string? TitleBlockName { get; set; }

        public IReadOnlyList<Nc3CreatedViewport> Viewports { get; set; } = new Nc3CreatedViewport[0];

        /// <summary>Mọi view nằm gọn trong vùng xếp của sheet (không thì có view tràn ra ngoài khung).</summary>
        public bool AllFit { get; set; } = true;
    }

    public sealed class Nc3ScheduleRequest
    {
        /// <summary>Loại lập bảng; category Revit là <see cref="ElementCategoryDef.ScheduleCategory"/>.</summary>
        public ElementCategoryDef Category { get; set; } = ElementCatalog.Default["wall"];

        public string? Name { get; set; }

        /// <summary>Tên cột theo thứ tự (so không phân biệt hoa thường với tên Revit cho phép).</summary>
        public IReadOnlyList<string> Fields { get; set; } = new string[0];

        /// <summary>Sắp xếp / gom nhóm theo cột này (một trong <see cref="Fields"/>), hoặc null.</summary>
        public string? SortBy { get; set; }

        /// <summary>Mỗi phần tử một dòng (Itemize every instance).</summary>
        public bool Itemize { get; set; } = true;
    }

    public sealed class Nc3CreatedSchedule
    {
        public long Id { get; set; }

        public string Name { get; set; } = string.Empty;

        /// <summary>Tên cột Revit đã thêm, đúng thứ tự.</summary>
        public IReadOnlyList<string> Fields { get; set; } = new string[0];

        public string? SortBy { get; set; }

        /// <summary>Số phần tử bảng đang liệt kê.</summary>
        public int ElementCount { get; set; }
    }

    /// <summary>Câu lỗi của đợt N3 mà lớp Revit thật và Revit giả cùng dùng (gửi Claude, tiếng Anh).</summary>
    public static class Nc3Errors
    {
        /// <summary>Số ký tự tối đa của danh sách tên cột trong câu lỗi (số kỹ thuật: giữ câu lỗi ngắn).</summary>
        private const int MaxListChars = 6000;

        /// <summary>Tên cột không có trong bảng thống kê của nhóm này: liệt kê tên cột có thật, sắp theo chữ.</summary>
        public static string FieldNotFound(string field, ElementCategoryDef category, IEnumerable<string> available)
        {
            List<string> names = available.Distinct(StringComparer.Ordinal).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
            string list = string.Join(", ", names.Select(n => "\"" + n + "\""));
            if (list.Length > MaxListChars)
            {
                list = list.Substring(0, MaxListChars) + " ...";
            }

            return "fields: \"" + field + "\" is not a schedulable field of " + PascalCase(category.Plural) + ". Available fields (use these exact names; they follow "
                + "the language of Revit): " + list + ". Nothing was changed.";
        }

        /// <summary>"structural_columns" → "StructuralColumns" (chữ của câu lỗi như trước đợt danh mục).</summary>
        private static string PascalCase(string name) =>
            string.Concat(name.Split('_').Where(p => p.Length > 0).Select(p => char.ToUpperInvariant(p[0]) + p.Substring(1)));

        /// <summary>Revit không cho đặt view lên sheet (view trống, đã nằm sheet khác…).</summary>
        public static string ViewNotPlaceable(long viewId, string viewName, string sheetNumber) =>
            "Revit cannot place view " + viewId.ToString(CultureInfo.InvariantCulture) + " (\"" + viewName + "\") on sheet " + sheetNumber
            + ": the view may be empty (nothing visible yet), already on a sheet, or not placeable. Leave it out or ask the user to check it. "
            + "Nothing was changed.";
    }

    /// <summary>
    /// Xếp hộp view lên sheet (đợt nâng cấp N3): từng hàng từ trái sang phải, từ trên xuống, cách nhau <c>gap</c>. Hàm thuần (không
    /// gọi Revit), dùng chung cho Revit thật và Revit giả. Số đo đơn vị tuỳ bên gọi (cả hai bên dùng đơn vị nội bộ).
    /// </summary>
    public static class Nc3SheetLayout
    {
        /// <summary>
        /// Tâm của từng hộp kích thước <paramref name="sizes"/> (X rộng, Y cao) trong vùng <paramref name="min"/>–<paramref name="max"/>.
        /// <paramref name="fits"/> = false nếu có hộp tràn ra ngoài vùng (vẫn xếp, hàng sau nằm dưới hàng trước).
        /// </summary>
        public static IReadOnlyList<XY> Arrange(XY min, XY max, IReadOnlyList<XY> sizes, double gap, out bool fits)
        {
            if (sizes == null)
            {
                throw new ArgumentNullException(nameof(sizes));
            }

            var centers = new List<XY>();
            fits = true;
            double width = max.X - min.X;
            double x = min.X;
            double top = max.Y;
            double rowHeight = 0;
            foreach (XY size in sizes)
            {
                double w = Math.Max(0, size.X);
                double h = Math.Max(0, size.Y);
                if (x > min.X && x + w > max.X)
                {
                    // Hết chỗ trên hàng này: xuống hàng mới.
                    top -= rowHeight + gap;
                    x = min.X;
                    rowHeight = 0;
                }

                centers.Add(new XY(x + (w / 2), top - (h / 2)));
                if (w > width || top - h < min.Y)
                {
                    fits = false;
                }

                x += w + gap;
                rowHeight = Math.Max(rowHeight, h);
            }

            return centers;
        }
    }
}
