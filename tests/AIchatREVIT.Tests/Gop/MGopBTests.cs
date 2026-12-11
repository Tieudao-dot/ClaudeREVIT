using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Skills;
using AIchatREVIT.Tests.Mcp;
using AIchatREVIT.Tests.NghiemThu;
using AIchatREVIT.Tests.Skills;
using AIchatREVIT.Tests.Tools;
using AIchatREVIT.Tests.Tools.M0;
using AIchatREVIT.Tests.Tools.Nc0;
using AIchatREVIT.Tests.Tools.Lv1;
using AIchatREVIT.Tools.Core;
using Xunit;
using Xunit.Abstractions;

namespace AIchatREVIT.Tests.Gop
{
    /// <summary>
    /// Bước gộp GB của đợt nâng cấp 2 (<c>rvt/m-gop-b</c>): chỗ giao nhau giữa lượt B (M4 tường kính / mái đùn / đường phân phòng,
    /// M5 đặt family gắn chủ / thư viện family) với lượt A và đợt 1 (ngưỡng cộng dồn mỗi lượt, "Xem trước", bước hoàn tác, lượt chat
    /// mới). Chạy qua đường thật của <see cref="NghiemThuRig"/> (khung chat, Claude Code giả, MCP HTTP 127.0.0.1 có Bearer, cổng Xem
    /// trước bọc cổng an toàn thật, nhật ký lệnh, Revit giả). Chi tiết ở <c>docs/ban-giao/m-gop-b.md</c>.
    /// </summary>
    public sealed class MGopBTests
    {
        /// <summary>Lệnh lượt B của đợt 2, theo thứ tự đăng ký ở <see cref="ToolGroups"/> (dưới <c>// m4:</c>, <c>// m5:</c>).</summary>
        private static readonly string[] LuotB =
        {
            CurtainWallTools.CreateCurtainWalls, ExtrusionRoofTools.CreateExtrusionRoof, RoomSeparationTools.CreateRoomSeparationLines,
            HostedFamilyTools.PlaceHostedFamilies, LibraryFamilyTools.FindLibraryFamilies, LibraryFamilyTools.LoadFamily,
        };

        /// <summary>Lệnh ghi của lượt B (mọi lệnh trừ lệnh tìm thư viện).</summary>
        private static readonly string[] LuotBGhi = LuotB.Where(n => n != LibraryFamilyTools.FindLibraryFamilies).ToArray();

        private readonly ITestOutputHelper _output;

        public MGopBTests(ITestOutputHelper output)
        {
            _output = output;
        }

