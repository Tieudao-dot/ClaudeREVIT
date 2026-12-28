using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Tests.NghiemThu;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Lv1
{
    /// <summary>
    /// Đợt LV1, luồng L1: nghiệm thu "nhà một tầng" và "nhà hai tầng" qua đủ đường khung chat → Claude giả (tiến trình thật) → MCP HTTP
    /// 127.0.0.1 có Bearer → hàng đợi luồng chính → cổng an toàn thật → nhật ký lệnh → Revit giả, với cao độ Z đúng. Chưa chạy trên Revit
    /// thật. Tầng giả: Level 1 = 0, Level 2 = 4000 mm; Level 3 (thêm khi cần) = 8000 mm.
    /// </summary>
    public sealed class Lv1L1NghiemThuTests
    {
        private const string Outline = "[[0,0],[10000,0],[10000,8000],[0,8000]]";

        private static void AddLevel3(NghiemThuRig rig) => rig.OnMain(r =>
        {
            r.Levels.Add(new LevelInfo(3, "Level 3", r.Mm(8000)));
            return 0;
        });

        private static List<JsonValue> Results(Turn turn, string tool) => turn.Tools.Where(t => t.Tool == tool).Select(t => t.Json).ToList();

        /// <summary>
        /// "Dựng nhà một tầng 10 × 8 m: tường 220 vẽ theo mép ngoài, cao tới tầng 2 trừ 250, sàn hạ 50 có lỗ cầu thang, bốn cột góc cùng cao":
        /// một lượt, bốn lệnh ghi (loại tường kèm hai vật liệu, tường, sàn, cột), không hỏi lại, mỗi lệnh một bước hoàn tác, Z đúng.
        /// </summary>
        [Fact]
        public async Task NhaMotTang_Tuong220_TheoMepNgoai_CaoToiTang2TruLech_SanCoLo_CotCungCao()
        {
            using (var rig = new NghiemThuRig())
            {
                string before = rig.OnMain(r => r.Fingerprint());
                Turn turn = await rig.SayAsync(
                    "Dựng nhà một tầng 10 x 8 m, tường 220 theo mép ngoài, cao tới tầng 2 trừ 250, sàn hạ 50 có lỗ cầu thang, bốn cột góc",
                    NghiemThuRig.Call(TypeMaterialTools.CreateType, "{\"kind\":\"wall\",\"name\":\"Tường 220\",\"preset\":\"wall_220\"}"),
                    NghiemThuRig.Call(ToolNames.CreateWalls, "{\"base_level\":\"Level 1\",\"wall_type\":\"AIchatREVIT – Tường 220\",\"location_line\":\"finish_exterior\","
                        + "\"top_level\":\"Level 2\",\"top_offset_mm\":-250,\"polyline\":{\"points\":" + Outline + ",\"closed\":true}}"),
                    NghiemThuRig.Call(ToolNames.CreateFloor, "{\"level\":\"Level 1\",\"offset_mm\":-50,\"boundary\":" + Outline + ",\"holes\":[[[1000,1000],[3500,1000],[3500,6000],[1000,6000]]]}"),
                    NghiemThuRig.Call(ToolNames.PlaceColumns, "{\"level\":\"Level 1\",\"column_type\":\"300 x 450mm\",\"top_level\":\"Level 2\",\"top_offset_mm\":-250,"
                        + "\"points\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":10000,\"y_mm\":0},{\"x_mm\":10000,\"y_mm\":8000},{\"x_mm\":0,\"y_mm\":8000}]}"),
                    "@say Đã dựng xong nhà một tầng.");

                Assert.All(turn.Tools, t => Assert.False(t.IsError, t.ToString()));
                JsonValue type = turn.Tool(TypeMaterialTools.CreateType).Json;
                Assert.Equal(220, type["total_thickness_mm"].AsDouble);
                JsonValue walls = turn.Tool(ToolNames.CreateWalls).Json;
                Assert.Equal(4, walls["created"].AsInt64);
                Assert.Equal("Basic Wall: AIchatREVIT – Tường 220", walls["wall_type"].AsString);
                Assert.Equal(0, walls["base_z_mm"].AsDouble);
                Assert.Equal(3750, walls["top_z_mm"].AsDouble);
                Assert.Equal("finish_exterior", walls["location_line"].AsString);
                Assert.True(walls["drawn_clockwise"].AsBoolean); // đường bao khách liệt kê ngược chiều kim đồng hồ: tường được vẽ thuận chiều để phía ngoài quay ra ngoài
                Assert.All(walls["walls"].Items, w => Assert.Equal(3750, w["height_mm"].AsDouble));
                JsonValue floor = turn.Tool(ToolNames.CreateFloor).Json;
                Assert.Equal(-50, floor["top_z_mm"].AsDouble);
                Assert.Equal(80 - 12.5, floor["area_m2"].AsDouble); // lỗ 2,5 × 5 m
                JsonValue columns = turn.Tool(ToolNames.PlaceColumns).Json;
                Assert.Equal(4, columns["created"].AsInt64);
                Assert.Equal(3750, columns["top_z_mm"].AsDouble);
                Assert.All(columns["columns"].Items, c => Assert.Equal(3750, c["height_mm"].AsDouble));

                Assert.Equal(
                    new[] { "AIchatREVIT: create_type", "AIchatREVIT: create_walls", "AIchatREVIT: create_floor", "AIchatREVIT: place_columns" },
                    turn.Committed);
                Assert.Empty(turn.Asked); // 3 + 4 + 1 + 4 = 12 phần tử, dưới ngưỡng hỏi lại
                Assert.Empty(turn.RolledBack);
                Assert.Equal(new[] { 3, 4, 1, 4 }, turn.Log.Select(e => e.ElementCount.GetValueOrDefault()).ToArray());

                // Claude đọc lại bằng lệnh đọc: tường 0 → 3750, lệch đỉnh -250; cột cùng cao.
                Turn read = await rig.SayAsync(
                    "Kiểm lại cao độ",
                    NghiemThuRig.Call(ToolNames.ListElements, "{\"category\":\"wall\"}"),
                    NghiemThuRig.Call(ToolNames.ListElements, "{\"category\":\"column\"}"),
                    "@say Cao độ đúng.");
                List<JsonValue> listed = Results(read, ToolNames.ListElements);
                Assert.All(listed[0]["elements"].Items, e =>
                {
                    Assert.Equal(0, e["z_min_mm"].AsDouble);
                    Assert.Equal(3750, e["z_max_mm"].AsDouble);
                    Assert.Equal(-250, e["top_offset_mm"].AsDouble);
                });
                Assert.All(listed[1]["elements"].Items, e => Assert.Equal(3750, e["z_max_mm"].AsDouble));
                Assert.Empty(read.Committed);

                // Bốn bước Ctrl+Z đưa mô hình về như cũ.
                Assert.Equal("AIchatREVIT: place_columns", rig.Undo());
                Assert.Equal("AIchatREVIT: create_floor", rig.Undo());
                Assert.Equal("AIchatREVIT: create_walls", rig.Undo());
                Assert.Equal("AIchatREVIT: create_type", rig.Undo());
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
                Assert.Empty(rig.Revit.WrongThreadCalls);
            }
        }

        /// <summary>
        /// "Nhà hai tầng": tường tầng 1 lên tầng 2, tường tầng 2 lên tầng 3, sàn tầng 2 có lỗ cầu thang, cầu thang từ tầng 1 lên tầng 3 có lan
        /// can và khoét sàn tầng 2; thêm một tường hai tầng liền (tầng 1 lên tầng 3). Z của từng phần đúng, cầu thang một bước hoàn tác.
        /// </summary>
        [Fact]
        public async Task NhaHaiTang_TuongTungTang_SanTang2CoLo_CauThangXuyenHaiTangKhoetSan_TuongCaoHaiTang()
        {
            using (var rig = new NghiemThuRig())
            {
                AddLevel3(rig);
                string before = rig.OnMain(r => r.Fingerprint());
                Turn turn = await rig.SayAsync(
                    "Dựng nhà hai tầng 10 x 8 m có cầu thang giữa nhà, thêm một vách cao suốt hai tầng",
                    NghiemThuRig.Call(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"top_level\":\"Level 2\",\"polyline\":{\"points\":" + Outline + ",\"closed\":true}}"),
                    NghiemThuRig.Call(ToolNames.CreateFloor, "{\"level\":\"Level 2\",\"boundary\":" + Outline + ",\"holes\":[[[2000,3000],[3500,3000],[3500,7000],[2000,7000]]]}"),
                    NghiemThuRig.Call(ToolNames.CreateWalls, "{\"level\":\"Level 2\",\"top_level\":\"Level 3\",\"polyline\":{\"points\":" + Outline + ",\"closed\":true}}"),
                    NghiemThuRig.Call(StairsTools.CreateStairs, "{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"through_levels\":[\"Level 3\"],\"start\":[2750,1500],"
                        + "\"direction_deg\":90,\"cut_floor_above\":true}"),
                    NghiemThuRig.Call(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"top_level\":\"Level 3\",\"segments\":[{\"start\":[5000,0],\"end\":[5000,8000]}]}"),
                    "@say Đã dựng xong nhà hai tầng.");

                Assert.All(turn.Tools, t => Assert.False(t.IsError, t.ToString()));
                List<JsonValue> walls = Results(turn, ToolNames.CreateWalls);
                Assert.Equal(3, walls.Count);
                Assert.Equal(4000, walls[0]["top_z_mm"].AsDouble); // tầng 1
                Assert.Equal(4000, walls[1]["base_z_mm"].AsDouble); // tầng 2 bắt đầu đúng chỗ tầng 1 kết thúc
                Assert.Equal(8000, walls[1]["top_z_mm"].AsDouble);
                Assert.Equal(8000, walls[2]["walls"][0]["height_mm"].AsDouble); // vách cao suốt hai tầng
                Assert.Equal("Level 3", walls[2]["top_level"].AsString);
                JsonValue floor = turn.Tool(ToolNames.CreateFloor).Json;
                Assert.Equal(80 - 6, floor["area_m2"].AsDouble); // lỗ 1,5 × 4 m
                Assert.Equal(4000, floor["top_z_mm"].AsDouble);
                JsonValue stairs = turn.Tool(StairsTools.CreateStairs).Json;
                Assert.Equal(1, stairs["levels_connected"].AsInt64);
                Assert.Equal(1, stairs["floors_cut"].AsInt64); // sàn tầng 2 đã dựng ở trên
                Assert.Equal(1, stairs["railings"].AsInt64);
                Assert.Equal(1, stairs["railings_added"].AsInt64);

                Assert.Equal(
                    new[] { "AIchatREVIT: create_walls", "AIchatREVIT: create_floor", "AIchatREVIT: create_walls", "AIchatREVIT: create_stairs", "AIchatREVIT: create_walls" },
                    turn.Committed);
                Assert.Equal(new[] { WriteScope.Normal, WriteScope.Normal, WriteScope.Normal, WriteScope.StairsEdit, WriteScope.Normal }, rig.OnMain(r => r.CommittedScopes.ToList()));
                Assert.Empty(turn.Asked); // 4 + 1 + 4 + 3 + 1 = 13 phần tử
                Assert.Equal(3, turn.Log.Single(e => e.Tool == StairsTools.CreateStairs).ElementCount); // cầu thang hai tầng đếm hai, cộng một sàn tầng 2 có thể bị khoét (sửa phần tử có sẵn, LV1-L2)

                // Cầu thang một bước Ctrl+Z (kể cả phần nối tầng); các bước còn lại lần lượt.
                Assert.Equal("AIchatREVIT: create_walls", rig.Undo());
                Assert.Equal("AIchatREVIT: create_stairs", rig.Undo());
                Assert.Equal(0, rig.OnMain(r => r.ElementsOf("Stairs").Count));
                Assert.Equal(0, rig.OnMain(r => r.ElementsOf("Railings").Count));
                Assert.Equal("AIchatREVIT: create_walls", rig.Undo());
                Assert.Equal("AIchatREVIT: create_floor", rig.Undo());
                Assert.Equal("AIchatREVIT: create_walls", rig.Undo());
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
                Assert.Empty(rig.Revit.WrongThreadCalls);
            }
        }

        /// <summary>Tường cao sai (đỉnh dưới chân): Claude nhận lỗi rõ, mô hình không đổi, không có bước hoàn tác nào; lệnh sau vẫn chạy.</summary>
        [Fact]
        public async Task TuongDinhDuoiChan_BaoLoiRo_KhongDoiMoHinh_VaLenhSauVanChay()
        {
            using (var rig = new NghiemThuRig())
            {
                string before = rig.OnMain(r => r.Fingerprint());
                Turn turn = await rig.SayAsync(
                    "Vẽ tường cao tới tầng 1 rồi vẽ lại cho đúng",
                    NghiemThuRig.Call(ToolNames.CreateWalls, "{\"level\":\"Level 2\",\"top_level\":\"Level 1\",\"segments\":[{\"start\":[0,0],\"end\":[5000,0]}]}"),
                    NghiemThuRig.Call(ToolNames.CreateWalls, "{\"level\":\"Level 2\",\"height_mm\":3000,\"segments\":[{\"start\":[0,0],\"end\":[5000,0]}]}"),
                    "@say Đã sửa.");
                List<ToolMemory> results = turn.Tools.Where(t => t.Tool == ToolNames.CreateWalls).ToList();
                Assert.True(results[0].IsError);
                Assert.Contains("not above the base", results[0].Text);
                Assert.Contains("Nothing was changed", results[0].Text);
                Assert.False(results[1].IsError);
                Assert.Equal(7000, results[1].Json["top_z_mm"].AsDouble);
                Assert.Equal(new[] { "AIchatREVIT: create_walls" }, turn.Committed);
                Assert.Equal("AIchatREVIT: create_walls", rig.Undo());
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
            }
        }

        /// <summary>Hơn 50 phần tử trong một lượt vẫn hỏi lại như cũ: loại tạo kèm trong lượt cũng được cộng vào.</summary>
        [Fact]
        public async Task NguongHoiLai50_VanNguyen_VoiLenhMoi()
        {
            using (var rig = new NghiemThuRig())
            {
                rig.Confirmation.Answer = false;
                string points = string.Join(",", Enumerable.Range(0, 51).Select(i => "{\"x_mm\":" + (i * 1000) + ",\"y_mm\":0}"));
                Turn turn = await rig.SayAsync(
                    "Đặt 51 cột",
                    NghiemThuRig.Call(ToolNames.PlaceColumns, "{\"level\":\"Level 1\",\"column_type\":\"300 x 450mm\",\"top_offset_mm\":-100,\"points\":[" + points + "]}"),
                    "@say Chưa đặt.");
                Assert.Single(turn.Asked);
                Assert.Equal(51, turn.Asked[0].ElementCount);
                Assert.Empty(turn.Committed);
            }
        }
    }
}
