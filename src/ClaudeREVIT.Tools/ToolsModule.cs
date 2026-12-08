using System;

namespace ClaudeREVIT.Tools
{
    /// <summary>
    /// Chỗ giữ chỗ của giai đoạn 0. Giai đoạn 3 thêm 13 lệnh Revit API.
    /// Chỗ Revit API khác nhau giữa các đời sẽ gom về một file trong project này.
    /// </summary>
    public static class ToolsModule
    {
        /// <summary>Tên module, dùng để kiểm module nạp được trên từng nền.</summary>
        public const string Name = "ClaudeREVIT.Tools";

        /// <summary>Kiểm lúc build rằng project tham chiếu đúng RevitAPI.</summary>
        public static Type RevitDocumentType => typeof(Autodesk.Revit.DB.Document);
    }
}
