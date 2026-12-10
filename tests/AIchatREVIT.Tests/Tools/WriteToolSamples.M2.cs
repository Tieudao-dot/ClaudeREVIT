using System;
using System.Collections.Generic;
using System.Globalization;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>Đợt nâng cấp 2, bước M2: mẫu tham số hợp lệ của ba lệnh xuất (PDF / DWG, IFC, Excel).</summary>
    internal static partial class WriteToolSamples
    {
        /// <summary>
        /// Mẫu xuất của M2: dưới ngưỡng hỏi (1 mục; IFC luôn hỏi nhưng bộ chạy mẫu trả lời Có). Bộ này tự dựng sheet, view 3D và bảng
        /// thống kê nó xuất (không dựa vào phần tử của bộ khác). Lệnh xuất khai 0 phần tử, không đổi mô hình, có file trong
        /// <see cref="FakeRevit.ExportedFiles"/> (nhánh <c>export_…</c> của <c>Nc0KiemLaiTests</c>).
        /// </summary>
        [WriteToolSampleSet]
        internal static Dictionary<string, string> M2(FakeRevit revit)
        {
            revit.Nc3AddSheet("M2-901", "M2 Sample Sheet");
            FakeElement view3d = revit.Nc3AddView(Nc3ViewKind.ThreeD, "M2 Sample 3D");
            FakeElement schedule = revit.Nc3AddSchedule("M2 Sample Schedule", Nc3ScheduleCategory.Doors);
            return new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [ExportSheetTools.ExportSheets] = "{\"format\":\"pdf\",\"sheets\":[\"M2-901\"]}",
                [ExportIfcTools.ExportIfc] = "{\"view\":\"" + view3d.Id.ToString(CultureInfo.InvariantCulture) + "\"}",
                [ExportScheduleTools.ExportSchedules] = "{\"schedules\":[\"" + schedule.Id.ToString(CultureInfo.InvariantCulture) + "\"]}",
            };
        }
    }
}
