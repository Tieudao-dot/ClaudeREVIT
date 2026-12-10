using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tests.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;
using Xunit.Abstractions;

namespace AIchatREVIT.Tests.Tools.M5
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M5: ba lệnh có mặt đúng chỗ, đúng cờ, trong ngân sách <c>tools/list</c>, đi qua HTTP thật; kiểm tĩnh phần
    /// Revit thật (không chạy được khi không có Revit): nạp family không ghi đè, không có Transaction riêng, không đường xoá.
    /// </summary>
    public sealed class M5StaticTests
    {
        internal static readonly string[] M5Tools =
        {
            HostedFamilyTools.PlaceHostedFamilies, LibraryFamilyTools.FindLibraryFamilies, LibraryFamilyTools.LoadFamily,
        };

        private readonly ITestOutputHelper _output;

        public M5StaticTests(ITestOutputHelper output)
        {
            _output = output;
        }

        [Fact]
        public void ThreeTools_AreRegisteredUnderTheM5Placeholder_WithVietnameseNamesAndRightFlags()
        {
            List<ToolSpec> catalog = ToolCatalog.CreateAll().ToList();
            List<string> names = catalog.Select(t => t.Name).ToList();
            int first = names.IndexOf(HostedFamilyTools.PlaceHostedFamilies);
            Assert.True(first > names.IndexOf(StairsSketchTools.CreateSketchedStairs));
            Assert.Equal(M5Tools, names.Skip(first).Take(3));
            Assert.Equal("Đặt family gắn chủ", ToolNames.DisplayNames[HostedFamilyTools.PlaceHostedFamilies]);
            Assert.Equal("Tìm family trong thư viện", ToolNames.DisplayNames[LibraryFamilyTools.FindLibraryFamilies]);
            Assert.Equal("Nạp family", ToolNames.DisplayNames[LibraryFamilyTools.LoadFamily]);

            ToolSpec place = catalog.Single(t => t.Name == HostedFamilyTools.PlaceHostedFamilies);
            ToolSpec find = catalog.Single(t => t.Name == LibraryFamilyTools.FindLibraryFamilies);
            ToolSpec load = catalog.Single(t => t.Name == LibraryFamilyTools.LoadFamily);
            Assert.True(place.Writes);
            Assert.False(find.Writes);
            Assert.True(load.Writes);
            Assert.All(new[] { place, find, load }, t => Assert.False(t.Destructive, t.Name));
            Assert.Contains("one undo step", place.Description);
            Assert.Contains("one undo step", load.Description);
            Assert.Contains("Never replaces", load.Description);
            Assert.Contains("place_family_instance", place.Description);

            Assert.Equal(new[] { "m5-family" }, ToolGroups.All.Select(g => g.Name).Where(n => n.StartsWith("m5-", StringComparison.Ordinal)));
            string groups = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Tools.Core", "ToolGroups.cs"));
            Assert.Matches(new Regex(@"// m5:[^\n]*\n\s*HostedFamilyTools\.Group,"), groups);
        }

        [Fact]
        public void ToolList_M5Share_IsWithinItsBudget()
        {
            int used = ToolGroups.All.Where(g => g.Name.StartsWith("m5-", StringComparison.Ordinal))
                .SelectMany(g => g.Tools)
                .Sum(t => t.Create().ToDefinition().ToJson().ToJson().Length + 1);
            int total = ToolCatalog.CreateAll().Sum(t => t.ToDefinition().ToJson().ToJson().Length + 1);
            _output.WriteLine("M5: " + used + " ký tự tools/list (phần của bước " + M0.M0StaticTests.Budget[5] + "); cả danh mục lệnh Revit: " + total);
            Assert.True(used <= M0.M0StaticTests.Budget[5], "M5 dùng " + used);
        }

        [Fact]
        public async Task OverHttp_ToolsAreListed_WithTitlesAndReadOnlyHints()
        {
            using (var h = new ToolHarness())
            using (var server = new McpHttpServer(h.Service, McpToken.FromValue(RawHttp.Token)))
            {
                server.Start();
                HttpReply list = await RawHttp.RpcAsync(server.Port, "tools/list");
                Assert.Equal(200, list.Status);
                List<JsonValue> tools = list.Json["result"]["tools"].Items.Where(t => M5Tools.Contains(t["name"].AsString)).ToList();
                Assert.Equal(3, tools.Count);
                Assert.Equal(new bool?[] { false, true, false }, tools.Select(t => t["annotations"]["readOnlyHint"].AsBoolean).ToArray());
                Assert.Equal("Nạp family", tools[2]["title"].AsString);
                Assert.Equal(new[] { "library", "rfa", "types" }, tools[2]["inputSchema"]["properties"].Properties.Select(m => m.Key).ToArray());
            }
        }

        [Fact]
        public void RevitLayer_LoadsWithoutOverwriting_HasNoOwnTransaction_AndNoRemovalPath()
        {
            string writer = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Tools", "RevitWriter.M5.cs"));
            string backend = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Tools", "RevitBackend.M5.cs"));
            string options = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Tools", "NoOverwriteFamilyLoadOptions.cs"));
            foreach (string code in new[] { writer, backend, options })
            {
                Assert.DoesNotContain("Transaction", code.Replace("RevitTransactions", string.Empty).Replace("Transaction do", string.Empty));
                Assert.DoesNotContain("Delete", code);
                Assert.DoesNotContain("UnitUtils", code);
                Assert.DoesNotContain("#if", code);
            }

            // Mọi lần nạp đi qua lựa chọn không ghi đè; family trùng tên: không nạp (false), không ghi đè giá trị tham số.
            Assert.Equal(2, Regex.Matches(writer, @"_doc\.LoadFamily(Symbol)?\(").Count);
            Assert.Equal(2, Regex.Matches(writer, @"_doc\.LoadFamily(Symbol)?\([^;]*, options, out ").Count);
            Assert.Contains("var options = new NoOverwriteFamilyLoadOptions();", writer);
            Assert.Matches(new Regex(@"OnFamilyFound\(bool familyInUse, out bool overwriteParameterValues\)\s*\{\s*overwriteParameterValues = false;\s*return false;"), options);
            Assert.Matches(new Regex(@"source = FamilySource\.Project;\s*overwriteParameterValues = false;"), options);

            // Thư viện chỉ lấy từ Revit (Places), đời file đọc bằng BasicFileInfo; đọc lỗi thì "không đọc được", không ném ra Revit.
            Assert.Contains("GetLibraryPaths()", backend);
            Assert.Contains("BasicFileInfo.Extract(fullPath)", backend);
        }

        [Fact]
        public void LibrarySession_IsNotATurnHookOfTheSafetyGate()
        {
            // Đặt số lần nạp về 0 không phải BeginTurn của cổng an toàn (chỉ khung chat gọi được BeginTurn, SafetyBypassTests).
            Assert.Null(typeof(FamilyLibrarySession).GetMethod("BeginTurn"));
            Assert.False(typeof(ITurnAwareGate).IsAssignableFrom(typeof(FamilyLibrarySession)));
            var session = new FamilyLibrarySession();
            for (int i = 0; i < ToolLimits.MaxFamilyLoadsPerTurn; i++)
            {
                Assert.True(session.TryReserveLoad());
            }

            Assert.False(session.TryReserveLoad());
            session.ReleaseLoad();
            Assert.True(session.TryReserveLoad());
            session.NewChatMessage();
            Assert.Equal(0, session.LoadsInTurn);
        }

        [Fact]
        public void LibrarySession_RemembersAtMostTheTechnicalLimit_OldestFirstOut()
        {
            var session = new FamilyLibrarySession();
            for (int i = 0; i <= ToolLimits.MaxRememberedLibraryResults; i++)
            {
                session.Remember("Lib", "f/" + i + ".rfa");
            }

            Assert.False(session.WasFound("Lib", "f/0.rfa"));
            Assert.True(session.WasFound("Lib", "f/1.rfa"));
            Assert.True(session.WasFound(" lib ", "F\\" + ToolLimits.MaxRememberedLibraryResults + ".RFA"));
            Assert.False(session.WasFound("Other", "f/1.rfa"));
        }
    }
}
