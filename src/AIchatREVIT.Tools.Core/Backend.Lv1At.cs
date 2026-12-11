namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt LV1 (cổng trong khung chat): một hàm đọc thêm cho <see cref="IRevitBackend"/>, chỉ dùng để đối chiếu số phần tử một lệnh có
    /// kế hoạch tạo mới (<see cref="CreationPlan"/>) thật sự tạo với kế hoạch khách đã đồng ý (<see cref="ToolContext.Write{T}"/>).
    /// </summary>
    public partial interface IRevitBackend
    {
        /// <summary>
        /// Số phần tử mô hình hiện có (không tính loại, không tính bản phác thảo / phần tử phụ Revit tự sinh), hoặc null nếu bản này không đếm
        /// được. Gọi trên luồng chính, trong Transaction của lệnh ghi; không đổi gì.
        /// </summary>
        int? CountModelElements();
    }
}
