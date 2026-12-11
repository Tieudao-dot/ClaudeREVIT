using System;
using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Chế độ "nạp lệnh theo nhu cầu" (thử nghiệm, bước 0 của đợt nâng cấp lệnh vẽ, mục 4.1 của <c>docs/cai-thien/ke-hoach-lenh-ve.md</c>).
    /// Khi công tắc trong Cài đặt BẬT: Claude Code chỉ nạp sẵn <see cref="CoreToolNames"/> (đánh dấu
    /// <c>_meta["anthropic/alwaysLoad"]</c>), các lệnh còn lại Claude tìm bằng công cụ <c>ToolSearch</c> theo tên hoặc từ khoá, và lời dặn
    /// server (<see cref="Instructions"/>) liệt kê tên mọi lệnh theo nhóm việc để Claude tìm đúng tên. Công tắc TẮT (mặc định):
    /// <c>tools/list</c> và lời dặn như từ trước đến nay.
    /// </summary>
    public static class OnDemandTools
    {
        /// <summary>
        /// Mười lệnh lõi nạp sẵn. <c>run_steps</c> (nhóm "Gộp bước" của đợt 1, luồng LV1-RS) đã có: được đánh dấu nạp sẵn như các lệnh lõi khác.
        /// </summary>
        public static readonly IReadOnlyList<string> CoreToolNames = new[]
        {
            ToolNames.GetModelInfo,
            ToolNames.ListLevels,
            ToolNames.ListTypes,
            ToolNames.ListElements,
            ToolNames.CreateWalls,
            ToolNames.CreateFloor,
            ToolNames.PlaceDoorWindow,
            ToolNames.SetParameter,
            ToolNames.DeleteElements,
            RunStepsTools.RunSteps,
        };

        /// <summary>
        /// Lời dặn server cho chế độ nạp theo nhu cầu (tiếng Anh, dưới 4 096 ký tự, giới hạn của
        /// Claude Code, <c>McpLimits.MaxInstructionsChars</c>). Liệt kê tên lệnh theo nhóm việc; test <c>OnDemandToolsTests</c> báo lỗi nếu có lệnh thiếu trong danh sách hoặc
        /// tên không còn lệnh nào mang. Thêm lệnh mới thì thêm tên vào nhóm hợp ở đây.
        /// </summary>
        public const string Instructions =
            "Tools for the Autodesk Revit model open in AIchatREVIT. All lengths are millimetres; points are [x, y] in mm. Every change is one "
            + "undo step. The tools below load on demand: search for the exact tool name (or a keyword) with ToolSearch before first use. "
            + "Always read before drawing: get_model_info, list_levels, list_types, list_elements.\n"
            + "Read: get_model_info, get_selection, list_levels, list_types, list_elements, find_elements, list_rooms, list_views, "
            + "check_model, get_view_image, read_cad_lines, find_library_families, inspect_element, resolve_points.\n"
            + "Levels and grids: create_level, create_grids.\n"
            + "Types and materials: create_type (wall, floor, roof, ceiling layers), create_material.\n"
            + "Walls, floors, roofs, stairs, openings: create_walls, create_curtain_walls, create_floor, create_roof, create_extrusion_roof, "
            + "create_stairs, create_spiral_stairs, create_sketched_stairs, create_openings.\n"
            + "Structure and families: place_columns, create_beams, place_door_window, place_family_instance, place_hosted_families, "
            + "load_family.\n"
            + "Rooms and layout: create_room_layout (walls, floors, rooms from a room list), place_openings_by_room, create_rooms, create_room_separation_lines, "
            + "create_ceiling.\n"
            + "Several steps in one undo step: run_steps (create_* / place_* / edit / delete commands as steps; rolled back as a whole).\n"
            + "Edit: set_parameter, set_parameters_by_filter, renumber_elements, move_elements, copy_elements, rotate_elements, "
            + "mirror_elements, change_types, delete_elements.\n"
            + "Views and documentation: create_views, set_view_3d, create_sheets, create_schedule, create_dimensions, tag_elements.\n"
            + "Export: export_sheets, export_schedules, export_ifc.\n"
            + "Drawing skills: list_skills, read_skill.";

        /// <summary>Tên lệnh lõi dưới dạng tập để tra nhanh (so khớp đúng chữ).</summary>
        public static IReadOnlyCollection<string> CoreSet { get; } = new HashSet<string>(CoreToolNames, StringComparer.Ordinal);
    }
}
