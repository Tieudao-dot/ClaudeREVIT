using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Diagnostics;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Progress;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Tests.Agent;
using Xunit;

namespace AIchatREVIT.Tests.Chat
{
    /// <summary>
    /// Đợt cải thiện UX, bước 3: nhóm B (Kiểm tra hệ thống, gói báo lỗi), nhóm C (dòng nhắc sắp hết hạn mức), phần khung chat của
    /// nhóm D (tiến độ lệnh dài và nút Dừng). Test view model và lõi, không WPF, không chạy Claude Code hay Revit thật. Mọi email,
    /// tên, đường dẫn, mã trong file này là giá trị giả.
    /// </summary>
    public sealed class UxTienDoTests
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

        private static async Task WaitAsync(Task task)
        {
            Assert.Same(task, await Task.WhenAny(task, Task.Delay(Timeout)));
            await task;
        }

        // =====================================================================
        // Nhóm B: kiểm tra hệ thống
        // =====================================================================

        private sealed class FakeSource : ISystemCheckSource
        {
            public ClaudeProbe Claude { get; set; } = new ClaudeProbe { Found = true, Version = new ClaudeVersion(2, 1, 340), Check = ClaudeVersionCheck.Verified };

            public AccountStatus? Account { get; set; } = new AccountStatus(AccountState.LoggedIn, "Đã đăng nhập", plan: AccountPlan.Pro);

            public McpProbe Mcp { get; set; } = new McpProbe { Listening = true, ToolCount = 35 };

            public RevitProbe Revit { get; set; } = new RevitProbe { RunningVersion = "2025", BuiltForVersion = "2025", Framework = ".NET 8" };

            public string? DataDirectory { get; set; }

            public DeviceProbe Device { get; set; } = new DeviceProbe { State = DeviceProbeState.NotConnected };

            public Exception? ThrowInMcp { get; set; }

            public Task<ClaudeProbe> ProbeClaudeAsync(CancellationToken cancellationToken) => Task.FromResult(Claude);

            public Task<AccountStatus?> ProbeAccountAsync(CancellationToken cancellationToken) => Task.FromResult(Account);

            public McpProbe ProbeMcp() => ThrowInMcp != null ? throw ThrowInMcp : Mcp;

            public RevitProbe ProbeRevit() => Revit;

            public DeviceProbe ProbeDevice() => Device;
        }

        private static async Task<SystemCheckReport> RunAsync(FakeSource source, TempDirectory temp)
        {
            source.DataDirectory ??= Path.Combine(temp.Path, "data");
            return await SystemCheckRunner.RunAsync(source, CancellationToken.None);
        }

        [Fact]
        public async Task AllGood_SixItemsInOrder_AllPassed_NoFixText()
        {
            using (var temp = new TempDirectory())
            {
                SystemCheckReport report = await RunAsync(new FakeSource(), temp);
                Assert.Equal(
                    new[] { SystemCheckId.ClaudeCode, SystemCheckId.Account, SystemCheckId.Mcp, SystemCheckId.Revit, SystemCheckId.DataFolder, SystemCheckId.DeviceServer },
                    report.Items.Select(i => i.Id).ToArray());
                Assert.True(report.AllPassed, report.ToText());
                Assert.All(report.Items, i => Assert.False(i.HasFix));
                Assert.All(report.Items, i => Assert.Equal(ChatTexts.CheckPassed, i.StateText));
                Assert.Contains("2.1.340", report.Items[0].Detail);
                Assert.Contains("35", report.Items[2].Detail);
                Assert.Empty(Directory.GetFiles(Path.Combine(temp.Path, "data"))); // file thử đã xoá
            }
        }

