using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Tables;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Skills;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tests.Chat.History;
using AIchatREVIT.Tests.Mcp;
using AIchatREVIT.Tests.NghiemThu;
using AIchatREVIT.Tests.Skills;
using AIchatREVIT.Tests.Tools;
using AIchatREVIT.Tests.Tools.Nc0;
using AIchatREVIT.Tools.Core;
using Xunit;
using Xunit.Abstractions;

namespace AIchatREVIT.Tests.Gop
{
    /// <summary>
    /// Bước gộp hai làn của đợt nâng cấp (N10, phần 1): chỗ giao nhau giữa làn lệnh Revit (N0–N6, khép K2) và làn khung chat
    /// (N7–N9, khép K3). Đi qua đường thật của <see cref="NghiemThuRig"/> (khung chat, Claude Code giả, MCP HTTP 127.0.0.1 có Bearer,
    /// cổng an toàn thật, Revit giả): lệnh mới của làn lệnh gọi từ khung chat có lịch sử (N7) và bảng đính kèm (N8); kết quả thu
    /// gọn (<c>result_cut</c>, K2) lưu nguyên vào lịch sử; ngưỡng cộng dồn trong lượt; câu nhắc Ctrl+Z (N8) với lệnh cầu thang (N2);
    /// số lệnh và độ dài <c>tools/list</c>.
    /// </summary>
    public sealed class NcGop4Tests
    {
        private static readonly ProjectIdentity FileA = Docs.File("doc:1", @"D:\DuAn\NhaXuong.rvt", "44444444-0000-4000-8000-0000000000a4");

        private readonly ITestOutputHelper _output;

        public NcGop4Tests(ITestOutputHelper output)
        {
            _output = output;
        }

        [Fact]
        public async Task LenhLanLenh_QuaKhungChatCoLichSu_KetQuaThuGonLuuNguyenVanVaoLichSu()
        {
            using (var rig = new NghiemThuRig(extraTools: new[] { HugeWriteTool() }))
            {
                ChatHistoryController history = AttachHistory(rig);
                history.ActivateDocument(FileA);

                // Lệnh mới của làn lệnh (dầm, N2) gặp 5 000 cảnh báo Revit dài: kết quả vẫn là JSON hợp lệ dưới trần, có tổng số.
                rig.Revit.WarningsToReport.AddRange(Enumerable.Range(1, 5000).Select(i => "Beam warning " + i + ": " + new string('w', 120)));
                string beams = rig.OnMain(r => WriteToolSamples.Create(r)[BeamTools.CreateBeams]);
                Turn first = await rig.SayAsync("Đặt 2 dầm", NghiemThuRig.Call(BeamTools.CreateBeams, beams), "@say-last");
                ToolMemory beamResult = first.Tool(BeamTools.CreateBeams);
                Assert.False(beamResult.IsError, beamResult.Text);
                Assert.True(beamResult.Text.Length < ToolLimits.MaxResultChars);
                Assert.Equal(5000, beamResult.Json["warnings_count"].AsInt64);
                Assert.Equal(beamResult.Text, first.Answer.Text);
                Assert.Equal(new[] { ToolNames.TransactionName(BeamTools.CreateBeams) }, first.Committed);
                rig.Revit.WarningsToReport.Clear();

                // Lệnh ghi có kết quả quá trần: ResultFit thu gọn (khoá result_cut), Claude đọc được, khung chat hiện được.
                Turn second = await rig.SayAsync("Lệnh thử kết quả rất dài", NghiemThuRig.Call(HugeToolName, "{}"), "@say-last");
                ToolMemory huge = second.Tool(HugeToolName);
                Assert.False(huge.IsError, huge.Text);
                Assert.True(huge.Text.Length < ToolLimits.MaxResultChars);
                Assert.True(huge.Json[ResultFit.CutKey].HasValue, huge.Text.Substring(0, Math.Min(300, huge.Text.Length)));
                Assert.Equal(huge.Text, second.Answer.Text);

                // Lịch sử lưu nguyên văn cả hai câu trả lời (JSON đọc lại được, còn result_cut / warnings_count).
                history.Flush();
                HistoryLoadResult loaded = new ChatHistoryStore(rig.DataDirectory).Load(FileA.HistoryCode!, FileA.CreationGuid);
                Assert.Equal(HistoryLoadStatus.Loaded, loaded.Status);
                List<string> answers = loaded.Record!.Messages.Where(m => m.Role == HistoryRole.Assistant).Select(m => m.Text).ToList();
                Assert.Equal(new[] { beamResult.Text, huge.Text }, answers);
                Assert.True(JsonParser.Parse(answers[1])[ResultFit.CutKey].HasValue);
                Assert.Equal(5000, JsonParser.Parse(answers[0])["warnings_count"].AsInt64);
                Assert.Empty(rig.Revit.WrongThreadCalls);
            }
        }

