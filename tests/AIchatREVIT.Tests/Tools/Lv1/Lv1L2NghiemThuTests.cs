using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Json;
using AIchatREVIT.Tests.NghiemThu;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Lv1
{
    /// <summary>
    /// Đợt LV1, luồng L2: nghiệm thu "nhà phố 5 x 20 m" qua đủ đường khung chat → Claude giả (tiến trình thật) → MCP HTTP 127.0.0.1 có Bearer →
    /// hàng đợi luồng chính → cổng an toàn thật có thẻ trong khung chat → nhật ký lệnh → Revit giả: danh sách phòng → <c>create_room_layout</c>
    /// (thẻ kế hoạch hiện đúng một lần) → cửa theo phòng → trần → đọc lại phòng. Chưa chạy trên Revit thật.
    /// </summary>
    public sealed class Lv1L2NghiemThuTests
    {
        /// <summary>Hai cột phòng 2200 + 2200 (khe tường 200) rộng 4600 thông thuỷ, bảy hàng cao 2800 cách nhau 200: 14 phòng.</summary>
        private static string RoomsJson(bool northWing = false)
        {
            string[] names = { "Gara", "Khách", "Bếp", "Ăn", "Học", "Ngủ 1", "Ngủ 2", "Kho", "WC 1", "WC 2", "Giặt", "Phơi", "Thờ", "Lô gia" };
            var rooms = new List<string>();
            for (int i = 0; i < 14; i++)
            {
                int column = i % 2;
                int row = i / 2;
                rooms.Add("{\"name\":\"" + names[i] + "\",\"x_mm\":" + (column * 2400) + ",\"y_mm\":" + (row * 3000) + ",\"w_mm\":2200,\"h_mm\":2800}");
            }

            return "[" + string.Join(",", rooms) + "]";
        }

        private static Task<List<string[]>> Customer(ApprovalCardViewModel card, int cards, Action<ApprovalCardViewModel> act) => Task.Run(() =>
        {
            var seen = new List<string[]>();
            for (int i = 0; i < cards; i++)
            {
                Assert.True(SpinWait.SpinUntil(() => card.IsOpen, TimeSpan.FromSeconds(30)), "thẻ không hiện");
                seen.Add(card.Lines.ToArray());
                act(card);
                Assert.True(SpinWait.SpinUntil(() => !card.IsOpen, TimeSpan.FromSeconds(30)));
            }

            return seen;
        });

        [Fact]
        public async Task NhaPho_DanhSachPhong_ThePlanMotLan_CuaTheoPhong_Tran_DocLaiPhong()
        {
            using (var rig = new NghiemThuRig(chatCards: true))
            {
                string before = rig.OnMain(r => r.Fingerprint());
                Task<List<string[]>> customer = Customer(rig.Card!, 1, card => card.Choose(0));
                Turn turn = await rig.SayAsync(
                    "Dựng mặt bằng nhà phố 5 x 20 m theo danh sách phòng, đặt cửa giữa phòng, làm trần rồi liệt kê lại các phòng",
                    NghiemThuRig.Call(RoomLayoutTools.CreateRoomLayout, "{\"level\":\"Level 1\",\"floors\":true,\"rooms\":" + RoomsJson() + "}"),
                    NghiemThuRig.Call(OpeningsByRoomTools.PlaceOpeningsByRoom,
                        "{\"level\":\"Level 1\",\"items\":["
                        + "{\"kind\":\"door\",\"type\":\"M_Single-Flush: 0915 x 2134mm\",\"room\":\"Gara\",\"wall\":\"between:Khách\",\"swing_into\":\"Khách\"},"
                        + "{\"kind\":\"door\",\"type\":\"M_Single-Flush: 0915 x 2134mm\",\"room\":\"Gara\",\"wall\":\"exterior:S\",\"swing_into\":\"inside\"},"
                        + "{\"kind\":\"window\",\"type\":\"M_Fixed: 0915 x 1220mm\",\"room\":\"Học\",\"wall\":\"exterior:W\",\"sill_height_mm\":900}]}"),
                    NghiemThuRig.Call(CeilingTools.CreateCeiling, "{\"level\":\"Level 1\",\"rooms\":[\"Khách\",\"Ngủ 1\",\"Ngủ 2\"]}"),
                    NghiemThuRig.Call(RoomTools.ListRooms, "{\"with_boundary\":true,\"limit\":3}"),
                    "@say Đã dựng xong mặt bằng.");

                List<string[]> cards = await customer;
                Assert.Equal(new[] { "23 tường", "14 sàn", "14 phòng" }, Assert.Single(cards));
                Assert.All(turn.Tools, t => Assert.False(t.IsError, t.ToString()));

                JsonValue layout = turn.Tool(RoomLayoutTools.CreateRoomLayout).Json;
                Assert.Equal(23, layout["created"]["walls"].AsInt64);
                Assert.Equal(14, layout["created"]["floors"].AsInt64);
                Assert.Equal(14, layout["created"]["rooms"].AsInt64);
                Assert.Equal(4, layout["walls"].Items.Count(w => w["kind"].AsString == "exterior"));

                JsonValue doors = turn.Tool(OpeningsByRoomTools.PlaceOpeningsByRoom).Json;
                Assert.Equal(3, doors["created"].AsInt64);
                Assert.Equal(new[] { "Gara", "Khách" }, doors["openings"][0]["between"].Items.Select(x => x.AsString));
                Assert.Equal(3500, turn.Tool(CeilingTools.CreateCeiling).Json["ceilings"][0]["height_mm"].AsDouble);
                JsonValue rooms = turn.Tool(RoomTools.ListRooms).Json;
                Assert.Equal(14, rooms["total"].AsInt64);
                Assert.All(rooms["rooms"].Items, r => Assert.NotEmpty(r["neighbors"].Items));

                // Một bước Ctrl+Z mỗi lệnh ghi; khung chat không hỏi gì ngoài thẻ kế hoạch.
                Assert.Equal(
                    new[] { "AIchatREVIT: create_room_layout", "AIchatREVIT: place_openings_by_room", "AIchatREVIT: create_ceiling" },
                    turn.Committed);
                Assert.Empty(rig.Confirmation.Asked);
                Assert.Equal("AIchatREVIT: create_ceiling", rig.Undo());
                Assert.Equal("AIchatREVIT: place_openings_by_room", rig.Undo());
                Assert.Equal("AIchatREVIT: create_room_layout", rig.Undo());
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
            }
        }

        [Fact]
        public async Task NhaPho_KhachTuChoiThePlan_KhongDungGiCa()
        {
            using (var rig = new NghiemThuRig(chatCards: true))
            {
                string before = rig.OnMain(r => r.Fingerprint());
                Task<List<string[]>> customer = Customer(rig.Card!, 1, card => card.Choose(1));
                Turn turn = await rig.SayAsync(
                    "Dựng mặt bằng nhà phố",
                    NghiemThuRig.Call(RoomLayoutTools.CreateRoomLayout, "{\"level\":\"Level 1\",\"floors\":true,\"rooms\":" + RoomsJson() + "}"),
                    "@say Khách không đồng ý.");
                await customer;
                Assert.True(turn.Tool(RoomLayoutTools.CreateRoomLayout).IsError);
                Assert.Empty(turn.Committed);
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
            }
        }

        [Fact]
        public async Task GocCaoDoLech_SoZTinhTuProjectElevation_QuaDuongThat()
        {
            using (var rig = new NghiemThuRig())
            {
                rig.OnMain(r =>
                {
                    r.Levels[0] = new LevelInfo(1, "Level 1", 0) { ProjectElevation = r.Mm(2000) };
                    r.Levels[1] = new LevelInfo(2, "Level 2", r.Mm(4000)) { ProjectElevation = r.Mm(6000) };
                    return 0;
                });
                Turn turn = await rig.SayAsync(
                    "Dựng nhà một phòng rồi làm trần",
                    NghiemThuRig.Call(RoomLayoutTools.CreateRoomLayout, "{\"level\":\"Level 1\",\"rooms\":[{\"name\":\"P\",\"x_mm\":0,\"y_mm\":0,\"w_mm\":3000,\"h_mm\":3000}]}"),
                    NghiemThuRig.Call(CeilingTools.CreateCeiling, "{\"level\":\"Level 1\",\"rooms\":[\"P\"]}"),
                    "@say Xong.");
                Assert.All(turn.Tools, t => Assert.False(t.IsError, t.ToString()));
                JsonValue layout = turn.Tool(RoomLayoutTools.CreateRoomLayout).Json;
                Assert.Equal(2000, layout["base_z_mm"].AsDouble);
                Assert.Equal(6000, layout["top_z_mm"].AsDouble);
                Assert.Equal(5500, turn.Tool(CeilingTools.CreateCeiling).Json["ceilings"][0]["z_mm"].AsDouble); // 2000 + (4000 − 500)
            }
        }
    }
}
