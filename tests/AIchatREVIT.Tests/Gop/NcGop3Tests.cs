using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tests.Chat.History;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Gop
{
    /// <summary>
    /// Bước gộp G3 của đợt nâng cấp (lượt 3, làn khung chat): chỗ giao nhau giữa lịch sử trò chuyện theo từng file (N7) và gợi ý
    /// câu lệnh / "Làm lại câu trước" / đính kèm bảng (N8), cùng màn hình lần chạy đầu với lời văn bản mới (N7 tăng
    /// <see cref="FirstRunTexts.PrivacyVersion"/>). Khung chat dựng như trong add-in (<c>ChatPaneHost</c>): gắn phần gợi ý
    /// (<c>PromptHost.Attach</c>) rồi gắn lịch sử (<c>HistoryHost.Attach</c>); mọi tin đi qua <see cref="GuardedChatBackend"/>.
    /// </summary>
    public sealed class NcGop3Tests
    {
        private static readonly ProjectIdentity FileA = Docs.File("doc:1", @"D:\DuAn\NhaPho.rvt", "11111111-0000-4000-8000-0000000000a1");
        private static readonly ProjectIdentity FileB = Docs.File("doc:2", @"D:\DuAn\VanPhong.rvt", "22222222-0000-4000-8000-0000000000b2");

        [Fact]
        public async Task TinCoBangDinhKem_LuuVaoLichSu_MoLaiRevit_HienDungTungKyTu_VaLamLaiDienDungCau()
        {
            using (var temp = new TempDirectory())
            {
                string data = Path.Combine(temp.Path, "data");
                string csvPath = Path.Combine(temp.Path, "toa-do-cot.csv");
                File.WriteAllText(csvPath, BigCsv(150), new UTF8Encoding(true));

                string sent;
                using (Rig first = new Rig(data))
                {
                    first.History.ActivateDocument(FileA);
                    Assert.True(first.Chat.ShowPromptSuggestions); // file chưa có lịch sử: có gợi ý

                    first.Chat.InputText = "Đặt cột theo bảng sau:";
                    first.Picker.Path = csvPath;
                    first.Chat.AttachTableCommand.Execute(null);
                    await first.Chat.CurrentTableRead;
                    Assert.True(first.Chat.HasPendingTable, first.Chat.PromptNotice);
                    first.Chat.InsertTableCommand.Execute(null);
                    sent = first.Chat.InputText;
                    Assert.Contains("| C150 |", sent);
                    Assert.Contains("Cột góc \\| trục A", sent); // ô có dấu "|" đã thoát trong bảng Markdown

                    await first.SayAsync(sent);
                    Assert.Equal(sent, first.Inner.Requests.Single());
                    first.History.Flush();

                    ChatHistoryRecord record = Load(data, FileA);
                    Assert.Equal(sent, record.Messages.Single(m => m.Role == HistoryRole.User).Text);
                }

                // Mở lại Revit: cùng thư mục dữ liệu, khung chat mới.
                using (Rig second = new Rig(data))
                {
                    second.History.ActivateDocument(FileA);
                    ChatMessageViewModel restored = second.Chat.Messages.Single(m => m.Role == ChatRole.User);
                    Assert.Equal(sent, restored.Text);
                    Assert.False(second.Chat.ShowPromptSuggestions); // khung chat đã có lịch sử: không hiện gợi ý câu mẫu

                    Assert.True(second.Chat.HasLastUserText);
                    Assert.True(second.Chat.RedoLastCommand.CanExecute(null));
                    second.Chat.RedoLastCommand.Execute(null);
                    Assert.Equal(sent, second.Chat.InputText); // đúng câu cuối, cả bảng đính kèm
                    Assert.False(second.Chat.IsRunning);
                    Assert.False(second.Chat.HasPromptNotice); // tin nạp lại: không biết lượt đó ghi gì, không nhắc Ctrl+Z
                    Assert.Empty(second.Inner.Requests); // không tự gửi
                }
            }
        }

        [Fact]
        public async Task DoiFileQuaLai_LamLaiLayCauCuoiCuaDungFile_GoiYChiHienKhiFileTrong_KhongNhacCtrlZSai()
        {
            using (var temp = new TempDirectory())
            using (Rig rig = new Rig(Path.Combine(temp.Path, "data")))
            {
                rig.History.ActivateDocument(FileA);
                await rig.SayAsync("Câu A1");
                await rig.SayAsync("Câu A2");
                rig.Tracker.OnTransactions(ModelChangeKind.Committed, new[] { "AIchatREVIT: create_walls" });
                rig.Chat.RedoLastCommand.Execute(null);
                Assert.Equal("Câu A2", rig.Chat.InputText);
                Assert.Equal(ChatTexts.RedoUndoHint(1), rig.Chat.PromptNotice); // cùng file, ngay sau lượt: nhắc Ctrl+Z đúng số bước
                rig.Chat.InputText = string.Empty;

                // File B chưa có gì: khung chat trống, có gợi ý, không còn câu để làm lại, câu nhắc cũ biến mất.
                rig.History.ActivateDocument(FileB);
                Assert.DoesNotContain(rig.Chat.Messages, m => m.Role == ChatRole.User);
                Assert.True(rig.Chat.ShowPromptSuggestions);
                Assert.False(rig.Chat.HasLastUserText);
                Assert.False(rig.Chat.HasPromptNotice);
                await rig.SayAsync("Câu B1");
                Assert.False(rig.Chat.ShowPromptSuggestions);

                // Về file A: làm lại lấy câu cuối của A, không nhắc Ctrl+Z (bước hoàn tác của Revit không theo từng file).
                rig.History.ActivateDocument(FileA);
                Assert.False(rig.Chat.ShowPromptSuggestions);
                rig.Chat.RedoLastCommand.Execute(null);
                Assert.Equal("Câu A2", rig.Chat.InputText);
                Assert.False(rig.Chat.HasPromptNotice);
                rig.Chat.InputText = string.Empty;

                rig.History.ActivateDocument(FileB);
                rig.Chat.RedoLastCommand.Execute(null);
                Assert.Equal("Câu B1", rig.Chat.InputText);
                Assert.Equal(new[] { "Câu A1", "Câu A2", "Câu B1" }, rig.Inner.Requests);
            }
        }

        [Fact]
        public async Task ChuaDongYBuocDuLieuThietBi_LichSuVanHien_NhungLamLai_GoiY_BangDinhKem_DeuKhongGuiGi()
        {
            using (var temp = new TempDirectory())
            {
                string data = Path.Combine(temp.Path, "data");

                // 15/12/2026: màn hình đồng ý dữ liệu đã bỏ; cổng chặn gửi chỉ còn ở bản có quản lý thiết bị (bước "Dữ liệu add-in gửi cho
                // chủ plugin" chưa đồng ý). Lần trước: khách chat trên file A.
                using (Rig before = new Rig(data))
                {
                    before.History.ActivateDocument(FileA);
                    await before.SayAsync("Vẽ 4 tường bao");
                    before.History.Flush();
                }

                var store = new MemoryFirstRunStore();
                var state = new FirstRunState(new[] { Privacy() }, store);
                Assert.False(state.IsComplete); // bước dữ liệu thiết bị chưa đồng ý

                string csvPath = Path.Combine(temp.Path, "bang.csv");
                File.WriteAllText(csvPath, BigCsv(3), new UTF8Encoding(true));

                using (Rig rig = new Rig(data, () => state.IsComplete))
                {
                    rig.History.ActivateDocument(FileA);
                    Assert.Contains(rig.Chat.Messages, m => m.Role == ChatRole.User && m.Text == "Vẽ 4 tường bao"); // lịch sử vẫn hiện

                    // "Làm lại câu trước" rồi gửi: bị chặn.
                    rig.Chat.RedoLastCommand.Execute(null);
                    Assert.Equal("Vẽ 4 tường bao", rig.Chat.InputText);
                    await rig.SendBlockedAsync();

                    // File trống: bấm gợi ý rồi gửi, đính kèm bảng rồi gửi: đều bị chặn.
                    rig.History.ActivateDocument(FileB);
                    Assert.True(rig.Chat.ShowPromptSuggestions);
                    rig.Chat.PromptSuggestions.First().UseCommand.Execute(null);
                    Assert.NotEmpty(rig.Chat.InputText);
                    await rig.SendBlockedAsync();

                    rig.Picker.Path = csvPath;
                    rig.Chat.AttachTableCommand.Execute(null);
                    await rig.Chat.CurrentTableRead;
                    rig.Chat.InsertTableCommand.Execute(null);
                    Assert.Contains("| C3 |", rig.Chat.InputText);
                    await rig.SendBlockedAsync();

                    Assert.Empty(rig.Inner.Requests);
                    Assert.Empty(rig.Inner.ResumedWith); // Claude Code không được gọi lần nào

                    // Đồng ý lời văn mới: cùng thao tác đó gửi được.
                    state.Accept(state.Current!);
                    rig.History.ActivateDocument(FileA);
                    rig.Chat.RedoLastCommand.Execute(null);
                    string again = rig.Chat.InputText;
                    await rig.SayAsync(again);
                    Assert.Equal(new[] { again }, rig.Inner.Requests);
                }
            }
        }

        [Fact]
        public void Static_ChatPane_HasBothBars_AndTheHostWiresBothParts_BeforeTheFirstRunScreen()
        {
            string pane = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "ChatPane.xaml"));
            Assert.Single(Regex.Matches(pane, @"<views:HistoryBar\b").Cast<Match>());
            Assert.Single(Regex.Matches(pane, @"<views:PromptBar\b").Cast<Match>());
            Assert.True(pane.IndexOf("<views:HistoryBar", StringComparison.Ordinal) < pane.IndexOf("<views:PromptBar", StringComparison.Ordinal),
                "thanh \"Lịch sử\" ở thanh trên cùng, thanh gợi ý ở ngay trên ô nhập");

            string model = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat.Core", "ViewModels", "ChatViewModel.cs"));
            Assert.Single(Regex.Matches(model, @"\bInitGoiY\(\);").Cast<Match>());

            string host = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "ChatPaneHost.cs"));
            int start = IndexOnce(host, "HistoryHost.Start(application);");
            int register = IndexOnce(host, "PromptHost.Register(application);");
            int promptAttach = IndexOnce(host, "PromptHost.Attach(viewModel);");
            int historyAttach = IndexOnce(host, "HistoryHost.Attach(viewModel, claude.Backend, uiDispatcher);");
            int page = IndexOnce(host, "_page = new ChatPane(viewModel, _theme);");
            int firstRun = IndexOnce(host, "FirstRunPanel.Attach(_page,");
            Assert.True(start < register, "lịch sử nghe ViewActivated trước phần gợi ý (đổi cuộc trò chuyện rồi mới đọc mô hình)");
            Assert.True(promptAttach < historyAttach && historyAttach < page && page < firstRun,
                "gắn gợi ý, rồi lịch sử, rồi dựng khung chat; màn hình lần chạy đầu phủ lên sau cùng");
        }

        [Fact]
        public void Static_RealInstallTest_KeepsTheChatHistory_AndTheBuildCopiesTheRound3Checklists()
        {
            // Gỡ cài đặt giữ lịch sử (kế hoạch N7): bước thử cài thật trên CI kiểm từng byte các file này sau cài đè và gỡ.
            string installerTest = File.ReadAllText(RepoLayout.PathOf("tests", "AIchatREVIT.InstallerTest", "test-installer.ps1"));
            Assert.Equal("history", ChatHistoryStore.FolderName);
            Assert.Contains(@"'AIchatREVIT\" + ChatHistoryStore.FolderName + @"\", installerTest);
            Assert.Contains(@"'AIchatREVIT\settings\" + ChatHistorySettingsFile.FileName + "'", installerTest);
            Assert.Contains(@"'AIchatREVIT\settings\view-images.json'", installerTest);

            string build = File.ReadAllText(RepoLayout.PathOf("build.ps1"));
            foreach (int n in new[] { 7, 8, 9 })
            {
                Assert.Contains("@('docs/checklist-nc" + n + ".md', 'HUONG-DAN-THU-NC" + n + ".md')", build);
            }
        }

        private static int IndexOnce(string text, string needle)
        {
            int first = text.IndexOf(needle, StringComparison.Ordinal);
            Assert.True(first >= 0, "Không thấy: " + needle);
            Assert.Equal(-1, text.IndexOf(needle, first + needle.Length, StringComparison.Ordinal));
            return first;
        }

        private static ChatHistoryRecord Load(string data, ProjectIdentity identity)
        {
            HistoryLoadResult result = new ChatHistoryStore(data).Load(identity.HistoryCode!, identity.CreationGuid);
            Assert.Equal(HistoryLoadStatus.Loaded, result.Status);
            return result.Record!;
        }

        /// <summary>Bảng toạ độ cột kiểu Việt Nam (chấm phẩy, dấu phẩy thập phân), có ô chứa "|" và chữ có dấu.</summary>
        private static string BigCsv(int rows)
        {
            var csv = new StringBuilder("Tên;X (mm);Y (mm);Ghi chú\r\n");
            for (int i = 1; i <= rows; i++)
            {
                string note = i == 1 ? "Cột góc | trục A" : "Cột trục " + (char)('A' + i % 20) + " – tầng trệt";
                csv.Append('C').Append(i).Append(';').Append(i * 6000).Append(";1200,5;").Append(note).Append("\r\n");
            }

            return csv.ToString();
        }

        private static FirstRunStep Privacy() => new FirstRunStep(
            AIchatREVIT.Chat.Device.DeviceTexts.FirstRunStepId, AIchatREVIT.Chat.Device.DeviceTexts.FirstRunStepVersion, AIchatREVIT.Chat.Device.DeviceTexts.FirstRunTitle,
            AIchatREVIT.Chat.Device.DeviceTexts.FirstRunParagraphs("MAY", "an"), AIchatREVIT.Chat.Device.DeviceTexts.FirstRunAccept);

        /// <summary>Khung chat như trong add-in: bên trả lời bọc <see cref="GuardedChatBackend"/>, gắn gợi ý rồi gắn lịch sử.</summary>
        private sealed class Rig : IDisposable
        {
            public Rig(string dataDirectory, Func<bool>? accepted = null)
            {
                Inner = new RecordingBackend();
                Tracker = new PromptModelTracker(ToolNames.TransactionPrefix);
                Picker = new PathPicker();
                Chat = new ChatViewModel(new GuardedChatBackend(Inner, accepted ?? (() => true)), new InlineUiDispatcher(), null, new HistoryPrompts());
                Chat.AttachPromptTools(Tracker, Picker);
                History = new ChatHistoryController(new ChatHistoryStore(dataDirectory), new MemoryChatHistorySettings(true), Inner);
                Chat.AttachHistory(History);
            }

            public RecordingBackend Inner { get; }

            public PromptModelTracker Tracker { get; }

            public PathPicker Picker { get; }

            public ChatViewModel Chat { get; }

            public ChatHistoryController History { get; }

            public async Task SayAsync(string text)
            {
                Chat.InputText = text;
                Assert.True(Chat.CanSend, "Không gửi được: " + Chat.StatusText);
                Chat.Send();
                await WaitAsync(Chat.CurrentTurn);
                Assert.False(Chat.IsRunning);
            }

            /// <summary>Gửi chữ đang có trong ô nhập; lượt phải bị chặn bằng câu "đồng ý trước đã".</summary>
            public async Task SendBlockedAsync()
            {
                int before = Inner.Requests.Count;
                Assert.True(Chat.CanSend, "Không gửi được: " + Chat.StatusText);
                Chat.Send();
                await WaitAsync(Chat.CurrentTurn);
                Assert.Equal(before, Inner.Requests.Count);
                ChatMessageViewModel last = Chat.Messages.Last();
                Assert.True(last.IsError);
                Assert.Contains(FirstRunTexts.MustAcceptFirst, last.Text);
            }

            public void Dispose() => Chat.Dispose();

            private static async Task WaitAsync(Task? task)
            {
                Assert.NotNull(task);
                Assert.Same(task, await Task.WhenAny(task!, Task.Delay(TimeSpan.FromSeconds(20))));
                await task!;
            }
        }

        /// <summary>Bên trả lời giả có "nhớ phiên" (như Claude Code), ghi lại đúng chữ từng lượt nhận được.</summary>
        private sealed class RecordingBackend : IChatBackend, IChatSessionMemory
        {
            private readonly FakeSessionBackend _inner = new FakeSessionBackend();

            public List<string> Requests { get; } = new List<string>();

            public List<string?> ResumedWith => _inner.ResumedWith;

            public string ModeDescription => _inner.ModeDescription;

            public string ResumeCode => _inner.ResumeCode;

            public string? CurrentSessionId => _inner.CurrentSessionId;

            public void Restore(string? sessionId) => _inner.Restore(sessionId);

            public void ResetConversation() => _inner.ResetConversation();

            public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, System.Threading.CancellationToken cancellationToken)
            {
                lock (Requests)
                {
                    Requests.Add(request.Text);
                }

                return _inner.RunTurnAsync(request, sink, cancellationToken);
            }
        }

        private sealed class PathPicker : ITablePicker
        {
            public string? Path { get; set; }

            public string? PickTableFile() => Path;
        }
    }
}
