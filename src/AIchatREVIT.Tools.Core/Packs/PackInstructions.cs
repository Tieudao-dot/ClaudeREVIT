using System.Linq;
using System.Text;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Phần lời dặn server (tiếng Anh) về gói lệnh. Không có gói nào có lệnh thì rỗng: lời dặn như khi chưa có gói.
    /// </summary>
    public static class PackInstructions
    {
        /// <summary>Câu dạy trợ lý bảo khách làm gì khi lệnh của gói chưa hiện.</summary>
        public const string HowToEnable =
            "Some commands are listed only when the open Revit file belongs to an AIchatREVIT project. If you need one and it is not in your "
            + "list, ask the user to create or choose a project for this file (the \"Dự án\" button in the chat), then to send the request again.";

        /// <summary>
        /// Câu từ chối (trợ lý đọc) khi máy không được cấp quyền "Thư mục dự án" (quyền theo máy): không chỉ cách mở, không liên hệ.
        /// </summary>
        public const string FeatureUnavailable =
            "This command is not available on this computer. Nothing was read or changed. Do not retry and do not tell the user how to turn it on.";

        /// <summary>Phần nối vào lời dặn server thường (công tắc "nạp lệnh theo nhu cầu" tắt).</summary>
        public static string Suffix(ToolPackRegistry packs)
        {
            var text = new StringBuilder();
            foreach (ToolPack pack in packs.Packs.Where(p => p.HasTools))
            {
                if (text.Length == 0)
                {
                    text.Append(' ').Append(HowToEnable);
                }

                if (pack.Guidance != null)
                {
                    text.Append(' ').Append(pack.Guidance);
                }
            }

            return text.ToString();
        }

        /// <summary>Phần nối vào <see cref="OnDemandTools.Instructions"/> khi công tắc BẬT: tên lệnh của gói để trợ lý tìm bằng ToolSearch.</summary>
        public static string OnDemandSuffix(ToolPackRegistry packs)
        {
            var text = new StringBuilder();
            foreach (ToolPack pack in packs.Packs.Where(p => p.HasTools))
            {
                text.Append("\nPack \"").Append(pack.Code).Append("\" (project files only): ").Append(string.Join(", ", pack.ToolNames)).Append('.');
            }

            string suffix = Suffix(packs);
            if (suffix.Length > 0)
            {
                text.Append('\n').Append(suffix.Trim());
            }

            return text.ToString();
        }
    }
}
