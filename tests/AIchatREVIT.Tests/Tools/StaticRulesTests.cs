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
            // Đợt nâng cấp N0: "chỉ RevitUnitConverter" nghĩa là các file RevitUnitConverter*.cs của chính lớp đó
            // (PartialClassFiles_DeclareOnlyTheirOwnClass giữ các file đó không chứa lớp khác).
            List<string> users = Sources(AllProjects).Where(s => s.Code.Contains("UnitUtils")).Select(s => Rel(s.Path)).ToList();
            Assert.Contains("src/AIchatREVIT.Tools/RevitUnitConverter.cs", users);
            Assert.All(users, user => Assert.True(IsFileOf(user, "RevitUnitConverter"), user));
        }

        [Fact]
        public void OneTransactionPlace_NamedByToolNames()
        {
            var opens = new Regex(@"new\s+(Transaction|SubTransaction|TransactionGroup)\s*\(");
            List<string> places = Sources(AllProjects).Where(s => opens.IsMatch(s.Code)).Select(s => Rel(s.Path)).ToList();
            Assert.Equal(new[] { "src/AIchatREVIT.Tools/RevitTransactions.cs" }, places);

            string code = Sources("AIchatREVIT.Tools").Single(s => s.Path.EndsWith("RevitTransactions.cs", StringComparison.Ordinal)).Code;
            // Đợt LV1 (luồng L1): ngoài MỘT Transaction còn có MỘT TransactionGroup, chỉ để cầu thang nhiều tầng / khoét sàn gộp bước hoàn tác
            // (RevitTransactions.BeginStairsGroup); nhóm mang đúng tên bước Ctrl+Z của lệnh (ToolNames.TransactionName), không có tên tự ghép.
            List<string> openedTypes = opens.Matches(code).Cast<Match>().Select(m => m.Groups[1].Value).ToList();
            Assert.Equal(new[] { "Transaction", "TransactionGroup" }, openedTypes);
            Assert.Contains("new Transaction(document, transactionName)", code);
            // Đợt LV1 (gộp bước): chỉ MỘT chỗ tạo nhóm (NewGroup), dùng cho nhóm cầu thang nhiều tầng (tên bước Ctrl+Z của lệnh) và nhóm của
            // run_steps (RunGroup, cũng tên bước Ctrl+Z của lệnh); không có tên tự ghép.
            Assert.Contains("new TransactionGroup(document, groupName)", code);
            Assert.Contains("NewGroup(document, ToolNames.TransactionName(session.ToolName))", code);
            Assert.Contains("NewGroup(document, ToolNames.TransactionName(toolName))", code);
            // Bước gộp N10: tên Transaction chỉ lấy từ ToolNames — bước Ctrl+Z của lệnh (TransactionName) hoặc Transaction bên trong
            // chế độ sửa cầu thang (InnerTransactionName); không có tên tự ghép.
            // Đợt LV1 (gộp bước): lệnh thường lấy tên qua StepTransactionName (= ToolNames.TransactionName, hoặc InnerTransactionName khi đang
            // là một bước trong nhóm của run_steps, để khung chat đếm MỘT bước Ctrl+Z cho cả nhóm). Hàm đó cũng chỉ lấy tên từ ToolNames.
            Assert.Contains("RunTransaction(document, toolName, StepTransactionName(toolName), work)", code);
            Assert.Contains("_runGroup != null ? ToolNames.InnerTransactionName(toolName) : ToolNames.TransactionName(toolName)", code);
            List<string> namedRuns = Regex.Matches(code, @"\bRunTransaction\(document, [^,()]+, ([^,]+), \w+\)").Cast<Match>().Select(m => m.Groups[1].Value).ToList();
            Assert.Equal(new[] { "StepTransactionName(toolName)", "ToolNames.InnerTransactionName(session.ToolName)" }, namedRuns);

            // Không ai tự viết tên Transaction: chữ "AIchatREVIT: " chỉ có ở ToolNames.TransactionPrefix.
            var literal = new Regex("\"AIchatREVIT: ");
            List<string> named = Sources("AIchatREVIT.Tools", "AIchatREVIT.Tools.Core").Where(s => literal.IsMatch(s.Code)).Select(s => Rel(s.Path)).ToList();
            Assert.Equal(new[] { "src/AIchatREVIT.Tools.Core/ToolNames.cs" }, named);
        }

        [Fact]
        public void TransactionTypes_AreNamedOnlyInRevitTransactions()
        {
            // Bắt cả cách lách mẫu "new Transaction(": tên đầy đủ (new Autodesk.Revit.DB.Transaction(...)), khai báo kiểu rồi
            // "new(...)", bí danh using, SubTransaction, TransactionGroup. Thuộc tính [Transaction(TransactionMode...)] của lệnh
            // ribbon không phải mở Transaction nên được bỏ qua.
            var typeName = new Regex(@"(?<!\[)\b(?:Sub)?Transaction(?:Group)?\b");
            List<string> places = Sources(AllProjects).Where(s => typeName.IsMatch(s.Code)).Select(s => Rel(s.Path)).ToList();
            Assert.Equal(new[] { "src/AIchatREVIT.Tools/RevitTransactions.cs" }, places);
        }

        [Fact]
        public void EveryTransaction_HasTheFailurePreprocessor_SetBeforeStart()
        {
            string code = Sources("AIchatREVIT.Tools").Single(s => s.Path.EndsWith("RevitTransactions.cs", StringComparison.Ordinal)).Code;
            int preprocessor = code.IndexOf("options.SetFailuresPreprocessor(failures)", StringComparison.Ordinal);
            int apply = code.IndexOf("transaction.SetFailureHandlingOptions(options)", StringComparison.Ordinal);
            int start = code.IndexOf("transaction.Start()", StringComparison.Ordinal);
            Assert.True(preprocessor > 0 && apply > preprocessor && start > apply, "IFailuresPreprocessor phải gắn trước Start()");
            Assert.Contains("options.SetClearAfterRollback(true)", code);
            Assert.Contains("FailureProcessingResult.ProceedWithRollBack", code);
            Assert.Contains("DeleteWarning(", code);

            // Lỗi giữa chừng: mọi nhánh catch đều rollback trước khi ném tiếp.
            MatchCollection catches = Regex.Matches(code, @"catch \((?:ToolException|Exception ex)\)\s*\{\s*RollBack\(transaction\);");
            Assert.Equal(2, catches.Count);
        }

        [Fact]
        public void StairsEditScope_OnlyInRevitTransactions_OpenedOnceInRunStairsScope()
        {
            // Đợt nâng cấp N2: cầu thang dùng StairsEditScope (một bước hoàn tác, mở khi không có Transaction nào đang mở). Như
            // Transaction, mọi chế độ sửa (StairsEditScope, SketchEditScope… lớp *EditScope) chỉ được nhắc tới trong
            // RevitTransactions.cs, chỉ tạo đúng một chỗ, trong RunStairsScope, tên theo ToolNames; Transaction bên trong mở bằng
            // chỗ duy nhất có sẵn (OneTransactionPlace_NamedByToolNames vẫn đếm một "new Transaction("). Chi tiết thứ tự (cổng
            // trước, huỷ khi lỗi): Nc2/Nc2StaticTests.RunStairsScope_….
            var editScope = new Regex(@"\b\w*EditScope\b");
            List<string> places = Sources(AllProjects).Where(s => editScope.IsMatch(s.Code)).Select(s => Rel(s.Path)).ToList();
            Assert.Equal(new[] { "src/AIchatREVIT.Tools/RevitTransactions.cs" }, places);

            string code = Sources("AIchatREVIT.Tools").Single(s => s.Path.EndsWith("RevitTransactions.cs", StringComparison.Ordinal)).Code;
            Match opened = Assert.Single(Regex.Matches(code, @"new\s+\w*EditScope\s*\(").Cast<Match>());
            // Đợt LV1 (gộp bước): tên chế độ sửa là StepTransactionName (bước Ctrl+Z của lệnh, hoặc tên bên trong khi lệnh là một bước của run_steps).
            Assert.Equal(opened.Index, code.IndexOf("new StairsEditScope(document, StepTransactionName(toolName))", StringComparison.Ordinal));
            int runStairs = code.IndexOf("private static WriteOutcome<T> RunStairsScope<T>(", StringComparison.Ordinal);
            int next = code.IndexOf("internal static ElementId StartNewStairs(", StringComparison.Ordinal);
            Assert.True(runStairs > 0 && opened.Index > runStairs && opened.Index < next, "StairsEditScope chỉ được tạo trong RunStairsScope");
            Assert.DoesNotContain("ToolErrors.StairsScopeNotSupported", code);
        }

        [Fact]
        public void UnitConversionCalls_OnlyInTheConverter_AndBackendOnlyCreatedByTheHost()
        {
            var convert = new Regex(@"\bConvert(?:To|From)InternalUnits\b|\bUnitTypeId\.|\bDisplayUnitType\.");
            List<string> converters = Sources(AllProjects).Where(s => convert.IsMatch(s.Code)).Select(s => Rel(s.Path)).ToList();
            Assert.Contains("src/AIchatREVIT.Tools/RevitUnitConverter.cs", converters);
            Assert.All(converters, file => Assert.True(IsFileOf(file, "RevitUnitConverter"), file));

            // RevitBackend gọi Revit API: chỉ McpHost tạo, và chỉ trong hàm chạy trên luồng chính (Execute → Drain).
            Assert.Equal(new[] { "src/AIchatREVIT.Addin/McpHost.cs" },
                Sources(AllProjects).Where(s => s.Code.Contains("new RevitBackend(")).Select(s => Rel(s.Path)).ToList());
        }

        [Fact]
        public void Geometry_UsesProjectElevation_NotLevelElevation()
        {
            // Level.Elevation đo từ gốc cao độ của loại tầng (có thể là Survey Point); toạ độ hình học phải dùng
            // ProjectElevation, nếu không phần tử bị đặt lệch cao độ khi gốc dự án khác gốc khảo sát.
            // Đợt nâng cấp N0: mọi file RevitWriter*.cs (và RevitBackend*.cs, nơi các đợt có thể dựng toạ độ để đọc) đều theo luật này.
            List<(string Path, string Code)> geometry = Sources("AIchatREVIT.Tools")
                .Where(s => IsFileOf(Rel(s.Path), "RevitWriter") || IsFileOf(Rel(s.Path), "RevitBackend")).ToList();
            Assert.Contains(geometry, s => Rel(s.Path) == "src/AIchatREVIT.Tools/RevitWriter.cs");
            foreach ((string path, string code) in geometry)
            {
                Assert.DoesNotMatch(new Regex(@"new XYZ\([^;]*\.Elevation\b"), code);
            }

            string writer = geometry.Single(s => Rel(s.Path) == "src/AIchatREVIT.Tools/RevitWriter.cs").Code;
            Assert.Contains("level.ProjectElevation", writer);
        }

        [Fact]
        public void DeleteConfirmation_CountsWhatRevitDeletesAlong_AndSetParameterRefusesTypes()
        {
            // Hộp xác nhận xoá phải đếm phần tử Revit xoá kèm (cửa trên tường, mặt bằng của tầng, phần tử dùng loại…);
            // Revit giả trong test không biết hết quan hệ này nên kiểm thêm ở đây rằng lớp Revit hỏi đúng API.
            string backend = Sources("AIchatREVIT.Tools").Single(s => Rel(s.Path) == "src/AIchatREVIT.Tools/RevitBackend.cs").Code;
            Assert.Contains("GetDependentElements(", backend);
            Assert.Contains("IsType = element is ElementType", backend);
            string writer = Sources("AIchatREVIT.Tools").Single(s => Rel(s.Path) == "src/AIchatREVIT.Tools/RevitWriter.cs").Code;
            Assert.Contains("element is ElementType", writer);
        }

        [Fact]
        public void RevitTransactions_RunOnlyFromBackendRunWrite_AndToolsWriteOnlyThroughTheSafetyGate()
        {
            List<string> runners = Sources(AllProjects).Where(s => s.Code.Contains("RevitTransactions.Run")).Select(s => Rel(s.Path)).ToList();
            Assert.Equal(new[] { "src/AIchatREVIT.Tools/RevitBackend.cs" }, runners);

            // Lệnh chỉ ghi qua ToolContext.Write (cổng an toàn rồi mới RunWrite); mỗi lệnh ghi đúng một lần gọi. Đợt nâng cấp N0:
            // số lệnh ghi đếm theo danh mục (trước N0 viết cứng 11), quét cả thư mục Groups/ của các đợt.
            List<(string Path, string Code)> core = Sources("AIchatREVIT.Tools.Core").ToList();
            Assert.Equal(new[] { "src/AIchatREVIT.Tools.Core/ToolContext.cs" },
                core.Where(s => Regex.IsMatch(s.Code, @"\.RunWrite\s*\(")).Select(s => Rel(s.Path)).ToList());
            // Vẽ shop B1: lệnh chỉ ghi dữ liệu dự án đi qua SaveProjectData (cùng cổng, không mở Transaction); ToolContext.cs định nghĩa nó.
            // shop_register gọi SaveProjectData ở ba nhánh (trình, trả lời, góp ý) nên đếm lệnh, không đếm chỗ gọi: hai lệnh, và chỉ ở ShopRegisterTools.
            int writes = core.Sum(s => Regex.Matches(s.Code, @"context\.Write\s*\(").Count) + 2;
            Assert.Equal(new[] { "src/AIchatREVIT.Tools.Core/Groups/ShopRegisterTools.cs" },
                core.Where(s => Regex.IsMatch(s.Code, @"\.SaveProjectData\s*\(")).Select(s => Rel(s.Path)).ToList());
            Assert.Equal(AIchatREVIT.Tools.Core.ToolCatalog.CreateEverything().Count(t => t.Writes), writes);
            Assert.True(writes >= 11);
            string gate = core.Single(s => s.Path.EndsWith("ToolContext.cs", StringComparison.Ordinal)).Code;
            Assert.True(gate.IndexOf("Gate.Review(", StringComparison.Ordinal) < gate.IndexOf("Backend.RunWrite(", StringComparison.Ordinal));
            string save = gate.Substring(gate.IndexOf("public T SaveProjectData<T>", StringComparison.Ordinal));
            Assert.True(save.IndexOf("Gate.Review(", StringComparison.Ordinal) < save.IndexOf("return save();", StringComparison.Ordinal));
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

            // Trong add-in, chỉ McpHost (hàng đợi lệnh của Claude) và RevitFileHost (hàng đợi đọc file Revit, việc A4) gọi Drain. ExternalEvent.Create có đúng bốn nơi: RevitFileHost (chỉ mở ngầm bản tạm, đóng không lưu), McpHost (lệnh MCP), UndoHost (đợt LV1-HT:
            // ExternalEvent riêng của nút Hoàn tác để có UIApplication hợp lệ khi gửi Undo / Redo; không chạy lệnh nào của Claude, không gọi Drain) và
            // CreatedElementsHost (đợt UX 2, đợt B, U4: ExternalEvent riêng của nút Chọn / Phóng tới trên thẻ "Đã tạo"; chỉ đọc và đổi phần chọn, không Transaction, không gọi Drain).
            List<(string Path, string Code)> addin = Sources("AIchatREVIT.Addin").ToList();
            Assert.Equal(new[] { "src/AIchatREVIT.Addin/CreatedElementsHost.cs", "src/AIchatREVIT.Addin/McpHost.cs", "src/AIchatREVIT.Addin/RevitFileHost.cs", "src/AIchatREVIT.Addin/UndoHost.cs" },
                addin.Where(s => s.Code.Contains("ExternalEvent.Create")).Select(s => Rel(s.Path)).OrderBy(p => p, StringComparer.Ordinal).ToList());
            Assert.Equal(new[] { "src/AIchatREVIT.Addin/McpHost.cs", "src/AIchatREVIT.Addin/RevitFileHost.cs" },
                addin.Where(s => s.Code.Contains(".Drain(")).Select(s => Rel(s.Path)).OrderBy(p => p, StringComparer.Ordinal).ToList());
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

        [Fact]
        public void VersionDifferences_IfDirectives_OnlyInRevitCompat()
        {
            // Quy tắc "khác biệt giữa các đời gom về một nơi": trong lớp lệnh, #if chỉ được có trong các file RevitCompat*.cs
            // (đợt nâng cấp N0 chia RevitCompat thành nhiều file; "một nơi" vẫn là lớp RevitCompat).
            var directive = new Regex(@"^\s*#\s*(if|elif)\b", RegexOptions.Multiline);
            foreach ((string path, string code) in Sources("AIchatREVIT.Tools", "AIchatREVIT.Tools.Core"))
            {
                Assert.False(directive.IsMatch(code) && !IsFileOf(Rel(path), "RevitCompat"), Rel(path) + ": #if chỉ được có trong RevitCompat*.cs");
            }
        }

        [Fact]
        public void PartialClassFiles_DeclareOnlyTheirOwnClass()
        {
            // Đợt nâng cấp N0: các test tĩnh nhận "file X*.cs" thay cho "đúng file X.cs". Để miễn trừ đó không thành kẽ hở, mỗi file
            // X.<phần>.cs chỉ được khai đúng lớp X (partial), không lớp nào khác, và lớp X vẫn còn file gốc X.cs.
            string[] families = { "RevitBackend", "RevitWriter", "RevitCompat", "RevitUnitConverter", "RevitTransactions" };
            var declaration = new Regex(@"\b(class|struct|interface|enum|record)\s+(\w+)");
            foreach ((string path, string code) in Sources("AIchatREVIT.Tools"))
            {
                string rel = Rel(path);
                string? family = families.FirstOrDefault(f => IsFileOf(rel, f));
                if (family == null || rel == "src/AIchatREVIT.Tools/" + family + ".cs")
                {
                    continue;
                }

                Assert.NotEqual("RevitTransactions", family); // chỗ mở bước hoàn tác chỉ có một file (đợt N2 sửa chính file đó)
                List<Match> declared = declaration.Matches(code).Cast<Match>().ToList();
                Assert.True(declared.Count == 1 && declared[0].Groups[2].Value == family, rel + ": chỉ được khai lớp " + family);
                Assert.Matches(@"\bpartial\s+class\s+" + family + @"\b", code);
            }

            foreach (string family in new[] { "RevitBackend", "RevitWriter", "RevitCompat" })
            {
                string root = Sources("AIchatREVIT.Tools").Single(s => Rel(s.Path) == "src/AIchatREVIT.Tools/" + family + ".cs").Code;
                Assert.Matches(@"\bpartial\s+class\s+" + family + @"\b", root);
            }
        }

        /// <summary>Đường dẫn là file X.cs hoặc X.&lt;phần&gt;.cs của lớp X trong project Tools (đợt nâng cấp N0).</summary>
        private static bool IsFileOf(string rel, string type) =>
            Regex.IsMatch(rel, "^src/AIchatREVIT\\.Tools/" + type + @"(\.[A-Za-z0-9]+)*\.cs$");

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
