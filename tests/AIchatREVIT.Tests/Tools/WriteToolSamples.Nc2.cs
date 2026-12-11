using System;
using System.Collections.Generic;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    internal static partial class WriteToolSamples
    {
        /// <summary>
        /// Đợt nâng cấp N2: ba lệnh đều tạo phần tử mới (không khai <c>CountsExistingElements</c>): dầm khai số dầm, mái và cầu thang
        /// khai 1. Mẫu không dựa vào phần tử của bộ khác; toạ độ xa các mẫu cũ.
        /// </summary>
        [WriteToolSampleSet]
        internal static Dictionary<string, string> Nc2(FakeRevit revit) => new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [BeamTools.CreateBeams] = "{\"level\":\"Level 2\",\"beam_type\":\"300 x 600mm\",\"segments\":[{\"start\":{\"x_mm\":200000,\"y_mm\":0},\"end\":{\"x_mm\":206000,\"y_mm\":0}},"
                + "{\"start\":{\"x_mm\":206000,\"y_mm\":0},\"end\":{\"x_mm\":206000,\"y_mm\":6000}}]}",
            [RoofTools.CreateRoof] = "{\"level\":\"Level 2\",\"boundary\":[{\"x_mm\":200000,\"y_mm\":0},{\"x_mm\":210000,\"y_mm\":0},{\"x_mm\":210000,\"y_mm\":8000},"
                + "{\"x_mm\":200000,\"y_mm\":8000}],\"slope_deg\":30,\"overhang_mm\":600}",
            [StairsTools.CreateStairs] = "{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"start\":{\"x_mm\":220000,\"y_mm\":0},\"direction_deg\":90,\"railings\":false}", // railings=false: lan can bù (đợt LV1) là phần phụ, không tính vào số phần tử tạo ra
        };
    }
}