        [Fact]
        public async Task EachFailure_IsReportedWithAFix_AndOthersStillRun()
        {
            using (var temp = new TempDirectory())
            {
                string blocker = Path.Combine(temp.Path, "la-mot-file");
                File.WriteAllText(blocker, "x"); // thư mục dữ liệu "nằm trong" một file: không tạo được
                var source = new FakeSource
                {
                    Claude = new ClaudeProbe { Found = false, Problem = "Không tìm thấy claude." },
                    Account = new AccountStatus(AccountState.LoggedOut, "Chưa đăng nhập"),
                    Mcp = new McpProbe { Listening = false, Problem = "Cổng bị chiếm" },
                    Revit = new RevitProbe { RunningVersion = "2026", BuiltForVersion = "2025", Framework = ".NET 8" },
                    DataDirectory = Path.Combine(blocker, "data"),
                    Device = new DeviceProbe { State = DeviceProbeState.NoNetwork },
                };

                SystemCheckReport report = await RunAsync(source, temp);
                Assert.Equal(6, report.FailedCount);
                Assert.False(report.AllPassed);
                Assert.All(report.Items, i =>
                {
                    Assert.False(i.Passed, i.Title);
                    Assert.True(i.HasFix, i.Title);
                    Assert.Equal(ChatTexts.CheckFailed, i.StateText);
                });
                Assert.Contains("2026", report.Items[3].Fix);
                string text = report.ToText();
                Assert.Contains("[Lỗi] " + ChatTexts.CheckClaudeTitle, text);
                Assert.Contains(ChatTexts.CheckFixLabel, text);
            }
        }

        [Theory]
        [InlineData(ClaudeVersionCheck.TooOld, false)]
        [InlineData(ClaudeVersionCheck.OlderButSupported, true)]
        [InlineData(ClaudeVersionCheck.NewerThanVerified, true)]
        [InlineData(ClaudeVersionCheck.Verified, true)]
        public void ClaudeVersionCheck_DecidesPassOrFail(ClaudeVersionCheck check, bool passed)
        {
            SystemCheckItem item = SystemCheckRunner.ClaudeItem(new ClaudeProbe { Found = true, Version = new ClaudeVersion(2, 1, 1), Check = check });
            Assert.Equal(passed, item.Passed);
        }

        [Fact]
        public void FreePlan_FailsTheAccountItem_WithAnUpgradeHint()
        {
            SystemCheckItem item = SystemCheckRunner.AccountItem(new AccountStatus(AccountState.LoggedIn, "Đã đăng nhập", plan: AccountPlan.Free));
            Assert.False(item.Passed);
            Assert.Contains("Free", item.Detail);
            Assert.Contains("Pro", item.Fix);
        }

        [Fact]
        public async Task AProbeThatThrows_FailsOnlyItsOwnItem()
        {
            using (var temp = new TempDirectory())
            {
                SystemCheckReport report = await RunAsync(new FakeSource { ThrowInMcp = new InvalidOperationException("boom") }, temp);
                SystemCheckItem mcp = report.Items.Single(i => i.Id == SystemCheckId.Mcp);
                Assert.False(mcp.Passed);
                Assert.Contains("InvalidOperationException", mcp.Detail);
                Assert.DoesNotContain("boom", report.ToText());
                Assert.Equal(1, report.FailedCount);
            }
        }

        [Fact]
        public async Task TheCheck_OnlyReads_ItWritesNothingOutsideItsOwnTempFile()
        {
            using (var temp = new TempDirectory())
            {
                string data = Path.Combine(temp.Path, "data");
                Directory.CreateDirectory(data);
                File.WriteAllText(Path.Combine(data, "settings.json"), "{}");
                await RunAsync(new FakeSource { DataDirectory = data }, temp);
                Assert.Equal(new[] { "settings.json" }, Directory.GetFiles(data).Select(Path.GetFileName).ToArray());
            }
        }

        // =====================================================================
        // Nhóm B: gói báo lỗi
        // =====================================================================

        /// <summary>Ghép lúc chạy để file test không chứa địa chỉ email (BuildLayoutTests chặn).</summary>
        private static readonly string FakeEmail = "vana.nguyen" + "@" + "example.com";

