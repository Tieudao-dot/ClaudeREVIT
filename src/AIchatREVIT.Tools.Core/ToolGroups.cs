using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// CHỖ ĐĂNG KÝ DUY NHẤT các nhóm lệnh (đợt nâng cấp N0, 09/12/2026). Thứ tự nhóm ở đây là thứ tự lệnh trong
    /// <c>tools/list</c>: nhóm có từ trước đứng đầu, nhóm của các đợt nối theo.
    /// <para>
    /// Mỗi đợt N1…N10 có sẵn một chỗ giữ (<c>// nc1</c> … <c>// nc10</c>), các chỗ cách nhau một dòng trống và một dòng chú
    /// thích, để các đợt chạy song song mỗi đợt thêm dòng của mình ngay dưới chỗ giữ của mình mà git gộp không chồng. Đợt
    /// chỉ thêm dòng dạng <c>XxxTools.Group,</c>; không xoá, không đổi chỗ dòng chú thích, không sửa dòng của đợt khác.
    /// Cách làm đủ ở <c>docs/nang-cap/cho-cam.md</c>.
    /// </para>
    /// <para>
    /// Đợt nâng cấp 2 (bước M0): năm chỗ giữ <c>// m1</c> … <c>// m5</c> đặt sau <c>// nc10</c>, cùng kiểu. Tên nhóm của đợt M&lt;k&gt;
    /// bắt đầu bằng <c>m&lt;k&gt;-</c>. Phần khác của đợt 2 ở <c>docs/nang-cap-2/cho-cam-m.md</c>.
    /// </para>
    /// </summary>
    public static class ToolGroups
    {
        public static IReadOnlyList<IToolGroup> All { get; } = new IToolGroup[]
        {
            // core: 16 lệnh có từ trước đợt nâng cấp (giai đoạn 3 và bước test tổng thể). Không thêm lệnh mới vào nhóm này.
            CoreTools.Group,

            // nc1: N1 (xoay, mirror, lỗ mở, phòng) thêm dòng đăng ký ngay dưới dòng này.
            TransformTools.Group,
            RoomTools.Group,
            OpeningTools.Group,

            // nc2: N2 (dầm, mái, cầu thang) thêm dòng đăng ký ngay dưới dòng này.
            BeamTools.Group,
            RoofTools.Group,
            StairsTools.Group,

            // nc3: N3 (view, sheet, bảng thống kê) thêm dòng đăng ký ngay dưới dòng này.
            ViewTools.Group,
            SheetTools.Group,
            ScheduleTools.Group,

            // nc4: N4 (kích thước, tag) thêm dòng đăng ký ngay dưới dòng này.
            AnnotationTools.Group,

            // nc5: N5 (kiểm lỗi mô hình) thêm dòng đăng ký ngay dưới dòng này.
            CheckTools.Group,

            // nc6: N6 (ảnh view, đường nét CAD) thêm dòng đăng ký ngay dưới dòng này.
            ViewImageTools.Group,
            CadTools.Group,

            // nc7: N7 (lịch sử trò chuyện; dự kiến không có lệnh) thêm dòng đăng ký ngay dưới dòng này nếu có.

            // nc8: N8 (gợi ý, làm lại, bảng; dự kiến không có lệnh) thêm dòng đăng ký ngay dưới dòng này nếu có.

            // nc9: N9 (ký số, ghi chú MCP Autodesk; dự kiến không có lệnh) thêm dòng đăng ký ngay dưới dòng này nếu có.

            // nc10: N10 (gộp hai làn, xem trước; dự kiến không có lệnh) thêm dòng đăng ký ngay dưới dòng này nếu có.

            // m1: M1 của đợt nâng cấp 2 (sửa hàng loạt, tự đánh số) thêm dòng đăng ký ngay dưới dòng này.
            BulkTools.Group,
            NumberingTools.Group,

            // m2: M2 của đợt nâng cấp 2 (xuất PDF, DWG, IFC, Excel) thêm dòng đăng ký ngay dưới dòng này.
            ExportSheetTools.Group,

            // m3: M3 của đợt nâng cấp 2 (cầu thang xoắn, cầu thang theo nét) thêm dòng đăng ký ngay dưới dòng này.
            StairsSketchTools.Group,

            // m4: M4 của đợt nâng cấp 2 (tường kính, mái đùn, đường phân phòng) thêm dòng đăng ký ngay dưới dòng này.
            CurtainWallTools.Group,

            // m5: M5 của đợt nâng cấp 2 (đặt family gắn chủ, thư viện family) thêm dòng đăng ký ngay dưới dòng này.
            HostedFamilyTools.Group,

            // lv1-l1: LV1 luồng L1 (loại, vật liệu) thêm dòng đăng ký ngay dưới dòng này.
            TypeMaterialTools.Group,

            // lv1-l3: luồng L3 "Nhìn 3D" của đợt LV1 (set_view_3d, inspect_element) thêm dòng đăng ký ngay dưới dòng này.
            Lv1L3Tools.Group,

            // lv1-rs: luồng "Gộp bước" của đợt LV1 (run_steps) thêm dòng đăng ký ngay dưới dòng này.
            RunStepsTools.Group,

            // lv1-l2: luồng L2 "Thông minh" của đợt LV1 (create_room_layout, place_openings_by_room, resolve_points, create_ceiling) thêm dòng đăng ký ngay dưới dòng này.
            Lv1L2Tools.Group,
        };
    }
}
