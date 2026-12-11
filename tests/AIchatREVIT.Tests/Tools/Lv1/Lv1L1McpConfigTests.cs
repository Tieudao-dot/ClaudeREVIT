using System;
using System.IO;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Lv1
{
    /// <summary>
    /// Đợt LV1, luồng L1: sửa lỗi nhẹ để lại từ bước test LV1-0 (<c>docs/ban-giao/lv1-0-test.md</c>). Ghi file cấu hình MCP thứ hai (chế độ nạp
    /// theo nhu cầu, tính năng thử nghiệm) thất bại không được làm MCP chết cả khi công tắc TẮT: bỏ file thứ hai, coi như nạp hết.
    /// </summary>
    public sealed class Lv1L1McpConfigTests
    {
        private static string TempFolder() => Path.Combine(Path.GetTempPath(), "aichat-lv1l1-" + Guid.NewGuid().ToString("N"));

        private static void Cleanup(string folder)
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }

        [Theory]
        [InlineData(typeof(IOException))]
        [InlineData(typeof(UnauthorizedAccessException))]
        [InlineData(typeof(InvalidOperationException))]
        public void FailingToWriteTheSecondFile_KeepsTheMainConfig_AndLeavesNoPieces(Type failure)
        {
            string dir = TempFolder();
            try
            {
                McpToken token = McpToken.Generate();
                int calls = 0;
                McpClientConfigFile file = McpClientConfigFile.Write(dir, "http://127.0.0.1:1/mcp", "http://127.0.0.1:1/mcp?load=ondemand", token, TimeSpan.FromMinutes(5), (path, content) =>
                {
                    calls++;
                    if (path.EndsWith("-ondemand.json", StringComparison.Ordinal))
                    {
                        File.WriteAllText(path + ".tmp", "nửa chừng"); // mảnh dở do lần ghi hỏng để lại
                        throw (Exception)Activator.CreateInstance(failure, "ghi hỏng")!;
                    }

                    File.WriteAllText(path, content);
                });

                Assert.Equal(2, calls);
                Assert.True(File.Exists(file.Path));
                Assert.Null(file.OnDemandPath); // coi như nạp hết (backend rơi về file thường, kèm một dòng báo)
                Assert.True(JsonParser.Parse(File.ReadAllText(file.Path))["mcpServers"]["aichatrevit"]["alwaysLoad"].AsBoolean);
                Assert.Equal(new[] { file.Path }, Directory.GetFiles(Path.Combine(dir, "mcp")));
                file.Dispose();
                Assert.Empty(Directory.GetFiles(Path.Combine(dir, "mcp")));
            }
            finally
            {
                Cleanup(dir);
            }
        }

        [Fact]
        public void FailingToWriteTheMainFile_StillThrows_BecauseThatFileIsEssential()
        {
            string dir = TempFolder();
            try
            {
                McpToken token = McpToken.Generate();
                Assert.Throws<IOException>(() => McpClientConfigFile.Write(dir, "http://127.0.0.1:1/mcp", "http://127.0.0.1:1/mcp?load=ondemand", token, TimeSpan.FromMinutes(5),
                    (path, content) => throw new IOException("đĩa đầy")));
            }
            finally
            {
                Cleanup(dir);
            }
        }

        [Fact]
        public void WhenBothFilesAreWritten_BehaviourIsUnchanged()
        {
            string dir = TempFolder();
            try
            {
                McpToken token = McpToken.Generate();
                McpClientConfigFile file = McpClientConfigFile.Write(dir, "http://127.0.0.1:1/mcp", "http://127.0.0.1:1/mcp?load=ondemand", token, TimeSpan.FromMinutes(5));
                Assert.NotNull(file.OnDemandPath);
                Assert.Equal(2, Directory.GetFiles(Path.Combine(dir, "mcp")).Length);
                Assert.DoesNotContain("alwaysLoad", File.ReadAllText(file.OnDemandPath!));
                file.Dispose();
            }
            finally
            {
                Cleanup(dir);
            }
        }
    }
}
