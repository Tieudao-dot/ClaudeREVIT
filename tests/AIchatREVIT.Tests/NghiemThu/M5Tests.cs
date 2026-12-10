using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Tests.Tools;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.NghiemThu
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M5 (đặt family gắn chủ, thư viện family): hai kịch bản nghiệm thu của kế hoạch, chạy qua đủ đường khung
    /// chat → Claude giả (tiến trình thật) → MCP HTTP 127.0.0.1 → hàng đợi luồng chính → cổng an toàn thật → nhật ký lệnh → Revit giả.
    /// Thư viện family giả dựng lúc chạy trong thư mục tạm (không có file family thật của Autodesk).
    /// </summary>
    public sealed class M5Tests
    {
        /// <summary>"Đặt tủ treo bếp dọc tường 12345 cao 1 500": bốn tủ trên mặt trong của tường, một bước hoàn tác.</summary>
        [Fact]
        public async Task DatTuTreoBep_DocTuong12345_Cao1500()
        {
            using (var rig = new NghiemThuRig())
            {
                rig.OnMain(r =>
                {
                    FakeElement wall = r.AddWall(new XY(0, 0), new XY(3600, 0));
                    wall.Id = 12345;
                    r.AddType(TypeKind.Family, "M_Upper Cabinet-Single Door", "900mm", "Casework").Placement = PlacementKind.Hosted;
                    return wall;
                });
                string before = rig.OnMain(r => r.Fingerprint());
                string cabinets = string.Join(",", Enumerable.Range(0, 4).Select(i => "{\"host_id\":12345,\"along_mm\":" + (450 + (i * 900)) + ",\"elevation_mm\":1500,\"side\":\"interior\"}"));

                Turn turn = await rig.SayAsync(
                    "Đặt tủ treo bếp dọc tường 12345 cao 1 500",
                    NghiemThuRig.Call(HostedFamilyTools.PlaceHostedFamilies, "{\"family_type\":\"M_Upper Cabinet-Single Door: 900mm\",\"instances\":[" + cabinets + "]}"),
                    "@say Đã đặt 4 tủ treo trên tường 12345, cao 1500 mm.");

                JsonValue result = turn.Tool(HostedFamilyTools.PlaceHostedFamilies).Json;
                Assert.Equal(4, result["created"].AsInt64);
                Assert.Equal(new double?[] { 450, 1350, 2250, 3150 }, result["instances"].Items.Select(i => i["along_mm"].AsDouble));
                Assert.All(result["instances"].Items, i => Assert.Equal(1500, i["elevation_mm"].AsDouble));
                Assert.All(result["instances"].Items, i => Assert.Equal(12345, i["host_id"].AsInt64));
                Assert.All(result["instances"].Items, i => Assert.Equal("interior", i["side"].AsString));
                Assert.Equal(new[] { ToolNames.TransactionName(HostedFamilyTools.PlaceHostedFamilies) }, turn.Committed);
                Assert.Empty(turn.Asked);
                Assert.Contains(turn.Log, e => e.Tool == HostedFamilyTools.PlaceHostedFamilies && e.ElementCount == 4);
                Assert.Equal(4, rig.OnMain(r => r.Elements.Count(e => e.HostId == 12345)));

                Assert.Equal(ToolNames.TransactionName(HostedFamilyTools.PlaceHostedFamilies), rig.Undo());
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
                Assert.Empty(rig.Revit.WrongThreadCalls);
            }
        }

        /// <summary>
        /// "Tìm và nạp bàn ăn tròn từ thư viện rồi đặt giữa phòng 101": tìm trong thư viện, nạp một loại (một bước hoàn tác), đọc vị
        /// trí phòng, đặt bàn theo tầng (một bước nữa). Hai Ctrl+Z trả mô hình về như trước.
        /// </summary>
        [Fact]
        public async Task TimVaNapBanAnTron_RoiDatGiuaPhong101()
        {
            using (var library = new M5Library())
            using (var rig = new NghiemThuRig())
            {
                library.Add("Furniture/Tables/M_Table-Dining Round w Chairs.rfa", types: "0915mm Diameter|1220mm Diameter");
                library.Add("Furniture/Tables/M_Table-Coffee.rfa");
                rig.OnMain(r =>
                {
                    library.On(r);
                    return r.Nc1AddRoom(1, new XY(5000, 4000), "Phòng ăn", "101");
                });
                string before = rig.OnMain(r => r.Fingerprint());
                const string Rfa = "Furniture/Tables/M_Table-Dining Round w Chairs.rfa";

                Turn turn = await rig.SayAsync(
                    "Tìm và nạp bàn ăn tròn từ thư viện rồi đặt giữa phòng 101",
                    NghiemThuRig.Call(LibraryFamilyTools.FindLibraryFamilies, "{\"name_contains\":\"Round\",\"folder_contains\":\"Tables\"}"),
                    NghiemThuRig.Call(LibraryFamilyTools.LoadFamily, "{\"library\":\"Metric Library\",\"rfa\":\"" + Rfa + "\",\"types\":[\"1220mm Diameter\"]}"),
                    NghiemThuRig.Call(RoomTools.ListRooms, "{\"level\":\"Level 1\"}"),
                    NghiemThuRig.Call(ToolNames.PlaceFamilyInstance,
                        "{\"family_type\":\"M_Table-Dining Round w Chairs: 1220mm Diameter\",\"level\":\"Level 1\",\"instances\":[{\"x_mm\":5000,\"y_mm\":4000}]}"),
                    "@say Đã nạp bàn ăn tròn 1220 và đặt giữa phòng 101.");

                JsonValue found = turn.Tool(LibraryFamilyTools.FindLibraryFamilies).Json;
                Assert.Equal(Rfa, Assert.Single(found["families"].Items)["rfa"].AsString);
                JsonValue loaded = turn.Tool(LibraryFamilyTools.LoadFamily).Json;
                Assert.Equal(new[] { "M_Table-Dining Round w Chairs: 1220mm Diameter" }, loaded["types"].Items.Select(t => t.AsString));
                Assert.Equal("place_family_instance", loaded["place_with"].AsString);
                JsonValue room = turn.Tool(RoomTools.ListRooms).Json["rooms"].Items.Single(r => r["number"].AsString == "101");
                Assert.Equal(5000, room["location"]["x_mm"].AsDouble);
                Assert.Equal(4000, room["location"]["y_mm"].AsDouble);
                Assert.False(turn.Tool(ToolNames.PlaceFamilyInstance).IsError, turn.Tool(ToolNames.PlaceFamilyInstance).Text);
                Assert.Equal(new[] { ToolNames.TransactionName(LibraryFamilyTools.LoadFamily), ToolNames.TransactionName(ToolNames.PlaceFamilyInstance) }, turn.Committed);
                Assert.Empty(turn.Asked);
                Assert.Contains(turn.Log, e => e.Tool == LibraryFamilyTools.LoadFamily && e.ElementCount == 2);
                Assert.Equal(1, rig.OnMain(r => r.Elements.Count(e => !e.IsType && e.Name == "M_Table-Dining Round w Chairs: 1220mm Diameter")));

                Assert.Equal(ToolNames.TransactionName(ToolNames.PlaceFamilyInstance), rig.Undo());
                Assert.Equal(ToolNames.TransactionName(LibraryFamilyTools.LoadFamily), rig.Undo());
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
                rig.OnMain(r =>
                {
                    r.M5SyncTypes();
                    return 0;
                });
                Assert.DoesNotContain(rig.OnMain(r => r.Types.ToList()), t => t.FamilyName == "M_Table-Dining Round w Chairs");
                Assert.Empty(rig.Revit.WrongThreadCalls);
            }
        }
    }
}
