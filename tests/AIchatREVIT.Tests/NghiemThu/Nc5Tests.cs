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
    /// Đợt nâng cấp N5: kịch bản nghiệm thu kiểm lỗi mô hình, chạy qua đủ đường khung chat → Claude giả (tiến trình thật) → MCP HTTP →
    /// hàng đợi → cổng an toàn thật → Revit giả. Kiểm lỗi chỉ đọc; sửa đi qua lệnh ghi thường (xoá vẫn hỏi).
    /// </summary>
    public sealed class Nc5Tests
    {
        /// <summary>
        /// "Kiểm lỗi mô hình tầng 1 rồi sửa các tường hở": nhà 6 × 4 m vẽ hở hai góc (20 mm và 60 mm). Claude kiểm, thấy hai khe, vẽ lại
        /// hai tường với đầu ở close_at (xoá hỏi lại, khách đồng ý), kiểm lại thì sạch.
        /// </summary>
        [Fact]
        public async Task KiemLoiTang1_RoiSuaCacTuongHo()
        {
            using (var rig = new NghiemThuRig())
            {
                Turn build = await rig.SayAsync("Vẽ nhà 6 x 4 m",
                    NghiemThuRig.Call(ToolNames.CreateWalls, Walls(new[] { 0, 0, 5980, 0 }, new[] { 6000, 0, 6000, 4000 }, new[] { 6000, 4000, 0, 4000 }, new[] { 0, 3940, 0, 0 })),
                    "@say Xong.");
                Assert.False(build.Tool(ToolNames.CreateWalls).IsError, build.ToString());
                rig.Chat.NewConversation();
                string before = rig.OnMain(r => r.Fingerprint());

                Turn check = await rig.SayAsync(
                    "Kiểm lỗi mô hình tầng 1",
                    NghiemThuRig.Call(CheckTools.CheckModel, "{\"level\":\"Level 1\"}"),
                    "@say Có 2 chỗ tường hở: 20 mm ở góc (6000, 0) và 60 mm ở góc (0, 4000). Có thể cố ý; cậu muốn tớ nối lại không?");

                Assert.Empty(check.Committed);
                Assert.Empty(check.Asked);
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
                JsonValue result = check.Tool(CheckTools.CheckModel).Json;
                List<JsonValue> gaps = result[CheckTools.WallGaps]["findings"].Items.ToList();
                Assert.Equal(2, result[CheckTools.WallGaps]["total"].AsInt64);
                Assert.Equal(new[] { 20.0, 60.0 }, gaps.Select(g => g["gap_mm"].AsDouble!.Value));
                Assert.All(gaps, g => Assert.Contains("May be intentional", g["description"].AsString));
                Assert.Equal(2, result["total_findings"].AsInt64);
                Assert.Contains(check.Log, e => e.Tool == CheckTools.CheckModel);

                // Sửa: vẽ lại hai tường với đầu ở close_at (lấy từ kết quả kiểm), một lần xoá (hỏi) và một lần vẽ.
                long south = gaps[0]["element_ids"][0].AsInt64!.Value;
                long west = gaps[1]["element_ids"][0].AsInt64!.Value;
                JsonValue southEnd = gaps[0]["close_at"];
                JsonValue westEnd = gaps[1]["close_at"];
                Turn fix = await rig.SayAsync(
                    "Nối lại các tường hở",
                    NghiemThuRig.Call(ToolNames.DeleteElements, "{\"element_ids\":[" + south + "," + west + "]}"),
                    NghiemThuRig.Call(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":" + southEnd.ToJson() + "},"
                        + "{\"start\":" + westEnd.ToJson() + ",\"end\":{\"x_mm\":0,\"y_mm\":0}}]}"),
                    NghiemThuRig.Call(CheckTools.CheckModel, "{\"level\":\"Level 1\"}"),
                    "@say Đã nối lại 2 chỗ hở; kiểm lại không còn lỗi.");

                Assert.Single(fix.Asked);
                Assert.True(fix.Asked[0].Destructive);
                Assert.Equal(new[] { ToolNames.TransactionName(ToolNames.DeleteElements), ToolNames.TransactionName(ToolNames.CreateWalls) }, fix.Committed);
                JsonValue after = fix.Tools.Last().Json;
                Assert.Equal(CheckTools.CheckModel, fix.Tools.Last().Tool);
                Assert.Equal(0, after["total_findings"].AsInt64);
                Assert.Equal(4, after["checked"]["walls"].AsInt64);
                Assert.Empty(rig.Revit.WrongThreadCalls);
            }
        }

        /// <summary>"Kiểm lỗi mô hình" trên nhà vẽ đúng (kín, có cửa, cột, phòng): không báo nhầm lỗi nào.</summary>
        [Fact]
        public async Task KiemLoi_NhaVeDung_KhongBaoNham()
        {
            using (var rig = new NghiemThuRig())
            {
                Turn build = await rig.SayAsync("Vẽ nhà hai phòng",
                    NghiemThuRig.Call(ToolNames.CreateWalls, Walls(new[] { 0, 0, 8000, 0 }, new[] { 8000, 0, 8000, 5000 }, new[] { 8000, 5000, 0, 5000 }, new[] { 0, 5000, 0, 0 },
                        new[] { 4000, 0, 4000, 5000 })),
                    NghiemThuRig.Call(ToolNames.PlaceColumns, "{\"level\":\"Level 1\",\"column_type\":\"300 x 450mm\",\"points\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":8000,\"y_mm\":0},{\"x_mm\":8000,\"y_mm\":5000},{\"x_mm\":0,\"y_mm\":5000}]}"),
                    NghiemThuRig.Call(RoomTools.CreateRooms, "{\"level\":\"Level 1\",\"rooms\":[{\"point\":{\"x_mm\":2000,\"y_mm\":2500}},{\"point\":{\"x_mm\":6000,\"y_mm\":2500}}]}"),
                    "@say Xong.");
                long partition = rig.OnMain(r => r.Elements.Last(e => e.Category == "Walls").Id);
                Turn door = await rig.SayAsync("Đặt cửa đi giữa vách",
                    NghiemThuRig.Call(ToolNames.PlaceDoorWindow, "{\"kind\":\"door\",\"type\":\"0915 x 2134mm\",\"openings\":[{\"wall_id\":" + partition + ",\"offset_mm\":2500}]}"),
                    "@say Xong.");
                Assert.All(build.Tools.Concat(door.Tools), t => Assert.False(t.IsError, t.ToString()));
                Assert.Equal(3, build.Committed.Count);
                rig.Chat.NewConversation();

                Turn turn = await rig.SayAsync("Kiểm lỗi mô hình",
                    NghiemThuRig.Call(CheckTools.CheckModel, "{}"),
                    "@say Không thấy lỗi nào.");
                JsonValue result = turn.Tool(CheckTools.CheckModel).Json;
                Assert.Equal(0, result["total_findings"].AsInt64);
                Assert.Equal(5, result["checked"]["walls"].AsInt64);
                Assert.Equal(2, result["checked"]["rooms"].AsInt64);
                Assert.Equal(1, result["checked"]["doors_and_windows"].AsInt64);
                Assert.Empty(turn.Committed);
                Assert.Empty(turn.Asked);
                Assert.Empty(rig.Revit.WrongThreadCalls);
            }
        }

        private static string Walls(params int[][] segments) =>
            "{\"level\":\"Level 1\",\"segments\":[" + string.Join(",", segments.Select(s =>
                "{\"start\":{\"x_mm\":" + s[0] + ",\"y_mm\":" + s[1] + "},\"end\":{\"x_mm\":" + s[2] + ",\"y_mm\":" + s[3] + "}}")) + "]}";
    }
}
