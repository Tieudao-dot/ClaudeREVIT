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

namespace AIchatREVIT.Tests.Tools.M3
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M3: hai lệnh có mặt đúng chỗ, đi qua HTTP thật, và kiểm tĩnh phần Revit thật (không chạy được khi
    /// không có Revit): <c>RevitWriter.M3.cs</c> dùng scope cầu thang của N2 đúng một lần mỗi lệnh, trả kết quả chỉ khi số bậc
    /// khớp, không có Transaction riêng.
    /// </summary>
    public sealed class M3StaticTests
    {
        private static readonly string[] M3Tools = { StairsSpiralTools.CreateSpiralStairs, StairsSketchTools.CreateSketchedStairs };

        [Fact]
        public void TwoWriteTools_AreRegistered_AfterTheN2Stairs_WithVietnameseNames()
        {
            List<ToolSpec> catalog = ToolCatalog.CreateAll().ToList();
            List<string> names = catalog.Select(t => t.Name).ToList();
            int first = names.IndexOf(StairsSpiralTools.CreateSpiralStairs);
            Assert.True(first > names.IndexOf(StairsTools.CreateStairs));
            Assert.Equal(M3Tools, names.Skip(first).Take(2));
            Assert.Equal("Vẽ cầu thang xoắn", ToolNames.DisplayNames[StairsSpiralTools.CreateSpiralStairs]);
            Assert.Equal("Vẽ cầu thang theo nét", ToolNames.DisplayNames[StairsSketchTools.CreateSketchedStairs]);
            foreach (ToolSpec tool in catalog.Where(t => M3Tools.Contains(t.Name)))
            {
                Assert.True(tool.Writes, tool.Name);
                Assert.False(tool.Destructive, tool.Name);
                Assert.InRange(tool.Description.Length, 40, 800);
                Assert.Contains("one undo step", tool.Description);
            }

            Assert.Equal(new[] { "m3-stairs" }, ToolGroups.All.Select(g => g.Name).Where(n => n.StartsWith("m3-", StringComparison.Ordinal)));
            string groups = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Tools.Core", "ToolGroups.cs"));
            Assert.Matches(new Regex(@"// m3:[^\n]*\n\s*StairsSketchTools\.Group,"), groups);
        }

        [Fact]
        public async Task OverHttp_ToolsAreListed_AndEachStairIsOneStairsEditUndoStep()
        {
            using (var h = new ToolHarness())
            using (var server = new McpHttpServer(h.Service, McpToken.FromValue(RawHttp.Token)))
            {
                server.Start();
                HttpReply list = await RawHttp.RpcAsync(server.Port, "tools/list");
                Assert.Equal(200, list.Status);
                List<JsonValue> tools = list.Json["result"]["tools"].Items.Where(t => M3Tools.Contains(t["name"].AsString)).ToList();
                Assert.Equal(2, tools.Count);
                Assert.All(tools, t => Assert.Equal(false, t["annotations"]["readOnlyHint"].AsBoolean));
                Assert.Equal("Vẽ cầu thang xoắn", tools[0]["title"].AsString);
                Assert.Equal("Vẽ cầu thang theo nét", tools[1]["title"].AsString);

                JsonValue call = JsonValue.NewObject().Add("name", StairsSpiralTools.CreateSpiralStairs)
                    .Add("arguments", JsonParser.Parse("{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"center\":{\"x_mm\":5000,\"y_mm\":5000},\"radius_mm\":1000,\"start_angle_deg\":0}"));
                HttpReply reply = await RawHttp.ModernRpcAsync(server.Port, "tools/call", call);
                Assert.Equal(false, reply.Json["result"]["isError"].AsBoolean);
                Assert.Equal(22, JsonParser.Parse(reply.Json["result"]["content"][0]["text"].AsString!)["risers"].AsInt64);

                call = JsonValue.NewObject().Add("name", StairsSketchTools.CreateSketchedStairs).Add("arguments", JsonParser.Parse(M3SketchedTests.UShape));
                reply = await RawHttp.RpcAsync(server.Port, "tools/call", call);
                Assert.Equal(false, reply.Json["result"]["isError"].AsBoolean);

                // Tham số lạ (góc quay do add-in tự tính) bị từ chối trước khi chạm Revit.
                call = JsonValue.NewObject().Add("name", StairsSpiralTools.CreateSpiralStairs)
                    .Add("arguments", JsonParser.Parse("{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"center\":{\"x_mm\":0,\"y_mm\":0},\"radius_mm\":1000,\"start_angle_deg\":0,\"included_angle_deg\":90}"));
                reply = await RawHttp.RpcAsync(server.Port, "tools/call", call);
                Assert.Equal(true, reply.Json["result"]["isError"].AsBoolean);

                Assert.Equal(new[] { "AIchatREVIT: create_spiral_stairs", "AIchatREVIT: create_sketched_stairs" }, h.Revit.Committed);
                Assert.Equal(new[] { WriteScope.StairsEdit, WriteScope.StairsEdit }, h.Revit.CommittedScopes);
                Assert.Equal(2, h.Revit.UndoSteps);
                Assert.Empty(h.Revit.WrongThreadCalls);
            }
        }

        [Fact]
        public void BothGroups_UseTheStairsEditScope_AndAskForOneElement()
        {
            foreach (string file in new[] { "StairsSpiralTools.cs", "StairsSketchTools.cs" })
            {
                string code = Code("src", "AIchatREVIT.Tools.Core", "Groups", file);
                Assert.Single(Regex.Matches(code, @"context\.Write\(").Cast<Match>());
                Assert.Matches(new Regex(@"new WriteIntent\(Create\w+Stairs, 1, false,[^;]*scope: WriteScope\.StairsEdit\);"), code);
            }
        }

        [Fact]
        public void RevitWriterM3_UsesTheN2StairsScopeOnce_AndRefusesAWrongRiserCount()
        {
            string writer = Code("src", "AIchatREVIT.Tools", "RevitWriter.M3.cs");
            Assert.DoesNotMatch(new Regex(@"new\s+\w*Transaction\w*\s*\(|TransactionGroup|StairsEditScope|\.Delete\("), writer);
            Assert.Equal(2, Regex.Matches(writer, @"RevitTransactions\.StartNewStairs\(").Count);
            Assert.Equal(2, Regex.Matches(writer, @"RevitTransactions\.EditStairs\(").Count);

            foreach (string signature in new[] { "public CreatedSpiralStairs CreateSpiralStairs(", "public CreatedSketchedStairs CreateSketchedStairs(" })
            {
                string body = Body(writer, signature);

                // Trước StartNewStairs chỉ đọc tầng; mọi thay đổi nằm trong lambda của EditStairs, và EditStairs là câu "return".
                int start = body.IndexOf("RevitTransactions.StartNewStairs(_doc, baseLevel.Id, topLevel.Id)", StringComparison.Ordinal);
                int edit = body.IndexOf("return RevitTransactions.EditStairs(_doc, () =>", StringComparison.Ordinal);
                Assert.True(start > 0 && edit > start, signature);
                Assert.DoesNotMatch(new Regex(@"_doc\.(Create|Regenerate|Delete)|\.Set\(|ChangeTypeId|StairsRun\.|StairsLanding\."), body.Substring(0, start));

                // Loại thang đặt trước (rủi ro DesiredRisersNumber sau ChangeTypeId: M3Stairs đọc lại sau Regenerate).
                Assert.Contains("M3Stairs(stairsId, request.TypeId)", body);

                // Sai số bậc thì ném ToolException (RunStairsScope huỷ scope), trước khi trả kết quả.
                Match check = Regex.Match(body, @"if \(stairs\.ActualRisersNumber != stairs\.DesiredRisersNumber\)\s*\{[^{}]*throw new ToolException\(");
                Assert.True(check.Success, signature + ": cầu thang sai số bậc phải ném ToolException");
                int returned = body.IndexOf("return new Created", StringComparison.Ordinal);
                Assert.True(returned > check.Index, signature + ": kiểm số bậc phải nằm trước khi trả kết quả");
            }

            string spiral = Body(writer, "public CreatedSpiralStairs CreateSpiralStairs(");
            Assert.Contains("StairsRunJustification.Center", spiral);
            Assert.Contains("run.ActualRunWidth = request.Width.Value;", spiral);
            Assert.Contains("throw SpiralRunGeometry.TooManyTurns(", spiral);
            Assert.Contains("new XYZ(request.Center.X, request.Center.Y, BaseZ(baseLevel))", spiral);

            string sketched = Body(writer, "public CreatedSketchedStairs CreateSketchedStairs(");
            Assert.Contains("StairsRun.CreateSketchedRun(_doc, stairsId, baseElevation,", sketched);
            Assert.Contains("baseElevation = run.TopElevation;", sketched);
            Assert.Contains("M3Landing(", sketched);

            string stairs = Body(writer, "private Stairs M3Stairs(");
            int type = stairs.IndexOf("ChangeTypeId", StringComparison.Ordinal);
            int regen = stairs.IndexOf("_doc.Regenerate();", StringComparison.Ordinal);
            int desired = stairs.IndexOf("DesiredRisersNumber", StringComparison.Ordinal);
            Assert.True(type >= 0 && regen > type && desired > regen, "M3Stairs: đổi loại thang, Regenerate rồi mới đọc số bậc");

            string landing = Body(writer, "private string M3Landing(");
            int automatic = landing.IndexOf("StairsLanding.CreateAutomaticLanding(", StringComparison.Ordinal);
            int fallback = landing.IndexOf("StairsLanding.CreateSketchedLanding(", StringComparison.Ordinal);
            Assert.True(automatic >= 0 && fallback > automatic, "chiếu nghỉ: thử Revit tự dựng trước, rồi mới theo đa giác dự phòng");
        }

        private static string Code(params string[] parts) => StripComments(File.ReadAllText(RepoLayout.PathOf(parts)));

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
