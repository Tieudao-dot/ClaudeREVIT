using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Lv1At
{
    /// <summary>Nơi hiện thẻ giả: ghi lại yêu cầu, trả lời theo kịch bản (hoặc không bao giờ trả lời).</summary>
    internal sealed class ScriptedSurface : IApprovalSurface
    {
        private int _active;
        private int _maxActive;

        public Func<ApprovalRequest, CancellationToken, Task<ApprovalResponse>?> OnPresent { get; set; } =
            (request, cancel) => Task.FromResult(new ApprovalResponse(0, false));

        public List<ApprovalRequest> Requests { get; } = new List<ApprovalRequest>();

        public int PresentCalls => Requests.Count;

        public int MaxActive => _maxActive;

        public CancellationToken LastCancel { get; private set; }

        public Task<ApprovalResponse>? Present(ApprovalRequest request, CancellationToken cancel)
        {
            lock (Requests)
            {
                Requests.Add(request);
            }

            LastCancel = cancel;
            int now = Interlocked.Increment(ref _active);
            int seen;
            while (now > (seen = Volatile.Read(ref _maxActive)) && Interlocked.CompareExchange(ref _maxActive, now, seen) != seen)
            {
            }

            Task<ApprovalResponse>? task = OnPresent(request, cancel);
            if (task == null)
            {
                Interlocked.Decrement(ref _active);
                return null;
            }

            task.ContinueWith(_ => Interlocked.Decrement(ref _active), TaskScheduler.Default);
            return task;
        }

        public static ScriptedSurface Answering(int choice, bool isChecked = false) =>
            new ScriptedSurface { OnPresent = (r, c) => Task.FromResult(new ApprovalResponse(choice, isChecked)) };

        public static ScriptedSurface Silent() =>
            new ScriptedSurface { OnPresent = (r, c) => new TaskCompletionSource<ApprovalResponse>().Task };
    }

    /// <summary>
    /// Đợt LV1: <see cref="ApprovalBroker"/> (người trung gian giữa cổng an toàn và thẻ trong khung chat). Mọi chuyện bất thường (không có
    /// khung chat, khung đóng, lỗi, hết giờ, số nút ngoài tầm) là "Không": không có đường nào tự đồng ý.
    /// </summary>
    public sealed class ApprovalBrokerTests
    {
        private static WriteIntent Many() => new WriteIntent(ToolNames.CreateWalls, 60, false, "Vẽ 60 tường.");

        private static WriteIntent Delete() => new WriteIntent(ToolNames.DeleteElements, 2, true, "Claude muốn xoá 2 phần tử khỏi mô hình.");

        [Fact]
        public void NoSurfaceAttached_IsNo()
        {
            var broker = new ApprovalBroker(TimeSpan.FromSeconds(5));
            Assert.False(broker.Confirm(Delete()));
            Assert.Equal(ImageConsentAnswer.No, broker.Ask(new ImageConsentRequest("Level 1", 1600)));
        }

        [Fact]
        public void YesNoAndNothing()
        {
            foreach ((int choice, bool expected) in new[] { (0, true), (1, false), (-1, false), (2, false), (99, false) })
            {
                var broker = new ApprovalBroker(TimeSpan.FromSeconds(5));
                broker.Attach(ScriptedSurface.Answering(choice), () => true);
                Assert.Equal(expected, broker.Confirm(Many()));
            }
        }

        [Fact]
        public void TheCardCarriesTheExactTextsAndYesNoButtons_NoIsTheDefault()
        {
            var surface = ScriptedSurface.Answering(0);
            var broker = new ApprovalBroker(TimeSpan.FromSeconds(5));
            broker.Attach(surface, () => true);
            Assert.True(broker.Confirm(Many()));
            ApprovalRequest card = Assert.Single(surface.Requests);
            ConfirmationText expected = SafetyTexts.Confirmation(Many());
            Assert.Equal(expected.Instruction, card.Instruction);
            Assert.Equal(expected.Content, card.Content);
            Assert.Equal(new[] { "Đồng ý", "Không" }, card.Choices.ToArray());
            Assert.Equal(1, card.DeclineIndex);
            Assert.Null(card.CheckBoxText);
        }

        [Fact]
        public void PaneClosedAndCannotOpen_IsNo_AndNoCardIsShown()
        {
            var surface = ScriptedSurface.Answering(0);
            var broker = new ApprovalBroker(TimeSpan.FromSeconds(5));
            broker.Attach(surface, () => false);
            Assert.False(broker.Confirm(Delete()));
            Assert.Equal(0, surface.PresentCalls);

            broker.Attach(surface, () => throw new InvalidOperationException("Revit lỗi"));
            Assert.False(broker.Confirm(Delete()));
            Assert.Equal(0, surface.PresentCalls);
        }

        [Fact]
        public void PaneClosedButReopened_ShowsTheCard()
        {
            var surface = ScriptedSurface.Answering(0);
            var broker = new ApprovalBroker(TimeSpan.FromSeconds(5));
            bool shown = false;
            broker.Attach(surface, () => { shown = true; return true; });
            Assert.True(broker.Confirm(Delete()));
            Assert.True(shown);
        }

        [Fact]
        public void SurfaceThatCannotShow_ThrowsOrWaiterThrows_IsNo()
        {
            var broker = new ApprovalBroker(TimeSpan.FromSeconds(5));
            broker.Attach(new ScriptedSurface { OnPresent = (r, c) => null }, () => true);
            Assert.False(broker.Confirm(Delete()));

            broker.Attach(new ScriptedSurface { OnPresent = (r, c) => throw new InvalidOperationException("lỗi") }, () => true);
            Assert.False(broker.Confirm(Delete()));

            broker.Attach(ScriptedSurface.Answering(0), () => true);
            broker.UseWaiter(new ThrowingWaiter());
            Assert.False(broker.Confirm(Delete()));
        }

        [Fact]
        public void NobodyAnswers_TimesOut_IsNo_AndTheCardIsWithdrawn()
        {
            var surface = ScriptedSurface.Silent();
            var broker = new ApprovalBroker(TimeSpan.FromMilliseconds(250));
            broker.Attach(surface, () => true);
            Assert.False(broker.Confirm(Delete()));
            Assert.True(surface.LastCancel.IsCancellationRequested, "thẻ phải bị gỡ khi hết giờ");
        }

        [Fact]
        public void TwoRequestsAtOnce_ShowOneCardAtATime()
        {
            var releases = new List<TaskCompletionSource<ApprovalResponse>>();
            var surface = new ScriptedSurface
            {
                OnPresent = (r, c) =>
                {
                    var tcs = new TaskCompletionSource<ApprovalResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
                    lock (releases)
                    {
                        releases.Add(tcs);
                    }

                    return tcs.Task;
                },
            };
            var broker = new ApprovalBroker(TimeSpan.FromSeconds(60));
            broker.Attach(surface, () => true);
            Task<bool> a = Task.Run(() => broker.Confirm(Delete()));
            Task<bool> b = Task.Run(() => broker.Confirm(Many()));
            Assert.True(SpinWait.SpinUntil(() => surface.PresentCalls >= 1, TimeSpan.FromSeconds(30)));
            Thread.Sleep(200);
            Assert.Equal(1, surface.PresentCalls); // thẻ thứ hai chờ thẻ thứ nhất
            lock (releases)
            {
                releases[0].SetResult(new ApprovalResponse(0, false));
            }

            Assert.True(SpinWait.SpinUntil(() => surface.PresentCalls >= 2, TimeSpan.FromSeconds(30))); // máy tải nặng (CI) có thể chậm hơn 5 giây
            Assert.True(SpinWait.SpinUntil(() => { lock (releases) { return releases.Count >= 2; } }, TimeSpan.FromSeconds(30))); // PresentCalls tăng trước khi OnPresent ghi thẻ vào danh sách
            lock (releases)
            {
                releases[1].SetResult(new ApprovalResponse(1, false));
            }

            Assert.True(Task.WaitAll(new Task[] { a, b }, TimeSpan.FromSeconds(30)));
            Assert.NotEqual(a.Result, b.Result); // mỗi lệnh nhận đúng câu trả lời của thẻ của mình
        }

        [Fact]
        public void ImageCard_HasThreeButtons_NoIsDefault_CheckBoxTurnsOff_AndEverythingOddIsNo()
        {
            var surface = ScriptedSurface.Answering(0);
            var broker = new ApprovalBroker(TimeSpan.FromSeconds(5));
            broker.Attach(surface, () => true);
            Assert.Equal(ImageConsentAnswer.ThisTime, broker.Ask(new ImageConsentRequest("Level 1", 1600)));
            ApprovalRequest card = Assert.Single(surface.Requests);
            Assert.Equal(new[] { ImageConsentTexts.AllowThisTime, ImageConsentTexts.AllowUntilRevitCloses, ImageConsentTexts.Decline }, card.Choices.ToArray());
            Assert.Equal(2, card.DeclineIndex);
            Assert.Equal(ImageConsentTexts.TurnOffCheckBox, card.CheckBoxText);
            Assert.Equal(ImageConsentTexts.Instruction("Level 1"), card.Instruction);
            Assert.Equal(string.Empty, card.Content); // 15/12/2026: thẻ hỏi ảnh chỉ còn câu hỏi và các nút, không có dòng chữ nhỏ
            Assert.Empty(card.Lines);

            foreach ((int choice, bool isChecked, ImageConsentAnswer expected) in new[]
            {
                (0, false, ImageConsentAnswer.ThisTime),
                (1, false, ImageConsentAnswer.UntilRevitCloses),
                (2, false, ImageConsentAnswer.No),
                (0, true, ImageConsentAnswer.TurnOff),
                (2, true, ImageConsentAnswer.TurnOff),
                (-1, true, ImageConsentAnswer.No), // hết giờ / huỷ: không bao giờ tắt hẳn hay cho xem
                (7, false, ImageConsentAnswer.No),
            })
            {
                var b = new ApprovalBroker(TimeSpan.FromSeconds(5));
                b.Attach(ScriptedSurface.Answering(choice, isChecked), () => true);
                Assert.Equal(expected, b.Ask(new ImageConsentRequest("v", 800)));
            }
        }

        [Fact]
        public void TheBrokerHasNoWayToAnswerForTheUser()
        {
            // Chỉ có Attach / UseWaiter (do add-in gọi lúc dựng khung chat), Confirm và Ask: không có hàm nào trả "đồng ý" thay khách.
            string[] methods = typeof(ApprovalBroker).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                .Where(m => !m.IsSpecialName).Select(m => m.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray();
            // ConfirmFileSwitch (24/12/2026): thêm một câu HỎI khách ("ghi vào file này?"), cũng chỉ nút trên thẻ trả lời.
            Assert.Equal(new[] { "Ask", "Ask", "Attach", "Confirm", "ConfirmFileSwitch", "UseWaiter" }, methods);
            Assert.DoesNotContain(typeof(ApprovalBroker).GetProperties(), p => p.CanWrite);
            Assert.True(typeof(ApprovalBroker).IsSealed);
            Assert.Throws<ArgumentOutOfRangeException>(() => new ApprovalRequest("t", "i", "c", new string[0], new[] { "a" }, 3));
        }

        private sealed class ThrowingWaiter : IApprovalWaiter
        {
            public bool Wait(Task task, TimeSpan timeout) => throw new InvalidOperationException("không chờ được");
        }
    }
}
