using System;
using System.Collections.Generic;
using System.IO;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Tests.Agent;
using Xunit;

namespace AIchatREVIT.Tests.Chat
{
    /// <summary>Đợt UX 3, sửa L1 và L2: chỉ cuộn về đầu lúc khối "Bắt đầu nhanh" vừa hiện; khối đang hiện thì ẩn "↓ Có tin mới".</summary>
    public sealed class Ux3QuickStartTests
    {
        [Fact]
        public void ScrollsToTop_OnlyWhenTheBlockGoesFromHiddenToShown()
        {
            var follow = new QuickStartFollow(false);
            Assert.False(follow.Appeared(false));
            Assert.True(follow.Appeared(true));
            Assert.False(follow.Appeared(true)); // báo lại, không đổi
            Assert.False(follow.Appeared(false));
            Assert.True(follow.Appeared(true)); // hiện lại
        }

        [Fact]
        public void BlockAlreadyShownWhenThePaneAttaches_DoesNotScroll()
        {
            var follow = new QuickStartFollow(true);
            Assert.False(follow.Appeared(true));
            Assert.False(follow.Appeared(false));
            Assert.True(follow.Appeared(true));
        }

        [Fact]
        public void RepeatedNotificationsFromTheViewModel_DoNotScroll_ButComingBackDoes()
        {
            using var chat = new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher());
            chat.SavePrompt("vẽ tường");
            Assert.True(chat.ShowQuickStart);

            var follow = new QuickStartFollow(chat.ShowQuickStart);
            var notified = new List<bool>(); // mỗi lần báo: có cuộn về đầu không
            chat.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(ChatViewModel.ShowQuickStart))
                {
                    notified.Add(follow.Appeared(chat.ShowQuickStart));
                }
            };

            chat.SavedPrompts[0].RemoveCommand.Execute(null); // nút "Bỏ" nằm ngay trong khối
            Assert.True(chat.ShowQuickStart);
            Assert.NotEmpty(notified);
            Assert.DoesNotContain(true, notified);

            notified.Clear();
            chat.InputText = "x";
            Assert.False(chat.ShowQuickStart);
            Assert.DoesNotContain(true, notified);
            chat.InputText = string.Empty;
            Assert.Single(notified.FindAll(scroll => scroll));
        }

        [Theory]
        [InlineData(false, false, false)]
        [InlineData(false, true, false)]
        [InlineData(true, false, true)]
        [InlineData(true, true, false)]
        public void NewMessagesButton_IsHiddenWhileTheBlockIsShown(bool hasUnseen, bool quickStartShown, bool expected)
        {
            Assert.Equal(expected, QuickStartFollow.ShowNewMessagesButton(hasUnseen, quickStartShown));
        }

        [Fact]
        public void ThePaneUsesBothRules()
        {
            string pane = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "ChatPane.xaml.cs"));
            Assert.Contains("_quickStart = new QuickStartFollow(viewModel.ShowQuickStart)", pane);
            Assert.Contains("if (_quickStart.Appeared(ViewModel.ShowQuickStart))", pane);
            Assert.Contains("QuickStartFollow.ShowNewMessagesButton(_follower.HasUnseen, ViewModel.ShowQuickStart)", pane);
            // Đổi trạng thái khối cũng phải tính lại nút, không chỉ khi có tin mới.
            int changed = pane.IndexOf("if (e.PropertyName == nameof(ChatViewModel.ShowQuickStart))", StringComparison.Ordinal);
            int running = pane.IndexOf("if (e.PropertyName == nameof(ChatViewModel.IsRunning))", StringComparison.Ordinal);
            Assert.InRange(changed, 0, running);
            Assert.Contains("UpdateNewMessagesButton();", pane.Substring(changed, running - changed));
            Assert.Equal(2, pane.Split(new[] { "ScrollToTop()" }, StringSplitOptions.None).Length); // chỉ một chỗ cuộn về đầu
        }
    }
}
