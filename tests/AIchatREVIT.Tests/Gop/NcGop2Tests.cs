using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Skills;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tests.Mcp;
using AIchatREVIT.Tests.Skills;
using AIchatREVIT.Tests.Tools;
using AIchatREVIT.Tests.Tools.Nc0;
using AIchatREVIT.Tests.Tools.Nc4;
using AIchatREVIT.Tests.Tools.Nc6;
using AIchatREVIT.Tools.Core;
using Xunit;
using Xunit.Abstractions;

namespace AIchatREVIT.Tests.Gop
{
    /// <summary>
    /// Bước gộp G2 của đợt nâng cấp (09/12/2026): N4 (kích thước, tag), N5 (kiểm lỗi mô hình), N6 (ảnh view, đường nét CAD) cùng
    /// nằm trên một nhánh với lượt 1. Kiểm chỗ giao nhau mà test riêng của từng đợt không thấy: thứ tự nhóm theo chỗ giữ, không
    /// trùng tên; ngưỡng hỏi lại cộng dồn trong một lượt khi lệnh ghi N4 xen lệnh đọc N6; <c>check_model</c> không coi tag,
    /// kích thước, ảnh, nét CAD là lỗi; <c>tools/list</c> thật vẫn dưới trần; file tạm của ảnh view không bị xoá xuyên lối tắt.
    /// </summary>
    public sealed class NcGop2Tests
    {
        private static readonly string[] Lot2Groups = { "nc4-annotation", "nc5-check", "nc6-view-image", "nc6-cad" };

        private static readonly string[] Lot2Tools =
        {
            AnnotationTools.CreateDimensions, AnnotationTools.TagElements,
            CheckTools.CheckModel,
            ViewImageTools.GetViewImage, CadTools.ReadCadLines,
        };

        /// <summary>Số lệnh Revit sau lượt 1 (16 lệnh cũ + 12 lệnh của N1, N2, N3; xem <see cref="NcGop1Tests"/>).</summary>
        private const int ToolsAfterLot1 = 28;

        private const int GroupsAfterLot1 = 10;

        private readonly ITestOutputHelper _output;

        public NcGop2Tests(ITestOutputHelper output)
        {
            _output = output;
        }

        [Fact]
        public void Catalog_IsLot1ThenN4N5N6_InTheOrderOfTheirPlaceholders_WithoutDuplicateNames()
        {
            // Nhóm của lượt sau (N7…) nối vào cuối: chỉ so tới hết lượt 2 để G3 không phải sửa test này.
            Assert.Equal(Lot2Groups, ToolGroups.All.Skip(GroupsAfterLot1).Take(Lot2Groups.Length).Select(g => g.Name));

            List<ToolSpec> tools = ToolCatalog.CreateAll().ToList();
            Assert.Equal(Lot2Tools, tools.Skip(ToolsAfterLot1).Take(Lot2Tools.Length).Select(t => t.Name));
            Assert.Equal(tools.Count, tools.Select(t => t.Name).Distinct(StringComparer.Ordinal).Count());
            Assert.Equal(tools.Count, ToolNames.All.Count);

            List<string> display = ToolGroups.All.SelectMany(g => g.Tools).Select(t => t.DisplayName).ToList();
            Assert.Equal(display.Count, display.Distinct(StringComparer.Ordinal).Count());
            foreach (string name in Lot2Tools)
            {
                Assert.False(string.IsNullOrWhiteSpace(ToolNames.DisplayNames[name]), name + " thiếu tên tiếng Việt");
            }

            // Lượt 2: hai lệnh ghi không phá (N4), ba lệnh chỉ đọc (N5, N6). Ảnh và CAD không qua cổng an toàn.
            List<ToolSpec> lot2 = tools.Skip(ToolsAfterLot1).Take(Lot2Tools.Length).ToList();
            Assert.Equal(new[] { AnnotationTools.CreateDimensions, AnnotationTools.TagElements }, lot2.Where(t => t.Writes).Select(t => t.Name));
            Assert.DoesNotContain(lot2, t => t.Destructive);

            // Sau lượt 2: 33 lệnh Revit, 10 đọc và 23 ghi (README, docs/tong-quan.md ghi các số này).
            List<ToolSpec> upToLot2 = tools.Take(ToolsAfterLot1 + Lot2Tools.Length).ToList();
            Assert.Equal(10, upToLot2.Count(t => !t.Writes));
            Assert.Equal(23, upToLot2.Count(t => t.Writes));
        }

