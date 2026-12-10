using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat.Device;
using AIchatREVIT.Tests.Tools;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Gop
{
    /// <summary>
    /// Bước test toàn bộ (<c>rvt/test-toan-bo</c>, chuỗi giai đoạn 0 → 7, quản lý thiết bị, hai đợt nâng cấp, đợt cải thiện UX):
    /// những chỗ đi xuyên mọi đợt mà test của từng đợt chưa nhìn: bí mật trong repo, số lệnh trong tài liệu khớp với mã, mọi
    /// checklist đều được <c>build.ps1</c> chép vào <c>out/</c>. Chi tiết ở <c>docs/ban-giao/test-toan-bo.md</c>.
    /// </summary>
    public sealed class TtbTests
    {
        private static readonly string[] SkippedDirectories = { ".git", "bin", "obj", "out", ".vs", ".idea", "TestResults", "node_modules", ".nuget" };

        private static readonly string[] TextExtensions =
        {
            ".cs", ".md", ".ps1", ".js", ".json", ".csproj", ".props", ".targets", ".xaml", ".yml", ".yaml", ".iss", ".isl", ".txt", ".sln",
            ".html", ".xml", ".addin", ".gitignore", ".gitattributes", ".cmd", ".bat", ".resx", ".editorconfig", ".config",
        };

        // Khoá riêng dạng PEM có thân thật (chuỗi nền 64 dài), token GitHub, khoá Google API, khoá truy cập AWS, token Slack.
        // Cố ý không bắt "sk-ant-…": test dùng chuỗi giả kiểu đó để thử bộ che chữ nhạy cảm.
        private static readonly Regex[] SecretPatterns =
        {
            new Regex(@"-----BEGIN [A-Z ]*PRIVATE KEY-----\s*[A-Za-z0-9+/=]{16,}", RegexOptions.CultureInvariant),
            new Regex(@"\b(?:ghp|gho|ghu|ghs|ghr)_[A-Za-z0-9]{30,}\b", RegexOptions.CultureInvariant),
            new Regex(@"\bgithub_pat_[A-Za-z0-9_]{30,}\b", RegexOptions.CultureInvariant),
            new Regex(@"\bAIza[0-9A-Za-z_-]{35}\b", RegexOptions.CultureInvariant),
            new Regex(@"\bAKIA[0-9A-Z]{16}\b", RegexOptions.CultureInvariant),
            new Regex(@"\bxox[abprs]-[A-Za-z0-9-]{20,}\b", RegexOptions.CultureInvariant),
        };

        // ---------------- 1. Bí mật trong repo ----------------

        /// <summary>
        /// Quét mọi file chữ của repo tìm khoá riêng thật và token dịch vụ. Trước đó chỉ test của máy chủ quản lý thiết bị quét
        /// thư mục <c>server/</c>; chưa chỗ nào quét cả repo (mã add-in, tài liệu, bộ cài, CI). Không in nội dung ra log, chỉ tên file.
        /// </summary>
        [Fact]
        public void Repo_HasNoPrivateKeyOrServiceToken_InAnyTextFile()
        {
            var found = new List<string>();
            foreach (string file in TextFiles(new DirectoryInfo(RepoLayout.Root)))
            {
                string text = File.ReadAllText(file, Encoding.UTF8);
                foreach (Regex pattern in SecretPatterns)
                {
                    if (pattern.IsMatch(text))
                    {
                        found.Add(file.Substring(RepoLayout.Root.Length));
                    }
                }
            }

            Assert.True(found.Count == 0, "Có khoá riêng hoặc token trong: " + string.Join(", ", found.Distinct()));
        }

        /// <summary>Chính bộ quét có bắt được mẫu thật: mẫu dựng từ hai nửa để file test này không tự khớp bộ quét.</summary>
        [Theory]
        [InlineData("-----BEGIN " + "PRIVATE KEY-----\nMIIEvQIBADANBgkqhkiG9w0BAQEFAASC")]
        [InlineData("-----BEGIN RSA " + "PRIVATE KEY-----\r\nMIIEowIBAAKCAQEAabcdefghijkl")]
        [InlineData("tok" + "en ghp_" + "0123456789abcdefghijklmnopqrstuvwxyz")]
        [InlineData("github_" + "pat_11AAAAAAA0abcdefghijklmnopqrstuvwxyz0123456789")]
        [InlineData("AI" + "zaSyA-1234567890abcdefghijklmnopqrstu")]
        [InlineData("AK" + "IAABCDEFGHIJKLMNOP")]
        [InlineData("xo" + "xb-123456789012-abcdefghijklmnop")]
        public void SecretScan_RecognisesTheRealShapes(string sample)
        {
            Assert.Contains(SecretPatterns, p => p.IsMatch(sample));
        }

        [Fact]
        public void SecretScan_DoesNotFlagTheFakeFixturesTheTestsUse()
        {
            // Chuỗi giả của test bộ che chữ nhạy cảm và dòng đầu khoá (không có thân khoá) không bị coi là bí mật.
            foreach (string fixture in new[] { "sk-ant-api03-abcdefghijklmnop", "Bearer abc123token", "-----BEGIN PRIVATE KEY-----", "ghp_short" })
            {
                Assert.DoesNotContain(SecretPatterns, p => p.IsMatch(fixture));
            }
        }

        // ---------------- 1b. Mạng: chỉ ở đúng chỗ ----------------

        /// <summary>
        /// "Chỉ Claude Code nói chuyện với Anthropic" và add-in không tự mở đường ra ngoài: kiểu mạng (HttpClient, Socket, TcpClient…)
        /// chỉ xuất hiện ở máy chủ MCP nghe trên 127.0.0.1 và ở đường hỏi máy chủ quản lý thiết bị. Có chỗ khác dùng mạng (ví dụ một lệnh
        /// Revit "tải" gì đó) thì test đỏ, buộc người thêm giải thích và sửa danh sách này.
        /// </summary>
        [Fact]
        public void Static_NetworkTypes_AreOnlyInTheLoopbackMcpServerAndTheDeviceTransport()
        {
            var network = new Regex(@"\b(HttpClient|HttpClientHandler|WebClient|WebRequest|HttpWebRequest|TcpClient|TcpListener|UdpClient|Socket|SmtpClient|ServicePointManager|WebSocket|ClientWebSocket)\b", RegexOptions.CultureInvariant);
            string[] allowed = { "src/AIchatREVIT.Mcp/McpHttpServer.cs", "src/AIchatREVIT.Device/DeviceTransport.cs" };
            var outside = StaticSources.Of(StaticSources.AllProjects)
                .Where(s => network.IsMatch(s.Code) && !allowed.Contains(s.Rel))
                .Select(s => s.Rel).ToList();
            Assert.True(outside.Count == 0, "Kiểu mạng ngoài chỗ cho phép: " + string.Join(", ", outside));

            // Hai chỗ được phép vẫn đúng việc của chúng: máy chủ MCP chỉ nghe loopback; đường thiết bị không tự theo chuyển hướng.
            string mcp = StaticSources.Of("AIchatREVIT.Mcp").Single(s => s.Rel == allowed[0]).Code;
            Assert.DoesNotContain("new TcpListener(IPAddress", mcp); // địa chỉ nghe chỉ đến từ McpServerDefaults.BindAddress
            Assert.Contains("IPAddress.IsLoopback(remote.Address)", mcp); // mỗi kết nối vào còn bị kiểm lại là từ máy này
            string defaults = StaticSources.Of("AIchatREVIT.Mcp").Single(s => s.Rel == "src/AIchatREVIT.Mcp/McpServerDefaults.cs").Code;
            Assert.Contains("BindAddress => IPAddress.Loopback", defaults);
            string device = StaticSources.Of("AIchatREVIT.Device").Single(s => s.Rel == allowed[1]).Code;
            Assert.Contains("AllowAutoRedirect = false", device);
        }

        // ---------------- 1c. Gói báo lỗi: bộ che chữ tự đứng được ----------------

        /// <summary>
        /// Cấy lỗi TTB-12 (bỏ <c>SensitiveText.Redact</c> khỏi <c>SupportBundleSanitizer.Clean</c>) không test nào bắt: các test của gói báo lỗi
        /// đều đạt nhờ bộ lọc nhật ký bỏ hẳn cột tham số và chi tiết trước khi che. Bộ che là lớp bảo vệ thứ hai (chữ trong báo cáo kiểm
        /// tra, số phiên bản…); nếu sau này ai cho một cột nhật ký đi qua thì lớp này phải tự giữ được. Test này thử riêng lớp đó.
        /// </summary>
        [Theory]
        [InlineData("gửi tới vana.nguyen" + "@" + "example.com nhé", "vana.nguyen")]
        [InlineData("Authorization: Bearer abc123token456", "abc123token456")]
        [InlineData("khoá sk-ant-api03-ABCDEFGHIJKLMNOP dùng thử", "ABCDEFGHIJKLMNOP")]
        [InlineData("api_key=tokensecretvalue12345 và còn nữa", "tokensecretvalue12345")]
        public void Sanitizer_Clean_HidesEmailsAndTokensOnItsOwn(string text, string secret)
        {
            var privacy = new AIchatREVIT.Chat.Diagnostics.SupportBundlePrivacy(@"C:\Users\nguyenvana", "nguyenvana", "MAY-VANA-01");
            string cleaned = AIchatREVIT.Chat.Diagnostics.SupportBundleSanitizer.Clean(text, privacy);
            Assert.DoesNotContain(secret, cleaned);
        }

        // ---------------- 1d. Thiết bị: không đọc được trạng thái thì không chạy ----------------

        /// <summary>
        /// Cấy lỗi TTB-30 (nhánh "không đọc được trạng thái máy" của <c>DeviceGuardedChatBackend</c> cho lượt chạy tiếp) không test nào bắt:
        /// các test hiện có chỉ thử trạng thái đọc được. Quy tắc đã chốt là chặt hơn chứ không lỏng hơn: hàm hỏi trạng thái ném lỗi thì
        /// lượt bị chặn với câu báo tiếng Việt và Claude không được gọi.
        /// </summary>
        [Fact]
        public async Task DeviceGuard_WhenTheStateCannotBeRead_BlocksTheTurn_AndNeverReachesClaude()
        {
            var inner = new CountingBackend();
            var guarded = new DeviceGuardedChatBackend(inner, () => throw new InvalidOperationException("state file is broken"));
            ChatBackendException blocked = await Assert.ThrowsAsync<ChatBackendException>(
                () => guarded.RunTurnAsync(new ChatTurnRequest("vẽ một bức tường"), new SilentSink(), CancellationToken.None));
            Assert.Equal(0, inner.Turns);
            Assert.StartsWith(DeviceTexts.InputLockedPrefix, blocked.Message);
            Assert.DoesNotContain("state file is broken", blocked.Message); // chữ lỗi thô không đưa ra khách

            // Đọc được và không bị khoá thì lượt đi qua (hàm chặn chạy đúng một lần mỗi lượt).
            int asked = 0;
            var open = new DeviceGuardedChatBackend(inner, () =>
            {
                asked++;
                return null;
            });
            await open.RunTurnAsync(new ChatTurnRequest("xin chào"), new SilentSink(), CancellationToken.None);
            Assert.Equal(1, inner.Turns);
            Assert.Equal(1, asked);
        }

        private sealed class CountingBackend : IChatBackend
        {
            public int Turns { get; private set; }

            public string ModeDescription => "test";

            public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
            {
                Turns++;
                return Task.CompletedTask;
            }

            public void ResetConversation()
            {
            }
        }

        private sealed class SilentSink : IChatTurnSink
        {
            public void AppendText(string delta)
            {
            }

            public void ReportStatus(string status)
            {
            }

            public void ReportNotice(string text)
            {
            }

            public void ReportCompleted(string summary)
            {
            }
        }

        // ---------------- 2. Tài liệu khớp với mã ----------------

        /// <summary>
        /// Số lệnh Revit (và số lệnh đọc / ghi) ghi trong <c>docs/tong-quan.md</c>, <c>CLAUDE.md</c> và <c>README.md</c> khớp với danh
        /// mục lệnh thật. Mỗi đợt trước phải nhớ tự sửa các con số này; nay lệnh thêm hay bớt mà quên sửa tài liệu thì test đỏ.
        /// </summary>
        [Fact]
        public void Docs_StateTheRealNumberOfRevitCommands()
        {
            List<ToolSpec> all = ToolCatalog.CreateAll().ToList();
            int total = all.Count;
            int writes = all.Count(t => t.Writes);
            int reads = total - writes;
            Assert.Equal(total, ToolNames.All.Count);
            string phrase = total.ToString(CultureInfo.InvariantCulture) + " lệnh (" + reads.ToString(CultureInfo.InvariantCulture) + " đọc, "
                + writes.ToString(CultureInfo.InvariantCulture) + " ghi / xuất)";
            foreach (string doc in new[] { "docs/tong-quan.md", "CLAUDE.md" })
            {
                string text = File.ReadAllText(RepoLayout.PathOf(doc.Split('/')), Encoding.UTF8);
                Assert.True(text.Contains(phrase), doc + " không có đúng chữ \"" + phrase + "\"");
            }

            string readmePhrase = phrase.Replace(" lệnh (", " lệnh Revit (");
            string readme = File.ReadAllText(RepoLayout.PathOf("README.md"), Encoding.UTF8);
            Assert.True(readme.Contains(readmePhrase), "README.md không có đúng chữ \"" + readmePhrase + "\"");
        }

        /// <summary>
        /// Đoạn "Trạng thái" đầu README là thứ chủ dự án đọc đầu tiên: không được kẹt ở giai đoạn cũ (trước bước này đoạn đó còn ghi
        /// "giai đoạn 3, 13 lệnh" và "Admin (bản sau)").
        /// </summary>
        [Fact]
        public void Readme_StatusParagraph_IsNotStuckAtAnEarlierStage()
        {
            string readme = File.ReadAllText(RepoLayout.PathOf("README.md"), Encoding.UTF8).Replace("\r\n", "\n");
            int start = readme.IndexOf("**Trạng thái:**", StringComparison.Ordinal);
            Assert.True(start >= 0, "README.md không có đoạn Trạng thái");
            int end = readme.IndexOf("\n\n", start, StringComparison.Ordinal);
            string status = readme.Substring(start, end - start);
            Assert.DoesNotContain("13 lệnh", status);
            Assert.DoesNotContain("giai đoạn 3 (", status);
            Assert.DoesNotContain("(bản sau)", status);
            int total = ToolCatalog.CreateAll().Count();
            Assert.Contains(total.ToString(CultureInfo.InvariantCulture) + " lệnh Revit", status);
        }

        // ---------------- 3. Checklist thử tay đều được chép vào out/ ----------------

        /// <summary>
        /// Mỗi <c>docs/checklist-*.md</c> (trừ checklist giai đoạn 0, đã được checklist giai đoạn 1 thay) phải được <c>build.ps1</c> chép
        /// vào <c>out/</c>: chủ dự án chỉ nhận bản build, không nhận cả repo. Thêm checklist mới mà quên sửa <c>build.ps1</c> thì đỏ.
        /// </summary>
        [Fact]
        public void BuildScript_CopiesEveryChecklist_ExceptTheReplacedStageZero()
        {
            string build = File.ReadAllText(RepoLayout.PathOf("build.ps1"), Encoding.UTF8);
            var missing = new List<string>();
            foreach (string path in Directory.GetFiles(RepoLayout.PathOf("docs"), "checklist-*.md").OrderBy(n => n, StringComparer.Ordinal))
            {
                string file = Path.GetFileName(path);
                if (file == "checklist-gd0.md")
                {
                    continue;
                }

                if (!build.Contains("docs/" + file))
                {
                    missing.Add(file);
                }
            }

            Assert.True(missing.Count == 0, "build.ps1 không chép: " + string.Join(", ", missing));
        }

        // ---------------- Hàm giúp ----------------

        private static IEnumerable<string> TextFiles(DirectoryInfo directory)
        {
            foreach (FileInfo file in directory.GetFiles())
            {
                if (TextExtensions.Contains(file.Extension, StringComparer.OrdinalIgnoreCase) || TextExtensions.Contains(file.Name, StringComparer.OrdinalIgnoreCase))
                {
                    yield return file.FullName;
                }
            }

            foreach (DirectoryInfo child in directory.GetDirectories())
            {
                if (SkippedDirectories.Contains(child.Name, StringComparer.OrdinalIgnoreCase))
                {
                    continue;
                }

                foreach (string file in TextFiles(child))
                {
                    yield return file;
                }
            }
        }
    }
}
