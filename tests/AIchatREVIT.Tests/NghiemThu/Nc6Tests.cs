using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Tests.Tools;
using AIchatREVIT.Tests.Tools.Nc6;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.NghiemThu
{
    /// <summary>
    /// Đợt nâng cấp N6 (ảnh view, đường nét CAD): kịch bản nghiệm thu của kế hoạch qua đủ đường khung chat → Claude giả (tiến trình
    /// thật) → MCP HTTP → hàng đợi → Revit giả. Claude giả chỉ đọc khối chữ của kết quả; khối ảnh qua HTTP kiểm ở
    /// <c>McpImageResultTests</c>.
    /// </summary>
    public sealed class Nc6Tests
    {
        private static string Mm(double value) => System.Math.Round(value, 1).ToString(System.Globalization.CultureInfo.InvariantCulture);

        [Fact]
        public async Task XemAnhView_HoiTruoc_GioiHanMoiLuot_NhatKyKhongCoAnh()
        {
            var consent = new FakeImageConsent();
            using (var rig = new NghiemThuRig(imageConsent: consent))
            {
                rig.OnMain(r =>
                {
                    r.Nc3SeedTemplateViews();
                    return 0;
                });

                // 1. "Xem giúp mặt bằng tầng 1": Claude tìm view, xin ảnh; khách cho xem lần này.
                consent.Answer = ImageConsentAnswer.ThisTime;
                Turn look = await rig.SayAsync(
                    "Xem giúp mặt bằng tầng 1 trông thế nào",
                    NghiemThuRig.Call(ViewTools.ListViews, "{\"kind\":\"floor_plan\"}"),
                    NghiemThuRig.Call(ViewImageTools.GetViewImage, "{\"view\":\"Level 1\",\"kind\":\"floor_plan\"}"),
                    "@say Mặt bằng tầng 1 đang trống.");
                JsonValue picture = look.Tool(ViewImageTools.GetViewImage).Json;
                Assert.Equal("Level 1", picture["view"].AsString);
                Assert.Equal(1024, picture["image"]["width"].AsDouble);
                Assert.Equal("Level 1", consent.Asked.Single().ViewName);
                Assert.Empty(look.Committed);
                Assert.Empty(look.Asked);
                CommandLogEntry logged = look.Log.Single(e => e.Tool == ViewImageTools.GetViewImage);
                Assert.Equal(CommandOutcome.Success, logged.Outcome);
                Assert.StartsWith("ảnh PNG 1024×768", logged.Message);
                Assert.Empty(look.Errors);

                // 2. Khách cho xem tới khi đóng Revit; Claude xin 6 ảnh trong một lượt: 5 được, ảnh thứ 6 bị từ chối, không hỏi thêm.
                consent.Answer = ImageConsentAnswer.UntilRevitCloses;
                string[] views = { "East", "North", "South", "West", "Level 2", "Level 1" };
                Turn many = await rig.SayAsync(
                    "Xem hết các mặt đứng và mặt bằng",
                    views.Select(v => NghiemThuRig.Call(ViewImageTools.GetViewImage, "{\"view\":\"" + v + "\",\"kind\":\""
                        + (v.StartsWith("Level") ? "floor_plan" : "elevation") + "\"}"))
                        .Concat(new[] { "@say Đã xem 5 view." }));
                ToolMemory[] pictures = many.Tools.Where(t => t.Tool == ViewImageTools.GetViewImage).ToArray();
                Assert.Equal(6, pictures.Length);
                Assert.All(pictures.Take(ToolLimits.MaxImagesPerTurn), p => Assert.False(p.IsError, p.Text));
                Assert.True(pictures[5].IsError);
                Assert.Contains("this turn has used them all", pictures[5].Text);
                Assert.Equal(0, pictures[4].Json["pictures_left_this_turn"].AsDouble);
                Assert.Equal(2, consent.Asked.Count);

                // 3. Lượt chat mới: đếm lại từ 0, không hỏi lại (đã cho tới khi đóng Revit).
                Turn next = await rig.SayAsync(
                    "Xem lại mặt bằng tầng 2",
                    NghiemThuRig.Call(ViewImageTools.GetViewImage, "{\"view\":\"Level 2\",\"kind\":\"floor_plan\"}"),
                    "@say Xong.");
                Assert.False(next.Tool(ViewImageTools.GetViewImage).IsError);
                Assert.Equal(ToolLimits.MaxImagesPerTurn - 1, next.Tool(ViewImageTools.GetViewImage).Json["pictures_left_this_turn"].AsDouble);
                Assert.Equal(2, consent.Asked.Count);

                // Nhật ký lệnh trên đĩa: có cỡ ảnh, không có dữ liệu ảnh; thư mục tạm rỗng.
                string logText = File.ReadAllText(Path.Combine(rig.LogDirectory, CommandLogFile.CurrentFileName));
                Assert.Contains("ảnh PNG", logText);
                Assert.DoesNotContain("iVBORw0KGgo", logText);
                Assert.Empty(Directory.GetFileSystemEntries(rig.Images.TempDirectory));
                Assert.Equal(1 + ToolLimits.MaxImagesPerTurn + 1, rig.OnMain(r => r.Nc6Exports.Count));
            }
        }

        [Fact]
        public async Task KhachBamKhong_KhongGuiGi_ClaudeLamTheoDuLieuMoHinh()
        {
            var consent = new FakeImageConsent { Answer = ImageConsentAnswer.No };
            using (var rig = new NghiemThuRig(imageConsent: consent))
            {
                rig.OnMain(r =>
                {
                    r.Nc3SeedTemplateViews();
                    return 0;
                });

                Turn turn = await rig.SayAsync(
                    "Nhìn view đang mở xem có gì lạ không",
                    NghiemThuRig.Call(ViewImageTools.GetViewImage, "{}"),
                    NghiemThuRig.Call(ToolNames.ListElements, "{\"category\":\"wall\"}"),
                    "@say Bạn không cho xem ảnh nên tôi đọc dữ liệu mô hình: chưa có tường nào.");
                ToolMemory refused = turn.Tool(ViewImageTools.GetViewImage);
                Assert.True(refused.IsError);
                Assert.Contains("Nothing was sent", refused.Text);
                Assert.Equal(CommandOutcome.DeclinedByUser, turn.Log.Single(e => e.Tool == ViewImageTools.GetViewImage).Outcome);
                Assert.Equal(0, rig.OnMain(r => r.Nc6Exports.Count));
                Assert.False(turn.Tool(ToolNames.ListElements).IsError);
                Assert.Contains("chưa có tường", turn.Answer.Text);
            }
        }

        [Fact]
        public async Task DungTuongTheoLopAWallCuaFileCadTang1()
        {
            using (var rig = new NghiemThuRig())
            {
                // File CAD tầng 1 đã link, dời tới (5000, 3000): hình chữ nhật 6 × 4 m ở lớp A-WALL, cung cửa ở A-DOOR, chữ ở A-TEXT.
                rig.OnMain(r =>
                {
                    Nc6FakeCad cad = r.Nc6AddCad("tang1.dwg", levelId: 1,
                        transform: new Nc6Transform(new Nc6Point(r.Mm(5000), r.Mm(3000), 0), new Nc6Point(1, 0, 0), new Nc6Point(0, 1, 0), new Nc6Point(0, 0, 1)));
                    cad.Polyline("A-WALL", false, 0, 0, 6000, 0, 6000, 4000, 0, 4000, 0, 0)
                        .Arc("A-DOOR", 1000, 0, 1500, 500, 2000, 0);
                    cad.ExtraLayers.Add("A-TEXT");
                    return 0;
                });

                Turn turn = await rig.SayAsync(
                    "Dựng tường theo lớp A-WALL của file CAD tầng 1",
                    NghiemThuRig.Call(CadTools.ReadCadLines, "{}"),
                    NghiemThuRig.Call(CadTools.ReadCadLines, "{\"cad\":\"tang1.dwg\",\"layers\":[\"A-WALL\"]}"),
                    NghiemThuRig.Call(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"segments\":["
                        + "{\"start\":{\"x_mm\":5000,\"y_mm\":3000},\"end\":{\"x_mm\":11000,\"y_mm\":3000}},"
                        + "{\"start\":{\"x_mm\":11000,\"y_mm\":3000},\"end\":{\"x_mm\":11000,\"y_mm\":7000}},"
                        + "{\"start\":{\"x_mm\":11000,\"y_mm\":7000},\"end\":{\"x_mm\":5000,\"y_mm\":7000}},"
                        + "{\"start\":{\"x_mm\":5000,\"y_mm\":7000},\"end\":{\"x_mm\":5000,\"y_mm\":3000}}]}"),
                    "@say Đã dựng 4 tường theo lớp A-WALL.");

                ToolMemory[] reads = turn.Tools.Where(t => t.Tool == CadTools.ReadCadLines).ToArray();
                JsonValue file = reads[0].Json["cad_files"].Items.Single();
                Assert.Equal("tang1.dwg", file["name"].AsString);
                Assert.Equal("Level 1", file["level"].AsString);
                Assert.Equal(new[] { "A-DOOR", "A-TEXT", "A-WALL" }, file["layers"].Items.Select(v => v.AsString));

                JsonValue walls = reads[1].Json;
                Assert.Equal(4, walls["total"].AsDouble);
                JsonValue[] lines = walls["layers"].Items.Single()["lines"].Items.ToArray();
                Assert.Equal(new[] { "5000,3000,11000,3000", "11000,3000,11000,7000", "11000,7000,5000,7000", "5000,7000,5000,3000" },
                    lines.Select(l => string.Join(",", l.Items.Select(n => Mm(n.AsDouble!.Value)))));

                Assert.Equal(new[] { "AIchatREVIT: create_walls" }, turn.Committed);
                Assert.Empty(turn.Asked);
                var built = rig.OnMain(r => r.Elements.Where(e => e.Category == "Walls")
                    .Select(e => Mm(rig.ToMm(e.Start.X)) + "," + Mm(rig.ToMm(e.Start.Y)) + "," + Mm(rig.ToMm(e.End.X)) + "," + Mm(rig.ToMm(e.End.Y))).ToList());
                Assert.Equal(lines.Select(l => string.Join(",", l.Items.Select(n => Mm(n.AsDouble!.Value)))), built);
                Assert.All(turn.Log.Where(e => e.Tool == CadTools.ReadCadLines), e => Assert.Equal(CommandOutcome.Success, e.Outcome));
                Assert.Empty(turn.Errors);
            }
        }
    }
}
