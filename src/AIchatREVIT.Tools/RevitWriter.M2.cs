using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M2: xuất PDF, DWG, IFC và đọc bảng thống kê cho file Excel. Chạy bên trong lệnh xuất
    /// (<c>RevitTransactions.RunExport</c>; IFC trong Transaction tạm luôn huỷ): không đổi mô hình. Không mở hộp thoại nào: không dùng
    /// <c>PrintManager</c> / máy in "Microsoft Print to PDF" (mở hộp Save As), chỉ <c>Document.Export</c> với thư mục và tên do add-in
    /// đặt. Lỗi của Revit đổi thành câu rõ cho Claude (<see cref="M2Errors"/>).
    /// </summary>
    internal sealed partial class RevitWriter
    {
        public bool ExportM2Pdf(IReadOnlyList<long> viewIds, string folder, string fileName)
        {
            var options = new PDFExportOptions
            {
                Combine = true,
                FileName = fileName,
                PaperFormat = ExportPaperFormat.Default,
                StopOnError = false,
            };
            RevitCompat.PdfInForeground(options);
            IList<ElementId> ids = viewIds.Select(RevitCompat.ToId).ToList();
            return M2Run("PDF", () => _doc.Export(folder, ids, options));
        }

        public bool ExportM2Dwg(long viewId, string folder, string name, string? setup)
        {
            DWGExportOptions options;
            if (setup == null)
            {
                options = new DWGExportOptions();
            }
            else
            {
                options = DWGExportOptions.GetPredefinedOptions(_doc, setup)
                    ?? throw new ToolException(M2Errors.DwgSetupNotFound(setup, ExportDWGSettings.ListNames(_doc).ToList()));
            }

            // Mỗi sheet một file, không sinh file xref rời cho từng view trên sheet (số 18), kể cả khi thiết lập đã lưu đặt khác.
            options.MergedViews = ToolDefaults.DwgMergedViews;
            ICollection<ElementId> views = new List<ElementId> { RevitCompat.ToId(viewId) };
            return M2Run("DWG", () => _doc.Export(folder, name, views, options));
        }

        public bool ExportM2Ifc(string folder, string name, M2IfcVersion version, long? viewId)
        {
            var options = new IFCExportOptions { FileVersion = M2IfcFileVersion(version) };
            if (viewId.HasValue)
            {
                options.FilterViewId = RevitCompat.ToId(viewId.Value);
            }

            return M2Run("IFC", () => _doc.Export(folder, name, options));
        }

        public M2ScheduleTable ReadM2Schedule(long scheduleId, int maxRows)
        {
            Element? element = _doc.GetElement(RevitCompat.ToId(scheduleId));
            string name = element?.Name ?? scheduleId.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (!(element is ViewSchedule schedule))
            {
                return M2ScheduleTable.Unsupported(name, "it is not a table schedule (for example a panel or graphical column schedule), so it cannot be written as rows.");
            }

            if (schedule.IsTitleblockRevisionSchedule || schedule.IsInternalKeynoteSchedule)
            {
                return M2ScheduleTable.Unsupported(name, "it is a title block revision or keynote schedule kept inside Revit.");
            }

            TableData data = schedule.GetTableData();
            var rows = new List<IReadOnlyList<string>>();
            TableSectionData? header = data.GetSectionData(SectionType.Header);
            int headerRows = 0;
            if (header != null)
            {
                headerRows = M2ReadRows(schedule, header, SectionType.Header, header.NumberOfRows, rows);
            }

            TableSectionData? body = data.GetSectionData(SectionType.Body);
            int bodyRows = 0;
            bool truncated = false;
            if (body != null)
            {
                // Có dòng tên cột thì nó là dòng đầu của phần thân: in đậm cùng phần tiêu đề, không tính vào số dòng dữ liệu.
                int columnHeaders = schedule.Definition.ShowHeaders && body.NumberOfRows > 0 ? 1 : 0;
                bodyRows = Math.Max(0, body.NumberOfRows - columnHeaders);
                truncated = bodyRows > maxRows;
                M2ReadRows(schedule, body, SectionType.Body, columnHeaders + Math.Min(bodyRows, maxRows), rows);
                headerRows += columnHeaders;
            }

            return new M2ScheduleTable(schedule.Name, rows, headerRows, bodyRows, truncated);
        }

        public void WriteM2Workbook(string path, IReadOnlyList<XlsxSheet> sheets) => XlsxWriter.Write(path, sheets);

        private static int M2ReadRows(ViewSchedule schedule, TableSectionData section, SectionType type, int count, List<IReadOnlyList<string>> rows)
        {
            int columns = section.NumberOfColumns;
            for (int r = 0; r < count; r++)
            {
                var cells = new string[columns];
                for (int c = 0; c < columns; c++)
                {
                    cells[c] = schedule.GetCellText(type, section.FirstRowNumber + r, section.FirstColumnNumber + c) ?? string.Empty;
                }

                rows.Add(cells);
            }

            return count;
        }

        private static IFCVersion M2IfcFileVersion(M2IfcVersion version)
        {
            switch (version)
            {
                case M2IfcVersion.Ifc4Rv: return IFCVersion.IFC4RV;
                case M2IfcVersion.Ifc4Dtv: return IFCVersion.IFC4DTV;
                default: return IFCVersion.IFC2x3CV2;
            }
        }

        /// <summary>Gọi Revit xuất; lỗi của Revit thành câu rõ cho Claude (file đã ghi dở nằm lại trong thư mục riêng của lần này).</summary>
        private static bool M2Run(string format, Func<bool> export)
        {
            try
            {
                return export();
            }
            catch (Autodesk.Revit.Exceptions.OptionalFunctionalityNotAvailableException)
            {
                throw new ToolException(M2Errors.ModuleMissing(format));
            }
            catch (Autodesk.Revit.Exceptions.FileAccessException ex)
            {
                throw new ToolException(M2Errors.FileLocked(format, ex.Message), ex);
            }
            catch (Autodesk.Revit.Exceptions.InvalidOperationException ex)
            {
                throw new ToolException(M2Errors.ExportDisabled(format, ex.Message), ex);
            }
            catch (Autodesk.Revit.Exceptions.ApplicationException ex)
            {
                throw new ToolException(M2Errors.Failed(format, ex.Message), ex);
            }
        }
    }
}
