using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt LV1 (cổng trong khung chat): một hàm đọc thêm cho <see cref="IRevitBackend"/>, chỉ dùng để đối chiếu phần tử một lệnh có
    /// kế hoạch tạo mới (<see cref="CreationPlan"/>) thật sự tạo với kế hoạch khách đã đồng ý (<see cref="ToolContext.Write{T}"/>).
    /// </summary>
    public partial interface IRevitBackend
    {
        /// <summary>
        /// Id mọi phần tử mô hình hiện có (không tính loại, không tính bản phác thảo / phần tử phụ Revit tự sinh), hoặc null nếu bản này không
        /// liệt kê được. Gọi trên luồng chính, trong Transaction của lệnh ghi; không đổi gì. Bước LV1-RS: trả TẬP ID (không phải số đếm)
        /// để đối chiếu đếm phần tử MỚI theo id: lệnh vừa xoá vừa tạo không lấy phần xoá bù cho phần tạo thừa.
        /// </summary>
        IReadOnlyCollection<long>? ModelElementIds();
    }
}
