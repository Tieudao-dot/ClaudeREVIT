namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt LV1, luồng L2 "Thông minh" (11/12/2026): nhóm lệnh <c>lv1-l2-thong-minh</c> gồm <c>create_room_layout</c> (ghi),
    /// <c>place_openings_by_room</c> (ghi), <c>resolve_points</c> (đọc), <c>create_ceiling</c> (ghi). Nâng cấp <c>place_door_window</c>,
    /// <c>list_rooms</c>, <c>create_rooms</c> nằm ở file của ba lệnh đó. Đăng ký ở <see cref="ToolGroups"/> (<c>// lv1-l2:</c>).
    /// </summary>
    internal static class Lv1L2Tools
    {
        public static readonly IToolGroup Group = new ToolGroup(
            "lv1-l2-thong-minh",
            new ToolEntry(RoomLayoutTools.CreateRoomLayout, "Dựng mặt bằng theo phòng", RoomLayoutTools.Create),
            new ToolEntry(OpeningsByRoomTools.PlaceOpeningsByRoom, "Đặt cửa theo phòng", OpeningsByRoomTools.Create),
            new ToolEntry(ResolvePointsTools.ResolvePoints, "Đổi tham chiếu thành toạ độ", ResolvePointsTools.Create),
            new ToolEntry(CeilingTools.CreateCeiling, "Tạo trần", CeilingTools.Create));
    }
}
