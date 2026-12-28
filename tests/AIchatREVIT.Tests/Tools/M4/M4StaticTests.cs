using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tests.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;
using Xunit.Abstractions;

namespace AIchatREVIT.Tests.Tools.M4
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M4: ba lệnh có mặt đúng chỗ (một dòng dưới <c>// m4:</c>), đi qua HTTP thật, vừa ngân sách
    /// <c>tools/list</c> của bước, và kiểm tĩnh phần Revit thật (không chạy được khi không có Revit).
    /// </summary>
    public sealed class M4StaticTests
    {
        internal static readonly string[] M4Tools =
        {
            CurtainWallTools.CreateCurtainWalls, ExtrusionRoofTools.CreateExtrusionRoof, RoomSeparationTools.CreateRoomSeparationLines,
        };

        private readonly ITestOutputHelper _output;

        public M4StaticTests(ITestOutputHelper output)
        {
            _output = output;
        }

        [Fact]
        public void ThreeWriteTools_AreRegisteredOnce_UnderTheM4Line_WithVietnameseNames()
        {
            List<ToolSpec> catalog = ToolCatalog.CreateAll().ToList();
            List<string> names = catalog.Select(t => t.Name).ToList();
            int first = names.IndexOf(CurtainWallTools.CreateCurtainWalls);
            Assert.True(first > names.IndexOf(StairsSketchTools.CreateSketchedStairs), "M4 đăng ký sau M3");
            Assert.Equal(M4Tools, names.Skip(first).Take(3));
            Assert.Equal("Vẽ tường kính", ToolNames.DisplayNames[CurtainWallTools.CreateCurtainWalls]);
            Assert.Equal("Vẽ mái đùn", ToolNames.DisplayNames[ExtrusionRoofTools.CreateExtrusionRoof]);
            Assert.Equal("Vẽ đường phân phòng", ToolNames.DisplayNames[RoomSeparationTools.CreateRoomSeparationLines]);
            foreach (ToolSpec tool in catalog.Where(t => M4Tools.Contains(t.Name)))
            {
                Assert.True(tool.Writes, tool.Name);
                Assert.False(tool.Destructive, tool.Name);
                Assert.InRange(tool.Description.Length, 40, 800);
                Assert.Contains("One undo step", tool.Description);
                Assert.Contains("[[x, y], [x, y]] (mm)", tool.Description);
            }

            Assert.Equal(new[] { "m4-curtain-roof-room" }, ToolGroups.All.Select(g => g.Name).Where(n => n.StartsWith("m4-", StringComparison.Ordinal)));
            string groups = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Tools.Core", "ToolGroups.cs"));
            Assert.Matches(new Regex(@"// m4:[^\n]*\n\s*CurtainWallTools\.Group,"), groups);
            Assert.Single(Regex.Matches(groups, @"CurtainWallTools|ExtrusionRoofTools|RoomSeparationTools").Cast<Match>());
        }

        [Fact]
        public void ToolList_FitsTheStepBudget_AndIsRecorded()
        {
            int total = 0;
            foreach (ToolEntry tool in CurtainWallTools.Group.Tools)
            {
                int length = tool.Create().ToDefinition().ToJson().ToJson().Length + 1;
                _output.WriteLine(tool.Name + ": " + length + " ký tự");
                total += length;
            }

            _output.WriteLine("M4: " + total + " ký tự (phần của bước 3600)");
            Assert.True(total <= 3600, "M4 dùng " + total + " ký tự tools/list");
        }

        [Fact]
        public async Task OverHttp_ToolsAreListed_AndEachCallIsOneUndoStep()
        {
            using (var h = new ToolHarness())
            using (var server = new McpHttpServer(h.Service, McpToken.FromValue(RawHttp.Token)))
            {
                h.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "Level 1", 1);
                server.Start();
                HttpReply list = await RawHttp.RpcAsync(server.Port, "tools/list");
                Assert.Equal(200, list.Status);
                List<JsonValue> tools = list.Json["result"]["tools"].Items.Where(t => M4Tools.Contains(t["name"].AsString)).ToList();
                Assert.Equal(M4Tools, tools.Select(t => t["name"].AsString));
                Assert.All(tools, t => Assert.Equal(false, t["annotations"]["readOnlyHint"].AsBoolean));
                Assert.All(tools, t => Assert.Equal(false, t["annotations"]["destructiveHint"].AsBoolean));

                foreach ((string tool, string args) in new[]
                {
                    (CurtainWallTools.CreateCurtainWalls, M4CurtainWallTests.Facade),
                    (ExtrusionRoofTools.CreateExtrusionRoof, M4ExtrusionRoofTests.Barrel),
                    (RoomSeparationTools.CreateRoomSeparationLines, "{\"level\":\"Level 1\",\"lines\":[[[0,0],[0,5000]]]}"),
                })
                {
                    JsonValue call = JsonValue.NewObject().Add("name", tool).Add("arguments", JsonParser.Parse(args));
                    HttpReply reply = await RawHttp.RpcAsync(server.Port, "tools/call", call);
                    Assert.Equal(false, reply.Json["result"]["isError"].AsBoolean);
                }

                // Điểm viết kiểu {x_mm, y_mm} (như lệnh khác) bị từ chối trước khi chạm Revit, kèm chỗ sai.
                JsonValue wrong = JsonValue.NewObject().Add("name", RoomSeparationTools.CreateRoomSeparationLines)
                    .Add("arguments", JsonParser.Parse("{\"level\":\"Level 1\",\"lines\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":0,\"y_mm\":5000}}]}"));
                HttpReply refused = await RawHttp.RpcAsync(server.Port, "tools/call", wrong);
                Assert.Equal(true, refused.Json["result"]["isError"].AsBoolean);
                Assert.Contains("lines[0]", refused.Json["result"]["content"][0]["text"].AsString);

                Assert.Equal(M4Tools.Select(ToolNames.TransactionName), h.Revit.Committed);
                Assert.Equal(3, h.Revit.UndoSteps);
                Assert.Empty(h.Revit.WrongThreadCalls);
            }
        }

        [Fact]
        public void EachTool_WritesOnce_AndDeclaresItsElementCount()
        {
            foreach (string file in new[] { "CurtainWallTools.cs", "ExtrusionRoofTools.cs", "RoomSeparationTools.cs" })
            {
                string code = Code("src", "AIchatREVIT.Tools.Core", "Groups", file);
                Assert.Single(Regex.Matches(code, @"context\.Write\(").Cast<Match>());
            }

            Assert.Contains("new WriteIntent(CreateCurtainWalls, count, false,", Code("src", "AIchatREVIT.Tools.Core", "Groups", "CurtainWallTools.cs"));
            Assert.Contains("new WriteIntent(CreateExtrusionRoof, 2, false,", Code("src", "AIchatREVIT.Tools.Core", "Groups", "ExtrusionRoofTools.cs"));
            Assert.Contains("new WriteIntent(CreateRoomSeparationLines, starts.Count + 1, false,", Code("src", "AIchatREVIT.Tools.Core", "Groups", "RoomSeparationTools.cs"));
        }

        [Fact]
        public void RevitWriterM4_HasNoOwnTransaction_ChecksWhatRevitMade_AndReadsRoomsInsideTheWrite()
        {
            string writer = Code("src", "AIchatREVIT.Tools", "RevitWriter.M4.cs");
            Assert.DoesNotMatch(new Regex(@"\w*Transaction\w*|\.Delete\(|UnitUtils"), writer);

            string curtain = Body(writer, "public CreatedCurtainWall CreateCurtainWall(");
            Assert.Contains("WallKind.Curtain", curtain);
            Assert.Equal(2, Regex.Matches(curtain, @"M4CheckDirection\(grid\.AddGridLine\(").Count);
            int mullions = curtain.IndexOf("AddMullions(", StringComparison.Ordinal);
            int check = curtain.IndexOf("> request.MaxMullions", StringComparison.Ordinal);
            int returned = curtain.IndexOf("return ", check > 0 ? check : 0, StringComparison.Ordinal);
            Assert.True(mullions > 0 && check > mullions && returned > check, "đố: thêm, đếm, quá số khai thì ném lỗi trước khi trả kết quả");

            string roof = Body(writer, "public CreatedExtrusionRoof CreateExtrusionRoof(");
            int plane = roof.IndexOf("NewReferencePlane(", StringComparison.Ordinal);
            int flip = roof.IndexOf("plane.Normal.DotProduct(left)", StringComparison.Ordinal);
            int extrude = roof.IndexOf("NewExtrusionRoof(", StringComparison.Ordinal);
            Assert.True(plane > 0 && flip > plane && extrude > flip, "mái đùn: mặt phẳng, kiểm pháp tuyến, rồi mới đùn");
            Assert.Contains("M4FreePlaneName(", roof);

            string rooms = Body(writer, "public CreatedRoomSeparation CreateRoomSeparationLines(");
            int before = rooms.IndexOf("M4Rooms(", StringComparison.Ordinal);
            int create = rooms.IndexOf("NewRoomBoundaryLines(", StringComparison.Ordinal);
            int after = rooms.LastIndexOf("M4Rooms(", StringComparison.Ordinal);
            Assert.True(before > 0 && create > before && after > create, "phòng: đọc trước, vẽ, Regenerate, đọc sau");
            Assert.Contains("SketchPlane.Create(", rooms);
        }

        [Fact]
        public void M4Files_DeclareOnlyTheirOwnPartials_AndLimitsAreConstants()
        {
            string limits = Code("src", "AIchatREVIT.Tools.Core", "ToolLimits.M4.cs");
            foreach (string name in new[] { "MaxCurtainWalls", "MinCurtainSpacingMm", "MaxCurtainSpacingMm", "MaxCurtainGridLines", "MaxRoofProfilePoints", "MaxExtrusionMm", "MaxRoomSeparationLines" })
            {
                Assert.Matches(new Regex(@"public const (int|double) " + name + @" = "), limits);
            }

            Assert.Equal(new[] { "ToolLimits" }, Regex.Matches(limits, @"partial class (\w+)").Cast<Match>().Select(m => m.Groups[1].Value));
            Assert.Equal(new[] { "RevitWriter" }, Regex.Matches(Code("src", "AIchatREVIT.Tools", "RevitWriter.M4.cs"), @"partial class (\w+)").Cast<Match>().Select(m => m.Groups[1].Value));
            Assert.Equal(new[] { "RevitBackend" }, Regex.Matches(Code("src", "AIchatREVIT.Tools", "RevitBackend.M4.cs"), @"partial class (\w+)").Cast<Match>().Select(m => m.Groups[1].Value));
        }

        internal static string Code(params string[] parts) => StripComments(File.ReadAllText(RepoLayout.PathOf(parts)));

        private static string StripComments(string code) =>
            string.Join("\n", code.Split('\n').Select(line =>
            {
                int index = line.IndexOf("//", StringComparison.Ordinal);
                return index >= 0 && !line.Substring(0, index).Contains("\"") ? line.Substring(0, index) : line;
            }));

        private static string Body(string text, string signature)
        {
            int start = text.IndexOf(signature, StringComparison.Ordinal);
            Assert.True(start >= 0, signature);
            int open = text.IndexOf('{', start);
            int depth = 0;
            for (int i = open; i < text.Length; i++)
            {
                depth += text[i] == '{' ? 1 : text[i] == '}' ? -1 : 0;
                if (depth == 0)
                {
                    return text.Substring(open, i - open + 1);
                }
            }

            throw new InvalidOperationException("không tìm thấy cuối thân hàm " + signature);
        }
    }
}