        [Fact]
        public async Task ToolsList_DuLenhHaiDot_50Lenh_DungTenDungThuTu_DuoiTran()
        {
            using (var box = new SkillSandbox())
            using (var h = new ToolHarness())
            {
                IMcpToolProvider tools = new CompositeToolProvider(h.Service, new CommandLoggedTools(new SkillToolProvider(box.Library()), h.Log));
                using (var server = new McpHttpServer(tools, McpToken.FromValue(RawHttp.Token), new McpServerOptions()))
                {
                    server.Start();
                    HttpReply reply = await RawHttp.RpcAsync(server.Port, "tools/list");
                    Assert.Equal(200, reply.Status);
                    JsonValue list = reply.Json["result"]["tools"];
                    List<string> names = list.Items.Select(t => t["name"].AsString ?? string.Empty).ToList();

                    // Đúng thứ tự đăng ký; lượt B nằm cuối các lệnh Revit (trước hai lệnh skill), đúng tên, không trùng.
                    List<string> registered = ToolGroups.All.SelectMany(g => g.Tools).Select(t => t.Name).ToList();
                    Assert.Equal(registered.Concat(new[] { SkillToolProvider.ListSkillsName, SkillToolProvider.ReadSkillName }), names);
                    Assert.Equal(names.Count, names.Distinct(StringComparer.Ordinal).Count());
                    // Đợt LV1 (nhóm "lv<số>-…") đăng ký sau cùng: lượt B nằm ngay trước chúng, theo tổng thật của đợt LV1 (LvCounts), không viết cứng.
                    int lvTools = LvCounts.Tools;
                    Assert.Equal(LuotB, registered.Skip(registered.Count - lvTools - LuotB.Length).Take(LuotB.Length));

                    // Nhóm của lượt B: đúng hai nhóm, M4 rồi M5, sau mọi nhóm khác (đợt 1 và lượt A).
                    List<string> groups = ToolGroups.All.Select(g => g.Name).ToList();
                    // Chặt: hai nhóm M4, M5 là hai nhóm ngay trước các nhóm LV1, và sau chúng chỉ có nhóm LV1.
                    int lvGroups = groups.Count(g => Regex.IsMatch(g, @"^lv[0-9]"));
                    Assert.Equal(new[] { "m4-curtain-roof-room", "m5-family" }, groups.Skip(groups.Count - lvGroups - 2).Take(2));
                    Assert.All(groups.Skip(groups.Count - lvGroups), g => Assert.Matches(@"^lv[0-9]", g));
                    Assert.Equal(new[] { "m1-bulk", "m1-numbering", "m2-export", "m3-stairs", "m4-curtain-roof-room", "m5-family" },
                        groups.Where(g => Regex.IsMatch(g, @"^m\d+-")).ToArray());

                    // Lệnh ghi của lượt B có cờ ghi (qua cổng an toàn và Xem trước); lệnh tìm thư viện chỉ đọc; không lệnh nào mang tên xuất.
                    List<ToolSpec> catalog = ToolCatalog.CreateAll().ToList();
                    Assert.All(LuotBGhi, n => Assert.True(catalog.Single(t => t.Name == n).Writes, n));
                    Assert.False(catalog.Single(t => t.Name == LibraryFamilyTools.FindLibraryFamilies).Writes);
                    Assert.DoesNotContain(LuotB, n => n.StartsWith(WriteIntent.ExportToolPrefix, StringComparison.Ordinal));

                    // list_types chỉ sang place_hosted_families cho family gắn chủ / theo mặt phẳng (gợi ý M5, thêm ở GB).
                    JsonValue listTypes = list.Items.Single(t => t["name"].AsString == ToolNames.ListTypes);
                    Assert.Contains(HostedFamilyTools.PlaceHostedFamilies, listTypes["inputSchema"]["properties"]["kind"]["description"].AsString);

                    int length = list.ToJson().Length;
                    int writes = catalog.Count(t => t.Writes);
                    int m4 = LuotB.Take(3).Sum(n => list.Items.Single(t => t["name"].AsString == n).ToJson().Length + 1);
                    int m5 = LuotB.Skip(3).Sum(n => list.Items.Single(t => t["name"].AsString == n).ToJson().Length + 1);
                    _output.WriteLine("tools/list sau GB: " + names.Count + " lệnh (" + catalog.Count + " lệnh Revit: " + (catalog.Count - writes) + " đọc, "
                        + writes + " ghi / xuất; + 2 lệnh skill), " + length + " ký tự (trần " + ToolListSnapshotTests.MaxToolListChars
                        + ", còn " + (ToolListSnapshotTests.MaxToolListChars - length) + "); M4: " + m4 + ", M5: " + m5 + " ký tự.");

                    Assert.Equal(48, catalog.Count - lvTools);
                    Assert.Equal(36, writes - AIchatREVIT.Tests.Tools.Lv1.LvCounts.Writes); // lệnh ghi của đợt LV1 không tính vào 36
                    Assert.Equal(50, names.Count - lvTools);
                    Assert.True(m4 <= M0StaticTests.Budget[4], "M4 dùng " + m4);
                    Assert.True(m5 <= M0StaticTests.Budget[5], "M5 dùng " + m5);
                    Assert.True(length < ToolListSnapshotTests.MaxToolListChars,
                        "tools/list qua MCP dài " + length + " ký tự, trần " + ToolListSnapshotTests.MaxToolListChars + ": rút gọn mô tả lệnh M4 / M5");
                }
            }
        }

