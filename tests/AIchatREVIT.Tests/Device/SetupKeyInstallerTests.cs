using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Device;
using AIchatREVIT.Device;
using Xunit;

namespace AIchatREVIT.Tests.Device
{
    /// <summary>
    /// Canh tĩnh bước key của bộ cài: chỉ bản chính thức có, thứ tự "đồng ý rồi mới gửi", cổng cuối trước khi chép, câu chữ đúng bảng
    /// đã duyệt (docs/key-cai-dat/cho-duyet.md, bảng b), liên hệ chỉ từ AddinInfo, link máy chủ không lọt ra.
    /// </summary>
    public sealed class SetupKeyInstallerTests
    {
        private static string Iss => Read("installer", "AIchatREVIT.iss");

        private static string Build => Read("build.ps1");

        [Fact]
        public void KeyStep_IsOnlyInTheOfficialBuild()
        {
            // .iss không tự bật; mọi chỗ của bước key nằm trong khối #ifdef NeedKey.
            Assert.DoesNotContain("#define NeedKey", Iss);
            string outside = OutsideNeedKey(StripComments(Iss));
            foreach (string word in new[] { "KeyHelperDir", "SetupKey", "KeyPage", "RequestKey", "SilentKeyGate", "KEYCAI|", "ContactPhone" })
            {
                Assert.DoesNotContain(word, outside);
            }

            Assert.Contains("#ifdef NoDevice\n    #error", Iss);

            // build.ps1: /DNeedKey chỉ một chỗ, trong khối if ($Official); gói chương trình phụ cũng vậy.
            Assert.Single(Regex.Matches(Build, "/DNeedKey"));
            int start = Build.IndexOf("        if ($Official) {\n            $keyDir", StringComparison.Ordinal);
            Assert.True(start > 0, "thiếu khối đóng gói của bản chính thức");
            string block = Build.Substring(start, Build.IndexOf("\n        }\n", start, StringComparison.Ordinal) - start);
            foreach (string expected in new[] { "/DNeedKey=1", "/DKeyHelperDir=$keyDir", "/DKeyContactFile=$contactFile", "installer/read-contact.ps1", "Revit2024/AIchatREVIT/$name", "'AIchatREVIT.Device.dll'" })
            {
                Assert.Contains(expected, block);
            }

            Assert.DoesNotContain("setup-key", Build.Replace(block, string.Empty));
            Assert.DoesNotContain("FakeSetupKey", Build);
            Assert.DoesNotContain("FakeSetupKey", Read("AIchatREVIT.sln"));

            // Chương trình phụ được build trong mọi lần build (không đợi tới main mới biết hỏng), không phụ thuộc -Official.
            Assert.Contains("if (-not $PackageOnly -and -not $TestOnly) {\n    Write-Host '== 2b. Build the install-key helper'", Build);
        }

        [Fact]
        public void NothingIsSent_BeforeConsent_AndUpgradesNeverRunTheHelper()
        {
            string code = StripComments(Iss);
            Assert.Single(Regex.Matches(code, @"RequestKey\('check'\)"));
            Assert.Matches(@"if \(DataPage <> nil\) and \(CurPageID = DataPage\.ID\) and not WizardSilent and Result and not IsUpgradeInstall and not KeyPassed then\s+RequestKey\('check'\);", code);
            Assert.True(code.IndexOf("not DataAgreeCheck.Checked then", StringComparison.Ordinal) < code.IndexOf("RequestKey('check');\n  if (KeyPage", StringComparison.Ordinal));
            Assert.Contains("Result := WizardSilent or IsUpgradeInstall or KeyPassed;", code);

            // Cổng cuối trước khi chép file, đứng sau mọi trang; cài đè không vào.
            Assert.Matches(@"if not IsUpgradeInstall and not KeyPassed then\s+begin\s+if WizardSilent then\s+Result := SilentKeyGate\s+else", code);

            // Cài im lặng: hỏi tại chỗ trước; thiếu /KEYCAI thì dừng trước khi có lời gọi nào ra mạng ('local' không gọi mạng).
            string gate = code.Substring(code.IndexOf("function SilentKeyGate", StringComparison.Ordinal));
            Assert.True(gate.IndexOf("RunKeyHelper('local', '')", StringComparison.Ordinal) < gate.IndexOf("KeySilentMissing", StringComparison.Ordinal));
            Assert.True(gate.IndexOf("KeySilentMissing", StringComparison.Ordinal) < gate.IndexOf("RunKeyHelper('key', Value)", StringComparison.Ordinal));
            Assert.DoesNotContain("'check'", gate.Substring(0, gate.IndexOf("#endif", StringComparison.Ordinal)));

            // Key không đi qua dòng lệnh của chương trình phụ.
            Assert.DoesNotContain("+ KeyText", code.Replace("Lines[0] := KeyText;", string.Empty));
        }

