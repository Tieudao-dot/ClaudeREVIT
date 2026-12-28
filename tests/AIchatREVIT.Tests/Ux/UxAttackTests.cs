using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Diagnostics;
using AIchatREVIT.Chat.Settings;
using AIchatREVIT.Device;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Ux
{
    /// <summary>
    /// Bước test đợt cải thiện UX: thử phá các điểm an toàn của bốn bước (model / mức suy nghĩ, chữ ký cài ngầm, gói báo lỗi, liên hệ và
    /// số phiên bản từ máy chủ, huỷ lệnh dài). Mọi tên, đường dẫn, địa chỉ trong file này là giá trị giả.
    /// </summary>
    public sealed class UxAttackTests
    {
        // ---------------------------------------------------------------- model và mức suy nghĩ

        [Theory]
        [InlineData("sonnet --dangerously-skip-permissions")]
        [InlineData("--model")]
        [InlineData("-x")]
        [InlineData("sonnet\n--permission-mode bypassPermissions")]
        [InlineData("so\"nnet")]
        [InlineData("so'nnet")]
        [InlineData("son net")]
        [InlineData("sonnet;calc")]
        [InlineData("sonnet|calc")]
        [InlineData("sonnet&calc")]
        [InlineData("sonnet$(calc)")]
        [InlineData("sonnet`calc`")]
        [InlineData("sonnet%PATH%")]
        [InlineData("sonnet\0")]
        [InlineData("sonnet\u2028x")]
        [InlineData("s\u043Ennet")] // chữ o Cyrillic
        [InlineData("sonnet\u200B")]
        [InlineData("[1m]")]
        [InlineData("..\\sonnet")]
        [InlineData("a/b")]
        [InlineData("a:b")]
        [InlineData("a=b")]
        public void ModelName_WithAnythingButPlainCharacters_NeverReachesTheCommandLine(string name)
        {
            Assert.False(ClaudeRunPreferences.IsValidModelName(name));
            Assert.Throws<ArgumentException>(() => new ClaudeRunPreferences(name, ClaudeEffort.Default));
            Assert.Null(ClaudeRunPreferences.FromSaved(name, ClaudeEffort.High).Model);
            Assert.Null(new ChatPreferences(name, ClaudeEffort.Low).Model);

            IReadOnlyList<string> args = ClaudeCommandLine.ForTurn("rules.md", null, "aichatrevit", null, ClaudeRunPreferences.FromSaved(name, ClaudeEffort.High));
            Assert.DoesNotContain("--model", args);
            Assert.Equal(1, args.Count(a => a == "--effort"));
        }

        [Fact]
        public void ModelName_ATrailingNewLine_IsNotMistakenForAValidName()
        {
            // new ClaudeRunPreferences cắt khoảng trắng đầu / cuối (hợp lệ); nhưng IsValidModelName cho chuỗi thô không được nhận.
            Assert.False(ClaudeRunPreferences.IsValidModelName("sonnet\n"));
            Assert.Equal("sonnet", new ClaudeRunPreferences("  sonnet\n", ClaudeEffort.Default).Model);
        }

        [Fact]
        public void ModelFlag_IsExactlyOneArgumentAfterTheFlag_WhateverTheValidName()
        {
            foreach (string name in new[] { "sonnet", "opus[1m]", "claude-sonnet-5-5", "a.b_c-d[1]" })
            {
                IReadOnlyList<string> args = ClaudeCommandLine.ForTurn("r.md", null, "aichatrevit", null, new ClaudeRunPreferences(name, ClaudeEffort.Medium));
                int at = args.ToList().IndexOf("--model");
                Assert.True(at >= 0 && at + 1 < args.Count);
                Assert.Equal(name, args[at + 1]);
                Assert.Equal(1, args.Count(a => a == "--model"));
                Assert.Equal("medium", args[args.ToList().IndexOf("--effort") + 1]);
            }
        }

        [Fact]
        public void TooLongModelName_IsRefused()
        {
            Assert.False(ClaudeRunPreferences.IsValidModelName(new string('a', ClaudeCodeLimits.MaxModelNameLength + 1)));
            Assert.True(ClaudeRunPreferences.IsValidModelName(new string('a', ClaudeCodeLimits.MaxModelNameLength)));
        }

        [Fact]
        public void TamperedPreferencesFile_FallsBackToDefaults_AndNeverRewritesUnknownFields()
        {
            string dir = Path.Combine(Path.GetTempPath(), "aichat-ux-" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new ChatPreferencesFile(dir);
                Directory.CreateDirectory(Path.GetDirectoryName(store.Path)!);
                File.WriteAllText(store.Path, "{\"model\":\"x --dangerously-skip-permissions\",\"effort\":\"max; calc\",\"extra\":\"keep\"}");
                ChatPreferences loaded = store.Load();
                Assert.Null(loaded.Model);
                Assert.Equal(ClaudeEffort.Default, loaded.Effort);

                File.WriteAllText(store.Path, new string('x', 100000));
                Assert.Equal(ClaudeEffort.Default, store.Load().Effort);

                store.Save(new ChatPreferences("sonnet", ClaudeEffort.High));
                string text = File.ReadAllText(store.Path);
                Assert.DoesNotContain("extra", text);
                Assert.Equal("sonnet", store.Load().Model);
            }
            finally
            {
                try
                {
                    Directory.Delete(dir, true);
                }
                catch (IOException)
                {
                }
            }
        }

        [Fact]
        public void ChildEnvironment_OnlyRemovesTheOverrides_WhenTheCustomerChose()
        {
            IReadOnlyDictionary<string, string?> follow = ClaudeCommandLine.ChildEnvironment(ClaudeRunPreferences.Default);
            Assert.False(follow.ContainsKey("ANTHROPIC_MODEL"));
            Assert.False(follow.ContainsKey("CLAUDE_CODE_EFFORT_LEVEL"));
            IReadOnlyDictionary<string, string?> chosen = ClaudeCommandLine.ChildEnvironment(new ClaudeRunPreferences("sonnet", ClaudeEffort.Low));
            Assert.Null(chosen["ANTHROPIC_MODEL"]);
            Assert.Null(chosen["CLAUDE_CODE_EFFORT_LEVEL"]);
        }

        // ---------------------------------------------------------------- chữ ký "Anthropic, PBC"

        [Theory]
        [InlineData("CN=\"Evil, O=Anthropic, PBC\"")]
        [InlineData("CN=\"Evil, CN=Anthropic, PBC\", C=US")]
        [InlineData("CN=Evil\\, O=Anthropic, PBC")]
        [InlineData("CN=Evil\\, CN=Anthropic, PBC, C=US")]
        [InlineData("OU=\"x, O=Anthropic, PBC\"")]
        [InlineData("CN=\"Anthropic, PBC Ltd\"")]
        [InlineData("CN=\"Anthropic, PBC\\\"x\"")]
        [InlineData("CN=Anthropic,PBCx")]
        [InlineData("CN=xAnthropic, PBC")]
        [InlineData("L=Anthropic, PBC")]
        [InlineData("S=Anthropic, PBC, C=US")]
        [InlineData("")]
        [InlineData("   ")]
        public void Policy_RefusesASubjectThatOnlyMentionsTheNameInsideAnotherValue(string subject)
        {
            Assert.False(ClaudeSignaturePolicy.IsAnthropicSubject(subject));
            Assert.False(ClaudeSignaturePolicy.IsTrusted("Valid", subject));
        }

        [Theory]
        [InlineData("CN=Anthropic, PBC, O=Anthropic, PBC, L=San Francisco, S=California, C=US")]
        [InlineData("CN=\"Anthropic, PBC\", O=\"Anthropic, PBC\", L=San Francisco, S=California, C=US")]
        [InlineData("O=Anthropic, PBC, C=US")]
        [InlineData("C=US, O=\"Anthropic, PBC\"")]
        [InlineData("  CN=Anthropic, PBC  ")]
        public void Policy_StillAcceptsTheRealShapes(string subject)
        {
            Assert.True(ClaudeSignaturePolicy.IsTrusted("Valid", subject));
            Assert.False(ClaudeSignaturePolicy.IsTrusted("HashMismatch", subject));
            Assert.False(ClaudeSignaturePolicy.IsTrusted("NotSigned", subject));
            Assert.False(ClaudeSignaturePolicy.IsTrusted("Validx", subject));
        }

        [Fact]
        public void Policy_HugeSubject_IsFast()
        {
            string subject = string.Concat(Enumerable.Repeat("CN=\"a, ", 20001)) + "O=Anthropic, PBC";
            var watch = Stopwatch.StartNew();
            Assert.False(ClaudeSignaturePolicy.IsAnthropicSubject(subject));
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5));
        }

        // ---------------------------------------------------------------- gói báo lỗi

        private const string Profile = @"C:\Users\nguyenvana";
        private static readonly SupportBundlePrivacy Privacy = new SupportBundlePrivacy(Profile, "nguyenvana", "MAY-VANA-01");

        private sealed class Logs : ISupportBundleLogSource
        {
            private readonly string? _text;

            public Logs(string? text) => _text = text;

            public string? ReadLogTail(int maxBytes) => _text;
        }

        private static string Pipe(params string[] parts) => string.Join(" | ", parts);

        [Fact]
        public void BundleLog_KeepsNoArgumentsAndNoDetails_OnlyWhatTheSupporterNeeds()
        {
            string customerWords = "Nhà ông Trần Văn B, Khu đô thị Sao Mai, tầng Hầm nhà bà Lê";
            string log = string.Join("\n", new[]
            {
                "# Nhật ký lệnh AIchatREVIT. Cột: ...",
                Pipe("2026-12-10 10:00:00.123 +07:00", "pid 1234", "create_walls", "Thành công", "4 phần tử", "120 ms", "tham số: {\"level\":\"" + customerWords + "\"}", "-"),
                Pipe("2026-12-10 10:00:01.123 +07:00", "pid 1234", "set_parameter", "Lỗi", "-", "9 ms", "tham số: {\"value\":\"Chủ đầu tư Công ty ABC\"}", "Level 'Tầng 3 nhà ông Hùng' not found"),
                "dòng lạ không đúng dạng chứa Công ty ABC",
            });

            var stream = new MemoryStream();
            SupportBundleBuilder.Write(stream, null, new Logs(log), new SupportBundleInfo(), Privacy);
            string text = ReadEntry(stream, ChatTexts.BundleLogFileName);

            Assert.Contains("create_walls", text);
            Assert.Contains("set_parameter", text);
            Assert.Contains("Thành công", text);
            Assert.Contains("4 phần tử", text);
            Assert.Contains("120 ms", text);
            foreach (string leaked in new[] { "Trần Văn B", "Sao Mai", "bà Lê", "Công ty ABC", "ông Hùng", "Tầng 3", "level", "not found", "tham số: {" })
            {
                Assert.DoesNotContain(leaked, text, StringComparison.OrdinalIgnoreCase);
            }
        }

        [Fact]
        public void LogFilter_DropsLinesThatAreNotLogLines_AndHandlesJunk()
        {
            Assert.Equal(string.Empty, SupportBundleLogFilter.Reduce(null));
            Assert.Equal(string.Empty, SupportBundleLogFilter.Reduce(""));
            Assert.Equal(string.Empty, SupportBundleLogFilter.Reduce("a | b | c\n | | | | | | |\n\u0000\u0001"));
            string line = Pipe("2026-12-10 10:00:00.1 +07:00", "pid 1", "t", "ok", "1", "2 ms", "tham số: x", "-");
            string[] kept = SupportBundleLogFilter.Reduce(line + "\r\n" + line).Split(new[] { "\r\n" }, StringSplitOptions.None);
            Assert.Equal(2, kept.Length);
            Assert.DoesNotContain("tham số", kept[0]);
        }

        [Fact]
        public void Sanitizer_HugeAdversarialInput_FinishesQuickly()
        {
            string nasty = string.Concat(Enumerable.Repeat("C:\\Users\\nguyenvana\\" + new string('a', 150) + " ", 1200))
                + new string('x', 100000) + string.Concat(Enumerable.Repeat("a-b_", 30000)) + string.Concat(Enumerable.Repeat("\\\\", 30000));
            Assert.True(nasty.Length > 200000);
            var watch = Stopwatch.StartNew();
            string cleaned = SupportBundleSanitizer.Clean(nasty, Privacy);
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), "Mất " + watch.Elapsed);
            Assert.DoesNotContain("nguyenvana", cleaned);
        }

        [Theory]
        [InlineData("c:\\users\\NGUYENVANA\\Desktop\\Báo giá Nhà A.xlsx")]
        [InlineData("C:/Users/nguyenvana/Desktop/x")]
        [InlineData("C:\\\\Users\\\\nguyenvana\\\\Desktop")]
        [InlineData("file:///C:/Users/nguyenvana/Desktop/x.rvt")]
        [InlineData("\\\\MAY-VANA-01\\share\\x")]
        [InlineData("tên máy may-vana-01 và tài khoản NguyenVanA")]
        public void Sanitizer_HidesTheUserNameInEveryShape(string text)
        {
            string cleaned = SupportBundleSanitizer.Clean(text, Privacy);
            Assert.DoesNotContain("nguyenvana", cleaned, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("MAY-VANA-01", cleaned, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Báo giá", cleaned, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void Bundle_HoldsOnlyTheFourFixedFiles_NoPathTraversalNames()
        {
            var stream = new MemoryStream();
            SupportBundleBuilder.Write(stream, null, new Logs(null), new SupportBundleInfo(), Privacy);
            stream.Position = 0;
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true))
            {
                Assert.Equal(4, zip.Entries.Count);
                Assert.All(zip.Entries, e => Assert.DoesNotMatch(@"[\\/:]|\.\.", e.FullName));
            }
        }

        private static string ReadEntry(MemoryStream stream, string name)
        {
            stream.Position = 0;
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true))
            using (var reader = new StreamReader(zip.GetEntry(name)!.Open(), Encoding.UTF8))
            {
                return reader.ReadToEnd();
            }
        }

        // ---------------------------------------------------------------- liên hệ và phiên bản từ máy chủ

        [Fact]
        public void Contact_ControlsBidiAndHugeText_AreRemoved()
        {
            string rlo = "\u202E";
            DeviceContactInfo? contact = DeviceContactInfo.Create("Anh\r\nBình\u0000" + rlo + "\u2028x" + new string('y', 5000), "0900\t123\u2029456" + new string('9', 5000));
            Assert.NotNull(contact);
            foreach (string field in new[] { contact!.Name, contact.Phone })
            {
                Assert.DoesNotContain(field, c => char.IsControl(c) || c == '\u202E' || c == '\u2028' || c == '\u2029');
                Assert.True(field.Length <= 120);
            }

            Assert.Null(DeviceContactInfo.Create("\u0000\r\n \u202E", "\t"));
            Assert.Null(DeviceContactInfo.Create(null, null));
        }

        [Theory]
        [InlineData("1.2.3\n")]
        [InlineData("1.2.3\r\n")]
        [InlineData("١.٢.٣")] // chữ số Ả Rập
        [InlineData("1.2")]
        [InlineData("1.2.3.4")]
        [InlineData("v1.2.3")]
        [InlineData("1.2.3-beta")]
        [InlineData("1.2.3 ")]
        [InlineData("1234567.2.3")]
        [InlineData("")]
        [InlineData(null)]
        public void LatestVersion_OnlyExactlyThreeAsciiNumbers(string? latest)
        {
            Assert.False(VersionComparison.IsValidLatest(latest));
            VersionComparison compared = VersionComparison.Compare("0.1.0", latest);
            Assert.Equal(VersionState.Unknown, compared.State);
            Assert.Null(compared.Latest);
        }

        [Theory]
        [InlineData("0.1.0\n")]
        [InlineData("٠.١.٠")]
        [InlineData("0.1.0\0")]
        public void InstalledVersion_WithJunk_DoesNotThrow_AndIsRejected(string installed)
        {
            Assert.False(DeviceVersion.IsValid(installed));
            VersionComparison compared = VersionComparison.Compare(installed, "0.2.0");
            Assert.Equal(VersionState.Unknown, compared.State);
        }

        [Fact]
        public void OtherDeviceFormats_RejectATrailingNewLine()
        {
            Assert.False(MachineCode.IsValid("RVT-0123-4567-89AB\n"));
            Assert.True(MachineCode.IsValid("RVT-0123-4567-89AB"));
        }

        // ---------------------------------------------------------------- huỷ lệnh dài

        [Fact]
        public void Cancel_WithNothingRunning_IsNotKeptForTheNextCommand()
        {
            var hub = new ToolProgressHub();
            Assert.False(hub.RequestCancel());
            Assert.False(hub.IsActive);
        }

        [Fact]
        public void TheLanguageOfClaudesRequest_CarriesOnlyTheUsersTextAndThePreviewFlag()
        {
            string[] names = typeof(ChatTurnRequest).GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(p => p.Name).OrderBy(n => n).ToArray();
            // Feedback F2 (22/12/2026): thêm đúng một thứ là file khách tự đính kèm vào tin; vẫn không có liên hệ hay lời chào.
            // 24/12/2026: Document (file lúc bấm gửi) chỉ cho thẻ "ghi vào file này?" trong add-in; bên chạy Claude không đọc (kiểm dưới đây).
            // 25/12/2026: thêm hai cờ của chế độ "Tự động" (Auto, ContinuesTurn), đều là bool do khung chat đặt, không chở chữ.
            Assert.Equal(new[] { "Attachments", "Auto", "ContinuesTurn", "Document", "Preview", "Text" }, names);
            Assert.Equal(typeof(bool), typeof(ChatTurnRequest).GetProperty("Auto")!.PropertyType);
            Assert.Equal(typeof(bool), typeof(ChatTurnRequest).GetProperty("ContinuesTurn")!.PropertyType);
            foreach (string file in Directory.EnumerateFiles(RepoLayout.PathOf("src", "AIchatREVIT.Agent"), "*.cs", SearchOption.AllDirectories))
            {
                Assert.DoesNotMatch(@"\.Document\b", File.ReadAllText(file));
            }
            // Và file đính kèm chỉ là danh sách TurnAttachment, mỗi cái chỉ có tên file và nội dung: không có chỗ nhét thứ khác.
            Assert.Equal(typeof(System.Collections.Generic.IReadOnlyList<TurnAttachment>), typeof(ChatTurnRequest).GetProperty("Attachments")!.PropertyType);
            Assert.True(typeof(TurnAttachment).IsSealed);
            Assert.Equal(new[] { "FileName", "ImageBytes", "IsImage", "MediaType", "Text", "Truncated" },
                typeof(TurnAttachment).GetMembers(BindingFlags.Public | BindingFlags.Instance).Where(m => m is PropertyInfo || m is FieldInfo)
                    .Select(m => m.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray());
            Assert.Single(typeof(ChatTurnRequest).GetConstructors());
            Assert.Equal(new[] { typeof(string), typeof(bool) }, typeof(ChatTurnRequest).GetConstructors()[0].GetParameters().Select(p => p.ParameterType).ToArray());
        }

        [Theory]
        [InlineData("src/AIchatREVIT.Agent")]
        [InlineData("src/AIchatREVIT.Mcp")]
        [InlineData("src/AIchatREVIT.Tools.Core")]
        [InlineData("src/AIchatREVIT.Skills")]
        public void ClaudeSidePrograms_NeverTouchTheContactOrTheGreeting(string folder)
        {
            string root = RepoLayout.PathOf(folder.Split('/'));
            foreach (string file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories).Where(f => f.IndexOf(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal) < 0 && f.IndexOf(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar, StringComparison.Ordinal) < 0))
            {
                string text = File.ReadAllText(file);
                foreach (string word in new[] { "DeviceContactInfo", "GreetingViewModel", "ChatTexts.Greeting", "ChatTexts.ExpiredBlocked", "PhienBanMoiNhat", "LatestVersion" })
                {
                    Assert.False(text.Contains(word), file + " nhắc " + word);
                }
            }
        }
    }
}