        [Fact]
        public async Task XemTruoc_ChanMoiLenhGhiM4M5_KeCaLoadFamily_KhongHoi_KhongNap_MoHinhKhongDoi()
        {
            using (var rig = new NghiemThuRig())
            {
                Dictionary<string, string> samples = rig.OnMain(r => WriteToolSamples.Create(r));
                Assert.Equal(LuotBGhi, LuotB.Where(samples.ContainsKey)); // mọi lệnh ghi mới của lượt B có mẫu (lệnh tìm chỉ đọc)
                string before = rig.OnMain(r => r.Fingerprint());
                int undo = rig.OnMain(r => r.UndoSteps);
                int types = rig.OnMain(r => r.Types.Count);

                rig.Chat.TogglePreviewCommand.Execute(null);
                Assert.True(rig.Chat.IsPreviewMode);
                var script = new List<string> { NghiemThuRig.Call(LibraryFamilyTools.FindLibraryFamilies, "{\"name_contains\":\"M5 Sample\"}") };
                script.AddRange(LuotBGhi.Select(n => NghiemThuRig.Call(n, samples[n])));
                script.Add("@say Sẽ làm các bước trên.");
                Turn preview = await rig.SayAsync("Vẽ mặt tiền kính, mái vòm, chia phòng, nạp và đặt đèn tường", script, true);

                ToolMemory find = preview.Tool(LibraryFamilyTools.FindLibraryFamilies);
                Assert.False(find.IsError, find.Text); // lệnh đọc vẫn chạy
                Assert.NotEmpty(find.Json["families"].Items);
                foreach (string tool in LuotBGhi)
                {
                    ToolMemory blocked = preview.Tool(tool);
                    Assert.True(blocked.IsError, tool + ": " + blocked.Text);
                    Assert.Contains(PreviewTexts.RefusalPrefix, blocked.Text);
                    Assert.Equal(CommandOutcome.Refused, preview.Log.Single(e => e.Tool == tool).Outcome);
                }

                Assert.Empty(preview.Committed);
                Assert.Empty(preview.RolledBack);
                Assert.Empty(preview.Asked); // tường kính mẫu 15 phần tử, cộng dồn vẫn 0
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
                Assert.Equal(undo, rig.OnMain(r => r.UndoSteps));
                Assert.Equal(types, rig.OnMain(r => r.Types.Count));
                Assert.Equal(0, rig.Gate.UnconfirmedInTurn);
                Assert.Equal(0, rig.Revit.FamilyLibrary.LoadsInTurn); // load_family bị chặn không tính vào 10 lần nạp mỗi lượt
                Assert.Empty(rig.Revit.M5LoadedFiles);
                Assert.Null(rig.Revit.M4LastRoof);
                Assert.Equal(LuotBGhi.Length, rig.Chat.PreviewLines.Count);
            }
        }

        [Fact]
        public async Task NguongLuot_CongDonQuaLenhM4M5VaLenhCu()
        {
            using (var rig = new NghiemThuRig())
            {
                string curtain = rig.OnMain(r => WriteToolSamples.Create(r)[CurtainWallTools.CreateCurtainWalls]); // 15 phần tử
                FakeElement wall = rig.OnMain(r => r.AddWall(new XY(500000, 0), new XY(530000, 0)));
                int curtainWalls = rig.OnMain(CurtainWallCount);

                // Lượt 1: 20 tường (lệnh cũ) + 20 đèn gắn tường (M5) = 40 → tường kính 15 (M4): 55 vượt 50 nên hỏi, kèm "40 trước đó".
                Turn first = await rig.SayAsync(
                    "Vẽ 20 tường, gắn 20 đèn tường rồi dựng mặt tiền kính",
                    NghiemThuRig.Call(ToolNames.CreateWalls, Walls(20)),
                    NghiemThuRig.Call(HostedFamilyTools.PlaceHostedFamilies, Lamps(wall.Id, 20)),
                    NghiemThuRig.Call(CurtainWallTools.CreateCurtainWalls, curtain),
                    "@say Xong.");
                Assert.All(first.Tools, t => Assert.False(t.IsError, t.ToString()));
                WriteIntent asked = Assert.Single(first.Asked);
                Assert.Equal(CurtainWallTools.CreateCurtainWalls, asked.ToolName);
                Assert.Equal(15, asked.ElementCount);
                Assert.Equal(40, asked.EarlierInTurn);
                Assert.Equal(0, rig.Gate.UnconfirmedInTurn); // khách bấm Có: đếm lại từ đầu
                Assert.Equal(curtainWalls + 1, rig.OnMain(CurtainWallCount));

                // Lượt 2 (đếm lại từ 0): đường phân phòng (M4, 3) không hỏi; 40 đèn (M5) → 43; tường kính 15 → 58 thì hỏi; bấm Không thì
                // tường kính không vẽ, các lệnh trước vẫn còn.
                rig.Confirmation.Answer = false;
                Turn second = await rig.SayAsync(
                    "Chia phòng, gắn 40 đèn rồi dựng thêm mặt tiền kính",
                    NghiemThuRig.Call(RoomSeparationTools.CreateRoomSeparationLines, rig.OnMain(r => WriteToolSamples.Create(r)[RoomSeparationTools.CreateRoomSeparationLines])),
                    NghiemThuRig.Call(HostedFamilyTools.PlaceHostedFamilies, Lamps(wall.Id, 40)),
                    NghiemThuRig.Call(CurtainWallTools.CreateCurtainWalls, curtain),
                    "@say Xong.");
                Assert.False(second.Tool(RoomSeparationTools.CreateRoomSeparationLines).IsError, second.Tool(RoomSeparationTools.CreateRoomSeparationLines).Text);
                Assert.False(second.Tool(HostedFamilyTools.PlaceHostedFamilies).IsError, second.Tool(HostedFamilyTools.PlaceHostedFamilies).Text);
                Assert.True(second.Tool(CurtainWallTools.CreateCurtainWalls).IsError);
                WriteIntent refused = Assert.Single(second.Asked);
                Assert.Equal(CurtainWallTools.CreateCurtainWalls, refused.ToolName);
                Assert.Equal(43, refused.EarlierInTurn);
                Assert.Equal(
                    new[] { ToolNames.TransactionName(RoomSeparationTools.CreateRoomSeparationLines), ToolNames.TransactionName(HostedFamilyTools.PlaceHostedFamilies) },
                    second.Committed);
                Assert.Equal(curtainWalls + 1, rig.OnMain(CurtainWallCount)); // chỉ tường kính của lượt 1
                Assert.Equal(60, rig.OnMain(r => r.Elements.Count(e => e.HostId == wall.Id)));
            }
        }

