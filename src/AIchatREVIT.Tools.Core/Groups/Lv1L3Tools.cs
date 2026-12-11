namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt LV1, luồng L3 "Nhìn 3D" (11/12/2026): nhóm lệnh <c>lv1-l3-nhin-3d</c> gồm <c>set_view_3d</c> (ghi view) và
    /// <c>inspect_element</c> (đọc). Nâng cấp <c>get_view_image</c> (nhiều góc) và <c>create_views</c> (3D đặt sẵn) nằm ở file của
    /// hai lệnh đó. Đăng ký ở <see cref="ToolGroups"/> (<c>// lv1-l3:</c>).
    /// </summary>
    internal static class Lv1L3Tools
    {
        public static readonly IToolGroup Group = new ToolGroup(
            "lv1-l3-nhin-3d",
            new ToolEntry(View3DTools.SetView3D, "Chỉnh view 3D", View3DTools.Create),
            new ToolEntry(InspectTools.InspectElement, "Xem hình học phần tử", InspectTools.Create));
    }
}
