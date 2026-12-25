using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.TuDong
{
    /// <summary>
    /// Bài thử phá của bước test chế độ "Tự động": lệnh còn sót của lượt trước, và lệnh được tự đồng ý rồi báo lỗi.
    /// Đường: ToolService → hàng đợi → luồng chính giả → cổng an toàn thật → ApprovalBroker (không có khung chat: thẻ nào hỏi là "Không").
    /// </summary>
    public sealed class AutoReviewTests : IDisposable
    {
        private const string Grid = "{\"lines\":[{\"start\":[0,-9000],\"end\":[9000,-9000],\"name\":\"Z1\"}]}";

        private readonly FakeMainThread _main = new FakeMainThread();
        private readonly FakeRevit _revit;
        private readonly MainThreadDispatcher<IRevitBackend> _dispatcher;
        private readonly AutoTurn _auto = new AutoTurn();
        private readonly FileSwitchGate _fileSwitch;
        private readonly ToolService _service;
        private readonly RecordingCommandLog _log = new RecordingCommandLog();

        public AutoReviewTests()
        {
            _revit = new FakeRevit { MainThread = _main.Thread };
            _dispatcher = new MainThreadDispatcher<IRevitBackend>(_main, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30));
            _main.OnRaise = () => _dispatcher.Drain(_revit);
            var approvals = new ApprovalBroker(TimeSpan.FromSeconds(5), auto: _auto);
            _fileSwitch = new FileSwitchGate(approvals);
            _service = new ToolService(_dispatcher, new SafetyPolicyGate(approvals), log: _log) { FileSwitch = _fileSwitch };
        }

        public void Dispose()
        {
            _dispatcher.Shutdown();
            _main.Dispose();
            _revit.DeleteExportBaseFolder();
        }

        private IDisposable Turn(bool auto, CancellationToken stop = default)
        {
            _fileSwitch.StartChatTurn(null, stop);
            return _auto.StartChatTurn(auto, stop);
        }

        private Task<McpToolResult> Call(string tool, string args) => _service.CallToolAsync(tool, JsonParser.Parse(args), CancellationToken.None);

        /// <summary>Gọi lệnh khi Revit đang bận (lệnh nằm chờ trong hàng đợi).</summary>
        private Task<McpToolResult> Queue(string tool, string args)
        {
            _main.Busy = true;
            Task<McpToolResult> call = Call(tool, args);
            Assert.True(SpinWait.SpinUntil(() => _dispatcher.PendingCount == 1, TimeSpan.FromSeconds(30)));
            return call;
        }

        private async Task<McpToolResult> Release(Task<McpToolResult> call)
        {
            _main.Busy = false;
            _main.RunAndWait(() => _dispatcher.Drain(_revit));
            return await call;
        }

        /// <summary>Gửi ở file khác rồi đổi file: lượt tự động không hỏi, không ghi, và báo cáo có dòng đổi file.</summary>
        [Fact]
        public async Task AnAutomaticTurn_NeverWritesIntoAnotherFile_AndNotesIt()
        {
            _fileSwitch.StartChatTurn(new TurnDocument("file-luc-gui", "Nhà A"));
            using (_auto.StartChatTurn(true, CancellationToken.None))
            {
                int before = _revit.Elements.Count;
                McpToolResult result = await Call("create_grids", Grid);
                Assert.True(result.IsError, result.Text);
                Assert.Contains("Automatic mode", result.Text);
                Assert.Equal(before, _revit.Elements.Count);
                AutoRecord record = Assert.Single(_auto.TakeRecords());
                Assert.Null(record.Approval);
                Assert.NotNull(record.RefusedFile);
            }
        }

        [Fact]
        public async Task ALeftOverReadCommand_DoesNotRunUnderTheNextAutomaticTurn()
        {
            Turn(false).Dispose();
            _fileSwitch.StartChatTurn(null);
            Task<McpToolResult> old = Queue("list_levels", "{}");
            using (Turn(true))
            {
                McpToolResult result = await Release(old);
                Assert.True(result.IsError, result.Text);
                Assert.Contains("earlier message", result.Text);
                Assert.False((await Call("list_levels", "{}")).IsError); // lệnh của chính lượt này vẫn chạy
            }
        }

        [Fact]
        public async Task ACommandOfAStoppedTurn_DoesNotRun_EvenBeforeTheNewTurnReachedTheFileGate()
        {
            using (var stop = new CancellationTokenSource())
            {
                Turn(false, stop.Token).Dispose();
                Task<McpToolResult> old = Queue("list_levels", "{}");
                stop.Cancel();
                using (_auto.StartChatTurn(true, CancellationToken.None)) // khe hở: công tắc đã bật, cổng file chưa sang lượt mới
                {
                    McpToolResult result = await Release(old);
                    Assert.True(result.IsError, result.Text);
                }
            }
        }

        [Fact]
        public async Task WithoutAutomaticMode_ALeftOverReadCommand_BehavesAsBefore()
        {
            _fileSwitch.StartChatTurn(null);
            Task<McpToolResult> old = Queue("list_levels", "{}");
            using (Turn(false))
            {
                Assert.False((await Release(old)).IsError);
            }
        }

        [Fact]
        public async Task AnApprovedCommandThatThenFails_IsMarkedInTheReport_AndOneThatSucceedsIsNot()
        {
            using (Turn(true))
            {
                Assert.False((await Call("create_grids", Grid)).IsError);
                long id = _revit.Elements.Last(e => e.Category == "Grids").Id;
                string delete = "{\"element_ids\":[" + id + "]}";

                _main.RunAndWait(() => _revit.FailAtWrite = 1);
                Assert.True((await Call("delete_elements", delete)).IsError);
                AutoRecord failed = Assert.Single(_auto.TakeRecords());
                Assert.Equal(CardEnd.AutoApprovedDelete, failed.Approval!.Kind);
                Assert.True(failed.Failed);

                _main.RunAndWait(() => _revit.FailAtWrite = null);
                McpToolResult ok = await Call("delete_elements", delete);
                Assert.False(ok.IsError, ok.Text);
                Assert.False(Assert.Single(_auto.TakeRecords()).Failed);
            }
        }

        /// <summary>
        /// Danh sách đóng các file nhắc tới công tắc: thêm một chỗ mới (vd gọi thẳng <c>StartChatTurn(true, …)</c> từ lệnh hay add-in) thì
        /// phải xét rồi mới thêm vào đây.
        /// </summary>
        [Fact]
        public void Static_NoNewPlaceTouchesTheSwitch()
        {
            string[] files = StaticSources.Of(StaticSources.AllProjects)
                .Where(s => Regex.IsMatch(s.Code, @"\bAutoTurn\b"))
                .Select(s => s.Rel).OrderBy(r => r, StringComparer.Ordinal).ToArray();
            Assert.Equal(new[]
            {
                "src/AIchatREVIT.Addin/ChatPaneHost.cs",
                "src/AIchatREVIT.Addin/McpHost.cs",
                "src/AIchatREVIT.Addin/SafetyServices.cs",
                "src/AIchatREVIT.Chat.Core/Safety/AutoChatBackend.cs",
                "src/AIchatREVIT.Chat.Core/ViewModels/ChatViewModel.TuDong.cs",
                "src/AIchatREVIT.Tools.Core/ApprovalBroker.cs",
                "src/AIchatREVIT.Tools.Core/AutoTurn.cs",
                "src/AIchatREVIT.Tools.Core/TurnDocument.cs",
                "src/AIchatREVIT.Tools.Core/UserDialogTools.cs",
            }, files);

            // Trong add-in chỉ có nơi dựng và nơi truyền công tắc đi, không nơi nào bật nó.
            Assert.DoesNotContain(StaticSources.Of("AIchatREVIT.Addin"), s => Regex.IsMatch(s.Code, @"AutoTurn\s*\.\s*StartChatTurn"));
            Assert.DoesNotContain(StaticSources.Of("AIchatREVIT.Chat.Core").Where(s => s.Rel.EndsWith("ChatViewModel.TuDong.cs", StringComparison.Ordinal)),
                s => s.Code.Contains("StartChatTurn"));
        }
    }
}