        private const string FakeProfile = @"C:\Users\nguyenvana";
        private static readonly SupportBundlePrivacy Privacy = new SupportBundlePrivacy(FakeProfile, "nguyenvana", "MAY-VANA-01");

        private sealed class FakeLogs : ISupportBundleLogSource
        {
            public FakeLogs(string? text) => Text = text;

            public string? Text { get; }

            public int? AskedBytes { get; private set; }

            public string? ReadLogTail(int maxBytes)
            {
                AskedBytes = maxBytes;
                return Text;
            }
        }

        private static readonly string[] Secrets =
        {
            "nguyenvana", "MAY-VANA-01", FakeEmail, "sk-ant-api03-ABCDEFGH", "Dự án Tân Bình", "Nhà A.rvt", "Nhà A", "Bearer abc123token",
            "D:\\Projects", "C:\\Users", "tokensecretvalue12345",
        };

        private static string DirtyLog() => string.Join("\n", new[]
        {
            "# Nhật ký lệnh AIchatREVIT.",
            "2026-12-10 10:00:00 | 1234 | create_walls | Thành công | 4 | 120 ms | {\"level\":\"Level 1\",\"note\":\"gửi " + FakeEmail + "\"} | ok",
            "2026-12-10 10:00:05 | 1234 | export_ifc | Lỗi | 0 | 5 ms | {} | không ghi được C:\\Users\\nguyenvana\\Documents\\Dự án Tân Bình\\Nhà A.rvt",
            "2026-12-10 10:00:06 | 1234 | x | Lỗi | 0 | 5 ms | {} | Authorization: Bearer abc123token và api_key=tokensecretvalue12345 và sk-ant-api03-ABCDEFGH",
            "2026-12-10 10:00:07 | 1234 | y | Lỗi | 0 | 5 ms | {} | file D:\\Projects\\Khach A\\ban ve.dwg và \\\\may-chu\\chung\\Nhà A.rvt trên MAY-VANA-01 của nguyenvana",
            "2026-12-10 10:00:08 | 1234 | z | Lỗi | 0 | 5 ms | {} | C:\\\\Users\\\\nguyenvana\\\\AppData\\\\Local\\\\AIchatREVIT\\\\logs và /Users/nguyenvana/Desktop",
        });

        private static SupportBundleInfo Info() => new SupportBundleInfo
        {
            AddinVersion = "0.1.0",
            ClaudeCodeVersion = "2.1.340",
            RevitRunning = "2025",
            RevitBuiltFor = "2025",
            Framework = ".NET 8.0",
            OperatingSystem = "Windows 11",
        };

