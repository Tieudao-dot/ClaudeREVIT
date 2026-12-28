namespace AIchatREVIT.Agent
{
    /// <summary>
    /// Phần nối Claude Code (giai đoạn 2): tìm và chạy claude.exe (<see cref="ClaudeCodeBackend"/>), đọc luồng JSON
    /// (<see cref="ClaudeStreamParser"/>), tài khoản (<see cref="ClaudeAccountService"/>). Không tham chiếu WPF hay Revit.
    /// </summary>
    public static class AgentModule
    {
        /// <summary>Tên module, dùng để kiểm module nạp được trên từng nền.</summary>
        public const string Name = "AIchatREVIT.Agent";
    }
}
