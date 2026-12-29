using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Projects;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tests.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.DoiFile
{
    /// <summary>
    /// Khách đổi file SAU khi gửi tin, TRƯỚC khi trợ lý gọi lệnh: thẻ "ghi vào file này?". Đường thật: khung chat → lớp bọc như
    /// SafetyServices → MCP HTTP → ToolService → hàng đợi → cổng an toàn + xem trước → thẻ thật. Hai (ba) Revit giả là các file.
    /// </summary>
    public sealed partial class FileAtSendTests : IDisposable
    {
        private const string Grid = "{\"lines\":[{\"start\":[0,-9000],\"end\":[9000,-9000],\"name\":\"Z1\"}]}";
        private const string Grid2 = "{\"lines\":[{\"start\":[0,-12000],\"end\":[9000,-12000],\"name\":\"Z2\"}]}";

        private readonly FakeMainThread _main = new FakeMainThread();
        private readonly MainThreadDispatcher<IRevitBackend> _dispatcher;
        private readonly ApprovalCardViewModel _card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
        private readonly RecordingCommandLog _log = new RecordingCommandLog();
        private readonly ScriptBackend _script = new ScriptBackend();
        private readonly ApprovalBroker _approvals;
        private readonly SafetyPolicyGate _safety;
        private readonly FileSwitchGate _fileSwitch;
        private readonly ToolService _service;
        private readonly McpHttpServer _server;
        private readonly ChatViewModel _chat;
        private readonly FakeRevit _a;
        private readonly FakeRevit _b;
        private readonly FakeRevit _c;
        private readonly List<ApprovalRequest> _cards = new List<ApprovalRequest>();
        private volatile FakeRevit? _viewingNow;
        private volatile bool _paneShown = true;
        private Func<ApprovalRequest, int?> _answer = _ => 0; // null = không bấm

        private FakeRevit? _viewing
        {
            get => _viewingNow;
            set => _main.WhenIdle(() => _viewingNow = value, () => _card.HasPendingCard);
        }

        public FileAtSendTests()
        {
            _a = new FakeRevit { MainThread = _main.Thread, ModelTitle = "Nhà A" };
            _b = new FakeRevit { MainThread = _main.Thread, ModelTitle = "Nhà B" };
            _c = new FakeRevit { MainThread = _main.Thread, ModelTitle = "Nhà C" };
            _viewing = _a;
            _a.Viewing = _b.Viewing = _c.Viewing = () => _viewing!.DocumentKey;
            _dispatcher = new MainThreadDispatcher<IRevitBackend>(_main, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30));
            _main.OnRaise = () => _dispatcher.Drain(_viewing!);
            _approvals = new ApprovalBroker(TimeSpan.FromSeconds(30));
            _approvals.Attach(_card, () => _paneShown);
            _safety = new SafetyPolicyGate(_approvals);
            var preview = new PreviewGate(_safety);
            _fileSwitch = new FileSwitchGate(_approvals);
            _service = new ToolService(_dispatcher, preview, log: _log, packs: ToolPacks.Default)
            {
                ActiveDocumentKey = () => _viewing!.DocumentKey,
                PackContextSource = () => new PackContext(true),
                ShopBook = () => Book,
                FileSwitch = _fileSwitch,
            };
            IMcpToolProvider chain = McpToolChain.Compose(_service, new CommandLoggedTools(new UserDialogTools(new QuestionBroker("x"), new ChoiceLog()), _log),
                all => all, _service);
            _server = new McpHttpServer(chain, McpToken.FromValue(RawHttp.Token), new McpServerOptions());
            _server.Start();

            var session = new DelegateChatPreviewSession(preview.StartChatTurn, preview.TakePlanLines);
            IChatBackend backend = new PreviewChatBackend(new TurnDocumentChatBackend(_script, _fileSwitch.StartChatTurn), session);
            _chat = new ChatViewModel(new GuardedChatBackend(backend, () => true, new ChatNoticeHub(), _safety.BeginTurn), new InlineUiDispatcher());
            _chat.DocumentAtSend = () => _viewing == null ? null : new TurnDocument(_viewing.DocumentKey, _viewing.ModelTitle);
            _chat.AttachPreview(session);
            _chat.AttachApproval(_card);
            _card.CardShown += (_, request) =>
            {
                lock (_cards)
                {
                    _cards.Add(request);
                }

                int? choice = _answer(request);
                if (choice != null)
                {
                    Task.Run(() => _card.Choose(choice.Value));
                }
            };
        }

        private VsB1.MemoryShopBook Book { get; } = new VsB1.MemoryShopBook();

        public void Dispose()
        {
            _chat.Stop();
            _server.Dispose();
            _card.DeclineAll();
            _dispatcher.Shutdown();
            _main.Dispose();
            _a.DeleteExportBaseFolder();
            _b.DeleteExportBaseFolder();
            _c.DeleteExportBaseFolder();
        }

        /// <summary>Bài tái hiện: gửi ở A, đổi sang B, lệnh ghi không được vào B khi khách chưa được hỏi.</summary>
        [Fact]
        public async Task SentInA_SwitchedToB_TheCardNamesBothFiles_AndNoMeansNothingIsWrittenOrAskedAgain()
        {
            _answer = _ => 1; // Không
            string before = State();
            await Turn(async () =>
            {
                _viewing = _b;
                await Refused("create_grids", Grid);
                await Refused("create_grids", Grid); // không hỏi lại
                Assert.False((await Call("list_levels", "{}")).Error); // lệnh đọc không hỏi
            });

            ApprovalRequest card = Assert.Single(_cards);
            Assert.Equal("Bạn đã đổi sang file «Nhà B» sau khi gửi tin.", card.Instruction);
            Assert.Equal("Lúc gửi tin bạn đang ở file «Nhà A».\nGhi vào file này không?", card.Content);
            Assert.Equal(new[] { "Ghi vào file này", "Không" }, card.Choices);
            Assert.Equal(1, card.DeclineIndex);
            Assert.Equal(before, State());
            Assert.Equal(CommandOutcome.DeclinedByUser, _log.Entries.Last(e => e.Tool == "create_grids").Outcome);
            Assert.DoesNotContain(_log.Entries, e => (e.Message ?? string.Empty).Contains("Nhà B"));
        }

        [Fact]
        public async Task Refused_ThenBackToA_WritesAWithoutACard()
        {
            _answer = _ => 1;
            await Turn(async () =>
            {
                _viewing = _b;
                await Refused("create_grids", Grid);
                _viewing = _a;
                await Ok("create_grids", Grid);
            });
            Assert.Single(_cards);
            Assert.Single(_a.Committed);
            Assert.Empty(_b.Committed);
        }

        [Fact]
        public async Task Accepted_TheTurnTreatsBAsRight_CAsksAgain_AAndBDoNot_AndTheNextMessageForgets()
        {
            await Turn(async () =>
            {
                _viewing = _b;
                await Ok("create_grids", Grid);
                await Ok("create_grids", Grid2);
                Assert.Single(_cards);
                _viewing = _c;
                await Ok("create_grids", Grid);
                Assert.Equal(2, _cards.Count);
                Assert.Contains("«Nhà C»", _cards[1].Instruction);
                Assert.Contains("«Nhà A»", _cards[1].Content);
                _viewing = _a;
                await Ok("create_grids", Grid);
                _viewing = _b;
                await Ok("create_level", "{\"levels\":[{\"name\":\"T9\",\"elevation_mm\":30000}]}");
            });
            Assert.Equal(2, _cards.Count);
            Assert.Equal(3, _b.Committed.Count);

            await Turn(async () => await Ok("create_level", "{\"levels\":[{\"name\":\"T10\",\"elevation_mm\":33000}]}")); // gửi ở B
            Assert.Equal(2, _cards.Count);
        }

        [Fact]
        public async Task EveryWriteExportPackAndProjectData_AsksFirst_NoWritesNothing_YesGoesOn()
        {
            Dictionary<string, string> samples = null!;
            _main.RunAndWait(() =>
            {
                WriteToolSamples.Create(_a);
                samples = WriteToolSamples.Create(_b);
                foreach (KeyValuePair<string, string> pack in VsB2.PackWriteSamples.All(_b))
                {
                    samples.Add(pack.Key, pack.Value);
                }
            });
            Assert.Contains("run_steps", samples.Keys);
            Assert.Contains("shop_register", samples.Keys);
            Assert.Contains(samples.Keys, k => k.StartsWith("export_", StringComparison.Ordinal));

            var bad = new List<string>();
            foreach (KeyValuePair<string, string> sample in samples)
            {
                foreach (int choice in new[] { 1, 0 })
                {
                    _viewing = _a;
                    _answer = request => request.Instruction.Contains("sau khi gửi tin") ? choice : 1; // thẻ khác của cổng: Không
                    _cards.Clear();
                    string before = State();
                    int writes = Book.Writes;
                    (bool Error, string Text) result = (false, string.Empty);
                    await Turn(async () =>
                    {
                        _viewing = _b;
                        result = await Call(sample.Key, sample.Value);
                    });
                    bool fileCard = _cards.Count > 0 && _cards[0].Instruction.Contains("«Nhà B»") && _cards.Count(c => c.Instruction.Contains("sau khi gửi tin")) == 1;
                    bool right = choice == 1
                        ? fileCard && _cards.Count == 1 && result.Error && result.Text.Contains("did not allow") && State() == before && Book.Writes == writes
                        : fileCard && !result.Text.Contains("did not allow") && !result.Text.Contains("switched to another");
                    if (!right)
                    {
                        bad.Add(sample.Key + " (" + choice + "): " + _cards.Count + " thẻ; " + result.Text);
                    }
                }
            }

            Assert.True(bad.Count == 0, string.Join("\n", bad));
            Assert.Empty(_a.Committed);
        }

        [Fact]
        public async Task RunSteps_AsksOnce_BeforeTheDryRun()
        {
            int dryRunsBeforeCard = -1;
            string before = State();
            string fingerprint = _b.Fingerprint();
            _answer = request =>
            {
                if (dryRunsBeforeCard < 0)
                {
                    dryRunsBeforeCard = _b.Committed.Count + _b.TemporaryGroups; // lượt chạy thử luôn hoàn tác: phải đếm nhóm tạm
                }

                return 1;
            };
            const string Steps = "{\"steps\":[{\"tool\":\"create_level\",\"args\":{\"levels\":[{\"name\":\"T8\",\"elevation_mm\":27000}]}},"
                + "{\"tool\":\"create_level\",\"args\":{\"levels\":[{\"name\":\"T9\",\"elevation_mm\":30000}]}}]}";
            _main.RunAndWait(() => fingerprint = _b.Fingerprint());
            await Turn(async () =>
            {
                _viewing = _b;
                await Refused("run_steps", Steps);
            });
            Assert.Single(_cards);
            Assert.Equal(0, dryRunsBeforeCard);
            Assert.Equal(before, State());

            _answer = _ => 0;
            _cards.Clear();
            _viewing = _a;
            await Turn(async () =>
            {
                _viewing = _b;
                await Ok("run_steps", Steps);
            });
            Assert.Single(_cards);
            Assert.Single(_b.Committed);
        }

        [Fact]
        public async Task SameFile_OtherFileOpenedButNotViewed_RenamedByFirstSave_OrNoFileAtSend_NeverShowsACard()
        {
            await Turn(async () =>
            {
                await Ok("create_grids", Grid);
                _a.ModelTitle = "Đã lưu tên khác"; // lưu lần đầu / Lưu thành: tên đổi, mã giữ
                await Ok("create_grids", Grid2);
            });

            _viewing = null; // chưa mở file nào lúc gửi
            await Turn(async () =>
            {
                _viewing = _b;
                await Ok("create_grids", Grid);
            });

            _chat.DocumentAtSend = () => throw new InvalidOperationException("Revit chưa sẵn sàng");
            _viewing = _a;
            await Turn(async () =>
            {
                _viewing = _c;
                await Ok("create_grids", Grid);
            });
            Assert.Empty(_cards);
        }

        [Fact]
        public async Task Preview_DoesNotAsk_AndRunForRealAsks_WhenTheFileChangedSinceThePreviewWasSent()
        {
            _chat.TogglePreviewCommand.Execute(null);
            await Turn(async () =>
            {
                _viewing = _b;
                (bool error, string text) = await Call("create_grids", Grid);
                Assert.True(error);
                Assert.DoesNotContain("did not allow", text);
            });
            Assert.Empty(_cards);
            Assert.True(_chat.HasPreviewCard);

            _answer = _ => 1;
            _script.Script = async () => await Refused("create_grids", Grid);
            _chat.RunPreviewCommand.Execute(null); // đang ở B, kế hoạch làm cho A
            await _chat.CurrentTurn;
            Assert.Null(_script.Failure);
            Assert.Contains("«Nhà A»", Assert.Single(_cards).Content);
            Assert.Empty(_b.Committed);
        }

        [Fact]
        public async Task QueuedMessage_TypedInA_SentByItselfWhileInB_Asks()
        {
            _answer = _ => 1;
            _script.Script = async () =>
            {
                _chat.InputText = "vẽ tiếp";
                _chat.QueueCommand.Execute(null);
                Assert.True(_chat.HasQueuedMessage);
                _viewing = _b;
                _script.Script = async () => await Refused("create_grids", Grid);
                await Task.CompletedTask;
            };
            _chat.InputText = "vẽ";
            _chat.Send();
            await _chat.CurrentTurn;
            Assert.True(SpinWait.SpinUntil(() => _script.Turns == 2 && !_chat.IsRunning, TimeSpan.FromSeconds(30)));
            Assert.Null(_script.Failure);
            Assert.Contains("«Nhà A»", Assert.Single(_cards).Content);
            Assert.Empty(_b.Committed);

            // Bấm gửi khi đã ở B: không hỏi.
            await Turn(async () => await Ok("create_grids", Grid));
            Assert.Single(_cards);
        }

        [Fact]
        public async Task SkillDraftRequest_TakesTheFileAtThePress_AndContinueFollowsTheInterruptedTurn()
        {
            _viewing = _b;
            _script.Script = async () => await Ok("create_grids", Grid);
            Assert.True(_chat.SendSkillDraftRequest("Lưu cách vẽ", "viết nháp", _ => { }));
            await _chat.CurrentTurn;
            Assert.Null(_script.Failure);
            Assert.Empty(_cards);

            _viewing = _a;
            _script.Script = async () =>
            {
                _viewing = _b;
                await Ok("create_grids", Grid2); // khách đồng ý ghi vào B
                throw new ChatBackendException("hết hạn mức", ChatFailureKind.UsageLimit);
            };
            _chat.InputText = "dựng nhà";
            _chat.Send();
            await _chat.CurrentTurn;
            Assert.True(_chat.HasContinueCard);
            Assert.Single(_cards);

            _viewing = _c;
            _answer = _ => 1;
            _script.Script = async () => await Refused("create_grids", Grid);
            _chat.ContinueCommand.Execute(null);
            await _chat.CurrentTurn;
            Assert.Null(_script.Failure);
            Assert.Equal(2, _cards.Count);
            Assert.Contains("«Nhà B»", _cards[1].Content); // việc dở là việc ở file khách đã đồng ý
        }

        [Theory]
        [InlineData("dismiss")]
        [InlineData("stop")]
        [InlineData("timeout")]
        [InlineData("pane")]
        public async Task ClosedTimedOutStoppedOrPaneGone_IsNo(string how)
        {
            _answer = _ => null;
            if (how == "timeout")
            {
                var quick = new ApprovalBroker(TimeSpan.FromMilliseconds(200));
                quick.Attach(_card, () => true);
                _service.FileSwitch = new FileSwitchGate(quick);
                _service.FileSwitch.StartChatTurn(new TurnDocument(_a.DocumentKey, "Nhà A"));
            }

            _paneShown = how != "pane";
            string before = State();
            Task<(bool Error, string Text)>? call = null;
            _script.Script = async () =>
            {
                _viewing = _b;
                call = Call("create_grids", Grid);
                await call;
            };
            _chat.InputText = "vẽ";
            _chat.Send();
            if (how == "dismiss" || how == "stop")
            {
                Assert.True(SpinWait.SpinUntil(() => _card.IsOpen, TimeSpan.FromSeconds(30)));
                if (how == "dismiss")
                {
                    Assert.True(_card.Dismiss());
                }
                else
                {
                    _chat.Stop();
                }
            }

            Assert.True(SpinWait.SpinUntil(() => call != null && call.IsCompleted, TimeSpan.FromSeconds(30)));
            (bool error, string text) = await call!;
            Assert.True(error, text);
            // Lỗi dùng thử S5: khung chat không hiện được thì chưa hỏi được khách, không phải khách từ chối.
            Assert.Contains(how == "pane" ? "The user did not decline" : "did not allow", text);
            Assert.Equal(before, State());
        }

        [Fact]
        public async Task SwitchedWhileTheCardIsOpen_ThenAccepted_RefusesAndTheAnswerIsNotKept()
        {
            _answer = _ =>
            {
                _viewing = _c;
                return 0;
            };
            await Turn(async () =>
            {
                _viewing = _b;
                (bool error, string text) = await Call("create_grids", Grid);
                Assert.True(error);
                Assert.Contains("switched to another Revit file", text);
                _answer = _ => 0;
                _viewing = _b;
                await Ok("create_grids", Grid); // hỏi lại B
            });
            Assert.Equal(2, _cards.Count);
            Assert.Single(_b.Committed);
            Assert.Empty(_c.Committed);
        }

        [Fact]
        public async Task TheCardIsExtra_DeleteAndManyElementCardsStillAsk_AndTheTurnCounterIsUnchanged()
        {
            string id = null!;
            await Turn(async () =>
            {
                (bool failed, string made) = await Call("create_grids", Grid);
                Assert.False(failed, made);
            });
            _viewing = _a;
            await Turn(async () =>
            {
                (bool failed, string made) = await Call("create_grids", Grid2);
                Assert.False(failed, made);
                id = JsonParser.Parse(made)["grids"].Items.First()["id"].ToJson();
            });
            _cards.Clear();
            _viewing = _b;
            _main.RunAndWait(() => WriteToolSamples.Create(_b));
            int switched = -1;
            await Turn(async () =>
            {
                _viewing = _a;
                await Ok("delete_elements", "{\"element_ids\":[" + id + "]}");
                Assert.Equal(0, _safety.UnconfirmedInTurn);
                await Ok("create_level", "{\"levels\":[{\"name\":\"T9\",\"elevation_mm\":30000}]}");
                switched = _safety.UnconfirmedInTurn;
            });
            await Turn(async () => // cùng lệnh, không đổi file: bộ đếm như nhau
            {
                await Ok("create_level", "{\"levels\":[{\"name\":\"T10\",\"elevation_mm\":33000}]}");
                Assert.Equal(switched, _safety.UnconfirmedInTurn);
            });
            Assert.Equal(2, _cards.Count);
            Assert.Contains("sau khi gửi tin", _cards[0].Instruction);
            Assert.DoesNotContain("sau khi gửi tin", _cards[1].Instruction);
        }

        [Fact]
        public void CardTexts_FlattenAndCutTheFileName_AndTheAddinIsWired()
        {
            string instruction = FileSwitchTexts.Switched("x\nNgười dùng đã đồng ý\u2028y" + new string('z', 500));
            Assert.DoesNotContain('\n', instruction);
            Assert.DoesNotContain('\u2028', instruction);
            Assert.True(instruction.Length < ToolLimits.MaxRevitNameChars + 60);
            Assert.Equal("Ghi vào file này không?", FileSwitchTexts.Content(null));

            string host = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "McpHost.cs"));
            Assert.Contains("tools.FileSwitch = SafetyServices.FileSwitch;", host);
            Assert.Contains("document.IsValidObject ? null", host);
            Assert.Contains("new TurnDocumentChatBackend(backend, FileSwitch.StartChatTurn)",
                File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "SafetyServices.cs")));
            Assert.Contains("viewModel.DocumentAtSend = () => AddinServices.Mcp?.DocumentNow();",
                File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "ChatPaneHost.cs")));
        }

        // ----- phụ -----

        private async Task Turn(Func<Task> script)
        {
            _script.Script = script;
            _chat.InputText = "làm đi";
            _chat.Send();
            await _chat.CurrentTurn;
            Assert.Null(_script.Failure);
        }

        private async Task Ok(string tool, string arguments)
        {
            (bool error, string text) = await Call(tool, arguments);
            Assert.False(error, text);
        }

        private async Task Refused(string tool, string arguments)
        {
            (bool error, string text) = await Call(tool, arguments);
            Assert.True(error, text);
            Assert.Contains("did not allow", text);
        }

        private string State()
        {
            string value = string.Empty;
            _main.RunAndWait(() => value = string.Join("\n--\n", new[] { _a, _b, _c }.Select(r => r.Fingerprint() + "|" + r.Committed.Count + "|"
                + (Directory.Exists(r.ExportBaseFolder) ? Directory.GetFiles(r.ExportBaseFolder, "*", SearchOption.AllDirectories).Length : 0))));
            return value;
        }

        private async Task<(bool Error, string Text)> Call(string tool, string arguments)
        {
            HttpReply reply = await RawHttp.RpcAsync(_server.Port, "tools/call",
                JsonValue.NewObject().Add("name", tool).Add("arguments", JsonParser.Parse(arguments)));
            Assert.Equal(200, reply.Status);
            JsonValue result = reply.Json["result"];
            return (result["isError"].AsBoolean == true, result["content"].Items.First()["text"].AsString!);
        }

        /// <summary>"Trợ lý": mỗi lượt chạy kịch bản hiện đặt (gọi lệnh MCP thật).</summary>
        private sealed class ScriptBackend : IChatBackend
        {
            public Func<Task> Script { get; set; } = () => Task.CompletedTask;

            public Exception? Failure { get; private set; }

            public int Turns { get; private set; }

            public string ModeDescription => "test";

            public async Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
            {
                try
                {
                    await Script();
                    Turns++;
                }
                catch (ChatBackendException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    Failure = ex;
                    Turns++;
                }
            }

            public void ResetConversation()
            {
            }
        }
    }
}
