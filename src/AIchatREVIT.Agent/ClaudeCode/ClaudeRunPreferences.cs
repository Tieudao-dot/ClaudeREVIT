using System;

namespace AIchatREVIT.Agent
{
    /// <summary>Mức suy nghĩ khách chọn trong Cài đặt. <see cref="Default"/> là "Theo Claude Code": không thêm cờ nào.</summary>
    public enum ClaudeEffort
    {
        Default = 0,
        Low,
        Medium,
        High,
    }

    /// <summary>
    /// Lựa chọn model và mức suy nghĩ của khách cho các lượt chat (đợt UX, nhóm A). Bất biến và đã kiểm: tên model lạ không
    /// vào được đây, nên không lọt tham số lạ vào dòng lệnh <c>claude</c>. Giá trị mặc định (model null, mức
    /// <see cref="ClaudeEffort.Default"/>) nghĩa là "Theo Claude Code": add-in không thêm <c>--model</c> hay <c>--effort</c>.
    /// </summary>
    public sealed class ClaudeRunPreferences
    {
        /// <summary>"Theo Claude Code".</summary>
        public static readonly ClaudeRunPreferences Default = new ClaudeRunPreferences(null, ClaudeEffort.Default);

        /// <param name="onDemandTools">
        /// Thử nghiệm (bước 0 của đợt nâng cấp lệnh vẽ): nạp lệnh theo nhu cầu (<c>--tools "ToolSearch"</c>, lệnh lõi tự đánh dấu nạp
        /// sẵn). Mặc định tắt: giữ cách nạp hết như từ trước.
        /// </param>
        /// <param name="model">Tên model (vd <c>sonnet</c>, <c>claude-sonnet-5-5</c>, <c>opus[1m]</c>); null hoặc rỗng: theo Claude Code.</param>
        /// <exception cref="ArgumentException">Tên model có ký tự lạ hoặc quá dài (<see cref="IsValidModelName"/>).</exception>
        public ClaudeRunPreferences(string? model, ClaudeEffort effort, bool onDemandTools = false)
        {
            OnDemandTools = onDemandTools;
            string? trimmed = string.IsNullOrWhiteSpace(model) ? null : model!.Trim();
            if (trimmed != null && !IsValidModelName(trimmed))
            {
                throw new ArgumentException("Tên model không hợp lệ.", nameof(model));
            }

            if (!Enum.IsDefined(typeof(ClaudeEffort), effort))
            {
                effort = ClaudeEffort.Default;
            }

            Model = trimmed;
            Effort = effort;
        }

        /// <summary>Tên model đã kiểm, hoặc null (theo Claude Code).</summary>
        public string? Model { get; }

        public ClaudeEffort Effort { get; }

        /// <summary>Công tắc thử nghiệm "nạp lệnh theo nhu cầu" (mặc định tắt).</summary>
        public bool OnDemandTools { get; }

        public bool IsDefault => Model == null && Effort == ClaudeEffort.Default && !OnDemandTools;

        /// <summary>Như hàm dựng nhưng không ném lỗi: tên model lạ (vd file cài đặt bị sửa tay) thì bỏ phần model, giữ mức suy nghĩ.</summary>
        public static ClaudeRunPreferences FromSaved(string? model, ClaudeEffort effort, bool onDemandTools = false)
        {
            return IsValidModelName(model) ? new ClaudeRunPreferences(model, effort, onDemandTools) : new ClaudeRunPreferences(null, effort, onDemandTools);
        }

        /// <summary>
        /// Chỉ chữ cái, chữ số, <c>-</c>, <c>.</c>, <c>_</c>, <c>[</c>, <c>]</c>; bắt đầu bằng chữ cái hoặc chữ số (không thể thành
        /// một cờ dòng lệnh); dài tối đa <see cref="ClaudeCodeLimits.MaxModelNameLength"/>. Chỉ chữ cái ASCII.
        /// </summary>
        public static bool IsValidModelName(string? name)
        {
            if (string.IsNullOrEmpty(name) || name!.Length > ClaudeCodeLimits.MaxModelNameLength)
            {
                return false;
            }

            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                bool letterOrDigit = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9');
                if (i == 0 ? !letterOrDigit : !(letterOrDigit || c == '-' || c == '.' || c == '_' || c == '[' || c == ']'))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Giá trị của <c>--effort</c>; null khi theo Claude Code.</summary>
        public string? EffortFlagValue
        {
            get
            {
                switch (Effort)
                {
                    case ClaudeEffort.Low:
                        return "low";
                    case ClaudeEffort.Medium:
                        return "medium";
                    case ClaudeEffort.High:
                        return "high";
                    default:
                        return null;
                }
            }
        }
    }
}
