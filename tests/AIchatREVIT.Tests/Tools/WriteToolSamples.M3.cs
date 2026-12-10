using System;
using System.Collections.Generic;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    internal static partial class WriteToolSamples
    {
        /// <summary>
        /// Đợt nâng cấp 2, bước M3: hai lệnh tạo đúng một cầu thang (khai 1 phần tử, không khai <c>CountsExistingElements</c>). Toạ độ
        /// xa các mẫu khác; không dựa vào phần tử của bộ khác.
        /// </summary>
        [WriteToolSampleSet]
        internal static Dictionary<string, string> M3(FakeRevit revit) => new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [StairsSpiralTools.CreateSpiralStairs] = "{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"center\":{\"x_mm\":300000,\"y_mm\":0},\"radius_mm\":1500,\"start_angle_deg\":0}",
            [StairsSketchTools.CreateSketchedStairs] = "{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"width_mm\":1100,\"runs\":["
                + "[{\"x_mm\":310000,\"y_mm\":0},{\"x_mm\":310000,\"y_mm\":3000}],[{\"x_mm\":310000,\"y_mm\":3000},{\"x_mm\":313000,\"y_mm\":3000}]]}",
        };
    }
}