        [Fact]
        public void TurnTotal_AddsN4WritesAcrossTheTurn_N6ReadsDoNotCount_DeclinedLeavesTheModelUnchanged()
        {
            // 46 đường kích thước rồi (xen đọc CAD và xem ảnh view) 5 tag = 51 > 50: lệnh tag bị hỏi, hộp hỏi ghi 46 phần tử
            // trước đó. Lệnh đọc của N6 không cộng vào tổng và không làm cổng hỏi. Bấm Không thì không có tag nào.
            int limit = SafetyLimits.ConfirmAboveTurnElementCount;
            int dimensions = limit - 4;
            Assert.InRange(dimensions, 1, Math.Min(ToolLimits.MaxDimensions, SafetyLimits.ConfirmAboveElementCount));

            using (var lot = new Lot2Rig())
            {
                Nc4Model model = lot.Model;
                lot.AddCadRectangle();
                lot.H.Confirmation.Answer = false;

                string dimensionArgs = "{\"view\":\"Level 1\",\"dimensions\":["
                    + string.Join(",", Enumerable.Range(0, dimensions).Select(i =>
                        "{\"grids\":[\"1\",\"2\"],\"offset_mm\":" + (800 + (i * 100)).ToString(CultureInfo.InvariantCulture) + "}"))
                    + "]}";
                JsonValue dims = lot.Ok(AnnotationTools.CreateDimensions, dimensionArgs);
                Assert.Equal(dimensions, dims["created"].AsInt64);
                Assert.Empty(lot.H.Confirmation.Asked);

                lot.Ok(CadTools.ReadCadLines, "{\"cad\":\"gop2.dwg\",\"layers\":[\"A-WALL\"]}");
                lot.Ok(ViewImageTools.GetViewImage, "{\"view_id\":" + model.Plan1.Id.ToString(CultureInfo.InvariantCulture) + "}");
                Assert.Empty(lot.H.Confirmation.Asked);
                Assert.Single(lot.Consent.Asked); // hộp hỏi ảnh riêng, không phải cổng an toàn

                int tagsBefore = lot.H.Revit.Nc4Tags().Count;
                string error = lot.Fail(AnnotationTools.TagElements, "{\"view\":\"Level 1\",\"categories\":[\"doors\",\"rooms\"]}");
                Assert.False(string.IsNullOrWhiteSpace(error));
                WriteIntent asked = Assert.Single(lot.H.Confirmation.Asked);
                Assert.Equal(AnnotationTools.TagElements, asked.ToolName);
                Assert.Equal(dimensions, asked.EarlierInTurn);
                Assert.Equal(model.Doors.Count + model.Rooms.Count, asked.ElementCount);
                Assert.Equal(tagsBefore, lot.H.Revit.Nc4Tags().Count);

                // Lượt mới (khung chat báo cả cổng an toàn lẫn bộ đếm ảnh): tag chạy không hỏi, ảnh đếm lại từ 0.
                lot.NewTurn();
                Assert.Equal(0, lot.Policy.ImagesThisTurn);
                JsonValue tags = lot.Ok(AnnotationTools.TagElements, "{\"view\":\"Level 1\",\"categories\":[\"doors\",\"rooms\"]}");
                Assert.Equal(model.Doors.Count + model.Rooms.Count, tags["created"].AsInt64);
                Assert.Single(lot.H.Confirmation.Asked);
            }
        }

