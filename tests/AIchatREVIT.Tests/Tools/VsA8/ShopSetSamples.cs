using System;
using System.Collections.Generic;
using AIchatREVIT.Tests.Tools.VsB2;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools.VsA8
{
    /// <summary>Mẫu tham số hợp lệ của các lệnh ghi A8 (gói shop); mỗi mẫu tự dựng tờ và view của mình.</summary>
    internal static class ShopSetSamples
    {
        [PackWriteSampleSet]
        internal static Dictionary<string, string> VsA8(FakeRevit revit)
        {
            FakeElement sheet = revit.Nc3AddSheet("A8-01", "A8 Sample");
            FakeElement plan = revit.Nc3AddView(Nc3ViewKind.FloorPlan, "A8 Sample Plan", revit.Levels[0].Id);
            revit.Nc3PlaceOnSheet(plan, sheet);
            return new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [ShopRevisionTools.CreateRevisions] = "{\"description\":\"Góp ý tư vấn\",\"sheets\":[\"A8-01\"],\"clouds\":[{\"view_id\":" + plan.Id
                    + ",\"box\":[[0,0],[2000,1000]],\"note\":\"Dời cửa\"}]}",
                [ExportShopSetTools.ExportShopSet] = "{\"format\":\"pdf\",\"sheets\":[\"A8-01\"]}",
            };
        }
    }
}