        [Fact]
        public async Task TuongKinhM4_RoiNapFamilyM5_DatLenTuongKinhBiTuChoi_DatLenTuongThuongDuoc_MoiLenhMotBuocHoanTac()
        {
            using (var library = new M5Library())
            using (var rig = new NghiemThuRig())
            {
                const string Rfa = "Lighting/M_Wall Sconce GB.rfa";
                library.Add(Rfa, category: "Lighting Fixtures", placement: "hosted", types: "60W|100W");
                rig.OnMain(r => library.On(r));
                string curtain = rig.OnMain(r => WriteToolSamples.Create(r)[CurtainWallTools.CreateCurtainWalls]); // tường 6 m × 3 m
                long basicWall = rig.OnMain(r => r.AddWall(new XY(0, -5000), new XY(6000, -5000)).Id); // tường thường để đặt đèn
                string before = rig.OnMain(r => r.Fingerprint());
                int undo = rig.OnMain(r => r.UndoSteps);
                int types = rig.OnMain(r => r.Types.Count);
                long wallId = rig.OnMain(r => r.NextElementId); // tường kính là phần tử đầu tiên lệnh M4 tạo
                string lampsOnGlass = "{\"family_type\":\"M_Wall Sconce GB: 60W\",\"instances\":["
                    + "{\"host_id\":" + Id(wallId) + ",\"along_mm\":1000,\"elevation_mm\":2000,\"side\":\"interior\"}]}";
                string lamps = "{\"family_type\":\"M_Wall Sconce GB: 60W\",\"instances\":["
                    + "{\"host_id\":" + Id(basicWall) + ",\"along_mm\":1000,\"elevation_mm\":2000,\"side\":\"interior\"},"
                    + "{\"host_id\":" + Id(basicWall) + ",\"along_mm\":5000,\"elevation_mm\":2000,\"side\":\"interior\"}]}";
                string[] order = { CurtainWallTools.CreateCurtainWalls, LibraryFamilyTools.LoadFamily, HostedFamilyTools.PlaceHostedFamilies };

                Turn turn = await rig.SayAsync(
                    "Dựng mặt tiền kính, tìm và nạp đèn tường rồi gắn hai đèn vào mặt trong tường kính đó",
                    NghiemThuRig.Call(CurtainWallTools.CreateCurtainWalls, curtain),
                    NghiemThuRig.Call(LibraryFamilyTools.FindLibraryFamilies, "{\"name_contains\":\"Sconce GB\"}"),
                    NghiemThuRig.Call(LibraryFamilyTools.LoadFamily, "{\"library\":\"" + library.Name + "\",\"rfa\":\"" + Rfa + "\",\"types\":[\"60W\"]}"),
                    NghiemThuRig.Call(HostedFamilyTools.PlaceHostedFamilies, lampsOnGlass),
                    NghiemThuRig.Call(HostedFamilyTools.PlaceHostedFamilies, lamps),
                    "@say Xong.");

                // Tường kính không có mặt tường đặc để gắn family: bị từ chối kèm gợi ý, mô hình không đổi.
                Assert.True(turn.Tools[3].IsError, turn.Tools[3].ToString());
                Assert.Contains("curtain wall", turn.Tools[3].Text);
                Assert.Contains("Nothing was changed", turn.Tools[3].Text);
                Assert.All(turn.Tools.Where((t, i) => i != 3), t => Assert.False(t.IsError, t.ToString()));
                Assert.Empty(turn.Asked); // 15 + 2 + 2 phần tử: dưới ngưỡng cộng dồn
                Assert.Equal(19, rig.Gate.UnconfirmedInTurn);
                Assert.Equal(1, rig.Revit.FamilyLibrary.LoadsInTurn);

                JsonValue walls = turn.Tool(CurtainWallTools.CreateCurtainWalls).Json;
                Assert.Equal(wallId, Assert.Single(walls["walls"].Items)["id"].AsInt64);
                JsonValue placed = turn.Tools[4].Json;
                Assert.Equal(2, placed["created"].AsInt64);
                Assert.All(placed["instances"].Items, i => Assert.Equal(basicWall, i["host_id"].AsInt64));
                Assert.Equal(2, rig.OnMain(r => r.Elements.Count(e => !e.IsType && e.HostId == basicWall && e.Name == "M_Wall Sconce GB: 60W")));
                Assert.Empty(rig.OnMain(r => r.Elements.Where(e => !e.IsType && e.HostId == wallId && e.Name == "M_Wall Sconce GB: 60W").ToList()));

                // Ba lệnh ghi, ba bước Ctrl+Z mang tên lệnh (lệnh tìm không có bước); mỗi lệnh ghi có câu nhắc hoàn tác của chính nó.
                Assert.Equal(order.Select(ToolNames.TransactionName), turn.Committed);
                Assert.Equal(undo + order.Length, rig.OnMain(r => r.UndoSteps));
                Assert.Contains(ToolNames.TransactionName(order[0]), turn.Tools[0].Json["undo"].AsString);
                Assert.Contains(ToolNames.TransactionName(order[1]), turn.Tools[2].Json["undo"].AsString);
                Assert.Contains(ToolNames.TransactionName(order[2]), turn.Tools[4].Json["undo"].AsString);

                // Ba Ctrl+Z theo thứ tự ngược: đèn, family vừa nạp (cả loại của nó), tường kính; mô hình về như trước lượt.
                Assert.Equal(ToolNames.TransactionName(HostedFamilyTools.PlaceHostedFamilies), rig.Undo());
                Assert.Contains(rig.OnMain(r => r.Types.ToList()), t => t.FamilyName == "M_Wall Sconce GB");
                Assert.Equal(ToolNames.TransactionName(LibraryFamilyTools.LoadFamily), rig.Undo());
                Assert.DoesNotContain(rig.OnMain(r => r.Types.ToList()), t => t.FamilyName == "M_Wall Sconce GB"); // ảnh chụp hoàn tác có Types
                Assert.Equal(types, rig.OnMain(r => r.Types.Count));
                Assert.Equal(ToolNames.TransactionName(CurtainWallTools.CreateCurtainWalls), rig.Undo());
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
                Assert.Empty(rig.Revit.WrongThreadCalls);
            }
        }

