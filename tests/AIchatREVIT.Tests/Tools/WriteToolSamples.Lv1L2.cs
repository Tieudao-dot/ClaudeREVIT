using System;
using System.Collections.Generic;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    internal static partial class WriteToolSamples
    {
        /// <summary>
        /// Đợt LV1, luồng L2: mẫu của ba lệnh ghi mới. Phần tử dựng ở vùng xa gốc (x từ 400 m và 500 m, y từ 50 m) để không lẫn
        /// với bộ mẫu khác: hai phòng kề nhau (tường chung ở x = 404 000) cho cửa theo phòng và trần; <c>create_room_layout</c> dựng hai phòng
        /// mới (5 tường + 2 sàn + 2 phòng = 9 phần tử). Nâng cấp <c>place_door_window</c> và <c>create_rooms</c> nằm ở mẫu cũ của hai lệnh đó.
        /// </summary>
        [WriteToolSampleSet]
        internal static Dictionary<string, string> Lv1L2(FakeRevit revit)
        {
            revit.AddWall(new XY(400000, 50000), new XY(408000, 50000));
            revit.AddWall(new XY(408000, 50000), new XY(408000, 54000));
            revit.AddWall(new XY(408000, 54000), new XY(400000, 54000));
            revit.AddWall(new XY(400000, 54000), new XY(400000, 50000));
            revit.AddWall(new XY(404000, 50000), new XY(404000, 54000));
            revit.Nc1AddRoom(1, new XY(402000, 52000), "Lv1L2 Sample A", "L2-A");
            revit.Nc1AddRoom(1, new XY(406000, 52000), "Lv1L2 Sample B", "L2-B");
            return new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [RoomLayoutTools.CreateRoomLayout] = "{\"level\":\"Level 1\",\"floors\":true,\"rooms\":["
                    + "{\"name\":\"Lv1L2 New A\",\"x_mm\":500000,\"y_mm\":50000,\"w_mm\":3000,\"h_mm\":4000},"
                    + "{\"name\":\"Lv1L2 New B\",\"x_mm\":503200,\"y_mm\":50000,\"w_mm\":3000,\"h_mm\":4000}]}",
                [OpeningsByRoomTools.PlaceOpeningsByRoom] = "{\"level\":\"Level 1\",\"items\":[{\"kind\":\"door\",\"type\":\"M_Single-Flush: 0915 x 2134mm\","
                    + "\"room\":\"Lv1L2 Sample A\",\"wall\":\"between:Lv1L2 Sample B\",\"swing_into\":\"Lv1L2 Sample B\"}]}",
                [CeilingTools.CreateCeiling] = "{\"level\":\"Level 1\",\"rooms\":[\"Lv1L2 Sample A\"]}",
            };
        }
    }
}
