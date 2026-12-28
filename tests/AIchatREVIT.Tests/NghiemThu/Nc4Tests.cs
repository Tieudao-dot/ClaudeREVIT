using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Tests.Tools;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.NghiemThu
{
    /// <summary>
    /// Đợt nâng cấp N4 (kích thước, tag): hai kịch bản nghiệm thu của kế hoạch, nối tiếp trên một mô hình, qua đủ đường khung chat →
    /// Claude giả (tiến trình thật) → MCP HTTP → hàng đợi → cổng an toàn thật → Revit giả.
    /// </summary>
    public sealed class Nc4Tests
    {
        [Fact]
        public async Task KichThuocTruc_RoiTagCuaVaPhong_NoiTiepTrenMotMoHinh()
        {
            using (var rig = new NghiemThuRig())
            {
                rig.OnMain(r =>
                {
                    r.Nc3SeedTemplateViews();
                    return 0;
                });

                // Mô hình ban đầu: lưới trục 1–5 (cách 6 m) và A–E (cách 4,5 m), tường bao và một tường giữa, 3 cửa đi, 2 phòng.
                Turn setup = await rig.SayAsync(
                    "Vẽ lưới trục 5x5, tường bao, tường giữa theo trục 3",
                    NghiemThuRig.Call(ToolNames.CreateGrids, "{\"rectangular\":{\"x_spacings_mm\":[6000,6000,6000,6000],\"y_spacings_mm\":[4500,4500,4500,4500]}}"),
                    NghiemThuRig.Call(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":24000,\"y_mm\":0}},"
                        + "{\"start\":{\"x_mm\":24000,\"y_mm\":0},\"end\":{\"x_mm\":24000,\"y_mm\":18000}},{\"start\":{\"x_mm\":24000,\"y_mm\":18000},\"end\":{\"x_mm\":0,\"y_mm\":18000}},"
                        + "{\"start\":{\"x_mm\":0,\"y_mm\":18000},\"end\":{\"x_mm\":0,\"y_mm\":0}},{\"start\":{\"x_mm\":12000,\"y_mm\":0},\"end\":{\"x_mm\":12000,\"y_mm\":18000}}]}"),
                    "@say Xong phần dựng.");
                Assert.Equal(2, setup.Committed.Count);
                long southWall = rig.OnMain(r => r.ElementsOf("Walls").First().Id);
                await rig.SayAsync(
                    "Đặt 3 cửa đi trên tường phía nam và hai phòng",
                    NghiemThuRig.Call(ToolNames.PlaceDoorWindow, "{\"kind\":\"door\",\"type\":\"0915 x 2134mm\",\"openings\":[{\"wall_id\":" + southWall + ",\"offset_mm\":3000},"
                        + "{\"wall_id\":" + southWall + ",\"offset_mm\":9000},{\"wall_id\":" + southWall + ",\"offset_mm\":15000}]}"),
                    NghiemThuRig.Call(RoomTools.CreateRooms, "{\"level\":\"Level 1\",\"rooms\":[{\"point\":{\"x_mm\":6000,\"y_mm\":9000},\"name\":\"Phòng khách\",\"number\":\"101\"},"
                        + "{\"point\":{\"x_mm\":18000,\"y_mm\":9000},\"name\":\"Phòng ngủ\",\"number\":\"102\"}]}"),
                    "@say Đã đặt cửa và phòng.");

                // 1. "Ghi kích thước trục A–E và 1–5 ở mặt bằng tầng 1": Claude đọc lưới trục và view, ghi hai dãy trong một bước hoàn tác.
                Turn dims = await rig.SayAsync(
                    "Ghi kích thước trục A–E và 1–5 ở mặt bằng tầng 1",
                    NghiemThuRig.Call(ToolNames.ListElements, "{\"category\":\"grid\"}"),
                    NghiemThuRig.Call(ViewTools.ListViews, "{\"kind\":\"floor_plan\",\"name_contains\":\"Level 1\"}"),
                    NghiemThuRig.Call(AnnotationTools.CreateDimensions, "{\"view\":\"Level 1\",\"dimensions\":[{\"grids\":[\"A\",\"B\",\"C\",\"D\",\"E\"]},"
                        + "{\"grids\":[\"1\",\"2\",\"3\",\"4\",\"5\"]}]}"),
                    "@say Đã ghi kích thước hai phương.");
                JsonValue gridNames = dims.Tool(ToolNames.ListElements).Json["elements"];
                Assert.Equal(10, gridNames.Count);
                JsonValue made = dims.Tool(AnnotationTools.CreateDimensions).Json;
                Assert.Equal(2, made["created"].AsInt64);
                Assert.Equal(new[] { 4500.0, 4500, 4500, 4500 }, made["dimensions"][0]["segments_mm"].Items.Select(v => v.AsDouble!.Value));
                Assert.Equal(18000, made["dimensions"][0]["total_mm"].AsDouble);
                Assert.Equal(new[] { 6000.0, 6000, 6000, 6000 }, made["dimensions"][1]["segments_mm"].Items.Select(v => v.AsDouble!.Value));
                Assert.Equal(24000, made["dimensions"][1]["total_mm"].AsDouble);
                Assert.Equal(new[] { "AIchatREVIT: create_dimensions" }, dims.Committed);
                Assert.Empty(dims.Asked);
                Assert.Equal(2, rig.OnMain(r => r.Nc4Dimensions().Count));

                // Thêm kích thước tường giữa: tim tường tới tim tường bao trục 1 và 5.
                long[] verticalWalls = rig.OnMain(r => r.ElementsOf("Walls").Where(w => w.Start.X == w.End.X).OrderBy(w => w.Start.X).Select(w => w.Id).ToArray());
                Turn walls = await rig.SayAsync(
                    "Ghi kích thước tim tường theo phương ngang",
                    NghiemThuRig.Call(AnnotationTools.CreateDimensions, "{\"dimensions\":[{\"wall_ids\":[" + string.Join(",", verticalWalls) + "]}]}"),
                    "@say Đã ghi kích thước tim tường.");
                Assert.Equal(new[] { 12000.0, 12000 }, walls.Tool(AnnotationTools.CreateDimensions).Json["dimensions"][0]["segments_mm"].Items.Select(v => v.AsDouble!.Value));

                // 2. "Tag mọi cửa và mọi phòng ở mặt bằng tầng 1": 3 cửa + 2 phòng, một bước hoàn tác.
                Turn tags = await rig.SayAsync(
                    "Tag mọi cửa và mọi phòng ở mặt bằng tầng 1",
                    NghiemThuRig.Call(AnnotationTools.TagElements, "{\"view\":\"Level 1\",\"categories\":[\"doors\",\"rooms\"]}"),
                    "@say Đã gắn tag 3 cửa và 2 phòng.");
                JsonValue tagged = tags.Tool(AnnotationTools.TagElements).Json;
                Assert.Equal(5, tagged["created"].AsInt64);
                Assert.Equal(new[] { "Phòng khách 101", "Phòng ngủ 102" },
                    tagged["tags"].Items.Where(t => t["category"].AsString == "room").Select(t => t["text"].AsString).OrderBy(s => s));
                Assert.Equal(3, tagged["tags"].Items.Count(t => t["category"].AsString == "door"));
                Assert.Equal(new[] { "AIchatREVIT: tag_elements" }, tags.Committed);
                Assert.Empty(tags.Asked);

                // Hỏi lại: không gắn trùng.
                Turn again = await rig.SayAsync(
                    "Tag lại các cửa",
                    NghiemThuRig.Call(AnnotationTools.TagElements, "{\"categories\":[\"doors\"]}"),
                    "@say Cửa đã có tag.");
                Assert.Equal(0, again.Tool(AnnotationTools.TagElements).Json["created"].AsInt64);
                Assert.Equal(3, again.Tool(AnnotationTools.TagElements).Json["already_tagged"].Count);
                Assert.Empty(again.Committed);

                // Ctrl+Z bỏ lệnh tag (cả 5 tag), kích thước còn nguyên.
                rig.Undo();
                Assert.Equal(0, rig.OnMain(r => r.Nc4Tags().Count));
                Assert.Equal(3, rig.OnMain(r => r.Nc4Dimensions().Count));
            }
        }

        [Fact]
        public async Task KichThuocTuongNhieuLop_RevitDoKhac_KhongVeGi()
        {
            using (var rig = new NghiemThuRig())
            {
                rig.OnMain(r =>
                {
                    r.Nc3SeedTemplateViews();
                    FakeElement a = r.AddWall(new XY(0, 0), new XY(0, 6000));
                    FakeElement b = r.AddWall(new XY(5000, 0), new XY(5000, 6000));
                    b.Extra["nc4.measureOff"] = true;
                    return 0;
                });
                long[] ids = rig.OnMain(r => r.ElementsOf("Walls").Select(w => w.Id).ToArray());
                string before = rig.OnMain(r => r.Fingerprint());

                Turn turn = await rig.SayAsync(
                    "Ghi kích thước mặt tường",
                    NghiemThuRig.Call(AnnotationTools.CreateDimensions, "{\"dimensions\":[{\"wall_ids\":[" + ids[0] + "," + ids[1] + "],\"measure\":\"faces\"}]}"),
                    "@say-last");
                Assert.True(turn.Tool(AnnotationTools.CreateDimensions).IsError);
                Assert.Contains("rolled back", turn.Tool(AnnotationTools.CreateDimensions).Text);
                Assert.Empty(turn.Committed);
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
            }
        }
    }
}
