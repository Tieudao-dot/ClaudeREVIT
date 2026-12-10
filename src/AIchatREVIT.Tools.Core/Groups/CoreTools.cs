namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Nhóm 16 lệnh có từ trước đợt nâng cấp: 13 lệnh của giai đoạn 3 (4 lệnh đọc rồi 9 lệnh ghi) và ba lệnh của bước test
    /// tổng thể (<c>list_elements</c>, <c>move_elements</c>, <c>copy_elements</c>). Thứ tự ở đây là thứ tự Claude thấy trong
    /// <c>tools/list</c> từ trước N0 (test <c>ToolListSnapshotTests</c> so từng ký tự với ảnh chụp trước N0): không đổi chỗ, không
    /// thêm lệnh mới vào nhóm này. Lệnh mới của đợt nâng cấp nằm ở nhóm riêng (<c>docs/nang-cap/cho-cam.md</c>).
    /// </summary>
    internal static class CoreTools
    {
        public static readonly IToolGroup Group = new ToolGroup(
            "core",
            new ToolEntry(ToolNames.GetModelInfo, "Đọc thông tin mô hình", ReadTools.GetModelInfo),
            new ToolEntry(ToolNames.ListLevels, "Xem danh sách tầng", ReadTools.ListLevels),
            new ToolEntry(ToolNames.ListTypes, "Xem danh sách loại", ReadTools.ListTypes),
            new ToolEntry(ToolNames.GetSelection, "Đọc các phần tử đang chọn", ReadTools.GetSelection),
            new ToolEntry(ToolNames.ListElements, "Liệt kê phần tử", ElementTools.ListElements),
            new ToolEntry(ToolNames.CreateLevel, "Tạo tầng", DrawTools.CreateLevel),
            new ToolEntry(ToolNames.CreateGrids, "Vẽ lưới trục", DrawTools.CreateGrids),
            new ToolEntry(ToolNames.CreateWalls, "Vẽ tường", DrawTools.CreateWalls),
            new ToolEntry(ToolNames.CreateFloor, "Vẽ sàn", DrawTools.CreateFloor),
            new ToolEntry(ToolNames.PlaceColumns, "Đặt cột", PlaceTools.PlaceColumns),
            new ToolEntry(ToolNames.PlaceDoorWindow, "Đặt cửa", PlaceTools.PlaceDoorWindow),
            new ToolEntry(ToolNames.PlaceFamilyInstance, "Đặt family", PlaceTools.PlaceFamilyInstance),
            new ToolEntry(ToolNames.SetParameter, "Sửa thông số", EditTools.SetParameter),
            new ToolEntry(ToolNames.MoveElements, "Dời phần tử", ElementTools.MoveElements),
            new ToolEntry(ToolNames.CopyElements, "Sao chép phần tử", ElementTools.CopyElements),
            new ToolEntry(ToolNames.DeleteElements, "Xoá phần tử", EditTools.DeleteElements));
    }
}