        [Fact]
        public async Task DinhKemBang_ClaudeGoiLenhGhiLanLenh_CongDonNguongTrongLuot_LuotSauDemLai()
        {
            using (var rig = new NghiemThuRig())
            using (var temp = new TempDirectory())
            {
                var tracker = new PromptModelTracker(ToolNames.TransactionPrefix);
                var picker = new PathPicker();
                rig.Chat.AttachPromptTools(tracker, picker);

                // Bảng 60 dầm (đầu, cuối, mm) kiểu Việt Nam: chấm phẩy, dấu phẩy thập phân.
                var csv = new StringBuilder("Dầm;X1;Y1;X2;Y2\r\n");
                for (int i = 0; i < 60; i++)
                {
                    csv.Append("D").Append(i + 1).Append(';').Append("300000").Append(';').Append(Vn(i * 1000.5)).Append(';').Append("306000").Append(';').Append(Vn(i * 1000.5)).Append("\r\n");
                }

                picker.Path = Path.Combine(temp.Path, "dam.csv");
                File.WriteAllText(picker.Path, csv.ToString(), new UTF8Encoding(true));
                rig.Chat.InputText = "Đặt dầm 300×600 ở Level 2 theo bảng:";
                rig.Chat.AttachTableCommand.Execute(null);
                await rig.Chat.CurrentTableRead;
                Assert.True(rig.Chat.HasPendingTable, rig.Chat.PromptNotice);
                rig.Chat.InsertTableCommand.Execute(null);
                string sent = rig.Chat.InputText;
                Assert.Contains("| D60 | 300000 | 59029.5 | 306000 | 59029.5 |", sent);

                // Một lượt: Claude chia bảng làm hai lời gọi 30 dầm. Riêng mỗi lời gọi dưới ngưỡng 50, cộng dồn 60 thì lời gọi thứ hai hỏi.
                Turn turn = await rig.SayAsync(
                    sent,
                    "@echo-stdin",
                    NghiemThuRig.Call(BeamTools.CreateBeams, Beams(0, 30)),
                    NghiemThuRig.Call(BeamTools.CreateBeams, Beams(30, 60)),
                    "@say Đã đặt 60 dầm theo bảng.");
                Assert.Contains("| D1 | 300000 | 0 | 306000 | 0 |", turn.Messages.First(m => m.IsAssistant).Text);
                Assert.All(turn.Tools, t => Assert.False(t.IsError, t.Text));
                WriteIntent asked = Assert.Single(turn.Asked);
                Assert.Equal(BeamTools.CreateBeams, asked.ToolName);
                Assert.Equal(30, asked.EarlierInTurn);
                Assert.Equal(30, asked.ElementCount);
                Assert.Equal(2, turn.Committed.Count);
                Assert.Equal(60, rig.OnMain(r => r.ElementsOf("Structural Framing").Count()));
                Assert.DoesNotContain(turn.Log, e => e.Arguments.Contains("D60")); // bảng nằm trong tin nhắn, không vào nhật ký lệnh

                // Khách từ chối ở lượt sau: lượt mới đếm lại từ 0 nên 30 dầm không hỏi; 30 + 30 thì hỏi, bấm Không thì mô hình không đổi.
                rig.Confirmation.Answer = false;
                string before = rig.OnMain(r => r.Fingerprint());
                Turn next = await rig.SayAsync(
                    "Thêm hai dãy dầm nữa",
                    NghiemThuRig.Call(BeamTools.CreateBeams, Beams(100, 130)),
                    NghiemThuRig.Call(BeamTools.CreateBeams, Beams(130, 160)),
                    "@say Xong.");
                Assert.False(next.Tools[0].IsError, next.Tools[0].Text);
                Assert.True(next.Tools[1].IsError);
                Assert.Equal(30, Assert.Single(next.Asked).EarlierInTurn);
                Assert.Single(next.Committed);
                Assert.NotEqual(before, rig.OnMain(r => r.Fingerprint()));
                Assert.Equal(90, rig.OnMain(r => r.ElementsOf("Structural Framing").Count()));
            }
        }