        private static Dictionary<string, string> ReadZip(MemoryStream stream)
        {
            stream.Position = 0;
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true))
            {
                foreach (ZipArchiveEntry entry in zip.Entries)
                {
                    using (var reader = new StreamReader(entry.Open(), Encoding.UTF8))
                    {
                        result[entry.FullName] = reader.ReadToEnd();
                    }
                }
            }

            return result;
        }

        [Fact]
        public async Task Bundle_ContainsNoPrivateData_Whatever_TheLogsAndTheReportHold()
        {
            using (var temp = new TempDirectory())
            {
                // Báo cáo kiểm tra cũng thử chứa thông tin riêng (vd đường dẫn claude.exe trong câu báo lỗi).
                var source = new FakeSource
                {
                    Claude = new ClaudeProbe { Found = false, Problem = @"Không chạy được C:\Users\nguyenvana\AppData\Local\claude\claude.exe của " + FakeEmail },
                    DataDirectory = Path.Combine(temp.Path, "data"),
                };
                SystemCheckReport report = await SystemCheckRunner.RunAsync(source, CancellationToken.None);

                var stream = new MemoryStream();
                SupportBundleBuilder.Write(stream, report, new FakeLogs(DirtyLog()), Info(), Privacy);
                Dictionary<string, string> files = ReadZip(stream);

                Assert.Equal(
                    new[] { ChatTexts.BundleReadmeFileName, ChatTexts.BundleCheckFileName, ChatTexts.BundleVersionsFileName, ChatTexts.BundleLogFileName },
                    files.Keys.ToArray());
                string everything = string.Join("\n", files.Where(f => f.Key != ChatTexts.BundleReadmeFileName).Select(f => f.Value));
                foreach (string secret in Secrets.Where(s => s != "Nhà A" && s != "C:\\Users"))
                {
                    Assert.DoesNotContain(secret, everything, StringComparison.OrdinalIgnoreCase);
                }

                Assert.DoesNotContain(".rvt", everything, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("@", everything); // không email nào còn sót
                Assert.DoesNotContain(@"C:\Users\", everything);
                Assert.DoesNotContain("Nhà A", everything);
                Assert.Contains("create_walls", files[ChatTexts.BundleLogFileName]); // tên lệnh vẫn còn: đó là thứ người hỗ trợ cần
                Assert.Contains("%USERPROFILE%", everything);
                Assert.Contains("0.1.0", files[ChatTexts.BundleVersionsFileName]);
                Assert.Contains("2.1.340", files[ChatTexts.BundleVersionsFileName]);
            }
        }

        [Fact]
        public void Bundle_NeverHoldsChatOrHistory_OnlyTheFourFilesItIsGiven()
        {
            var stream = new MemoryStream();
            SupportBundleBuilder.Write(stream, null, new FakeLogs(null), Info(), Privacy);
            Dictionary<string, string> files = ReadZip(stream);
            Assert.Equal(4, files.Count);
            Assert.Equal(ChatTexts.CheckNotRunYet, files[ChatTexts.BundleCheckFileName]);
            Assert.Equal(ChatTexts.BundleLogMissing, files[ChatTexts.BundleLogFileName]);
            Assert.DoesNotContain(files.Keys, k => k.IndexOf("history", StringComparison.OrdinalIgnoreCase) >= 0 || k.IndexOf("chat", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        [Fact]
        public void SanitizerKeepsTheAddinFolders_ButHidesOtherFoldersUnderTheProfile()
        {
            string text = SupportBundleSanitizer.Clean(
                @"C:\Users\nguyenvana\AppData\Local\AIchatREVIT\logs\commands.log và C:\Users\nguyenvana\Documents\Khách hàng B\báo giá",
                Privacy);
            Assert.Contains(@"%USERPROFILE%\AppData\Local\AIchatREVIT\logs\commands.log", text);
            Assert.DoesNotContain("Khách hàng B", text);
            Assert.DoesNotContain("nguyenvana", text);
        }

        [Fact]
        public void LogTail_IsCapped_AndStartsOnALineBoundary()
        {
            using (var temp = new TempDirectory())
            {
                string path = Path.Combine(temp.Path, "commands.log");
                var sb = new StringBuilder();
                for (int i = 0; i < 20000; i++)
                {
                    sb.Append("dòng số ").Append(i).Append(" | create_walls | ok\n");
                }

                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
                Assert.True(new FileInfo(path).Length > SupportBundleLimits.LogTailBytes * 2);

                string tail = SupportBundleBuilder.ReadTail(path, SupportBundleLimits.LogTailBytes)!;
                Assert.True(Encoding.UTF8.GetByteCount(tail) <= SupportBundleLimits.LogTailBytes);
                Assert.StartsWith("dòng số ", tail);
                Assert.EndsWith("create_walls | ok\n", tail);
                Assert.Contains("dòng số 19999", tail);
                Assert.Null(SupportBundleBuilder.ReadTail(Path.Combine(temp.Path, "khong-co.log"), 100));
            }
        }

        [Fact]
        public void WriteFile_LeavesOnlyTheZip_AndReplacesAnOlderOne()
        {
            using (var temp = new TempDirectory())
            {
                string path = Path.Combine(temp.Path, SupportBundleBuilder.SuggestedFileName(new DateTime(2026, 12, 10, 9, 8, 7)));
                Assert.EndsWith("AIchatREVIT-bao-loi-20261210-090807.zip", path);
                File.WriteAllText(path, "cũ");
                SupportBundleBuilder.WriteFile(path, null, new FakeLogs("a | b"), Info(), Privacy);
                Assert.Equal(new[] { Path.GetFileName(path) }, Directory.GetFiles(temp.Path).Select(Path.GetFileName).ToArray());
                using (ZipArchive zip = ZipFile.OpenRead(path))
                {
                    Assert.Equal(4, zip.Entries.Count);
                }
            }
        }

        [Fact]
        public void TheDiagnosticsCode_HasNoNetworkAndNoProcessCalls_TheAddinNeverSendsTheBundle()
        {
            string dir = Path.Combine(RepoLayout.Root, "src", "AIchatREVIT.Chat.Core", "Diagnostics");
            string[] forbidden = { "HttpClient", "WebClient", "WebRequest", "Socket", "SmtpClient", "Process.Start", "ProcessStartInfo", "Uri(" };
            foreach (string file in Directory.GetFiles(dir, "*.cs"))
            {
                string code = File.ReadAllText(file);
                foreach (string word in forbidden)
                {
                    Assert.False(code.Contains(word), Path.GetFileName(file) + " không được dùng " + word + ": gói báo lỗi không tự gửi đi đâu");
                }
            }
        }

        // ---- Nút trong Cài đặt ----

        private sealed class FakeHost : ISupportBundleHost
        {
            public FakeHost(FakeSource source, string desktop)
            {
                CheckSource = source;
                DesktopFolder = desktop;
            }

            public ISystemCheckSource CheckSource { get; }

            public string About { get; set; } = "Phiên bản add-in: 0.0.1\nBản build cho Revit: 2025";

            public string DescribeInstallation() => About;

            public ISupportBundleLogSource? Logs { get; set; } = new FakeLogs(DirtyLog());

            public SupportBundlePrivacy Privacy => UxTienDoTests.Privacy;

            public string? DesktopFolder { get; }

            public Func<string, string?>? Chooser { get; set; }

            public Task<SupportBundleInfo> GetInfoAsync(CancellationToken cancellationToken) => Task.FromResult(Info());

            public string? ChooseSavePath(string suggestedFileName) =>
                Chooser != null ? Chooser(suggestedFileName) : Path.Combine(DesktopFolder!, suggestedFileName);
        }

        private static SettingsViewModel NewSettings(FakeHost? host = null)
        {
            var chat = new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher());
            if (host != null)
            {
                chat.AttachDiagnostics(host);
            }

            return chat.Settings;
        }

        [Fact]
        public void WithoutAHost_TheDiagnosticsSectionIsHidden_AndTheButtonsAreOff()
        {
            SettingsViewModel settings = NewSettings();
            Assert.False(settings.HasDiagnostics);
            Assert.False(settings.RunCheckCommand.CanExecute(null));
            Assert.False(settings.ExportBundleCommand.CanExecute(null));
            Assert.Equal(ChatTexts.CheckNotRunYet, settings.CheckSummary);
        }

        [Fact]
        public async Task RunCheck_FillsTheItems_AndSummarisesFailures()
        {
            using (var temp = new TempDirectory())
            {
                var source = new FakeSource { DataDirectory = Path.Combine(temp.Path, "data"), Mcp = new McpProbe { Listening = false } };
                SettingsViewModel settings = NewSettings(new FakeHost(source, temp.Path));
                Assert.True(settings.HasDiagnostics);

                settings.RunCheckCommand.Execute(null);
                await WaitAsync(settings.DiagnosticsTask);

                Assert.Equal(6, settings.CheckItems.Count);
                Assert.True(settings.HasCheckItems);
                Assert.False(settings.IsChecking);
                Assert.Equal(ChatTexts.CheckSomeFailed(1), settings.CheckSummary);
                Assert.Same(settings.CheckItems[2], settings.CheckItems.Single(i => !i.Passed));

                source.Mcp = new McpProbe { Listening = true, ToolCount = 3 };
                settings.RunCheckCommand.Execute(null);
                await WaitAsync(settings.DiagnosticsTask);
                Assert.Equal(ChatTexts.CheckAllGood, settings.CheckSummary);
                Assert.Equal(6, settings.CheckItems.Count);
            }
        }

        [Fact]
        public async Task ExportBundle_WritesAZipWhereTheUserChose_AndTellsWhereWithoutSendingAnything()
        {
            using (var temp = new TempDirectory())
            {
                string desktop = Path.Combine(temp.Path, "Desktop");
                Directory.CreateDirectory(desktop);
                var host = new FakeHost(new FakeSource { DataDirectory = Path.Combine(temp.Path, "data") }, desktop);
                SettingsViewModel settings = NewSettings(host);

                settings.ExportBundleCommand.Execute(null); // chưa kiểm lần nào: tự kiểm trước rồi xuất
                await WaitAsync(settings.DiagnosticsTask);

                string zip = Assert.Single(Directory.GetFiles(desktop, "*.zip"));
                Assert.StartsWith(SupportBundleLimits.FilePrefix, Path.GetFileName(zip));
                Assert.True(settings.HasBundleFeedback);
                Assert.False(settings.BundleFeedbackIsError);
                Assert.Contains(Path.GetFileName(zip), settings.BundleFeedback);
                Assert.Contains(ChatTexts.BundleFolderDesktop, settings.BundleFeedback);
                Assert.Contains("gửi file này", settings.BundleFeedback);
                Assert.False(settings.IsExporting);
                Assert.Equal(6, settings.CheckItems.Count); // kết quả kiểm cũng hiện
                using (ZipArchive archive = ZipFile.OpenRead(zip))
                {
                    Assert.Equal(4, archive.Entries.Count);
                }
            }
        }

        [Fact]
        public async Task ExportBundle_UserCancelsTheSaveDialog_NothingIsWritten()
        {
            using (var temp = new TempDirectory())
            {
                var host = new FakeHost(new FakeSource { DataDirectory = Path.Combine(temp.Path, "data") }, temp.Path) { Chooser = name => null };
                SettingsViewModel settings = NewSettings(host);
                settings.ExportBundleCommand.Execute(null);
                await WaitAsync(settings.DiagnosticsTask);
                Assert.Empty(Directory.GetFiles(temp.Path, "*.zip"));
                Assert.False(settings.HasBundleFeedback);
                Assert.False(settings.IsExporting);
            }
        }

        [Fact]
        public async Task ExportBundle_WhenTheFolderCannotBeWritten_ShowsAnErrorLine()
        {
            using (var temp = new TempDirectory())
            {
                string missing = Path.Combine(temp.Path, "khong", "co", "thu-muc", "x.zip");
                var host = new FakeHost(new FakeSource { DataDirectory = Path.Combine(temp.Path, "data") }, temp.Path) { Chooser = name => missing };
                SettingsViewModel settings = NewSettings(host);
                settings.ExportBundleCommand.Execute(null);
                await WaitAsync(settings.DiagnosticsTask);
                Assert.True(settings.BundleFeedbackIsError);
                Assert.Contains("Không tạo được gói báo lỗi", settings.BundleFeedback);
                Assert.False(settings.IsExporting);
            }
        }

        // =====================================================================
        // Nhóm C: nhắc sắp hết hạn mức
        // =====================================================================

        private sealed class WarningBackend : IChatBackend
        {
            public int Warnings { get; set; } = 2;

            public int? UsedPercent { get; set; }

            public DateTimeOffset? ResetsAt { get; set; }

            public bool SinkSupportsWarnings { get; private set; }

            public string ModeDescription => "thử";

            public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
            {
                SinkSupportsWarnings = sink is IUsageWarningSink;
                if (sink is IUsageWarningSink warnings)
                {
                    for (int i = 0; i < Warnings; i++)
                    {
                        warnings.ReportUsageWarning(new UsageWarning(UsedPercent, ResetsAt, "chữ của bên trả lời"));
                    }
                }

                sink.AppendText("xong");
                sink.ReportCompleted("ok");
                return Task.CompletedTask;
            }

            public void ResetConversation()
            {
            }
        }

        [Fact]
        public async Task UsageWarning_ShowsOneSystemLinePerTurn_WithPercentAndResetTime()
        {
            DateTimeOffset reset = new DateTimeOffset(2026, 12, 10, 15, 30, 0, TimeSpan.Zero);
            var backend = new WarningBackend { UsedPercent = 82, ResetsAt = reset };
            var vm = new ChatViewModel(backend, new InlineUiDispatcher());
            vm.InputText = "vẽ tường";
            vm.Send();
            await WaitAsync(vm.CurrentTurn);

            Assert.True(backend.SinkSupportsWarnings);
            ChatMessageViewModel notice = Assert.Single(vm.Messages, m => m.Role == ChatRole.System && m.Text.StartsWith("Gói của bạn sắp hết hạn mức sử dụng"));
            Assert.Contains("(đã dùng khoảng 82%)", notice.Text);
            string expectedTime = reset.ToLocalTime().DateTime.ToString("HH:mm dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture);
            Assert.EndsWith("Hạn mức làm mới lúc " + expectedTime + ".", notice.Text);
            Assert.False(notice.IsError);
            Assert.DoesNotContain(vm.Messages, m => m.Text.Contains("chữ của bên trả lời")); // chữ nhắc do khung chat tự đặt

            // Lượt sau lại báo được (mỗi lượt một lần).
            vm.InputText = "tiếp";
            vm.Send();
            await WaitAsync(vm.CurrentTurn);
            Assert.Equal(2, vm.Messages.Count(m => m.Text.StartsWith("Gói của bạn sắp hết hạn mức")));
        }

        [Fact]
        public void UsageWarningText_OmitsWhatClaudeCodeDidNotReport_AndInventsNoThreshold()
        {
            Assert.Equal("Gói của bạn sắp hết hạn mức sử dụng.", ChatTexts.UsageWarning(null, null));
            Assert.Equal("Gói của bạn sắp hết hạn mức sử dụng (đã dùng khoảng 90%).", ChatTexts.UsageWarning(90, null));
        }

        [Fact]
        public async Task NoWarning_NoLine()
        {
            var vm = new ChatViewModel(new WarningBackend { Warnings = 0 }, new InlineUiDispatcher());
            vm.InputText = "chào";
            vm.Send();
            await WaitAsync(vm.CurrentTurn);
            Assert.DoesNotContain(vm.Messages, m => m.Text.Contains("sắp hết hạn mức"));
        }

        // =====================================================================
        // Nhóm D: tiến độ và Dừng trong khung chat
        // =====================================================================

        private sealed class FakeFeed : IToolProgressFeed
        {
            public event Action<ToolProgressSnapshot?>? Changed;

            public int CancelRequests { get; private set; }

            public bool HasToolRunning { get; set; }

            public bool RequestCancel()
            {
                CancelRequests++;
                return HasToolRunning;
            }

            public void Raise(ToolProgressSnapshot? snapshot) => Changed?.Invoke(snapshot);
        }

        /// <summary>Bên trả lời giữ lượt mở tới khi test cho xong (giống lệnh đang chạy lâu trong Revit).</summary>
        private sealed class HoldingBackend : IChatBackend
        {
            private readonly TaskCompletionSource<bool> _release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            public string ModeDescription => "thử";

            public void Release() => _release.TrySetResult(true);

            public async Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
            {
                await Task.WhenAny(_release.Task, Task.Delay(Timeout, cancellationToken)).ConfigureAwait(false);
            }

            public void ResetConversation()
            {
            }
        }

        [Fact]
        public async Task ToolProgress_ShowsWhileTheTurnRuns_AndClearsWhenItEnds()
        {
            var backend = new HoldingBackend();
            var feed = new FakeFeed();
            var vm = new ChatViewModel(backend, new InlineUiDispatcher());
            vm.AttachToolProgress(feed);
            Assert.False(vm.HasToolProgress);

            vm.InputText = "vẽ 40 tường";
            vm.Send();
            feed.Raise(new ToolProgressSnapshot(12, 40));
            Assert.True(vm.HasToolProgress);
            Assert.Equal("Đang làm 12/40", vm.ToolProgressText);

            feed.Raise(new ToolProgressSnapshot(13, 40));
            Assert.Equal("Đang làm 13/40", vm.ToolProgressText);

            feed.Raise(null); // lệnh xong
            Assert.False(vm.HasToolProgress);

            feed.Raise(new ToolProgressSnapshot(1, 20));
            backend.Release();
            await WaitAsync(vm.CurrentTurn);
            Assert.False(vm.HasToolProgress); // lượt xong thì không còn hiện gì
        }

        [Fact]
        public void ToolProgress_IsIgnoredWhenNoTurnIsRunning()
        {
            var feed = new FakeFeed();
            var vm = new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher());
            vm.AttachToolProgress(feed);
            feed.Raise(new ToolProgressSnapshot(1, 20));
            Assert.False(vm.HasToolProgress);
        }

        [Fact]
        public async Task Stop_WhileAToolRuns_AsksTheToolToCancel_AndSaysItWillBeUndone()
        {
            var backend = new HoldingBackend();
            var feed = new FakeFeed { HasToolRunning = true };
            var vm = new ChatViewModel(backend, new InlineUiDispatcher());
            vm.AttachToolProgress(feed);
            vm.InputText = "vẽ 40 tường";
            vm.Send();
            feed.Raise(new ToolProgressSnapshot(5, 40));

            vm.StopCommand.Execute(null);

            Assert.Equal(1, feed.CancelRequests);
            Assert.False(vm.HasToolProgress);
            Assert.False(vm.IsRunning);
            Assert.Contains(vm.Messages, m => m.Text == ChatTexts.NoticeStoppedToolCancelled);
            backend.Release();
            await WaitAsync(vm.CurrentTurn);
        }

        [Fact]
        public async Task Stop_WithNoToolRunning_KeepsTheOldMessage()
        {
            var backend = new HoldingBackend();
            var feed = new FakeFeed { HasToolRunning = false };
            var vm = new ChatViewModel(backend, new InlineUiDispatcher());
            vm.AttachToolProgress(feed);
            vm.InputText = "chào";
            vm.Send();
            vm.StopCommand.Execute(null);
            Assert.Contains(vm.Messages, m => m.Text == ChatTexts.NoticeStoppedEmpty);
            Assert.DoesNotContain(vm.Messages, m => m.Text == ChatTexts.NoticeStoppedToolCancelled);
            backend.Release();
            await WaitAsync(vm.CurrentTurn);
        }

        [Fact]
        public async Task Stop_WhenTheFeedThrows_StillStops()
        {
            var backend = new HoldingBackend();
            var vm = new ChatViewModel(backend, new InlineUiDispatcher());
            vm.AttachToolProgress(new ThrowingFeed());
            vm.InputText = "chào";
            vm.Send();
            vm.StopCommand.Execute(null);
            Assert.False(vm.IsRunning);
            backend.Release();
            await WaitAsync(vm.CurrentTurn);
        }

        private sealed class ThrowingFeed : IToolProgressFeed
        {
            public event Action<ToolProgressSnapshot?>? Changed
            {
                add { }
                remove { }
            }

            public bool RequestCancel() => throw new InvalidOperationException("hỏng");
        }
    }
}
