using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Kiểm tĩnh mã nguồn cho các quy tắc Revit trong CLAUDE.md mà test chạy không bắt được hết: không tự nhân chia hệ số
    /// đổi đơn vị, một chỗ mở Transaction, tên Transaction theo mẫu, không tạo luồng / gọi Revit API ngoài bộ chuyển lệnh.
    /// </summary>
    public class StaticRulesTests
    {
        private static readonly string Src = RepoLayout.PathOf("src");

        private static IEnumerable<(string Path, string Code)> Sources(params string[] projects) =>
            projects.SelectMany(p => Directory.EnumerateFiles(Path.Combine(Src, p), "*.cs", SearchOption.AllDirectories))
                .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar))
                .Select(f => (f, StripComments(File.ReadAllText(f))));

        private static readonly string[] AllProjects = Directory.GetDirectories(RepoLayout.PathOf("src")).Select(Path.GetFileName).ToArray()!;

        [Fact]
        public void NoHandWrittenUnitFactors()
        {
            // mm ↔ feet, inch, m² ↔ ft², m³ ↔ ft³, độ ↔ radian: chỉ Revit đổi (UnitUtils). Không số nào ở đây được xuất hiện.
            var factor = new Regex(@"(?<![\w.])(304\.8|0\.3048|25\.4|0\.0254|3\.28084?|12\.0|0\.09290304|10\.7639|35\.3147|0\.0283168|57\.2957|0\.0174533)(?![\w])");
            var radians = new Regex(@"Math\.PI\s*/\s*180|180\s*/\s*Math\.PI");
            foreach ((string path, string code) in Sources(AllProjects))
            {
                Assert.False(factor.IsMatch(code), Rel(path) + ": có hệ số đổi đơn vị viết tay: " + factor.Match(code).Value);
                Assert.False(radians.IsMatch(code), Rel(path) + ": tự đổi độ ↔ radian");
            }
        }

        [Fact]
        public void UnitUtils_OnlyInTheConverter()
        {
            List<string> users = Sources(AllProjects).Where(s => s.Code.Contains("UnitUtils")).Select(s => Rel(s.Path)).ToList();
            Assert.Equal(new[] { "src/AIchatREVIT.Tools/RevitUnitConverter.cs" }, users);
        }

        [Fact]
        public void OneTransactionPlace_NamedByToolNames()
        {
            var opens = new Regex(@"new\s+(Transaction|SubTransaction|TransactionGroup)\s*\(");
            List<string> places = Sources(AllProjects).Where(s => opens.IsMatch(s.Code)).Select(s => Rel(s.Path)).ToList();
            Assert.Equal(new[] { "src/AIchatREVIT.Tools/RevitTransactions.cs" }, places);

            string code = Sources("AIchatREVIT.Tools").Single(s => s.Path.EndsWith("RevitTransactions.cs", StringComparison.Ordinal)).Code;
            Assert.Single(opens.Matches(code).Cast<Match>());
            Assert.Contains("new Transaction(document, ToolNames.TransactionName(toolName))", code);

            // Không ai tự viết tên Transaction: chữ "AIchatREVIT: " chỉ có ở ToolNames.TransactionPrefix.
            var literal = new Regex("\"AIchatREVIT: ");
            List<string> named = Sources("AIchatREVIT.Tools", "AIchatREVIT.Tools.Core").Where(s => literal.IsMatch(s.Code)).Select(s => Rel(s.Path)).ToList();
            Assert.Equal(new[] { "src/AIchatREVIT.Tools.Core/ToolNames.cs" }, named);
        }

        [Fact]
        public void RevitTransactions_RunOnlyFromBackendRunWrite_AndToolsWriteOnlyThroughTheSafetyGate()
        {
            List<string> runners = Sources(AllProjects).Where(s => s.Code.Contains("RevitTransactions.Run")).Select(s => Rel(s.Path)).ToList();
            Assert.Equal(new[] { "src/AIchatREVIT.Tools/RevitBackend.cs" }, runners);

            // Lệnh chỉ ghi qua ToolContext.Write (cổng an toàn rồi mới RunWrite); 9 lệnh ghi = 9 lần gọi.
            List<(string Path, string Code)> core = Sources("AIchatREVIT.Tools.Core").ToList();
            Assert.Equal(new[] { "src/AIchatREVIT.Tools.Core/ToolContext.cs" },
                core.Where(s => Regex.IsMatch(s.Code, @"\.RunWrite\s*\(")).Select(s => Rel(s.Path)).ToList());
            int writes = core.Sum(s => Regex.Matches(s.Code, @"context\.Write\s*\(").Count);
            Assert.Equal(9, writes);
            string gate = core.Single(s => s.Path.EndsWith("ToolContext.cs", StringComparison.Ordinal)).Code;
            Assert.True(gate.IndexOf("Gate.Review(", StringComparison.Ordinal) < gate.IndexOf("Backend.RunWrite(", StringComparison.Ordinal));
        }

        [Fact]
        public void NoThreadsOrBackgroundWork_InToolCode()
        {
            var forbidden = new Regex(@"new\s+Thread\s*\(|Task\.Run\s*\(|ThreadPool\.|Parallel\.|Task\.Factory\.StartNew|\.Wait\s*\(\s*\)|GetAwaiter\(\)\.GetResult");
            foreach ((string path, string code) in Sources("AIchatREVIT.Tools", "AIchatREVIT.Tools.Core"))
            {
                Match match = forbidden.Match(code);
                Assert.False(match.Success, Rel(path) + ": " + match.Value);
            }
        }

        [Fact]
        public void RevitApi_OnlyInRevitProjects()
        {
            foreach ((string path, string code) in Sources("AIchatREVIT.Tools.Core", "AIchatREVIT.Mcp", "AIchatREVIT.Agent", "AIchatREVIT.Json", "AIchatREVIT.Chat.Core", "AIchatREVIT.Chat"))
            {
                Assert.DoesNotContain("Autodesk.", code);
            }

            // Trong add-in, chỉ McpHost tạo ExternalEvent và gọi Drain.
            List<(string Path, string Code)> addin = Sources("AIchatREVIT.Addin").ToList();
            Assert.Equal(new[] { "src/AIchatREVIT.Addin/McpHost.cs" }, addin.Where(s => s.Code.Contains("ExternalEvent.Create")).Select(s => Rel(s.Path)).ToList());
            Assert.Equal(new[] { "src/AIchatREVIT.Addin/McpHost.cs" }, addin.Where(s => s.Code.Contains(".Drain(")).Select(s => Rel(s.Path)).ToList());
        }

        [Fact]
        public void RevitWriter_IsOnlyCreatedInsideRunWrite()
        {
            List<string> creators = Sources(AllProjects).Where(s => s.Code.Contains("new RevitWriter(")).Select(s => Rel(s.Path)).ToList();
            Assert.Equal(new[] { "src/AIchatREVIT.Tools/RevitBackend.cs" }, creators);
        }

        [Fact]
        public void McpConfig_IsPassedToClaudeCode_AndDeletedOnShutdown()
        {
            string host = File.ReadAllText(Path.Combine(Src, "AIchatREVIT.Addin", "McpHost.cs"));
            Assert.Contains("McpConfigPath = host?.ConfigPath", host);
            Assert.Contains("_configFile.Dispose", host);
            Assert.Contains("_dispatcher.Shutdown", host);
            Assert.Contains("ToolLimits.ClaudeToolTimeout", host);
            string app = File.ReadAllText(Path.Combine(Src, "AIchatREVIT.Addin", "App.cs"));
            Assert.Contains("McpHost.Start()", app);
            Assert.Contains("AddinServices.Mcp?.Dispose()", app);
            string pane = File.ReadAllText(Path.Combine(Src, "AIchatREVIT.Addin", "ChatPaneHost.cs"));
            Assert.Contains("McpHost.CreateClaudeOptions(", pane);
        }

        private static string Rel(string path) => path.Substring(RepoLayout.PathOf().Length).TrimStart(Path.DirectorySeparatorChar).Replace(Path.DirectorySeparatorChar, '/');

        /// <summary>Bỏ chú thích (// và ///) để chữ trong chú thích không làm test sai.</summary>
        private static string StripComments(string code) =>
            string.Join("\n", code.Split('\n').Select(line =>
            {
                int index = line.IndexOf("//", StringComparison.Ordinal);
                return index >= 0 && !line.Substring(0, index).Contains("\"") ? line.Substring(0, index) : line;
            }));
    }
}