        [Fact]
        public void CheckModel_AfterTagsDimensionsPicturesAndCadWalls_ReportsNoNewProblems()
        {
            using (var lot = new Lot2Rig())
            {
                Nc4Model model = lot.Model;
                lot.AddCadRectangle();
                JsonValue before = lot.Ok(CheckTools.CheckModel, "{}");

                // Tag cửa, cửa sổ, phòng ở cả mặt bằng sàn và mặt bằng trần "Level 1": hai tag cùng một chỗ, cùng tầng,
                // cùng loại tag. Không được báo là phần tử trùng.
                long ceiling = lot.H.Revit.Nc3Views().Single(v => v.Name == "Level 1" && FakeRevit.Nc3KindOf(v) == Nc3ViewKind.CeilingPlan).Id;
                const string everything = "\"categories\":[\"doors\",\"windows\",\"rooms\"]";
                lot.Ok(AnnotationTools.TagElements, "{\"view_id\":" + model.Plan1.Id.ToString(CultureInfo.InvariantCulture) + "," + everything + "}");
                lot.Ok(AnnotationTools.TagElements, "{\"view_id\":" + ceiling.ToString(CultureInfo.InvariantCulture) + "," + everything + "}");

                // Hai dãy kích thước trùng nhau hoàn toàn (Claude gọi lại cùng một lệnh) cũng không phải "phần tử trùng".
                const string grids = "{\"view\":\"Level 1\",\"dimensions\":[{\"grids\":[\"1\",\"2\",\"3\",\"4\",\"5\"]},{\"grids\":[\"A\",\"B\",\"C\",\"D\",\"E\"]},"
                    + "{\"grids\":[\"1\",\"2\",\"3\",\"4\",\"5\"]}]}";
                lot.Ok(AnnotationTools.CreateDimensions, grids);
                lot.Ok(AnnotationTools.CreateDimensions, "{\"view\":\"Level 1\",\"dimensions\":[{\"wall_ids\":["
                    + model.Wall1.Id.ToString(CultureInfo.InvariantCulture) + "," + model.Wall3.Id.ToString(CultureInfo.InvariantCulture) + ","
                    + model.Wall5.Id.ToString(CultureInfo.InvariantCulture) + "],\"measure\":\"faces\"}]}");

                lot.Ok(ViewImageTools.GetViewImage, "{\"view_id\":" + model.Plan1.Id.ToString(CultureInfo.InvariantCulture) + "}");
                lot.Ok(CadTools.ReadCadLines, "{}");

                JsonValue after = lot.Ok(CheckTools.CheckModel, "{}");
                Assert.Equal(before["total_findings"].AsInt64, after["total_findings"].AsInt64);
                Assert.Equal(before["checked"].ToJson(), after["checked"].ToJson());
                foreach (string check in CheckTools.AllChecks)
                {
                    Assert.Equal(before[check].ToJson(), after[check].ToJson());
                }

                Assert.Equal(0, after[CheckTools.Duplicates]["total"].AsInt64);
                Assert.Equal(0, after[CheckTools.WallGaps]["total"].AsInt64);

                // Dựng tường theo nét CAD (kịch bản nghiệm thu N6) rồi kiểm lại: bốn tường kín góc, không có khe, không trùng.
                lot.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"segments\":[" + Lot2Rig.CadRectangleSegments + "]}");
                JsonValue withCadWalls = lot.Ok(CheckTools.CheckModel, "{}");
                Assert.Equal(before["total_findings"].AsInt64, withCadWalls["total_findings"].AsInt64);
                Assert.Equal(before["checked"]["walls"].AsInt64 + 4, withCadWalls["checked"]["walls"].AsInt64);
            }
        }