        [Fact]
        public async Task LuotChatMoi_DatLaiSoLanNapFamily()
        {
            int max = ToolLimits.MaxFamilyLoadsPerTurn;
            using (var library = new M5Library())
            using (var rig = new NghiemThuRig())
            {
                List<string> files = Enumerable.Range(0, max + 2).Select(i => "Furniture/M_Chair GB " + Id(i) + ".rfa").ToList();
                foreach (string file in files)
                {
                    library.Add(file);
                }

                rig.OnMain(r => library.On(r));

                // Lượt 1: tìm rồi nạp max + 1 family: max lần đầu được, lần sau bị từ chối (trần mỗi tin nhắn).
                var first = new List<string> { NghiemThuRig.Call(LibraryFamilyTools.FindLibraryFamilies, "{\"name_contains\":\"Chair GB\"}") };
                first.AddRange(files.Take(max + 1).Select(f => NghiemThuRig.Call(LibraryFamilyTools.LoadFamily, Load(library, f))));
                first.Add("@say Xong.");
                Turn one = await rig.SayAsync("Nạp " + Id(max + 1) + " ghế từ thư viện", first, true);
                Assert.Equal(files.Count, one.Tool(LibraryFamilyTools.FindLibraryFamilies).Json["families"].Items.Count());
                List<ToolMemory> loads = one.Tools.Where(t => t.Tool == LibraryFamilyTools.LoadFamily).ToList();
                Assert.Equal(max + 1, loads.Count);
                Assert.All(loads.Take(max), t => Assert.False(t.IsError, t.Text));
                Assert.True(loads[max].IsError);
                Assert.Contains("already loaded " + Id(max) + " families", loads[max].Text);
                Assert.Equal(max, rig.Revit.FamilyLibrary.LoadsInTurn);
                Assert.Equal(max, one.Committed.Count);

                // Lượt 2 (khách gửi tin mới): khung chat báo lượt mới, số lần nạp về 0 rồi đếm tiếp; kết quả tìm của lượt trước vẫn nhớ.
                Turn two = await rig.SayAsync(
                    "Nạp nốt hai ghế còn lại",
                    NghiemThuRig.Call(LibraryFamilyTools.LoadFamily, Load(library, files[max])),
                    NghiemThuRig.Call(LibraryFamilyTools.LoadFamily, Load(library, files[max + 1])),
                    "@say Xong.");
                Assert.All(two.Tools, t => Assert.False(t.IsError, t.Text));
                Assert.Equal(2, rig.Revit.FamilyLibrary.LoadsInTurn);
                Assert.Equal(files.Count, rig.Revit.M5LoadedFiles.Count);
            }
        }

