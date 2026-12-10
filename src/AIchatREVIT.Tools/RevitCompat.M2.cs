using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M2 (xuất PDF, DWG, IFC, Excel): khác biệt Revit API giữa các đời.
    /// <list type="bullet">
    /// <item><c>PDFExportOptions.SetExportInBackground(bool)</c> có từ Revit 2025 (RevitAPI.xml 2025.0.2, 2026.0.4, 2027.0.0), không có
    /// ở 2024.0.0 (kiểm 09/12/2026). Đặt <c>false</c> để <c>Document.Export</c> chỉ trả về khi file PDF đã ghi xong, lệnh kiểm được file
    /// trên đĩa. Revit 2024 không có tuỳ chọn này: xuất PDF luôn chạy ngay trong lời gọi.</item>
    /// <item>Các hàm còn lại của bước (<c>Document.Export</c> dạng PDF / DWG / IFC, <c>PDFExportOptions.Combine</c> / <c>FileName</c> /
    /// <c>PaperFormat</c> / <c>StopOnError</c>, <c>DWGExportOptions.GetPredefinedOptions</c> / <c>MergedViews</c>,
    /// <c>ExportDWGSettings.ListNames</c>, <c>IFCExportOptions.FileVersion</c> / <c>FilterViewId</c>, <c>IFCVersion.IFC2x3CV2</c> /
    /// <c>IFC4RV</c> / <c>IFC4DTV</c>, <c>View.CanBePrinted</c>, <c>ViewSchedule.GetTableData</c>, <c>TableData.GetSectionData</c>,
    /// <c>TableSectionData.NumberOfRows</c> / <c>NumberOfColumns</c> / <c>FirstRowNumber</c> / <c>FirstColumnNumber</c>,
    /// <c>TableView.GetCellText</c>, <c>ScheduleDefinition.ShowHeaders</c>) có ở cả bốn đời (kiểm cùng ngày). <c>IFCVersion.IFC4x3…</c>
    /// chỉ có ở 2027 nên không dùng.</item>
    /// </list>
    /// </summary>
    internal static partial class RevitCompat
    {
        /// <summary>Xuất PDF ngay trong lời gọi (không chạy nền), để file có trên đĩa khi <c>Document.Export</c> trả về.</summary>
        public static void PdfInForeground(PDFExportOptions options)
        {
#if REVIT2024
            // Revit 2024 không có SetExportInBackground: xuất PDF luôn chạy trong lời gọi.
#else
            options.SetExportInBackground(false);
#endif
        }
    }
}
