using System;
using System.Collections.Generic;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Loại bước của <c>run_steps</c>: quyết định cách cổng an toàn xét bước đó.</summary>
    internal enum StepKind
    {
        /// <summary>
        /// Chỉ TẠO phần tử mới (tường, sàn, cửa, loại…). Chạy thử một lần (hoàn tác) để đếm phần tử thật; phần tạo mới của mọi bước loại này
        /// gộp thành MỘT kế hoạch khách duyệt một lần. Kết quả bước dùng được cho các bước sau (<c>$tên.ids[n]</c>).
        /// </summary>
        Create,

        /// <summary>
        /// Sửa phần tử đã có, không tạo phần tử mới (đổi thông số, dời, xoay, đổi loại). Đi qua cổng an toàn như lệnh gọi riêng (quá ngưỡng thì
        /// hỏi, cộng dồn trong lượt); không chạy ở lượt chạy thử. Làm ra phần tử mới thì cả nhóm bị huỷ.
        /// </summary>
        Edit,

        /// <summary>Xoá phần tử (chỉ <c>delete_elements</c>): luôn hỏi khách như khi gọi riêng, không chạy ở lượt chạy thử.</summary>
        Delete,
    }

    /// <summary>Luật của một lệnh khi nằm trong <c>run_steps</c>.</summary>
    internal sealed class StepRule
    {
        public StepRule(StepKind kind, string? planLabel)
        {
            Kind = kind;
            PlanLabel = planLabel;
        }

        public StepKind Kind { get; }

        /// <summary>Tên loại phần tử hiện ở thẻ kế hoạch ("tường", "sàn"…); chỉ bước tạo mới có.</summary>
        public string? PlanLabel { get; }
    }

    /// <summary>
    /// Danh sách lệnh được phép làm một bước của <c>run_steps</c>, do MÃ quy định (Claude không thêm được). Lệnh nào không có ở đây
    /// (lệnh đọc, xuất file, view / sheet / bảng thống kê, ảnh, nạp family, lật đối xứng có thể sao chép, và chính <c>run_steps</c>: không
    /// lồng) thì không làm bước được. Mọi bước vẫn đi qua <see cref="ToolContext.Write{T}"/> và cổng an toàn: xoá chỉ qua
    /// <c>delete_elements</c>.
    /// </summary>
    internal static class RunStepsCatalog
    {
        private static readonly IReadOnlyDictionary<string, StepRule> Rules = new Dictionary<string, StepRule>(StringComparer.Ordinal)
        {
            [ToolNames.CreateLevel] = new StepRule(StepKind.Create, "tầng"),
            [ToolNames.CreateGrids] = new StepRule(StepKind.Create, "trục"),
            [ToolNames.CreateWalls] = new StepRule(StepKind.Create, "tường"),
            [ToolNames.CreateFloor] = new StepRule(StepKind.Create, "sàn"),
            [ToolNames.PlaceColumns] = new StepRule(StepKind.Create, "cột"),
            [ToolNames.PlaceDoorWindow] = new StepRule(StepKind.Create, "cửa"),
            [ToolNames.PlaceFamilyInstance] = new StepRule(StepKind.Create, "family"),
            [ToolNames.CopyElements] = new StepRule(StepKind.Create, "bản sao"),
            ["create_curtain_walls"] = new StepRule(StepKind.Create, "tường kính"),
            ["create_extrusion_roof"] = new StepRule(StepKind.Create, "mái"),
            ["place_hosted_families"] = new StepRule(StepKind.Create, "family gắn chủ"),
            ["create_openings"] = new StepRule(StepKind.Create, "lỗ mở"),
            ["create_roof"] = new StepRule(StepKind.Create, "mái"),
            ["create_room_separation_lines"] = new StepRule(StepKind.Create, "đường phân phòng"),
            ["create_rooms"] = new StepRule(StepKind.Create, "phòng"),
            ["create_sketched_stairs"] = new StepRule(StepKind.Create, "cầu thang"),
            ["create_spiral_stairs"] = new StepRule(StepKind.Create, "cầu thang"),
            ["create_stairs"] = new StepRule(StepKind.Create, "cầu thang"),
            ["create_beams"] = new StepRule(StepKind.Create, "dầm"),
            ["create_material"] = new StepRule(StepKind.Create, "vật liệu"),
            ["create_type"] = new StepRule(StepKind.Create, "loại"),
            ["create_room_layout"] = new StepRule(StepKind.Create, "tường, sàn, phòng"),
            ["place_openings_by_room"] = new StepRule(StepKind.Create, "cửa"),
            ["create_ceiling"] = new StepRule(StepKind.Create, "trần"),
            [ToolNames.SetParameter] = new StepRule(StepKind.Edit, null),
            [ToolNames.MoveElements] = new StepRule(StepKind.Edit, null),
            ["rotate_elements"] = new StepRule(StepKind.Edit, null),
            ["set_parameters_by_filter"] = new StepRule(StepKind.Edit, null),
            ["change_types"] = new StepRule(StepKind.Edit, null),
            [ToolNames.DeleteElements] = new StepRule(StepKind.Delete, null),
        };

        /// <summary>Tên các lệnh được phép, theo thứ tự (hiện trong schema của <c>run_steps</c>).</summary>
        public static IReadOnlyList<string> AllowedTools { get; } = Rules.Keys.ToList();

        public static bool TryGet(string tool, out StepRule rule)
        {
            if (tool != null && Rules.TryGetValue(tool, out StepRule? found))
            {
                rule = found;
                return true;
            }

            rule = null!;
            return false;
        }

        internal static IReadOnlyDictionary<string, StepRule> AllRules => Rules;

        /// <summary>Nhãn dùng khi quá <see cref="SafetyLimits.MaxPlanItems"/> loại khác nhau trong một kế hoạch.</summary>
        public const string OtherLabel = "phần tử khác";
    }
}