        [Fact]
        public void EveryResultCode_HasItsOwnBranchInTheInstaller()
        {
            string code = StripComments(Iss);
            string messages = code.Substring(code.IndexOf("function KeyMessage", StringComparison.Ordinal));
            messages = messages.Substring(0, messages.IndexOf("procedure ShowKeyResult", StringComparison.Ordinal));
            foreach (SetupKeyResult result in Enum.GetValues(typeof(SetupKeyResult)))
            {
                Assert.Contains("'" + SetupKeyCommand.Code(result) + "'", messages);
            }

            // Mã lạ hay không có kết quả: báo chương trình phụ hỏng, không cho qua.
            Assert.Contains("Result := 'HELPER';", code);
            Assert.Contains("Result := (Code = 'NOT_NEEDED') or (Code = 'KEY_OK');", code);
        }

        /// <summary>
        /// Khách luôn thấy số liên hệ trên trang key: mỗi mã kết quả của lần hỏi máy chủ hoặc đi cùng câu hướng dẫn "đã gửi", hoặc
        /// có câu kèm số, hoặc được ghép thêm câu có số; sau lần nhập key, câu có số cũ được giữ khi câu mới không có.
        /// </summary>
        [Fact]
        public void TheKeyPage_AlwaysShowsTheContact()
        {
            string code = StripComments(Iss);
            string Body(string from, string to)
            {
                int start = code.IndexOf(from, StringComparison.Ordinal);
                Assert.True(start >= 0, from);
                return code.Substring(start, code.IndexOf(to, start, StringComparison.Ordinal) - start);
            }

            string messages = Body("function KeyMessage", "function CanRetry");
            string fallback = Body("function KeyContactFallback", "function HasContact");
            string show = Body("procedure ShowKeyResult", "function RunKeyHelperWithProgress");
            Match sentRule = Regex.Match(show, @"Sent := [^;]+;");
            Assert.True(sentRule.Success);

            // Mã chỉ xuất hiện sau khi khách nhập key (lúc đó trang đã có số từ lần hỏi) và mã cho đi tiếp.
            var afterSubmitOnly = new[]
            {
                SetupKeyResult.NotNeeded, SetupKeyResult.KeyAccepted, SetupKeyResult.KeyBadFormat, SetupKeyResult.KeyWrong, SetupKeyResult.TooMany,
                SetupKeyResult.OfflineCodeInvalid, SetupKeyResult.OfflineCodeExpired, SetupKeyResult.OfflineCodeOld, SetupKeyResult.WrongMachine,
            };
            foreach (SetupKeyResult result in Enum.GetValues(typeof(SetupKeyResult)).Cast<SetupKeyResult>().Except(afterSubmitOnly))
            {
                string name = "'" + SetupKeyCommand.Code(result) + "'";
                Match branch = Regex.Match(messages, @"[^\n]*Code = " + name + @"[^\n]*then\s+Result := FmtMessage\(CustomMessage\('\w+'\), \[ContactPhrase\]\)");
                Assert.True(sentRule.Value.Contains(name) || branch.Success || fallback.Contains(name), "không có số liên hệ cho " + name);
            }

            Assert.Contains("KeyGuideLabel.Caption := KeyContactFallback(Code);", show);
            Assert.Contains("else if Code = 'NEED_KEY_NOT_SENT' then\n    begin", show);
            Assert.Contains("KeyGuideLabel.Caption := Status;\n      Status := '';", show);
            Assert.Contains("if (KeyGuideLabel.Caption = '') and HasContact(Previous) and not HasContact(Status) then\n      KeyGuideLabel.Caption := Previous;", show);
            Assert.True(show.IndexOf("Previous := KeyStatusLabel.Caption;", StringComparison.Ordinal) < show.IndexOf("KeyStatusLabel.Caption := Status;", StringComparison.Ordinal));
        }

