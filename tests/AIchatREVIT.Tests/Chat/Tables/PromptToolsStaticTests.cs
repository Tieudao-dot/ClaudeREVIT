using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace AIchatREVIT.Tests.Chat.Tables
{
    /// <summary>
    /// Kiểm mã của đợt N8 theo quy tắc của CLAUDE.md: đọc bảng không ghi gì ra đĩa, không mở tiến trình hay mạng, XML cấm DTD;
    /// phần nối Revit chỉ đọc, gỡ mọi đăng ký khi Revit đóng; khung chat có đúng một thanh N8 ngay trên ô nhập.
    /// </summary>
    public sealed class PromptToolsStaticTests
    {
        [Fact]
        public void TableReaders_OnlyRead_NoProcessNoNetworkNoDiskWrites()
        {
            var forbidden = new Regex(
                @"\bProcess\b|ProcessStartInfo|WebClient|HttpClient|WebRequest|Socket|File\.(Write|Create|Append|Delete|Move|Copy)|Directory\.(Create|Delete)|FileMode\.(Create|Append|OpenOrCreate)|FileAccess\.(Write|ReadWrite)|Assembly\.Load|DllImport",
                RegexOptions.CultureInvariant);
            string[] files = Directory.GetFiles(RepoLayout.PathOf("src", "AIchatREVIT.Chat.Core", "Tables"), "*.cs");
            Assert.NotEmpty(files);
            foreach (string file in files)
            {
                Match match = forbidden.Match(File.ReadAllText(file));
                Assert.False(match.Success, Path.GetFileName(file) + ": " + match.Value);
            }

            string xlsx = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat.Core", "Tables", "XlsxTableReader.cs"));
            Assert.Contains("DtdProcessing = DtdProcessing.Prohibit", xlsx);
            Assert.Contains("XmlResolver = null", xlsx);
            Assert.Single(Regex.Matches(xlsx, @"XmlReader\.Create\(").Cast<Match>());
            Assert.Contains("TargetMode", xlsx);
        }

        [Fact]
        public void PromptHost_OnlyReadsTheModel_AndUnsubscribesEverything()
        {
            string host = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "PromptHost.cs"));
            string code = string.Join("\n", host.Split('\n').Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)));
            Assert.DoesNotContain("Transaction(", code);
            Assert.DoesNotContain("ExternalEvent", code);
            Assert.DoesNotContain(".Delete(", code);
            Assert.DoesNotContain("PostCommand", code); // không tự hoàn tác (Đ10)

            var subscribed = Regex.Matches(code, @"([\w.]+)\s*\+=\s*(On\w+)").Cast<Match>().Select(m => m.Groups[1].Value + "|" + m.Groups[2].Value).ToList();
            var unsubscribed = Regex.Matches(code, @"([\w.]+)\s*-=\s*(On\w+)").Cast<Match>().Select(m => m.Groups[1].Value + "|" + m.Groups[2].Value).ToList();
            Assert.Equal(5, subscribed.Count); // + DocumentClosed (bước khép K3: đóng file theo Status, như HistoryHost)
            Assert.Equal(subscribed.OrderBy(s => s, StringComparer.Ordinal), unsubscribed.OrderBy(s => s, StringComparer.Ordinal));
            Assert.Contains("ApplicationClosing += OnApplicationClosing", code);
            Assert.Contains("DocumentClosed += OnDocumentClosed", code);

            string pane = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "ChatPaneHost.cs"));
            Assert.Contains("PromptHost.Register(application);", pane);
            Assert.Contains("PromptHost.Attach(viewModel);", pane);
        }

        [Fact]
        public void ChatPane_HasOnePromptBar_JustAboveTheInput()
        {
            XDocument pane = XDocument.Load(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "ChatPane.xaml"));
            XElement bar = pane.Descendants().Single(e => e.Name.LocalName == "PromptBar");
            Assert.Equal("Top", (string?)bar.Attribute("DockPanel.Dock"));
            XElement dock = bar.Parent!;
            Assert.Equal("DockPanel", dock.Name.LocalName);
            Assert.Contains(dock.Descendants(), e => e.Name.LocalName == "TextBox" && ((string?)e.Attribute("Text") ?? string.Empty).Contains("InputText"));
        }

        [Fact]
        public void RedoNeverSendsOrUndoes_InTheViewModel()
        {
            string code = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat.Core", "ViewModels", "ChatViewModel.GoiY.cs"));
            Assert.DoesNotContain("Send()", code);
            Assert.DoesNotContain("StartTurn(", code);
            Assert.DoesNotContain("RunTurnAsync", code);
            Assert.DoesNotContain("Undo", code.Replace("AddinUndoSteps", string.Empty).Replace("LastTurnUndoSteps", string.Empty).Replace("RedoUndoHint", string.Empty));
        }
    }
}
