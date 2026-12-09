using System;
using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Tên 16 lệnh (Claude thấy dạng <c>mcp__aichatrevit__&lt;tên&gt;</c>), tên Transaction (một bước Ctrl+Z) và tên tiếng
    /// Việt hiện ở dòng trạng thái khung chat. Mọi Transaction của add-in lấy tên từ <see cref="TransactionName"/>.
    /// </summary>
    public static class ToolNames
    {
        public const string GetModelInfo = "get_model_info";
        public const string ListLevels = "list_levels";
        public const string ListTypes = "list_types";
        public const string GetSelection = "get_selection";
        public const string ListElements = "list_elements";
        public const string CreateLevel = "create_level";
        public const string CreateGrids = "create_grids";
        public const string CreateWalls = "create_walls";
        public const string CreateFloor = "create_floor";
        public const string PlaceColumns = "place_columns";
        public const string PlaceDoorWindow = "place_door_window";
        public const string PlaceFamilyInstance = "place_family_instance";
        public const string SetParameter = "set_parameter";
        public const string MoveElements = "move_elements";
        public const string CopyElements = "copy_elements";
        public const string DeleteElements = "delete_elements";

        /// <summary>Tiền tố tên Transaction, theo quy tắc "AIchatREVIT: &lt;tên lệnh&gt;".</summary>
        public const string TransactionPrefix = "AIchatREVIT: ";

        /// <summary>
        /// Thứ tự lệnh: 13 lệnh của kế hoạch (4 lệnh đọc rồi 9 lệnh ghi), thêm ở bước test tổng thể (chủ dự án dặn 09/12/2026)
        /// lệnh đọc <see cref="ListElements"/> và hai lệnh ghi <see cref="MoveElements"/>, <see cref="CopyElements"/>: 5 lệnh đọc,
        /// 11 lệnh ghi.
        /// </summary>
        public static readonly IReadOnlyList<string> All = new[]
        {
            GetModelInfo, ListLevels, ListTypes, GetSelection, ListElements,
            CreateLevel, CreateGrids, CreateWalls, CreateFloor, PlaceColumns, PlaceDoorWindow, PlaceFamilyInstance, SetParameter,
            MoveElements, CopyElements, DeleteElements,
        };

        /// <summary>Tên tiếng Việt hiện cho khách ở dòng trạng thái ("Claude đang dùng lệnh …").</summary>
        public static readonly IReadOnlyDictionary<string, string> DisplayNames = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [GetModelInfo] = "Đọc thông tin mô hình",
            [ListLevels] = "Xem danh sách tầng",
            [ListTypes] = "Xem danh sách loại",
            [GetSelection] = "Đọc các phần tử đang chọn",
            [ListElements] = "Liệt kê phần tử",
            [CreateLevel] = "Tạo tầng",
            [CreateGrids] = "Vẽ lưới trục",
            [CreateWalls] = "Vẽ tường",
            [CreateFloor] = "Vẽ sàn",
            [PlaceColumns] = "Đặt cột",
            [PlaceDoorWindow] = "Đặt cửa",
            [PlaceFamilyInstance] = "Đặt family",
            [SetParameter] = "Sửa thông số",
            [MoveElements] = "Dời phần tử",
            [CopyElements] = "Sao chép phần tử",
            [DeleteElements] = "Xoá phần tử",

            // Lệnh đọc Skill vẽ (giai đoạn 5, AIchatREVIT.Skills/SkillToolProvider.cs): không phải lệnh Revit, chỉ trả chữ.
            ["list_skills"] = "Xem danh sách skill vẽ",
            ["read_skill"] = "Đọc skill vẽ",
        };

        public static string TransactionName(string toolName)
        {
            if (string.IsNullOrEmpty(toolName))
            {
                throw new ArgumentException("Thiếu tên lệnh.", nameof(toolName));
            }

            return TransactionPrefix + toolName;
        }
    }
}
