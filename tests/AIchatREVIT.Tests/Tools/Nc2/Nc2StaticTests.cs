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

namespace AIchatREVIT.Tests.Tools.Nc2
{
    /// <summary>
    /// Đợt nâng cấp N2: ba lệnh có mặt đúng chỗ, đi qua HTTP thật, và kiểm tĩnh phần Revit thật của cầu thang (không chạy được
    /// khi không có Revit): <c>RevitTransactions.RunStairsScope</c> và đường gọi của thao tác ghi cầu thang. Phần chung "StairsEditScope
    /// chỉ ở RevitTransactions.cs" nằm ở <c>StaticRulesTests</c>.
    /// </summary>
    public sealed class Nc2StaticTests
    {
        private static readonly string[] Nc2Tools = { BeamTools.CreateBeams, RoofTools.CreateRoof, StairsTools.CreateStairs };

        [Fact]
        public void ThreeWriteTools_AreRegistered_AfterTheCoreTools_WithVietnameseNames()
        {
            List<ToolSpec> catalog = ToolCatalog.CreateAll().ToList();
            List<string> names = catalog.Select(t => t.Name).ToList();
            int first = names.IndexOf(BeamTools.CreateBeams);
            Assert.True(first > names.IndexOf(ToolNames.DeleteElements));
            Assert.Equal(Nc2Tools, names.Skip(first).Take(3));
            Assert.Equal("Vẽ dầm", ToolNames.DisplayNames[BeamTools.CreateBeams]);
            Assert.Equal("Vẽ mái", ToolNames.DisplayNames[RoofTools.CreateRoof]);
            Assert.Equal("Vẽ cầu thang", ToolNames.DisplayNames[StairsTools.CreateStairs]);
            foreach (ToolSpec tool in catalog.Where(t => Nc2Tools.Contains(t.Name)))
            {
                Assert.True(tool.Writes, tool.Name);
                Assert.False(tool.Destructive, tool.Name);
                Assert.InRange(tool.Description.Length, 40, 800);
            }

            Assert.Equal(new[] { "nc2-beam", "nc2-roof", "nc2-stairs" }, ToolGroups.All.Select(g => g.Name).Where(n => n.StartsWith("nc2-", StringComparison.Ordinal)));
        }

        [Fact]
        public async Task OverHttp_ToolsAreListed_AndStairsAreOneStairsEditUndoStep()
        {
            using (var h = new ToolHarness())
            using (var server = new McpHttpServer(h.Service, McpToken.FromValue(RawHttp.Token)))
            {
                server.Start();
                HttpReply list = await RawHttp.RpcAsync(server.Port, "tools/list");
                Assert.Equal(200, list.Status);
                List<JsonValue> tools = list.Json["result"]["tools"].Items.Where(t => Nc2Tools.Contains(t["name"].AsString)).ToList();
                Assert.Equal(3, tools.Count);
                Assert.All(tools, t => Assert.Equal(false, t["annotations"]["readOnlyHint"].AsBoolean));
                Assert.Equal("Vẽ cầu thang", tools[2]["title"].AsString);

                JsonValue call = JsonValue.NewObject().Add("name", StairsTools.CreateStairs)
                    .Add("arguments", JsonParser.Parse("{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"start\":{\"x_mm\":2000,\"y_mm\":3000},\"direction_deg\":90}"));
                HttpReply reply = await RawHttp.ModernRpcAsync(server.Port, "tools/call", call);
                Assert.Equal(false, reply.Json["result"]["isError"].AsBoolean);
                Assert.Equal(22, JsonParser.Parse(reply.Json["result"]["content"][0]["text"].AsString!)["risers"].AsInt64);

                call = JsonValue.NewObject().Add("name", RoofTools.CreateRoof)
                    .Add("arguments", JsonParser.Parse("{\"level\":\"Level 2\",\"boundary\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":10000,\"y_mm\":0},{\"x_mm\":10000,\"y_mm\":8000}],\"slope_deg\":30}"));
                reply = await RawHttp.RpcAsync(server.Port, "tools/call", call);
                Assert.Equal(false, reply.Json["result"]["isError"].AsBoolean);

                Assert.Equal(new[] { "AIchatREVIT: create_stairs", "AIchatREVIT: create_roof" }, h.Revit.Committed);
                Assert.Equal(new[] { WriteScope.StairsEdit, WriteScope.Normal }, h.Revit.CommittedScopes);
                Assert.Equal(new[] { StairsTools.CreateStairs, RoofTools.CreateRoof }, h.Log.Entries.Select(e => e.Tool));
                Assert.Empty(h.Revit.WrongThreadCalls);
            }
        }

        [Fact]
        public void OnlyTheStairsTool_UsesTheStairsEditScope()
        {
            string Group(string file) => File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Tools.Core", "Groups", file));
            Assert.Contains("scope: WriteScope.StairsEdit", Group("StairsTools.cs"));
            Assert.DoesNotContain("StairsEdit", Group("BeamTools.cs"));
            Assert.DoesNotContain("StairsEdit", Group("RoofTools.cs"));
        }

