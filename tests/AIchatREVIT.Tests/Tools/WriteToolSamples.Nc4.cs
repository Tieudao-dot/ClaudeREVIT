using System;
using System.Collections.Generic;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>Đợt nâng cấp N4: mẫu tham số hợp lệ của hai lệnh ghi (kích thước, tag).</summary>
    internal static partial class WriteToolSamples
    {
        /// <summary>
        /// Mẫu ghi của N4. Bộ này tự dựng view mặt bằng, hai trục và một cửa của riêng nó (tên riêng, không dựa vào phần tử của bộ khác);
        /// hai lệnh đều khai đúng số phần tử tạo ra (đường kích thước, tag) nên không khai ở <c>CountsExistingElements</c>.
        /// </summary>
        [WriteToolSampleSet]
        internal static Dictionary<string, string> Nc4(FakeRevit revit)
        {
            FakeElement plan = revit.Nc3AddView(Nc3ViewKind.FloorPlan, "Nc4 Sample Plan", revit.Levels[0].Id);
            revit.Nc4AddGrid("N4-A", new XY(-20000, -1000), new XY(-20000, 9000));
            revit.Nc4AddGrid("N4-B", new XY(-14000, -1000), new XY(-14000, 9000));
            FakeElement wall = revit.AddWall(new XY(-20000, 12000), new XY(-14000, 12000));
            FakeElement door = revit.AddElement("Doors", "M_Single-Flush: 0915 x 2134mm", wall.LevelId, new XY(revit.Mm(-17000), revit.Mm(12000)), hostId: wall.Id);
            return new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [AnnotationTools.CreateDimensions] = "{\"view_id\":" + plan.Id + ",\"dimensions\":[{\"grids\":[\"N4-A\",\"N4-B\"]}]}",
                [AnnotationTools.TagElements] = "{\"view_id\":" + plan.Id + ",\"element_ids\":[" + door.Id + "]}",
            };
        }
    }
}