        [Fact]
        public void Static_ChiKhungChatDatLaiSoLanNap_CungChoBaoLuotMoiChoCong()
        {
            // Đặt số lần nạp về 0 nới trần "10 lần mỗi tin nhắn": chỉ làm lúc khách gửi tin mới, cùng chỗ cổng an toàn biết lượt mới
            // (SafetyServices.Guard, lớp chặn lần chạy đầu gọi sau khi khách đã đồng ý). Không lệnh, MCP server hay skill nào gọi được.
            List<(string Rel, string Code)> src = StaticSources.Of(StaticSources.AllProjects).ToList();
            Assert.Equal(
                new[] { "src/AIchatREVIT.Addin/SafetyServices.cs", "src/AIchatREVIT.Tools.Core/Library/FamilyLibrarySession.cs" },
                src.Where(s => s.Code.Contains("NewChatMessage(")).Select(s => s.Rel).OrderBy(r => r, StringComparer.Ordinal).ToArray());
            string services = Regex.Replace(src.Single(s => s.Rel == "src/AIchatREVIT.Addin/SafetyServices.cs").Code, @"\s+", " ");
            Assert.Single(Regex.Matches(services, @"\bNewChatMessage\(").Cast<Match>());
            Assert.Contains(
                "new GuardedChatBackend(backend, () => firstRun.IsComplete, Notices, () => { gate.BeginTurn(); FamilyLibrarySession.Shared.NewChatMessage(); })",
                services);

            // Bản Revit thật dùng đúng bộ chung đó.
            string backend = src.Single(s => s.Rel == "src/AIchatREVIT.Tools/RevitBackend.M5.cs").Code;
            Assert.Contains("FamilyLibrary => FamilyLibrarySession.Shared", backend);
        }

        private static int CurtainWallCount(FakeRevit revit) => revit.Elements.Count(e => !e.IsType && e.Category == "Walls" && e.Extra.ContainsKey("m4.curtain"));

        private static string Id(long value) => value.ToString(CultureInfo.InvariantCulture);

        private static string Load(M5Library library, string rfa) => "{\"library\":\"" + library.Name + "\",\"rfa\":\"" + rfa + "\"}";

        private static string Lamps(long wallId, int count) =>
            "{\"family_type\":\"M_Wall Lamp: Standard\",\"instances\":["
            + string.Join(",", Enumerable.Range(0, count).Select(i => "{\"host_id\":" + Id(wallId) + ",\"along_mm\":" + Id(500 + (i * 400)) + ",\"elevation_mm\":1800}"))
            + "]}";

        private static string Walls(int count) =>
            "{\"level\":\"Level 1\",\"height_mm\":3000,\"segments\":["
            + string.Join(",", Enumerable.Range(0, count).Select(i => "{\"start\":{\"x_mm\":0,\"y_mm\":" + Id(i * 1000) + "},\"end\":{\"x_mm\":5000,\"y_mm\":" + Id(i * 1000) + "}}"))
            + "]}";
    }
}
