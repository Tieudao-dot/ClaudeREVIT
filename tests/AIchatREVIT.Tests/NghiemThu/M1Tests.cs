using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Tests.Tools;
using AIchatREVIT.Tests.Tools.M1;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.NghiemThu
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M1 (sửa hàng loạt, tự đánh số): bốn kịch bản nghiệm thu của kế hoạch, nối tiếp trên một mô hình, qua
    /// đủ đường khung chat → Claude giả (tiến trình thật) → MCP HTTP → hàng đợi → cổng an toàn thật → Revit giả. Kịch bản của
    /// Claude giả viết trước lượt chat, nên id Claude "đọc được" từ <c>find_elements</c> được tính sẵn và đối chiếu với kết quả thật.
    /// </summary>
    public sealed class M1Tests
    {
        [Fact]
        public async Task DoiLoai_DatBauCua_DanhSoPhong_DanhSoCuaTheoPhong_NoiTiepTrenMotMoHinh()
        {
            using (var rig = new NghiemThuRig())
            {
                // Mô hình: tầng 1 có 3 phòng (hai hàng), 2 cửa đi, 3 cửa sổ; tầng 2 có 3 cửa đi, 1 cửa sổ, 1 phòng số 201. Có loại D2.
                var seeded = rig.OnMain(r =>
                {
                    M1Scene.AddD2(r);
                    List<FakeElement> rooms = new[] { (8000.0, 9000.0), (0.0, 9000.0), (0.0, 0.0) }
                        .Select((p, i) => r.Nc1AddRoom(1, new XY(p.Item1, p.Item2), "Phòng", "R" + i, placed: true)).ToList();
                    r.Nc1AddRoom(2, new XY(0, 0), "Phòng", "201", placed: true);
                    List<FakeElement> doors1 = M1Scene.Doors(r, 2, level: 1, x0: 1000, y: 9000);
                    M1Scene.InRoom(doors1[0], rooms[1]);
                    M1Scene.InRoom(doors1[1], rooms[1]);
                    List<FakeElement> doors2 = M1Scene.Doors(r, 3, level: 2);
                    List<FakeElement> windows1 = M1Scene.Windows(r, 3, level: 1, y: 3000);
                    windows1.ForEach(w => w.Params["Sill Height"].Value = r.Mm(1000));
                    List<FakeElement> windows2 = M1Scene.Windows(r, 1, level: 2);
                    return new
                    {
                        Rooms = rooms.Select(e => e.Id).ToList(),
                        Doors1 = doors1.Select(e => e.Id).ToList(),
                        Doors2 = doors2.Select(e => e.Id).ToList(),
                        Windows1 = windows1.Select(e => e.Id).ToList(),
                        Window2 = windows2[0].Id,
                    };
                });

                // 1. "Đổi tất cả cửa tầng 2 thành loại D2": Claude tìm trước (nói với khách "3 cửa"), rồi đổi đúng các id đó.
                string before = rig.OnMain(r => r.Fingerprint());
                Turn change = await rig.SayAsync(
                    "Đổi tất cả cửa tầng 2 thành loại D2",
                    NghiemThuRig.Call(BulkTools.FindElements, "{\"category\":\"door\",\"level\":\"Level 2\"}"),
                    NghiemThuRig.Call(BulkTools.ChangeTypes, "{\"element_ids\":" + Ids(seeded.Doors2) + ",\"new_type\":\"D2\"}"),
                    "@say Đã đổi 3 cửa tầng 2 sang D2.");
                JsonValue found = change.Tool(BulkTools.FindElements).Json;
                Assert.Equal(3, found["total"].AsInt64);
                Assert.Equal(seeded.Doors2, M1Scene.IdsOf(found));
                Assert.Equal(3, change.Tool(BulkTools.ChangeTypes).Json["changed"].AsInt64);
                Assert.Equal(new[] { "AIchatREVIT: change_types" }, change.Committed);
                Assert.Empty(change.Asked);
                Assert.True(rig.OnMain(r => seeded.Doors2.All(id => r.Find(id)!.Name == M1Scene.D2)));
                Assert.True(rig.OnMain(r => seeded.Doors1.All(id => r.Find(id)!.Name == M1Scene.DoorTypeName)));
                Assert.Equal("AIchatREVIT: change_types", rig.Undo()); // một Ctrl+Z về như cũ
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));

                // 2. "Đặt chiều cao bậu cửa sổ tầng 1 là 900".
                Turn sill = await rig.SayAsync(
                    "Đặt chiều cao bậu cửa sổ tầng 1 là 900",
                    NghiemThuRig.Call(BulkTools.FindElements, "{\"category\":\"window\",\"level\":\"Level 1\"}"),
                    NghiemThuRig.Call(BulkTools.SetParametersByFilter, "{\"element_ids\":" + Ids(seeded.Windows1) + ",\"changes\":[{\"parameter\":\"Sill Height\",\"value\":900}]}"),
                    "@say Đã đặt bậu 900 mm cho 3 cửa sổ tầng 1.");
                Assert.Equal(seeded.Windows1, M1Scene.IdsOf(sill.Tool(BulkTools.FindElements).Json));
                Assert.Equal(3, sill.Tool(BulkTools.SetParametersByFilter).Json["changed_elements"].AsInt64);
                Assert.True(rig.OnMain(r => seeded.Windows1.All(id => System.Math.Abs((double)r.Find(id)!.Params["Sill Height"].Value! - r.Mm(900)) < 1e-9)));
                Assert.Equal(rig.OnMain(r => r.Mm(900)), rig.OnMain(r => (double)r.Find(seeded.Window2)!.Params["Sill Height"].Value!));

                // 3. "Đánh số phòng tầng 1 từ 101": hàng trên trái → phải, rồi hàng dưới.
                Turn rooms = await rig.SayAsync(
                    "Đánh số phòng tầng 1 từ 101",
                    NghiemThuRig.Call(BulkTools.FindElements, "{\"category\":\"room\",\"level\":\"Level 1\"}"),
                    NghiemThuRig.Call(NumberingTools.RenumberElements, "{\"element_ids\":" + Ids(seeded.Rooms) + ",\"start\":101}"),
                    "@say Đã đánh số 3 phòng tầng 1.");
                Assert.Equal(seeded.Rooms, M1Scene.IdsOf(rooms.Tool(BulkTools.FindElements).Json));
                Assert.Equal(new[] { "102", "101", "103" }, rig.OnMain(r => seeded.Rooms.Select(id => M1Scene.Number(r.Find(id)!)).ToList()));
                Assert.Equal(new[] { "AIchatREVIT: renumber_elements" }, rooms.Committed);

                // Số trùng phòng tầng khác: Claude được báo, mô hình không đổi (Đ7).
                string beforeClash = rig.OnMain(r => r.Fingerprint());
                Turn clash = await rig.SayAsync(
                    "Đánh lại số phòng tầng 1 từ 201",
                    NghiemThuRig.Call(NumberingTools.RenumberElements, "{\"element_ids\":" + Ids(seeded.Rooms) + ",\"start\":201}"),
                    "@say-last");
                Assert.True(clash.Tool(NumberingTools.RenumberElements).IsError);
                Assert.Contains("already used by other rooms", clash.Tool(NumberingTools.RenumberElements).Text);
                Assert.Empty(clash.Committed);
                Assert.Equal(beforeClash, rig.OnMain(r => r.Fingerprint()));

                // 4. "Đánh số cửa theo phòng": hai cửa của phòng 101 thành 101A, 101B.
                Turn doors = await rig.SayAsync(
                    "Đánh số cửa tầng 1 theo phòng",
                    NghiemThuRig.Call(BulkTools.FindElements, "{\"category\":\"door\",\"level\":\"Level 1\"}"),
                    NghiemThuRig.Call(NumberingTools.RenumberElements, "{\"element_ids\":" + Ids(seeded.Doors1) + ",\"mode\":\"by_room\"}"),
                    "@say Đã đánh số 2 cửa: 101A, 101B.");
                Assert.Equal(seeded.Doors1, M1Scene.IdsOf(doors.Tool(BulkTools.FindElements).Json));
                Assert.Equal(new[] { "101A", "101B" }, rig.OnMain(r => seeded.Doors1.Select(id => M1Scene.Mark(r.Find(id)!)).ToList()));
                Assert.Empty(rig.Revit.WrongThreadCalls);
            }
        }

        private static string Ids(IEnumerable<long> ids) => "[" + string.Join(",", ids) + "]";
    }
}
