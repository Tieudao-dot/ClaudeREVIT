using System;
using System.Collections.Generic;
using AIchatREVIT.Tests.Tools.VsB2;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools.VsA5
{
    /// <summary>Mẫu tham số hợp lệ của các lệnh ghi A5 (gói shop); mỗi mẫu tự dựng view và phần tử của mình.</summary>
    internal static class ShopViewSamples
    {
        [PackWriteSampleSet]
        internal static Dictionary<string, string> VsA5(FakeRevit revit)
        {
            FakeElement plan = revit.Nc3AddView(Nc3ViewKind.FloorPlan, "A5 Sample Plan", revit.Levels[0].Id);
            revit.Nc4AddGrid("A5-A", new XY(-40000, -1000), new XY(-40000, 9000));
            revit.Nc4AddGrid("A5-B", new XY(-34000, -1000), new XY(-34000, 9000));
            FakeElement floor = revit.AddElement("Floors", "Floor", revit.Levels[0].Id);
            floor.Boundary.AddRange(new[] { new XY(revit.Mm(-40000), 0), new XY(revit.Mm(-34000), 0), new XY(revit.Mm(-34000), revit.Mm(6000)) });
            return new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [ShopViewTools.SetViewSettings] = "{\"view_id\":" + plan.Id + ",\"scale\":50,\"detail_level\":\"fine\"}",
                [ShopViewTools.ManageViewTemplates] = "{\"action\":\"create\",\"view_id\":" + plan.Id + ",\"name\":\"A5 Sample Template\"}",
                [ShopViewTools.SetViewVisibility] = "{\"view_id\":" + plan.Id + ",\"hide\":[\"furniture\"],\"hide_ids\":[" + floor.Id + "]}",
                [ShopAnnotateTools.CreateTextNotes] = "{\"view_id\":" + plan.Id + ",\"notes\":[{\"text\":\"Ghi chú mẫu\",\"at\":[0,0]}]}",
                [ShopAnnotateTools.CreateSpotElevations] = "{\"view_id\":" + plan.Id + ",\"targets\":[{\"element_id\":" + floor.Id + ",\"at\":[-37000,2000]}]}",
                [ShopAnnotateTools.CreateDetailItems] = "{\"view_id\":" + plan.Id + ",\"lines\":[{\"from\":[0,0],\"to\":[1000,0]}]}",
                [ShopDimensionTools.AutoDimensionPlan] = "{\"view_id\":" + plan.Id + ",\"sides\":[\"bottom\"],\"strings\":[\"grids\"]}",
            };
        }
    }
}
