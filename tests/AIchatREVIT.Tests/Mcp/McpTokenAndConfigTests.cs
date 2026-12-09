using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using Xunit;

namespace AIchatREVIT.Tests.Mcp
{
    /// <summary>Mã Bearer mỗi phiên và file cấu hình MCP cho Claude Code.</summary>
    public sealed class McpTokenAndConfigTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "aichatrevit-mcp-" + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            if (Directory.Exists(_dir))
            {
                Directory.Delete(_dir, true);
            }
        }

        [Fact]
        public void Token_IsRandom_LongEnough_AndNeverPrinted()
        {
            string[] tokens = Enumerable.Range(0, 50).Select(_ => McpToken.Generate().Value).ToArray();
            Assert.Equal(50, tokens.Distinct().Count());
            Assert.All(tokens, t =>
            {
                Assert.Equal(43, t.Length); // 32 byte base64url
                Assert.All(t, c => Assert.True(char.IsLetterOrDigit(c) || c == '-' || c == '_'));
            });

            McpToken token = McpToken.Generate();
            Assert.DoesNotContain(token.Value, token.ToString());
        }

        [Fact]
        public void Token_Matches_OnlyTheExactValue()
        {
            McpToken token = McpToken.FromValue("abcDEF123");
            Assert.True(token.Matches("abcDEF123"));
            Assert.False(token.Matches("abcdef123"));
            Assert.False(token.Matches("abcDEF12"));
            Assert.False(token.Matches("abcDEF1234"));
            Assert.False(token.Matches(string.Empty));
            Assert.False(token.Matches(null));
            Assert.Throws<ArgumentException>(() => McpToken.FromValue("has space"));
        }

        [Fact]
        public void ConfigJson_HasHttpServerWithBearerHeader()
        {
            McpToken token = McpToken.FromValue("tok");
            JsonValue json = JsonParser.Parse(McpClientConfigFile.BuildJson("http://127.0.0.1:5000/mcp", token, TimeSpan.FromMinutes(5)));
            JsonValue server = json["mcpServers"]["aichatrevit"];
            Assert.Equal(1, json["mcpServers"].Count);
            Assert.Equal("http", server["type"].AsString);
            Assert.Equal("http://127.0.0.1:5000/mcp", server["url"].AsString);
            Assert.Equal("Bearer tok", server["headers"]["Authorization"].AsString);
            Assert.Equal(300000, server["timeout"].AsInt64);
            Assert.True(server["alwaysLoad"].AsBoolean);
        }

        [Fact]
        public void ConfigFile_IsPerProcess_AndDeletedOnDispose()
        {
            McpClientConfigFile a = McpClientConfigFile.Write(_dir, "http://127.0.0.1:1/mcp", McpToken.Generate(), TimeSpan.FromMinutes(5));
            McpClientConfigFile b = McpClientConfigFile.Write(_dir, "http://127.0.0.1:2/mcp", McpToken.Generate(), TimeSpan.FromMinutes(5));
            Assert.NotEqual(a.Path, b.Path);
            Assert.StartsWith(Path.Combine(_dir, "mcp", "mcp-" + Process.GetCurrentProcess().Id + "-"), a.Path);
            Assert.True(File.Exists(a.Path));
            Assert.Contains("127.0.0.1:1/mcp", File.ReadAllText(a.Path));
            Assert.Empty(Directory.GetFiles(Path.Combine(_dir, "mcp"), "*.tmp"));

            a.Dispose();
            Assert.False(File.Exists(a.Path));
            Assert.True(File.Exists(b.Path), "xoá file của mình không được đụng file của cửa sổ khác");
            a.Dispose();
            b.Dispose();
        }

        [Fact]
        public void Startup_CleansFilesOfDeadProcesses_KeepsLiveOnes()
        {
            string folder = Path.Combine(_dir, "mcp");
            Directory.CreateDirectory(folder);
            string dead = Path.Combine(folder, "mcp-2147483000-deadbeef0000.json");
            string live = Path.Combine(folder, "mcp-" + Process.GetCurrentProcess().Id + "-aaaaaaaaaaaa.json");
            string other = Path.Combine(folder, "notes.txt");
            File.WriteAllText(dead, "{}");
            File.WriteAllText(live, "{}");
            File.WriteAllText(other, "x");

            McpClientConfigFile created = McpClientConfigFile.Write(_dir, "http://127.0.0.1:3/mcp", McpToken.Generate(), TimeSpan.FromMinutes(5));
            Assert.False(File.Exists(dead));
            Assert.True(File.Exists(live));
            Assert.True(File.Exists(other));
            created.Dispose();
        }
    }
}
