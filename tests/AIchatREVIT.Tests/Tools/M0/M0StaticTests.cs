using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.M0
{
    /// <summary>
    /// Đợt nâng cấp 2 (M0): luật quét mã cho đường lệnh xuất và chỗ cắm M1–M5. Lệnh xuất là đường duy nhất ghi ra đĩa mà không
    /// có bước hoàn tác, nên cách mở <see cref="WriteScope.Export"/> / <see cref="WriteScope.ExportTemporaryTransaction"/> chỉ
    /// được dùng ở đúng các file khai báo, và lệnh <c>Document.Export</c> của Revit chỉ được gọi ở lớp ghi.
    /// </summary>
    public sealed class M0StaticTests
    {
        private static readonly Regex ExportScopeToken = new Regex(@"WriteScope\s*\.\s*Export\w*\b|\bExportTemporaryTransaction\b");

        [Fact]
        public void ExportScopes_AreUsedOnlyInTheDeclaredFiles()
        {
            var allowed = new[]
            {
                "src/AIchatREVIT.Tools.Core/Backend.cs",
                "src/AIchatREVIT.Tools.Core/Safety.cs",
                "src/AIchatREVIT.Tools.Core/SafetyPolicy.cs",
                "src/AIchatREVIT.Tools.Core/SafetyTexts.cs",
                "src/AIchatREVIT.Tools/RevitTransactions.cs",
                // Đợt LV1 (luồng L3): chụp góc 3D tạm của get_view_image angles dùng Transaction tạm luôn huỷ (cùng cách IFC), chỉ ở file này.
                "src/AIchatREVIT.Tools/RevitBackend.Lv1L3.cs",
            };
            var offenders = new List<string>();
            foreach ((string path, string code) in Sources())
            {
                bool exportGroup = Regex.IsMatch(path, @"^src/AIchatREVIT\.Tools\.Core/Groups/Export[A-Za-z0-9]*\.cs$");
                if (ExportScopeToken.IsMatch(code) && !exportGroup && !allowed.Contains(path))
                {
                    offenders.Add(path);
                }
            }

            Assert.True(offenders.Count == 0, "Cách mở của lệnh xuất dùng ngoài chỗ cho phép: " + string.Join(", ", offenders));
        }

        [Fact]
        public void RevitExportCalls_AreOnlyInTheWriterLayer()
        {
            var offenders = Sources()
                .Where(s => s.Path.StartsWith("src/AIchatREVIT.Tools/", StringComparison.Ordinal) || s.Path.StartsWith("src/AIchatREVIT.Addin/", StringComparison.Ordinal))
                .Where(s => Regex.IsMatch(s.Code, @"\.\s*Export\s*\("))
                .Select(s => s.Path)
                .Where(p => !Regex.IsMatch(p, @"^src/AIchatREVIT\.Tools/(RevitWriter|RevitCompat)[A-Za-z0-9.]*\.cs$"))
                .ToList();
            Assert.True(offenders.Count == 0, "Document.Export gọi ngoài lớp ghi: " + string.Join(", ", offenders));
        }

        [Fact]
        public void ExportIntents_AreBuiltOnlyByExportCommands()
        {
            var offenders = Sources()
                .Where(s => Regex.IsMatch(s.Code, @"\bForExport\s*\("))
                .Select(s => s.Path)
                .Where(p => p != "src/AIchatREVIT.Tools.Core/Safety.cs" && !Regex.IsMatch(p, @"^src/AIchatREVIT\.Tools\.Core/Groups/Export[A-Za-z0-9]*\.cs$"))
                .ToList();
            Assert.True(offenders.Count == 0, "WriteIntent.ForExport dùng ngoài nhóm lệnh xuất: " + string.Join(", ", offenders));

            // Chỉ lớp Revit thật đọc thư mục Documents; lõi nhận gốc qua IRevitBackend.ExportBaseFolder (test dùng thư mục tạm).
            var documents = Sources()
                .Where(s => Regex.IsMatch(s.Code, @"SpecialFolder\s*\.\s*MyDocuments"))
                .Select(s => s.Path)
                .Where(p => p.StartsWith("src/AIchatREVIT.Tools", StringComparison.Ordinal))
                .ToList();
            Assert.Equal(new[] { "src/AIchatREVIT.Tools/RevitBackend.cs" }, documents);
        }

        [Fact]
        public void RealRevit_ExportRunsOutsideATransaction_AndTheTemporaryTransactionAlwaysRollsBack()
        {
            string code = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Tools", "RevitTransactions.cs"));
            Assert.Matches(new Regex(@"case WriteScope\.Export:\s*return RunExport\(document, toolName, work\);"), code);
            Assert.Matches(new Regex(@"case WriteScope\.ExportTemporaryTransaction:\s*return RunTransaction\(document, toolName, work, temporary: true\);"), code);

            string export = Body(code, "private static WriteOutcome<T> RunExport<T>(");
            Assert.Contains("document.IsModifiable", export);
            Assert.Contains("ToolErrors.NotModifiable", export);
            Assert.DoesNotContain("Transaction(", export);
            Assert.DoesNotContain("Commit", export);

            string run = Body(code, "private static WriteOutcome<T> RunTransaction<T>(");
            Assert.Matches(new Regex(@"value = work\(\);\s*if \(temporary\)\s*\{\s*RollBack\(transaction\);\s*if \(!transaction\.HasEnded\(\)\)"), run);
            string temporaryBranch = run.Substring(run.IndexOf("if (temporary)", StringComparison.Ordinal));
            temporaryBranch = temporaryBranch.Substring(0, temporaryBranch.IndexOf("status = transaction.Commit();", StringComparison.Ordinal));
            Assert.DoesNotContain("Commit", temporaryBranch);
            Assert.Single(Regex.Matches(run, @"transaction\.Commit\(\)"));

            // Bước test M0: nhánh tạm phải KẾT THÚC bằng return (không rơi xuống Commit), và chỉ đúng một chỗ bật nhánh tạm (cách mở
            // ExportTemporaryTransaction); biến temporary không bị gán ở đâu ngoài giá trị mặc định false.
            Assert.Matches(new Regex(@"return new WriteOutcome<T>\([^;]*\);\s*\}\s*status = transaction\.Commit\(\);"), run);
            Assert.Single(Regex.Matches(StripComments(code), @"\btemporary\s*:"));
            Assert.Single(Regex.Matches(StripComments(code), @"\btemporary\s*=(?!=)"));
            Assert.Matches(new Regex(@"bool temporary = false\)"), code);
        }

        [Fact]
        public void ExportGroups_GoThroughContextWrite_AndCreateTheFolderOnlyInsideIt()
        {
            // Nhóm lệnh xuất thật (M2) và nhóm thử của M0 viết cùng một cách: mọi lệnh xuất gọi ForExport rồi context.Write, và
            // thư mục chỉ tạo bên trong context.Write (sau cổng an toàn), để khách bấm Không thì không có thư mục nào.
            List<string> files = Sources()
                .Where(s => Regex.IsMatch(s.Path, @"^src/AIchatREVIT\.Tools\.Core/Groups/Export[A-Za-z0-9]*\.cs$"))
                .Select(s => s.Code)
                .Concat(new[] { StripComments(File.ReadAllText(RepoLayout.PathOf("tests", "AIchatREVIT.Tests", "Tools", "M0", "DemoExportTools.cs"))) })
                .ToList();
            foreach (string code in files)
            {
                int intents = Regex.Matches(code, @"\bForExport\s*\(").Count;
                Assert.True(intents > 0, "nhóm lệnh xuất không dựng ý định bằng ForExport");
                Assert.Equal(intents, Regex.Matches(code, @"context\.Write\s*\(").Count);
                foreach (Match create in Regex.Matches(code, @"\.Create\s*\(\s*\)"))
                {
                    int write = code.LastIndexOf("context.Write(", create.Index, StringComparison.Ordinal);
                    int plan = code.LastIndexOf(".Plan(", create.Index, StringComparison.Ordinal);
                    Assert.True(write > plan, "folder.Create() phải nằm trong context.Write, sau Exports.Plan");
                }
            }

            // ForExport không nhận số phần tử: ý định xuất luôn 0 phần tử (không vào cộng dồn của lượt).
            System.Reflection.MethodInfo forExport = typeof(WriteIntent).GetMethod(nameof(WriteIntent.ForExport))!;
            Assert.DoesNotContain(forExport.GetParameters(), p => p.Name!.IndexOf("element", StringComparison.OrdinalIgnoreCase) >= 0);
            Assert.Equal(0, WriteIntent.ForExport("export_x", 99, "x", "PDF", "d").ElementCount);
        }

        [Fact]
        public void ExportCommands_NeverTakeAPathFromClaude()
        {
            // Lệnh xuất (tên export_…) không có tham số nào kiểu đường dẫn / thư mục / tên file: add-in tự chọn chỗ ghi.
            foreach (ToolSpec tool in DemoExportTools.Catalog().Where(t => t.Name.StartsWith(WriteIntent.ExportToolPrefix, StringComparison.Ordinal)))
            {
                foreach (string property in PropertyNames(tool.ToDefinition().ToJson()["inputSchema"]))
                {
                    Assert.DoesNotMatch(new Regex("path|folder|dir|file|location|output", RegexOptions.IgnoreCase), property);
                }
            }

            Assert.Contains(DemoExportTools.Catalog(), t => t.Name == DemoExportTools.Sheets);
        }

        [Fact]
        public void ToolListBudget_ForUpgrade2_IsWrittenDown_AndEachStepStaysInsideItsShare()
        {
            Assert.Equal(18000, Budget.Values.Sum());
            Assert.True(Budget.Values.Sum() + ReservedForUpgrade1Rest + MeasuredAfterM0 <= Nc0.ToolListSnapshotTests.MaxToolListChars);

            foreach (IToolGroup group in ToolGroups.All)
            {
                Match match = Regex.Match(group.Name, @"^m(\d+)-");
                if (!match.Success)
                {
                    continue;
                }

                int step = int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
                Assert.True(Budget.ContainsKey(step), group.Name + ": không có bước M" + step);
            }

            foreach (KeyValuePair<int, int> share in Budget)
            {
                int used = ToolGroups.All.Where(g => g.Name.StartsWith("m" + share.Key + "-", StringComparison.Ordinal))
                    .SelectMany(g => g.Tools)
                    .Sum(t => t.Create().ToDefinition().ToJson().ToJson().Length + 1);
                Assert.True(used <= share.Value, "M" + share.Key + " dùng " + used + " ký tự tools/list, phần của bước là " + share.Value + ": rút gọn mô tả");
            }
        }

        /// <summary>
        /// Phần trần <c>tools/list</c> (80.000 ký tự) chia cho từng bước của đợt 2, đo ở M0 (ghi trong <c>docs/nang-cap-2/cho-cam-m.md</c>).
        /// Số trong test, khách không thấy. Bước nào vượt thì rút gọn mô tả, không nâng số.
        /// </summary>
        internal static readonly IReadOnlyDictionary<int, int> Budget = new Dictionary<int, int>
        {
            [1] = 4800,
            [2] = 3600,
            [3] = 2400,
            [4] = 3600,
            [5] = 3600,
        };

        /// <summary>Độ dài <c>tools/list</c> đo sau M0 (28 lệnh).</summary>
        internal const int MeasuredAfterM0 = 50433;

        /// <summary>Phần để dành cho 5 lệnh còn lại của đợt 1 (N4: 2, N5: 1, N6: 2), khoảng 1.560 ký tự mỗi lệnh.</summary>
        internal const int ReservedForUpgrade1Rest = 7800;

        private static IEnumerable<string> PropertyNames(JsonValue schema)
        {
            foreach (KeyValuePair<string, JsonValue> property in schema["properties"].Properties)
            {
                yield return property.Key;
                foreach (string inner in PropertyNames(property.Value).Concat(PropertyNames(property.Value["items"])))
                {
                    yield return inner;
                }
            }
        }

        private static IEnumerable<(string Path, string Code)> Sources() =>
            Directory.EnumerateFiles(RepoLayout.PathOf("src"), "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar))
                .Select(f => (f.Substring(RepoLayout.Root.Length).TrimStart('/', '\\').Replace('\\', '/'), StripComments(File.ReadAllText(f))));

        private static string StripComments(string code) =>
            Regex.Replace(code, @"//[^\n]*|/\*.*?\*/", string.Empty, RegexOptions.Singleline);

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