        [Fact]
        public async Task McpToolsList_HasTheOldToolsAndEveryLot2ToolOnce_AndStaysUnderTheLengthCeiling()
        {
            using (var box = new SkillSandbox())
            using (var lot = new Lot2Rig())
            {
                IMcpToolProvider tools = new CompositeToolProvider(lot.Service, new CommandLoggedTools(new SkillToolProvider(box.Library()), lot.H.Log));
                using (var server = new McpHttpServer(tools, McpToken.FromValue(RawHttp.Token), new McpServerOptions()))
                {
                    server.Start();
                    HttpReply reply = await RawHttp.RpcAsync(server.Port, "tools/list");
                    Assert.Equal(200, reply.Status);

                    JsonValue list = reply.Json["result"]["tools"];
                    List<string> names = list.Items.Select(t => t["name"].AsString ?? string.Empty).ToList();
                    List<string> expected = ToolCatalog.CreateAll().Select(t => t.Name)
                        .Concat(new[] { SkillToolProvider.ListSkillsName, SkillToolProvider.ReadSkillName }).ToList();
                    Assert.Equal(expected, names);
                    Assert.Equal(names.Count, names.Distinct(StringComparer.Ordinal).Count());
                    foreach (string name in Lot2Tools)
                    {
                        Assert.Single(names, n => n == name);
                    }

                    // Ba lệnh chỉ đọc của lượt 2 báo readOnlyHint cho Claude Code; hai lệnh ghi thì không.
                    foreach (JsonValue tool in list.Items.Where(t => Lot2Tools.Contains(t["name"].AsString)))
                    {
                        bool writes = tool["name"].AsString == AnnotationTools.CreateDimensions || tool["name"].AsString == AnnotationTools.TagElements;
                        Assert.Equal(!writes, tool["annotations"]["readOnlyHint"].AsBoolean == true);
                    }

                    int length = list.ToJson().Length;
                    int lot2 = list.Items.Where(t => Lot2Tools.Contains(t["name"].AsString)).Sum(t => t.ToJson().Length + 1);
                    int catalog = JsonValue.NewArray().Also(a =>
                    {
                        foreach (ToolSpec spec in ToolCatalog.CreateAll())
                        {
                            a.Append(spec.ToDefinition().ToJson());
                        }
                    }).ToJson().Length;
                    _output.WriteLine("tools/list qua MCP: " + names.Count + " lệnh, " + length + " ký tự (trần " + ToolListSnapshotTests.MaxToolListChars
                        + "); phần lượt 2: " + lot2 + " ký tự; danh mục lệnh Revit (cách đo của ToolListSnapshotTests): " + catalog + " ký tự.");
                    Assert.True(length < ToolListSnapshotTests.MaxToolListChars,
                        "tools/list qua MCP dài " + length + " ký tự, trần " + ToolListSnapshotTests.MaxToolListChars + ": rút gọn mô tả lệnh");
                }
            }
        }

