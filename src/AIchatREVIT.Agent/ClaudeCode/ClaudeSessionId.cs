namespace AIchatREVIT.Agent
{
    /// <summary>
    /// Quy tắc duy nhất cho mã phiên Claude Code mà add-in đưa vào <c>--resume &lt;mã&gt;</c> (bước khép K3). Dùng ở
    /// <see cref="ClaudeCodeBackend.RestoreConversation"/>, <see cref="ClaudeCommandLine.ForTurn"/> và khi đọc file lịch sử
    /// (<c>ChatHistoryRecord.IsSessionId</c> gọi lại hàm này); không viết quy tắc thứ hai ở chỗ khác.
    /// </summary>
    /// <remarks>
    /// Mã hợp lệ: 1–<see cref="MaxChars"/> ký tự chữ cái Latin, chữ số, <c>-</c>, <c>_</c>, <c>.</c>, không bắt đầu bằng <c>-</c> hay
    /// <c>.</c>. Claude Code dùng mã dạng UUID. Mã đến từ file lịch sử nằm ngoài add-in (người khác hay phần mềm khác sửa được):
    /// mã lạ như <c>--settings=…</c> mà đưa nguyên vào dòng lệnh thì Claude Code (giá trị của <c>--resume</c> là tuỳ chọn) sẽ hiểu
    /// thành một cờ riêng. Mã không hợp lệ thì bỏ, lượt sau mở phiên Claude mới.
    /// </remarks>
    public static class ClaudeSessionId
    {
        /// <summary>Độ dài tối đa của mã phiên (số kỹ thuật; mã UUID dài 36 ký tự).</summary>
        public const int MaxChars = 128;

        /// <summary>Mã có dùng được cho <c>--resume</c> không.</summary>
        public static bool IsValid(string? value)
        {
            if (string.IsNullOrEmpty(value) || value!.Length > MaxChars || value[0] == '-' || value[0] == '.')
            {
                return false;
            }

            foreach (char c in value)
            {
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-' || c == '_' || c == '.';
                if (!ok)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
