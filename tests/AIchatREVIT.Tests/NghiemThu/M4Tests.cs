using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Tests.Tools;
using AIchatREVIT.Tests.Tools.M4;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.NghiemThu
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M4 (tường kính có lưới và đố, mái đùn, đường phân phòng): ba kịch bản nghiệm thu của kế hoạch, chạy qua
    /// đủ đường khung chat → Claude giả (tiến trình thật) → MCP HTTP 127.0.0.1 → hàng đợi luồng chính → cổng an toàn thật → nhật ký
    /// lệnh → Revit giả.
    /// </summary>
    public sealed class M4Tests
    {
        /// <summary>
        /// "Dựng mặt tiền kính dài 12 m cao 7 m chia ô 1 500 × 1 750 có đố": 1 tường + 10 đường lưới + 52 đố = 63 phần tử, quá ngưỡng
        /// 50 nên Revit hỏi lại trước; khách đồng ý thì một bước hoàn tác.
        /// </summary>
        [Fact]
        public async Task DungMatTienKinh_12x7m_ChiaO1500x1750_CoDo()
        {
            using (var rig = new NghiemThuRig())
            {
                string before = rig.OnMain(r => r.Fingerprint());

                Turn turn = await rig.SayAsync(
                    "Dựng mặt tiền kính dài 12 m cao 7 m chia ô 1 500 × 1 750 có đố",
                    NghiemThuRig.Call(CurtainWallTools.CreateCurtainWalls, M4CurtainWallTests.Facade),
                    "@say Đã dựng mặt tiền kính 8 × 4 ô, 52 đố.");

                JsonValue wall = turn.Tool(CurtainWallTools.CreateCurtainWalls).Json["walls"][0];
                Assert.Equal(12000, wall["length_mm"].AsDouble);
                Assert.Equal(7000, wall["height_mm"].AsDouble);
                Assert.Equal(32, wall["cells"].AsInt64);
                Assert.Equal(52, wall["mullions"].AsInt64);
                Assert.Equal(1500, wall["cell_width_mm"].AsDouble);
                Assert.Equal(1750, wall["cell_height_mm"].AsDouble);

                WriteIntent asked = Assert.Single(turn.Asked);
                Assert.Equal(63, asked.ElementCount);
                Assert.Equal("Vẽ 1 tường kính, 10 đường lưới, 52 đố.", asked.Summary);
                Assert.Equal(new[] { ToolNames.TransactionName(CurtainWallTools.CreateCurtainWalls) }, turn.Committed);
                Assert.Contains(turn.Log, e => e.Tool == CurtainWallTools.CreateCurtainWalls && e.ElementCount == 63);
                Assert.Equal(63, rig.OnMain(r => r.ElementsOf("Walls").Count() + r.ElementsOf("Curtain Grids").Count() + r.ElementsOf("Curtain Wall Mullions").Count()));

                Assert.Equal(ToolNames.TransactionName(CurtainWallTools.CreateCurtainWalls), rig.Undo());
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
                Assert.Empty(rig.Revit.WrongThreadCalls);
            }
        }

        /// <summary>"Lợp mái vòm cung cao 2 m trên hiên rộng 6 m dài 10 m": một mái đùn theo cung, kèm mặt phẳng tham chiếu, một bước hoàn tác.</summary>
        [Fact]
        public async Task LopMaiVomCung_Cao2m_TrenHienRong6m_Dai10m()
        {
            using (var rig = new NghiemThuRig())
            {
                string before = rig.OnMain(r => r.Fingerprint());

                Turn turn = await rig.SayAsync(
                    "Lợp mái vòm cung cao 2 m trên hiên rộng 6 m dài 10 m",
                    NghiemThuRig.Call(ExtrusionRoofTools.CreateExtrusionRoof, M4ExtrusionRoofTests.Barrel),
                    "@say Đã lợp mái vòm; giữ mặt phẳng tham chiếu AIchatREVIT roof 1, đừng xoá.");

                JsonValue result = turn.Tool(ExtrusionRoofTools.CreateExtrusionRoof).Json;
                Assert.Equal(5000, result["top_z_mm"].AsDouble);
                Assert.Equal(6000, result["profile_width_mm"].AsDouble);
                Assert.Equal(10000, result["extrusion_length_mm"].AsDouble);
                Assert.Equal("AIchatREVIT roof 1", result["reference_plane"].AsString);
                Assert.True(rig.OnMain(r => r.M4LastRoof!.Profile.Single().IsArc));
                Assert.Empty(turn.Asked);
                Assert.Equal(new[] { ToolNames.TransactionName(ExtrusionRoofTools.CreateExtrusionRoof) }, turn.Committed);
                Assert.Contains(turn.Log, e => e.Tool == ExtrusionRoofTools.CreateExtrusionRoof && e.ElementCount == 2);

                Assert.Equal(ToolNames.TransactionName(ExtrusionRoofTools.CreateExtrusionRoof), rig.Undo());
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
            }
        }

        /// <summary>
        /// "Chia phòng khách bếp bằng đường phân phòng rồi tạo hai phòng": tường bao 8 × 5 m, một đường phân phòng ở x = 5000, rồi hai
        /// phòng 25 m² và 15 m². Mỗi lệnh một bước hoàn tác; hoàn tác cả ba trả mô hình như cũ.
        /// </summary>
        [Fact]
        public async Task ChiaPhongKhachBep_BangDuongPhanPhong_RoiTaoHaiPhong()
        {
            using (var rig = new NghiemThuRig())
            {
                rig.OnMain(r => r.Nc3AddView(Nc3ViewKind.FloorPlan, "Level 1", 1));
                string before = rig.OnMain(r => r.Fingerprint());

                Turn turn = await rig.SayAsync(
                    "Vẽ tường bao 8 × 5 m, chia phòng khách bếp bằng đường phân phòng ở x = 5000 rồi tạo hai phòng",
                    NghiemThuRig.Call(ToolNames.CreateWalls, M4RoomSeparationTests.Box),
                    NghiemThuRig.Call(RoomSeparationTools.CreateRoomSeparationLines, "{\"level\":\"Level 1\",\"lines\":[[[5000,0],[5000,5000]]]}"),
                    NghiemThuRig.Call(RoomTools.CreateRooms, "{\"level\":\"Level 1\",\"rooms\":[{\"point\":{\"x_mm\":2500,\"y_mm\":2500},\"name\":\"Khách\"},"
                        + "{\"point\":{\"x_mm\":6500,\"y_mm\":2500},\"name\":\"Bếp\"}]}"),
                    "@say Đã chia phòng khách 25 m² và bếp 15 m².");

                JsonValue separation = turn.Tool(RoomSeparationTools.CreateRoomSeparationLines).Json;
                Assert.Empty(separation["rooms_changed"].Items); // chưa có phòng nào
                Assert.Equal(new double[] { 15, 25 }, separation["new_areas_without_room"].Items.Select(a => a["area_m2"].AsDouble!.Value).OrderBy(a => a));

                JsonValue rooms = turn.Tool(RoomTools.CreateRooms).Json["rooms"];
                Assert.Equal(new double[] { 25, 15 }, rooms.Items.Select(r => r["area_m2"].AsDouble!.Value));
                Assert.Equal(new[] { "Khách", "Bếp" }, rooms.Items.Select(r => r["name"].AsString));
                Assert.Empty(turn.Asked);
                Assert.Equal(
                    new[] { ToolNames.CreateWalls, RoomSeparationTools.CreateRoomSeparationLines, RoomTools.CreateRooms }.Select(ToolNames.TransactionName),
                    turn.Committed);
                Assert.Equal(1, rig.OnMain(r => r.ElementsOf(FakeRevit.M4RoomSeparationCategory).Count()));

                Assert.Equal(ToolNames.TransactionName(RoomTools.CreateRooms), rig.Undo());
                Assert.Equal(ToolNames.TransactionName(RoomSeparationTools.CreateRoomSeparationLines), rig.Undo());
                Assert.Equal(ToolNames.TransactionName(ToolNames.CreateWalls), rig.Undo());
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
            }
        }
    }
}