        [Fact]
        public async Task CauNhacCtrlZ_LenhCauThang_MotBuocChoMotLenh_DuRevitBaoCaTransactionBenTrong()
        {
            using (var rig = new NghiemThuRig())
            {
                var tracker = new PromptModelTracker(ToolNames.TransactionPrefix);
                rig.Chat.AttachPromptTools(tracker, new PathPicker());
                string stairs = rig.OnMain(r => WriteToolSamples.Create(r)[StairsTools.CreateStairs]);
                Turn turn = await rig.SayAsync("Tạo một cầu thang", NghiemThuRig.Call(StairsTools.CreateStairs, stairs), "@say Xong.");
                Assert.Equal(new[] { ToolNames.TransactionName(StairsTools.CreateStairs) }, turn.Committed);

                // Revit có thể báo Transaction bên trong StairsEditScope ở sự kiện riêng và cùng sự kiện với scope: tên bên trong
                // (ToolNames.InnerTransactionName) không mang tiền tố của add-in nên không được đếm.
                string inner = ToolNames.InnerTransactionName(StairsTools.CreateStairs);
                Assert.False(inner.StartsWith(ToolNames.TransactionPrefix, StringComparison.Ordinal));
                tracker.OnTransactions(ModelChangeKind.Committed, new[] { inner });
                tracker.OnTransactions(ModelChangeKind.Committed, new[] { inner, turn.Committed[0] });
                rig.Chat.RedoLastCommand.Execute(null);
                Assert.Equal(ChatTexts.RedoUndoHint(1), rig.Chat.PromptNotice);

                // Một Ctrl+Z bỏ cả cầu thang; Revit báo hoàn tác (có thể kèm tên bên trong) thì hết bước cần nhắc.
                Assert.Equal(turn.Committed[0], rig.Undo());
                tracker.OnTransactions(ModelChangeKind.Undone, new[] { turn.Committed[0], inner });
                Assert.Equal(0, tracker.AddinUndoSteps);
                rig.Chat.InputText = string.Empty;
                rig.Chat.RedoLastCommand.Execute(null);
                Assert.False(rig.Chat.HasPromptNotice);
            }
        }

        [Fact]
        public async Task McpToolsList_DuLenhCuaHaiLan_DemSoLenh_VaDuoiTranDoDai()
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
                    List<ToolSpec> catalog = ToolCatalog.CreateAll().ToList();
                    Assert.Equal(catalog.Select(t => t.Name).Concat(new[] { SkillToolProvider.ListSkillsName, SkillToolProvider.ReadSkillName }), names);
                    Assert.Equal(names.Count, names.Distinct(StringComparer.Ordinal).Count());

                    // Đủ lệnh của làn lệnh (N1–N6) — làn khung chat (N7–N9) không thêm lệnh.
                    foreach (string tool in new[]
                    {
                        TransformTools.RotateElements, TransformTools.MirrorElements, OpeningTools.CreateOpenings, RoomTools.CreateRooms, BeamTools.CreateBeams,
                        RoofTools.CreateRoof, StairsTools.CreateStairs, AnnotationTools.CreateDimensions, AnnotationTools.TagElements,
                    })
                    {
                        Assert.Single(names, n => n == tool);
                    }