        [Fact]
        public void ViewImageTempCleanup_NeverDeletesThroughALink()
        {
            using (var temp = new TempDirectory())
            using (var lot = new Lot2Rig())
            {
                // Nạn nhân: thư mục ngoài thư mục tạm của add-in, có một file phải còn nguyên.
                string victim = Path.Combine(temp.Path, "nan-nhan");
                Directory.CreateDirectory(Path.Combine(victim, "con"));
                string victimFile = Path.Combine(victim, "ban-ve.png");
                string victimDeep = Path.Combine(victim, "con", "ghi-chu.txt");
                File.WriteAllText(victimFile, "không được xoá");
                File.WriteAllText(victimDeep, "không được xoá");

                // (1) Thư mục "sót lại" trong tmp\ thực ra là lối tắt trỏ ra ngoài: lần chụp sau dọn đồ sót.
                // Bước khép K2: từ bước test N6 chỉ thư mục sót cũ hơn ViewImageLeftoverMinutes mới bị dọn, nên lùi giờ cho cũ để test
                // đi đúng đường dọn (trước đó lối tắt còn mới nên được bỏ qua và test đạt mà không dọn gì).
                string tmp = lot.Policy.TempDirectory;
                Directory.CreateDirectory(tmp);
                DateTime old = DateTime.UtcNow.AddMinutes(-(ToolLimits.ViewImageLeftoverMinutes + 60));
                string leftoverLink = Path.Combine(tmp, ViewImageTools.CaptureFolderPrefix + "loi-tat");
                Assert.True(DirectoryLink(leftoverLink, victim), "phải tạo được lối tắt thư mục để kiểm");
                Directory.SetLastWriteTimeUtc(leftoverLink, old);
                bool linkLooksOld = Directory.GetLastWriteTimeUtc(leftoverLink) <= DateTime.UtcNow.AddMinutes(-ToolLimits.ViewImageLeftoverMinutes);

                // (1b) Thư mục sót thật, đã cũ, bên trong có lối tắt ra ngoài: chạy chắc chắn đường dọn trên mọi hệ điều hành (giờ của
                // một junction trên Windows không lùi được bằng .NET: đặt giờ đi xuyên tới thư mục đích).
                string leftoverReal = Path.Combine(tmp, ViewImageTools.CaptureFolderPrefix + "cu-that");
                Directory.CreateDirectory(leftoverReal);
                string innerLink = Path.Combine(leftoverReal, "b-loi-tat");
                Assert.True(DirectoryLink(innerLink, victim), "phải tạo được lối tắt thư mục để kiểm");
                File.WriteAllText(Path.Combine(leftoverReal, "view - cu.png"), "ảnh cũ");
                Directory.SetLastWriteTimeUtc(leftoverReal, old);
                Assert.True(Directory.GetLastWriteTimeUtc(leftoverReal) <= DateTime.UtcNow.AddMinutes(-ToolLimits.ViewImageLeftoverMinutes));

                lot.Ok(ViewImageTools.GetViewImage, "{\"view_id\":" + lot.Model.Plan1.Id.ToString(CultureInfo.InvariantCulture) + "}");
                Assert.True(File.Exists(victimFile), "dọn thư mục tạm đã xoá file xuyên lối tắt");
                Assert.True(File.Exists(victimDeep), "dọn thư mục tạm đã xoá file xuyên lối tắt");

                // Đường dọn đã chạy: thư mục sót thật không còn ảnh cũ, không còn lối tắt (Windows có thể để lại thư mục rỗng, xem
                // docs/ban-giao/nc6-test.md); lối tắt sót đã cũ thì bị gỡ.
                Assert.True(!Directory.Exists(leftoverReal) || Directory.GetFileSystemEntries(leftoverReal).Length == 0, "thư mục sót cũ chưa được dọn");
                if (linkLooksOld)
                {
                    Assert.False(IsLinkPresent(leftoverLink), "lối tắt sót đã cũ chưa được gỡ");
                }

                RemoveLinkIfAny(innerLink);

                // (2) Trong thư mục chụp có lối tắt (kèm một file đang bị giữ, để trên Windows lối xoá dự phòng cũng chạy).
                string capture = Path.Combine(tmp, ViewImageTools.CaptureFolderPrefix + "thu");
                Directory.CreateDirectory(capture);
                string held = Path.Combine(capture, "view - Floor Plan - Level 1.png");
                File.WriteAllBytes(held, FakeRevit.Nc6Png(10, 10));
                Assert.True(DirectoryLink(Path.Combine(capture, "a-loi-tat"), victim), "phải tạo được lối tắt thư mục để kiểm");
                using (new FileStream(held, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    ViewImageTools.DeleteFolder(capture);
                }

                ViewImageTools.DeleteFolder(capture);
                Assert.True(File.Exists(victimFile), "xoá thư mục chụp đã xoá file xuyên lối tắt");
                Assert.True(File.Exists(victimDeep), "xoá thư mục chụp đã xoá file xuyên lối tắt");
                Assert.False(Directory.Exists(capture));

                // Gỡ lối tắt còn lại (nếu có) trước khi TempDirectory dọn, để chính test không xoá xuyên lối tắt.
                RemoveLinkIfAny(leftoverLink);
            }
        }

        /// <summary>
        /// Tạo lối tắt thư mục. Windows: junction (mklink /J), tài khoản thường nào cũng tạo được, đường tấn công dễ nhất trên máy
        /// khách; Linux / Mac: symlink (.NET 6+).
        /// </summary>
        private static bool DirectoryLink(string link, string target)
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                var start = new System.Diagnostics.ProcessStartInfo("cmd.exe", "/c mklink /J \"" + link + "\" \"" + target + "\"")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                };
                using (System.Diagnostics.Process process = System.Diagnostics.Process.Start(start)!)
                {
                    process.StandardOutput.ReadToEnd();
                    process.StandardError.ReadToEnd();
                    return process.WaitForExit(30000) && process.ExitCode == 0 && (File.GetAttributes(link) & FileAttributes.ReparsePoint) != 0;
                }
            }

