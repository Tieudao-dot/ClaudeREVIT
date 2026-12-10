using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M2: phần giả của lệnh xuất PDF, DWG, IFC, Excel. Mỗi thao tác xuất gọi <see cref="ExportOp"/> (kiểm đúng
    /// cách mở, giả lỗi theo <see cref="FailAtWrite"/>, đòi thư mục có sẵn) rồi ghi file giả mang ĐÚNG tên Revit thật sẽ ghi
    /// (<c>&lt;thư mục&gt;\&lt;tên&gt;.pdf</c> / <c>.dwg</c> / <c>.ifc</c>); file Excel thì ghi thật bằng <see cref="XlsxWriter"/> để test đọc
    /// lại. Thuộc tính riêng: khoá <c>m2.</c> trong <see cref="FakeElement.Extra"/>.
    /// </summary>
    internal sealed partial class FakeRevit
    {
        /// <summary>View / sheet Revit giả coi là không in được (<c>View.CanBePrinted</c> false).</summary>
        public HashSet<long> M2Unprintable { get; } = new HashSet<long>();

        /// <summary>Thiết lập xuất DWG đã lưu trong dự án giả.</summary>
        public List<string> M2DwgSetups { get; } = new List<string> { "Setup 1" };

        /// <summary>Các lần gọi xuất (định dạng, id, thiết lập / phiên bản), theo thứ tự.</summary>
        public List<string> M2ExportCalls { get; } = new List<string>();

        /// <summary>Giả Revit trả "false" (có view xuất lỗi) và không ghi file cho id này.</summary>
        public HashSet<long> M2FailingViews { get; } = new HashSet<long>();

        /// <summary>Đặt các dòng dữ liệu của một bảng thống kê giả (không kể tiêu đề, tên cột). Dựng mô hình cho test.</summary>
        public void M2SetScheduleRows(FakeElement schedule, IReadOnlyList<string> columns, IEnumerable<string[]> rows)
        {
            schedule.Extra["m2.columns"] = string.Join("|", columns);
            schedule.Extra["m2.rows"] = rows.Select(r => r.ToArray()).ToList();
        }

        // ---------------- IRevitBackend ----------------

        public IReadOnlyList<long> GetM2UnprintableViews(IReadOnlyList<long> viewIds)
        {
            Touch("GetM2UnprintableViews");
            var known = new HashSet<long>(Nc3Views().Select(v => v.Id));
            return viewIds.Where(id => !known.Contains(id) || M2Unprintable.Contains(id)).ToList();
        }

        public IReadOnlyList<string> GetM2DwgSetupNames()
        {
            Touch("GetM2DwgSetupNames");
            return M2DwgSetups.ToList();
        }

        // ---------------- IRevitWriter ----------------

        public bool ExportM2Pdf(IReadOnlyList<long> viewIds, string folder, string fileName)
        {
            M2CheckViews(viewIds);
            M2ExportCalls.Add("pdf " + string.Join(",", viewIds));
            if (viewIds.All(M2FailingViews.Contains))
            {
                Touch("export");
                return false;
            }

            ExportOp(WriteScope.Export, Path.Combine(folder, fileName + ".pdf"));
            return !viewIds.Any(M2FailingViews.Contains);
        }

        public bool ExportM2Dwg(long viewId, string folder, string name, string? setup)
        {
            M2CheckViews(new[] { viewId });
            if (setup != null && !M2DwgSetups.Contains(setup))
            {
                throw new ToolException(M2Errors.DwgSetupNotFound(setup, M2DwgSetups));
            }

            M2ExportCalls.Add("dwg " + viewId.ToString(CultureInfo.InvariantCulture) + " " + (setup ?? "(default)"));
            if (M2FailingViews.Contains(viewId))
            {
                Touch("export");
                return false;
            }

            ExportOp(WriteScope.Export, Path.Combine(folder, name + ".dwg"));
            return true;
        }

        public bool ExportM2Ifc(string folder, string name, M2IfcVersion version, long? viewId)
        {
            if (!_inTransaction)
            {
                throw new InvalidOperationException("Xuất IFC cần Transaction đang mở (như Revit thật)");
            }

            M2ExportCalls.Add("ifc " + version + " " + (viewId?.ToString(CultureInfo.InvariantCulture) ?? "(model)"));
            ExportOp(WriteScope.ExportTemporaryTransaction, Path.Combine(folder, name + ".ifc"));
            return true;
        }

        public M2ScheduleTable ReadM2Schedule(long scheduleId, int maxRows)
        {
            Touch("ReadM2Schedule");
            if (_exportScope != WriteScope.Export)
            {
                throw new InvalidOperationException("Đọc bảng để xuất ngoài lệnh xuất");
            }

            FakeElement? schedule = Find(scheduleId);
            if (schedule == null || schedule.Category != Nc3SchedulesCategory)
            {
                return M2ScheduleTable.Unsupported(schedule?.Name ?? scheduleId.ToString(CultureInfo.InvariantCulture), "it is not a table schedule.");
            }

            if (schedule.Extra.TryGetValue("m2.unsupported", out object? why) && why is string reason)
            {
                return M2ScheduleTable.Unsupported(schedule.Name, reason);
            }

            List<string> columns;
            List<string[]> body;
            if (schedule.Extra.TryGetValue("m2.rows", out object? rows) && rows is List<string[]> given)
            {
                columns = ((string)schedule.Extra["m2.columns"]!).Split('|').ToList();
                body = given;
            }
            else
            {
                columns = schedule.Extra.TryGetValue("nc3.fields", out object? f) && f is string fields && fields.Length > 0
                    ? fields.Split('|').ToList()
                    : new List<string> { "Type", "Count" };
                body = M2GeneratedRows(schedule, columns);
            }

            var table = new List<IReadOnlyList<string>> { new[] { schedule.Name }, columns.ToArray() };
            table.AddRange(body.Take(maxRows));
            return new M2ScheduleTable(schedule.Name, table, 2, body.Count, body.Count > maxRows);
        }

        public void WriteM2Workbook(string path, IReadOnlyList<XlsxSheet> sheets)
        {
            ExportOp(WriteScope.Export, path);
            File.Delete(path);
            XlsxWriter.Write(path, sheets);
        }

        // ---------------- Phụ trợ ----------------

        /// <summary>Như Revit thật: <c>Document.Export</c> ném lỗi nếu có view không in được hay không có.</summary>
        private void M2CheckViews(IReadOnlyList<long> viewIds)
        {
            var known = new HashSet<long>(Nc3Views().Select(v => v.Id));
            if (viewIds.Count == 0 || viewIds.Any(id => !known.Contains(id) || M2Unprintable.Contains(id)) || viewIds.Distinct().Count() != viewIds.Count)
            {
                throw new InvalidOperationException("Revit giả: some of the views are not printable (exportable)");
            }
        }

        /// <summary>Dòng bảng giả từ phần tử trong kho: một dòng mỗi phần tử (Type = tên loại, Count = 1, Level = tên tầng).</summary>
        private List<string[]> M2GeneratedRows(FakeElement schedule, List<string> columns)
        {
            string category = schedule.Extra.TryGetValue("nc3.category", out object? c) && c is string name
                ? Nc3ElementCategory((Nc3ScheduleCategory)Enum.Parse(typeof(Nc3ScheduleCategory), name))
                : string.Empty;
            return Elements.Where(e => !e.IsType && e.Category == category)
                .Select(e => columns.Select(col => M2Cell(e, col)).ToArray())
                .ToList();
        }

        private string M2Cell(FakeElement element, string column)
        {
            switch (column)
            {
                case "Type":
                case "Family and Type":
                    return element.Name;
                case "Count":
                    return "1";
                case "Level":
                    return Levels.FirstOrDefault(l => l.Id == element.LevelId)?.Name ?? string.Empty;
                default:
                    return element.Params.TryGetValue(column, out FakeParam? p) && p.Value != null
                        ? Convert.ToString(p.Value, CultureInfo.InvariantCulture) ?? string.Empty
                        : string.Empty;
            }
        }
    }
}