        /// <summary>Bảng (b) của cho-duyet.md, đúng nguyên văn ({liên hệ} → %1), và các câu dùng lại của khung chat.</summary>
        [Fact]
        public void Texts_AreTheApprovedOnes()
        {
            var expected = new Dictionary<string, string>
            {
                ["KeyPageCaption"] = "Nhập key cài đặt",
                ["KeyPageDescription"] = "Lần cài đầu trên máy này cần key do chủ plugin gửi",
                ["KeyGuide"] = "Bộ cài đã gửi yêu cầu cho chủ plugin. Hãy liên hệ %1, đọc mã máy bên dưới để nhận key. Bạn có thể đóng bộ cài và mở lại sau, key không đổi.",
                ["KeyMachineLabel"] = "Mã máy:",
                ["KeyLabel"] = "Key cài đặt:",
                ["KeyCopyButton"] = "Chép mã máy",
                ["KeyResendButton"] = "Gửi lại yêu cầu",
                ["KeySending"] = "Đang gửi yêu cầu…",
                ["KeySentBefore"] = "Yêu cầu đã được gửi trước đó.",
                ["KeyNotSent"] = "Chưa gửi được thông báo cho chủ plugin. Hãy liên hệ %1 và đọc mã máy.",
                ["KeyBadFormat"] = "Key không đúng dạng CD-XXXX-XXXX-XXXX-XXXX.",
                ["KeyWrong"] = "Key không đúng.",
                ["KeyTooMany"] = "Bạn đã thử quá nhiều lần. Đợi một giờ rồi thử lại.",
                ["KeyNoNetwork"] = "Không kết nối được máy chủ quản lý. Kiểm tra mạng rồi bấm Thử lại, hoặc liên hệ %1 để nhận mã cài không cần mạng.",
                ["KeyServerNotReady"] = "Máy chủ quản lý chưa sẵn sàng. Liên hệ %1.",
                ["KeyMachineDisabled"] = "Máy này đang bị tạm khoá. Liên hệ %1.",
                ["KeyHelperFailed"] = "Không kiểm tra được key trên máy này (có thể phần mềm diệt virus đã chặn). Liên hệ %1.",
                ["KeySilentMissing"] = "Lần cài đầu cần /KEYCAI. Chưa cài gì.",
                ["KeyServerBusy"] = DeviceTexts.ActionResult(new DeviceActionResult(DeviceActionOutcome.TryLater))!,
                ["KeyOfflineInvalid"] = DeviceTexts.ActionResult(new DeviceActionResult(DeviceActionOutcome.OfflineCodeInvalid))!,
                ["KeyOfflineExpired"] = DeviceTexts.ActionResult(new DeviceActionResult(DeviceActionOutcome.OfflineCodeExpired))!,
                ["KeyOfflineOld"] = DeviceTexts.ActionResult(new DeviceActionResult(DeviceActionOutcome.OfflineCodeOld))!,
                ["KeyWrongMachine"] = DeviceTexts.ActionResult(new DeviceActionResult(DeviceActionOutcome.WrongMachine))!,
                ["KeyNoMachineCode"] = DeviceTexts.NoMachineCodeTitle + ".",
                ["KeyNotConnected"] = DeviceTexts.NotConnectedTitle + ".",
            };
            Dictionary<string, string> messages = Messages();
            foreach (KeyValuePair<string, string> pair in expected)
            {
                Assert.True(messages.TryGetValue(pair.Key, out string? actual), "thiếu " + pair.Key);
                Assert.Equal(pair.Value, actual);
            }

            Assert.Equal("Gửi yêu cầu kích hoạt cho chủ plugin rồi chờ duyệt.", DeviceTexts.PendingText);
            string data = messages["DataPageTextKey"];
            Assert.Contains("Gửi lúc nào: khi cài đặt lần đầu (để chủ plugin cấp key cài đặt, qua email), khi mở Revit, mỗi giờ khi Revit đang mở, khi bạn bấm các nút kích hoạt trong khung chat, và một lần khi gỡ cài đặt.", data);
            Assert.Contains("Để làm gì: cấp key cài đặt, kích hoạt máy, thời hạn sử dụng, báo có phiên bản mới.", data);
            // Phần còn lại giống trang cũ; trang của bản không có bước key giữ nguyên chữ cũ.
            Assert.DoesNotContain("key cài đặt", messages["DataPageText"]);
            Assert.Equal(messages["DataPageText"].Substring(0, messages["DataPageText"].IndexOf("Gửi lúc nào", StringComparison.Ordinal)),
                data.Substring(0, data.IndexOf("Gửi lúc nào", StringComparison.Ordinal)));
            Assert.Equal(messages["DataPageText"].Substring(messages["DataPageText"].IndexOf("Ai xem", StringComparison.Ordinal)),
                data.Substring(data.IndexOf("Ai xem", StringComparison.Ordinal)));
        }

