using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace AIchatREVIT.Tests.Tools.M2
{
    /// <summary>Đợt nâng cấp 2, bước M2: quy tắc quét mã riêng của phần xuất bản.</summary>
    public sealed class M2StaticTests
    {
        private static string Code(string project, string rel) =>
            StaticSources.Of(project).Single(s => s.Rel.EndsWith(rel, StringComparison.Ordinal)).Code;

        [Fact]
        public void EveryRevitWrite_InTheExportTools_GetsItsFileNameFromTheExportFolder_RightBefore()
        {
            // export_sheets / export_ifc: mọi lời gọi writer.ExportM2… nằm trong lambda của ExportOne (ExportOne gọi FilePath ngay trước).
            foreach (string file in new[] { "Groups/ExportSheetTools.cs", "Groups/ExportIfcTools.cs" })
            {
                string code = Code("AIchatREVIT.Tools.Core", file);
                foreach (Match call in Regex.Matches(code, @"writer\.ExportM2\w+\(").Cast<Match>())
                {
                    string before = code.Substring(0, call.Index);
                    int one = before.LastIndexOf("ExportOne(", StringComparison.Ordinal);
                    Assert.True(one >= 0 && before.Length - one < 400, file + ": writer.ExportM2 phải nằm trong ExportOne(...)");
                }
            }

            string sheets = Code("AIchatREVIT.Tools.Core", "Groups/ExportSheetTools.cs");
            string exportOne = sheets.Substring(sheets.IndexOf("internal static void ExportOne(", StringComparison.Ordinal));
            Assert.True(exportOne.IndexOf("folder.FilePath(", StringComparison.Ordinal) < exportOne.IndexOf("export(", StringComparison.Ordinal));

            // export_schedules: FilePath ngay trước WriteM2Workbook.
            string schedules = Code("AIchatREVIT.Tools.Core", "Groups/ExportScheduleTools.cs");
            int write = schedules.IndexOf("writer.WriteM2Workbook(", StringComparison.Ordinal);
            int path = schedules.LastIndexOf("folder.FilePath(", write, StringComparison.Ordinal);
            Assert.True(path > 0 && write - path < 300);
        }

        [Fact]
        public void ExportInBackground_IsOnlyInRevitCompatM2_AndRevitExportsOnlyInRevitWriterM2()
        {
            List<string> background = StaticSources.Of("AIchatREVIT.Tools", "AIchatREVIT.Addin")
                .Where(s => s.Code.IndexOf("SetExportInBackground", StringComparison.Ordinal) >= 0).Select(s => s.Rel).ToList();
            Assert.Equal(new[] { "src/AIchatREVIT.Tools/RevitCompat.M2.cs" }, background);

            string writer = Code("AIchatREVIT.Tools", "RevitWriter.M2.cs");
            Assert.Equal(3, Regex.Matches(writer, @"_doc\.Export\(").Count);
            Assert.DoesNotContain("Transaction(", writer, StringComparison.Ordinal);
        }

        [Fact]
        public void XlsxWriter_WritesNoFormulasAndRemovesNothing()
        {
            string code = Code("AIchatREVIT.Tools.Core", "Export/XlsxWriter.cs");
            Assert.DoesNotContain("\"f\"", code, StringComparison.Ordinal);
            Assert.DoesNotContain("Delete", code, StringComparison.Ordinal);
            Assert.DoesNotContain("File.Move", code, StringComparison.Ordinal);
            Assert.Contains("FileMode.CreateNew", code, StringComparison.Ordinal);
        }

        [Fact]
        public void ExportFolderButton_OpensOnlyTheExportRoot_ThroughTheAllowedLauncher()
        {
            string command = Code("AIchatREVIT.Addin", "Commands/OpenExportFolderCommand.cs");
            Assert.Contains("new SystemProcessLauncher().Start(", command, StringComparison.Ordinal);
            Assert.Contains("locations.Root", command, StringComparison.Ordinal);
            Assert.Contains("SafePaths.Problem(", command, StringComparison.Ordinal);
            Assert.DoesNotContain("Process.Start", command, StringComparison.Ordinal);
            Assert.DoesNotContain("ProcessStartInfo", command, StringComparison.Ordinal);

            string ribbon = Code("AIchatREVIT.Addin", "RibbonSetup.cs");
            Assert.Single(Regex.Matches(ribbon, @"typeof\(OpenExportFolderCommand\)").Cast<Match>());
        }
    }
}
