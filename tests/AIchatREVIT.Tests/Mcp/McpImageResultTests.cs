using System;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tests.Tools;
using AIchatREVIT.Tests.Tools.Nc0;
using AIchatREVIT.Tests.Tools.Nc6;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Mcp
{
    /// <summary>
    /// Đợt nâng cấp N6: kết quả lệnh MCP có ảnh. Khối chữ (JSON) đứng trước, khối ảnh <c>{"type":"image","data":base64,
    /// "mimeType":"image/png"}</c> đứng sau; lỗi không bao giờ kèm ảnh; đi được qua HTTP thật (kiểu cũ và kiểu 2026-07-28).
    /// </summary>
    public sealed class McpImageResultTests
    {
        [Fact]
        public void ToJson_TextFirst_ThenTheImageBlock()
        {
            byte[] png = FakeRevit.Nc6Png(8, 6);
            JsonValue json = McpToolResult.Success("{\"view\":\"Level 1\"}", new McpToolImage(png, "image/png")).ToJson();

            JsonValue[] blocks = json["content"].Items.ToArray();
            Assert.Equal(2, blocks.Length);
            Assert.Equal("text", blocks[0]["type"].AsString);
            Assert.Equal("{\"view\":\"Level 1\"}", blocks[0]["text"].AsString);
            Assert.Equal("image", blocks[1]["type"].AsString);
            Assert.Equal("image/png", blocks[1]["mimeType"].AsString);
            Assert.Equal(png, Convert.FromBase64String(blocks[1]["data"].AsString!));
            Assert.False(json["isError"].AsBoolean ?? false);

            // Kết quả không ảnh giữ nguyên dạng cũ: một khối chữ.
            Assert.Single(McpToolResult.Success("{}").ToJson()["content"].Items);
            JsonValue error = McpToolResult.Error("lỗi").ToJson();
            Assert.Single(error["content"].Items);
            Assert.True(error["isError"].AsBoolean);
        }

        [Fact]
        public void Image_KeepsItsOwnCopyOfTheBytes()
        {
            byte[] png = FakeRevit.Nc6Png(8, 6);
            var image = new McpToolImage(png, "image/png");
            png[0] = 0;
            Assert.Equal(0x89, image.GetBytes()[0]);
            image.GetBytes()[1] = 0;
            Assert.Equal((byte)'P', image.GetBytes()[1]);
            Assert.Equal(FakeRevit.Nc6Png(8, 6).Length, image.Length);
            Assert.Throws<ArgumentException>(() => new McpToolImage(new byte[0], "image/png"));
            Assert.Throws<ArgumentException>(() => new McpToolImage(png, ""));
        }

        [Fact]
        public async Task ViewImage_OverRealHttp_ArrivesAsAnImageBlock_DeclineArrivesAsAnErrorWithoutOne()
        {
            using (var r = new Nc6Rig())
            using (var server = new McpHttpServer(r.Service, McpToken.FromValue(RawHttp.Token), new McpServerOptions()))
            {
                server.Start();
                JsonValue call = JsonValue.NewObject().Add("name", ViewImageTools.GetViewImage)
                    .Add("arguments", JsonValue.NewObject().Add("view", "South").Add("max_size_px", 640));

                HttpReply reply = await RawHttp.RpcAsync(server.Port, "tools/call", call);
                Assert.Equal(200, reply.Status);
                JsonValue[] blocks = reply.Json["result"]["content"].Items.ToArray();
                Assert.Equal(new[] { "text", "image" }, blocks.Select(b => b["type"].AsString));
                Assert.Equal("South", JsonParser.Parse(blocks[0]["text"].AsString!)["view"].AsString);
                Assert.Equal(FakeRevit.Nc6Png(640, 480), Convert.FromBase64String(blocks[1]["data"].AsString!));
                Assert.Equal("image/png", blocks[1]["mimeType"].AsString);

                HttpReply modern = await RawHttp.ModernRpcAsync(server.Port, "tools/call", JsonValue.NewObject().Add("name", ViewImageTools.GetViewImage)
                    .Add("arguments", JsonValue.NewObject().Add("view", "North")), id: 2);
                Assert.Equal(200, modern.Status);
                Assert.Equal(new[] { "text", "image" }, modern.Json["result"]["content"].Items.Select(b => b["type"].AsString));

                r.Consent.Answer = ImageConsentAnswer.No;
                HttpReply declined = await RawHttp.RpcAsync(server.Port, "tools/call", call, id: 3);
                Assert.True(declined.Json["result"]["isError"].AsBoolean);
                Assert.Equal(new[] { "text" }, declined.Json["result"]["content"].Items.Select(b => b["type"].AsString));
                Assert.DoesNotContain("iVBORw0KGgo", declined.Body);
                Assert.Empty(r.TempLeft());
            }
        }

        [Fact]
        public async Task ToolsList_HasBothN6Tools_AndTheirShareIsMeasured()
        {
            using (var h = new ToolHarness())
            using (var server = new McpHttpServer(h.Service, McpToken.FromValue(RawHttp.Token), new McpServerOptions()))
            {
                server.Start();
                HttpReply reply = await RawHttp.RpcAsync(server.Port, "tools/list");
                JsonValue[] tools = reply.Json["result"]["tools"].Items.ToArray();
                JsonValue[] n6 = tools.Where(t => t["name"].AsString == ViewImageTools.GetViewImage || t["name"].AsString == CadTools.ReadCadLines).ToArray();
                Assert.Equal(2, n6.Length);
                Assert.All(n6, t => Assert.True(t["annotations"]["readOnlyHint"].AsBoolean ?? true));

                // Ngân sách tools/list (docs/ban-giao/nc6.md): phần của N6 giữ dưới 4 000 ký tự, cả danh sách dưới trần chung.
                int n6Length = n6.Sum(t => t.ToJson().Length + 1);
                Assert.True(n6Length < Nc6Budget, "hai lệnh N6 dài " + n6Length + " ký tự");
                Assert.True(reply.Json["result"]["tools"].ToJson().Length < ToolListSnapshotTests.MaxToolListChars);
            }
        }

        /// <summary>Trần riêng cho hai lệnh N6 trong tools/list (số trong test, khách không thấy).</summary>
        private const int Nc6Budget = 4000;
    }
}
