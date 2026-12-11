using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Lv1Rs
{
    /// <summary>
    /// Đợt LV1, luồng "Gộp bước": kiểm tĩnh lớp Revit thật (không chạy được trên Linux): nhóm Transaction của <c>run_steps</c> đóng bằng
    /// <c>Assimilate</c> khi xong, <c>RollBack</c> khi lỗi, lượt chạy thử luôn <c>RollBack</c>; không lồng nhóm; Transaction của bước mang tên bên
    /// trong; cầu thang trong nhóm không mở nhóm con. Và chỉ <c>run_steps</c> gọi được lượt chạy thử.
    /// </summary>
    public sealed class RunStepsStaticTests
    {
        private static string RevitTransactions() => StripComments(File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Tools", "RevitTransactions.cs")));

        private static string StripComments(string code) => Regex.Replace(Regex.Replace(code, @"/\*.*?\*/", string.Empty, RegexOptions.Singleline), @"//[^\n]*", string.Empty);

        private static string Body(string text, string signature)
        {
            int start = text.IndexOf(signature, StringComparison.Ordinal);
            Assert.True(start >= 0, signature);
            int open = text.IndexOf('{', start);
            int depth = 0;
            for (int i = open; i < text.Length; i++)
            {
                depth += text[i] == '{' ? 1 : text[i] == '}' ? -1 : 0;
                if (depth == 0)
                {
                    return text.Substring(open, i - open + 1);
                }
            }

            throw new InvalidOperationException("không tìm thấy cuối thân hàm " + signature);
        }

        [Fact]
        public void RunGroup_AssimilatesOnSuccess_RollsBackOnEveryError_AndAlwaysRollsBackWhenTemporary()
        {
            string code = RevitTransactions();
            Assert.Matches(new Regex(@"case WriteScope\.Group:\s*return RunGroup\(document, toolName, work, alwaysRollBack: false\);"), code);
            Assert.Matches(new Regex(@"case WriteScope\.GroupTemporary:\s*return RunGroup\(document, toolName, work, alwaysRollBack: true\);"), code);
            string run = Body(code, "private static WriteOutcome<T> RunGroup<T>(");

            // Không lồng nhóm, không mở khi chế độ sửa cầu thang đang chạy; nhóm mang tên bước Ctrl+Z của lệnh (ToolNames), mở bằng hàm NewGroup duy nhất.
            int nested = run.IndexOf("if (_runGroup != null || _stairs != null)", StringComparison.Ordinal);
            int created = run.IndexOf("NewGroup(document, ToolNames.TransactionName(toolName))", StringComparison.Ordinal);
            int started = run.IndexOf("group.Start()", StringComparison.Ordinal);
            int mark = run.IndexOf("_runGroup = group;", StringComparison.Ordinal);
            int work = run.IndexOf("value = work();", StringComparison.Ordinal);
            Assert.True(nested >= 0 && created > nested && started > created && mark > started && work > mark, "thứ tự trong RunGroup sai");
            Assert.Single(Regex.Matches(run, @"\bwork\(\)").Cast<Match>());

            // Thành công: lượt chạy thử luôn RollBack (không Assimilate); lượt thật Assimilate đúng một lần và chỉ đóng nhóm bằng Assimilate.
            Assert.Single(Regex.Matches(run, @"\.Assimilate\(\)").Cast<Match>());
            Assert.DoesNotContain(".Commit(", run);
            Assert.Matches(new Regex(@"if \(alwaysRollBack\)\s*\{\s*RollBackGroup\(group\);"), run);
            int rollBackBranch = run.IndexOf("if (alwaysRollBack)", StringComparison.Ordinal);
            int assimilate = run.IndexOf(".Assimilate()", StringComparison.Ordinal);
            Assert.True(assimilate > rollBackBranch, "Assimilate chỉ ở nhánh không phải chạy thử");
            Assert.Matches(new Regex(@"status != TransactionStatus\.Committed\)\s*\{\s*throw new ToolException"), run);

            // Mọi lỗi (của lệnh hay của Revit) huỷ nhóm trước khi ném tiếp; _runGroup luôn được dọn.
            Assert.Equal(2, Regex.Matches(run, @"catch \((?:ToolException|Exception ex)\)\s*\{\s*RollBackGroup\(group\);").Count);
            Assert.Matches(new Regex(@"finally\s*\{\s*_runGroup = null;\s*\}"), run);
            Assert.Contains("group.RollBack()", Body(code, "private static void RollBackGroup("));
        }

        [Fact]
        public void StepsInsideTheGroup_UseTheInnerName_StairsDoNotOpenASubGroup_AndNothingElseOpensAGroup()
        {
            string code = RevitTransactions();
            Assert.Matches(new Regex(@"private static string StepTransactionName\(string toolName\) =>\s*_runGroup != null \? ToolNames\.InnerTransactionName\(toolName\) : ToolNames\.TransactionName\(toolName\);"), code);
            Assert.Contains("_runGroup != null", Body(code, "internal static void BeginStairsGroup("));
            Assert.Contains("_runGroup != null", Body(code, "private static void RunStairsFollowUp("));
            Assert.Single(Regex.Matches(code, @"new\s+TransactionGroup\s*\(").Cast<Match>());
            Assert.Equal(2, Regex.Matches(code, @"NewGroup\(document,").Count);
        }

        [Fact]
        public void OnlyRunStepsRunsAnyCommandInTheTemporaryGroup_AndOnlyFromItsRunner()
        {
            var users = StaticSources.Of("AIchatREVIT.Tools.Core", "AIchatREVIT.Tools", "AIchatREVIT.Addin", "AIchatREVIT.Chat.Core", "AIchatREVIT.Skills", "AIchatREVIT.Mcp")
                .Where(s => Regex.IsMatch(s.Code, @"\.RunGroupTemporary\s*\("))
                .Select(s => s.Rel).ToArray();
            Assert.Equal(new[] { "src/AIchatREVIT.Tools.Core/RunSteps/RunStepsRunner.cs" }, users);

            // Và lệnh khác (không phải run_steps) gọi vào là lỗi rõ, không chạy gì.
            ToolSpec other = new ToolSpec("lv1rs_probe", "test", new ObjectSchema(), true, false, args => context =>
            {
                context.RunGroupTemporary(() => 1);
                return AIchatREVIT.Json.JsonValue.NewObject();
            });
            using (var h = new ToolHarness(tools: ToolCatalog.CreateAll().Concat(new[] { other }).ToList()))
            {
                string text = h.Fail("lv1rs_probe", "{}");
                Assert.Contains("Only run_steps", text);
                Assert.Equal(0, h.Revit.TemporaryGroups);
            }
        }

        [Fact]
        public void TheRunnerNeverBypassesTheContextWrite_AndStepsKeepOneWriteEach()
        {
            string runner = StaticSources.Of("AIchatREVIT.Tools.Core").Single(s => s.Rel.EndsWith("/RunSteps/RunStepsRunner.cs", StringComparison.Ordinal)).Code;
            Assert.Single(Regex.Matches(runner, @"_context\.Write\(").Cast<Match>()); // đúng một lời gọi ghi cho cả nhóm
            Assert.DoesNotContain("RunWrite(", runner);
            Assert.DoesNotContain("Gate.Review(", runner);
            // Mỗi bước là một ToolContext riêng (mỗi ngữ cảnh chỉ được ghi một lần), mang cổng của bước và tên lệnh của bước.
            Assert.Contains("new ToolContext(_context.Backend, gate, step.Spec)", runner);
            string gate = StaticSources.Of("AIchatREVIT.Tools.Core").Single(s => s.Rel.EndsWith("/RunSteps/RunStepsGate.cs", StringComparison.Ordinal)).Code;
            Assert.Contains("return _inner.Review(intent);", gate); // bước sửa / xoá / ý định phá: cổng thật quyết
        }
    }
}
