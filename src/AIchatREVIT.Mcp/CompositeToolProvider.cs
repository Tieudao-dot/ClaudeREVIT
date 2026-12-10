using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Json;

namespace AIchatREVIT.Mcp
{
    /// <summary>
    /// Gộp nhiều nơi cung cấp lệnh thành một cho MCP server (giai đoạn 5: 13 lệnh Revit + 2 lệnh đọc skill; từ bước test tổng thể 16 lệnh Revit; từ đợt nâng cấp N0 số lệnh Revit theo danh sách nhóm ở ToolGroups). Tên lệnh không
    /// được trùng giữa các nơi; lệnh được chuyển cho đúng nơi khai báo nó.
    /// </summary>
    public sealed class CompositeToolProvider : IMcpToolProvider
    {
        private readonly IReadOnlyList<McpToolDefinition> _definitions;
        private readonly Dictionary<string, IMcpToolProvider> _owners = new Dictionary<string, IMcpToolProvider>(StringComparer.Ordinal);

        public CompositeToolProvider(params IMcpToolProvider[] providers)
        {
            if (providers == null || providers.Length == 0)
            {
                throw new ArgumentException("Cần ít nhất một nơi cung cấp lệnh.", nameof(providers));
            }

            var definitions = new List<McpToolDefinition>();
            foreach (IMcpToolProvider provider in providers)
            {
                if (provider == null)
                {
                    throw new ArgumentNullException(nameof(providers));
                }

                foreach (McpToolDefinition definition in provider.ListTools())
                {
                    if (_owners.ContainsKey(definition.Name))
                    {
                        throw new ArgumentException("Hai nơi cung cấp cùng một lệnh: " + definition.Name, nameof(providers));
                    }

                    _owners[definition.Name] = provider;
                    definitions.Add(definition);
                }
            }

            _definitions = definitions;
        }

        public IReadOnlyList<McpToolDefinition> ListTools() => _definitions;

        public Task<McpToolResult> CallToolAsync(string name, JsonValue arguments, CancellationToken cancellation)
        {
            if (name != null && _owners.TryGetValue(name, out IMcpToolProvider? owner))
            {
                return owner.CallToolAsync(name, arguments, cancellation);
            }

            return Task.FromResult(McpToolResult.Error("Unknown tool \"" + name + "\". Available tools: "
                + string.Join(", ", _definitions.Select(d => d.Name)) + "."));
        }
    }
}
