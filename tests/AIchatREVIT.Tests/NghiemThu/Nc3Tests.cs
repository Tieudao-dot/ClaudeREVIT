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
    /// Đợt nâng cấp N3 (view, sheet, bảng thống kê): bốn kịch bản nghiệm thu của kế hoạch, nối tiếp trên một mô hình, qua đủ
    /// đường khung chat → Claude giả (tiến trình thật) → MCP HTTP → hàng đợi → cổng an toàn thật → Revit giả.
    /// </summary>
    public sealed class Nc3Tests
    {
        [Fact]
        public async Task MatBang_MatCat_Sheet_BangThongKe_NoiTiepTrenMotMoHinh()
        {
            using (var rig = new NghiemThuRig())
            {
                rig.OnMain(r =>
                {
                    r.Nc3SeedTemplateViews();
                    return 0;
                });

                // Mô hình ban đầu: tầng 3 mới (chưa có mặt bằng), lưới trục 3 × 3 cách 6 m, 4 tường và 3 cửa đi.
                Turn setup = await rig.SayAsync(
                    "Thêm tầng 3 cao 8 m, vẽ lưới trục 3x3 cách 6 m, tường bao và 3 cửa",
                    NghiemThuRig.Call(ToolNames.CreateLevel, "{\"levels\":[{\"elevation_mm\":8000,\"name\":\"Level 3\"}],\"create_plan_views\":false}"),
                    NghiemThuRig.Call(ToolNames.CreateGrids, "{\"rectangular\":{\"x_spacings_mm\":[6000,6000],\"y_spacings_mm\":[6000,6000]}}"),
                    NghiemThuRig.Call(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":12000,\"y_mm\":0}},"
                        + "{\"start\":{\"x_mm\":12000,\"y_mm\":0},\"end\":{\"x_mm\":12000,\"y_mm\":12000}},{\"start\":{\"x_mm\":12000,\"y_mm\":12000},\"end\":{\"x_mm\":0,\"y_mm\":12000}},"
                        + "{\"start\":{\"x_mm\":0,\"y_mm\":12000},\"end\":{\"x_mm\":0,\"y_mm\":0}}]}"),
                    "@say Xong phần dựng.");
                Assert.Equal(3, setup.Committed.Count);
                long southWall = rig.OnMain(r => r.Elements.First(e => e.Category == "Walls").Id);
                await rig.SayAsync(
                    "Đặt 3 cửa đi trên tường phía nam",
                    NghiemThuRig.Call(ToolNames.PlaceDoorWindow, "{\"kind\":\"door\",\"type\":\"0915 x 2134mm\",\"openings\":[{\"wall_id\":" + southWall + ",\"offset_mm\":2000},"
                        + "{\"wall_id\":" + southWall + ",\"offset_mm\":6000},{\"wall_id\":" + southWall + ",\"offset_mm\":10000}]}"),
                    "@say Đã đặt 3 cửa.");

                // 1. "Tạo mặt bằng cho mọi tầng chưa có": Claude đọc tầng và mặt bằng có sẵn, chỉ tạo cho tầng 3.
                Turn plans = await rig.SayAsync(
                    "Tạo mặt bằng cho mọi tầng chưa có",
                    NghiemThuRig.Call(ToolNames.ListLevels, "{}"),
                    NghiemThuRig.Call(ViewTools.ListViews, "{\"kind\":\"floor_plan\"}"),
                    NghiemThuRig.Call(ViewTools.CreateViews, "{\"views\":[{\"kind\":\"floor_plan\",\"level\":\"Level 3\"}]}"),
                    "@say Đã tạo mặt bằng Level 3.");
                JsonValue existing = plans.Tool(ViewTools.ListViews).Json;
                Assert.Equal(new[] { "Level 1", "Level 2" }, existing["views"].Items.Select(v => v["level"].AsString));
                JsonValue created = plans.Tool(ViewTools.CreateViews).Json["views"][0];
                Assert.Equal("Level 3", created["name"].AsString);
                Assert.Equal("Level 3", created["level"].AsString);
                Assert.False(created["note"].HasValue);
                Assert.Equal(new[] { "AIchatREVIT: create_views" }, plans.Committed);
                Assert.Empty(plans.Asked);
                Assert.Equal(3, rig.OnMain(r => r.GetNc3Views().Count(v => v.Kind == Nc3ViewKind.FloorPlan)));

                // 2. "Cắt một mặt cắt dọc qua trục 2": Claude đọc lưới trục, cắt theo trục 2 (x = 6000) suốt chiều dài công trình.
                Turn section = await rig.SayAsync(
                    "Cắt một mặt cắt dọc qua trục 2",
                    NghiemThuRig.Call(ToolNames.ListElements, "{\"category\":\"grid\"}"),
                    NghiemThuRig.Call(ViewTools.CreateViews, "{\"views\":[{\"kind\":\"section\",\"name\":\"Mặt cắt trục 2\",\"start\":{\"x_mm\":6000,\"y_mm\":-1500},"
                        + "\"end\":{\"x_mm\":6000,\"y_mm\":13500}}]}"),
                    "@say Đã cắt mặt cắt qua trục 2.");
                Assert.Contains("2", section.Tool(ToolNames.ListElements).Json["elements"].Items.Select(e => e["name"].AsString));
                JsonValue cut = section.Tool(ViewTools.CreateViews).Json["views"][0];
                Assert.Equal("Mặt cắt trục 2", cut["name"].AsString);
                Assert.Equal("section", cut["kind"].AsString);
                Assert.Equal(15000, cut["width_mm"].AsDouble);
                Assert.Equal(-ToolDefaults.SectionMarginMm, cut["bottom_elevation_mm"].AsDouble);
                Assert.Equal(8000 + ToolDefaults.SectionMarginMm, cut["top_elevation_mm"].AsDouble); // phủ hết ba tầng
                Assert.Equal(-1, cut["looking_toward"]["x"].AsDouble);
                Assert.Equal(new[] { "AIchatREVIT: create_views" }, section.Committed);
                FakeElement sectionView = rig.OnMain(r => r.Nc3Views().Single(v => v.Name == "Mặt cắt trục 2").Clone());
                Assert.Equal(rig.Revit.Mm(6000), sectionView.Start.X);
                Assert.Equal(rig.Revit.Mm(6000), sectionView.End.X);

                // 3. "Tạo sheet A101 đặt mặt bằng tầng 1".
                long plan1 = existing["views"][0]["id"].AsInt64!.Value;
                Turn sheet = await rig.SayAsync(
                    "Tạo sheet A101 đặt mặt bằng tầng 1",
                    NghiemThuRig.Call(ViewTools.ListViews, "{\"kind\":\"floor_plan\",\"name_contains\":\"Level 1\"}"),
                    NghiemThuRig.Call(SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"A101\",\"name\":\"Mặt bằng tầng 1\",\"view_ids\":[" + plan1 + "]}]}"),
                    "@say Đã tạo sheet A101.");
                Assert.Equal(plan1, sheet.Tool(ViewTools.ListViews).Json["views"][0]["id"].AsInt64);
                JsonValue a101 = sheet.Tool(SheetTools.CreateSheets).Json["sheets"][0];
                Assert.Equal("A101", a101["number"].AsString);
                Assert.Equal("A1 metric: A1", a101["title_block"].AsString);
                Assert.Equal(true, a101["views_fit"].AsBoolean);
                Assert.Equal(plan1, a101["viewports"][0]["view_id"].AsInt64);
                Assert.Equal(new[] { "AIchatREVIT: create_sheets" }, sheet.Committed);
                List<Nc3SheetRef> on = rig.OnMain(r => r.GetNc3Views().Single(v => v.Id == plan1).OnSheets.ToList());
                Assert.Equal("A101", Assert.Single(on).Number);

                // 4. "Lập bảng thống kê cửa gồm loại, rộng, cao, số lượng": Claude đoán tên cột tiếng Việt, lỗi liệt kê tên thật,
                // Claude gọi lại đúng tên; lần lỗi không để lại gì.
                Turn schedule = await rig.SayAsync(
                    "Lập bảng thống kê cửa gồm loại, rộng, cao, số lượng",
                    NghiemThuRig.Call(ScheduleTools.CreateSchedule, "{\"category\":\"doors\",\"fields\":[\"Loại\",\"Rộng\",\"Cao\",\"Số lượng\"]}"),
                    NghiemThuRig.Call(ScheduleTools.CreateSchedule, "{\"category\":\"doors\",\"fields\":[\"Type\",\"Width\",\"Height\",\"Count\"],\"sort_by\":\"Type\"}"),
                    "@say Đã lập bảng thống kê cửa.");
                Assert.True(schedule.Tools[0].IsError);
                Assert.Contains("\"Loại\" is not a schedulable field of Doors", schedule.Tools[0].Text);
                Assert.Contains("\"Width\"", schedule.Tools[0].Text);
                JsonValue table = JsonParser.Parse(schedule.Tools[1].Text);
                Assert.False(schedule.Tools[1].IsError);
                Assert.Equal("Door Schedule", table["name"].AsString);
                Assert.Equal(new[] { "Type", "Width", "Height", "Count" }, table["fields"].Items.Select(f => f.AsString));
                Assert.Equal(3, table["element_count"].AsInt64);
                Assert.Equal(new[] { "AIchatREVIT: create_schedule" }, schedule.RolledBack);
                Assert.Equal(new[] { "AIchatREVIT: create_schedule" }, schedule.Committed);
                Assert.Equal(1, rig.OnMain(r => r.GetNc3Views().Count(v => v.Kind == Nc3ViewKind.Schedule)));

                // Mỗi yêu cầu là một bước Ctrl+Z: bỏ bảng thống kê rồi bỏ sheet, mặt bằng vẫn còn nhưng không còn nằm trên sheet.
                Assert.Equal("AIchatREVIT: create_schedule", rig.Undo());
                Assert.Equal("AIchatREVIT: create_sheets", rig.Undo());
                Assert.Empty(rig.OnMain(r => r.GetNc3Views().Single(v => v.Id == plan1).OnSheets.ToList()));
                Assert.Equal(0, rig.OnMain(r => r.GetNc3Views().Count(v => v.Kind == Nc3ViewKind.Sheet || v.Kind == Nc3ViewKind.Schedule)));
                Assert.Empty(rig.Revit.WrongThreadCalls);
            }
        }
    }
}
