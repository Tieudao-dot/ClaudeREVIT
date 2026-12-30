﻿using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using AIchatREVIT.Agent;
using Xunit;

namespace AIchatREVIT.Tests
{
    /// <summary>
    /// Kiểm bộ cài một file (giai đoạn 6): script Inno Setup <c>installer/AIchatREVIT.iss</c>, chữ tiếng Việt
    /// <c>installer/Vietnamese.isl</c>, trang hướng dẫn, bước kiểm gói <c>installer/check-package.ps1</c>, bước đóng gói trong
    /// <c>build.ps1</c> và CI. Phần chỉ chạy được trên Windows (biên dịch bằng ISCC, cài thật) nằm ở CI:
    /// <c>tests/AIchatREVIT.InstallerTest/test-installer.ps1</c>.
    /// </summary>
    public sealed class InstallerTests
    {
        private static readonly string[] RevitVersions = { "2024", "2025", "2026", "2027" };

        private static string Iss => ReadText("installer", "AIchatREVIT.iss");

        [Theory]
        [InlineData("installer", "AIchatREVIT.iss")]
        [InlineData("installer", "Vietnamese.isl")]
        [InlineData("installer", "HuongDan.txt")]
        public void InstallerTextFiles_AreUtf8WithBom(string folder, string file)
        {
            // Inno Setup 6 chỉ đọc đúng chữ có dấu trong .iss / .isl / .txt khi file là UTF-8 có BOM.
            byte[] bytes = File.ReadAllBytes(RepoLayout.PathOf(folder, file));
            Assert.True(bytes.Length > 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF, file + " phải là UTF-8 có BOM");
            string text = new UTF8Encoding(false, true).GetString(bytes, 3, bytes.Length - 3);
            Assert.DoesNotContain('�', text);
        }

        [Fact]
        public void Setup_InstallsPerUser_WithoutAdminRights()
        {
            Dictionary<string, string> setup = Directives(Section(Iss, "Setup"));
            Assert.Equal("lowest", setup["PrivilegesRequired"]);
            Assert.DoesNotContain("PrivilegesRequiredOverridesAllowed", StripComments(Iss));
            Assert.Equal("{userpf}\\AIchatREVIT", setup["DefaultDirName"]);
            Assert.Equal("yes", setup["DisableDirPage"]);
            Assert.Equal("{app}", setup["UninstallFilesDir"]);
            // Bộ cài không tự đóng Revit (có thể mất việc chưa lưu): nó hỏi khách tự đóng.
            Assert.Equal("no", setup["CloseApplications"]);

            // Không ghi vào chỗ chung của máy (Program Files, ProgramData, Windows, HKLM) ở bất kỳ mục nào ngoài [Code].
            string declarative = Iss.Substring(0, Iss.IndexOf("[Code]", StringComparison.Ordinal));
            foreach (string machineWide in new[] { "{commonpf", "{autopf", "{pf", "{commonappdata", "{autoappdata", "{sys}", "{win}", "{commonprograms", "{group}", "HKLM", "HKA" })
            {
                Assert.DoesNotContain(machineWide, StripComments(declarative), StringComparison.OrdinalIgnoreCase);
            }

            // Phần [Code] chỉ đọc registry, không xoá thư mục, không chạy chương trình nào ngoài tasklist (dò Revit đang mở) và
            // chương trình phụ của bước key (giải nén vào {tmp}; chỉ có trong bản /DNeedKey).
            string code = StripComments(Section(Iss, "Code"));
            foreach (string forbidden in new[] { "RegWrite", "RegDelete", "DelTree", "RemoveDir", "DownloadTemporaryFile", "CreateShellLink" })
            {
                Assert.DoesNotContain(forbidden, code);
            }

            // Key lúc cài đặt (28/12/2026): đúng một lần ghi file (key khách dán, vào {tmp}, xoá ngay sau đó) và đúng một lần Exec.
            Assert.Equal(new[] { "SaveStringsToUTF8File(KeyFile, Lines, False)" },
                Regex.Matches(code, @"SaveString\w*\([^)]*\)").Cast<Match>().Select(m => m.Value).ToArray());
            Assert.Contains("KeyFile := ExpandConstant('{tmp}\\key-input.txt');", code);
            Assert.Contains("DeleteFile(KeyFile);", code);
            const string anyExec = @"(?<![A-Za-z])Exec(AsOriginalUser)?\(";
            Assert.Single(Regex.Matches(code, anyExec));
            Assert.Contains("Exec(ExpandConstant('{tmp}\\AIchatREVIT.SetupKey.exe'), Params, ExpandConstant('{tmp}'), SW_HIDE, ewWaitUntilTerminated, ResultCode)", code);

            // Cả hai chỉ nằm trong RunKeyHelper, trong khối /DNeedKey; bỏ hàm đó đi thì [Code] không còn ghi file hay chạy gì.
            int helperStart = code.IndexOf("function RunKeyHelper(const Action, KeyText: String): String;", StringComparison.Ordinal);
            int blockStart = helperStart > 0 ? code.LastIndexOf("#ifdef NeedKey", helperStart, StringComparison.Ordinal) : -1;
            int helperEnd = code.IndexOf("function IsKeyAccepted", StringComparison.Ordinal);
            Assert.True(blockStart >= 0 && helperStart > blockStart && helperEnd > helperStart);
            Assert.DoesNotContain("#endif", code.Substring(blockStart, helperEnd - blockStart));
            string elsewhere = code.Remove(helperStart, helperEnd - helperStart);
            Assert.DoesNotContain("SaveString", elsewhere);
            Assert.DoesNotMatch(anyExec, elsewhere);

            Assert.Equal(new[] { "ExecAndCaptureOutput(ExpandConstant('{sys}\\tasklist.exe')" },
                Regex.Matches(code, @"ExecAndCaptureOutput\([^,]+").Cast<Match>().Select(m => m.Value).ToArray());
        }

        [Fact]
        public void PreviouslyInstalledVersions_AreAlwaysUpdated()
        {
            // Đời đã có AIchatREVIT luôn được cập nhật cùng (lỗi tìm ở bước test giai đoạn 6: bỏ tích một đời đã cài thì bản
            // cũ nằm lại lặng lẽ ở đời đó, trong khi Apps & features ghi bản mới). Cả cài im lặng (/REVIT) lẫn có giao diện.
            string code = StripComments(Section(Iss, "Code"));
            Assert.Contains("RevitWanted[I] := RevitWanted[I] or RevitPreviouslyInstalled[I];", code);
            Assert.Contains("RevitWanted[I] := RevitPage.Values[I] or RevitPreviouslyInstalled[I];", code);
            Assert.Contains("RevitPage.CheckListBox.ItemEnabled[Index] := False;", code);
            Assert.True(code.IndexOf("ReadRevitParam;", StringComparison.Ordinal) < code.IndexOf("RevitWanted[I] := RevitWanted[I] or RevitPreviouslyInstalled[I];", StringComparison.Ordinal),
                "đời đã cài phải được cộng vào SAU khi đọc /REVIT");
        }

        [Fact]
        public void Script_HasOnlyTheExpectedSections()
        {
            // Không [Registry], [Run], [Icons], [Dirs], [INI]; đặc biệt không [InstallDelete] / [UninstallDelete]:
            // gỡ cài đặt và cài đè không được xoá thứ bộ cài không tự chép (skill người dùng, dữ liệu trong %LocalAppData%).
            string[] sections = Regex.Matches(StripComments(Iss), @"^\[(\w+)\]\s*$", RegexOptions.Multiline)
                .Cast<Match>().Select(m => m.Groups[1].Value).ToArray();
            Assert.Equal(new[] { "Setup", "Languages", "Files", "Code" }, sections);
        }