        [Fact]
        public void RunStairsScope_OpensTheScopeOnlyAfterTheGate_AndCancelsItOnEveryError()
        {
            string code = Code("src", "AIchatREVIT.Tools", "RevitTransactions.cs");

            // Đường đi: ToolContext.Write (cổng) → Backend.RunWrite → RevitTransactions.Run → case StairsEdit → RunStairsScope.
            Assert.Matches(new Regex(@"case WriteScope\.StairsEdit:\s*return RunStairsScope\(document, toolName, work\);"), code);
            string scope = Body(code, "private static WriteOutcome<T> RunStairsScope<T>(");

            // Không lồng: phiên cầu thang khác đang chạy thì từ chối; scope không được phép (đang có Transaction, chế độ sửa khác,
            // tài liệu chỉ đọc) thì báo trước khi chạy việc ghi.
            int nested = scope.IndexOf("if (_stairs != null)", StringComparison.Ordinal);
            int created = scope.IndexOf("new StairsEditScope(document, StepTransactionName(toolName))", StringComparison.Ordinal);
            int permitted = scope.IndexOf("if (!scope.IsPermitted)", StringComparison.Ordinal);
            int session = scope.IndexOf("_stairs = session;", StringComparison.Ordinal);
            int work = scope.IndexOf("value = work();", StringComparison.Ordinal);
            int active = scope.IndexOf("if (!scope.IsActive)", StringComparison.Ordinal);
            int commit = scope.IndexOf("scope.Commit(failures);", StringComparison.Ordinal);
            int check = scope.IndexOf("failures.Errors.Count > 0 || created == null", StringComparison.Ordinal);
            Assert.True(nested >= 0 && created > nested && permitted > created && session > permitted && work > session && active > work && commit > active && check > commit,
                "thứ tự trong RunStairsScope sai");
            Assert.Single(Regex.Matches(scope, @"\bwork\(\)").Cast<Match>());
            Assert.Single(Regex.Matches(scope, @"\.Commit\(").Cast<Match>());

            // Mọi lỗi (của Tool hay của Revit) đều huỷ scope trước khi ném tiếp; phiên luôn được dọn.
            Assert.Equal(2, Regex.Matches(scope, @"catch \((?:ToolException|Exception ex)\)\s*\{\s*CancelScope\(scope\);").Count);
            Assert.Matches(new Regex(@"finally\s*\{\s*_stairs = null;\s*\}"), scope);
            // Đợt LV1 (L1): mọi lỗi cũng huỷ TransactionGroup (nếu có) trước khi ném tiếp; việc sau scope chạy sau khi commit.
            Assert.Equal(2, Regex.Matches(scope, @"CancelScope\(scope\);\s*RollBackStairsGroup\(session\);").Count);
            int followUp = scope.IndexOf("RunStairsFollowUp(document, toolName, session);", StringComparison.Ordinal);
            Assert.True(followUp > commit && scope.IndexOf("FinishStairsGroup(session);", StringComparison.Ordinal) > followUp, "việc sau scope phải chạy sau khi scope commit");
            Assert.Contains("scope.Cancel();", Body(code, "private static void CancelScope("));

            // Không có Transaction hay TransactionGroup riêng trong scope: Transaction bên trong mở bằng đúng RunTransaction.
            Assert.DoesNotMatch(new Regex(@"new\s+\w*Transaction\w*\s*\("), scope);
            // Đợt LV1 (L1): TransactionGroup chỉ được mở ở BeginStairsGroup (trước khi scope bắt đầu), không ở nơi khác.
            Assert.Single(Regex.Matches(StripComments(code), @"new\s+TransactionGroup\s*\(").Cast<Match>());
            Assert.Contains("NewGroup(document, ToolNames.TransactionName(session.ToolName))", Body(code, "internal static void BeginStairsGroup(")); // đợt LV1-RS: qua hàm NewGroup duy nhất
            string edit = Body(code, "internal static T EditStairs<T>(");
            Assert.Contains("Session(document)", edit);
            Assert.Contains("if (!session.Scope.IsActive)", edit);
            Assert.Contains("RunTransaction(document, session.ToolName, ToolNames.InnerTransactionName(session.ToolName), edit)", edit);

            // Bắt đầu scope chỉ ở StartNewStairs, một lần mỗi lệnh, chỉ khi có phiên của đúng tài liệu.
            string start = Body(code, "internal static ElementId StartNewStairs(");
            Assert.Contains("Session(document)", start);
            Assert.Contains("if (session.Scope.IsActive)", start);
            Assert.Single(Regex.Matches(code, @"\.Start\(baseLevelId, topLevelId\)").Cast<Match>());
            Assert.Contains("ReferenceEquals(session.Document, document)", Body(code, "private static StairsSession Session("));
            Assert.Contains("[ThreadStatic]", code);
        }

