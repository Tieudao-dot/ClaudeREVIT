using System;
using AIchatREVIT.Agent;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Addin
{
    /// <summary>
    /// Nhật ký chẩn đoán <c>logs\context.log</c>: mỗi lượt một dòng số token của cuộc trò chuyện và cửa sổ model. Chỉ có thời điểm,
    /// tiến trình Revit và số; không có nội dung chat, tên file hay mã phiên. Cùng giới hạn cỡ / số file với nhật ký lệnh.
    /// </summary>
    internal static class ContextUsageLog
    {
        private const string Header = "# Độ dài cuộc trò chuyện AIchatREVIT: thời điểm | tiến trình Revit | context | tokens | window. Chỉ có số.";

        public static void Attach(ClaudeCodeBackend backend)
        {
            try
            {
                var file = new CommandLogFile(SafetyServices.LogDirectory, SensitiveText.Redact, filePrefix: "context", header: Header);
                backend.ContextMeasured += usage => file.AppendLine(ContextUsage.LogLine(usage));
            }
            catch (Exception)
            {
                // Không có nhật ký thì thôi: khung chat vẫn chạy.
            }
        }
    }
}