        [Fact]
        public void Contact_ComesOnlyFromAddinInfo_AndIsJoinedLikeTheAddinDoes()
        {
            foreach (string file in new[] { "installer/AIchatREVIT.iss", "installer/Vietnamese.isl", "installer/read-contact.ps1", "build.ps1" })
            {
                string text = Read(file.Split('/'));
                Assert.DoesNotContain(AddinInfo.DefaultContactName, text);
                Assert.DoesNotContain(AddinInfo.DefaultContactPhone, text);
            }

            Dictionary<string, string> messages = Messages();
            string both = messages["KeyContactBoth"].Replace("%1", AddinInfo.DefaultContactName).Replace("%2", AddinInfo.DefaultContactPhone);
            Assert.Equal(ChatTexts.ContactPhrase(AddinInfo.DefaultContactInfo()), both);
            Assert.Equal(ChatTexts.ContactPhrase(DeviceContactInfo.Create(null, "0900")), messages["KeyContactPhone"].Replace("%1", "0900"));
        }

        [Fact]
        public void ReadContact_ReadsTheConstants_AndStopsWhenItCannot()
        {
            string? shell = FindPowerShell();
            if (shell == null)
            {
                return;
            }

            string folder = Path.Combine(Path.GetTempPath(), "aichat-contact-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(folder);
                string output = Path.Combine(folder, "c.iss");
                (int exit, string text) = Run(shell, RepoLayout.PathOf("src", "AIchatREVIT.Chat.Core", "AddinInfo.cs"), output);
                Assert.True(exit == 0, text);
                Assert.Equal(new[] { "#define ContactName \"" + AddinInfo.DefaultContactName + "\"", "#define ContactPhone \"" + AddinInfo.DefaultContactPhone + "\"" },
                    File.ReadAllLines(output));

                foreach (string bad in new[]
                {
                    "class A { }",
                    "  public const string DefaultContactName = \"\";\n  public const string DefaultContactPhone = \"\";\n",
                    "  public const string DefaultContactName = \"O'Neil\";\n  public const string DefaultContactPhone = \"1\";\n",
                    "  public const string DefaultContactName = \"A\";\n  public const string DefaultContactPhone = Other;\n",
                })
                {
                    string source = Path.Combine(folder, "Info.cs");
                    File.WriteAllText(source, bad);
                    File.Delete(output);
                    (exit, text) = Run(shell, source, output);
                    Assert.True(exit != 0, bad + "\n" + text);
                    Assert.False(File.Exists(output));
                }
            }
            finally
            {
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, true);
                }
            }
        }

        [Fact]
        public void NoServerLink_InTheInstallerOrTheHelper()
        {
            foreach (string file in new[] { "installer/read-contact.ps1", "src/AIchatREVIT.SetupKey/Program.cs", "src/AIchatREVIT.SetupKey/AIchatREVIT.SetupKey.csproj" })
            {
                Assert.DoesNotContain("script.google", Read(file.Split('/')));
            }

            // .iss chỉ biết tiền tố link (để kiểm file báo gỡ cài đặt), không link đầy đủ, không đọc secret.
            Assert.DoesNotContain("AICHAT_", Iss);
            Assert.DoesNotMatch(@"/macros/s/[A-Za-z0-9_-]{10,}", Iss);
        }

        // ---------------- Hàm giúp ----------------

        /// <summary>Chữ nằm ngoài mọi khối <c>#ifdef NeedKey</c> (kể cả khối lồng nhau; nhánh <c>#else</c> tính là ngoài).</summary>
        private static string OutsideNeedKey(string text)
        {
            var open = new Stack<bool>(); // true: đang ở nhánh chỉ có khi NeedKey
            var outside = new StringBuilder();
            foreach (string line in text.Split('\n'))
            {
                string directive = line.TrimStart();
                if (directive.StartsWith("#if", StringComparison.Ordinal))
                {
                    open.Push(directive.StartsWith("#ifdef NeedKey", StringComparison.Ordinal));
                }
                else if (directive.StartsWith("#else", StringComparison.Ordinal))
                {
                    open.Pop();
                    open.Push(false);
                }
                else if (directive.StartsWith("#endif", StringComparison.Ordinal))
                {
                    open.Pop();
                }
                else if (!open.Contains(true))
                {
                    outside.Append(line).Append('\n');
                }
            }

            Assert.Empty(open);
            return outside.ToString();
        }

        private static (int Exit, string Output) Run(string shell, string source, string output)
        {
            var start = new System.Diagnostics.ProcessStartInfo(shell, "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \""
                + RepoLayout.PathOf("installer", "read-contact.ps1") + "\" -Source \"" + source + "\" -OutFile \"" + output + "\"")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            using (var process = System.Diagnostics.Process.Start(start)!)
            {
                System.Threading.Tasks.Task<string> error = process.StandardError.ReadToEndAsync();
                string text = process.StandardOutput.ReadToEnd() + error.Result;
                Assert.True(process.WaitForExit(120000), "read-contact.ps1 chạy quá lâu");
                return (process.ExitCode, text);
            }
        }

        private static string? FindPowerShell()
        {
            string[] names = Path.DirectorySeparatorChar == '\\' ? new[] { "pwsh.exe", "powershell.exe" } : new[] { "pwsh" };
            return (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator).Where(d => d.Length > 0)
                .SelectMany(d => names.Select(n => Path.Combine(d.Trim('"'), n))).FirstOrDefault(File.Exists);
        }

        private static Dictionary<string, string> Messages()
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            string isl = Read("installer", "Vietnamese.isl");
            foreach (string line in isl.Substring(isl.IndexOf("[CustomMessages]", StringComparison.Ordinal)).Split('\n'))
            {
                int equals = line.IndexOf('=');
                if (equals > 0 && !line.StartsWith(";", StringComparison.Ordinal))
                {
                    result[line.Substring(0, equals)] = line.Substring(equals + 1);
                }
            }

            return result;
        }

        private static string StripComments(string text) =>
            string.Join("\n", text.Split('\n').Where(l => !l.TrimStart().StartsWith(";", StringComparison.Ordinal)));

        private static string Read(params string[] parts) => File.ReadAllText(RepoLayout.PathOf(parts), Encoding.UTF8).Replace("\r\n", "\n");
    }
}
