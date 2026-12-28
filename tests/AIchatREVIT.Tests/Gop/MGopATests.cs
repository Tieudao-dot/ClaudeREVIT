using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Chat.Tables;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Skills;
using AIchatREVIT.Tests.Mcp;
using AIchatREVIT.Tests.NghiemThu;
using AIchatREVIT.Tests.Skills;
using AIchatREVIT.Tests.Tools;
using AIchatREVIT.Tests.Tools.M0;
using AIchatREVIT.Tests.Tools.M1;
using AIchatREVIT.Tests.Tools.M2;
using AIchatREVIT.Tests.Tools.Nc0;
using AIchatREVIT.Tools.Core;
using Xunit;
using Xunit.Abstractions;

namespace AIchatREVIT.Tests.Gop
{
    /// <summary>
    /// Bước gộp GA của đợt nâng cấp 2 (<c>rvt/m-gop-a</c>): chỗ giao nhau giữa lượt A của đợt 2 (M0 đường lệnh xuất, M1 sửa hàng
    /// loạt / đánh số, M2 xuất bản, M3 cầu thang xoắn / theo nét) và đợt 1 tới N10 (ngưỡng cộng dồn mỗi lượt, cầu thang N2 với tên
    /// Transaction bên trong, "Xem trước", nhật ký lệnh). Chạy qua đường thật của <see cref="NghiemThuRig"/> (khung chat, Claude Code
    /// giả, MCP HTTP 127.0.0.1 có Bearer, cổng Xem trước bọc cổng an toàn thật, nhật ký lệnh ghi file, Revit giả). Chi tiết ở
    /// <c>docs/ban-giao/m-gop-a.md</c>.
    /// </summary>
    public sealed class MGopATests
    {
        /// <summary>Lệnh lượt A của đợt 2, theo thứ tự đăng ký ở <see cref="ToolGroups"/>.</summary>
        private static readonly string[] LuotA =
        {
            BulkTools.FindElements, BulkTools.ChangeTypes, BulkTools.SetParametersByFilter, NumberingTools.RenumberElements,
            ExportSheetTools.ExportSheets, ExportIfcTools.ExportIfc, ExportScheduleTools.ExportSchedules,
            StairsSpiralTools.CreateSpiralStairs, StairsSketchTools.CreateSketchedStairs,
        };

        private const string FourWalls = "{\"level\":\"Level 1\",\"height_mm\":3000,\"segments\":["
            + "{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":10000,\"y_mm\":0}},"
            + "{\"start\":{\"x_mm\":10000,\"y_mm\":0},\"end\":{\"x_mm\":10000,\"y_mm\":8000}},"
            + "{\"start\":{\"x_mm\":10000,\"y_mm\":8000},\"end\":{\"x_mm\":0,\"y_mm\":8000}},"
            + "{\"start\":{\"x_mm\":0,\"y_mm\":8000},\"end\":{\"x_mm\":0,\"y_mm\":0}}]}";

        private readonly ITestOutputHelper _output;

        public MGopATests(ITestOutputHelper output)
        {
            _output = output;
        }

        [Fact]
        public async Task ToolsList_DuLenhCaHaiDot_DungTenDungThuTu_DuoiTran()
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

                    // Đúng thứ tự đăng ký: lệnh đợt 1 (core, nc1…nc6), rồi lượt A của đợt 2, rồi hai lệnh skill.
                    List<string> registered = ToolGroups.All.SelectMany(g => g.Tools).Select(t => t.Name).ToList();
                    Assert.Equal(registered.Concat(new[] { SkillToolProvider.ListSkillsName, SkillToolProvider.ReadSkillName }), names);
                    Assert.Equal(names.Count, names.Distinct(StringComparer.Ordinal).Count());
                    // Lượt B (M4, M5, nhóm "m4-…", "m5-…") đăng ký sau lượt A: 9 lệnh lượt A nằm cuối phần trước lượt B.
                    // Đợt LV1 (nhóm "lv…-") đăng ký sau cùng, sau đợt 2: bỏ chúng khỏi phần so thứ tự của đợt 2.
                    int lvTools = ToolGroups.All.Where(g => IsLv(g.Name)).Sum(g => g.Tools.Count);
                    List<string> registeredDot2 = registered.Take(registered.Count - lvTools).ToList();
                    List<string> luotB = ToolGroups.All.Where(g => IsLuotB(g.Name)).SelectMany(g => g.Tools).Select(t => t.Name).ToList();
                    List<string> beforeB = registeredDot2.Take(registeredDot2.Count - luotB.Count).ToList();
                    Assert.Equal(luotB, registeredDot2.Skip(beforeB.Count));
                    Assert.Equal(LuotA, beforeB.Skip(beforeB.Count - LuotA.Length));

