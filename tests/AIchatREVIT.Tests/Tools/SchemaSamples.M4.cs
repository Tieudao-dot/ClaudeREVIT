using System;
using System.Collections.Generic;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    internal static partial class SchemaSamples
    {
        /// <summary>Đợt nâng cấp 2, bước M4: mẫu đủ khoá (qua kiểm schema, không cần chạy được).</summary>
        [SchemaSampleSet]
        internal static Dictionary<string, string> M4() => new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [CurtainWallTools.CreateCurtainWalls] = "{\"level\":\"Level 1\",\"curtain_type\":\"Storefront\",\"top_level\":\"Level 2\",\"base_offset_mm\":0,"
                + "\"segments\":[[[0,0],[6000,0]]],"
                + "\"grid\":{\"vertical_spacing_mm\":1500,\"horizontal_spacing_mm\":1750,\"mullion_type\":\"50 x 150mm\"}}",
            [ExtrusionRoofTools.CreateExtrusionRoof] = "{\"level\":\"Level 1\",\"roof_type\":\"Basic Roof: Generic - 400mm\","
                + "\"plane\":[[0,0],[6000,0]],"
                + "\"shape\":[{\"u_mm\":0,\"z_mm\":3000},{\"u_mm\":3000,\"z_mm\":5000,\"arc_through\":true},{\"u_mm\":6000,\"z_mm\":3000}],"
                + "\"extrude_from_mm\":0,\"extrude_to_mm\":10000}",
            [RoomSeparationTools.CreateRoomSeparationLines] = "{\"level\":\"Level 1\",\"lines\":[[[0,0],[0,5000]]]}",
        };
    }
}