                    int length = list.ToJson().Length;
                    int writes = catalog.Count(t => t.Writes);
                    _output.WriteLine("tools/list sau gộp hai làn: " + names.Count + " lệnh (" + catalog.Count + " lệnh Revit: " + (catalog.Count - writes) + " đọc, "
                        + writes + " ghi; + 2 lệnh skill), " + length + " ký tự (trần " + ToolListSnapshotTests.MaxToolListChars + ").");
                    // Bước gộp GA (đợt nâng cấp 2): nhánh này đã có thêm lệnh của đợt 2 (nhóm "m<k>-…"); 35 vẫn là số lệnh của hai làn đợt 1
                    // (kể cả 2 lệnh skill). Tổng của cả hai đợt kiểm ở Gop/MGopATests.
                    int dot2 = ToolGroups.All.Where(g => (g.Name.Length > 2 && g.Name[0] == 'm' && char.IsDigit(g.Name[1])) || Tools.Lv1.Lv1Registry.IsLv1(g.Name)).Sum(g => g.Tools.Count); // đợt 2 và đợt LV1 đều ngoài hai làn của đợt 1
                    Assert.Equal(35, names.Count - dot2);
                    Assert.True(length < ToolListSnapshotTests.MaxToolListChars,
                        "tools/list qua MCP dài " + length + " ký tự, trần " + ToolListSnapshotTests.MaxToolListChars + ": rút gọn mô tả lệnh");
                }
            }
        }

        [Fact]
        public void Static_BuildCopiesTheChecklistsOfBothLanes_AndTheInstallerTestKeepsTheirData()
        {
            string build = File.ReadAllText(RepoLayout.PathOf("build.ps1"));
            for (int n = 0; n <= 10; n++) // NC0–NC6 làn lệnh, NC7–NC9 làn khung chat, NC10 bước gộp (xem trước)
            {
                Assert.Contains("@('docs/checklist-nc" + n + ".md', 'HUONG-DAN-THU-NC" + n + ".md')", build);
                Assert.True(File.Exists(RepoLayout.PathOf("docs", "checklist-nc" + n + ".md")), "thiếu docs/checklist-nc" + n + ".md");
            }

            // Dữ liệu của hai làn mà gỡ cài đặt phải giữ: lịch sử (N7), công tắc lịch sử (N7), công tắc ảnh view (N6, đúng tên file
            // mà ViewImagePolicy ghi).
            string installerTest = File.ReadAllText(RepoLayout.PathOf("tests", "AIchatREVIT.InstallerTest", "test-installer.ps1"));
            Assert.Contains(@"'AIchatREVIT\" + ChatHistoryStore.FolderName + @"\", installerTest);
            Assert.Contains(@"'AIchatREVIT\settings\" + ChatHistorySettingsFile.FileName + "'", installerTest);
            Assert.Contains(@"'AIchatREVIT\settings\" + ViewImagePolicy.SettingsFileName + "'", installerTest);
        }

        private const string HugeToolName = "nc10_huge_write";

        /// <summary>Lệnh ghi thử: một phần tử, kết quả là mảng 20 000 mục (quá trần nhiều lần).</summary>
        private static ToolSpec HugeWriteTool() =>
            new ToolSpec(HugeToolName, "test", new ObjectSchema(), true, false, args => context =>
            {
                context.Write(new WriteIntent(HugeToolName, 1, false, "x"), w => 0);
                JsonValue items = JsonValue.NewArray();
                for (int i = 0; i < 20000; i++)
                {
                    items.Append(JsonValue.NewObject().Add("id", JsonValue.From(i)).Add("name", "phần tử " + i));
                }

                return JsonValue.NewObject().Add("created", JsonValue.From(20000)).Add("items", items);
            });

        private static ChatHistoryController AttachHistory(NghiemThuRig rig)
        {
            var history = new ChatHistoryController(new ChatHistoryStore(rig.DataDirectory), new MemoryChatHistorySettings(true), new ClaudeSessionMemory(rig.Backend));
            rig.Chat.AttachHistory(history);
            return history;
        }

        /// <summary>Dầm thứ <paramref name="from"/> tới trước <paramref name="to"/> của bảng (y = i × 1 000,5 mm).</summary>
        private static string Beams(int from, int to)
        {
            string segments = string.Join(",", Enumerable.Range(from, to - from).Select(i =>
                "{\"start\":{\"x_mm\":300000,\"y_mm\":" + Num(i * 1000.5) + "},\"end\":{\"x_mm\":306000,\"y_mm\":" + Num(i * 1000.5) + "}}"));
            return "{\"level\":\"Level 2\",\"beam_type\":\"300 x 600mm\",\"segments\":[" + segments + "]}";
        }

        private static string Num(double value) => value.ToString(CultureInfo.InvariantCulture);

        private static string Vn(double value) => Num(value).Replace('.', ',');

        private sealed class PathPicker : ITablePicker
        {
            public string? Path { get; set; }

            public string? PickTableFile() => Path;
        }
    }
}
