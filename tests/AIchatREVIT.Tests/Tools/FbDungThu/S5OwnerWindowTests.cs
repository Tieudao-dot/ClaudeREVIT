using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AIchatREVIT.Chat.Safety;
using Xunit;

namespace AIchatREVIT.Tests.Tools.FbDungThu
{
    /// <summary>
    /// Gốc lỗi dùng thử S5 (thấy trên Revit 2024 thật 25/12/2026): thẻ hỏi thuộc về cửa sổ bóng đổ tạm mà <c>Process.MainWindowHandle</c> trả
    /// nhầm, bóng đổ mất thì thẻ mất. Cửa sổ chủ giờ chỉ lấy từ Revit.
    /// </summary>
    public sealed class S5OwnerWindowTests
    {
        [Fact]
        public void NoSourceFile_AsksWindowsToGuessTheMainWindow()
        {
            string[] guesses =
            {
                @"\bGetCurrentProcess\s*\(\s*\)[^;]*\bMainWindowHandle\b", @"\bGetForegroundWindow\b", @"\bGetActiveWindow\b", @"\bEnumWindows\b", @"\bFindWindow",
            };
            foreach (string file in Directory.GetFiles(RepoLayout.PathOf("src"), "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Replace('\\', '/').Contains("/obj/") && !f.Replace('\\', '/').Contains("/bin/")))
            {
                string code = CodeOf(file);
                foreach (string guess in guesses)
                {
                    Assert.False(Regex.IsMatch(code, guess), file + ": " + guess);
                }

                // Chỉ một chỗ đọc MainWindowHandle, từ chính Revit: mọi chỗ khác (kể cả qua biến Process) là đoán.
                int reads = Regex.Matches(code, @"\bMainWindowHandle\b").Count;
                bool allowed = Path.GetFileName(file) == "RevitUiCompat.cs";
                Assert.True(reads == (allowed ? 1 : 0), file + ": đọc MainWindowHandle " + reads + " lần");
            }

            Assert.Contains("public static IntPtr ReadMainWindow(UIControlledApplication application) => application.MainWindowHandle;",
                CodeOf(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "RevitUiCompat.cs")));
        }

        [Fact]
        public void EveryOwnedWindow_UsesTheOneRevitWindow()
        {
            string app = CodeOf(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "App.cs"));
            int set = app.IndexOf("AddinServices.RevitWindow = new AIchatREVIT.Chat.Safety.OwnerWindow(() => RevitUiCompat.ReadMainWindow(application));", StringComparison.Ordinal);
            Assert.True(set > 0 && set < app.IndexOf("ChatPaneHost.Register(", StringComparison.Ordinal), "phải đặt trước khi dựng khung chat");

            string pane = CodeOf(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "ChatPaneHost.cs"));
            Assert.Contains("new CardWindows(viewModel, _theme, AddinServices.RevitWindow)", pane);
            Assert.Contains("SkillHost.CreatePanel(uiDispatcher, _theme, AddinServices.RevitWindow, prompts)", pane);
            Assert.Contains("new WpfProjectFolderPicker(AddinServices.RevitWindow)", CodeOf(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "ProjectHost.cs")));

