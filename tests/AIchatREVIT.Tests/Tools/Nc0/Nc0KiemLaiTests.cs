using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Nc0
{
    /// <summary>
    /// Bước test N0 (09/12/2026): chặn các kẽ hở của chỗ cắm mà test của N0 chưa chặn, tìm được khi thử thêm hai nhóm lệnh theo
    /// <c>docs/nang-cap/cho-cam.md</c> và cấy lỗi (<c>docs/ban-giao/nc0-test.md</c>, mục "Cấy lỗi"). Các test ở đây chạy trên danh
    /// mục thật nên tự áp cho mọi nhóm lệnh N1…N10 đăng ký sau này.
    /// </summary>
    public sealed class Nc0KiemLaiTests
    {
        [Fact]
        public void EveryWriteTool_DeclaresAtLeastTheElementsItChanges_AndToolsThatOnlyChangeExistingElementsCheckOwnership()
        {
            // "Báo ít mà làm nhiều" cho lệnh SỬA phần tử đã có: Gd4AttackTests.EveryCreateTool_… bỏ qua các lệnh khai ở
            // CountsExistingElements, nên một lệnh xoay / đổi tên / đổi dốc khai 0 hay 1 phần tử cho cổng mà sửa 500 phần tử thì
            // không test chung nào bắt và cổng không hỏi. Ở đây: số phần tử thật sự đổi (thêm, bớt, khác dòng dấu vân tay) không
            // được lớn hơn số khai cho cổng, với MỌI lệnh ghi. Lệnh không tạo phần tử mới (chỉ sửa / xoá) phải hỏi quyền sửa
            // phần tử workshared (WriteIntent.ElementIds), nếu không phần tử người khác đang giữ bị sửa lặng lẽ.
            using (var h = new ToolHarness())
            {
                foreach (KeyValuePair<string, string> sample in WriteToolSamples.Create(h.Revit))
                {
                    Dictionary<long, string> before = ElementLines(h.Revit);
                    int checksBefore = h.Revit.OwnershipChecks;
                    int exportedBefore = h.Revit.ExportedFiles.Count;
                    h.Ok(sample.Key, sample.Value);
                    Dictionary<long, string> after = ElementLines(h.Revit);

                    int changed = before.Keys.Union(after.Keys)
                        .Count(id => !before.TryGetValue(id, out string? a) || !after.TryGetValue(id, out string? b) || a != b);
                    int declared = h.Log.Last.ElementCount ?? 0;
                    if (sample.Key.StartsWith(WriteIntent.ExportToolPrefix, StringComparison.Ordinal))
                    {
                        // Đợt nâng cấp 2 (M0): lệnh xuất (tên export_…) ghi file, KHÔNG đổi mô hình và khai 0 phần tử (chặt hơn lệnh ghi).
                        Assert.True(changed == 0, sample.Key + ": lệnh xuất đổi " + changed + " phần tử trong mô hình giả");
                        Assert.True(declared == 0, sample.Key + ": lệnh xuất khai " + declared + " phần tử cho cổng (phải là 0)");
                        Assert.True(h.Revit.ExportedFiles.Count > exportedBefore, sample.Key + ": mẫu xuất không ghi file nào");
                        continue;
                    }

                    Assert.True(changed >= 1, sample.Key + ": mẫu không đổi gì trong mô hình giả");
                    Assert.True(changed <= declared, sample.Key + " đổi " + changed + " phần tử nhưng chỉ khai " + declared + " cho cổng an toàn");

                    bool createdNothing = after.Keys.Except(before.Keys).Count() == 0;
                    if (createdNothing)
                    {
                        Assert.True(h.Revit.OwnershipChecks > checksBefore,
                            sample.Key + " sửa phần tử đã có mà không khai WriteIntent.ElementIds (không kiểm phần tử workshared)");
                    }
                }
            }
        }

        [Fact]
        public void StairsEditScope_IsUsedOnlyByTheStairsGroup()
        {
            // WriteScope.StairsEdit chỉ dành cho lệnh cầu thang (đợt N2, file Groups/Stairs*.cs). Lệnh khác dùng nó thì trên Revit
            // thật ghi theo đường StairsEditScope (hoặc báo "chưa hỗ trợ" trước N2) thay cho Transaction thường. Ép kiểu số sang
            // WriteScope cũng bị chặn để không lách được tên.
            var use = new Regex(@"\bStairsEdit\b|(?<!\btypeof\s*)\(\s*WriteScope\s*\)");
            var allowed = new Regex(@"^src/AIchatREVIT\.Tools\.Core/(Backend\.cs|Groups/Stairs\w*\.cs)$|^src/AIchatREVIT\.Tools/RevitTransactions\.cs$");
            List<string> users = SourceFiles("AIchatREVIT.Tools.Core", "AIchatREVIT.Tools")
                .Where(f => use.IsMatch(WithoutComments(File.ReadAllText(f))))
                .Select(Rel)
                .ToList();
            Assert.Contains("src/AIchatREVIT.Tools.Core/Backend.cs", users);
            Assert.All(users, rel => Assert.True(allowed.IsMatch(rel), rel + ": chỉ lệnh cầu thang (Groups/Stairs*.cs) được dùng WriteScope.StairsEdit"));
        }

        [Fact]
        public void EachUpgradeGroup_HasAUniqueName_AndIsRegisteredUnderItsOwnPlaceholder()
        {
            // Hai nhóm cùng tên làm lỗi đăng ký khó đọc; nhóm đăng ký dưới chỗ giữ của đợt khác thì hai đợt song song có thể cùng
            // thêm dòng vào một chỗ và git gộp chồng. Tên nhóm của đợt N<k> bắt đầu bằng "nc<k>-" và dòng đăng ký nằm dưới "// nc<k>:";
            // đợt nâng cấp 2 (M0): tên nhóm của đợt M<k> bắt đầu bằng "m<k>-" và dòng đăng ký nằm dưới "// m<k>:".
            Assert.Equal(ToolGroups.All.Count, ToolGroups.All.Select(g => g.Name).Distinct(StringComparer.Ordinal).Count());
            Assert.Equal(ToolGroups.All.Count, ToolGroups.All.Distinct().Count());
            Assert.Equal("core", ToolGroups.All[0].Name);

            string[] lines = File.ReadAllLines(RepoLayout.PathOf("src", "AIchatREVIT.Tools.Core", "ToolGroups.cs"));
            var marker = new Regex(@"^\s*// (nc|m)(\d+): ");
            var registration = new Regex(@"^\s*(\w+)\.Group,\s*$");
            string? slot = null;
            var registered = new List<string>();
            foreach (string line in lines)
            {
                Match m = marker.Match(line);
                if (m.Success)
                {
                    slot = m.Groups[1].Value + int.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture).ToString(System.Globalization.CultureInfo.InvariantCulture);
                    continue;
                }

                Match r = registration.Match(line);
                if (!r.Success || slot == null)
                {
                    continue;
                }

                Type? owner = typeof(ToolGroups).Assembly.GetType("AIchatREVIT.Tools.Core." + r.Groups[1].Value);
                Assert.True(owner != null, r.Groups[1].Value + ": nhóm phải nằm trong namespace AIchatREVIT.Tools.Core");
                var group = (IToolGroup)owner!.GetField("Group", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
                Assert.Matches(@"^" + slot + @"-[a-z0-9]+(-[a-z0-9]+)*$", group.Name);
                registered.Add(group.Name);
            }

            Assert.Equal(ToolGroups.All.Skip(1).Select(g => g.Name), registered);
        }

        [Fact]
        public void LimitClassesAndBackendInterfaces_AreExtendedOnlyInTheirOwnFiles()
        {
            // Test số khách gặp bỏ qua mọi file ToolLimits*.cs. Nếu file nhóm lệnh (Groups/XxxTools.cs) tự khai thêm
            // "partial class ToolLimits { const int Max = 500; }" thì số đó nằm ngoài các file được duyệt mà test không thấy. Tương
            // tự, phần mở rộng IRevitBackend / IRevitWriter chỉ ở Backend*.cs (cho-cam.md mục 2).
            var limits = new Regex(@"\bpartial\s+class\s+(ToolLimits|ToolDefaults|SafetyLimits)\b");
            var backend = new Regex(@"\bpartial\s+interface\s+(IRevitBackend|IRevitWriter)\b");
            foreach (string file in SourceFiles("AIchatREVIT.Tools.Core", "AIchatREVIT.Tools"))
            {
                string code = WithoutComments(File.ReadAllText(file));
                string name = Path.GetFileName(file);
                if (limits.IsMatch(code))
                {
                    Assert.Matches(@"^ToolLimits(\.[A-Za-z0-9]+)*\.cs$", name);
                }

                if (backend.IsMatch(code))
                {
                    Assert.Matches(@"^Backend(\.[A-Za-z0-9]+)*\.cs$", name);
                }
            }
        }

        [Fact]
        public void RealAndFakeRevit_AgreeOnWhichKindsHaveAProjectDefaultType()
        {
            // FindType không tên dùng loại mặc định của dự án. Revit giả phải có mặc định cho đúng các loại mà lớp Revit thật hỏi
            // Document.GetDefaultElementTypeId, nếu không test của đợt sau đúng trên Revit giả mà sai trên Revit thật (hoặc ngược lại).
            string backend = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Tools", "RevitBackend.cs"));
            int start = backend.IndexOf("public long? GetDefaultTypeId(TypeKind kind)", StringComparison.Ordinal);
            Assert.True(start >= 0);
            int end = backend.IndexOf("GetDefaultElementTypeId(", start, StringComparison.Ordinal);
            Assert.True(end > start);
            List<TypeKind> real = Regex.Matches(backend.Substring(start, end - start), @"case TypeKind\.(\w+):").Cast<Match>()
                .Select(m => (TypeKind)Enum.Parse(typeof(TypeKind), m.Groups[1].Value)).OrderBy(k => k).ToList();
            List<TypeKind> fake = new FakeRevit().DefaultTypes.Keys.OrderBy(k => k).ToList();
            Assert.Equal(real, fake);
        }

        /// <summary>Dòng dấu vân tay của từng phần tử (bỏ hai dòng tầng, trục ở cuối), theo id.</summary>
        private static Dictionary<long, string> ElementLines(FakeRevit revit) =>
            revit.Fingerprint().Split('\n')
                .Where(l => l.Length > 0 && char.IsDigit(l[0]))
                .ToDictionary(l => long.Parse(l.Substring(0, l.IndexOf('|')), System.Globalization.CultureInfo.InvariantCulture), l => l);

        private static IEnumerable<string> SourceFiles(params string[] projects)
        {
            string sep = Path.DirectorySeparatorChar.ToString();
            return projects.SelectMany(p => Directory.EnumerateFiles(RepoLayout.PathOf("src", p), "*.cs", SearchOption.AllDirectories))
                .Where(f => !f.Contains(sep + "obj" + sep) && !f.Contains(sep + "bin" + sep));
        }

        private static string Rel(string path) =>
            path.Substring(RepoLayout.PathOf().Length).TrimStart(Path.DirectorySeparatorChar).Replace(Path.DirectorySeparatorChar, '/');

        /// <summary>Bỏ dòng chú thích (// và ///) để chữ trong chú thích không làm test sai.</summary>
        private static string WithoutComments(string code) =>
            string.Join("\n", code.Split('\n').Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)));
    }
}
