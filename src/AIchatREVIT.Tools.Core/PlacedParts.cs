namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Lỗi dùng thử S7: phần tử chỉ là BỘ PHẬN của phần tử khác thì không so trùng trong <c>check_model</c> (vị trí của nó do phần tử
    /// chủ quyết, và nhiều cái trùng toạ độ là bình thường).
    /// </summary>
    public static class PlacedParts
    {
        /// <param name="ostCategory">Tên <c>BuiltInCategory</c> (không phụ thuộc ngôn ngữ Revit), hoặc null.</param>
        /// <param name="nested">Thành phần lồng trong family khác (<c>FamilyInstance.SuperComponent</c> khác null).</param>
        public static bool IsPartOfAnother(string? ostCategory, bool nested) =>
            nested || ostCategory == "OST_CurtainWallPanels" || ostCategory == "OST_CurtainWallMullions" || ostCategory == "OST_StairsRailingBaluster";
    }
}
