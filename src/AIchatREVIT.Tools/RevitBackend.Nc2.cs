using System;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB.Architecture;

namespace AIchatREVIT.Tools
{
    /// <summary>Đợt nâng cấp N2: phần đọc Revit của cầu thang (lớp RevitBackend chia nhiều file, xem RevitBackend.cs).</summary>
    public sealed partial class RevitBackend
    {
        public int? CountStairsRailings(long stairsId)
        {
            try
            {
                return Doc.GetElement(RevitCompat.ToId(stairsId)) is Stairs stairs ? stairs.GetAssociatedRailings().Count : (int?)null;
            }
            catch (Exception)
            {
                // Chỉ để báo thêm cho Claude; cầu thang đã tạo xong (bước hoàn tác đã đóng), không biến việc đọc hỏng thành lỗi lệnh.
                return null;
            }
        }
    }
}
