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

namespace AIchatREVIT.Tests.Tools.Nc5
{
    /// <summary>
    /// Đợt nâng cấp N5: <c>check_model</c> qua HTTP thật (MCP 127.0.0.1, mã Bearer), phần dành cho N5 trong <c>tools/list</c>, quy tắc
    /// tĩnh của phần Revit (chỉ đọc: không Transaction, không xoá, không tạo; đọc phòng bằng hàm riêng).
    /// </summary>
    public sealed class Nc5HttpAndRulesTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();

        public void Dispose()
        {
            Assert.Empty(_h.Revit.WrongThreadCalls);
            _h.Dispose();
        }

        [Fact]
        public async Task OverHttp_ToolsListShowsReadOnly_AndTheCheckFindsAGap()
        {
            _h.Revit.Nc5AddWall(new XY(0, 0), new XY(5000, 0));
            _h.Revit.Nc5AddWall(new XY(5020, 0), new XY(9000, 0));
            using (var server = new McpHttpServer(_h.Service, McpToken.FromValue(RawHttp.Token)))
            {
                server.Start();
                HttpReply tools = await RawHttp.RpcAsync(server.Port, "tools/list");
                JsonValue tool = tools.Json["result"]["tools"].Items.Single(t => t["name"].AsString == CheckTools.CheckModel);
                Assert.Equal(true, tool["annotations"]["readOnlyHint"].AsBoolean);
                Assert.Equal("Kiểm lỗi mô hình", tool["title"].AsString);

                HttpReply reply = await RawHttp.RpcAsync(server.Port, "tools/call", JsonValue.NewObject()
                    .Add("name", CheckTools.CheckModel)
                    .Add("arguments", JsonParser.Parse("{\"level\":\"Level 1\"}")));
                Assert.Equal(200, reply.Status);
                Assert.Equal(false, reply.Json["result"]["isError"].AsBoolean);
                JsonValue result = JsonParser.Parse(reply.Json["result"]["content"][0]["text"].AsString!);
                Assert.Equal(1, result[CheckTools.WallGaps]["total"].AsInt64);
                Assert.Equal(20, result[CheckTools.WallGaps]["findings"][0]["gap_mm"].AsDouble);
                Assert.Empty(_h.Revit.Committed);

                HttpReply bad = await RawHttp.RpcAsync(server.Port, "tools/call", JsonValue.NewObject()
                    .Add("name", CheckTools.CheckModel)
                    .Add("arguments", JsonParser.Parse("{\"checks\":[\"everything\"]}")));
                Assert.Equal(true, bad.Json["result"]["isError"].AsBoolean);
            }
        }

        [Fact]
        public void ToolsList_N5Share_StaysSmall()
        {
            // Lượt 2 có ba đợt chia phần còn lại của trần 80 000 ký tự (sau lượt 1: 51 916). Đo 09/12/2026: xem bàn giao nc5.md.
            int length = ToolCatalog.CreateAll().Where(t => t.Name == CheckTools.CheckModel).Sum(t => t.ToDefinition().ToJson().ToJson().Length + 1);
            Assert.True(length < 2500, "lệnh N5 dài " + length + " ký tự");
        }

        [Fact]
        public void RevitSide_IsReadOnly_AndReadsRoomsWithItsOwnFunction()
        {
            string tools = RepoLayout.PathOf("src", "AIchatREVIT.Tools");
            string code = Regex.Replace(File.ReadAllText(Path.Combine(tools, "RevitBackend.Nc5.cs")), @"//.*|/\*[\s\S]*?\*/", string.Empty);

            // Không mở Transaction, không xoá, không tạo, không đặt thông số, không đổi chỗ nối của tường.
            foreach (string forbidden in new[] { "Transaction", "Delete", ".Create", "NewFamilyInstance", ".Set(", "SetParameter", "RunWrite",
                "JoinGeometryUtils", "DisallowWallJoinAtEnd", "AllowWallJoinAtEnd", "UnitUtils", "#if" })
            {
                Assert.DoesNotContain(forbidden, code);
            }

            // Phòng đọc bằng hàm riêng của N5 (kế hoạch: không dùng chung hàm đọc phòng của N1).
            Assert.DoesNotContain("Nc1", code);
            Assert.Contains("OST_Rooms", code);
            Assert.Contains("GetWarnings", code);
            Assert.Contains("ElementsAtJoin", code);

            string core = Regex.Replace(File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Tools.Core", "Groups", "CheckTools.cs")), @"//.*", string.Empty);
            Assert.DoesNotContain("Nc1", core);
        }

        [Fact]
        public void BackendFile_DeclaresOnlyReadMethods_ForN5()
        {
            string backend = Regex.Replace(File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Tools.Core", "Backend.Nc5.cs")), @"//.*", string.Empty);
            Assert.DoesNotContain("IRevitWriter", backend);
            List<string> methods = typeof(IRevitBackend).GetMethods().Select(m => m.Name).Where(n => n.StartsWith("Nc5", StringComparison.Ordinal)).OrderBy(n => n).ToList();
            Assert.Equal(new[] { "Nc5GetWarnings", "Nc5ListDoorsAndWindows", "Nc5ListPlaced", "Nc5ListRooms", "Nc5ListWalls" }, methods);
            Assert.DoesNotContain(typeof(IRevitWriter).GetMethods(), m => m.Name.StartsWith("Nc5", StringComparison.Ordinal));
        }
    }
}
