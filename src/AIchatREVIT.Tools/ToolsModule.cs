using System;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Lớp Revit API của 13 lệnh (giai đoạn 3): RevitBackend (đọc), RevitWriter (ghi), RevitTransactions (chỗ duy nhất mở
    /// Transaction), RevitUnitConverter (chỗ duy nhất gọi UnitUtils). Khác biệt API giữa các đời gom ở RevitCompat.
    /// </summary>
    public static class ToolsModule
    {
        /// <summary>Tên module, dùng để kiểm module nạp được trên từng nền.</summary>
        public const string Name = "AIchatREVIT.Tools";

        /// <summary>Kiểm lúc build rằng project tham chiếu đúng RevitAPI.</summary>
        public static Type RevitDocumentType => typeof(Autodesk.Revit.DB.Document);
    }
}