#if NET6_0_OR_GREATER
            Directory.CreateSymbolicLink(link, target);
            return (File.GetAttributes(link) & FileAttributes.ReparsePoint) != 0;
#else
            return false;
#endif
        }

        private static bool IsLinkPresent(string link)
        {
            try
            {
                return (File.GetAttributes(link) & FileAttributes.ReparsePoint) != 0;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return false;
            }
        }

        private static void RemoveLinkIfAny(string link)
        {
            try
            {
                if ((File.GetAttributes(link) & FileAttributes.ReparsePoint) != 0)
                {
                    Directory.Delete(link, false);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Đã bị gỡ.
            }
        }

        /// <summary>
        /// Ráp cho lượt 2: harness thường + mô hình mẫu của N4 (trục, tường, cửa, phòng, view mẫu) + luật ảnh view của N6 (hộp
        /// hỏi giả trả "Cho xem lần này") + ToolService có luật ảnh, dùng chung cổng an toàn và nhật ký với harness.
        /// </summary>
        private sealed class Lot2Rig : IDisposable
        {
            /// <summary>Hình chữ nhật 6 × 4 m của file CAD mẫu, đã dời tới (100 000, 0): ngoài mô hình N4.</summary>
            public const string CadRectangleSegments =
                "{\"start\":{\"x_mm\":100000,\"y_mm\":0},\"end\":{\"x_mm\":106000,\"y_mm\":0}},"
                + "{\"start\":{\"x_mm\":106000,\"y_mm\":0},\"end\":{\"x_mm\":106000,\"y_mm\":4000}},"
                + "{\"start\":{\"x_mm\":106000,\"y_mm\":4000},\"end\":{\"x_mm\":100000,\"y_mm\":4000}},"
                + "{\"start\":{\"x_mm\":100000,\"y_mm\":4000},\"end\":{\"x_mm\":100000,\"y_mm\":0}}";

            private readonly TempDirectory _temp = new TempDirectory();

            public Lot2Rig()
            {
                H = new ToolHarness();
                Model = Nc4Model.Build(H.Revit);
                Policy = new ViewImagePolicy(Consent, Path.Combine(_temp.Path, "AIchatREVIT"));
                Service = new ToolService(H.Dispatcher, H.Gate, log: H.Log, images: Policy);
            }

            public ToolHarness H { get; }

            public Nc4Model Model { get; }

            public FakeImageConsent Consent { get; } = new FakeImageConsent();

            public ViewImagePolicy Policy { get; }

            public ToolService Service { get; }

            public void AddCadRectangle()
            {
                FakeRevit r = H.Revit;
                Nc6FakeCad cad = r.Nc6AddCad("gop2.dwg", levelId: 1,
                    transform: new Nc6Transform(new Nc6Point(r.Mm(100000), 0, 0), new Nc6Point(1, 0, 0), new Nc6Point(0, 1, 0), new Nc6Point(0, 0, 1)));
                cad.Polyline("A-WALL", false, 0, 0, 6000, 0, 6000, 4000, 0, 4000, 0, 0);
            }

            /// <summary>Như khung chat khi khách gửi tin mới: bộ đếm ảnh và cổng an toàn cùng đếm lại.</summary>
            public void NewTurn()
            {
                Policy.NewChatTurn();
                H.NewTurn();
            }

            public McpToolResult Call(string tool, string json) =>
                Service.CallToolAsync(tool, JsonParser.Parse(json), CancellationToken.None).GetAwaiter().GetResult();

            public JsonValue Ok(string tool, string json)
            {
                McpToolResult result = Call(tool, json);
                Assert.False(result.IsError, tool + ": " + result.Text);
                return JsonParser.Parse(result.Text);
            }

            public string Fail(string tool, string json)
            {
                McpToolResult result = Call(tool, json);
                Assert.True(result.IsError, tool + " lẽ ra phải lỗi, nhưng trả: " + result.Text);
                return result.Text;
            }

            public void Dispose()
            {
                Assert.Empty(H.Revit.WrongThreadCalls);
                H.Dispose();
                _temp.Dispose();
            }
        }
    }
}
