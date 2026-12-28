using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat.Settings;
using AIchatREVIT.Tests.Tools;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Chat.Undo
{
    /// <summary>
    /// Nút Hoàn tác (đợt LV1-HT) không phải lệnh của Claude: không lệnh MCP, không tham số, không đường nào từ Claude / skill / tin nhắn tới
    /// <c>PostCommand</c>. Chỉ nút trên khung chat do khách bấm mới chạy được; chỗ gọi <c>PostCommand</c> là MỘT nơi trong add-in.
    /// </summary>
    public sealed class UndoStaticTests
    {
        private static readonly string[] CommandProjects =
        {
            "AIchatREVIT.Tools.Core", "AIchatREVIT.Tools", "AIchatREVIT.Mcp", "AIchatREVIT.Skills", "AIchatREVIT.Agent", "AIchatREVIT.Json", "AIchatREVIT.Device",
        };

        [Fact]
        public void NoMcpToolOrSkillCommand_UndoesAnything()
        {
            Assert.DoesNotContain(ToolNames.All, name => Regex.IsMatch(name, "undo|redo|rollback|revert", RegexOptions.IgnoreCase));

            // Những project làm ra lệnh / MCP / skill / bên trả lời không biết gì về bộ điều khiển hoàn tác.
            foreach ((string rel, string code) in StaticSources.Of(CommandProjects))
            {
                Assert.DoesNotContain("UndoController", code);
                Assert.DoesNotContain("IUndoEnvironment", code);
                Assert.DoesNotContain("UndoLedger", code);
                Assert.DoesNotContain("PostCommand", code);
                Assert.DoesNotContain("PostableCommand", code);
            }
        }

        [Fact]
        public void OnlyTheButtonRunsAnUndo_NothingElseCallsRequestUndo()
        {
            // RequestUndo là hàm của nút (UndoCommand). Không file nào ngoài bộ điều khiển gọi nó; khung chat chỉ gắn bộ điều khiển và báo vòng đời lượt.
            var callers = StaticSources.Of(StaticSources.AllProjects)
                .Where(s => Regex.IsMatch(s.Code, @"\bRequestUndo\b|\.UndoCommand\b"))
                .Select(s => s.Rel).OrderBy(r => r, StringComparer.Ordinal).ToArray();
            Assert.Equal(new[] { "src/AIchatREVIT.Chat.Core/Undo/UndoController.cs" }, callers);

            string xaml = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "UndoBar.xaml"));
            Assert.Contains("Command=\"{Binding UndoCommand}\"", xaml);
        }

        [Fact]
        public void UndoHost_IsTheOnlyPlaceThatPostsACommand_OnceOnly_AfterCheckingTheDocument()
        {
            string host = string.Join("\n", File.ReadAllLines(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "UndoHost.cs"))
                .Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)));
            Assert.Single(Regex.Matches(host, @"\.PostCommand\("));
            Assert.Contains("CanPostCommand(command)", host);
            // Tài liệu đang xem phải đúng tài liệu của việc cần hoàn tác, kiểm ngay trong lượt Execute trước khi gửi.
            int check = host.IndexOf("string.Equals(key, expectedKey, StringComparison.Ordinal)", StringComparison.Ordinal);
            int post = host.IndexOf(".PostCommand(", StringComparison.Ordinal);
            Assert.True(check > 0 && check < post);
            Assert.DoesNotContain("Transaction(", host);
            Assert.DoesNotContain(".Delete(", host);
            Assert.DoesNotContain("Drain(", host);
            Assert.DoesNotContain("Process.Start", host);

            var subscribed = Regex.Matches(host, @"([\w.]+)\s*\+=\s*(On\w+)").Cast<Match>().Select(m => m.Groups[1].Value + "|" + m.Groups[2].Value).ToList();
            var unsubscribed = Regex.Matches(host, @"([\w.]+)\s*-=\s*(On\w+)").Cast<Match>().Select(m => m.Groups[1].Value + "|" + m.Groups[2].Value).ToList();
            Assert.Equal(7, subscribed.Count);
            Assert.Equal(subscribed.OrderBy(s => s, StringComparer.Ordinal), unsubscribed.OrderBy(s => s, StringComparer.Ordinal));

            string pane = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "ChatPaneHost.cs"));
            Assert.Contains("UndoHost.Register(application);", pane);
            Assert.Contains("UndoHost.Attach(viewModel, uiDispatcher);", pane);
        }

        [Fact]
        public void TheControllerNeverTouchesRevitDirectly_AndTheNoteForClaudeIsAFixedSentence()
        {
            foreach (string file in new[] { "UndoController.cs", "UndoLedger.cs", "IUndoEnvironment.cs" })
            {
                string code = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat.Core", "Undo", file));
                Assert.DoesNotContain("Autodesk", code);
                Assert.DoesNotMatch(@"HttpClient|Socket|Process\.Start|File\.|Directory\.", code);
            }

            // Câu báo Claude là hằng chữ, không ghép chữ nào từ nơi khác.
            string texts = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat.Core", "ChatTexts.HoanTac.cs"));
            Assert.Matches(@"public const string UndoNoteForClaude\s*=\s*\r?\n?\s*""[^""{}]*"";", texts);
            string vm = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat.Core", "ViewModels", "ChatViewModel.HoanTac.cs"));
            Assert.Contains("note + \"\\n\\n\" + sent", vm);
            Assert.Equal(1, Regex.Matches(vm, "TakeNoteForClaude").Count);
        }

        [Fact]
        public void TheSwitch_IsOffByDefault_AndSavedOnlyWhenOn()
        {
            Assert.False(ChatPreferences.Default.AutoUndo);

            string dir = Path.Combine(Path.GetTempPath(), "aichat-undo-" + Guid.NewGuid().ToString("N"));
            try
            {
                var file = new ChatPreferencesFile(dir);
                Assert.False(file.Load().AutoUndo); // không có file: tắt

                file.Save(new ChatPreferences("sonnet", ClaudeEffort.Medium, false, false));
                Assert.DoesNotContain("autoUndo", File.ReadAllText(file.Path)); // tắt thì không ghi: file của khách vẫn như cũ
                Assert.False(file.Load().AutoUndo);

                file.Save(new ChatPreferences("sonnet", ClaudeEffort.Medium, false, true));
                Assert.Contains("\"autoUndo\":true", File.ReadAllText(file.Path).Replace(" ", string.Empty));
                ChatPreferences loaded = file.Load();
                Assert.True(loaded.AutoUndo);
                Assert.Equal("sonnet", loaded.Model);

                File.WriteAllText(file.Path, "{\"effort\":\"low\",\"autoUndo\":\"true\"}");
                Assert.False(file.Load().AutoUndo); // chỉ nhận true thật
            }
            finally
            {
                if (Directory.Exists(dir))
                {
                    Directory.Delete(dir, true);
                }
            }
        }
    }
}