                    // Nhóm của đợt 2 tên "m<k>-…", đăng ký sau mọi nhóm đợt 1.
                    List<string> groups = ToolGroups.All.Select(g => g.Name).ToList();
                    Assert.Equal(new[] { "m1-bulk", "m1-numbering", "m2-export", "m3-stairs" }, groups.Where(g => IsDot2(g) && !IsLuotB(g)).ToArray());
                    Assert.True(groups.FindLastIndex(g => !IsDot2(g) && !IsLv(g)) < groups.FindIndex(IsDot2));

                    // Đợt 1 còn đủ (một mẫu mỗi đợt có lệnh): không lệnh nào mất khi gộp.
                    foreach (string tool in new[]
                    {
                        ToolNames.CreateWalls, ToolNames.ListElements, TransformTools.RotateElements, StairsTools.CreateStairs, ViewTools.ListViews,
                        AnnotationTools.CreateDimensions, CheckTools.CheckModel, ViewImageTools.GetViewImage, CadTools.ReadCadLines,
                    })
                    {
                        Assert.Single(names, n => n == tool);
                    }

                    // Lệnh xuất đúng tiền tố (đường M0); lệnh ghi / xuất mới đều có cờ ghi để đi qua cổng an toàn và Xem trước.
                    List<ToolSpec> catalog = ToolCatalog.CreateAll().ToList();
                    Assert.All(LuotA.Skip(1), n => Assert.True(catalog.Single(t => t.Name == n).Writes, n));
                    Assert.False(catalog.Single(t => t.Name == BulkTools.FindElements).Writes);
                    Assert.Equal(
                        new[] { ExportSheetTools.ExportSheets, ExportIfcTools.ExportIfc, ExportScheduleTools.ExportSchedules },
                        names.Where(n => n.StartsWith(WriteIntent.ExportToolPrefix, StringComparison.Ordinal)).ToArray());