            // Ai gán cửa sổ chủ thì gán đúng biến lấy từ OwnerWindow ngay trước đó.
            foreach (string file in Directory.GetFiles(RepoLayout.PathOf("src", "AIchatREVIT.Chat"), "*.cs", SearchOption.AllDirectories).Where(f => !f.Replace('\\', '/').Contains("/obj/")))
            {
                string code = CodeOf(file);
                foreach (Match match in Regex.Matches(code, @"\.Owner\s*=\s*([^;]+);"))
                {
                    Assert.Equal("owner", match.Groups[1].Value);
                    Assert.Contains("IntPtr owner = _revit.Handle;", code.Substring(0, match.Index));
                }
            }
        }

        /// <summary>Gán đúng cửa sổ chủ chưa đủ: mỗi cửa sổ của add-in phải đi qua hàm gán đó trước khi hiện.</summary>
        [Fact]
        public void EveryWindowTheAddinOpens_IsOwnedBeforeItIsShown()
        {
            string cards = CodeOf(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "CardWindows.cs"));
            Assert.Matches(@"new CardWindow\(_chat, _theme\);[^}]*?\bPlace\(window\);[^}]*?window\.Show\(\);", cards);
            Assert.Matches(@"private void Place\(CardWindow window\)\s*\{\s*Own\(window\);", cards);
            Assert.Matches(@"new ChoiceReportWindow\(_chat\.Desk, _theme\);\s*Own\(window\);[^}]*?window\.Show\(\);", cards);
            Assert.Matches(@"new SkillEditorWindow\(viewModel, _theme\);\s*SetOwner\(window\);\s*return window\.ShowDialog\(\)",
                CodeOf(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "WpfSkillDialogs.cs")));
            Assert.Contains("dialog.Show(_revit.Handle)", CodeOf(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "WpfProjectFolderPicker.cs")));
        }

        [Fact]
        public void TheCardWindow_ThatCannotOpen_IsNotAsked_AndAsksRevitAgain()
        {
            string code = CodeOf(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "CardWindows.cs"));
            Assert.Matches(@"catch \(Exception\)\s*\{\s*CloseCard\(\);\s*_revit\.Forget\(\);\s*_chat\.Desk\.WindowFailed\(\);\s*return false;", code);
        }

        [Fact]
        public void TheHandle_IsReadOnce_AndKept()
        {
            int reads = 0;
            var window = new OwnerWindow(() => new IntPtr(100 + reads++)); // lần đọc sau ra số khác: như bóng đổ tạm
            Assert.Equal(new IntPtr(100), window.Handle);
            Assert.Equal(new IntPtr(100), window.Handle);
            Assert.Equal(1, reads);
        }

        [Fact]
        public void ZeroOrAnError_GivesZero_AndIsAskedAgainNextTime()
        {
            int reads = 0;
            var window = new OwnerWindow(() =>
            {
                reads++;
                return reads == 1 ? throw new InvalidOperationException("chưa có") : reads == 2 ? IntPtr.Zero : new IntPtr(7);
            });
            Assert.Equal(IntPtr.Zero, window.Handle);
            Assert.Equal(IntPtr.Zero, window.Handle);
            Assert.Equal(new IntPtr(7), window.Handle);
            Assert.Equal(new IntPtr(7), window.Handle);
            Assert.Equal(3, reads);
        }

        [Fact]
        public void AHandleThatNoLongerWorks_CanBeForgotten()
        {
            int reads = 0;
            var window = new OwnerWindow(() => new IntPtr(++reads));
            Assert.Equal(new IntPtr(1), window.Handle);
            window.Forget();
            Assert.Equal(new IntPtr(2), window.Handle);
        }

        /// <summary>N1: kết quả <c>copy_elements</c> nêu cả cửa đi kèm; việc này chỉ để báo, làm sau khi mọi phần tử đã đứng chỗ.</summary>
        [Fact]
        public void TheRevitCopy_ReportsHostedCopies_WithoutChangingThem()
        {
            string code = CodeOf(RepoLayout.PathOf("src", "AIchatREVIT.Tools", "RevitWriter.cs"));
            Assert.Contains("return result.Select(WithHosted).ToList();", code);
            Assert.Contains("result.Add(WithHosted(CopyToLevel(ids, step, GetLevel(targetLevelId.Value))));", code);
            string body = code.Substring(code.IndexOf("private IReadOnlyList<long> WithHosted(", StringComparison.Ordinal));
            body = body.Substring(0, body.IndexOf("return all;", StringComparison.Ordinal));
            Assert.Contains("new List<long>(created)", body); // id cũ giữ nguyên thứ tự, id đi kèm nối vào cuối
            Assert.DoesNotMatch(@"\b(Set|SetId|SetDouble|Delete|Move|PutOnLevel|PutHostedOnLevel)\s*\(", body);
            Assert.DoesNotMatch(@"\.\w+\s*=(?!=)", body); // gán thuộc tính (vd Pinned) cũng là sửa phần tử
        }

        private static string CodeOf(string file) =>
            Regex.Replace(File.ReadAllText(file).Replace("\r\n", "\n"), @"(?m)[ \t]*//.*$", string.Empty);
    }
}
