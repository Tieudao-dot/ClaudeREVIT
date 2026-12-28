using System;
using System.Collections.Generic;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Điều add-in biết về file Revit đang mở, để một gói quyết định có đưa lệnh cho trợ lý hay không.</summary>
    public sealed class PackContext
    {
        public static readonly PackContext None = new PackContext(false);

        public PackContext(bool fileBelongsToProject)
        {
            FileBelongsToProject = fileBelongsToProject;
        }

        /// <summary>File đang mở đã gắn vào một dự án của AIchatREVIT (bảng "Dự án").</summary>
        public bool FileBelongsToProject { get; }
    }

    /// <summary>
    /// Một lệnh của gói được làm bước trong <c>run_steps</c>. Gói chỉ khai được hai loại: tạo mới (khách duyệt chung một kế hoạch) và sửa (đi qua
    /// cổng an toàn như gọi riêng). Không khai được lệnh xoá: xoá chỉ qua <c>delete_elements</c>.
    /// </summary>
    public sealed class PackStep
    {
        private PackStep(string tool, string? planLabel)
        {
            Tool = tool;
            PlanLabel = planLabel;
        }

        public string Tool { get; }

        /// <summary>Tên loại phần tử ở thẻ kế hoạch; null = bước sửa phần tử có sẵn.</summary>
        public string? PlanLabel { get; }

        public static PackStep Create(string tool, string planLabel) => new PackStep(tool, string.IsNullOrWhiteSpace(planLabel)
            ? throw new ArgumentException("Bước tạo mới " + tool + " thiếu tên loại phần tử.", nameof(planLabel))
            : planLabel);

        public static PackStep Edit(string tool) => new PackStep(tool, null);
    }

    /// <summary>
    /// GÓI LỆNH (việc B2 của "vẽ shop"): một nhóm lệnh kèm điều kiện bật. Lệnh của gói vẫn là lệnh bình thường (nằm trong danh mục, đi qua
    /// <see cref="ToolContext.Write{T}"/>, cổng an toàn, nhật ký, xem trước), chỉ khác: trợ lý chỉ thấy chúng khi <see cref="IsActive"/> đúng.
    /// Đăng ký ở <see cref="ToolPacks"/>. Hướng dẫn viết gói: <c>docs/ve-shop/goi-lenh.md</c>.
    /// </summary>
    public sealed class ToolPack
    {
        public ToolPack(string code, string name, IReadOnlyList<IToolGroup> groups, Func<PackContext, bool> condition,
            string? guidance = null, IReadOnlyList<PackStep>? steps = null, IReadOnlyList<ElementCategoryDef>? elementKinds = null,
            IReadOnlyList<string>? skills = null)
        {
            if (string.IsNullOrWhiteSpace(code) || code.Any(c => !(c >= 'a' && c <= 'z') && !(c >= '0' && c <= '9')))
            {
                throw new ArgumentException("Mã gói chỉ gồm chữ thường không dấu và số.", nameof(code));
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Gói " + code + " thiếu tên.", nameof(name));
            }

            Code = code;
            Name = name;
            Groups = (groups ?? throw new ArgumentNullException(nameof(groups))).ToList();
            Condition = condition ?? throw new ArgumentNullException(nameof(condition));
            Guidance = string.IsNullOrWhiteSpace(guidance) ? null : guidance;
            Steps = (steps ?? new PackStep[0]).ToList();
            ElementKinds = (elementKinds ?? new ElementCategoryDef[0]).ToList();
            Skills = (skills ?? new string[0]).ToList();

            ToolNames = Groups.SelectMany(g => g.Tools).Select(t => t.Name).ToList();
            foreach (IToolGroup group in Groups)
            {
                if (!group.Name.StartsWith(code + "-", StringComparison.Ordinal))
                {
                    throw new ArgumentException("Nhóm " + group.Name + " của gói " + code + " phải đặt tên bắt đầu bằng \"" + code + "-\".", nameof(groups));
                }
            }

            foreach (PackStep step in Steps)
            {
                if (!ToolNames.Contains(step.Tool, StringComparer.Ordinal))
                {
                    throw new ArgumentException("Gói " + code + ": run_steps chỉ khai được lệnh của chính gói, không có " + step.Tool + ".", nameof(steps));
                }
            }
        }

        /// <summary>Mã gói, vd <c>shop</c>.</summary>
        public string Code { get; }

        /// <summary>Tên tiếng Việt của gói.</summary>
        public string Name { get; }

        public IReadOnlyList<IToolGroup> Groups { get; }

        /// <summary>Tên mọi lệnh của gói, theo thứ tự.</summary>
        public IReadOnlyList<string> ToolNames { get; }

        /// <summary>Gói chưa có lệnh thì không làm gì cả (không đổi danh sách lệnh, không thêm lời dặn).</summary>
        public bool HasTools => ToolNames.Count > 0;

        /// <summary>Lời dặn ngắn (tiếng Anh) kèm theo lời dặn server.</summary>
        public string? Guidance { get; }

        public IReadOnlyList<PackStep> Steps { get; }

        /// <summary>Loại phần tử thêm cho tìm, thống kê, tag, đánh số khi gói bật.</summary>
        public IReadOnlyList<ElementCategoryDef> ElementKinds { get; }

        /// <summary>Tên skill đi cùng gói (chỉ để ghi nhận; skill nằm ở mục Skill vẽ).</summary>
        public IReadOnlyList<string> Skills { get; }

        private Func<PackContext, bool> Condition { get; }

        public bool IsActive(PackContext context) => HasTools && Condition(context ?? PackContext.None);
    }

    /// <summary>Danh sách gói đã đăng ký, kiểm trùng một lần lúc dựng.</summary>
    public sealed class ToolPackRegistry
    {
        public static readonly ToolPackRegistry Empty = new ToolPackRegistry();

        private readonly Dictionary<string, ToolPack> _owner = new Dictionary<string, ToolPack>(StringComparer.Ordinal);

        public ToolPackRegistry(params ToolPack[] packs)
        {
            Packs = (packs ?? throw new ArgumentNullException(nameof(packs))).ToList();
            var codes = new HashSet<string>(StringComparer.Ordinal);
            foreach (ToolPack pack in Packs)
            {
                if (!codes.Add(pack.Code))
                {
                    throw new ArgumentException("Hai gói cùng mã " + pack.Code + ".", nameof(packs));
                }

                foreach (string tool in pack.ToolNames)
                {
                    if (_owner.ContainsKey(tool))
                    {
                        throw new ArgumentException("Hai gói cùng có lệnh " + tool + ".", nameof(packs));
                    }

                    _owner[tool] = pack;
                }
            }
        }

        public IReadOnlyList<ToolPack> Packs { get; }

        public IEnumerable<IToolGroup> Groups => Packs.SelectMany(p => p.Groups);

        public bool HasTools => _owner.Count > 0;

        public bool IsPackTool(string? name) => name != null && _owner.ContainsKey(name);

        public ToolPack? PackOf(string? name) => name != null && _owner.TryGetValue(name, out ToolPack? pack) ? pack : null;

        /// <summary>Tên tiếng Việt cho dòng trạng thái khung chat: <paramref name="core"/> cộng lệnh của mọi gói.</summary>
        public IReadOnlyDictionary<string, string> WithDisplayNames(IReadOnlyDictionary<string, string> core)
        {
            var all = core.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
            foreach (ToolEntry entry in Groups.SelectMany(g => g.Tools))
            {
                all[entry.Name] = entry.DisplayName;
            }

            return all;
        }

        /// <summary>Gói đang bật với ngữ cảnh này (gói chưa có lệnh không bao giờ bật).</summary>
        public IReadOnlyList<ToolPack> Active(PackContext context) => Packs.Where(p => p.IsActive(context)).ToList();
    }
}
