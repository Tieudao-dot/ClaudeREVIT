using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tests.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.M1
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M1: bốn lệnh có mặt đúng chỗ trong danh mục, đúng cờ, đúng tên tiếng Việt; trần số mục lấy từ
    /// <see cref="ToolLimits"/>; vượt trần bị schema chặn; chạy qua HTTP thật trên 127.0.0.1.
    /// </summary>
    public sealed class M1CatalogTests
    {
        private static readonly string[] M1Tools =
        {
            BulkTools.FindElements, BulkTools.ChangeTypes, BulkTools.SetParametersByFilter, NumberingTools.RenumberElements,
        };

        [Fact]
        public void FourTools_InTheM1Groups_WithTheRightFlags()
        {
            List<string> m1 = ToolGroups.All.Where(g => g.Name.StartsWith("m1-", StringComparison.Ordinal)).SelectMany(g => g.Tools).Select(t => t.Name).ToList();
            Assert.Equal(M1Tools, m1);
            Dictionary<string, ToolSpec> specs = ToolCatalog.CreateAll().ToDictionary(t => t.Name);
            Assert.False(specs[BulkTools.FindElements].Writes);
            Assert.All(M1Tools.Skip(1), name => Assert.True(specs[name].Writes));
            Assert.All(M1Tools, name => Assert.False(specs[name].Destructive));
            Assert.Equal("Đổi loại hàng loạt", ToolNames.DisplayNames[BulkTools.ChangeTypes]);
            Assert.Equal("Đánh số lại", ToolNames.DisplayNames[NumberingTools.RenumberElements]);
        }

        [Fact]
        public void Caps_ComeFromToolLimits_AndOneMoreIsRefusedBySchema()
        {
            Assert.Equal(ToolLimits.MaxBulkElements, MaxItems(BulkTools.ChangeTypes, "element_ids"));
            Assert.Equal(ToolLimits.MaxBulkElements, MaxItems(BulkTools.SetParametersByFilter, "element_ids"));
            Assert.Equal(ToolLimits.MaxBulkParameterChanges, MaxItems(BulkTools.SetParametersByFilter, "changes"));
            Assert.Equal(ToolLimits.MaxRenumberElements, MaxItems(NumberingTools.RenumberElements, "element_ids"));
            Assert.Equal(ToolLimits.MaxFilterConditions, MaxItems(BulkTools.FindElements, "where"));

            using (var h = new ToolHarness())
            {
                string ids = "[" + string.Join(",", Enumerable.Range(1, ToolLimits.MaxRenumberElements + 1)) + "]";
                Assert.Contains("element_ids", h.Fail(NumberingTools.RenumberElements, "{\"element_ids\":" + ids + ",\"mode\":\"sequence\"}"));
                string where = "[" + string.Join(",", Enumerable.Repeat("{\"parameter\":\"Mark\",\"op\":\"is_empty\"}", ToolLimits.MaxFilterConditions + 1)) + "]";
                Assert.Contains("where", h.Fail(BulkTools.FindElements, "{\"category\":\"door\",\"where\":" + where + "}"));
                Assert.Empty(h.Revit.Committed);
            }
        }

        [Fact]
        public async Task OverHttp_FindThenChangeTypes_ThenRenumber()
        {
            using (var h = new ToolHarness())
            using (var server = new McpHttpServer(h.Service, McpToken.FromValue(RawHttp.Token)))
            {
                server.Start();
                HttpReply list = await RawHttp.RpcAsync(server.Port, "tools/list");
                List<string> names = list.Json["result"]["tools"].Items.Select(t => t["name"].AsString!).ToList();
                Assert.All(M1Tools, name => Assert.Contains(name, names));
                Assert.Equal(true, list.Json["result"]["tools"].Items.Single(t => t["name"].AsString == BulkTools.FindElements)["annotations"]["readOnlyHint"].AsBoolean);

                M1Scene.AddD2(h.Revit);
                M1Scene.Doors(h.Revit, 3, level: 2);
                M1Scene.Doors(h.Revit, 2, level: 1);

                JsonValue found = await CallAsync(server, BulkTools.FindElements, "{\"category\":\"door\",\"level\":\"Level 2\"}");
                Assert.Equal(3, found["total"].AsInt64);
                string ids = found["ids"].ToJson();
                JsonValue changed = await CallAsync(server, BulkTools.ChangeTypes, "{\"element_ids\":" + ids + ",\"new_type\":\"D2\"}");
                Assert.Equal(3, changed["changed"].AsInt64);
                JsonValue numbered = await CallAsync(server, NumberingTools.RenumberElements, "{\"element_ids\":" + ids + ",\"mode\":\"sequence\",\"prefix\":\"D2-\"}");
                Assert.Equal("D2-1", numbered["numbers"][0]["new"].AsString);
                Assert.Equal(new[] { "AIchatREVIT: change_types", "AIchatREVIT: renumber_elements" }, h.Revit.Committed);
                Assert.Empty(h.Revit.WrongThreadCalls);
            }
        }

        private static long MaxItems(string tool, string property)
        {
            JsonValue schema = ToolCatalog.CreateAll().Single(t => t.Name == tool).ToDefinition().ToJson()["inputSchema"];
            JsonValue node = schema["properties"][property];
            return node["maxItems"].AsInt64!.Value;
        }

        private static async Task<JsonValue> CallAsync(McpHttpServer server, string tool, string arguments)
        {
            HttpReply reply = await RawHttp.RpcAsync(server.Port, "tools/call", JsonValue.NewObject().Add("name", tool).Add("arguments", JsonParser.Parse(arguments)));
            Assert.Equal(200, reply.Status);
            JsonValue result = reply.Json["result"];
            Assert.False(result["isError"].AsBoolean ?? false, result["content"][0]["text"].AsString);
            return JsonParser.Parse(result["content"][0]["text"].AsString!);
        }
    }
}
