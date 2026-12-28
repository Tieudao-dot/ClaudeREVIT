using System;
using System.Collections.Generic;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Tên 16 lệnh có từ trước đợt nâng cấp (Claude thấy dạng <c>mcp__aichatrevit__&lt;tên&gt;</c>), danh sách tên và tên tiếng
    /// Việt của mọi lệnh (tính từ <see cref="ToolGroups"/>), tên Transaction (một bước Ctrl+Z). Mọi Transaction của add-in lấy
    /// tên từ <see cref="TransactionName"/>. Đợt nâng cấp không sửa file này: tên lệnh mới khai trong file nhóm của đợt.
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
        /// Tên mọi lệnh Revit theo thứ tự trong <c>tools/list</c>, tính từ các nhóm đã đăng ký ở <see cref="ToolGroups"/> (đợt nâng
        /// cấp N0). Nhóm có từ trước (<c>Groups/CoreTools.cs</c>) giữ đúng thứ tự cũ: 13 lệnh của kế hoạch (4 lệnh đọc rồi 9 lệnh
        /// ghi), thêm ở bước test tổng thể lệnh đọc <see cref="ListElements"/> và hai lệnh ghi <see cref="MoveElements"/>,
        /// <see cref="CopyElements"/>.
        /// </summary>
        public static readonly IReadOnlyList<string> All = ToolGroups.All.SelectMany(g => g.Tools).Select(t => t.Name).ToList();

        /// <summary>
        /// Tên tiếng Việt hiện cho khách ở dòng trạng thái ("Claude đang dùng lệnh …"): lấy từ các nhóm lệnh (mỗi lệnh khai
        /// tên tiếng Việt cạnh tên lệnh trong file nhóm), thêm hai lệnh đọc Skill vẽ.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, string> DisplayNames = BuildDisplayNames();

        private static IReadOnlyDictionary<string, string> BuildDisplayNames()
        {
            var names = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (ToolEntry entry in ToolGroups.All.SelectMany(g => g.Tools))
            {
                // Tên trùng (lỗi đăng ký) không làm hỏng việc nạp lớp: ToolCatalog báo lỗi rõ khi dựng danh mục.
                names[entry.Name] = entry.DisplayName;
            }

            // Lệnh đọc Skill vẽ (giai đoạn 5, AIchatREVIT.Skills/SkillToolProvider.cs): không phải lệnh Revit, chỉ trả chữ.
            names["list_skills"] = "Xem danh sách skill vẽ";
            names["read_skill"] = "Đọc skill vẽ";

            // Lệnh nói chuyện với khách (UserDialogTools): cũng không phải lệnh Revit. Lời mới, chờ duyệt.
            names[UserDialogTools.AskUserName] = "Hỏi bạn";
            names[UserDialogTools.RecordChoiceName] = "Ghi điều đã tự chọn";
            return names;
        }

        public static string TransactionName(string toolName)
        {
            if (string.IsNullOrEmpty(toolName))
            {
                throw new ArgumentException("Thiếu tên lệnh.", nameof(toolName));
            }

            return TransactionPrefix + toolName;
        }

        /// <summary>Tiền tố tên Transaction mở BÊN TRONG một chế độ sửa (cầu thang, N2). Không bắt đầu bằng <see cref="TransactionPrefix"/>.</summary>
        public const string InnerTransactionPrefix = "AIchatREVIT (bên trong) ";

        /// <summary>
        /// Bước gộp N10: tên Transaction bên trong <c>StairsEditScope</c>. Revit gộp nó vào bước hoàn tác của scope (tên
        /// <see cref="TransactionName"/>), nên khách không thấy tên này; nó không mang <see cref="TransactionPrefix"/> để phần đếm
        /// bước Ctrl+Z của khung chat (<c>PromptModelTracker</c>, chỉ đếm tên có tiền tố đó) tính MỘT bước cho một lệnh cầu thang,
        /// dù Revit báo cả tên của Transaction bên trong (cùng sự kiện hay sự kiện riêng).
        /// </summary>
        public static string InnerTransactionName(string toolName)
        {
            if (string.IsNullOrEmpty(toolName))
            {
                throw new ArgumentException("Thiếu tên lệnh.", nameof(toolName));
            }

            return InnerTransactionPrefix + toolName;
        }
    }
}
