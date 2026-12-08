using ClaudeREVIT.Agent;
using ClaudeREVIT.Mcp;
using Xunit;

namespace ClaudeREVIT.Tests
{
    /// <summary>Các module dùng chung (netstandard2.0) nạp được trên nền đang chạy test.</summary>
    public sealed class ModuleTests
    {
        [Fact]
        public void AgentModule_Loads()
        {
            Assert.Equal("ClaudeREVIT.Agent", AgentModule.Name);
            Assert.Equal("ClaudeREVIT.Agent", typeof(AgentModule).Assembly.GetName().Name);
        }

        [Fact]
        public void McpModule_Loads()
        {
            Assert.Equal("ClaudeREVIT.Mcp", typeof(McpServerDefaults).Assembly.GetName().Name);
        }
    }
}