        [Fact]
        public void StairsWriter_ChangesNothingOutsideTheScope()
        {
            // Phần ghi cầu thang của Revit thật: trước StartNewStairs chỉ đọc tầng; mọi thay đổi nằm trong lambda của EditStairs.
            string writer = Code("src", "AIchatREVIT.Tools", "RevitWriter.Nc2.cs");
            string stairs = Body(writer, "public CreatedStairs CreateStraightStairs(");
            int start = stairs.IndexOf("RevitTransactions.StartNewStairs(_doc, baseLevel.Id, topLevel.Id)", StringComparison.Ordinal);
            int edit = stairs.IndexOf("CreatedStairs result = RevitTransactions.EditStairs(_doc, () =>", StringComparison.Ordinal);
            Assert.True(start > 0 && edit > start);
            string before = stairs.Substring(0, start);
            Assert.DoesNotMatch(new Regex(@"_doc\.(Create|Regenerate|Delete)|\.Set\(|ChangeTypeId|StairsRun\."), before);
            // EditStairs nằm trong câu "return": không còn bước nào chạy sau khi scope đóng.

            // Chỉ phần ghi (RevitWriter*.cs) gọi hai cửa vào của scope cầu thang. Đợt nâng cấp 2 (M0): phần ghi cầu thang xoắn / theo
            // nét của M3 nằm ở RevitWriter.M3.cs (không sửa RevitTransactions.cs), nên file đó cũng được gọi; không file nào khác.
            List<string> callers = Directory.EnumerateFiles(RepoLayout.PathOf("src"), "*.cs", SearchOption.AllDirectories)
                .Where(f => Regex.IsMatch(StripComments(File.ReadAllText(f)), @"RevitTransactions\.(StartNewStairs|EditStairs)\b"))
                .Select(Path.GetFileName).ToList()!;
            Assert.Contains("RevitWriter.Nc2.cs", callers);
            Assert.All(callers, c => Assert.Contains(c, new[] { "RevitWriter.Nc2.cs", "RevitWriter.M3.cs" }));
        }

        /// <summary>
        /// Bước test N2 (cấy lỗi vào <c>RevitWriter.Nc2.cs</c>, phần không chạy được khi không có Revit): bỏ kiểm số bậc, chỉ đặt
        /// độ lệch một đầu dầm, gán độ dốc hằng hay đổi dấu Base Offset đều không test nào bắt. Kiểm tĩnh: giá trị trong yêu cầu
        /// (đã đổi đơn vị ở <c>Tools.Core</c>) đi thẳng vào Revit, đủ hai đầu dầm, và cầu thang sai số bậc thì báo lỗi (cả scope
        /// bị huỷ) chứ không trả về như thành công.
        /// </summary>
        [Fact]
        public void RevitWriterNc2_PassesTheRequestedValuesToRevit_AndRefusesAStairWithTheWrongRiserCount()
        {
            string writer = Code("src", "AIchatREVIT.Tools", "RevitWriter.Nc2.cs");

            string beam = Body(writer, "public CreatedBeam CreateBeam(");
            // Đợt LV1 (L1): mỗi đầu có độ lệch riêng (dầm dốc); không khai thì lấy độ lệch chung LevelOffset.
            Assert.Contains("double startOffset = request.StartOffset ?? request.LevelOffset;", beam);
            Assert.Contains("double endOffset = request.EndOffset ?? request.LevelOffset;", beam);
            Assert.Contains("SetDouble(beam, BuiltInParameter.STRUCTURAL_BEAM_END0_ELEVATION, startOffset,", beam);
            Assert.Contains("SetDouble(beam, BuiltInParameter.STRUCTURAL_BEAM_END1_ELEVATION, endOffset,", beam);
            Assert.Contains("NewFamilyInstance(line, symbol, level, StructuralType.Beam)", beam);

            string roof = Body(writer, "public CreatedRoof CreateFootPrintRoof(");
            Assert.Contains("roof.set_DefinesSlope(curve, slope.HasValue);", roof);
            Assert.Contains("roof.set_SlopeAngle(curve, slope.Value);", roof);
            Assert.Single(Regex.Matches(roof, @"set_SlopeAngle\(").Cast<Match>());
            Assert.Contains("SetDouble(roof, BuiltInParameter.ROOF_LEVEL_OFFSET_PARAM, request.BaseOffset,", roof);
            Assert.Contains("request.EdgeSlopes[i]", roof);

            string stairs = Body(writer, "public CreatedStairs CreateStraightStairs(");
            Match check = Regex.Match(stairs, @"if \(stairs\.ActualRisersNumber != stairs\.DesiredRisersNumber\)\s*\{[^{}]*throw new ToolException\(");
            Assert.True(check.Success, "cầu thang sai số bậc phải ném ToolException (RunStairsScope huỷ scope)");
            int returned = stairs.IndexOf("return new CreatedStairs", StringComparison.Ordinal);
            Assert.True(returned > check.Index, "kiểm số bậc phải nằm trước khi trả kết quả");
            Assert.Contains("run.ActualRunWidth = request.Width.Value;", stairs);
            Assert.Contains("StairsRunJustification.Center", stairs);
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
