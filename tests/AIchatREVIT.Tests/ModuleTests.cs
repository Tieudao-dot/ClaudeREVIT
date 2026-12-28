using AIchatREVIT.Agent;
using AIchatREVIT.Mcp;
using Xunit;

namespace AIchatREVIT.Tests
{
    /// <summary>Các module dùng chung (netstandard2.0) nạp được trên nền đang chạy test.</summary>
    public sealed class ModuleTests
    {
        [Fact]
        public void AgentModule_Loads()
        {
            Assert.Equal("AIchatREVIT.Agent", AgentModule.Name);
            Assert.Equal("AIchatREVIT.Agent", typeof(AgentModule).Assembly.GetName().Name);
        }

        [Fact]
        public void McpModule_Loads()
        {
            Assert.Equal("AIchatREVIT.Mcp", typeof(McpServerDefaults).Assembly.GetName().Name);
        }
    }
}
