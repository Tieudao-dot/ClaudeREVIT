using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Tests.Tools;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.NghiemThu
{
    /// <summary>
    /// Đợt nâng cấp N1: kịch bản nghiệm thu xoay, lật đối xứng, lỗ mở, phòng kèm diện tích, chạy qua đủ đường khung chat →
    /// Claude giả (tiến trình thật) → MCP HTTP → hàng đợi → cổng an toàn thật → Revit giả.
    /// </summary>
    public sealed class Nc1Tests
    {
        private const string Grid5x4 = "{\"rectangular\":{\"x_spacings_mm\":[6000,6000,6000,6000],\"y_spacings_mm\":[6000,6000,6000]}}";

        /// <summary>"Xoay cột ở C3 góc 45 độ": Claude tìm cột ở giao trục C-3 rồi xoay quanh chính nó; một Ctrl+Z trả lại.</summary>
        [Fact]
        public async Task XoayCotC3_45Do()
        {
            using (var rig = new NghiemThuRig())
            {
                await rig.SayAsync("Vẽ lưới trục 5x4 cách 6m và đặt cột ở mọi giao điểm",
                    NghiemThuRig.Call(ToolNames.CreateGrids, Grid5x4), NghiemThuRig.Call(ToolNames.PlaceColumns, GridColumns()), "@say Xong.");
                rig.Chat.NewConversation();
                long c3 = rig.OnMain(r => r.Elements.Single(e => e.Category == "Structural Columns" && e.Start.X == r.Mm(12000) && e.Start.Y == r.Mm(12000)).Id);
                string before = rig.OnMain(r => r.Fingerprint());

                Turn turn = await rig.SayAsync(
                    "Xoay cột ở C3 góc 45 độ",
                    NghiemThuRig.Call(ToolNames.ListElements, "{\"category\":\"column\"}"),
                    NghiemThuRig.Call(TransformTools.RotateElements, "{\"element_ids\":[" + c3 + "],\"angle_deg\":45}"),
                    "@say Đã xoay cột C3 45 độ quanh tâm của cột.");

                JsonValue rotated = turn.Tool(TransformTools.RotateElements).Json;
                Assert.Equal(1, rotated["rotated"].AsInt64);
                Assert.StartsWith("default", rotated["center_source"].AsString);
                Assert.Equal(12000, rotated["center"]["x_mm"].AsDouble!.Value, 1);
                Assert.Equal(12000, rotated["center"]["y_mm"].AsDouble!.Value, 1);
                Assert.Equal(new[] { ToolNames.TransactionName(TransformTools.RotateElements) }, turn.Committed);
                Assert.Empty(turn.Asked);
                Assert.Equal(FakeUnits.Angle * 45, rig.OnMain(r => (double)r.Elements.Single(e => e.Id == c3).Extra["nc1.rotation"]!), 9);
                Assert.Equal(rig.OnMain(r => r.Mm(12000)), rig.OnMain(r => r.Elements.Single(e => e.Id == c3).Start.X), 9);

                Assert.Equal(ToolNames.TransactionName(TransformTools.RotateElements), rig.Undo());
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
                Assert.Empty(rig.Revit.WrongThreadCalls);
            }
        }

        /// <summary>"Lật đối xứng 3 phòng tầng 1 qua trục 3, giữ bản gốc": bản lật nằm bên kia trục, diện tích giữ nguyên, bản gốc còn nguyên.</summary>
        [Fact]
        public async Task LatDoiXung3Phong_QuaTruc3_GiuBanGoc()
        {
            using (var rig = new NghiemThuRig())
            {
                // Ba phòng 3 × 6 m nằm từ x = 0 tới 9000, trục 3 ở x = 12000.
                await rig.SayAsync("Vẽ lưới trục và ba phòng",
                    NghiemThuRig.Call(ToolNames.CreateGrids, Grid5x4),
                    NghiemThuRig.Call(ToolNames.CreateWalls, ThreeRoomWalls()),
                    NghiemThuRig.Call(RoomTools.CreateRooms, "{\"level\":\"Level 1\",\"rooms\":[{\"point\":{\"x_mm\":1500,\"y_mm\":3000},\"name\":\"Ngủ 1\"},"
                        + "{\"point\":{\"x_mm\":4500,\"y_mm\":3000},\"name\":\"Ngủ 2\"},{\"point\":{\"x_mm\":7500,\"y_mm\":3000},\"name\":\"Ngủ 3\"}]}"),
                    "@say Xong.");
                rig.Chat.NewConversation();
                List<long> rooms = rig.OnMain(r => r.Elements.Where(e => e.Category == FakeRevit.Nc1RoomCategory).Select(e => e.Id).ToList());
                List<long> walls = rig.OnMain(r => r.Elements.Where(e => e.Category == "Walls").Select(e => e.Id).ToList());
                Assert.Equal(3, rooms.Count);
                string ids = string.Join(",", walls.Concat(rooms));

                Turn turn = await rig.SayAsync(
                    "Lật đối xứng 3 phòng tầng 1 qua trục 3, giữ bản gốc",
                    NghiemThuRig.Call(RoomTools.ListRooms, "{\"level\":\"Level 1\"}"),
                    NghiemThuRig.Call(ToolNames.ListElements, "{\"category\":\"wall\",\"level\":\"Level 1\"}"),
                    NghiemThuRig.Call(TransformTools.MirrorElements, "{\"element_ids\":[" + ids + "],\"axis_grid\":\"3\"}"),
                    NghiemThuRig.Call(RoomTools.ListRooms, "{\"level\":\"Level 1\"}"),
                    "@say Đã lật 3 phòng qua trục 3, bản gốc giữ nguyên.");

                Assert.Equal(rooms, turn.Tools[0].Json["rooms"].Items.Select(r => r["id"].AsInt64!.Value));
                JsonValue mirrored = turn.Tool(TransformTools.MirrorElements).Json;
                Assert.True(mirrored["kept_original"].AsBoolean);
                Assert.Equal("3", mirrored["axis_grid"].AsString);
                Assert.Equal(walls.Count + 3, mirrored["created"].AsInt64);
                Assert.Equal(new[] { ToolNames.TransactionName(TransformTools.MirrorElements) }, turn.Committed);
                Assert.Empty(turn.Asked);

                JsonValue after = turn.Tools[3].Json;
                Assert.Equal(6, after["total"].AsInt64);
                Assert.Equal(6, after["enclosed"].AsInt64);
                List<JsonValue> copies = after["rooms"].Items.Where(r => !rooms.Contains(r["id"].AsInt64!.Value)).ToList();
                Assert.Equal(new[] { 22500.0, 19500.0, 16500.0 }, copies.Select(r => r["location"]["x_mm"].AsDouble!.Value).OrderByDescending(x => x).Select(x => System.Math.Round(x)));
                Assert.All(copies, r => Assert.Equal(18, r["area_m2"].AsDouble));
                Assert.All(rooms, id => Assert.Contains(after["rooms"].Items, r => r["id"].AsInt64 == id));
                Assert.Empty(rig.Revit.WrongThreadCalls);
            }
        }

        /// <summary>"Mở lỗ thang máy 2 × 2 m xuyên từ Level 1 tới Level 3": một lỗ shaft, diện tích 4 m², một Ctrl+Z.</summary>
        [Fact]
        public async Task MoLoThangMay_2x2m_TuLevel1ToiLevel3()
        {
            using (var rig = new NghiemThuRig())
            {
                await rig.SayAsync("Thêm Level 3 ở cao độ 8 m", NghiemThuRig.Call(ToolNames.CreateLevel, "{\"levels\":[{\"elevation_mm\":8000,\"name\":\"Level 3\"}]}"), "@say Xong.");
                string before = rig.OnMain(r => r.Fingerprint());

                Turn turn = await rig.SayAsync(
                    "Mở lỗ thang máy 2 × 2 m xuyên từ Level 1 tới Level 3, góc dưới trái ở (6000, 6000)",
                    NghiemThuRig.Call(ToolNames.ListLevels, "{}"),
                    NghiemThuRig.Call(OpeningTools.CreateOpenings, "{\"openings\":[{\"kind\":\"shaft\",\"base_level\":\"Level 1\",\"top_level\":\"Level 3\",\"boundary\":["
                        + "{\"x_mm\":6000,\"y_mm\":6000},{\"x_mm\":8000,\"y_mm\":6000},{\"x_mm\":8000,\"y_mm\":8000},{\"x_mm\":6000,\"y_mm\":8000}]}]}"),
                    "@say Đã mở lỗ thang máy 2 × 2 m từ Level 1 tới Level 3.");

                JsonValue opening = turn.Tool(OpeningTools.CreateOpenings).Json["openings"][0];
                Assert.Equal("shaft", opening["kind"].AsString);
                Assert.Equal(4, opening["outline_area_m2"].AsDouble);
                Assert.Contains("Level 1", opening["levels"].AsString);
                Assert.Contains("Level 3", opening["levels"].AsString);
                Assert.Equal(new[] { ToolNames.TransactionName(OpeningTools.CreateOpenings) }, turn.Committed);
                Assert.Equal(1, rig.OnMain(r => r.Elements.Count(e => e.Category == "Shaft Openings")));

                Assert.Equal(ToolNames.TransactionName(OpeningTools.CreateOpenings), rig.Undo());
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
            }
        }

        /// <summary>
        /// "Tạo phòng cho mọi vùng kín ở Level 1 rồi báo diện tích": lần đầu Claude lỡ đặt một điểm ở vùng hở, cả lệnh bị từ chối
        /// (Đ7) và mô hình không đổi; Claude bỏ điểm đó, gọi lại và báo diện tích từng phòng.
        /// </summary>
        [Fact]
        public async Task TaoPhongChoMoiVungKin_Level1_BaoDienTich()
        {
            using (var rig = new NghiemThuRig())
            {
                await rig.SayAsync("Vẽ ba phòng và một góc hở", NghiemThuRig.Call(ToolNames.CreateWalls, ThreeRoomWalls()),
                    NghiemThuRig.Call(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"segments\":[{\"start\":{\"x_mm\":20000,\"y_mm\":0},\"end\":{\"x_mm\":25000,\"y_mm\":0}},"
                        + "{\"start\":{\"x_mm\":25000,\"y_mm\":0},\"end\":{\"x_mm\":25000,\"y_mm\":5000}}]}"),
                    "@say Xong.");
                string before = rig.OnMain(r => r.Fingerprint());

                const string ClosedPoints = "{\"point\":{\"x_mm\":1500,\"y_mm\":3000}},{\"point\":{\"x_mm\":4500,\"y_mm\":3000}},{\"point\":{\"x_mm\":7500,\"y_mm\":3000}}";
                Turn turn = await rig.SayAsync(
                    "Tạo phòng cho mọi vùng kín ở Level 1 rồi báo diện tích",
                    NghiemThuRig.Call(ToolNames.ListElements, "{\"category\":\"wall\",\"level\":\"Level 1\"}"),
                    NghiemThuRig.Call(RoomTools.CreateRooms, "{\"level\":\"Level 1\",\"rooms\":[" + ClosedPoints + ",{\"point\":{\"x_mm\":22500,\"y_mm\":2500}}]}"),
                    NghiemThuRig.Call(RoomTools.CreateRooms, "{\"level\":\"Level 1\",\"rooms\":[" + ClosedPoints + "]}"),
                    "@say Đã tạo 3 phòng, mỗi phòng 18 m², tổng 54 m². Góc ở (22500, 2500) chưa kín nên không tạo phòng.");

                Assert.True(turn.Tools[1].IsError);
                Assert.Contains("rooms[3].point", turn.Tools[1].Text);
                Assert.Contains("nothing was changed", turn.Tools[1].Text);
                JsonValue created = turn.Tools[2].Json;
                Assert.Equal(3, created["created"].AsInt64);
                Assert.Equal(54, created["total_area_m2"].AsDouble);
                Assert.All(created["rooms"].Items, r => Assert.Equal(18, r["area_m2"].AsDouble));
                Assert.Equal(new[] { ToolNames.TransactionName(RoomTools.CreateRooms) }, turn.Committed);
                Assert.Equal(new[] { ToolNames.TransactionName(RoomTools.CreateRooms) }, turn.RolledBack);
                Assert.Contains("54 m²", turn.Answer.Text);

                Assert.Equal(ToolNames.TransactionName(RoomTools.CreateRooms), rig.Undo());
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
            }
        }

        private static string GridColumns()
        {
            IEnumerable<string> points = from x in Enumerable.Range(0, 5) from y in Enumerable.Range(0, 4) select "{\"x_mm\":" + (x * 6000) + ",\"y_mm\":" + (y * 6000) + "}";
            return "{\"level\":\"Level 1\",\"column_type\":\"300 x 450mm\",\"points\":[" + string.Join(",", points) + "]}";
        }

        /// <summary>Ba phòng 3 × 6 m liền nhau: khung 9 × 6 m và hai vách ngăn.</summary>
        private static string ThreeRoomWalls()
        {
            int[][] segments =
            {
                new[] { 0, 0, 9000, 0 }, new[] { 9000, 0, 9000, 6000 }, new[] { 9000, 6000, 0, 6000 }, new[] { 0, 6000, 0, 0 },
                new[] { 3000, 0, 3000, 6000 }, new[] { 6000, 0, 6000, 6000 },
            };
            return "{\"level\":\"Level 1\",\"segments\":[" + string.Join(",", segments.Select(s =>
                "{\"start\":{\"x_mm\":" + s[0] + ",\"y_mm\":" + s[1] + "},\"end\":{\"x_mm\":" + s[2] + ",\"y_mm\":" + s[3] + "}}")) + "]}";
        }
    }
}
