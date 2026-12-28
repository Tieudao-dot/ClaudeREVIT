using System;
using System.Collections.Generic;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    internal static partial class WriteToolSamples
    {
        /// <summary>Đợt LV1, luồng L1: hai lệnh mới tạo phần tử mới (vật liệu, loại); mỗi lệnh khai đúng số phần tử tạo ra.</summary>
        [WriteToolSampleSet]
        internal static Dictionary<string, string> Lv1L1(FakeRevit revit) => new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [TypeMaterialTools.CreateMaterial] = "{\"name\":\"Lv1 Sample Paint\",\"color_rgb\":[200,30,30],\"transparency_percent\":10}",
            [TypeMaterialTools.CreateType] = "{\"kind\":\"wall\",\"name\":\"Lv1 Sample Wall\",\"layers\":[{\"material\":\"Brick, Common\",\"thickness_mm\":100},"
                + "{\"material\":\"Concrete, Cast-in-Place gray\",\"thickness_mm\":140}]}",
        };
    }
}
