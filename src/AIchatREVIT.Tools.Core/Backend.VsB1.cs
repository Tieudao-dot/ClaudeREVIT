using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Vẽ shop B1 (tự kiểm trước khi trình): phần đọc Revit, chỉ đọc. Bản thật ở <c>Tools/RevitBackend.VsB1.cs</c>, bản giả ở
    /// <c>tests/…/Tools/FakeRevit.VsB1.cs</c>.
    /// </summary>
    public partial interface IRevitBackend
    {
        /// <summary>Khung tên, các ô được hỏi và view / bảng nằm ngoài khung của một tờ.</summary>
        VsB1SheetFacts VsB1ReadSheet(long sheetId, IReadOnlyList<string> titleFields);

        /// <summary>Số kích thước, cao độ, ghi chú chữ trong từng view (cùng thứ tự với <paramref name="viewIds"/>).</summary>
        IReadOnlyList<VsB1ViewMarks> VsB1ViewMarks(IReadOnlyList<long> viewIds);
    }

    public sealed class VsB1SheetFacts
    {
        /// <summary>Tên "Family: Type" của khung tên trên tờ; null = tờ không có khung tên (không biết được vùng khung).</summary>
        public string? TitleBlock { get; set; }

        /// <summary>Ô khung tên được hỏi → giá trị; null = không có thông số tên đó trên tờ, khung tên hay thông tin dự án.</summary>
        public Dictionary<string, string?> Fields { get; } = new Dictionary<string, string?>();

        /// <summary>Id view / bảng đặt trên tờ có phần nằm ngoài khung tên.</summary>
        public List<long> OutsideFrame { get; } = new List<long>();
    }

    public sealed class VsB1ViewMarks
    {
        public int Dimensions { get; set; }

        public int SpotElevations { get; set; }

        public int TextNotes { get; set; }
    }
}
