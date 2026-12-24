using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Giai đoạn 4: nhật ký lệnh. Mỗi lệnh một dòng (thành công, lỗi, người dùng từ chối, từ chối ghi, Revit đang bận, huỷ,
    /// chưa rõ kết quả + dòng "chạy xong muộn"); không lộ chữ nhạy cảm; có giới hạn cỡ / số file; ghi lỗi không làm hỏng lệnh.
    /// </summary>
    public sealed class CommandLogTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "aichatrevit-gd4-log-" + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            try
            {
                Directory.Delete(_dir, true);
            }
            catch (Exception)
            {
                // Thư mục tạm riêng của test: bỏ qua nếu không xoá được.
            }
        }

        // ----- Kết quả từng loại -----

        [Fact]
        public void Success_Error_Declined_Refused_AreLogged_WithElementCount()
        {
            using (var h = new ToolHarness())
            {
                h.Ok(ToolNames.GetModelInfo, "{}");
                Assert.Equal(CommandOutcome.Success, h.Log.Last.Outcome);
                Assert.Null(h.Log.Last.ElementCount);
                Assert.Equal(ToolNames.GetModelInfo, h.Log.Last.Tool);

                h.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":0}}]}");
                Assert.Equal(CommandOutcome.Success, h.Log.Last.Outcome);
                Assert.Equal(1, h.Log.Last.ElementCount);
                Assert.Contains("\"x_mm\":5000", h.Log.Last.Arguments);

                h.Fail(ToolNames.CreateWalls, "{\"level\":\"Tầng 9\",\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":0}}]}");
                Assert.Equal(CommandOutcome.Error, h.Log.Last.Outcome);
                Assert.Contains("Tầng 9", h.Log.Last.Message);

                h.Fail("no_such_tool", "{}");
                Assert.Equal(CommandOutcome.Error, h.Log.Last.Outcome);

                long wall = h.Revit.Elements.First(e => e.Category == "Walls").Id;
                h.Confirmation.Answer = false;
                h.Fail(ToolNames.DeleteElements, "{\"element_ids\":[" + wall + "]}");
                Assert.Equal(CommandOutcome.DeclinedByUser, h.Log.Last.Outcome);
                Assert.Equal(1, h.Log.Last.ElementCount);

                h.Revit.OwnedByOthers[wall] = "an";
                h.Fail(ToolNames.SetParameter, "{\"changes\":[{\"element_id\":" + wall + ",\"parameter\":\"Comments\",\"value\":\"x\"}]}");
                Assert.Equal(CommandOutcome.Refused, h.Log.Last.Outcome);
                Assert.Equal(6, h.Log.Entries.Count);
            }
        }

        [Fact]
        public void Busy_IsLogged_AsRevitBusy_AndPostsAChatNotice()
        {
            using (var h = new ToolHarness(startTimeout: TimeSpan.FromMilliseconds(300)))
            {
                h.Main.Busy = true; // Revit đang mở hộp thoại
                string error = h.Fail(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":0}}]}");
                Assert.StartsWith("Revit is busy", error);
                CommandLogEntry entry = h.Log.Last;
                Assert.Equal(CommandOutcome.Busy, entry.Outcome);
                string? notice = SafetyTexts.ChatNotice(entry);
                Assert.NotNull(notice);
                Assert.Contains("Revit đang bận", notice);
                Assert.Contains("Vẽ tường", notice);
                Assert.Contains("Esc", notice);
                Assert.Empty(h.Revit.Elements);
            }
        }

        [Fact]
        public async Task Cancelled_BeforeRevitStarted_IsLogged()
        {
            using (var h = new ToolHarness())
            using (var cancel = new CancellationTokenSource())
            {
                h.Main.Busy = true;
                Task<McpToolResult> call = h.Service.CallToolAsync(ToolNames.GetModelInfo, JsonValue.NewObject(), cancel.Token);
                cancel.CancelAfter(100);
                McpToolResult result = await call;
                Assert.True(result.IsError);
                Assert.Equal(CommandOutcome.Cancelled, h.Log.Last.Outcome);
            }
        }

        [Fact]
        public async Task OutcomeUnknown_ThenFinishedLate_GetsTwoLines()
        {
            // Hộp xác nhận xoá mở lâu hơn thời gian chờ xong: Claude nhận "chưa rõ kết quả"; khi người dùng bấm Có, nhật ký ghi
            // thêm dòng "chạy xong muộn (thành công)" và khung chat được báo để người dùng biết mô hình đã đổi.
            var main = new FakeMainThread();
            var revit = new FakeRevit { MainThread = main.Thread };
            var dispatcher = new MainThreadDispatcher<IRevitBackend>(main, TimeSpan.FromSeconds(20), TimeSpan.FromMilliseconds(300));
            main.OnRaise = () => dispatcher.Drain(revit);
            var confirmation = new SlowConfirmation();
            var log = new RecordingCommandLog();
            var service = new ToolService(dispatcher, new SafetyPolicyGate(confirmation), log: log);
            try
            {
                FakeElement wall = revit.AddWall(new XY(0, 0), new XY(5000, 0));
                McpToolResult result = await service.CallToolAsync(ToolNames.DeleteElements, JsonParser.Parse("{\"element_ids\":[" + wall.Id + "]}"), CancellationToken.None);
                Assert.True(result.IsError);
                Assert.Contains("outcome is unknown", result.Text);
                Assert.Equal(CommandOutcome.Unknown, log.Last.Outcome);
                Assert.Contains("chưa rõ kết quả", SafetyTexts.ChatNotice(log.Last));

                confirmation.Release.Set();
                Assert.True(SpinWait.SpinUntil(() => log.Entries.Count == 2, 10000));
                Assert.Equal(CommandOutcome.FinishedLateSuccess, log.Last.Outcome);
                Assert.Equal(1, log.Last.ElementCount);
                Assert.Contains("Ctrl+Z", SafetyTexts.ChatNotice(log.Last));
                main.RunAndWait(() => { });
                Assert.Empty(revit.Elements);
            }
            finally
            {
                confirmation.Release.Set();
                dispatcher.Shutdown();
                main.Dispose();
            }
        }

        // ----- File nhật ký -----

        [Fact]
        public void File_OneLinePerCommand_WithHeader_ReadableColumns()
        {
            var file = new CommandLogFile(_dir, SensitiveText.Redact);
            file.Record(Entry(ToolNames.CreateWalls, "{\"level\":\"Level 1\"}", CommandOutcome.Success, 3, null));
            file.Record(Entry(ToolNames.DeleteElements, "{\"element_ids\":[1]}", CommandOutcome.DeclinedByUser, 1, "The user declined\nthe deletion."));

            string[] lines = File.ReadAllLines(file.CurrentPath, Encoding.UTF8);
            Assert.Equal(3, lines.Length);
            Assert.Equal(CommandLogFile.Header, lines[0]);
            Assert.Contains("| create_walls | Thành công | 3 phần tử |", lines[1]);
            Assert.Contains("| delete_elements | Người dùng từ chối | 1 phần tử |", lines[2]);
            Assert.Contains("The user declined the deletion.", lines[2]);
            Assert.Null(file.LastError);
            Assert.Equal(Path.Combine(_dir, "commands.log"), file.CurrentPath);
        }

        [Fact]
        public void File_RedactsSecrets_BeforeCutting()
        {
            var file = new CommandLogFile(_dir, SensitiveText.Redact);
            string token = new string('Q', 20) + "abcdefghijklmnopqrstuvwxyz0123456789";
            string mail = "an" + "@" + "example.com"; // ghép lúc chạy: repo không chứa địa chỉ email nào
            string args = "{\"changes\":[{\"element_id\":1,\"parameter\":\"Comments\",\"value\":\"Authorization: Bearer " + token
                + " sk-ant-api03-SECRETSECRET mail " + mail + " password=hunter2\"}]}";
            // Mã dài nằm vắt qua chỗ cắt: phải bị che trước khi cắt, không để lộ nửa mã.
            string longArgs = "{\"value\":\"" + string.Concat(Enumerable.Repeat("ab ", (SafetyLimits.LogMaxArgumentChars - 30) / 3)) + " " + token + " "
                + string.Concat(Enumerable.Repeat("cd ", 100)) + "\"}";
            file.Record(Entry(ToolNames.SetParameter, args, CommandOutcome.Success, 1, "Bearer " + token));
            file.Record(Entry(ToolNames.SetParameter, longArgs, CommandOutcome.Success, 1, null));

            string text = File.ReadAllText(file.CurrentPath);
            Assert.DoesNotContain(token.Substring(0, 12), text);
            Assert.DoesNotContain("SECRETSECRET", text);
            Assert.DoesNotContain(mail, text);
            Assert.DoesNotContain("hunter2", text);
            Assert.Contains("[mã]", text);
            Assert.Contains("[email]", text);
            Assert.Contains("[cắt, dài", text);
            Assert.All(File.ReadAllLines(file.CurrentPath).Skip(1), line => Assert.True(line.Length < SafetyLimits.LogMaxArgumentChars + SafetyLimits.LogMaxMessageChars + 400));
        }

        [Fact]
        public void File_RotatesBySize_AndKeepsOnlyTheNewestFiles()
        {
            var file = new CommandLogFile(_dir, SensitiveText.Redact, maxFileBytes: 2048, maxFiles: 3);
            for (int i = 0; i < 200; i++)
            {
                file.Record(Entry(ToolNames.CreateWalls, "{\"i\":" + i + ",\"pad\":\"" + new string('p', 100) + "\"}", CommandOutcome.Success, 1, null));
            }

            string[] files = Directory.GetFiles(_dir, "commands*.log");
            Assert.True(files.Length <= 3, "Giữ tối đa 3 file, thấy " + files.Length);
            Assert.True(files.Length >= 2);
            Assert.All(files, f => Assert.True(new FileInfo(f).Length <= 2048 + 400, f));
            Assert.Contains("\"i\":199", File.ReadAllText(file.CurrentPath));
            Assert.All(files, f => Assert.Equal(CommandLogFile.Header, File.ReadLines(f).First()));
            Assert.Null(file.LastError);
        }

        [Fact]
        public async Task File_WriteFailure_NeverThrows_AndTheCommandStillWorks()
        {
            // "Thư mục" nhật ký thực ra là một file: không tạo được thư mục, không ghi được (giống đĩa hỏng / không có quyền).
            Directory.CreateDirectory(_dir);
            string blocked = Path.Combine(_dir, "not-a-folder");
            File.WriteAllText(blocked, "x");
            var file = new CommandLogFile(blocked, SensitiveText.Redact);
            file.Record(Entry(ToolNames.CreateWalls, "{}", CommandOutcome.Success, 1, null));
            Assert.NotNull(file.LastError);

            var main = new FakeMainThread();
            var revit = new FakeRevit { MainThread = main.Thread };
            var dispatcher = new MainThreadDispatcher<IRevitBackend>(main, TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(20));
            main.OnRaise = () => dispatcher.Drain(revit);
            var service = new ToolService(dispatcher, new SafetyPolicyGate(new FakeConfirmation()), log: new CommandLogFanOut(file, new ThrowingLog()));
            try
            {
                McpToolResult result = await service.CallToolAsync(ToolNames.CreateWalls,
                    JsonParser.Parse("{\"level\":\"Level 1\",\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":0}}]}"),
                    CancellationToken.None);
                Assert.False(result.IsError, result.Text);
                Assert.Single(revit.Elements);
            }
            finally
            {
                dispatcher.Shutdown();
                main.Dispose();
            }
        }

        [Fact]
        public void File_ManyThreadsAtOnce_EveryLineIsWhole()
        {
            var file = new CommandLogFile(_dir, SensitiveText.Redact);
            Parallel.For(0, 200, i => file.Record(Entry(ToolNames.ListLevels, "{\"n\":" + i + "}", CommandOutcome.Success, null, null)));
            string[] lines = File.ReadAllLines(file.CurrentPath).Skip(1).ToArray();
            Assert.Equal(200, lines.Length);
            Assert.All(lines, l => Assert.Matches(@"^\d{4}-\d\d-\d\d .* \| list_levels \| Thành công \| - \| \d+ ms \| tham số: \{""n"":\d+\} \| -$", l));
        }

        [Fact]
        public void EveryOutcome_HasAVietnameseLabel()
        {
            foreach (CommandOutcome outcome in Enum.GetValues(typeof(CommandOutcome)).Cast<CommandOutcome>())
            {
                string label = SafetyTexts.OutcomeLabel(outcome);
                Assert.NotEqual(outcome.ToString(), label);
            }
        }

        [Fact]
        public void LogEntry_CarriesNoChatOrLoginFields()
        {
            // Dòng nhật ký chỉ có: thời điểm, lệnh, tham số, kết quả, số phần tử, câu lỗi, thời gian chạy. Thêm trường thì phải
            // nghĩ lại về dữ liệu nhạy cảm (nội dung chat, tài khoản, mã Bearer không bao giờ vào đây).
            string[] properties = typeof(CommandLogEntry).GetProperties().Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray();
            // "Cards" (lỗi dùng thử S5): danh sách giá trị enum CardEnd, không mang chữ nào của khách.
            Assert.Equal(new[] { "Arguments", "Cards", "Duration", "ElementCount", "Message", "Outcome", "Time", "Tool" }, properties);
            Assert.Equal(typeof(System.Collections.Generic.IReadOnlyList<CardEnd>), typeof(CommandLogEntry).GetProperty("Cards")!.PropertyType);

            // Bộ ghi nhật ký chỉ được tạo ở chỗ dựng phần an toàn của add-in, với bộ che chữ nhạy cảm.
            string services = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "SafetyServices.cs"));
            Assert.Contains("new CommandLogFile(LogDirectory, SensitiveText.Redact)", services);
            Assert.Contains("\"logs\"", services);
        }

        private static CommandLogEntry Entry(string tool, string args, CommandOutcome outcome, int? count, string? message) =>
            new CommandLogEntry(DateTimeOffset.Now, tool, args, outcome, count, message, TimeSpan.FromMilliseconds(12));

        private sealed class ThrowingLog : ICommandLog
        {
            public void Record(CommandLogEntry entry) => throw new IOException("đĩa đầy");
        }

        /// <summary>Hộp xác nhận người dùng để đó một lúc rồi mới bấm Có.</summary>
        private sealed class SlowConfirmation : IUserConfirmation
        {
            public ManualResetEventSlim Release { get; } = new ManualResetEventSlim();

            public bool Confirm(WriteIntent intent)
            {
                Release.Wait(TimeSpan.FromSeconds(10));
                return true;
            }
        }
    }
}
