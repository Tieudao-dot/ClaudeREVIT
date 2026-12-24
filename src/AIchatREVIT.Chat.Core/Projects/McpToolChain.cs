using System;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Chat.Projects
{
    /// <summary>
    /// Thứ tự bọc bộ lệnh của MCP server, gom một chỗ để test được không cần Revit. <see cref="CompositeToolProvider"/> chụp danh sách
    /// lệnh một lần lúc dựng, còn danh sách của <see cref="ProjectToolProvider"/> đổi theo file Revit đang mở, nên lớp dự án phải ở
    /// ngoài cùng.
    /// </summary>
    public static class McpToolChain
    {
        /// <param name="core">Bộ lệnh vẽ và lệnh đọc Skill vẽ.</param>
        /// <param name="dialogs">Lệnh hỏi đáp với khách (<c>ask_user</c>, <c>record_choice</c>), chỉ-đọc.</param>
        /// <param name="outer">Lớp thư mục dự án.</param>
        /// <param name="packs">Bộ lệnh vẽ, để thêm lệnh của gói đang bật (lớp này nằm TRONG lớp dự án); null = không có lớp gói.</param>
        public static IMcpToolProvider Compose(IMcpToolProvider core, IMcpToolProvider dialogs, Func<IMcpToolProvider, IMcpToolProvider> outer,
            ToolService? packs = null)
        {
            if (outer == null)
            {
                throw new ArgumentNullException(nameof(outer));
            }

            IMcpToolProvider all = new CompositeToolProvider(core, dialogs);
            return outer(packs == null ? all : new PackToolProvider(all, packs));
        }
    }
}
