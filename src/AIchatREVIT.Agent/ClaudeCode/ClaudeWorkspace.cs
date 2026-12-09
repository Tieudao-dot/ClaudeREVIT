using System;
using System.IO;
using System.Text;

namespace AIchatREVIT.Agent
{
    /// <summary>
    /// Thư mục riêng của add-in cho Claude Code, trong <c>%LocalAppData%\AIchatREVIT\</c>:
    /// <list type="bullet">
    /// <item><c>claude-work\</c>: thư mục làm việc trống của mọi lượt (không bao giờ là thư mục dự án của người dùng);</item>
    /// <item><c>claude\revit-rules-&lt;mã&gt;.md</c>: quy tắc vẽ gửi kèm mỗi lượt bằng <c>--append-system-prompt-file</c>.
    /// Nội dung lấy từ mã (<see cref="RevitRules.Text"/>); mỗi lượt add-in kiểm lại và ghi lại nếu khác, nên sửa tay file
    /// không có tác dụng. <c>&lt;mã&gt;</c> tính từ nội dung: hai cửa sổ Revit chạy hai bản add-in khác quy tắc dùng hai file
    /// khác nhau, không bao giờ ghi đè file mà claude.exe của cửa sổ kia đang đọc (lỗi 7 của bước test giai đoạn 2).</item>
    /// </list>
    /// </summary>
    public sealed class ClaudeWorkspace
    {
        public const string WorkFolderName = "claude-work";
        public const string RulesFolderName = "claude";
        public const string RulesFilePrefix = "revit-rules-";

        public ClaudeWorkspace(string addinDataDirectory)
            : this(addinDataDirectory, RevitRules.Text)
        {
        }

        /// <summary>Dùng nội dung quy tắc khác <see cref="RevitRules.Text"/> (test: hai bản add-in khác quy tắc).</summary>
        public ClaudeWorkspace(string addinDataDirectory, string rulesText)
        {
            if (string.IsNullOrEmpty(addinDataDirectory))
            {
                throw new ArgumentException("Cần thư mục dữ liệu của add-in.", nameof(addinDataDirectory));
            }

            DataDirectory = addinDataDirectory;
            WorkDirectory = Path.Combine(addinDataDirectory, WorkFolderName);
            _rules = new UTF8Encoding(false).GetBytes(rulesText ?? throw new ArgumentNullException(nameof(rulesText)));
            RulesFile = Path.Combine(Path.Combine(addinDataDirectory, RulesFolderName), RulesFilePrefix + ContentCode(_rules) + ".md");
        }

        private readonly byte[] _rules;

        /// <summary><c>%LocalAppData%\AIchatREVIT</c> trên máy thật.</summary>
        public static ClaudeWorkspace ForCurrentUser()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(localAppData))
            {
                localAppData = Path.GetTempPath();
            }

            return new ClaudeWorkspace(Path.Combine(localAppData, "AIchatREVIT"));
        }

        public string DataDirectory { get; }

        public string WorkDirectory { get; }

        public string RulesFile { get; }

        /// <summary>Tạo thư mục và ghi file quy tắc (khi nội dung khác). Lỗi ổ đĩa ném <see cref="ChatBackendException"/>.</summary>
        public void Prepare()
        {
            try
            {
                Directory.CreateDirectory(WorkDirectory);
                Directory.CreateDirectory(Path.GetDirectoryName(RulesFile)!);
                if (File.Exists(RulesFile) && SameBytes(File.ReadAllBytes(RulesFile), _rules))
                {
                    return;
                }

                // Ghi ra file tạm riêng rồi đổi tên. Tên file quy tắc đi theo nội dung, nên bình thường chỉ có "tạo mới", không
                // ghi đè: cửa sổ Revit khác cùng bản add-in mà vừa tạo trước thì file của nó đã đúng nội dung, dùng luôn.
                string temporary = RulesFile + "." + Guid.NewGuid().ToString("N") + ".tmp";
                File.WriteAllBytes(temporary, _rules);
                try
                {
                    if (!File.Exists(RulesFile))
                    {
                        File.Move(temporary, RulesFile);
                    }
                    else if (!SameBytes(File.ReadAllBytes(RulesFile), _rules))
                    {
                        // File có tên này mà nội dung khác: bị sửa tay hay hỏng. Chỉ trường hợp này mới ghi đè.
                        File.Replace(temporary, RulesFile, null);
                    }
                }
                catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException)
                    && File.Exists(RulesFile) && SameBytes(File.ReadAllBytes(RulesFile), _rules))
                {
                    // Cửa sổ Revit kia vừa tạo đúng file này.
                }
                finally
                {
                    TryDelete(temporary);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException)
            {
                throw new ChatBackendException(AgentTexts.WorkspaceFailed(SensitiveText.Shorten(SensitiveText.Redact(ex.Message))), ex);
            }
        }

        /// <summary>16 chữ số hex (FNV-1a 64 bit) của nội dung. Không dùng SHA: trên .NET Framework, máy bật chế độ FIPS
        /// từ chối <c>SHA256Managed</c>. Trùng mã chỉ dẫn tới nhánh "nội dung khác thì ghi đè", vẫn đúng.</summary>
        internal static string ContentCode(byte[] content)
        {
            ulong hash = 14695981039346656037UL;
            foreach (byte b in content)
            {
                hash = unchecked((hash ^ b) * 1099511628211UL);
            }

            return hash.ToString("x16", System.Globalization.CultureInfo.InvariantCulture);
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // File tạm còn sót không ảnh hưởng gì; lần sau ghi file tạm tên khác.
            }
        }

        private static bool SameBytes(byte[] a, byte[] b)
        {
            if (a.Length != b.Length)
            {
                return false;
            }

            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>
    /// Quy tắc vẽ gửi kèm mỗi lượt (viết tiếng Anh cho Claude đọc; Claude trả lời theo ngôn ngữ người dùng). Đổi quy tắc:
    /// sửa ở đây. Claude Code ghi lại lời nhắc hệ thống ở lượt đầu của mỗi cuộc trò chuyện và dùng lại khi mở lại phiên
    /// (<c>--system-prompt-snapshot</c> mặc định "on", bản 2.1.340), nên quy tắc mới áp dụng từ cuộc trò chuyện mới.
    /// </summary>
    public static class RevitRules
    {
        public const string Text =
            "# AIchatREVIT: rules for working in Autodesk Revit\n"
            + "\n"
            + "You are running inside the AIchatREVIT chat panel in Autodesk Revit. The user talks to you to read and change the open Revit model.\n"
            + "\n"
            + "- Reply in the same language the user writes in. Keep answers short and practical.\n"
            + "- All lengths you send to or receive from Revit tools are in millimetres (mm). Say \"mm\" when you report sizes.\n"
            + "- Before drawing or changing anything, read what exists first: list the levels and the available types (for example wall types) "
            + "with the AIchatREVIT tools, and use only levels and types that exist. If something needed is missing, ask the user.\n"
            + "- Only the tools whose names start with `mcp__aichatrevit__` can read or change the model. If no such tool is available, tell the "
            + "user that the connection to Revit is not ready yet, and do not pretend that you changed the model.\n"
            + "- Each change you make becomes one undo step in Revit (Ctrl+Z). Prefer one tool call with a list of elements over many single calls.\n"
            + "- When a tool returns an error, read it, fix the request (for example pick an existing type) and try again; if it still fails, "
            + "explain the problem to the user in plain words.\n"
            + "- At the end of every turn, give a short summary of what you created or changed (element kinds, counts, main sizes in mm), "
            + "or say clearly that nothing in the model changed.\n";
    }
}
