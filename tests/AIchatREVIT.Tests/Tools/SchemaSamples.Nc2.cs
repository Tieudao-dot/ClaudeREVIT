using System;
using System.Collections.Generic;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    internal static partial class SchemaSamples
    {
        /// <summary>Đợt nâng cấp N2: mẫu đủ khoá (qua kiểm schema, không cần chạy được).</summary>
        [SchemaSampleSet]
        internal static Dictionary<string, string> Nc2() => new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [BeamTools.CreateBeams] = "{\"level\":\"Level 2\",\"beam_type\":\"300 x 600mm\",\"z_offset_mm\":-100,"
                + "\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":6000,\"y_mm\":0}}]}",
            [RoofTools.CreateRoof] = "{\"level\":\"Level 2\",\"roof_type\":\"Generic - 400mm\",\"boundary\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":10000,\"y_mm\":0},"
                + "{\"x_mm\":10000,\"y_mm\":8000}],\"slope_deg\":30,\"edge_slopes_deg\":[30,0,30],\"overhang_mm\":600,\"base_offset_mm\":0}",
            [StairsTools.CreateStairs] = "{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"start\":{\"x_mm\":2000,\"y_mm\":3000},\"direction_deg\":90,"
                + "\"end\":{\"x_mm\":2000,\"y_mm\":8250},\"width_mm\":1200,\"stairs_type\":\"Assembled Stair: 190mm max riser 250mm going\"}",
        };
    }
}
