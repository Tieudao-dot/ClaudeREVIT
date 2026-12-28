using AIchatREVIT.LoopbackProbe;
using AIchatREVIT.Mcp;
using System.Net;
using Xunit;
using Xunit.Abstractions;

namespace AIchatREVIT.Tests
{
    /// <summary>
    /// Câu hỏi kỹ thuật (a): nghe HTTP trên 127.0.0.1. Cách MCP server sẽ dùng (TcpListener) phải chạy được;
    /// kết quả HttpListener chỉ ghi lại để so sánh, không làm trượt test (nó có thể cần quyền admin trên Windows).
    /// Lưu ý: máy CI của GitHub chạy bằng tài khoản admin; phép thử bằng tài khoản thường nằm ở
    /// tests/AIchatREVIT.LoopbackProbe/run-as-standard-user.ps1.
    /// </summary>
    public sealed class LoopbackTests
    {
        private readonly ITestOutputHelper _output;

        public LoopbackTests(ITestOutputHelper output)
        {
            _output = output;
        }

        [Fact]
        public void McpServer_BindsToLoopbackOnly_WithRandomPort()
        {
            Assert.Equal(IPAddress.Loopback, McpServerDefaults.BindAddress);
            Assert.True(IPAddress.IsLoopback(McpServerDefaults.BindAddress));
            Assert.Equal(0, McpServerDefaults.Port);
            Assert.Equal("aichatrevit", McpServerDefaults.ServerName);
        }

        [Fact]
        public void TcpListener_OnLoopback_ServesHttpRequest()
        {
            _output.WriteLine(LoopbackChecks.DescribeEnvironment());
            LoopbackCheckResult result = LoopbackChecks.TcpListenerOnLoopback();
            _output.WriteLine(result.ToString());
            Assert.True(result.Success, result.ToString());
        }

        [Fact]
        public void HttpListener_Results_AreRecorded()
        {
            _output.WriteLine(LoopbackChecks.DescribeEnvironment());
            _output.WriteLine(LoopbackChecks.HttpListenerPrefix("127.0.0.1").ToString());
            _output.WriteLine(LoopbackChecks.HttpListenerPrefix("localhost").ToString());
        }
    }
}
