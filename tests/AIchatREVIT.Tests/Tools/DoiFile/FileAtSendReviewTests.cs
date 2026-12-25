using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.DoiFile
{
    /// <summary>Test độc lập thẻ "ghi vào file này?": lệnh đến muộn, Dừng, làm tiếp việc dở, đường bắt đầu lượt.</summary>
    public sealed partial class FileAtSendTests
    {
        /// <summary>Lệnh của lượt đã Dừng còn trong hàng đợi, Revit chạy SAU khi lượt mới bắt đầu: không được ghi theo file của lượt mới.</summary>
        [Fact]
        public async Task LeftOverCommandOfAnEarlierTurn_IsNotJudgedByTheNewTurnsFile()
        {
            Task<(bool Error, string Text)>? old = null;
            var release = new Action(() => { });
            _viewing = _a;
            _script.Script = async () =>
            {
                _viewing = _b;
                release = Hold();
                old = Call("create_grids", Grid);
                Assert.True(SpinWait.SpinUntil(() => _dispatcher.PendingCount == 1, TimeSpan.FromSeconds(30)));
                await Task.CompletedTask;
            };
            await Send();
            string before = string.Empty;
            (bool Error, string Text) late = (false, string.Empty);
            _script.Script = async () => // tin mới gửi khi đang ở B
            {
                release();
                late = await old!;
            };
            await Send();
            Assert.True(late.Error, late.Text);
            Assert.Contains("earlier message", late.Text);
            Assert.Empty(_b.Committed);
            Assert.Empty(_cards);
        }

        /// <summary>Bấm Dừng khi lệnh ghi còn chờ Revit: không mở thẻ sau khi đã Dừng, không ghi vào file đã đổi sang.</summary>
        [Fact]
        public async Task StoppedWhileTheCommandWaits_NoCardAfterStop_AndNothingIsWritten()
        {
            _answer = _ => 0; // nếu thẻ có hiện thì bấm đồng ý: vẫn không được ghi
            Task<(bool Error, string Text)>? call = null;
            var release = new Action(() => { });
            _script.Script = async () =>
            {
                _viewing = _b;
                release = Hold();
                call = Call("create_grids", Grid);
                await call;
            };
            _chat.InputText = "vẽ";
            _chat.Send();
            Assert.True(SpinWait.SpinUntil(() => _dispatcher.PendingCount == 1, TimeSpan.FromSeconds(30)));
            _chat.Stop();
            release();
            Assert.True(SpinWait.SpinUntil(() => call!.IsCompleted, TimeSpan.FromSeconds(30)));
            (bool error, string text) = await call!;
            Assert.True(error, text);
            Assert.Empty(_b.Committed);
            Assert.Empty(_cards);
        }

        /// <summary>"Tiếp tục việc dở" theo file việc đang làm thật sự (lệnh ghi cuối), không phải lần bấm thẻ cuối.</summary>
        [Fact]
        public async Task Continue_FollowsTheFileOfTheLastWrite_AfterGoingBackToA()
        {
            _script.Script = async () =>
            {
                _viewing = _b;
                await Ok("create_grids", Grid);
                _viewing = _a;
                await Ok("create_grids", Grid);
                throw new ChatBackendException("hết hạn mức", ChatFailureKind.UsageLimit);
            };
            _chat.InputText = "dựng nhà";
            _chat.Send();
            await _chat.CurrentTurn;
            Assert.Single(_cards);
            _script.Script = async () => await Ok("create_grids", Grid2);
            _chat.ContinueCommand.Execute(null);
            await _chat.CurrentTurn;
            Assert.Null(_script.Failure);
            Assert.Single(_cards);
        }

        /// <summary>Lượt trước không biết file (chưa mở file) thì "Làm thật" lấy file lúc bấm nút, không phải "không bao giờ hỏi".</summary>
        [Fact]
        public async Task RunForReal_AfterAPreviewWithNoFile_TakesTheFileAtThePress()
        {
            _viewing = null;
            _chat.TogglePreviewCommand.Execute(null);
            await Turn(async () =>
            {
                _viewing = _a;
                await Call("create_grids", Grid);
            });
            Assert.True(_chat.HasPreviewCard);
            _answer = _ => 1;
            _script.Script = async () =>
            {
                _viewing = _b;
                await Refused("create_grids", Grid);
            };
            _chat.RunPreviewCommand.Execute(null);
            await _chat.CurrentTurn;
            Assert.Null(_script.Failure);
            Assert.Contains("«Nhà A»", Assert.Single(_cards).Content);
        }

        /// <summary>Hai lệnh ghi cùng tới khi đã đổi file: một thẻ, "Không" thì cả hai bị từ chối.</summary>
        [Fact]
        public async Task TwoWritesAtOnce_OneCard_BothRefused()
        {
            _answer = _ => 1;
            await Turn(async () =>
            {
                _viewing = _b;
                Action release = Hold();
                Task<(bool Error, string Text)> first = Call("create_grids", Grid);
                Task<(bool Error, string Text)> second = Call("create_grids", Grid2);
                Assert.True(SpinWait.SpinUntil(() => _dispatcher.PendingCount == 2, TimeSpan.FromSeconds(30)));
                release();
                Assert.Contains("did not allow", (await first).Text);
                Assert.Contains("did not allow", (await second).Text);
            });
            Assert.Single(_cards);
            Assert.Empty(_b.Committed);
        }

        /// <summary>Mọi chỗ bắt đầu lượt trong khung chat phải mang file lúc bấm gửi; không chỗ nào khác tự dựng tin gửi đi.</summary>
        [Fact]
        public void EveryTurnStart_CarriesTheFileAtSend()
        {
            var calls = new List<string>();
            var requests = new List<string>();
            foreach (string project in new[] { "AIchatREVIT.Chat.Core", "AIchatREVIT.Chat", "AIchatREVIT.Addin" })
            {
                foreach (string file in Directory.EnumerateFiles(RepoLayout.PathOf("src", project), "*.cs", SearchOption.AllDirectories)
                    .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)))
                {
                    string code = Regex.Replace(File.ReadAllText(file), @"//.*", string.Empty);
                    foreach (Match match in Regex.Matches(code, @"(?<!void\s)\bStartTurn\s*\((?<args>[^;]*);"))
                    {
                        calls.Add(match.Groups["args"].Value.Trim());
                    }

                    requests.AddRange(Regex.Matches(code, @"new\s+ChatTurnRequest\s*\([^;]*;").Cast<Match>().Select(m => m.Value));
                }
            }

            // 25/12/2026: thêm đúng một đường bắt đầu lượt, lượt add-in tự làm tiếp ở chế độ "Tự động" (mang file của lượt trước).
            Assert.Equal(6, calls.Count);
            Assert.All(calls, args => Assert.Matches(@"(CaptureDocument\(\)|,\s*document)\)$", args));
            Assert.Contains("Document = turn.Document", Assert.Single(requests));
        }

        private async Task Send()
        {
            _chat.InputText = "làm đi";
            _chat.Send();
            await _chat.CurrentTurn;
            Assert.Null(_script.Failure);
        }

        /// <summary>Revit "bận": lệnh nằm trong hàng đợi tới khi gọi hàm trả về.</summary>
        private Action Hold()
        {
            Action raise = _main.OnRaise!;
            _main.OnRaise = () => { };
            return () =>
            {
                _main.OnRaise = raise;
                _main.RunAndWait(() => _dispatcher.Drain(_viewing!));
            };
        }
    }
}
