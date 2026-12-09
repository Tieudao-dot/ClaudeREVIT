using System;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tests.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>Đầu-cuối: HTTP thật trên 127.0.0.1 → MCP server → 16 lệnh → hàng đợi → luồng chính giả → Revit giả.</summary>
    public sealed class ToolsOverHttpTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();
        private readonly McpHttpServer _server;

        public ToolsOverHttpTests()
        {
            _server = new McpHttpServer(_h.Service, McpToken.FromValue(RawHttp.Token));
            _server.Start();
        }

        public void Dispose()
        {
            _server.Dispose();
            Assert.Empty(_h.Revit.WrongThreadCalls);
            _h.Dispose();
        }

        [Fact]
        public async Task ToolsList_Returns16ToolsWithSchemas()
        {
            HttpReply reply = await RawHttp.RpcAsync(_server.Port, "tools/list");
            Assert.Equal(200, reply.Status);
            JsonValue tools = reply.Json["result"]["tools"];
            Assert.Equal(ToolNames.All, tools.Items.Select(t => t["name"].AsString));
            Assert.All(tools.Items, t => Assert.Equal("object", t["inputSchema"]["type"].AsString));
            Assert.Equal(true, tools.Items.Single(t => t["name"].AsString == ToolNames.DeleteElements)["annotations"]["destructiveHint"].AsBoolean);
        }

        [Fact]
        public async Task CreateWalls_OverHttp_ChangesTheModelInOneTransaction()
        {
            JsonValue parameters = JsonValue.NewObject()
                .Add("name", ToolNames.CreateWalls)
                .Add("arguments", JsonParser.Parse("{\"level\":\"Level 1\",\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":6000,\"y_mm\":0}},"
                    + "{\"start\":{\"x_mm\":6000,\"y_mm\":0},\"end\":{\"x_mm\":6000,\"y_mm\":4000}}]}"));
            HttpReply reply = await RawHttp.ModernRpcAsync(_server.Port, "tools/call", parameters);
            Assert.Equal(200, reply.Status);
            JsonValue result = reply.Json["result"];
            Assert.Equal(false, result["isError"].AsBoolean);
            JsonValue body = JsonParser.Parse(result["content"][0]["text"].AsString!);
            Assert.Equal(2, body["created"].AsInt64);
            Assert.Equal(new[] { "AIchatREVIT: create_walls" }, _h.Revit.Committed);
        }

        [Fact]
        public async Task ListMoveCopy_OverHttp_FindTheColumn_MoveIt_CopyIt()
        {
            // Bước test tổng thể: ba lệnh mới đi đủ đường HTTP thật → hàng đợi → luồng chính giả, như các lệnh khác.
            _h.Ok(ToolNames.PlaceColumns, "{\"level\":\"Level 1\",\"column_type\":\"300 x 450mm\",\"points\":[{\"x_mm\":12000,\"y_mm\":12000}]}");
            _h.Revit.Committed.Clear();

            JsonValue listed = await CallAsync(ToolNames.ListElements, "{\"category\":\"column\"}");
            long id = listed["elements"][0]["id"].AsInt64!.Value;
            Assert.Equal(12000, listed["elements"][0]["location"]["x_mm"].AsDouble);

            JsonValue moved = await CallAsync(ToolNames.MoveElements, "{\"element_ids\":[" + id + "],\"dx_mm\":500}");
            Assert.Equal(12500, moved["elements"][0]["location"]["x_mm"].AsDouble);

            JsonValue copied = await CallAsync(ToolNames.CopyElements, "{\"element_ids\":[" + id + "],\"to_level\":\"Level 2\"}");
            Assert.Equal("Level 2", copied["elements"][0]["level"].AsString);
            Assert.Equal(new[] { "AIchatREVIT: move_elements", "AIchatREVIT: copy_elements" }, _h.Revit.Committed);
        }

        private async Task<JsonValue> CallAsync(string tool, string arguments)
        {
            HttpReply reply = await RawHttp.RpcAsync(_server.Port, "tools/call", JsonValue.NewObject().Add("name", tool).Add("arguments", JsonParser.Parse(arguments)));
            Assert.Equal(200, reply.Status);
            JsonValue result = reply.Json["result"];
            Assert.True(result["isError"].AsBoolean == false, result["content"][0]["text"].AsString);
            return JsonParser.Parse(result["content"][0]["text"].AsString!);
        }

        [Fact]
        public async Task InvalidArguments_ComeBackAsToolError_NotProtocolError()
        {
            JsonValue parameters = JsonValue.NewObject().Add("name", ToolNames.CreateLevel).Add("arguments", JsonParser.Parse("{\"levels\":[]}"));
            HttpReply reply = await RawHttp.RpcAsync(_server.Port, "tools/call", parameters);
            Assert.Equal(200, reply.Status);
            Assert.Equal(true, reply.Json["result"]["isError"].AsBoolean);
            Assert.Contains("levels: needs at least 1", reply.Json["result"]["content"][0]["text"].AsString);
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public async Task ConcurrentCalls_AllRunOnTheMainThread()
        {
            Task<HttpReply>[] calls = Enumerable.Range(0, 8).Select(i => RawHttp.RpcAsync(_server.Port, "tools/call",
                JsonValue.NewObject().Add("name", ToolNames.CreateLevel)
                    .Add("arguments", JsonParser.Parse("{\"levels\":[{\"elevation_mm\":" + (10000 + (i * 3000)) + ",\"name\":\"L" + i + "\"}]}")), i + 1)).ToArray();
            HttpReply[] replies = await Task.WhenAll(calls);
            Assert.All(replies, r => Assert.Equal(false, r.Json["result"]["isError"].AsBoolean));
            Assert.Equal(8, _h.Revit.Committed.Count);
            Assert.Equal(10, _h.Revit.Levels.Count);
        }
    }
}
