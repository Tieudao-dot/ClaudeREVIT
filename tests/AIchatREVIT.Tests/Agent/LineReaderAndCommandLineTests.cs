using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using AIchatREVIT.Agent;
using AIchatREVIT.Agent.Processes;
using AIchatREVIT.Json;
using Xunit;

namespace AIchatREVIT.Tests.Agent
{
    public sealed class Utf8LineReaderTests
    {
        /// <summary>Luồng trả về từng mẩu nhỏ, để ký tự UTF-8 bị cắt giữa hai lần đọc.</summary>
        private sealed class ChunkedStream : MemoryStream
        {
            private readonly int _chunk;

            public ChunkedStream(byte[] data, int chunk)
                : base(data)
            {
                _chunk = chunk;
            }

            public override int Read(byte[] buffer, int offset, int count) => base.Read(buffer, offset, Math.Min(count, _chunk));
        }

        private static List<string> ReadAll(byte[] data, int chunk = 1 << 16, int maxLine = 1 << 20, int bufferSize = 64)
        {
            var reader = new Utf8LineReader(new ChunkedStream(data, chunk), maxLine, bufferSize);
            var lines = new List<string>();
            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                lines.Add(line);
            }

            return lines;
        }

        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(7)]
        [InlineData(4096)]
        public void Utf8SplitAcrossReads_IsDecodedWhole(int chunk)
        {
            byte[] data = Encoding.UTF8.GetBytes("Tường 200 mm 😀\nTrục A–B\n");
            Assert.Equal(new[] { "Tường 200 mm 😀", "Trục A–B" }, ReadAll(data, chunk));
        }

        [Fact]
        public void CrLf_Bom_BlankLines_AndUnterminatedLastLine()
        {
            byte[] bom = { 0xEF, 0xBB, 0xBF };
            byte[] data = bom.Concat(Encoding.UTF8.GetBytes("{\"a\":1}\r\n\r\n\n{\"b\":2}")).ToArray();

            Assert.Equal(new[] { "{\"a\":1}", string.Empty, string.Empty, "{\"b\":2}" }, ReadAll(data, chunk: 1));
        }

        [Fact]
        public void TooLongLine_IsSkipped_NextLineStillRead()
        {
            string longLine = new string('x', 5000);
            byte[] data = Encoding.UTF8.GetBytes("ok1\n" + longLine + "\nok2\n");
            var reader = new Utf8LineReader(new MemoryStream(data), maxLineBytes: 1000, bufferSize: 64);

            Assert.Equal("ok1", reader.ReadLine());
            Assert.Equal("ok2", reader.ReadLine());
            Assert.Null(reader.ReadLine());
            Assert.Equal(1, reader.SkippedLongLines);
        }

        [Fact]
        public void InvalidUtf8_IsReplaced_NotThrown()
        {
            byte[] data = { (byte)'a', 0xFF, 0xC3, (byte)'\n', (byte)'b', (byte)'\n' };
            List<string> lines = ReadAll(data);
            Assert.Equal(2, lines.Count);
            Assert.StartsWith("a", lines[0]);
            Assert.Equal("b", lines[1]);
        }

        [Fact]
        public void BomOnlyAtStart_IsStripped()
        {
            byte[] bom = { 0xEF, 0xBB, 0xBF };
            byte[] data = bom.Concat(Encoding.UTF8.GetBytes("a\n")).Concat(bom).Concat(Encoding.UTF8.GetBytes("b\n")).ToArray();
            List<string> lines = ReadAll(data, chunk: 2);
            Assert.Equal("a", lines[0]);
            Assert.Equal("\uFEFFb", lines[1]);
        }
    }

    public sealed class WindowsCommandLineTests
    {
        public static IEnumerable<object[]> Arguments()
        {
            yield return new object[] { new[] { "-p", "--tools", string.Empty, "--strict-mcp-config" } };
            yield return new object[] { new[] { @"C:\Users\Nguyễn Văn A\AppData\Local\AIchatREVIT\claude\revit-rules.md" } };
            yield return new object[] { new[] { "a\"b", "c\\\"d", @"trailing\", @"two\\", "with space\\", "\\\\server\\share" } };
            yield return new object[] { new[] { "mcp__aichatrevit__*", "tab\there", "new\nline", "{\"json\":true}" } };
        }

        [Theory]
        [MemberData(nameof(Arguments))]
        public void Join_ThenSplit_RoundTrips(string[] arguments)
        {
            string line = WindowsCommandLine.Join(arguments);
            Assert.Equal(arguments, WindowsCommandLine.Split(line));
        }

        [Theory]
        [InlineData("", "\"\"")]
        [InlineData("plain", "plain")]
        [InlineData("has space", "\"has space\"")]
        [InlineData("a\"b", "\"a\\\"b\"")]
        [InlineData(@"dir\", @"dir\")]
        [InlineData(@"my dir\", "\"my dir\\\\\"")]
        public void Quote_FollowsWindowsRules(string argument, string expected)
        {
            Assert.Equal(expected, WindowsCommandLine.Quote(argument));
        }
    }

    public sealed class ClaudeCommandLineTests
    {
        private const string Rules = @"C:\Users\u\AppData\Local\AIchatREVIT\claude\revit-rules.md";

        [Fact]
        public void ForTurn_HasEveryRequiredFlag_InOrder()
        {
            IReadOnlyList<string> args = ClaudeCommandLine.ForTurn(Rules, null, "aichatrevit", null);

            Assert.Equal(
                new[]
                {
                    "-p", "--output-format", "stream-json", "--verbose", "--include-partial-messages", "--tools", string.Empty,
                    "--strict-mcp-config", "--allowedTools", "mcp__aichatrevit__*", "--permission-mode", "dontAsk",
                    "--settings", "{\"disableAllHooks\":true,\"autoCompactEnabled\":true,\"env\":{\"DISABLE_AUTO_COMPACT\":\"0\",\"DISABLE_COMPACT\":\"0\"}}", "--disable-slash-commands", "--append-system-prompt-file", Rules,
                },
                args);
        }

        [Fact]
        public void ForTurn_NeverUsesBare_OrPromptOnCommandLine()
        {
            IReadOnlyList<string> args = ClaudeCommandLine.ForTurn(Rules, @"C:\x\mcp.json", "aichatrevit", "abc-123");

            Assert.DoesNotContain("--bare", args);
            Assert.DoesNotContain(args, a => a.StartsWith("--dangerously", StringComparison.Ordinal));
            Assert.DoesNotContain("bypassPermissions", args);

            // --restricted bỏ qua file cài đặt của người dùng, làm hỏng cách đăng nhập cấu hình trong đó (apiKeyHelper, env
            // cho Bedrock / Vertex / Foundry, proxy): không dùng (lỗi 1 của bước test giai đoạn 2).
            Assert.DoesNotContain("--restricted", args);
            Assert.Equal(1, args.Count(a => a == "--settings"));

            // Câu hỏi không bao giờ nằm trên dòng lệnh: mọi tham số không phải cờ phải là giá trị của cờ đứng trước.
            for (int i = 0; i < args.Count; i++)
            {
                if (!args[i].StartsWith("-", StringComparison.Ordinal))
                {
                    Assert.True(i > 0 && args[i - 1].StartsWith("--", StringComparison.Ordinal), "Tham số lạc: " + args[i]);
                }
            }
        }

        [Fact]
        public void ForTurn_SessionSettings_OnlyTheAllowedKeys()
        {
            List<string> args = ClaudeCommandLine.ForTurn(Rules, null, "aichatrevit", null).ToList();
            string settings = args[args.IndexOf("--settings") + 1];

            // JSON viết thẳng trên dòng lệnh: phải là object JSON hợp lệ, có đúng các khoá được phép với đúng giá trị: tắt hook,
            // bật tự nén (chủ dự án chốt 23/12/2026). Không được thêm khoá hay biến nào chạm tới đăng nhập (apiKeyHelper,
            // forceLoginMethod, biến env khác…) hay quyền (permissions).
            JsonValue json = JsonParser.Parse(settings);
            Assert.Equal(JsonKind.Object, json.Kind);
            Assert.Equal(3, json.Count);
            Assert.True(json["disableAllHooks"].AsBoolean);
            Assert.True(json["autoCompactEnabled"].AsBoolean);
            Assert.Equal(JsonKind.Object, json["env"].Kind);
            Assert.Equal(2, json["env"].Count);
            Assert.Equal("0", json["env"]["DISABLE_AUTO_COMPACT"].AsString);
            Assert.Equal("0", json["env"]["DISABLE_COMPACT"].AsString);

            // Qua quy tắc trích dẫn của Windows vẫn nguyên vẹn (dấu nháy kép trong JSON).
            Assert.Equal(args, WindowsCommandLine.Split(WindowsCommandLine.Join(args)));
        }

        [Fact]
        public void ForTurn_AddsMcpConfigAndResume_WhenGiven()
        {
            List<string> args = ClaudeCommandLine.ForTurn(Rules, @"C:\x\mcp.json", "aichatrevit", "abc-123").ToList();

            Assert.Equal(@"C:\x\mcp.json", args[args.IndexOf("--mcp-config") + 1]);
            Assert.Equal("abc-123", args[args.IndexOf("--resume") + 1]);
            Assert.Contains("--strict-mcp-config", args);
        }

        [Fact]
        public void ForTurn_WithoutMcpConfig_StillStrict_SoNoUserServersLoad()
        {
            IReadOnlyList<string> args = ClaudeCommandLine.ForTurn(Rules, null, "aichatrevit", null);
            Assert.DoesNotContain("--mcp-config", args);
            Assert.Contains("--strict-mcp-config", args);
            Assert.DoesNotContain("--resume", args);
        }

        [Fact]
        public void ForTurn_RoundTripsThroughWindowsQuoting()
        {
            IReadOnlyList<string> args = ClaudeCommandLine.ForTurn(@"C:\Users\Nguyễn A\rules dir\revit-rules.md", null, "aichatrevit", "s-1");
            Assert.Equal(args, WindowsCommandLine.Split(WindowsCommandLine.Join(args)));
            Assert.Contains("--tools \"\" --strict-mcp-config", WindowsCommandLine.Join(args));
        }

        [Fact]
        public void ChildEnvironment_RemovesBareSwitches_AndKeepsLoginUntouched()
        {
            IReadOnlyDictionary<string, string?> env = ClaudeCommandLine.ChildEnvironment();

            Assert.True(env.ContainsKey("CLAUDE_CODE_SIMPLE"));
            Assert.Null(env["CLAUDE_CODE_SIMPLE"]);
            Assert.Null(env["CLAUDECODE"]);
            Assert.Equal("1", env["CLAUDE_CODE_DISABLE_CLAUDE_MDS"]);
            Assert.Equal("1", env["CLAUDE_CODE_DISABLE_AUTO_MEMORY"]);
            Assert.Equal("1", env["CLAUDE_CODE_STARTUP_FAILURE_RESULTS"]);
            Assert.False(env.ContainsKey("CLAUDE_CONFIG_DIR"));
            Assert.False(env.ContainsKey("ANTHROPIC_API_KEY"));
        }

        [Fact]
        public void ShortCommands_AreTheDocumentedOnes()
        {
            Assert.Equal(new[] { "--version" }, ClaudeCommandLine.Version);
            Assert.Equal(new[] { "auth", "status" }, ClaudeCommandLine.AuthStatus);
            Assert.Equal(new[] { "auth", "login" }, ClaudeCommandLine.AuthLogin);
            Assert.Equal(new[] { "auth", "logout" }, ClaudeCommandLine.AuthLogout);
        }

        [Fact]
        public void Program_PrefixesArguments()
        {
            var program = new ClaudeProgram("dotnet", new[] { "fake.dll" });
            Assert.Equal(new[] { "fake.dll", "--version" }, program.With(ClaudeCommandLine.Version));
            Assert.Same(ClaudeCommandLine.Version, new ClaudeProgram("claude.exe").With(ClaudeCommandLine.Version));
        }
    }
}
