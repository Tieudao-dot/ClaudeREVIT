using System;
using System.Collections.Generic;

namespace AIchatREVIT.Agent
{
    /// <summary>
    /// Dòng lệnh add-in dùng để chạy Claude Code. Đối chiếu với <c>claude --help</c> của bản 2.1.340 và tài liệu CLI
    /// reference, headless, permissions, env-vars (đọc 09/12/2026). Lý do từng cờ ghi trong docs/ban-giao/gd2.md, mục
    /// "Dòng lệnh add-in chạy". Không bao giờ dùng <c>--bare</c>: cờ đó bỏ đăng nhập bằng gói Claude.
    /// </summary>
    public static class ClaudeCommandLine
    {
        /// <summary>
        /// Giá trị <c>--tools</c> ở chế độ nạp lệnh theo nhu cầu: chỉ công cụ tìm lệnh của Claude Code. Tài liệu MCP của Claude Code
        /// (đọc 11/12/2026): bỏ <c>ToolSearch</c> khỏi <c>--tools</c> thì lệnh MCP nạp hết. CHƯA kiểm với Claude Code thật rằng tên này
        /// hợp lệ trong <c>--tools</c> khi chạy <c>-p</c> cùng <c>dontAsk</c> (cloud cấm chạy <c>claude -p</c>); chủ dự án thử theo
        /// <c>docs/checklist-lv1.md</c>.
        /// </summary>
        public const string OnDemandToolsValue = "ToolSearch";

        /// <summary>
        /// Biến tắt việc Claude Code tự đưa nội dung file / thư mục vào hội thoại khi lời gửi có <c>@đường-dẫn</c> (không qua công cụ
        /// nào nên <c>--tools ""</c> và hook không chặn được). Tài liệu env-vars, common-workflows (đọc 22/12/2026): cần Claude Code
        /// 2.1.299 trở lên, bản cũ hơn bỏ qua biến này.
        /// </summary>
        public const string DisableFileMentionsVariable = "CLAUDE_CODE_DISABLE_FILE_MENTIONS";

        /// <summary>Mẫu cho phép mọi lệnh của MCP server add-in (tài liệu permissions: <c>mcp__&lt;server&gt;__*</c>).</summary>
        public static string AllowedToolsPattern(string mcpServerName) => "mcp__" + mcpServerName + "__*";

        /// <summary>
        /// Tham số cho một lượt chat. Câu hỏi KHÔNG nằm trên dòng lệnh: add-in ghi nó vào stdin (UTF-8) rồi đóng stdin, để
        /// câu có dấu nháy, xuống dòng, tiếng Việt hay rất dài đều qua nguyên vẹn, và không bị các cờ nhận nhiều giá trị
        /// (<c>--tools</c>, <c>--allowedTools</c>, <c>--mcp-config</c>) nuốt mất.
        /// </summary>
        public static IReadOnlyList<string> ForTurn(string rulesFile, string? mcpConfigPath, string mcpServerName, string? resumeSessionId, ClaudeRunPreferences? preferences = null,
            bool onDemandTools = false, bool imageInput = false)
        {
            if (string.IsNullOrEmpty(rulesFile))
            {
                throw new ArgumentException("Cần file quy tắc.", nameof(rulesFile));
            }

            var args = new List<string>
            {
                "-p",
                "--output-format", "stream-json",
                "--verbose",
                "--include-partial-messages",
                "--tools", onDemandTools ? OnDemandToolsValue : string.Empty,
                "--strict-mcp-config",
            };

            if (!string.IsNullOrEmpty(mcpConfigPath))
            {
                args.Add("--mcp-config");
                args.Add(mcpConfigPath!);
            }

            args.Add("--allowedTools");
            args.Add(onDemandTools ? AllowedToolsPattern(mcpServerName) + "," + OnDemandToolsValue : AllowedToolsPattern(mcpServerName));
            args.Add("--permission-mode");
            args.Add("dontAsk");
            args.Add("--settings");
            args.Add(ChatSettings);
            args.Add("--disable-slash-commands");
            args.Add("--append-system-prompt-file");
            args.Add(rulesFile);

            // Feedback F2: chỉ tin có ảnh mới gửi qua stream-json; các cờ khác giữ nguyên.
            if (imageInput)
            {
                args.Add("--input-format");
                args.Add("stream-json");
            }

            // Đợt UX: chỉ thêm khi khách chọn khác "Theo Claude Code". Tên model đã kiểm lúc dựng ClaudeRunPreferences.
            if (preferences?.Model != null)
            {
                args.Add("--model");
                args.Add(preferences.Model);
            }

            if (preferences?.EffortFlagValue != null)
            {
                args.Add("--effort");
                args.Add(preferences.EffortFlagValue);
            }

            // Chỉ mã qua quy tắc chung (ClaudeSessionId); mã lạ thì bỏ, lượt này mở phiên Claude mới (bước khép K3).
            if (ClaudeSessionId.IsValid(resumeSessionId))
            {
                args.Add("--resume");
                args.Add(resumeSessionId!);

                // Feedback F2: lượt có ảnh nối vào một bản chép của phiên. Ảnh bị từ chối thì phiên cũ còn nguyên, lượt sau vẫn chạy.
                if (imageInput)
                {
                    args.Add("--fork-session");
                }
            }

            return args;
        }

