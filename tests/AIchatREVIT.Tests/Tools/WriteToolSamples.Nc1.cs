using System;
using System.Collections.Generic;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    internal static partial class WriteToolSamples
    {
        /// <summary>
        /// Đợt nâng cấp N1: mẫu của bốn lệnh ghi. Phần tử dựng ở vùng xa gốc toạ độ (x từ 300 m) để không lẫn với phần tử của bộ mẫu
        /// khác; vùng kín cho phòng là một ô 6 × 5 m bốn tường riêng. Xoay đếm phần tử đã có; mirror giữ bản gốc, lỗ mở và phòng đếm
        /// phần tử mới.
        /// </summary>
        [WriteToolSampleSet(CountsExistingElements = new[] { TransformTools.RotateElements })]
        internal static Dictionary<string, string> Nc1(FakeRevit revit)
        {
            FakeElement rotated = revit.AddWall(new XY(300000, 0), new XY(306000, 0));
            FakeElement mirrored = revit.AddWall(new XY(310000, 0), new XY(316000, 0));
            FakeElement cut = revit.AddWall(new XY(320000, 0), new XY(326000, 0));
            FakeElement floor = revit.AddElement("Floors", "Floor: Generic 150mm", 1);
            floor.Boundary = new List<XY> { P(revit, 330000, 0), P(revit, 340000, 0), P(revit, 340000, 10000), P(revit, 330000, 10000) };
            revit.AddWall(new XY(350000, 0), new XY(356000, 0));
            revit.AddWall(new XY(356000, 0), new XY(356000, 5000));
            revit.AddWall(new XY(356000, 5000), new XY(350000, 5000));
            revit.AddWall(new XY(350000, 5000), new XY(350000, 0));
            return new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [TransformTools.RotateElements] = "{\"element_ids\":[" + rotated.Id + "],\"angle_deg\":90}",
                [TransformTools.MirrorElements] = "{\"element_ids\":[" + mirrored.Id + "],\"axis\":{\"start\":{\"x_mm\":318000,\"y_mm\":0},\"end\":{\"x_mm\":318000,\"y_mm\":1000}}}",
                [OpeningTools.CreateOpenings] = "{\"openings\":["
                    + "{\"kind\":\"shaft\",\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"boundary\":[{\"x_mm\":360000,\"y_mm\":0},{\"x_mm\":362000,\"y_mm\":0},{\"x_mm\":362000,\"y_mm\":2000},{\"x_mm\":360000,\"y_mm\":2000}]},"
                    + "{\"kind\":\"floor\",\"host_id\":" + floor.Id + ",\"boundary\":[{\"x_mm\":331000,\"y_mm\":1000},{\"x_mm\":332000,\"y_mm\":1000},{\"x_mm\":332000,\"y_mm\":2000},{\"x_mm\":331000,\"y_mm\":2000}]},"
                    + "{\"kind\":\"wall\",\"wall_id\":" + cut.Id + ",\"offset_mm\":3000,\"width_mm\":1000,\"height_mm\":1200,\"sill_mm\":900}]}",
                [RoomTools.CreateRooms] = "{\"level\":\"Level 1\",\"rooms\":[{\"point\":{\"x_mm\":353000,\"y_mm\":2500},\"name\":\"Office\",\"number\":\"N1-101\"}]}",
            };
        }

        private static XY P(FakeRevit revit, double xMm, double yMm) => new XY(revit.Mm(xMm), revit.Mm(yMm));
    }
}
