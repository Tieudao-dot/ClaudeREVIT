using System;
using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Vẽ shop, việc A8 (lần sửa, mây sửa đổi, xuất bộ bản vẽ): phần đọc Revit mới. Bản thật ở <c>Tools/RevitBackend.VsA8.cs</c>, bản giả ở
    /// <c>tests/…/Tools/FakeRevit.VsA8.cs</c>. Tên có tiền tố <c>VsA8</c>. Điểm / đường vào là đơn vị nội bộ.
    /// </summary>
    public partial interface IRevitBackend
    {
        /// <summary>Cách đánh số của dự án, các kiểu dãy số, mọi lần sửa và mọi tờ kèm lần sửa đang mang. Gọi được trong lúc ghi (sau Regenerate).</summary>
        VsA8Revisions VsA8ReadRevisions();

        /// <summary>
        /// Id các tờ mà nét vẽ riêng của view này hiện lên: tờ đang đặt chính view đó, view chính của nó và mọi view phụ thuộc (dependent) cùng
        /// view chính. View chưa đặt tờ nào: rỗng.
        /// </summary>
        IReadOnlyList<long> VsA8SheetsShowing(long viewId);
    }

    /// <summary>Vẽ shop A8: thao tác ghi (chỉ dùng bên trong <see cref="IRevitBackend.RunWrite{T}"/>) và xuất DWG theo bảng layer.</summary>
    public partial interface IRevitWriter
    {
        /// <summary>Lần sửa mới ở cuối dãy, chưa phát hành. <paramref name="sequenceId"/> null: dãy số mặc định của Revit.</summary>
        long VsA8CreateRevision(string description, string? date, string? issuedBy, string? issuedTo, long? sequenceId);

        /// <summary>Mây sửa đổi trong view hoặc trên tờ; <paramref name="loop"/> là các đỉnh khép kín theo chiều kim đồng hồ (nhìn vào view).</summary>
        long VsA8CreateCloud(long viewId, long revisionId, IReadOnlyList<Vec3> loop, string? note);

        /// <summary>Thêm lần sửa vào "Revisions on Sheet" của tờ (tờ đã có qua mây thì thôi).</summary>
        void VsA8AddSheetRevision(long sheetId, long revisionId);

        /// <summary>Đánh dấu lần sửa đã phát hành (Issued).</summary>
        void VsA8IssueRevision(long revisionId);

        /// <summary>Cho Revit cập nhật lại số lần sửa trên các tờ trước khi đọc lại.</summary>
        void VsA8Regenerate();

        /// <summary>Xuất MỘT tờ ra DWG theo <paramref name="options"/> (chỉ trong lệnh xuất, không đổi mô hình).</summary>
        bool ExportVsA8Dwg(long viewId, string folder, string name, VsA8DwgOptions options);
    }

    /// <summary>Cách đánh số lần sửa trên tờ của dự án (chỉ đọc; add-in không đổi).</summary>
    public enum VsA8Numbering
    {
        PerProject,
        PerSheet,
    }

    public sealed class VsA8Sequence
    {
        public VsA8Sequence(long id, string name, bool numeric)
        {
            Id = id;
            Name = name ?? string.Empty;
            Numeric = numeric;
        }

        public long Id { get; }

        public string Name { get; }

        /// <summary>true: số; false: chữ.</summary>
        public bool Numeric { get; }
    }

    public sealed class VsA8Revision
    {
        public long Id { get; set; }

        /// <summary>Thứ tự lần sửa trong dự án (1, 2, 3…).</summary>
        public int Sequence { get; set; }

        /// <summary>Số / chữ theo cả dự án; null khi dự án đánh số theo từng tờ hoặc lần sửa không đánh số.</summary>
        public string? Number { get; set; }

        public string Description { get; set; } = string.Empty;

        public string Date { get; set; } = string.Empty;

        public string IssuedBy { get; set; } = string.Empty;

        public string IssuedTo { get; set; } = string.Empty;

        public bool Issued { get; set; }
    }

    /// <summary>Một tờ kèm các lần sửa đang mang.</summary>
    public sealed class VsA8Sheet
    {
        public long Id { get; set; }

        public string Number { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        /// <summary>Id lần sửa trên tờ (qua mây hoặc "Revisions on Sheet").</summary>
        public IReadOnlyList<long> RevisionIds { get; set; } = new long[0];

        /// <summary>Lần sửa hiện tại của tờ, hoặc null.</summary>
        public long? CurrentId { get; set; }

        /// <summary>Số / chữ hiện tại đúng như hiện trên tờ; rỗng khi tờ chưa có lần sửa.</summary>
        public string CurrentNumber { get; set; } = string.Empty;
    }

    public sealed class VsA8Revisions
    {
        public VsA8Revisions(VsA8Numbering numbering, IReadOnlyList<VsA8Sequence> sequences, IReadOnlyList<VsA8Revision> revisions, IReadOnlyList<VsA8Sheet> sheets)
        {
            Numbering = numbering;
            Sequences = sequences ?? throw new ArgumentNullException(nameof(sequences));
            Revisions = revisions ?? throw new ArgumentNullException(nameof(revisions));
            Sheets = sheets ?? throw new ArgumentNullException(nameof(sheets));
        }

        public VsA8Numbering Numbering { get; }

        public IReadOnlyList<VsA8Sequence> Sequences { get; }

        /// <summary>Theo thứ tự của dự án.</summary>
        public IReadOnlyList<VsA8Revision> Revisions { get; }

        public IReadOnlyList<VsA8Sheet> Sheets { get; }

        /// <summary>Số của các tờ giữ chỗ (placeholder): không nằm trong <see cref="Sheets"/>, không in hay xuất được.</summary>
        public IReadOnlyList<string> Placeholders { get; set; } = new string[0];
    }

    /// <summary>Một dòng ánh xạ loại phần tử → layer DWG.</summary>
    public sealed class VsA8Layer
    {
        public VsA8Layer(string category, IReadOnlyList<string> revitCategories, string layer, string? cutLayer, int? color)
        {
            Category = category;
            RevitCategories = revitCategories;
            Layer = layer;
            CutLayer = cutLayer;
            Color = color;
        }

        /// <summary>Tên loại trong danh mục của add-in (vd "wall").</summary>
        public string Category { get; }

        /// <summary>Category của Revit (<c>OST_…</c>) thuộc loại đó.</summary>
        public IReadOnlyList<string> RevitCategories { get; }

        public string Layer { get; }

        /// <summary>Layer cho nét cắt; null: như <see cref="Layer"/>.</summary>
        public string? CutLayer { get; }

        /// <summary>Màu ACI 1–255; null: giữ màu của thiết lập.</summary>
        public int? Color { get; }
    }

    public sealed class VsA8DwgOptions
    {
        /// <summary>Thiết lập xuất DWG có sẵn trong file làm gốc; null: mặc định.</summary>
        public string? Setup { get; set; }

        /// <summary>"2007", "2010", "2013", "2018"; null: theo thiết lập.</summary>
        public string? Version { get; set; }

        /// <summary>true: gộp các view trên tờ vào một file (không xref rời).</summary>
        public bool MergeViews { get; set; } = true;

        public IReadOnlyList<VsA8Layer> Layers { get; set; } = new VsA8Layer[0];

        /// <summary>Lớp Revit điền: tên loại không đặt được layer (Revit không có loại đó trong bảng).</summary>
        public ISet<string> NotApplied { get; } = new SortedSet<string>(StringComparer.Ordinal);
    }
}