        /// <summary>
        /// Cài đặt thêm cho lượt chat, truyền thẳng bằng <c>--settings</c> (tài liệu CLI reference: "Path to a settings JSON
        /// file or an inline JSON string"): tắt hook của người dùng, của dự án và của plugin (<c>disableAllHooks</c>, tài liệu
        /// settings-reference). Không dùng <c>--restricted</c>: cờ đó bỏ qua cả file cài đặt của người dùng, nên cách đăng
        /// nhập cấu hình trong đó (apiKeyHelper, biến <c>env</c> cho Bedrock / Vertex / Foundry, proxy công ty) không còn
        /// tác dụng trong khung chat, trái quy tắc "không hạn chế cách đăng nhập nào" (bước test giai đoạn 2).
        /// </summary>
        public const string SessionSettings = "{\"disableAllHooks\":true}";

        /// <summary>
        /// <c>--settings</c> của lượt chat: <see cref="SessionSettings"/> cộng việc bật tự nén (chủ dự án chốt 23/12/2026: bật cho khung chat
        /// kể cả khi máy khách đã tắt). Chỉ có hiệu lực cho lần chạy đó, không ghi vào file cài đặt nào của khách. Theo tài liệu Claude Code
        /// (đọc 23/12/2026): <c>--settings</c> đè file cài đặt người dùng / dự án và đứng dưới cài đặt do tổ chức quản lý (settings,
        /// "Settings precedence"). <c>autoCompactEnabled</c> một mình chưa đủ, vì <c>DISABLE_AUTO_COMPACT</c> (đặt trong khối <c>env</c> của
        /// file cài đặt) vẫn tắt được (settings-reference, "autoCompactEnabled"); nên đặt hai biến đó thành <c>0</c> trong khối <c>env</c> ở
        /// đây (env-vars: biến bật / tắt, <c>0</c> là tắt; khối <c>env</c> gộp theo từng biến, biến khác của khách giữ nguyên).
        /// Đo với Claude Code 2.1.356 và máy chủ giả (23/12/2026): đè được <c>autoCompactEnabled: false</c> và <c>DISABLE_AUTO_COMPACT</c> của
        /// khách; KHÔNG đè được <c>DISABLE_COMPACT=1</c> đặt trong khối <c>env</c> của khách (vẫn không nén), khác với điều tài liệu gợi ra.
        /// Chỉ được đúng các khoá này (có test).
        /// </summary>
        public const string ChatSettings =
            "{\"disableAllHooks\":true,\"autoCompactEnabled\":true,\"env\":{\"DISABLE_AUTO_COMPACT\":\"0\",\"DISABLE_COMPACT\":\"0\"}}";

        public static IReadOnlyList<string> Version { get; } = new[] { "--version" };

        /// <summary>Trạng thái đăng nhập. Mặc định in JSON (claude auth status --help, bản 2.1.340); không thêm --json để bản cũ vẫn chạy.</summary>
        public static IReadOnlyList<string> AuthStatus { get; } = new[] { "auth", "status" };

        /// <summary>Đăng nhập: lệnh của chính Claude Code, mặc định bằng gói Claude; người dùng tự chọn trong cửa sổ lệnh.</summary>
        public static IReadOnlyList<string> AuthLogin { get; } = new[] { "auth", "login" };

