using System;
using AIchatREVIT.Mcp;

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
        public static IMcpToolProvider Compose(IMcpToolProvider core, IMcpToolProvider dialogs, Func<IMcpToolProvider, IMcpToolProvider> outer)
        {
            if (outer == null)
            {
                throw new ArgumentNullException(nameof(outer));
            }

            return outer(new CompositeToolProvider(core, dialogs));
        }
    }
}
