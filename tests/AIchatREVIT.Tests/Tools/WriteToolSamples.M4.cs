using System;
using System.Collections.Generic;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    internal static partial class WriteToolSamples
    {
        /// <summary>
        /// Đợt nâng cấp 2, bước M4: ba lệnh tạo mới (không khai <c>CountsExistingElements</c>): tường kính 6 m × 3 m chia 1 500 × 1 500 có
        /// đố (1 tường + 4 đường lưới + 10 đố = 15), mái đùn (mặt phẳng + mái = 2), hai đường phân phòng (2 + mặt phẳng vẽ = 3). Toạ độ xa
        /// các mẫu khác; mặt bằng của Level 1 cho đường phân phòng dựng bằng kho (tên riêng của M4).
        /// </summary>
        [WriteToolSampleSet]
        internal static Dictionary<string, string> M4(FakeRevit revit)
        {
            revit.Nc3AddView(Nc3ViewKind.FloorPlan, "M4 sample plan", 1);
            return new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [CurtainWallTools.CreateCurtainWalls] = "{\"level\":\"Level 1\",\"curtain_type\":\"Curtain Wall: Storefront\",\"height_mm\":3000,"
                    + "\"segments\":[[[400000,0],[406000,0]]],"
                    + "\"grid\":{\"vertical_spacing_mm\":1500,\"horizontal_spacing_mm\":1500,\"mullion_type\":\"Rectangular Mullion: 50 x 150mm\"}}",
                [ExtrusionRoofTools.CreateExtrusionRoof] = "{\"level\":\"Level 1\",\"plane\":[[410000,0],[416000,0]],"
                    + "\"shape\":[{\"u_mm\":0,\"z_mm\":3000},{\"u_mm\":3000,\"z_mm\":5000,\"arc_through\":true},{\"u_mm\":6000,\"z_mm\":3000}],"
                    + "\"extrude_from_mm\":0,\"extrude_to_mm\":10000}",
                [RoomSeparationTools.CreateRoomSeparationLines] = "{\"level\":\"Level 1\",\"lines\":[[[420000,0],[420000,5000]],"
                    + "[[420000,5000],[424000,5000]]]}",
            };
        }
    }
}
