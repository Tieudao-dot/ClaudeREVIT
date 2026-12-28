using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Nc0
{
    /// <summary>
    /// Đợt nâng cấp N0: <see cref="WriteIntent.Scope"/> chọn cách mở bước hoàn tác. <see cref="WriteScope.Normal"/> là Transaction
    /// như trước; <see cref="WriteScope.StairsEdit"/> là chỗ giữ cho đợt N2 (cầu thang): đi qua cổng an toàn như mọi lệnh ghi,
    /// trên Revit thật hiện báo "chưa hỗ trợ" và không đổi gì.
    /// </summary>
    public sealed class WriteScopeTests
    {
        [Fact]
        public void Intent_DefaultsToNormal_RejectsUnknownScopes_AndCannotBeSetAfterwards()
        {
            Assert.Equal(WriteScope.Normal, new WriteIntent(ToolNames.CreateWalls, 1, false, "Vẽ 1 tường.").Scope);
            Assert.Equal(WriteScope.StairsEdit, new WriteIntent("stairs", 1, false, "Vẽ cầu thang.", scope: WriteScope.StairsEdit).Scope);
            Assert.Throws<ArgumentOutOfRangeException>(() => new WriteIntent("x", 1, false, "x", scope: (WriteScope)7));
            Assert.Null(typeof(WriteIntent).GetProperty(nameof(WriteIntent.Scope))!.SetMethod);
            // Đợt nâng cấp 2 (M0): hai cách mở của lệnh xuất thêm vào cuối (giá trị cũ giữ nguyên số).
            // Đợt LV1 (gộp bước): hai cách mở của run_steps thêm vào cuối (Group: nhóm Transaction gộp một bước Ctrl+Z; GroupTemporary: lượt chạy thử luôn hoàn tác).
            Assert.Equal(new[] { "Normal", "StairsEdit", "Export", "ExportTemporaryTransaction", "Group", "GroupTemporary" }, Enum.GetNames(typeof(WriteScope)));
            Assert.Equal(0, (int)WriteScope.Normal);
        }

        [Fact]
        public void ScopedWrite_GoesThroughTheGate_IsOneUndoStep_AndKeepsItsScopeInTheConfirmation()
        {
            using (var h = new ToolHarness(tools: DemoMarkerTools.CatalogWith(DemoMarkerTools.Group, DemoMarkerTools.ScopeGroup)))
            {
                h.NewTurn();
                string before = h.Revit.Fingerprint();
                h.Ok(DemoMarkerTools.PlaceScopedMarker, "{\"level\":\"Level 1\",\"points\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":500,\"y_mm\":0}]}");
                Assert.Equal(new[] { ToolNames.TransactionName(DemoMarkerTools.PlaceScopedMarker) }, h.Revit.Committed);
                Assert.Equal(new[] { WriteScope.StairsEdit }, h.Revit.CommittedScopes);
                Assert.Equal(1, h.Revit.UndoSteps);
                h.Revit.Undo();
                Assert.Equal(before, h.Revit.Fingerprint());

                // Cộng dồn trong lượt: 30 điểm thường rồi 30 điểm theo scope vượt ngưỡng lượt; câu hỏi mang đúng scope.
                h.NewTurn();
                h.Ok(DemoMarkerTools.PlaceMarkers, "{\"level\":\"Level 1\",\"points\":[" + Points(30, 0) + "]}");
                Assert.Empty(h.Confirmation.Asked);
                h.Confirmation.Answer = false;
                string middle = h.Revit.Fingerprint();
                h.Fail(DemoMarkerTools.PlaceScopedMarker, "{\"level\":\"Level 1\",\"points\":[" + Points(30, 5000) + "]}");
                WriteIntent asked = Assert.Single(h.Confirmation.Asked);
                Assert.Equal(WriteScope.StairsEdit, asked.Scope);
                Assert.Equal(30, asked.EarlierInTurn);
                Assert.Equal(DemoMarkerTools.PlaceScopedMarker, asked.ToolName);
                Assert.Equal(middle, h.Revit.Fingerprint());
            }
        }

        [Fact]
        public void ScopedWrite_ThatFailsHalfway_RollsBack()
        {
            using (var h = new ToolHarness(tools: DemoMarkerTools.CatalogWith(DemoMarkerTools.ScopeGroup)))
            {
                string before = h.Revit.Fingerprint();
                h.Revit.FailAtWrite = 2;
                h.Fail(DemoMarkerTools.PlaceScopedMarker, "{\"level\":\"Level 1\",\"points\":[" + Points(3, 0) + "]}");
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Revit.Committed);
                Assert.Equal(new[] { ToolNames.TransactionName(DemoMarkerTools.PlaceScopedMarker) }, h.Revit.RolledBack);
            }
        }

        [Fact]
        public void RealRevit_RoutesTheScope_AndStairsEditIsAPlaceholderUntilN2()
        {
            string transactions = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Tools", "RevitTransactions.cs"));
            Assert.Matches(new Regex(@"case WriteScope\.Normal:\s*return RunTransaction\(document, toolName, work\);"), transactions);
            Assert.Matches(new Regex(@"case WriteScope\.StairsEdit:\s*return RunStairsScope\(document, toolName, work\);"), transactions);

            string stairs = Body(transactions, "private static WriteOutcome<T> RunStairsScope<T>(");
            if (!stairs.Contains("StairsEditScope"))
            {
                // Chưa tới N2: báo chưa hỗ trợ, không chạy việc ghi nào (không đổi mô hình).
                Assert.Contains("ToolErrors.StairsScopeNotSupported", stairs);
                Assert.DoesNotContain("work(", stairs);
            }

            Assert.Contains("RevitTransactions.Run(doc, toolName, scope,", File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Tools", "RevitBackend.cs")));
            Assert.Contains("Backend.RunWrite(intent.ToolName, intent.Scope, work)", File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Tools.Core", "ToolContext.cs")));
            Assert.Contains("Nothing was changed", ToolErrors.StairsScopeNotSupported);
        }

        private static string Points(int count, int startX) =>
            string.Join(",", Enumerable.Range(0, count).Select(i => "{\"x_mm\":" + (startX + (i * 100)) + ",\"y_mm\":0}"));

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

            throw new InvalidOperationException("không tìm thấy cuối thân hàm");
        }
    }
}
