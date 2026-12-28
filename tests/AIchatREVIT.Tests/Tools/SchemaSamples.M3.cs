using System;
using System.Collections.Generic;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    internal static partial class SchemaSamples
    {
        /// <summary>Đợt nâng cấp 2, bước M3: mẫu đủ khoá (qua kiểm schema, không cần chạy được).</summary>
        [SchemaSampleSet]
        internal static Dictionary<string, string> M3() => new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [StairsSpiralTools.CreateSpiralStairs] = "{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"center\":{\"x_mm\":5000,\"y_mm\":5000},\"radius_mm\":1000,"
                + "\"start_angle_deg\":0,\"clockwise\":true,\"width_mm\":900,\"stairs_type\":\"Assembled Stair: 190mm max riser 250mm going\"}",
            [StairsSketchTools.CreateSketchedStairs] = "{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"width_mm\":1100,\"stairs_type\":\"Assembled Stair: 190mm max riser 250mm going\","
                + "\"runs\":[[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":2000,\"y_mm\":2000,\"arc_through\":true},{\"x_mm\":4000,\"y_mm\":0}]]}",
        };
    }
}
