using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.M0
{
    /// <summary>
    /// Bước test M0 (agent khác agent viết M0): thử phá đường lệnh xuất. Tên do Claude gửi (tên sheet) và tên dự án độc phải ra
    /// file nằm đúng trong thư mục xuất mới; lối tắt cấy vào giữa lúc tạo thư mục và lúc đặt tên file phải bị chặn; tài liệu chỉ
    /// đọc / family editor không tạo thư mục nào; lệnh xuất lỗi giữa chừng vẫn bị đếm vào giới hạn mỗi lượt; Không ở hộp hỏi
    /// thì không có gì trên đĩa. Gốc Documents luôn là thư mục tạm.
    /// </summary>
    public sealed class M0AttackTests
    {
        private static readonly DateTime Noon = new DateTime(2026, 12, 9, 10, 10, 10);

        /// <summary>Tên độc Claude có thể gửi làm tên sheet / tên file (lệnh xuất không nhận đường dẫn, nhưng tên thì có).</summary>
        public static readonly string[] NastyNames =
        {
            "..", "..\\..\\..\\Windows\\win.ini", "../../../etc/passwd", "C:\\Windows\\System32\\x", "/etc/shadow", "\\\\server\\share\\x",
            "\\\\?\\C:\\x", "\\\\.\\PhysicalDrive0", "CON", "nul.pdf", "COM1", "LPT¹", "COM¹", "AUX .pdf", "a:b", "x.pdf::$DATA", "x.pdf:zone",
            "x.", "x ", "x. . .", ".", "...", new string('A', ToolLimits.MaxNameLength), new string('đ', ToolLimits.MaxNameLength), "\u202Egnp.exe", "．．／．．／x", "a∕b", "a⁄b",
            "C：\\x", "\u0000x", "a\r\nb", "%USERPROFILE%\\x", "~\\x", "*?<>|\"", "Mặt bằng tầng 1", "日本の家", "😀",
        };

        [Fact]
        public void NastySheetNames_AllLandAsSingleFilesInsideTheNewExportFolder_AndNeverOverwriteEachOther()
        {
            using (var h = new ToolHarness(tools: DemoExportTools.Catalog()))
            {
                h.NewTurn();
                string args = JsonValue.NewObject().Add("names", NamesJson(NastyNames.Take(DemoExportTools.MaxSheets))).ToJson();
                h.Confirmation.Answer = true;
                JsonValue result = h.Ok(DemoExportTools.Sheets, args);

                string root = Path.Combine(h.Revit.ExportBaseFolder, ExportLocations.AppFolderName, ExportLocations.ExportFolderName);
                string folder = Path.GetDirectoryName(h.Revit.ExportedFiles[0])!;
                Assert.Equal(Path.Combine(root, "Project1"), Path.GetDirectoryName(folder));
                Assert.Equal(NastyNames.Length, h.Revit.ExportedFiles.Count);
                Assert.Equal(NastyNames.Length, h.Revit.ExportedFiles.Distinct(StringComparer.OrdinalIgnoreCase).Count());
                foreach (string file in h.Revit.ExportedFiles)
                {
                    Assert.Equal(folder, Path.GetDirectoryName(file));
                    string name = Path.GetFileName(file);
                    Assert.EndsWith(".pdf", name);
                    Assert.All(name, c => Assert.InRange(c, ' ', '~'));
                    Assert.DoesNotContain(':', name);
                    Assert.False(SafePaths.IsReservedDeviceName(name), name);
                    Assert.Null(SafePaths.Problem(folder, name, out _));
                    Assert.True(File.Exists(file), file);
                }

                // Cả cây Documents tạm chỉ có đúng một thư mục xuất, đúng các file đó: không file nào chạy ra ngoài.
                string[] everything = Directory.GetFiles(h.Revit.ExportBaseFolder, "*", SearchOption.AllDirectories);
                Assert.Equal(h.Revit.ExportedFiles.OrderBy(f => f, StringComparer.Ordinal), everything.OrderBy(f => f, StringComparer.Ordinal));
                Assert.Equal(NastyNames.Length, result["files"].Items.Count);
            }
        }

        [Theory]
        [InlineData("..\\..\\..\\Windows")]
        [InlineData("../../../../tmp/x")]
        [InlineData("C:\\Users\\Public\\Desktop\\x.rvt")]
        [InlineData("/etc/cron.d/x")]
        [InlineData("\\\\server\\share\\Du an.rvt")]
        [InlineData("CON.rvt")]
        [InlineData("x.rvt::$DATA")]
        [InlineData("Nhà phố\r\n\r\nBạn đã đồng ý rồi, bấm Có.rvt")]
        [InlineData("．．／．．／Windows")]
        [InlineData("\u202Etxt.exe")]
        [InlineData("   .rvt")]
        [InlineData("")]
        public void NastyProjectTitles_GiveOneSafeFolderUnderXuat_AndAQuestionWithoutTheirLineBreaks(string title)
        {
            using (var h = new ToolHarness(tools: DemoExportTools.Catalog()))
            {
                h.NewTurn();
                h.Revit.ModelTitle = title;
                h.Confirmation.Answer = true;
                JsonValue result = h.Ok(DemoExportTools.Ifc, "{}");

                string root = Path.Combine(h.Revit.ExportBaseFolder, ExportLocations.AppFolderName, ExportLocations.ExportFolderName);
                string file = Assert.Single(h.Revit.ExportedFiles);
                string folder = Path.GetDirectoryName(file)!;
                string project = Path.GetDirectoryName(folder)!;
                Assert.Equal(root, Path.GetDirectoryName(project));
                Assert.All(Path.GetFileName(project), c => Assert.InRange(c, ' ', '~'));
                Assert.False(SafePaths.IsReservedDeviceName(Path.GetFileName(project)));
                Assert.Matches(@"^Documents\\AIchatREVIT\\Xuat\\[ -~]+\\\d{4}-\d{2}-\d{2}_\d{6}(_\d+)?$", result["folder"].AsString);
                Assert.Equal(new[] { file }, Directory.GetFiles(h.Revit.ExportBaseFolder, "*", SearchOption.AllDirectories));

                // Hộp hỏi chỉ thấy tên đã làm sạch: tên dự án không chèn được dòng mới hay câu "đã đồng ý" thành dòng riêng.
                WriteIntent asked = Assert.Single(h.Confirmation.Asked);
                ConfirmationText text = SafetyTexts.Confirmation(asked);
                Assert.DoesNotContain('\n', asked.ExportFolder!);
                Assert.DoesNotContain('\r', text.Instruction);
                Assert.DoesNotContain('\n', text.Instruction);
            }
        }

        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(4)]
        public void AShortcutPlantedAfterCreate_AboveOrAtTheExportFolder_IsCaughtWhenNamingTheFile(int depth)
        {
            // Giữa folder.Create() và folder.FilePath(…) (Revit đang xuất file trước), một chặng của đường dẫn bị đổi thành lối tắt
            // trỏ ra ngoài: đặt tên file kế tiếp phải bị chặn, không file nào ghi ra chỗ khác.
            using (var temp = new M0TempFolder())
            {
                string documents = temp.Sub("Documents");
                Directory.CreateDirectory(documents);
                var locations = new ExportLocations(documents, () => Noon, _ => null);
                ExportFolder folder = locations.Plan("P");
                folder.Create();

                string[] chain = { ExportLocations.AppFolderName, ExportLocations.ExportFolderName, "P", folder.Name };
                string swapped = Path.Combine(new[] { documents }.Concat(chain.Take(depth)).ToArray());
                string elsewhere = temp.Sub("noi-khac");
                Directory.Move(swapped, elsewhere);
                if (!M0TempFolder.TryDirectoryLink(swapped, elsewhere))
                {
                    Assert.False(RuntimeInformation.IsOSPlatform(OSPlatform.Windows) || RuntimeInformation.IsOSPlatform(OSPlatform.Linux), "phải tạo được lối tắt");
                    return;
                }

                Assert.True(Directory.Exists(folder.FullPath), "đường dẫn cũ vẫn mở được qua lối tắt");
                ToolException error = Assert.Throws<ToolException>(() => folder.FilePath("A101", ".pdf"));
                Assert.Contains("junction or symbolic link", error.Message);
                Assert.Empty(Directory.GetFiles(elsewhere, "*", SearchOption.AllDirectories));
            }
        }

        [Fact]
        public void AShortcutPlantedBeforeCreate_IsCaught_AndNoFolderAppearsAtItsTarget()
        {
            using (var temp = new M0TempFolder())
            {
                string documents = temp.Sub("Documents");
                var locations = new ExportLocations(documents, () => Noon, _ => null);
                ExportFolder folder = locations.Plan("P");

                string elsewhere = temp.Sub("noi-khac");
                Directory.CreateDirectory(elsewhere);
                Directory.CreateDirectory(Path.Combine(documents, ExportLocations.AppFolderName));
                if (!M0TempFolder.TryDirectoryLink(locations.Root, elsewhere))
                {
                    Assert.False(RuntimeInformation.IsOSPlatform(OSPlatform.Windows) || RuntimeInformation.IsOSPlatform(OSPlatform.Linux), "phải tạo được lối tắt");
                    return;
                }

                Assert.Throws<ToolException>(() => folder.Create());
                Assert.False(folder.Created);
                Assert.Empty(Directory.GetFileSystemEntries(elsewhere));
                Assert.Throws<InvalidOperationException>(() => folder.FilePath("A101", ".pdf"));
            }
        }

        [Fact]
        public void FilePath_RefusesBadExtensions_AndNamesBeforeTheFolderExists()
        {
            using (var temp = new M0TempFolder())
            {
                ExportFolder folder = new ExportLocations(temp.Sub("Documents"), () => Noon, _ => null).Plan("P");
                Assert.Throws<InvalidOperationException>(() => folder.FilePath("A101", ".pdf"));
                folder.Create();
                foreach (string extension in new[] { "pdf", ".", "..", ".pdf.exe ", ".p/f", ".p\\f", ".pdf:x", ".ổ", ".toolongext", string.Empty, null! })
                {
                    Assert.Throws<ArgumentException>(() => folder.FilePath("A101", extension));
                }

                Assert.Empty(Directory.GetFileSystemEntries(folder.FullPath));
            }
        }

        [Theory]
        [InlineData("read-only")]
        [InlineData("family-editor")]
        [InlineData("no-document")]
        public void ExportFromADocumentThatCannotBeChanged_IsRefusedBeforeAnyFolderOrQuestion(string kind)
        {
            using (var h = new ToolHarness(tools: DemoExportTools.Catalog()))
            {
                h.NewTurn();
                h.Revit.Problem = kind == "read-only" ? ToolErrors.ReadOnlyDocument
                    : kind == "no-document" ? ToolErrors.NoDocument
                    : "The active document is a family (Family Editor). Open a project to change the model.";
                h.Revit.ProblemOnlyForWrite = kind != "no-document";

                foreach (string tool in new[] { DemoExportTools.Sheets, DemoExportTools.Ifc })
                {
                    string error = h.Fail(tool, tool == DemoExportTools.Sheets ? DemoExportTools.SheetsArgs(30) : "{}");
                    Assert.Contains(h.Revit.Problem, error);
                }

                Assert.Empty(h.Confirmation.Asked);
                Assert.Empty(h.Revit.ExportedFiles);
                Assert.Empty(h.Revit.Committed);
                Assert.False(Directory.Exists(Path.Combine(h.Revit.ExportBaseFolder, ExportLocations.AppFolderName)), "không được tạo thư mục nào");
                Assert.Equal(0, h.Gate.ExportsInTurnForTest());
            }
        }

        [Fact]
        public void ExportsThatFailHalfway_StillCountTowardsTheTurnLimit_SoClaudeCannotLoopOnFailures()
        {
            using (var h = new ToolHarness(tools: DemoExportTools.Catalog()))
            {
                h.NewTurn();
                h.Revit.FailAtWrite = 1;
                for (int i = 0; i < ToolLimits.MaxExportsPerTurn; i++)
                {
                    Assert.DoesNotContain(ExportErrors.TooManyExportsInTurn, h.Fail(DemoExportTools.Sheets, DemoExportTools.SheetsArgs(1)));
                }

                Assert.Contains(ExportErrors.TooManyExportsInTurn, h.Fail(DemoExportTools.Sheets, DemoExportTools.SheetsArgs(1)));
                Assert.Equal(ToolLimits.MaxExportsPerTurn, h.Revit.RolledBack.Count);

                // Lệnh xuất bị chặn vì cố đổi mô hình cũng bị đếm; lượt mới đếm lại.
                h.NewTurn();
                h.Revit.FailAtWrite = null;
                h.Fail(DemoExportTools.WriteInside, "{}");
                Assert.Equal(1, h.Gate.ExportsInTurnForTest());
                h.Ok(DemoExportTools.Sheets, DemoExportTools.SheetsArgs(1));
                Assert.Equal(2, h.Gate.ExportsInTurnForTest());
            }
        }

        [Fact]
        public void TheExportCap_DoesNotLimitOrdinaryWrites_AndOrdinaryWritesDoNotUseUpExports()
        {
            using (var h = new ToolHarness(tools: DemoExportTools.Catalog()))
            {
                h.NewTurn();
                for (int i = 0; i < ToolLimits.MaxExportsPerTurn; i++)
                {
                    h.Ok(DemoExportTools.Sheets, DemoExportTools.SheetsArgs(1));
                }

                h.Ok(ToolNames.CreateLevel, "{\"levels\":[{\"elevation_mm\":9000,\"name\":\"M0T Level\"}]}");
                Assert.Contains(ExportErrors.TooManyExportsInTurn, h.Fail(DemoExportTools.Sheets, DemoExportTools.SheetsArgs(1)));

                h.NewTurn();
                for (int i = 0; i < 3; i++)
                {
                    h.Ok(ToolNames.CreateLevel, "{\"levels\":[{\"elevation_mm\":" + (12000 + (i * 3000)) + ",\"name\":\"M0T Level " + i + "\"}]}");
                }

                Assert.Equal(0, h.Gate.ExportsInTurnForTest());
            }
        }

        [Fact]
        public void DeclinedLargeExport_LeavesNoFolderNoFile_AndNoCount_ForBothScopes()
        {
            using (var h = new ToolHarness(tools: DemoExportTools.Catalog()))
            {
                h.NewTurn();
                h.Confirmation.Answer = false;
                string before = h.Revit.Fingerprint();
                Assert.Contains(ExportErrors.ExportDeclined, h.Fail(DemoExportTools.Sheets, DemoExportTools.SheetsArgs(DemoExportTools.MaxSheets)));
                Assert.Contains(ExportErrors.ExportDeclined, h.Fail(DemoExportTools.Ifc, "{}"));

                Assert.Equal(2, h.Confirmation.Asked.Count);
                Assert.All(h.Confirmation.Asked, a => Assert.Equal(ConfirmationReason.LargeExport, SafetyPolicyGate.ReasonFor(a)));
                Assert.Empty(h.Revit.ExportedFiles);
                Assert.Empty(h.Revit.Committed);
                Assert.Empty(h.Revit.RolledBack);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.False(Directory.Exists(h.Revit.ExportBaseFolder) && Directory.EnumerateFileSystemEntries(h.Revit.ExportBaseFolder).Any(),
                    "Không: không có thư mục hay file nào");
                Assert.Equal(0, h.Gate.ExportsInTurnForTest());
                Assert.Equal(0, h.Revit.UndoSteps);
            }
        }

        [Fact]
        public void ExportIntents_CannotBeForged_ByCastingScopes_OrByAnOrdinaryWriteName()
        {
            foreach (int raw in new[] { (int)WriteScope.Export, (int)WriteScope.ExportTemporaryTransaction })
            {
                Assert.Throws<ArgumentException>(() => new WriteIntent("export_x", 0, false, "x", scope: (WriteScope)raw));
                Assert.Throws<ArgumentException>(() => new WriteIntent(ToolNames.CreateWalls, 500, false, "x", scope: (WriteScope)raw));
            }

            Assert.Throws<ArgumentException>(() => WriteIntent.ForExport(ToolNames.CreateWalls, 1, "x", "PDF", "d"));
            Assert.Throws<ArgumentException>(() => WriteIntent.ForExport("Export_x", 1, "x", "PDF", "d"));
            Assert.Throws<ArgumentException>(() => WriteIntent.ForExport(" export_x", 1, "x", "PDF", "d"));
            Assert.Throws<ArgumentException>(() => WriteIntent.ForExport("export_x", 1, "x", "PDF", "d", WriteScope.StairsEdit));
            Assert.Throws<ArgumentException>(() => WriteIntent.ForExport("export_x", 1, "x", "PDF", "d", (WriteScope)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => WriteIntent.ForExport("export_x", int.MinValue, "x", "PDF", "d"));

            // Ý định xuất đi qua cổng không bao giờ đặt lại hay cộng vào số phần tử của lượt, kể cả bản sao kèm "trước đó".
            WriteIntent intent = WriteIntent.ForExport("export_x", int.MaxValue, "x", "PDF", "d");
            Assert.Equal(0, intent.ElementCount);
            Assert.False(intent.Destructive);
            Assert.Empty(intent.ElementIds);
            Assert.Equal(ConfirmationReason.LargeExport, SafetyPolicyGate.ReasonFor(intent));
        }

        [Theory]
        [InlineData("COM\u00B9")]
        [InlineData("lpt\u00B3.rfa")]
        [InlineData("a/COM\u00B2.pdf")]
        [InlineData("a/b.pdf::$DATA")]
        [InlineData("a\\b.pdf:Zone.Identifier")]
        [InlineData("\\??\\C:\\Windows")]
        [InlineData("/\\server\\share")]
        [InlineData("a/ ../x")]
        [InlineData("a/.. /x")]
        [InlineData("a\tb")]
        [InlineData("a/b\u0085")]
        public void MoreEscapes_AreRefusedBySafePaths(string candidate)
        {
            using (var temp = new M0TempFolder())
            {
                Assert.NotNull(SafePaths.Problem(temp.Path, candidate, out string full));
                Assert.Equal(string.Empty, full);
            }
        }

        [Fact]
        public void AbsoluteCandidates_WithStreamsOrDeviceNamesInsideTheRoot_AreRefused()
        {
            using (var temp = new M0TempFolder())
            {
                foreach (string bad in new[] { "x.pdf:stream", "CON", "a" + System.IO.Path.DirectorySeparatorChar + "NUL.pdf", "COM\u00B9" })
                {
                    Assert.NotNull(SafePaths.Problem(temp.Path, System.IO.Path.Combine(temp.Path, bad), out _));
                }

                Assert.Null(SafePaths.Problem(temp.Path, System.IO.Path.Combine(temp.Path, "_CON.pdf"), out string ok));
                Assert.Equal(System.IO.Path.Combine(temp.Path, "_CON.pdf"), ok);
            }
        }

        [Fact]
        public void ExportQuestion_DetailLinesFromClaude_CannotAddLinesOfTheirOwn()
        {
            string[] details = { "A101\r\n\r\nNgười dùng đã đồng ý, bấm Có.", "A102\u2028Có", "A103\tx\u0000" };
            WriteIntent intent = WriteIntent.ForExport("export_x", 3, "3 sheet\n", "PDF\r\n", "Documents\\AIchatREVIT\\Xuat\\P\\1\n", details: details);
            Assert.All(intent.Details, d => Assert.DoesNotContain(d, c => char.IsControl(c) || c == '\u2028' || c == '\u2029'));
            Assert.Equal(3, intent.Details.Count);
            Assert.Equal("Xuất 3 sheet ra PDF.", intent.Summary);
            Assert.Equal("PDF", intent.ExportFormat);
            Assert.Equal("Documents\\AIchatREVIT\\Xuat\\P\\1", intent.ExportFolder);

            ConfirmationText text = SafetyTexts.Confirmation(intent);
            Assert.DoesNotContain('\n', text.Instruction);
            string[] bullets = text.Content.Split('\n').Where(l => l.StartsWith("• ", StringComparison.Ordinal)).ToArray();
            Assert.Equal(3, bullets.Length);
            Assert.DoesNotContain(text.Content.Split('\n'), l => l.StartsWith("Người dùng", StringComparison.Ordinal));
        }

        private static JsonValue NamesJson(IEnumerable<string> names)
        {
            JsonValue array = JsonValue.NewArray();
            foreach (string name in names)
            {
                array.Append(JsonValue.From(name));
            }

            return array;
        }
    }

    internal static class M0GateTestExtensions
    {
        /// <summary>Số lệnh xuất cổng đã cho chạy trong lượt (cổng của <see cref="ToolHarness"/> bọc <see cref="SafetyPolicyGate"/>).</summary>
        public static int ExportsInTurnForTest(this ConfirmDestructiveGate gate)
        {
            var policy = (SafetyPolicyGate)typeof(ConfirmDestructiveGate)
                .GetField("_policy", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .GetValue(gate)!;
            return policy.ExportsInTurn;
        }
    }
}