        public static IReadOnlyList<string> AuthLogout { get; } = new[] { "auth", "logout" };

        /// <summary>
        /// Biến môi trường đặt cho mọi lần chạy claude (giá trị null là gỡ biến):
        /// <list type="bullet">
        /// <item><c>CLAUDE_CODE_SIMPLE</c>: gỡ, vì biến này bật chế độ giống <c>--bare</c> (không dùng đăng nhập gói);</item>
        /// <item><c>CLAUDECODE</c>: gỡ, để claude không tưởng mình đang chạy lồng trong một phiên Claude Code khác;</item>
        /// <item><c>CLAUDE_CODE_DISABLE_CLAUDE_MDS=1</c>: không nạp CLAUDE.md của người dùng hay thư mục nào;</item>
        /// <item><c>CLAUDE_CODE_DISABLE_AUTO_MEMORY=1</c>: không đọc / ghi bộ nhớ tự động;</item>
        /// <item><c>CLAUDE_CODE_STARTUP_FAILURE_RESULTS=1</c>: lỗi lúc khởi động vẫn trả một dòng kết quả JSON có lý do;</item>
        /// <item><see cref="DisableFileMentionsVariable"/><c>=1</c>: <c>@đường-dẫn</c> trong lời gửi không kéo nội dung file vào.</item>
        /// <item><c>DISABLE_AUTO_COMPACT</c>, <c>DISABLE_COMPACT</c>: gỡ, để cuộc trò chuyện dài trong khung chat vẫn tự nén
        /// (feedback F6; tài liệu env-vars, đọc 22/12/2026). Khối <c>env</c> trong file cài đặt thì <see cref="ChatSettings"/> đè.</item>
        /// </list>
        /// Không đặt <c>CLAUDE_CONFIG_DIR</c> (dùng chung đăng nhập với Claude Code trên máy) và không đụng
        /// <c>ANTHROPIC_API_KEY</c> (không chặn cách đăng nhập nào).
        /// </summary>
        /// <remarks>
        /// Đợt UX: khi khách đã chọn mức suy nghĩ thì gỡ <c>CLAUDE_CODE_EFFORT_LEVEL</c> (biến trên máy được ưu tiên hơn
        /// <c>--effort</c>, tài liệu model-config đọc 10/12/2026), khi đã chọn model thì gỡ <c>ANTHROPIC_MODEL</c>; để lựa chọn
        /// trong Cài đặt có tác dụng. Chọn "Theo Claude Code" thì không đụng hai biến này.
        /// </remarks>
        public static IReadOnlyDictionary<string, string?> ChildEnvironment(ClaudeRunPreferences? preferences = null)
        {
            var environment = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["CLAUDE_CODE_SIMPLE"] = null,
                ["CLAUDECODE"] = null,
                ["CLAUDE_CODE_DISABLE_CLAUDE_MDS"] = "1",
                ["CLAUDE_CODE_DISABLE_AUTO_MEMORY"] = "1",
                ["CLAUDE_CODE_STARTUP_FAILURE_RESULTS"] = "1",
                [DisableFileMentionsVariable] = "1",
                ["DISABLE_AUTO_COMPACT"] = null,
                ["DISABLE_COMPACT"] = null,
            };

            if (preferences != null && preferences.Effort != ClaudeEffort.Default)
            {
                environment["CLAUDE_CODE_EFFORT_LEVEL"] = null;
            }

            if (preferences?.Model != null)
            {
                environment["ANTHROPIC_MODEL"] = null;
            }

            return environment;
        }
    }

    /// <summary>Cách gọi claude: file chạy và các tham số đứng trước (test dùng "dotnet FakeClaude.dll").</summary>
    public sealed class ClaudeProgram
    {
        public ClaudeProgram(string fileName, IReadOnlyList<string>? prefixArguments = null)
        {
            FileName = fileName ?? throw new ArgumentNullException(nameof(fileName));
            PrefixArguments = prefixArguments ?? Array.Empty<string>();
        }

        public string FileName { get; }

        public IReadOnlyList<string> PrefixArguments { get; }

        public IReadOnlyList<string> With(IReadOnlyList<string> arguments)
        {
            if (PrefixArguments.Count == 0)
            {
                return arguments;
            }

            var all = new List<string>(PrefixArguments);
            all.AddRange(arguments);
            return all;
        }
    }
}
