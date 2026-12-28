using System;
using System.Collections.Generic;
using AIchatREVIT.Tests.Tools.VsB2;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools.VsA6
{
    /// <summary>Mẫu tham số hợp lệ của các lệnh ghi A6 (gói shop).</summary>
    internal static class ShopTakeoffSamples
    {
        [PackWriteSampleSet]
        internal static Dictionary<string, string> VsA6(FakeRevit revit)
        {
            FakeElement wall = revit.AddWall(new XY(-60000, 0), new XY(-57000, 0));
            FakeElement plan = revit.Nc3AddView(Nc3ViewKind.FloorPlan, "A6 Sample Plan", revit.Levels[0].Id);
            return new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [ShopNumberingTools.NumberByRule] = "{\"element_ids\":[" + wall.Id + "],\"prefix\":\"W\"}",
                [ShopScheduleTools.CreateTakeoffSchedule] = "{\"category\":\"walls\",\"name\":\"A6 Sample Takeoff\",\"columns\":[{\"field\":\"Mark\"},{\"field\":\"Count\"}]}",
                [ShopSheetTools.PlaceOnSheet] = "{\"number\":\"A6-S1\",\"name\":\"Sample\",\"items\":[{\"view_id\":" + plan.Id + "}]}",
            };
        }
    }
}