                    int length = list.ToJson().Length;
                    int writes = catalog.Count(t => t.Writes);
                    int dot2 = LuotA.Sum(n => list.Items.Single(t => t["name"].AsString == n).ToJson().Length + 1);
                    _output.WriteLine("tools/list sau GA: " + names.Count + " lệnh (" + catalog.Count + " lệnh Revit: " + (catalog.Count - writes) + " đọc, "
                        + writes + " ghi / xuất; + 2 lệnh skill), " + length + " ký tự (trần " + ToolListSnapshotTests.MaxToolListChars
                        + ", còn " + (ToolListSnapshotTests.MaxToolListChars - length) + "); 9 lệnh lượt A: " + dot2 + " ký tự.");
                    // Bước GB chốt: 44 lệnh sau lượt A (42 Revit + 2 skill), lượt B thêm đúng 6 (M4 3, M5 3) = 50.
                    Assert.Equal(6, luotB.Count);
                    Assert.Equal(44, names.Count - luotB.Count - lvTools);
                    Assert.Equal(50, names.Count - lvTools);
                    Assert.True(length < ToolListSnapshotTests.MaxToolListChars,
                        "tools/list qua MCP dài " + length + " ký tự, trần " + ToolListSnapshotTests.MaxToolListChars + ": rút gọn mô tả lệnh mới");
                }
            }
        }

        [Fact]
        public async Task XemTruoc_ChanMoiLenhGhiVaXuatMoi_KhongHoi_KhongFileXuat_MoHinhKhongDoi()
        {
            using (var temp = new M0TempFolder())
            using (var rig = new NghiemThuRig())
            {
                rig.Revit.ExportBaseFolder = temp.Sub("Documents");
                Dictionary<string, string> samples = rig.OnMain(r => WriteToolSamples.Create(r));
                List<string> newWrites = LuotA.Where(samples.ContainsKey).ToList();
                Assert.Equal(LuotA.Skip(1), newWrites); // mọi lệnh ghi / xuất mới đều có mẫu (find_elements chỉ đọc)
                string before = rig.OnMain(r => r.Fingerprint());
                int undo = rig.OnMain(r => r.UndoSteps);

                rig.Chat.TogglePreviewCommand.Execute(null);
                Assert.True(rig.Chat.IsPreviewMode);
                var script = new List<string> { NghiemThuRig.Call(BulkTools.FindElements, "{\"category\":\"door\"}") };
                script.AddRange(newWrites.Select(n => NghiemThuRig.Call(n, samples[n])));
                script.Add("@say Sẽ làm các bước trên.");
                Turn preview = await rig.SayAsync("Đổi loại cửa, đánh số, đặt thông số, xuất PDF / IFC / Excel và vẽ hai cầu thang", script, true);

                Assert.False(preview.Tool(BulkTools.FindElements).IsError, preview.Tool(BulkTools.FindElements).Text); // lệnh đọc vẫn chạy
                foreach (string tool in newWrites)
                {
                    ToolMemory blocked = preview.Tool(tool);
                    Assert.True(blocked.IsError, tool + ": " + blocked.Text);
                    Assert.Contains(PreviewTexts.RefusalPrefix, blocked.Text);
                    Assert.Equal(CommandOutcome.Refused, preview.Log.Single(e => e.Tool == tool).Outcome);
                }

                Assert.Empty(preview.Committed);
                Assert.Empty(preview.RolledBack);
                Assert.Empty(preview.Asked); // kể cả export_ifc (luôn hỏi khi chạy thật)
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
                Assert.Equal(undo, rig.OnMain(r => r.UndoSteps));
                Assert.Equal(0, rig.Gate.UnconfirmedInTurn);
                Assert.Equal(0, rig.Gate.ExportsInTurn); // lệnh xuất bị chặn không tính vào 10 lệnh xuất mỗi lượt
                Assert.Empty(rig.Revit.ExportedFiles);
                Assert.Empty(rig.Revit.M2ExportCalls);
                Assert.Empty(M2TestModel.AllFiles(rig.Revit));
                Assert.Equal(newWrites.Count, rig.Chat.PreviewLines.Count);

                // Đối chứng: tắt Xem trước thì cùng lệnh xuất chạy thật, có file trong thư mục xuất.
                rig.Chat.TogglePreviewCommand.Execute(null);
                Assert.False(rig.Chat.IsPreviewMode);
                Turn real = await rig.SayAsync("Xuất PDF sheet mẫu", NghiemThuRig.Call(ExportSheetTools.ExportSheets, samples[ExportSheetTools.ExportSheets]), "@say Xong.");
                Assert.False(real.Tool(ExportSheetTools.ExportSheets).IsError, real.Tool(ExportSheetTools.ExportSheets).Text);
                Assert.NotEmpty(M2TestModel.AllFiles(rig.Revit));
                Assert.Equal(1, rig.Gate.ExportsInTurn);
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
            }
        }

        [Fact]
        public async Task NguongLuot_CongDonQuaLenhM1VaLenhCu_LenhXuatKhongTinh()
        {
            using (var temp = new M0TempFolder())
            using (var rig = new NghiemThuRig())
            {
                rig.Revit.ExportBaseFolder = temp.Sub("Documents");
                string pdf = rig.OnMain(r => WriteToolSamples.Create(r)[ExportSheetTools.ExportSheets]);
                List<FakeElement> doors = rig.OnMain(r =>
                {
                    M1Scene.AddD2(r);
                    return M1Scene.Doors(r, 30, x0: 300000);
                });
                List<FakeElement> windows = rig.OnMain(r => M1Scene.Windows(r, 30, x0: 300000, y: 5000));
                int walls = rig.OnMain(r => r.ElementsOf("Walls").Count());

                // Lượt 1: 30 tường (lệnh cũ) → xuất PDF (không cộng) → đổi loại 30 cửa (M1): 30 + 30 vượt 50 nên hỏi, kèm "30 trước đó".
                Turn first = await rig.SayAsync(
                    "Vẽ 30 tường, xuất PDF rồi đổi 30 cửa sang D2",
                    NghiemThuRig.Call(ToolNames.CreateWalls, Walls(30)),
                    NghiemThuRig.Call(ExportSheetTools.ExportSheets, pdf),
                    NghiemThuRig.Call(BulkTools.ChangeTypes, "{\"element_ids\":" + M1Scene.Ids(doors) + ",\"new_type\":\"" + M1Scene.D2 + "\"}"),
                    "@say Xong.");
                Assert.All(first.Tools, t => Assert.False(t.IsError, t.ToString()));
                WriteIntent asked = Assert.Single(first.Asked);
                Assert.Equal(BulkTools.ChangeTypes, asked.ToolName);
                Assert.Equal(30, asked.ElementCount);
                Assert.Equal(30, asked.EarlierInTurn);
                Assert.Equal(0, rig.Gate.UnconfirmedInTurn); // khách bấm Có: đếm lại từ đầu
                Assert.Equal(1, rig.Gate.ExportsInTurn);

                // Lượt 2 (đếm lại từ 0): đặt thông số 30 cửa sổ (M1) không hỏi; thêm 30 tường thì hỏi; khách bấm Không thì tường không vẽ.
                rig.Confirmation.Answer = false;
                Turn second = await rig.SayAsync(
                    "Ghi chú 30 cửa sổ rồi vẽ thêm 30 tường",
                    NghiemThuRig.Call(BulkTools.SetParametersByFilter, "{\"element_ids\":" + M1Scene.Ids(windows) + ",\"changes\":[{\"parameter\":\"Comments\",\"value\":\"GA\"}]}"),
                    NghiemThuRig.Call(ToolNames.CreateWalls, Walls(30, 100000)),
                    "@say Xong.");
                Assert.False(second.Tool(BulkTools.SetParametersByFilter).IsError, second.Tool(BulkTools.SetParametersByFilter).Text);
                Assert.True(second.Tool(ToolNames.CreateWalls).IsError);
                WriteIntent refused = Assert.Single(second.Asked);
                Assert.Equal(ToolNames.CreateWalls, refused.ToolName);
                Assert.Equal(30, refused.EarlierInTurn);
                Assert.Equal(new[] { ToolNames.TransactionName(BulkTools.SetParametersByFilter) }, second.Committed);
                Assert.Equal(walls + 30, rig.OnMain(r => r.ElementsOf("Walls").Count())); // chỉ 30 tường của lượt 1
                Assert.Equal(0, rig.Gate.ExportsInTurn);
            }
        }

        [Fact]
        public async Task CauThangM3_CungLuotVoiLenhGhiDot1_MoiLenhMotBuocHoanTac()
        {
            using (var rig = new NghiemThuRig())
            {
                var tracker = new PromptModelTracker(ToolNames.TransactionPrefix);
                rig.Chat.AttachPromptTools(tracker, new PathPicker());
                Dictionary<string, string> samples = rig.OnMain(r => WriteToolSamples.Create(r));
                string before = rig.OnMain(r => r.Fingerprint());
                int undo = rig.OnMain(r => r.UndoSteps);
                string[] order = { ToolNames.CreateWalls, StairsSpiralTools.CreateSpiralStairs, StairsTools.CreateStairs, StairsSketchTools.CreateSketchedStairs };

                Turn turn = await rig.SayAsync(
                    "Vẽ tường bao, một cầu thang xoắn, một cầu thang thẳng và một cầu thang chữ L",
                    NghiemThuRig.Call(ToolNames.CreateWalls, FourWalls),
                    NghiemThuRig.Call(StairsSpiralTools.CreateSpiralStairs, samples[StairsSpiralTools.CreateSpiralStairs]),
                    NghiemThuRig.Call(StairsTools.CreateStairs, samples[StairsTools.CreateStairs]),
                    NghiemThuRig.Call(StairsSketchTools.CreateSketchedStairs, samples[StairsSketchTools.CreateSketchedStairs]),
                    "@say Xong.");
                Assert.All(turn.Tools, t => Assert.False(t.IsError, t.ToString()));
                Assert.Empty(turn.Asked); // 4 + 1 + 1 + 1 phần tử: dưới ngưỡng cộng dồn
                Assert.Equal(7, rig.Gate.UnconfirmedInTurn);

                // Mỗi lệnh đúng một bước Ctrl+Z mang tên của lệnh, kể cả ba lệnh cầu thang (scope sửa cầu thang của N2, M3 dùng lại).
                Assert.Equal(order.Select(ToolNames.TransactionName), turn.Committed);
                Assert.Equal(undo + order.Length, rig.OnMain(r => r.UndoSteps));
                foreach (string tool in new[] { StairsSpiralTools.CreateSpiralStairs, StairsSketchTools.CreateSketchedStairs })
                {
                    JsonValue result = turn.Tool(tool).Json;
                    Assert.Contains(ToolNames.TransactionName(tool), result["undo"].AsString);
                }

                // Revit báo cả tên Transaction bên trong của mỗi cầu thang (N10: không mang tiền tố của add-in): câu nhắc Ctrl+Z vẫn đếm
                // đúng 4 bước cho 4 lệnh.
                var reported = new List<string>();
                foreach (string tool in order)
                {
                    if (tool != ToolNames.CreateWalls)
                    {
                        string inner = ToolNames.InnerTransactionName(tool);
                        Assert.False(inner.StartsWith(ToolNames.TransactionPrefix, StringComparison.Ordinal), inner);
                        tracker.OnTransactions(ModelChangeKind.Committed, new[] { inner });
                        reported.Add(inner);
                    }

                    reported.Add(ToolNames.TransactionName(tool));
                }

                tracker.OnTransactions(ModelChangeKind.Committed, reported);
                Assert.Equal(order.Length, tracker.AddinUndoSteps);
                rig.Chat.RedoLastCommand.Execute(null);
                Assert.Equal(ChatTexts.RedoUndoHint(order.Length), rig.Chat.PromptNotice);

                // Bốn Ctrl+Z bỏ đúng bốn lệnh theo thứ tự ngược, mô hình về như trước lượt.
                foreach (string tool in Enumerable.Reverse(order))
                {
                    Assert.Equal(ToolNames.TransactionName(tool), rig.Undo());
                }

                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
            }
        }

        [Fact]
        public async Task NhatKyLenh_GhiLenhXuat_KhongGhiNoiDungFile()
        {
            const string Secret = "NOI-DUNG-O-BANG-GA-7731";
            using (var temp = new M0TempFolder())
            using (var rig = new NghiemThuRig())
            {
                rig.Revit.ExportBaseFolder = temp.Sub("Documents");
                rig.OnMain(r =>
                {
                    FakeElement schedule = r.Nc3AddSchedule("Bang Cua GA", Nc3ScheduleCategory.Doors);
                    r.M2SetScheduleRows(schedule, new[] { "Mark", "Comments" }, new[] { new[] { "D1", Secret }, new[] { "D2", "Bình thường" } });
                    return 0;
                });

                Turn turn = await rig.SayAsync(
                    "Xuất bảng cửa ra Excel",
                    NghiemThuRig.Call(ExportScheduleTools.ExportSchedules, "{\"schedules\":[\"Bang Cua GA\"],\"name\":\"Bang cua\"}"),
                    "@say Đã xuất.");
                ToolMemory export = turn.Tool(ExportScheduleTools.ExportSchedules);
                Assert.False(export.IsError, export.Text);

                // File Excel có nội dung bảng (đối chứng)…
                string workbook = Assert.Single(M2TestModel.AllFiles(rig.Revit));
                Assert.Contains(M2XlsxReader.Open(workbook).Cells(0), c => c.Text == Secret);

                // …nhưng nhật ký lệnh (bản trong bộ nhớ và file trong logs\) chỉ có tên lệnh, đối số và kết quả, không có nội dung file.
                CommandLogEntry entry = turn.Log.Single(e => e.Tool == ExportScheduleTools.ExportSchedules);
                Assert.Equal(CommandOutcome.Success, entry.Outcome);
                Assert.Contains("Bang Cua GA", entry.Arguments);
                Assert.DoesNotContain(Secret, entry.Arguments);
                Assert.DoesNotContain(Secret, entry.Message ?? string.Empty);
                string[] logFiles = Directory.GetFiles(rig.LogDirectory, "*", SearchOption.AllDirectories);
                Assert.NotEmpty(logFiles);
                string logs = string.Concat(logFiles.Select(File.ReadAllText));
                Assert.Contains(ExportScheduleTools.ExportSchedules, logs);
                Assert.DoesNotContain(Secret, logs);
                Assert.DoesNotContain("PK\u0003\u0004", logs); // không chép gói .xlsx vào nhật ký
            }
        }

        /// <summary>Nhóm của đợt LV1 (nâng cấp lệnh vẽ): tên bắt đầu "lv<số>-".</summary>
        private static bool IsLv(string group) => group.StartsWith("lv", StringComparison.Ordinal) && group.Length > 2 && char.IsDigit(group[2]);

        private static bool IsDot2(string group) => group.Length > 2 && group[0] == 'm' && char.IsDigit(group[1]);

        /// <summary>Bước M5: nhóm của lượt B (M4, M5) đăng ký sau lượt A; test này chỉ kiểm phần lượt A.</summary>
        private static bool IsLuotB(string group) => group.StartsWith("m4-", StringComparison.Ordinal) || group.StartsWith("m5-", StringComparison.Ordinal);

        private static string Walls(int count, int y0 = 0) =>
            "{\"level\":\"Level 1\",\"height_mm\":3000,\"segments\":["
            + string.Join(",", Enumerable.Range(0, count).Select(i => "{\"start\":{\"x_mm\":0,\"y_mm\":" + (y0 + (i * 1000)) + "},\"end\":{\"x_mm\":5000,\"y_mm\":" + (y0 + (i * 1000)) + "}}"))
            + "]}";

        private sealed class PathPicker : ITablePicker
        {
            public string? Path { get; set; }

            public string? PickTableFile() => Path;
        }
    }
}