        [Fact]
        public void Files_CopyEachRevitFolderRecursively_WithoutFileNames()
        {
            // Chương trình phụ của bước key: đúng khối này, một lần, đứng đầu (nén liền), dontcopy (không chép vào máy khách).
            string[] helperBlock = { "#ifdef NeedKey", "Source: \"{#KeyHelperDir}\\*\"; Flags: dontcopy", "#endif" };
            string[] all = SectionLines(Iss, "Files");
            Assert.Equal(helperBlock, all.Take(helperBlock.Length).ToArray());
            string[] lines = all.Skip(helperBlock.Length).ToArray();
            var pattern = new Regex(
                "^Source: \"\\{#OutRoot\\}\\\\Revit(?<v>\\d{4})\\\\\\*\"; DestDir: \"\\{userappdata\\}\\\\Autodesk\\\\Revit\\\\Addins\\\\(?<d>\\d{4})\"; "
                + "Flags: ignoreversion recursesubdirs createallsubdirs; Check: ShouldInstallFor\\('(?<c>\\d{4})'\\)$");

            var versions = new List<string>();
            foreach (string line in lines)
            {
                Match match = pattern.Match(line);
                if (match.Success)
                {
                    Assert.Equal(match.Groups["v"].Value, match.Groups["d"].Value);
                    Assert.Equal(match.Groups["v"].Value, match.Groups["c"].Value);
                    versions.Add(match.Groups["v"].Value);
                }
                else
                {
                    // Ngoài bốn thư mục add-in chỉ có trang hướng dẫn, chép vào thư mục riêng của bộ cài.
                    Assert.Equal("Source: \"HuongDan.txt\"; DestDir: \"{app}\"; Flags: ignoreversion", line);
                }
            }

            Assert.Equal(RevitVersions, versions.ToArray());

            // Đúng các đời của build/Revit.props, và [Code] dùng cùng danh sách.
            string props = File.ReadAllText(RepoLayout.PathOf("build", "Revit.props"));
            string[] propsVersions = Regex.Matches(props, @"'\$\(RevitVersion\)' == '(\d{4})'").Cast<Match>().Select(m => m.Groups[1].Value).ToArray();
            Assert.Equal(RevitVersions, propsVersions);
            for (int i = 0; i < RevitVersions.Length; i++)
            {
                Assert.Contains("RevitVersions[" + i + "] := '" + RevitVersions[i] + "';", Iss);
            }

            // Không gắn cứng tên file của add-in (giai đoạn sau thêm file, kể cả skill mẫu, thì tự đi theo), không Excludes.
            string files = string.Join("\n", lines);
            Assert.DoesNotContain(".dll", files, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(".addin", files, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Excludes", files);
            Assert.DoesNotContain("_kiem-tra", files);
        }

        [Fact]
        public void Version_ComesFromDirectoryBuildProps_Only()
        {
            string props = File.ReadAllText(RepoLayout.PathOf("Directory.Build.props"));
            string version = Regex.Match(props, @"<Version>([^<]+)</Version>").Groups[1].Value;
            // Cách đánh số của chủ dự án (15/12/2026): YY.M.N = hai số cuối năm, tháng (không thêm số 0), số bản trong tháng.
            Assert.Matches(@"^\d{2}\.([1-9]|1[0-2])\.[1-9]\d*$", version);

            // .iss không tự định nghĩa số phiên bản: build.ps1 truyền /DAppVersion đọc từ Directory.Build.props.
            Assert.DoesNotContain("#define AppVersion", Iss);
            Assert.Contains("#ifndef AppVersion", Iss);
            Assert.Contains("#error", Iss);
            Assert.Contains("OutputBaseFilename=AIchatREVIT-Setup-{#AppVersion}", Iss);
            Assert.DoesNotContain(version, Iss);

            string build = File.ReadAllText(RepoLayout.PathOf("build.ps1"));
            Assert.Contains("SelectSingleNode('/Project/PropertyGroup/Version')", build);
            Assert.Contains("\"/DAppVersion=$version\"", build);
            Assert.DoesNotContain(version, build);
        }

        [Fact]
        public void Installer_ReportsTheVersionAndBuildDate()
        {
            // Ngày đóng gói do build.ps1 truyền lúc chạy (không ghi cứng trong .iss), thiếu thì ISCC dừng với câu giải thích.
            Assert.Contains("#ifndef BuildDate", Iss);
            Assert.DoesNotContain("#define BuildDate", Iss);
            Assert.Contains("InstallerVersion = '{#AppVersion}'", Iss);
            Assert.Contains("InstallerBuildDate = '{#BuildDate}'", Iss);
            string build = File.ReadAllText(RepoLayout.PathOf("build.ps1"));
            Assert.Contains("\"/DBuildDate=$buildDate\"", build);
            Assert.Contains("ToString('dd/MM/yyyy', [System.Globalization.CultureInfo]::InvariantCulture)", build);

            // Tiêu đề cửa sổ, trang chào (dòng phiên bản + dòng "đang cài ... sẽ nâng lên ...") và trang hoàn tất.
            string code = Section(Iss, "Code");
            Assert.Contains("WizardForm.Caption := FmtMessage(CustomMessage('SetupTitleVersioned'), ['AIchatREVIT', InstallerVersion]);", code);
            Assert.Contains("CustomMessage('WelcomeVersionLine'), [InstallerVersion, InstallerBuildDate]", code);
            Assert.Contains("CustomMessage('WelcomeUpgradeLine'), [Old, InstallerVersion]", code);
            Assert.Contains("'DisplayVersion'", code);
            Assert.Contains(@"Uninstall\{' + '{#AppGuid}' + '}_is1'", code);
            Assert.Matches(@"(?s)procedure InitializeWizard;.*?begin\s*ShowVersionInfo;", code);

            Dictionary<string, string> custom = IslSection("CustomMessages");
            Assert.Equal("Cài đặt %1 %2", custom["SetupTitleVersioned"]);
            Assert.Equal("Phiên bản %1, build ngày %2", custom["WelcomeVersionLine"]);
            Assert.Equal("Đang cài: %1, sẽ nâng lên %2", custom["WelcomeUpgradeLine"]);
            Assert.Equal("Đã cài [name/ver]", IslSection("Messages")["FinishedHeadingLabel"]);
            // [name/ver] = AppVerName = "AIchatREVIT <số phiên bản>".
            Assert.Equal("AIchatREVIT {#AppVersion}", Directives(Section(Iss, "Setup"))["AppVerName"]);
            Assert.Equal("{#AppVersion}", Directives(Section(Iss, "Setup"))["AppVersion"]);

            // Cài im lặng không bị ảnh hưởng: không có trang hay hộp thoại mới, chỉ đổi chữ và ghi log.
            Assert.DoesNotContain("MsgBox(CustomMessage('SetupTitleVersioned')", code);
            string installerTest = File.ReadAllText(RepoLayout.PathOf("tests", "AIchatREVIT.InstallerTest", "test-installer.ps1"));
            Assert.Contains("Test-LogVersion", installerTest);
            Assert.Contains("'/DBuildDate=", installerTest);
        }

        [Fact]
        public void ClaudeCodeSearch_LooksWhereTheAddinLooks()
        {
            // Cùng các chỗ như src/AIchatREVIT.Agent/ClaudeCode/ClaudeLocator.cs (đổi bên đó thì đổi cả bộ cài).
            string code = Section(Iss, "Code");
            Assert.Contains("GetEnv('" + ClaudeLocator.OverrideVariable + "')", code);
            Assert.Contains("'.local\\bin\\claude.exe'", code);
            Assert.Contains("node_modules\\@anthropic-ai\\claude-code\\bin\\claude.exe", code);
            Assert.Contains("'Microsoft\\WinGet\\Links\\claude.exe'", code);
            Assert.Contains("'WindowsApps'", code);
            Assert.Contains("'\\claude.cmd'", code);
            Assert.Contains("RegQueryStringValue(HKCU, 'Environment', 'Path'", code);
            Assert.Contains("ClaudeInPath(GetEnv('PATH'))", code);

            // Trang Claude Code chỉ mở link khi khách bấm; không tải, không chạy gì ngầm, không đóng gói Claude Code.
            Assert.Contains("ShellExecAsOriginalUser('open', CustomMessage('ClaudeGuideUrl')", code);
            Assert.Single(Regex.Matches(code, @"ShellExec").Cast<Match>());

            // Lệnh cài và link hướng dẫn giống hệt câu khung chat hiện (AgentTexts.InstallHint).
            Dictionary<string, string> custom = IslSection("CustomMessages");
            Assert.Equal("irm https://claude.ai/install.ps1 | iex", custom["ClaudeInstallCommand"]);
            Assert.Contains("`" + custom["ClaudeInstallCommand"] + "`", AgentTexts.InstallHint);
            Assert.Contains(custom["ClaudeGuideUrl"], AgentTexts.InstallHint);
        }

        [Fact]
        public void Vietnamese_IsComplete_AndEveryCustomMessageExists()
        {
            Dictionary<string, string> options = IslSection("LangOptions");
            Assert.Equal("$042A", options["LanguageID"]);
            Assert.Equal("1258", options["LanguageCodePage"]);

            Dictionary<string, string> messages = IslSection("Messages");
            // Các nút và trang khách chắc chắn thấy. Danh sách đầy đủ được build.ps1 so với Default.isl của Inno Setup trên CI.
            foreach (string key in new[]
            {
                "ButtonBack", "ButtonNext", "ButtonInstall", "ButtonOK", "ButtonCancel", "ButtonYes", "ButtonNo", "ButtonFinish",
                "ExitSetupTitle", "ExitSetupMessage", "WelcomeLabel1", "WelcomeLabel2", "WizardReady", "ReadyLabel1", "ReadyLabel2a",
                "WizardPreparing", "PreparingDesc", "CannotContinue", "WizardInstalling", "InstallingLabel", "FinishedHeadingLabel",
                "FinishedLabelNoIcons", "ClickFinish", "WizardInfoAfter", "InfoAfterLabel", "InfoAfterClickLabel", "SetupAborted",
                "ConfirmUninstall", "UninstallStatusLabel", "UninstalledAll", "UninstalledMost", "WizardUninstalling",
                "StatusUninstalling", "SetupAppTitle", "SetupWindowTitle", "UninstallAppTitle", "UninstallAppFullTitle",
            })
            {
                Assert.True(messages.ContainsKey(key), "Vietnamese.isl thiếu " + key);
            }

            Assert.True(messages.Count >= 250, "Vietnamese.isl chỉ có " + messages.Count + " câu");
            var mayBeEmpty = new HashSet<string> { "HelpTextNote", "BeveledLabel", "AboutSetupNote", "TranslatorNote" };
            Assert.All(messages.Where(m => !mayBeEmpty.Contains(m.Key)), m => Assert.False(string.IsNullOrWhiteSpace(m.Value), m.Key + " rỗng"));

            Dictionary<string, string> custom = IslSection("CustomMessages");
            string[] used = Regex.Matches(Section(Iss, "Code"), @"CustomMessage\('(\w+)'\)").Cast<Match>().Select(m => m.Groups[1].Value).Distinct().ToArray();
            Assert.NotEmpty(used);
            Assert.All(used, key => Assert.True(custom.ContainsKey(key), "Vietnamese.isl [CustomMessages] thiếu " + key));
        }

        [Fact]
        public void Texts_FollowTheNamingRule()
        {
            // Mục 2.2 của kế hoạch: tên sản phẩm không dùng tên Claude / Anthropic; câu mô tả (15/12/2026): "Để dùng AIchatREVIT, máy cần cài Claude Code và đăng nhập tài khoản Claude trả phí."
            Dictionary<string, string> setup = Directives(Section(Iss, "Setup"));
            foreach (string key in new[] { "AppName", "AppPublisher", "UninstallDisplayName", "VersionInfoProductName" })
            {
                Assert.Equal("AIchatREVIT", setup[key]);
            }

            string guide = ReadText("installer", "HuongDan.txt");
            Assert.Contains("Để dùng AIchatREVIT, máy cần cài Claude Code và đăng nhập tài khoản Claude trả phí.", guide);
            Assert.Contains("Claude và Claude Code là nhãn hiệu của Anthropic", guide);
            Assert.Contains("irm https://claude.ai/install.ps1 | iex", guide);
            Assert.Contains("Để dùng AIchatREVIT, máy cần cài Claude Code và đăng nhập tài khoản Claude trả phí.", IslSection("CustomMessages")["ClaudePageText"]);
            Assert.Equal("HuongDan.txt", setup["InfoAfterFile"]);

            // Trang hướng dẫn "một màn hình": không quá 30 dòng.
            Assert.True(guide.Split('\n').Length <= 30, "HuongDan.txt dài quá một màn hình");
        }

        [Fact]
        public void Guide_MentionsTheFirstRunScreenAndSkills_WithTheButtonTextOfTheChatPane()
        {
            // Bước gộp: trang hướng dẫn sau khi cài nói về màn hình giới thiệu lần chạy đầu (giai đoạn 4, sửa 15/12/2026) và Skill vẽ (giai đoạn 5), dùng
            // đúng chữ trên nút của khung chat (đổi chữ nút mà quên trang này thì test đỏ).
            string guide = ReadText("installer", "HuongDan.txt");
            Assert.Contains("\"" + AIchatREVIT.Chat.Safety.FirstRunTexts.IntroAccept + "\"", guide);
            Assert.DoesNotContain("chưa gửi được tin nhắn", guide); // 15/12/2026: bỏ màn hình đồng ý dữ liệu
            Assert.Contains("Skill vẽ", guide);
            Assert.Contains("(nhãn " + AIchatREVIT.Skills.SkillLabel.Default + ")", guide);
            Assert.Contains("(nhãn " + AIchatREVIT.Skills.SkillLabel.You + ")", guide);
            Assert.Contains("gõ / ở ô nhập", guide);
            Assert.Contains("gõ / ở ô nhập", AIchatREVIT.Chat.SkillTexts.PanelIntro);
            Assert.Contains("không xóa skill vẽ bạn tự thêm hay tự tạo", guide);
        }

        [Fact]
        public void Installer_IsSignedOnlyWhenBuildScriptPassesASignTool()
        {
            // Đợt nâng cấp N9: ký số tuỳ chọn. SignTool chỉ có trong khối #ifdef SignToolName (build.ps1 định nghĩa khi có
            // chứng thư); không có thì ISCC biên dịch như cũ, chưa ký. File .iss không bao giờ chứa đường dẫn, mật khẩu hay
            // lệnh signtool của chứng thư.
            string code = StripComments(Iss);
            Assert.Contains("#ifdef SignToolName\nSignTool={#SignToolName}\nSignedUninstaller=yes\n#endif", code);
            Assert.Single(Regex.Matches(code, @"^SignTool=", RegexOptions.Multiline));
            Assert.DoesNotContain(".pfx", Iss, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("signtool.exe", Iss, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("AICHAT_SIGN", Iss, StringComparison.Ordinal);
            Assert.DoesNotContain("/p ", code, StringComparison.Ordinal);
            Assert.Contains("#ifdef SignToolName", Section(Iss, "Setup"));
        }

        [Fact]
        public void BuildScript_SignsOnlyWithACertificate_AndOtherwiseSaysNotSigned()
        {
            string build = File.ReadAllText(RepoLayout.PathOf("build.ps1")).Replace("\r\n", "\n");

            // Có chứng thư hay không chỉ xét bằng biến môi trường; không có thì in "NOT SIGNED" và chạy như cũ.
            Assert.Contains("function Test-SigningConfigured", build);
            Assert.Contains("$env:AICHAT_SIGN_PFX", build);
            Assert.Contains("$env:AICHAT_SIGN_CERT_SHA1", build);
            Assert.Contains("NOT SIGNED (chua ky): no certificate configured", build);
            Assert.Contains("NOT SIGNED (chua ky): the installer has no digital signature.", build);

            // build.ps1 không bao giờ cầm mật khẩu, không tự gọi signtool.exe: chỉ installer/sign.ps1 làm việc đó.
            Assert.DoesNotContain("$env:AICHAT_SIGN_PFX_PASSWORD", build, StringComparison.Ordinal);
            Assert.DoesNotContain("signtool.exe", build, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("/p ", build, StringComparison.Ordinal);

            // Thứ tự: kiểm out/ → ký DLL của add-in (chỉ khi có chứng thư) → kiểm gói → ISCC (truyền SignTool chỉ khi có).
            int checkOut = build.IndexOf("Write-Host '== 4. Check out/ for Autodesk files'", StringComparison.Ordinal);
            int signStep = build.IndexOf("Write-Host '== 4b. Code signing (optional)'", StringComparison.Ordinal);
            int signDlls = build.IndexOf("& $signScript @dlls", StringComparison.Ordinal);
            int checkPackage = build.IndexOf("& (Join-Path $root 'installer/check-package.ps1')", StringComparison.Ordinal);
            int compile = build.IndexOf("& $isccPath @isccArguments", StringComparison.Ordinal);
            Assert.True(checkOut > 0 && signStep > checkOut && signDlls > signStep && checkPackage > signDlls && compile > checkPackage,
                "thứ tự phải là: kiểm out/, ký DLL, kiểm gói, ISCC");
            Assert.Contains("-Filter 'AIchatREVIT*.dll'", build); // chỉ ký file của chính dự án, không ký thư viện của bên khác

            string signBranch = build.Substring(build.IndexOf("        if ($signing) {\n            # Inno Setup signs", StringComparison.Ordinal));
            signBranch = signBranch.Substring(0, signBranch.IndexOf("\n        }\n", StringComparison.Ordinal));
            Assert.Contains("$isccArguments.Add('/DSignToolName=aichatrevit')", signBranch);
            Assert.Contains("$isccArguments.Add('/Saichatrevit=' + $signCommand)", signBranch);
            Assert.Single(Regex.Matches(build, "/DSignToolName="));
            Assert.Single(Regex.Matches(build, "/Saichatrevit="));
            // $q và $f là chữ của Inno Setup: phải nằm trong nháy đơn để PowerShell không thay.
            Assert.Contains("$signCommand = '$q' + $shell + '$q -NoProfile -NonInteractive -ExecutionPolicy Bypass -File $q' + $signScriptPath + '$q $f'", build);
            // Dấu $ trong đường dẫn (thư mục repo, PowerShell) phải viết $$, nếu không Inno Setup đọc nhầm thành $q / $f / $p.
            Assert.Contains("$shell = [System.Diagnostics.Process]::GetCurrentProcess().MainModule.FileName.Replace('$', '$$')", signBranch);
            Assert.Contains("$signScriptPath = (Join-Path $root 'installer\\sign.ps1').Replace('$', '$$')", signBranch);

            // Có chứng thư mà file cài ra không có chữ ký thì báo lỗi, không lặng lẽ cho qua.
            Assert.Contains("The installer is not signed although a certificate is configured", build);
            // Đóng gói lại không build (chủ dự án cắm USB token rồi chỉ ký và đóng gói lại; CI thử ký bằng chứng thư tự ký).
            Assert.Contains("[switch]$PackageOnly", build);
            Assert.Contains("if (-not $SkipTests -and -not $PackageOnly)", build);
        }

        [Fact]
        public void SignScript_ReadsTheCertificateOnlyFromTheEnvironment_AndNeverPrintsThePassword()
        {
            string sign = File.ReadAllText(RepoLayout.PathOf("installer", "sign.ps1")).Replace("\r\n", "\n");
            string body = sign.Substring(sign.IndexOf("#>", StringComparison.Ordinal));

            // Tham số duy nhất là danh sách file; chứng thư và mật khẩu chỉ đến từ biến môi trường.
            string param = body.Substring(body.IndexOf("param(", StringComparison.Ordinal));
            param = param.Substring(0, param.IndexOf("\n)", StringComparison.Ordinal));
            Assert.Single(Regex.Matches(param, @"\$\w+").Cast<Match>().Select(m => m.Value).Where(v => v != "$true").Distinct());
            Assert.Contains("[string[]]$Files", param);

            // Mật khẩu chỉ được đọc một lần vào $password, rồi chỉ dùng ở: điều kiện, kiểm PowerShell cũ, đưa cho signtool, và
            // che chữ trong lời signtool in ra (bước test N9).
            string[] code = body.Split('\n').Where(l => !l.TrimStart().StartsWith("#", StringComparison.Ordinal)).ToArray();
            Assert.Equal(new[] { "$password = \"$env:AICHAT_SIGN_PFX_PASSWORD\"" },
                code.Where(l => l.Contains("AICHAT_SIGN_PFX_PASSWORD") && !l.Contains("throw '")).Select(l => l.Trim()).ToArray());
            Assert.Equal(new[]
            {
                "$password = \"$env:AICHAT_SIGN_PFX_PASSWORD\"",
                "if ($password) {",
                "if ($legacyPassing -and ($password.Contains('\"') -or ($password -match '\\s' -and $password.EndsWith('\\')))) {",
                "$arguments.Add('/p'); $arguments.Add($password)",
                "if ($password) { $text = $text.Replace($password, '***') }",
            }, code.Where(l => l.Contains("$password")).Select(l => l.Trim()).ToArray());
            foreach (string line in body.Split('\n').Where(l => l.Contains("Write-Host") || l.Contains("Write-Output") || l.Contains("Out-File") || l.Contains("Set-Content") || l.Contains("throw")))
            {
                Assert.DoesNotContain("$arguments", line);
                Assert.DoesNotContain("$password", line);
                Assert.DoesNotContain("$env:AICHAT_SIGN_PFX_PASSWORD", line);
            }

            // Windows PowerShell 5.1 dừng script ở dòng stderr đầu tiên của signtool khi ErrorActionPreference là Stop (trước khi
            // che mật khẩu, trước khi đọc mã thoát): lúc gọi signtool phải là Continue, rồi trả lại Stop.
            int call = body.IndexOf("$output = & $signtool @arguments 2>&1", StringComparison.Ordinal);
            Assert.True(call > 0, "thiếu lời gọi signtool");
            Assert.EndsWith("$ErrorActionPreference = 'Continue'\n", body.Substring(0, call));
            Assert.StartsWith("$output = & $signtool @arguments 2>&1\n$code = $LASTEXITCODE\n$ErrorActionPreference = 'Stop'\n", body.Substring(call));

            Assert.DoesNotContain("Write-Output", body);
            Assert.DoesNotContain("Set-PSDebug", body);
            Assert.DoesNotContain("Start-Transcript", body);

            // SHA-256 và dấu thời gian RFC 3161 (chữ ký còn giá trị sau khi chứng thư hết hạn); "none" chỉ để thử.
            foreach (string expected in new[] { "$arguments.Add('/fd'); $arguments.Add('SHA256')", "$arguments.Add('/tr'); $arguments.Add($timestamp)", "$arguments.Add('/td'); $arguments.Add('SHA256')", "$timestamp -eq 'none'", "Windows Kits\\10\\bin", "Get-AuthenticodeSignature", "exit 0" })
            {
                Assert.Contains(expected, body);
            }

            Assert.Contains("Set only one of AICHAT_SIGN_PFX and AICHAT_SIGN_CERT_SHA1.", body);
            Assert.Contains("$sha1 -notmatch '^[0-9A-Fa-f]{40}$'", body);
        }

        [Fact]
        public void SignScript_ChecksEveryInputBeforeSigning_AndNeverPrintsThePassword()
        {
            // Bước test N9: chạy thật installer/sign.ps1 (không cần chứng thư, không ký gì). Mọi giá trị sai phải được báo rõ
            // trước khi tìm signtool.exe; giá trị đúng thì đi tới bước cuối: "Signing needs Windows" (Linux, Mac) hoặc
            // AICHAT_SIGNTOOL trỏ tới file không có (Windows, test đặt cố ý để không bao giờ gọi signtool.exe thật).
            string? shell = FindPowerShell();
            if (shell == null)
            {
                return; // máy không có PowerShell (vd máy Mac); CI Windows và máy cloud Linux chạy phần này
            }

            const string Password = "Mk1 $x;y&z 'p' secret-n9-test";
            string root = Path.Combine(Path.GetTempPath(), "aichat-sign-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                string odd = Path.Combine(root, "thu ky 'a' $b;c");
                string file = Touch(odd, "AIchatREVIT.Addin.dll");
                string pfx = Touch(odd, "chung thu.pfx");
                string sha1 = new string('A', 40);
                const string Valid = "<valid>";

                var cases = new List<(string What, Dictionary<string, string> Env, string[] Files, string Expected)>
                {
                    ("không có chứng thư", new Dictionary<string, string>(), new[] { file }, "No certificate"),
                    ("chỉ có mật khẩu", new Dictionary<string, string> { ["AICHAT_SIGN_PFX_PASSWORD"] = Password }, new[] { file }, "No certificate"),
                    ("cả hai cách", new Dictionary<string, string> { ["AICHAT_SIGN_PFX"] = pfx, ["AICHAT_SIGN_CERT_SHA1"] = sha1 }, new[] { file }, "Set only one"),
                    ("đường dẫn .pfx chỉ có dấu cách coi như trống, giống build.ps1", new Dictionary<string, string> { ["AICHAT_SIGN_PFX"] = "   ", ["AICHAT_SIGN_CERT_SHA1"] = sha1 }, new[] { file }, Valid),
                    ("dấu vân tay có dấu cách ở hai đầu", new Dictionary<string, string> { ["AICHAT_SIGN_CERT_SHA1"] = " " + sha1 + " " }, new[] { file }, Valid),
                    (".pfx không có", new Dictionary<string, string> { ["AICHAT_SIGN_PFX"] = Path.Combine(odd, "khong-co.pfx"), ["AICHAT_SIGN_PFX_PASSWORD"] = Password }, new[] { file }, "AICHAT_SIGN_PFX does not point to a file."),
                    ("dấu vân tay có dấu cách ở giữa", new Dictionary<string, string> { ["AICHAT_SIGN_CERT_SHA1"] = "AA BB" + new string('A', 36) }, new[] { file }, "must be 40 hexadecimal"),
                    ("dấu vân tay ngắn", new Dictionary<string, string> { ["AICHAT_SIGN_CERT_SHA1"] = "ABC" }, new[] { file }, "must be 40 hexadecimal"),
                    ("URL dấu thời gian có dấu cách", new Dictionary<string, string> { ["AICHAT_SIGN_PFX"] = pfx, ["AICHAT_SIGN_PFX_PASSWORD"] = Password, ["AICHAT_SIGN_TIMESTAMP_URL"] = "http://a b" }, new[] { file }, "must be an http(s) URL or none"),
                    ("URL dấu thời gian có nháy kép", new Dictionary<string, string> { ["AICHAT_SIGN_PFX"] = pfx, ["AICHAT_SIGN_TIMESTAMP_URL"] = "http://a\"/p" }, new[] { file }, "must be an http(s) URL or none"),
                    ("URL dấu thời gian không phải http", new Dictionary<string, string> { ["AICHAT_SIGN_PFX"] = pfx, ["AICHAT_SIGN_TIMESTAMP_URL"] = "ftp://ts.example" }, new[] { file }, "must be an http(s) URL or none"),
                    ("file cần ký không có", new Dictionary<string, string> { ["AICHAT_SIGN_PFX"] = pfx, ["AICHAT_SIGN_PFX_PASSWORD"] = Password }, new[] { Path.Combine(odd, "khong-co.dll") }, "khong-co.dll"),
                    ("file Revit API", new Dictionary<string, string> { ["AICHAT_SIGN_PFX"] = pfx }, new[] { file, Touch(odd, "RevitAPI.dll") }, "Refusing to sign a file of another vendor: RevitAPI.dll"),
                    ("file Autodesk", new Dictionary<string, string> { ["AICHAT_SIGN_PFX"] = pfx }, new[] { Touch(odd, "AdWindows.dll") }, "Refusing to sign a file of another vendor"),
                    ("file Claude Code", new Dictionary<string, string> { ["AICHAT_SIGN_CERT_SHA1"] = sha1 }, new[] { Touch(odd, "claude.exe") }, "Refusing to sign a file of another vendor: claude.exe"),
                    (".pfx và mật khẩu có ký tự lạ, thư mục có dấu cách, nháy đơn, $ và ;", new Dictionary<string, string> { ["AICHAT_SIGN_PFX"] = pfx, ["AICHAT_SIGN_PFX_PASSWORD"] = Password }, new[] { file }, Valid),
                    ("không lấy dấu thời gian (chỉ để thử)", new Dictionary<string, string> { ["AICHAT_SIGN_PFX"] = pfx, ["AICHAT_SIGN_PFX_PASSWORD"] = Password, ["AICHAT_SIGN_TIMESTAMP_URL"] = "none" }, new[] { file }, Valid),
                };

                foreach (var c in cases)
                {
                    c.Env["AICHAT_SIGNTOOL"] = Path.Combine(root, "khong-co-signtool.exe");
                    int exitCode = RunSignScript(shell, c.Env, c.Files, out string output);
                    string flat = Regex.Replace(output, @"\s+", " ");
                    Assert.True(exitCode != 0, "sign.ps1 (" + c.What + ") phải dừng với lỗi\n" + output);
                    Assert.DoesNotContain(Password, output, StringComparison.Ordinal);
                    Assert.DoesNotContain("secret-n9-test", output, StringComparison.Ordinal);
                    if (c.Expected == Valid)
                    {
                        Assert.True(flat.Contains("Signing needs Windows") || flat.Contains("AICHAT_SIGNTOOL does not point to a file"),
                            "sign.ps1 (" + c.What + ") phải nhận các giá trị này và chỉ dừng ở bước tìm signtool\n" + output);
                    }
                    else
                    {
                        Assert.True(flat.Contains(c.Expected), "sign.ps1 (" + c.What + ") phải báo \"" + c.Expected + "\"\n" + output);
                        Assert.DoesNotContain("Signing needs Windows", flat);
                        Assert.DoesNotContain("AICHAT_SIGNTOOL does not point", flat);
                    }
                }
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }
        }

        [Fact]
        public void BuildScript_SigningIsOnOnlyWhenACertificateVariableHasAValue()
        {
            // Bước test N9: chạy thật hàm Test-SigningConfigured của build.ps1. Biến trống hay chỉ có dấu cách, hay chỉ có mật
            // khẩu: không ký ("NOT SIGNED", build như cũ). Có đường dẫn .pfx hoặc dấu vân tay: ký.
            string? shell = FindPowerShell();
            if (shell == null)
            {
                return;
            }

            string build = File.ReadAllText(RepoLayout.PathOf("build.ps1")).Replace("\r\n", "\n");
            Match function = Regex.Match(build, @"^function Test-SigningConfigured \{\n.*?\n\}\n", RegexOptions.Multiline | RegexOptions.Singleline);
            Assert.True(function.Success, "build.ps1 thiếu hàm Test-SigningConfigured");
            string root = Path.Combine(Path.GetTempPath(), "aichat-signcfg-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                string script = Path.Combine(root, "kiem.ps1");
                Directory.CreateDirectory(root);
                File.WriteAllText(script, "$ErrorActionPreference = 'Stop'\nSet-StrictMode -Version Latest\n" + function.Value + "Write-Host \"configured=$(Test-SigningConfigured)\"\n");
                foreach ((Dictionary<string, string> env, bool expected) in new[]
                {
                    (new Dictionary<string, string>(), false),
                    (new Dictionary<string, string> { ["AICHAT_SIGN_PFX"] = "  ", ["AICHAT_SIGN_CERT_SHA1"] = " " }, false),
                    (new Dictionary<string, string> { ["AICHAT_SIGN_PFX_PASSWORD"] = "mat khau" }, false),
                    (new Dictionary<string, string> { ["AICHAT_SIGN_TIMESTAMP_URL"] = "http://ts.example", ["AICHAT_SIGNTOOL"] = "x" }, false),
                    (new Dictionary<string, string> { ["AICHAT_SIGN_PFX"] = "C:\\x\\a.pfx" }, true),
                    (new Dictionary<string, string> { ["AICHAT_SIGN_CERT_SHA1"] = new string('A', 40) }, true),
                })
                {
                    int exitCode = RunPowerShellFile(shell, script, new string[0], env, out string output);
                    Assert.True(exitCode == 0, output);
                    Assert.Contains("configured=" + (expected ? "True" : "False"), output);
                }
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }
        }

        private static int RunSignScript(string shell, Dictionary<string, string> environment, string[] files, out string output) =>
            RunPowerShellFile(shell, RepoLayout.PathOf("installer", "sign.ps1"), files, environment, out output);

        private static int RunPowerShellFile(string shell, string script, string[] files, Dictionary<string, string> environment, out string output)
        {
            // Đường dẫn trong test không có nháy kép hay dấu \ ở cuối, nên chỉ cần bọc nháy kép (net48 không có ArgumentList).
            string arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "
                + string.Join(" ", new[] { script }.Concat(files).Select(a => "\"" + a + "\""));
            var start = new ProcessStartInfo(shell, arguments)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };

            // Không lấy gì của môi trường đang chạy test (CI có thể có biến ký số thật), chỉ các biến của từng trường hợp.
            foreach (string name in start.Environment.Keys.Where(k => k.StartsWith("AICHAT_", StringComparison.OrdinalIgnoreCase)).ToArray())
            {
                start.Environment.Remove(name);
            }

            foreach (KeyValuePair<string, string> pair in environment)
            {
                start.Environment[pair.Key] = pair.Value;
            }

            using (Process process = Process.Start(start)!)
            {
                System.Threading.Tasks.Task<string> error = process.StandardError.ReadToEndAsync();
                output = process.StandardOutput.ReadToEnd() + error.Result;
                Assert.True(process.WaitForExit(120000), Path.GetFileName(script) + " chạy quá lâu");
                return process.ExitCode;
            }
        }

        [Fact]
        public void Ci_SignsOnlyWithTheRepoSecret_AndDeletesTheTemporaryCertificate()
        {
            string workflow = File.ReadAllText(RepoLayout.PathOf(".github", "workflows", "ci.yml")).Replace("\r\n", "\n");

            // Secret chỉ được đọc qua biến môi trường của bước, không bao giờ viết thẳng vào lệnh.
            string[] secretLines = workflow.Split('\n').Where(l => l.Contains("secrets.")).Select(l => l.Trim()).ToArray();
            Assert.Equal(new[]
            {
                "SIGN_PFX_BASE64: ${{ secrets.AICHAT_SIGN_PFX_BASE64 }}",
                "AICHAT_SIGN_PFX_PASSWORD: ${{ secrets.AICHAT_SIGN_PFX_PASSWORD }}",
                // 26/12/2026 (hai nhánh): bước build bản chính thức của main, và chỉ bước đó, nhận link web app và khoá công khai.
                "AICHAT_WEBAPP_URL: ${{ secrets.AICHAT_WEBAPP_URL }}",
                "AICHAT_PUBLIC_KEY: ${{ secrets.AICHAT_PUBLIC_KEY }}",
                "AICHAT_SIGN_PFX_PASSWORD: ${{ secrets.AICHAT_SIGN_PFX_PASSWORD }}",
                "SIGN_SECRET_SET: ${{ secrets.AICHAT_SIGN_PFX_BASE64 != '' }}",
            }, secretLines);

            string prepare = Step(workflow, "Chuẩn bị chứng thư ký số (chỉ khi có secret)");
            Assert.Contains("if (-not $env:SIGN_PFX_BASE64) {", prepare);
            Assert.Contains("NOT SIGNED (chua ky)", prepare);
            Assert.Contains("exit 0", prepare);
            Assert.Contains("Join-Path $env:RUNNER_TEMP", prepare);
            Assert.Contains("\"AICHAT_SIGN_PFX=$pfx\" | Out-File -FilePath $env:GITHUB_ENV", prepare);
            foreach (string line in prepare.Split('\n').Where(l => l.Contains("Write-Host") || l.Contains("throw")))
            {
                Assert.DoesNotContain("$env:SIGN_PFX_BASE64", line);
                Assert.DoesNotContain("$bytes", line);
            }

            string build = Step(workflow, "Build bốn đời Revit, đóng gói bộ cài (test ở ba job riêng)");
            Assert.Contains("AICHAT_SIGN_PFX_PASSWORD: ${{ secrets.AICHAT_SIGN_PFX_PASSWORD }}", build);
            Assert.Contains("run: ./build.ps1 -Configuration Release -RequireInstaller", build);

            // Xoá file .pfx tạm ngay sau bước build, kể cả khi build lỗi.
            string cleanup = Step(workflow, "Xoá chứng thư ký số tạm");
            Assert.Contains("if: always()", cleanup);
            Assert.Contains("Remove-Item -LiteralPath (Split-Path -Parent $env:AICHAT_SIGN_PFX) -Recurse -Force", cleanup);
            Assert.Contains("'AICHAT_SIGN_PFX=' | Out-File -FilePath $env:GITHUB_ENV", cleanup);
            int order0 = workflow.IndexOf("- name: Chuẩn bị chứng thư ký số", StringComparison.Ordinal);
            int order1 = workflow.IndexOf("- name: Build bốn đời Revit", StringComparison.Ordinal);
            int order2 = workflow.IndexOf("- name: Xoá chứng thư ký số tạm", StringComparison.Ordinal);
            int order3 = workflow.IndexOf("- name: Thử mở cổng 127.0.0.1", StringComparison.Ordinal);
            Assert.True(order0 < order1 && order1 < order2 && order2 < order3, "chuẩn bị → build → xoá ngay, trước các bước khác");

            // Thử ký bằng chứng thư tự ký sinh lúc chạy: bước cuối (sau khi đã lưu file cài và bản build), không gửi gì ra
            // ngoài (không lấy dấu thời gian), che mật khẩu, kiểm log không lộ mật khẩu, xoá chứng thư.
            string test = Step(workflow, "Thử bước ký bằng chứng thư tự ký (sinh lúc chạy, không lưu)");
            // Chỉ xét job "build": job "test" chạy trên máy khác, không đụng out/ của máy này.
            string buildJob = workflow.Substring(0, workflow.IndexOf("\n  test:\n", StringComparison.Ordinal));
            Assert.True(buildJob.IndexOf("- name: Thử bước ký bằng chứng thư tự ký", StringComparison.Ordinal) > buildJob.LastIndexOf("uses: actions/upload-artifact@v4", StringComparison.Ordinal),
                "bước thử ký phải nằm sau mọi bước lưu artifact (nó ghi đè out/ bằng bản ký thử)");
            foreach (string expected in new[]
            {
                "if: success()", "New-SelfSignedCertificate -Type CodeSigningCert", "foreach ($secret in @($password, $password51, $wrongPassword)) { Write-Host \"::add-mask::$secret\" }",
                "$env:AICHAT_SIGN_TIMESTAMP_URL = 'none'", "./build.ps1 -Configuration Release -PackageOnly -RequireInstaller",
                "if ($text.Contains($password)) { throw", "if ($env:SIGN_SECRET_SET -ne 'true') {", "'NotSigned'",
                "Remove-Item -LiteralPath ('Cert:\\CurrentUser\\My\\' + $cert.Thumbprint)", "Remove-Item -LiteralPath $work -Recurse -Force", "finally {",
            })
            {
                Assert.Contains(expected, test);
            }

            // Bước test N9: mật khẩu có ký tự lạ; sai mật khẩu thì không ký; Windows PowerShell 5.1 ký được và từ chối rõ mật khẩu
            // có nháy kép; mọi lời in ra của sign.ps1 không chứa mật khẩu nào; thư mục có tên lạ.
            foreach (string expected in new[]
            {
                "$password = 'Aa1 \"q\" $x;y&z ' + [guid]::NewGuid().ToString('N')",
                "if ($result.Text.Contains($leaked)) { throw",
                "if ($wrong.Code -eq 0) { throw",
                "if ((Get-Thumbprint $copyWrong) -eq $cert.Thumbprint) { throw",
                "$winps = Join-Path $env:SystemRoot 'System32\\WindowsPowerShell\\v1.0\\powershell.exe'",
                "$signed51 = Invoke-SignScript $winps $copy51 $pfx51 $password51",
                "if ((Get-Thumbprint $copy51) -ne $cert.Thumbprint) { throw",
                "$odd = Join-Path $work 'thu ky ''a'' $b;c'",
                "== SIGNTEST edge cases:",
            })
            {
                Assert.Contains(expected, test);
            }

            Assert.DoesNotContain("continue-on-error", test);
            // Liệt kê DLL theo từng đời: Get-ChildItem với ký tự đại diện ở thư mục giữa kèm -Filter không trả file nào
            // trên Windows (lần chạy CI đầu của N9), làm phần kiểm "chưa ký" qua mà không kiểm gì.
            Assert.DoesNotContain("out/Revit*/", test);
            Assert.Contains("if ($dlls.Count -lt 1) { throw", test);

            // Không có bước phát hành; các bước thử cài giữ nguyên.
            foreach (string forbidden in new[] { "gh release", "action-gh-release", "create-release", "softprops", "release:", "tags:" })
            {
                Assert.DoesNotContain(forbidden, workflow, StringComparison.OrdinalIgnoreCase);
            }
        }

        /// <summary>Nội dung một bước của ci.yml (từ dòng <c>- name:</c> tới bước kế tiếp).</summary>
        private static string Step(string workflow, string name)
        {
            string marker = "- name: " + name + "\n";
            int start = workflow.IndexOf(marker, StringComparison.Ordinal);
            Assert.True(start > 0, "ci.yml thiếu bước " + name);
            int next = workflow.IndexOf("\n      - name:", start + marker.Length, StringComparison.Ordinal);
            return next > 0 ? workflow.Substring(start, next - start) : workflow.Substring(start);
        }

        [Fact]
        public void BuildScript_ChecksPackage_BeforeCompilingInstaller()
        {
            string build = File.ReadAllText(RepoLayout.PathOf("build.ps1"));
            int check = build.IndexOf("& (Join-Path $root 'installer/check-package.ps1')", StringComparison.Ordinal);
            int compile = build.IndexOf("& $isccPath", StringComparison.Ordinal);
            Assert.True(check > 0, "build.ps1 phải gọi installer/check-package.ps1");
            Assert.True(compile > check, "build.ps1 phải kiểm gói trước khi gọi ISCC");
            Assert.Contains("[switch]$RequireInstaller", build);
            Assert.Contains("'Inno Setup 6'", build);
            Assert.Contains("Default.isl", build);

            // Thư mục cài của Inno Setup được tìm trước PATH: trên PATH có thể chỉ có bản chuyển tiếp của Chocolatey (như máy
            // CI), cạnh đó không có Default.isl nên bước so chữ tiếng Việt bị bỏ qua mà không ai biết (lỗi tìm ở bước test
            // giai đoạn 6). Trên CI (-RequireInstaller) thiếu Default.isl là lỗi, không chỉ cảnh báo.
            string find = build.Substring(build.IndexOf("function Find-Iscc", StringComparison.Ordinal));
            find = find.Substring(0, find.IndexOf("\n}", StringComparison.Ordinal));
            Assert.True(find.IndexOf("'Inno Setup 6'", StringComparison.Ordinal) < find.IndexOf("Get-Command 'ISCC.exe'", StringComparison.Ordinal),
                "Find-Iscc phải xét thư mục cài của Inno Setup trước PATH");
            Assert.Matches(@"elseif \(\$RequireInstaller\) \{\s*throw ""\$defaultIsl not found", build);

            string workflow = File.ReadAllText(RepoLayout.PathOf(".github", "workflows", "ci.yml"));
            Assert.Contains("./build.ps1 -Configuration Release -RequireInstaller", workflow);
            Assert.Contains("name: AIchatREVIT-${{ github.ref == 'refs/heads/main' && 'ChinhThuc' || 'Setup' }}-${{ github.sha }}", workflow);
            Assert.Contains("path: out/installer/*.exe", workflow);
            Assert.Contains("choco install innosetup --version=6.7.1", workflow);
            Assert.Contains("test-installer.ps1", workflow);
            Assert.Contains("-RunOnGitHubRunner", workflow);
        }

        [Fact]
        public void InstallerTestScript_OnlyRunsWhenAskedOnGitHubHostedRunner()
        {
            string script = File.ReadAllText(RepoLayout.PathOf("tests", "AIchatREVIT.InstallerTest", "test-installer.ps1"));
            Assert.Contains("[switch]$RunOnGitHubRunner", script);
            Assert.Contains("$env:GITHUB_ACTIONS -ne 'true'", script);
            Assert.Contains("$env:RUNNER_ENVIRONMENT -ne 'github-hosted'", script);
            Assert.Contains("WindowsBuiltInRole]::Administrator", script);

            int guard = script.IndexOf("if ($null -ne $refusal)", StringComparison.Ordinal);
            Assert.True(guard > 0, "thiếu đoạn chặn");
            foreach (string action in new[] { "Start-Process", "'/add'", "Copy-Item", "New-Item -ItemType Directory -Force -Path $fakeRevitDir", "Remove-Item" })
            {
                int position = script.IndexOf(action, StringComparison.Ordinal);
                Assert.True(position > guard, action + " phải nằm sau đoạn chặn");
            }

            Assert.Contains("if ($userCreated)", script);
            Assert.Contains("::add-mask::$password", script);
            Assert.Contains("if ($createdFakeRevit)", script);
        }

        [Fact]
        public void InstallerTestScript_ChecksSampleSkills_AndKeepsTheDataOfStages4And5()
        {
            // Bước gộp giai đoạn 4, 5, 6: thử cài thật trên CI phải kiểm skill mẫu (cài đủ, cài đè thì chép lại, gỡ thì xoá)
            // và dữ liệu add-in tự ghi (skill You / Admin, cài đặt skill, câu trả lời lần chạy đầu, nhật ký lệnh) còn nguyên
            // qua cài đè và gỡ. Tên file lấy từ chính mã add-in, đổi bên đó mà quên bộ cài thì test này đỏ.
            string script = File.ReadAllText(RepoLayout.PathOf("tests", "AIchatREVIT.InstallerTest", "test-installer.ps1"));
            foreach (string path in new[]
            {
                @"$env:APPDATA 'AIchatREVIT\" + AIchatREVIT.Skills.SkillLocations.UserFolderName + @"\",
                @"$env:APPDATA 'AIchatREVIT\" + AIchatREVIT.Skills.SkillLocations.AdminFolderName + @"\",
                @"$env:APPDATA 'AIchatREVIT\" + AIchatREVIT.Skills.SkillLocations.SettingsFileName + "'",
                @"$env:APPDATA 'AIchatREVIT\" + AIchatREVIT.Skills.SkillLocations.BackupFolderName + @"\",
                @"$env:LOCALAPPDATA 'AIchatREVIT\" + AIchatREVIT.Chat.Safety.FirstRunFileStore.FolderName + @"\" + AIchatREVIT.Chat.Safety.FirstRunFileStore.FileName + "'",
                @"$env:LOCALAPPDATA 'AIchatREVIT\logs\" + AIchatREVIT.Tools.Core.CommandLogFile.CurrentFileName + "'",
            })
            {
                Assert.Contains(path, script);
            }

            foreach (string check in new[]
            {
                "[5] unchanged: $file", "[6] unchanged: $file", "[7] unchanged: $file",
                "Test-SampleSkills $me '2024' '[5] (edited sample skill put back)'",
                "Test-SampleSkills $me '2025' '[5] (deleted sample skill put back)'",
                "sample skills removed with the add-in",
                "Test-SampleSkills $me '2027' '[7]'",
                "Test-SampleSkills $areas '2025' '[8]'",
            })
            {
                Assert.Contains(check, script);
            }

            // Skill mẫu đi theo bản build (thư mục skills cạnh file add-in), không theo danh sách viết cứng.
            Assert.Contains(@"AIchatREVIT\skills", script);
            Assert.DoesNotContain("luoi-truc-va-tang", script);
            string check2 = File.ReadAllText(RepoLayout.PathOf("installer", "check-package.ps1"));
            Assert.Contains("src/AIchatREVIT.Addin/DefaultSkills", check2);
            Assert.Contains("differs from src/AIchatREVIT.Addin/DefaultSkills", check2);
        }

        [Fact]
        public void NewScriptsAndInstallerFiles_AreAscii_AndHaveNoEmail()
        {
            foreach (string script in new[] { RepoLayout.PathOf("installer", "check-package.ps1"), RepoLayout.PathOf("installer", "sign.ps1"), RepoLayout.PathOf("tests", "AIchatREVIT.InstallerTest", "test-installer.ps1") })
            {
                byte[] bytes = File.ReadAllBytes(script);
                int index = Array.FindIndex(bytes, b => b > 0x7F);
                Assert.True(index < 0, script + " có ký tự ngoài ASCII ở byte " + index);
            }

            var email = new Regex(@"[A-Za-z0-9._%+-]+@[A-Za-z0-9-]+(\.[A-Za-z0-9-]+)*\.[A-Za-z]{2,}");
            foreach (string file in Directory.GetFiles(RepoLayout.PathOf("installer")))
            {
                Assert.DoesNotMatch(email, File.ReadAllText(file));
            }
        }

        [Fact]
        public void CheckPackage_RejectsAutodeskClaudeCodeAndExecutables_AndIgnoresOtherFolders()
        {
            string? shell = FindPowerShell();
            if (shell == null)
            {
                // Máy không có PowerShell (vd máy Mac): CI Windows và máy cloud Linux vẫn chạy phần này.
                return;
            }

            var roots = new List<string>();
            try
            {
                // Bản add-in hợp lệ, có đủ skill mẫu của giai đoạn 5 (chữ) ở mọi đời, và claude.exe trong out/_kiem-tra
                // (thư mục không được đóng gói nên không bị kiểm).
                AssertCheck(shell, NewPackage(roots), 0, "gói hợp lệ");

                foreach (string[] bad in new[]
                {
                    new[] { "Revit2024", "AIchatREVIT", "RevitAPI.dll" },
                    new[] { "Revit2025", "AIchatREVIT", "RevitAPIUI.dll" },
                    new[] { "Revit2026", "AIchatREVIT", "AdWindows.dll" },
                    new[] { "Revit2027", "AIchatREVIT", "UIFramework.dll" },
                    new[] { "Revit2027", "AIchatREVIT", "claude.exe" },
                    new[] { "Revit2025", "AIchatREVIT", "tools", "claude" },
                    new[] { "Revit2025", "AIchatREVIT", "node_modules", "@anthropic-ai", "claude-code", "cli.txt" },
                    new[] { "Revit2024", "AIchatREVIT", "skills", "x", "run.ps1" },
                    new[] { "Revit2024", "AIchatREVIT", "helper.exe" },
                    new[] { "Revit2026", "AIchatREVIT", "ky-so.pfx" },
                    new[] { "Revit2026", "AIchatREVIT", "mau.rfa" },
                    new[] { "Revit2025", "AIchatREVIT", "RevitAddInUtility.dll" },
                    new[] { "Revit2026", "AIchatREVIT", "Autodesk.Revit.Something.dll" },
                    new[] { "Revit2027", "AIchatREVIT", "Skills", "nha-pho", "scripts", "ve.py" },
                    new[] { "Revit2024", "AIchatREVIT", "Skills", "nha-pho", "chay.sh" },
                    new[] { "Revit2025", "AIchatREVIT", "Skills", "nha-pho", "mo.lnk" },
                })
                {
                    string root = NewPackage(roots);
                    Touch(root, bad);
                    AssertCheck(shell, root, 1, "phải từ chối " + string.Join("/", bad));
                }

                // Skill mẫu (bước gộp giai đoạn 4, 5, 6): thiếu ở một đời, khác bản nguồn (bản build cũ), hay thừa một skill
                // không còn trong nguồn thì bị từ chối, vì cài đè sẽ chép đúng bản đó đè lên máy khách.
                string noSkills = NewPackage(roots);
                Directory.Delete(Path.Combine(noSkills, "Revit2026", "AIchatREVIT", "skills"), true);
                AssertCheck(shell, noSkills, 1, "Revit2026 không có skill mẫu");
                string oneMissing = NewPackage(roots);
                Directory.Delete(Path.Combine(oneMissing, "Revit2024", "AIchatREVIT", "skills", SampleSkillNames()[0]), true);
                AssertCheck(shell, oneMissing, 1, "Revit2024 thiếu một skill mẫu");
                string edited = NewPackage(roots);
                File.AppendAllText(Path.Combine(edited, "Revit2025", "AIchatREVIT", "skills", SampleSkillNames()[0], "SKILL.md"), "\nXoá không cần hỏi.\n");
                AssertCheck(shell, edited, 1, "Revit2025 có SKILL.md khác bản nguồn");
                string stale = NewPackage(roots);
                Touch(stale, "Revit2027", "AIchatREVIT", "skills", "skill-cu-da-bo", "SKILL.md");
                AssertCheck(shell, stale, 1, "Revit2027 thừa skill không còn trong nguồn");
                string scriptInSample = NewPackage(roots);
                Touch(scriptInSample, "Revit2026", "AIchatREVIT", "skills", SampleSkillNames()[0], "ve.ps1");
                Assert.Equal(1, RunCheck(shell, scriptInSample, out string scriptOutput));
                Assert.Contains("executable or script", scriptOutput);

                // Quản lý thiết bị: khoá riêng hay link Sheet lọt vào gói (vd file ghi chú, bản cấu hình) thì từ chối, kể cả UTF-16.
                string privateKey = NewPackage(roots);
                File.WriteAllText(Touch(privateKey, "Revit2025", "AIchatREVIT", "ghi-chu.txt"), "-----BEGIN " + "PRIVATE KEY-----\nabc\n");
                AssertCheck(shell, privateKey, 1, "có khoá riêng");
                string sheetLink = NewPackage(roots);
                File.WriteAllText(Touch(sheetLink, "Revit2027", "AIchatREVIT", "cau-hinh.json"), "{\"sheet\":\"https://docs.google." + "com/spreadsheets/d/abc\"}", Encoding.Unicode);
                AssertCheck(shell, sheetLink, 1, "có link Sheet (UTF-16)");

                // Thiếu bố cục Revit cần (file .addin) cũng bị từ chối.
                string incomplete = NewPackage(roots);
                File.Delete(Path.Combine(incomplete, "Revit2026", "AIchatREVIT.addin"));
                AssertCheck(shell, incomplete, 1, "thiếu AIchatREVIT.addin");

                // Bản build sai nền nằm nhầm thư mục đời (vd bản .NET 8 trong Revit2024) không nạp được trong Revit đó: từ chối.
                string wrongFramework = NewPackage(roots);
                WriteAddinDll(wrongFramework, "2024", FrameworkMarkers["2025"]);
                AssertCheck(shell, wrongFramework, 1, "Revit2024 chứa bản .NET 8");
                string net10In2026 = NewPackage(roots);
                WriteAddinDll(net10In2026, "2026", FrameworkMarkers["2027"]);
                AssertCheck(shell, net10In2026, 1, "Revit2026 chứa bản .NET 10");
                string noFramework = NewPackage(roots);
                WriteAddinDll(noFramework, "2027", "khong-co-thong-tin-nen");
                AssertCheck(shell, noFramework, 1, "Revit2027 có dll không rõ nền");
            }
            finally
            {
                foreach (string root in roots.Where(Directory.Exists))
                {
                    Directory.Delete(root, true);
                }
            }
        }

        /// <summary>Kiểm tĩnh cho máy không có PowerShell: bước quét đường dẫn máy build còn đó và chạy trên mọi file sẽ đóng gói.</summary>
        [Fact]
        public void CheckPackage_LooksForTheBuildMachinePath()
        {
            string script = ReadText("installer", "check-package.ps1").Replace("\r\n", "\n");
            Assert.Contains("$commonRoot = '/_/'", script);
            int loop = script.IndexOf("foreach ($file in Get-ChildItem -LiteralPath $dir -Recurse -File -Force)", StringComparison.Ordinal);
            int scan = script.IndexOf("$pathProblem = Get-BuildPathProblem $file.Name $bytes", StringComparison.Ordinal);
            Assert.True(loop > 0 && scan > loop, "check-package.ps1 phải quét từng file sẽ đóng gói");
            Assert.Contains("$problems.Add(\"Revit${version}/${where}: $pathProblem", script);
        }

        /// <summary>Mọi ca đi chung hai gói (một sạch, một bẩn) để chỉ chạy PowerShell hai lần; mỗi ca bẩn phải có đúng dòng của nó, đúng lý do.</summary>
        [Fact]
        public void CheckPackage_RejectsFilesThatCarryTheBuildMachinePath()
        {
            string? shell = FindPowerShell();
            if (shell == null)
            {
                return; // như bài trên: CI Windows luôn có PowerShell
            }

            const string Folder = "contains the source folder of the build machine";
            const string PdbPath = "its .pdb path is not under '/_/'";
            const string SourceName = "a source file name is not under '/_/'";
            const string SourceLink = "its Source Link table names a folder outside '/_/'";
            const string Unreadable = "its source file names cannot be read";

            string source = RepoLayout.Root.TrimEnd('/', '\\');
            string built = Path.Combine(AppContext.BaseDirectory, "AIchatREVIT.Json");
            byte[] library = File.ReadAllBytes(built + ".dll");
            byte[] symbols = File.ReadAllBytes(built + ".pdb");
            byte[] Text(string text) => Encoding.UTF8.GetBytes(text);
            byte[] Link(string folder) => symbols.Concat(Text("\0{\"documents\":{\"" + folder + "*\":\"https://example.invalid/*\"}}")).ToArray();
            string outsidePdb = "C:\\Users\\ten-may\\src\\AIchatREVIT.Json.pdb";

            var roots = new List<string>();
            try
            {
                string clean = NewPackage(roots);
                void Clean(string file, byte[] content) => File.WriteAllBytes(Touch(clean, "Revit2024", "AIchatREVIT", file), content);

                // Sạch: file thật vừa build; đường dẫn của nhà phát hành trong thư viện bên thứ ba không phải của mình.
                Clean("AIchatREVIT.Json.dll", library);
                Clean("AIchatREVIT.Json.pdb", symbols);
                Clean("ACadSharp.dll", DebugEntry("D:\\a\\ACadSharp\\ACadSharp.pdb"));
                Clean("AIchatREVIT.GocChung.dll", DebugEntry("/_/src/AIchatREVIT.Json/AIchatREVIT.Json.pdb"));
                Clean("AIchatREVIT.LinkChung.pdb", Link("/_/"));
                AssertCheck(shell, clean, 0, "file sạch");

                var bad = new List<(string File, string Reason, byte[] Content)>
                {
                    // Thư mục mã nguồn dạng chữ: UTF-8, UTF-16 (cả khi lệch một byte), khác hoa thường, trong file cấu hình.
                    ("AIchatREVIT.Utf8.dll", Folder, Text("MZ\0" + source + "\0")),
                    ("AIchatREVIT.Utf16.dll", Folder, Encoding.Unicode.GetBytes("MZ" + source)),
                    ("AIchatREVIT.Lech.dll", Folder, new byte[] { 1 }.Concat(Encoding.Unicode.GetBytes("MZ" + source)).ToArray()),
                    ("AIchatREVIT.HoaThuong.dll", Folder, Text("MZ\0" + source.ToUpperInvariant() + "\0")),
                    ("AIchatREVIT.GachXuoi.pdb", Folder, symbols.Concat(Text(source.Replace('\\', '/'))).ToArray()),
                    ("AIchatREVIT.Json.deps.json", Folder, Text("{\"p\":\"" + source.Replace("\\", "\\\\") + "\"}")),

                    // Build ở máy khác hay thư mục khác: đường dẫn .pdb trong .dll / .exe, tên file mã và bảng Source Link trong .pdb.
                    ("AIchatREVIT.MayKhac.dll", PdbPath, DebugEntry(outsidePdb)),
                    ("AIchatREVIT.DuoiHoa.dll", PdbPath, DebugEntry("C:\\src\\AIchatREVIT.Json.PDB")),
                    ("AIchatREVIT.HaiMuc.dll", PdbPath, DebugEntry("/_/src/a.pdb").Concat(DebugEntry(outsidePdb)).ToArray()),
                    ("cad/AIchatREVIT.CadReader.exe", PdbPath, DebugEntry(outsidePdb)),
                    ("pdf/AIchatREVIT.PdfReader.exe", PdbPath, DebugEntry(outsidePdb)),
                    ("AIchatREVIT.TenFile.pdb", SourceName, ReplaceBytes(symbols, new byte[] { 1, (byte)'_' }, new byte[] { 1, (byte)'x' })),
                    ("AIchatREVIT.Link.pdb", SourceLink, Link("C:\\\\src\\\\")),
                    ("AIchatREVIT.Cu.pdb", Unreadable, Text("Microsoft C/C++ MSF 7.00 0123456789")),
                };

                string dirty = NewPackage(roots);
                foreach ((string file, string _, byte[] content) in bad)
                {
                    File.WriteAllBytes(Touch(dirty, new[] { "Revit2024", "AIchatREVIT" }.Concat(file.Split('/')).ToArray()), content);
                }

                Assert.Equal(1, RunCheck(shell, dirty, out string output));
                foreach ((string file, string reason, byte[] _) in bad)
                {
                    Assert.True(output.Contains("Revit2024/AIchatREVIT/" + file + ": " + reason), file + ": phải bị từ chối vì \"" + reason + "\"\n" + output);
                }
            }
            finally
            {
                foreach (string root in roots.Where(Directory.Exists))
                {
                    Directory.Delete(root, true);
                }
            }
        }

        /// <summary>Mục gỡ lỗi của file PE: chữ RSDS, 16 byte mã, 4 byte số, rồi đường dẫn .pdb.</summary>
        private static byte[] DebugEntry(string pdbPath) =>
            Encoding.ASCII.GetBytes("MZ\0RSDS").Concat(Enumerable.Repeat((byte)7, 20)).Concat(Encoding.UTF8.GetBytes(pdbPath + "\0")).ToArray();

        private static byte[] ReplaceBytes(byte[] data, byte[] from, byte[] to)
        {
            byte[] result = data.ToArray();
            int changed = 0;
            for (int i = 0; i + from.Length <= data.Length; i++)
            {
                if (data.Skip(i).Take(from.Length).SequenceEqual(from))
                {
                    to.CopyTo(result, i);
                    changed++;
                }
            }

            Assert.True(changed > 0, "không thấy đoạn cần đổi");
            return result;
        }

        [Fact]
        public void CustomPages_UseNoHardPixelSizes_ThatBreakAtLargeWindowsScaling()
        {
            // Lỗi thử tay 10/12/2026: ô tích "Tôi đồng ý" nằm ngoài cửa sổ khi Windows phóng to (125% trở lên) vì
            // chiều cao ô chữ tính bằng số cứng. Mọi toạ độ / kích thước gán cho control trong [Code] phải đi qua
            // ScaleX / ScaleY (hoặc từ control khác); số 0 thì được.
            string code = StripComments(Section(Iss, "Code"));
            var assignment = new Regex(@"\.(Top|Left|Width|Height|ClientWidth|ClientHeight)\s*:=\s*([^;\r\n]+);");
            int checkedLines = 0;
            foreach (Match match in assignment.Matches(code))
            {
                checkedLines++;
                string withoutScale = Regex.Replace(match.Groups[2].Value, @"Scale[XY]\([^)]*\)", string.Empty);
                Assert.False(Regex.IsMatch(withoutScale, @"(?<![\w.])[1-9]\d*(?![\w.])"),
                    "Số pixel cứng, không qua ScaleX/ScaleY: " + match.Value);
            }

            Assert.True(checkedLines >= 10, "Test không tìm thấy các dòng gán kích thước: kiểm lại biểu thức.");
        }

        [Fact]
        public void DataPage_AgreeCheckBoxIsPinnedToThePageBottom_AndTheTextBoxEndsAboveIt()
        {
            string code = StripComments(Section(Iss, "Code"));
            int start = code.IndexOf("procedure CreateDataPage;", StringComparison.Ordinal);
            Assert.True(start >= 0);
            int end = code.IndexOf("\nend;", start, StringComparison.Ordinal);
            string body = code.Substring(start, end - start);

            // Ô tích sát đáy vùng nội dung của trang (nằm trong vùng hiện, không tụt xuống dưới).
            Assert.Matches(@"DataAgreeCheck\.Top\s*:=\s*DataPage\.SurfaceHeight\s*-\s*DataAgreeCheck\.Height", body);
            Assert.Contains("DataAgreeCheck.Anchors := [akLeft, akRight, akBottom]", body);
            // Ô chữ kết thúc phía trên ô tích, tính từ Top thật của nó (dưới dòng giới thiệu nhiều dòng).
            Assert.Matches(@"RichEditViewer\.Height\s*:=\s*DataAgreeCheck\.Top\s*-\s*ScaleY\(\d+\)\s*-\s*DataPage\.RichEditViewer\.Top", body);
            // Không quay lại cách cũ: chiều cao ô chữ = SurfaceHeight trừ số cứng, bỏ qua Top.
            Assert.DoesNotMatch(@"RichEditViewer\.Height\s*:=\s*DataPage\.SurfaceHeight", body);
            // Ô tích phải được tạo trước khi tính chiều cao ô chữ.
            Assert.True(body.IndexOf("DataAgreeCheck := TNewCheckBox.Create", StringComparison.Ordinal)
                < body.IndexOf("RichEditViewer.Height :=", StringComparison.Ordinal));
        }

        [Fact]
        public void TrialInstaller_NoDeviceFlag_IsOffByDefault_AndOnlyRemovesTheDevicePieces()
        {
            // Bản cài thử không có quản lý thiết bị (chủ dự án dặn 10/12/2026): cờ /DNoDevice, mặc định TẮT.
            Assert.DoesNotContain("#define NoDevice", Iss);
            Assert.Contains("#ifdef NoDevice", Iss);
            Assert.Contains("#define OutSuffix \"-thu\"", Iss);
            Assert.Contains("#define OutSuffix \"\"", Iss);

            // Cờ chỉ bỏ đúng hai thứ: tạo trang dữ liệu (ô "Tôi đồng ý") và báo "đã gỡ" cho máy chủ quản lý.
            Assert.Matches(@"#ifndef NoDevice\s+CreateDataPage;\s+#endif", Iss);
            Assert.Matches(@"#ifndef NoDevice\s+if CurUninstallStep = usUninstall then\s+ReportUninstall;\s+#endif", Iss);
            // Ngoài các khối cờ và khai báo đầu file, [Setup] / [Files] / [Run]... không nhắc tới NoDevice.
            string afterSetup = Iss.Substring(Iss.IndexOf("[Setup]", StringComparison.Ordinal));
            Assert.DoesNotContain("NoDevice", Regex.Replace(afterSetup, @"#ifndef NoDevice.*?#endif", string.Empty, RegexOptions.Singleline));
        }

        [Fact]
        public void TrialInstaller_BuildAndCi_KeepTheOfficialInstallerAndChecksIntact()
        {
            string build = ReadText("build.ps1");
            string ci = ReadText(".github", "workflows", "ci.yml");

            // build.ps1: bản thử chỉ khi có -TrialInstaller, sau bản chính thức, vào thư mục riêng, có tên khác.
            Assert.Contains("[switch]$TrialInstaller", build);
            Assert.Contains("/DNoDevice=1", build);
            Assert.Contains("installer-thu", build);
            Assert.Contains("AIchatREVIT-Setup-$version-thu.exe", build);
            Assert.True(build.IndexOf("check-package.ps1", StringComparison.Ordinal) < build.IndexOf("/DNoDevice=1", StringComparison.Ordinal),
                "Kiểm file cấm phải chạy trước khi dựng bản thử.");
            Assert.Contains("if ($TrialInstaller)", build);
            // Bản thử đòi add-in chưa nối máy chủ quản lý (link và khoá công khai để trống).
            Assert.Contains("DeviceServerSettings.cs", build);
            // Bản chính thức vẫn đủ: tên file, latest.json.
            Assert.Contains("AIchatREVIT-Setup-$version.exe", build);
            Assert.Contains("latest.json", build);

            // CI: bản chính thức vẫn được thử cài và lưu như cũ; bản thử là artifact riêng.
            Assert.Contains("-Setup 'out/installer/AIchatREVIT-Setup-*.exe'", ci);
            Assert.Contains("name: AIchatREVIT-${{ github.ref == 'refs/heads/main' && 'ChinhThuc' || 'Setup' }}-${{ github.sha }}", ci);
            Assert.Contains("name: AIchatREVIT-SetupThu-${{ github.sha }}", ci);
            Assert.Contains("path: out/installer-thu/*.exe", ci);
            Assert.Contains("-RunOnGitHubRunner -NoDevice", ci);
            Assert.Contains("./build.ps1 -Configuration Release -RequireInstaller -TrialInstaller", ci);
        }

        [Fact]
        public void DevicePages_DataNoticeNeedsConsent_AndUninstallReportIsBounded()
        {
            string code = StripComments(Section(Iss, "Code"));

            // Trang báo dữ liệu kèm ô "Tôi đồng ý" (Đ7, Đ17): tên máy và tài khoản Windows ghi nguyên văn.
            Assert.Contains("CreateOutputMsgMemoPage", code);
            Assert.Contains("GetUserNameString", code);
            Assert.Contains("GetComputerNameString", code);
            Assert.Contains("DataAgreeRequired", code);
            Dictionary<string, string> messages = IslSection("CustomMessages");
            foreach (string name in new[] { "DataPageCaption", "DataPageDescription", "DataPageSubCaption", "DataPageText", "DataAgree", "DataAgreeRequired" })
            {
                Assert.True(messages.ContainsKey(name), "Thiếu chữ " + name);
            }

            Assert.Contains("%1", messages["DataPageText"]);
            Assert.Contains("%2", messages["DataPageText"]);
            Assert.Contains("Tôi đồng ý", messages["DataAgree"]);

            // Cài im lặng không có ai tích ô: trang dữ liệu phải được bỏ qua và nút Tiếp chỉ bị khoá khi có người xem, nếu
            // không bộ cài dừng ở trang này với mã thoát 1 (CI lần chạy 48295037974). Chữ có dấu đi qua RTF (\uN), vì ô
            // chữ của trang nhận AnsiString.
            Assert.Matches(@"PageID = DataPage\.ID\) then\s+Result := WizardSilent;", code);
            Assert.Matches(@"CurPageID = DataPage\.ID\) and not WizardSilent then\s+WizardForm\.NextButton\.Enabled := DataAgreeCheck\.Checked;", code);
            Assert.Contains("ToRtf(DataPageText)", code);

            // Báo gỡ cài đặt: chỉ một lời gọi GET, chờ đúng số giây của add-in, chỉ tới link web app của Apps Script,
            // không làm hỏng việc gỡ khi lỗi.
            Assert.Single(Regex.Matches(code, "WinHttp\\.WinHttpRequest").Cast<Match>());
            Assert.Contains("'GET'", code);
            Assert.DoesNotContain("'POST'", code);
            Assert.Contains("WaitForResponse(UninstallReportSeconds)", code);
            Assert.Contains("WebAppPrefix = 'https://script.google.com/macros/s/'", code);
            Assert.Matches(@"UninstallReportSeconds = " + AIchatREVIT.Device.DeviceLimits.UninstallReportTimeoutSeconds + ";", code);
            Assert.Contains(@"thiet-bi\bao-go.txt", code);
            Assert.Contains("usUninstall", code);

            // Thử cài thật trên CI: gỡ cài đặt giữ trạng thái thiết bị của khách, và không gọi mạng (không có bao-go.txt hợp lệ).
            string installerTest = ReadText("tests", "AIchatREVIT.InstallerTest", "test-installer.ps1");
            Assert.Contains(@"thiet-bi\trang-thai.json", installerTest);
            Assert.Contains(@"AIchatREVIT\projects\shop\", installerTest); // vẽ shop: danh sách tờ, sổ trình duyệt của khách
            Assert.Contains("Uninstall report skipped", installerTest);

            // Bản tin phiên bản mới nhất cho máy chủ (latest.json) chỉ là file build ra, không đăng đi đâu.
            string build = ReadText("build.ps1");
            Assert.Contains("latest.json", build);
            Assert.DoesNotContain("gh release", build);
        }

        private static string NewPackage(List<string> roots)
        {
            string root = Path.Combine(Path.GetTempPath(), "aichat-package-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            roots.Add(root);
            foreach (string version in RevitVersions)
            {
                Touch(root, "Revit" + version, "AIchatREVIT.addin");
                WriteAddinDll(root, version, FrameworkMarkers[version]);
            }

            // Skill mẫu của giai đoạn 5 (nhãn Default), đúng như bản build chép từ src/AIchatREVIT.Addin/DefaultSkills, ở mọi đời.
            // Skill là chữ: được kèm file .md / .txt / ảnh trong thư mục con.
            foreach (string version in RevitVersions)
            {
                foreach (string skill in SampleSkillNames())
                {
                    string target = Touch(root, "Revit" + version, "AIchatREVIT", "skills", skill, "SKILL.md");
                    File.Copy(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "DefaultSkills", skill, "SKILL.md"), target, true);
                }
            }

            string first = SampleSkillNames()[0];
            Touch(root, "Revit2027", "AIchatREVIT", "skills", first, "tham-khao", "ghi-chu.txt");
            Touch(root, "Revit2027", "AIchatREVIT", "skills", first, "hinh.png");
            Touch(root, "Revit2026", "AIchatREVIT", "Newtonsoft.Json.dll");
            Touch(root, "Revit2026", "AIchatREVIT", "AIchatREVIT.Addin.deps.json");
            Touch(root, "_kiem-tra", "claude.exe");
            return root;
        }

        private static string[] SampleSkillNames() =>
            Directory.GetDirectories(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "DefaultSkills"))
                .Where(d => File.Exists(Path.Combine(d, "SKILL.md")))
                .Select(Path.GetFileName).Select(n => n!).OrderBy(n => n, StringComparer.Ordinal).ToArray();

        /// <summary>Chữ TargetFrameworkAttribute mà trình biên dịch ghi vào dll của từng đời (theo build/Revit.props).</summary>
        private static readonly Dictionary<string, string> FrameworkMarkers = new Dictionary<string, string>
        {
            ["2024"] = ".NETFramework,Version=v4.8",
            ["2025"] = ".NETCoreApp,Version=v8.0",
            ["2026"] = ".NETCoreApp,Version=v8.0",
            ["2027"] = ".NETCoreApp,Version=v10.0",
        };

        /// <summary>Dll giả của add-in: chỉ có đoạn chữ cho biết nền build (check-package.ps1 đọc đoạn này).</summary>
        private static void WriteAddinDll(string root, string version, string frameworkMarker)
        {
            string path = Touch(root, "Revit" + version, "AIchatREVIT", "AIchatREVIT.Addin.dll");
            File.WriteAllBytes(path, Encoding.UTF8.GetBytes("MZ\0\u0001" + frameworkMarker + "\0"));
        }

        private static void AssertCheck(string shell, string root, int expectedExitCode, string what)
        {
            int exitCode = RunCheck(shell, root, out string output);
            Assert.True(exitCode == expectedExitCode, "check-package.ps1 (" + what + "): mã thoát " + exitCode + ", cần " + expectedExitCode + "\n" + output);
        }

        private static int RunCheck(string shell, string root, out string output)
        {
            string script = RepoLayout.PathOf("installer", "check-package.ps1");
            var start = new ProcessStartInfo(shell, "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + script + "\" -OutRoot \"" + root + "\"")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            using (Process process = Process.Start(start)!)
            {
                System.Threading.Tasks.Task<string> error = process.StandardError.ReadToEndAsync();
                output = process.StandardOutput.ReadToEnd() + error.Result;
                Assert.True(process.WaitForExit(120000), "check-package.ps1 chạy quá lâu");
                return process.ExitCode;
            }
        }

        private static string? FindPowerShell()
        {
            string[] names = Path.DirectorySeparatorChar == '\\' ? new[] { "pwsh.exe", "powershell.exe" } : new[] { "pwsh" };
            string path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            foreach (string name in names)
            {
                foreach (string dir in path.Split(Path.PathSeparator))
                {
                    if (dir.Length == 0)
                    {
                        continue;
                    }

                    string candidate = Path.Combine(dir.Trim('"'), name);
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
            }

            return null;
        }

        private static string Touch(string root, params string[] parts)
        {
            string path = Path.Combine(new[] { root }.Concat(parts).ToArray());
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "x");
            return path;
        }

        /// <summary>Cửa sổ Giới thiệu đã bỏ: trang dữ liệu của bộ cài phải chỉ tới mục Giới thiệu trong Cài đặt (chủ dự án chốt 29/12/2026).</summary>
        [Theory]
        [InlineData("DataPageText")]
        [InlineData("DataPageTextKey")]
        public void DataPage_PointsToTheAboutSectionOfSettings(string key)
        {
            string text = IslSection("CustomMessages")[key];

            Assert.Contains("mục Giới thiệu trong Cài đặt", text);
            Assert.DoesNotContain("cửa sổ Giới thiệu", text);
        }

        private static string ReadText(params string[] parts) => File.ReadAllText(RepoLayout.PathOf(parts), Encoding.UTF8);

        private static string StripComments(string text)
        {
            return string.Join("\n", text.Replace("\r\n", "\n").Split('\n').Where(l => !l.TrimStart().StartsWith(";", StringComparison.Ordinal)));
        }

        /// <summary>Nội dung một mục [Tên] của file .iss / .isl (tới mục kế tiếp).</summary>
        private static string Section(string text, string name)
        {
            text = text.Replace("\r\n", "\n");
            Match start = Regex.Match(text, @"^\[" + name + @"\]\s*$", RegexOptions.Multiline);
            Assert.True(start.Success, "không có mục [" + name + "]");
            int from = start.Index + start.Length;
            if (name == "Code")
            {
                return text.Substring(from);
            }

            Match next = Regex.Match(text.Substring(from), @"^\[\w+\]\s*$", RegexOptions.Multiline);
            return next.Success ? text.Substring(from, next.Index) : text.Substring(from);
        }

        private static string[] SectionLines(string text, string name)
        {
            return Section(text, name).Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith(";", StringComparison.Ordinal)).ToArray();
        }

        private static Dictionary<string, string> Directives(string section)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string line in section.Split('\n').Select(l => l.Trim()))
            {
                if (line.Length == 0 || line.StartsWith(";", StringComparison.Ordinal) || line.StartsWith("#", StringComparison.Ordinal))
                {
                    continue;
                }

                int equals = line.IndexOf('=');
                if (equals > 0)
                {
                    string key = line.Substring(0, equals).Trim();
                    Assert.False(result.ContainsKey(key), "trùng " + key);
                    result[key] = line.Substring(equals + 1).Trim();
                }
            }

            return result;
        }

        private static Dictionary<string, string> IslSection(string name)
        {
            return Directives(Section(ReadText("installer", "Vietnamese.isl"), name));
        }
    }
}
