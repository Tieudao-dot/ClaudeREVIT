using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Skills;
using AIchatREVIT.Tests.Mcp;
using AIchatREVIT.Tests.Skills;
using AIchatREVIT.Tests.Tools;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Gop
{
    /// <summary>
    /// Bước gộp: MCP server dựng lại cổng nghe (giai đoạn 4) vẫn giữ đủ lệnh vẽ (16 lệnh trước đợt nâng cấp, nay đếm theo danh mục)
    /// + 2 lệnh Skill vẽ (giai đoạn 5) và cùng mã
    /// Bearer của phiên Revit.
    /// </summary>
    public sealed class McpRebuildWithSkillsTests
    {
        [Fact]
        public async Task RebuiltListener_StillServes16DrawingAnd2SkillTools_WithTheSameToken()
        {
            using (var box = new SkillSandbox())
            using (var h = new ToolHarness())
            {
                box.AddDefault("luoi-truc", "Lưới trục.", "Bước 1: create_grids.");
                IMcpToolProvider tools = new CompositeToolProvider(h.Service, new CommandLoggedTools(new SkillToolProvider(box.Library()), h.Log));
                var options = new McpServerOptions
                {
                    ListenerRestartDelay = TimeSpan.FromMilliseconds(50),
                    ListenerRestartAttempts = 1 + (int)((McpLimits.ListenerRestartAttempts - 1) * McpLimits.ListenerRestartDelay.TotalMilliseconds / 50), // cùng tổng thời gian thử lại như bản thật
                    ReceiveTimeout = TimeSpan.FromSeconds(2),
                    DisconnectPollInterval = TimeSpan.FromMilliseconds(50),
                };
                using (var server = new McpHttpServer(tools, McpToken.FromValue(RawHttp.Token), options))
                {
                    server.Start();
                    int port = server.Port;
                    List<string> expected = ToolCatalog.CreateAll().Select(t => t.Name)
                        .Concat(new[] { SkillToolProvider.ListSkillsName, SkillToolProvider.ReadSkillName }).ToList();
                    // Đợt nâng cấp N0: đếm theo danh mục (trước N0 viết cứng 18 = 16 + 2).
                    Assert.Equal(ToolGroups.All.Sum(g => g.Tools.Count) + 2, expected.Count);
                    Assert.Equal(expected, await ToolNamesAsync(port));

                    server.BreakListenerForTest();
                    Assert.True(await WaitUntilAsync(() => server.ListenerRestarts >= 1, TimeSpan.FromSeconds(20)), "cổng nghe phải được dựng lại");
                    Assert.Equal(port, server.Port);

                    Assert.Equal(expected, await ToolNamesAsync(port));
                    HttpReply list = await RawHttp.RpcAsync(port, "tools/call",
                        JsonValue.NewObject().Add("name", "read_skill").Add("arguments", JsonValue.NewObject().Add("name", "default/luoi-truc")));
                    Assert.Equal(200, list.Status);
                    Assert.Contains("create_grids", list.Body);

                    // Mã cũ của phiên vẫn là mã duy nhất được nhận; mã khác hay thiếu mã bị từ chối.
                    string body = JsonValue.NewObject().Add("jsonrpc", "2.0").Add("id", 1).Add("method", "tools/list").ToJson();
                    HttpReply wrong = await RawHttp.PostAsync(port, body, new Dictionary<string, string> { ["Authorization"] = "Bearer sai-ma-0123456789abcdefghijklmnopqrstuvwxyz" }, auth: false);
                    Assert.Equal(401, wrong.Status);
                    HttpReply none = await RawHttp.PostAsync(port, body, auth: false);
                    Assert.Equal(401, none.Status);
                    Assert.True(server.IsRunning);
                }
            }
        }

        private static async Task<List<string>> ToolNamesAsync(int port)
        {
            HttpReply reply = await RawHttp.RpcAsync(port, "tools/list");
            Assert.Equal(200, reply.Status);
            return reply.Json["result"]["tools"].Items.Select(t => t["name"].AsString ?? string.Empty).ToList();
        }

        private static async Task<bool> WaitUntilAsync(Func<bool> condition, TimeSpan timeout)
        {
            var watch = Stopwatch.StartNew();
            while (watch.Elapsed < timeout)
            {
                if (condition())
                {
                    return true;
                }

                await Task.Delay(20);
            }

            return condition();
        }
    }
}
