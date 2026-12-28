using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Lv1Tb
{
    /// <summary>
    /// Đợt LV1-TB: quét mã để giữ luật "mọi thông báo và hỏi xác nhận của add-in nằm trong khung chat". Cửa sổ ngoài còn lại là danh sách đóng,
    /// mỗi chỗ có lý do (<c>docs/ban-giao/lv1-tb.md</c>); thêm chỗ mới thì phải sửa danh sách này kèm lý do.
    /// </summary>
    public sealed class LvTbStaticTests
    {
        private static readonly List<(string Rel, string Code)> Src = StaticSources.Of(StaticSources.AllProjects).ToList();

        private static string Code(string rel) => Src.Single(s => s.Rel == rel).Code;

        [Fact]
        public void TheOldConfirmWindowAndPromptsWindow_AreGone()
        {
            Assert.DoesNotContain(Src, s => s.Rel.EndsWith("/WpfChatPrompts.cs", StringComparison.Ordinal));
            foreach ((string rel, string code) in Src)
            {
                Assert.False(code.Contains("ConfirmWindow") || code.Contains("WpfChatPrompts"), rel + " còn nhắc ConfirmWindow / WpfChatPrompts");
            }
        }

        [Fact]
        public void RibbonNotices_GoThroughChatNotice_NotThroughRevitDialogs()
        {
            foreach (string rel in new[] { "src/AIchatREVIT.Addin/Commands/OpenExportFolderCommand.cs", "src/AIchatREVIT.Addin/Commands/AboutCommand.cs" })
            {
                Assert.DoesNotContain("TaskDialog", Code(rel));
                Assert.Contains("ChatNotice.Show(", Code(rel));
            }

            // Hai chỗ "khung chat chưa mở được" của nút Chat giữ hộp của Revit; lỗi lạ báo bằng thẻ.
            string toggle = Code("src/AIchatREVIT.Addin/Commands/ChatToggleCommand.cs");
            Assert.Equal(2, Regex.Matches(toggle, @"TaskDialog\.Show\(").Count);
            Assert.Contains("ChatNotice.Show(", toggle);

            // Hộp của Revit trong ChatNotice chỉ là dự phòng sau khi thẻ không hiện được.
            string notice = Code("src/AIchatREVIT.Addin/ChatNotice.cs");
            Assert.True(notice.IndexOf("TryShow(app, heading, message)", StringComparison.Ordinal) < notice.IndexOf("TaskDialog.Show", StringComparison.Ordinal));
        }

        [Fact]
        public void ModalWindows_AreOnlyTheKnownOnes()
        {
            string[] allowed =
            {
                "src/AIchatREVIT.Chat/WpfAttachments.cs",               // hộp mở file của Windows (feedback F2: đính kèm ảnh, Word)
                "src/AIchatREVIT.Chat/WpfConversationExportDialog.cs",  // hộp lưu file của Windows (đợt UX 2, đợt C, U16: xuất cuộc trò chuyện)
                "src/AIchatREVIT.Chat/WpfSkillDialogs.cs",              // hộp mở / lưu file của Windows và trình soạn skill
                "src/AIchatREVIT.Chat/WpfSupportBundleDialog.cs",       // hộp lưu file của Windows
                "src/AIchatREVIT.Chat/WpfTablePicker.cs",               // hộp mở file của Windows
            };
            string[] users = Src.Where(s => s.Code.Contains(".ShowDialog(")).Select(s => s.Rel).OrderBy(r => r, StringComparer.Ordinal).ToArray();
            Assert.Equal(allowed, users);

            // Trong WpfAttachments (feedback F2): đúng một cửa sổ, là hộp mở file của Windows; không hộp hỏi / thông báo.
            string attach = Code("src/AIchatREVIT.Chat/WpfAttachments.cs");
            Assert.Single(Regex.Matches(attach, @"\.ShowDialog\("));
            Assert.Contains("new OpenFileDialog", attach);
            Assert.Contains("dialog.ShowDialog()", attach);
            Assert.DoesNotContain("MessageBox", attach);
            Assert.DoesNotContain("TaskDialog", attach);
            Assert.DoesNotContain("Window", attach.Replace("Windows", string.Empty));

            // Trong WpfSkillDialogs: hai hộp file của Windows và đúng một cửa sổ riêng (trình soạn skill); không còn hộp hỏi / thông báo.
            string skill = Code("src/AIchatREVIT.Chat/WpfSkillDialogs.cs");
            Assert.Equal(3, Regex.Matches(skill, @"\.ShowDialog\(").Count);
            Assert.Contains("new SkillEditorWindow(", skill);
            Assert.Contains("_prompts.Confirm(", skill);
            Assert.Contains("_prompts.Notify(", skill);
            Assert.DoesNotContain("new ConfirmWindow", skill);
        }

        [Fact]
        public void CardPrompts_NeverOpensAWindow_AndTheHostWiresTheDefaultQuietWindow()
        {
            string prompts = Code("src/AIchatREVIT.Chat.Core/Safety/CardPrompts.cs");
            Assert.DoesNotContain("ShowDialog", prompts);
            Assert.DoesNotContain("MessageBox", prompts);
            Assert.DoesNotContain("TaskDialog", prompts);
            Assert.DoesNotContain(".Choose(", prompts); // chỉ nút trên thẻ trả lời

            string host = Code("src/AIchatREVIT.Addin/ChatPaneHost.cs");
            Assert.Contains("new ApprovalCardViewModel(uiDispatcher)", host); // mặc định: bỏ qua cú bấm 0,5 giây đầu
            Assert.Contains("new CardPrompts()", host);
            Assert.Contains("prompts.Attach(approval,", host);
            Assert.Contains("ChatNotice.Detach(", host);
        }

        [Fact]
        public void OnlyCardPromptsAndTheSkillDialogs_ImplementThePromptInterfaces()
        {
            Assert.Equal(new[] { "src/AIchatREVIT.Chat.Core/Safety/CardPrompts.cs" },
                Src.Where(s => Regex.IsMatch(s.Code, @"class\s+\w+\s*:\s*[^{]*\bIChatPrompts\b")).Select(s => s.Rel).ToArray());
            Assert.Equal(new[] { "src/AIchatREVIT.Chat/WpfSkillDialogs.cs" },
                Src.Where(s => Regex.IsMatch(s.Code, @"class\s+\w+\s*:\s*[^{]*\bISkillDialogs\b")).Select(s => s.Rel).ToArray());
        }
    }
}
