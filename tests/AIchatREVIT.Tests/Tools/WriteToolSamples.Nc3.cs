using System;
using System.Collections.Generic;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>Đợt nâng cấp N3: mẫu tham số hợp lệ của ba lệnh ghi (view, sheet, bảng thống kê).</summary>
    internal static partial class WriteToolSamples
    {
        /// <summary>
        /// Mẫu ghi của N3. Bộ này tự dựng view nó đặt lên sheet (không dựa vào phần tử của bộ khác); ba lệnh đều đếm đúng số phần
        /// tử tạo ra (view, sheet + khung view, bảng thống kê) nên không khai ở <c>CountsExistingElements</c>.
        /// </summary>
        [WriteToolSampleSet]
        internal static Dictionary<string, string> Nc3(FakeRevit revit)
        {
            FakeElement drafting = revit.Nc3AddView(Nc3ViewKind.Drafting, "Nc3 Sample Detail");
            return new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [ViewTools.CreateViews] = "{\"views\":[{\"kind\":\"floor_plan\",\"level\":\"Level 1\",\"name\":\"Nc3 Sample Plan\"},"
                    + "{\"kind\":\"section\",\"start\":{\"x_mm\":0,\"y_mm\":-1000},\"end\":{\"x_mm\":6000,\"y_mm\":-1000}},{\"kind\":\"3d\",\"level\":\"Level 1\"}]}",
                [SheetTools.CreateSheets] = "{\"sheets\":[{\"number\":\"N3-901\",\"name\":\"Nc3 Sample Sheet\",\"view_ids\":[" + drafting.Id + "]}]}",
                [ScheduleTools.CreateSchedule] = "{\"category\":\"doors\",\"fields\":[\"Type\",\"Width\",\"Height\",\"Count\"],\"sort_by\":\"Type\"}",
            };
        }
    }
}
