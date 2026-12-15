using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.M0
{
    /// <summary>
    /// Đợt nâng cấp 2 (M0): đường lệnh xuất (<see cref="WriteScope.Export"/>, <see cref="WriteScope.ExportTemporaryTransaction"/>,
    /// <see cref="WriteIntent.ForExport"/>, cổng <see cref="ConfirmationReason.LargeExport"/>, <see cref="ToolLimits.MaxExportsPerTurn"/>)
    /// chạy qua nhóm xuất thử <see cref="DemoExportTools"/> trên Revit giả, đúng đường lệnh xuất thật của M2 sẽ đi.
    /// </summary>
    public sealed class M0ExportTests
    {
        private static readonly string Pattern = @"^Documents\\AIchatREVIT\\Xuat\\Project1\\\d{4}-\d{2}-\d{2}_\d{6}(_\d+)?$";

        [Fact]
        public void SmallExport_HasNoTransactionAndNoUndoStep_WritesIntoANewFolder_AndDoesNotAsk()
        {
            using (var h = new ToolHarness(tools: DemoExportTools.Catalog()))
            {
                h.NewTurn();
                string before = h.Revit.Fingerprint();
                int undo = h.Revit.UndoSteps;

                JsonValue first = h.Ok(DemoExportTools.Sheets, DemoExportTools.SheetsArgs(3));
                Assert.Empty(h.Confirmation.Asked);
                Assert.Equal(new[] { ToolNames.TransactionName(DemoExportTools.Sheets) }, h.Revit.Committed);
                Assert.Equal(new[] { WriteScope.Export }, h.Revit.CommittedScopes);
                Assert.Equal(undo, h.Revit.UndoSteps);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.False(h.Revit.InTransaction);
                string folder = first["folder"].AsString!;
                Assert.Matches(Pattern, folder);
                Assert.Equal(new[] { "A1.pdf", "A2.pdf", "A3.pdf" }, first["files"].Items.Select(f => f.AsString));

                string projectFolder = Path.Combine(h.Revit.ExportBaseFolder, "AIchatREVIT", "Xuat", "Project1");
                Assert.Equal(3, h.Revit.ExportedFiles.Count);
                Assert.All(h.Revit.ExportedFiles, f => Assert.True(File.Exists(f), f));
                Assert.Single(h.Revit.ExportedFiles.Select(Path.GetDirectoryName).Distinct());
                Assert.Equal(projectFolder, Path.GetDirectoryName(Path.GetDirectoryName(h.Revit.ExportedFiles[0])));

                // Xuất lại y hệt: thư mục MỚI, không ghi đè file nào của lần trước.
                Dictionary<string, DateTime> written = h.Revit.ExportedFiles.ToDictionary(f => f, File.GetLastWriteTimeUtc);
                JsonValue second = h.Ok(DemoExportTools.Sheets, DemoExportTools.SheetsArgs(3));
                Assert.NotEqual(folder, second["folder"].AsString);
                Assert.Equal(2, Directory.GetDirectories(projectFolder).Length);
                Assert.Equal(6, h.Revit.ExportedFiles.Distinct().Count());
                Assert.All(written, pair => Assert.Equal(pair.Value, File.GetLastWriteTimeUtc(pair.Key)));
                Assert.Equal(undo, h.Revit.UndoSteps);
            }
        }

        [Fact]
        public void Ifc_AlwaysAsks_NoLeavesNoFolderAndNoFile_YesRollsTheTemporaryTransactionBack()
        {
            using (var h = new ToolHarness(tools: DemoExportTools.Catalog()))
            {
                h.NewTurn();
                string before = h.Revit.Fingerprint();
                h.Confirmation.Answer = false;
                string error = h.Fail(DemoExportTools.Ifc, "{}");
                Assert.Contains(ExportErrors.ExportDeclined, error);

                WriteIntent asked = Assert.Single(h.Confirmation.Asked);
                Assert.True(asked.IsExport);
                Assert.Equal(WriteScope.ExportTemporaryTransaction, asked.Scope);
                Assert.Equal("IFC", asked.ExportFormat);
                Assert.Equal(1, asked.ExportItems);
                Assert.Equal(0, asked.ElementCount);
                Assert.False(asked.Destructive);
                Assert.Matches(Pattern, asked.ExportFolder);
                Assert.Equal(ConfirmationReason.LargeExport, SafetyPolicyGate.ReasonFor(asked));

                Assert.False(Directory.Exists(Path.Combine(h.Revit.ExportBaseFolder, "AIchatREVIT")), "Không: không được tạo thư mục nào");
                Assert.Empty(h.Revit.ExportedFiles);
                Assert.Empty(h.Revit.Committed);
                Assert.Empty(h.Revit.RolledBack);

                h.Confirmation.Answer = true;
                JsonValue ok = h.Ok(DemoExportTools.Ifc, "{}");
                Assert.Equal(2, h.Confirmation.Asked.Count);
                Assert.Equal(new[] { "Project1.ifc" }, ok["files"].Items.Select(f => f.AsString));
                Assert.Equal(new[] { WriteScope.ExportTemporaryTransaction }, h.Revit.CommittedScopes);
                Assert.Equal(0, h.Revit.UndoSteps);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.False(h.Revit.InTransaction);
            }
        }

        [Fact]
        public void BigExport_AsksAboveTheItemLimit_AndNoWritesNothing()
        {
            using (var h = new ToolHarness(tools: DemoExportTools.Catalog()))
            {
                h.NewTurn();
                h.Ok(DemoExportTools.Sheets, DemoExportTools.SheetsArgs(ToolLimits.ConfirmAboveExportItems));
                Assert.Empty(h.Confirmation.Asked);

                h.Confirmation.Answer = false;
                h.Fail(DemoExportTools.Sheets, DemoExportTools.SheetsArgs(ToolLimits.ConfirmAboveExportItems + 1, "B"));
                WriteIntent asked = Assert.Single(h.Confirmation.Asked);
                Assert.Equal(ToolLimits.ConfirmAboveExportItems + 1, asked.ExportItems);
                Assert.Equal(WriteScope.Export, asked.Scope);
                Assert.Equal(ToolLimits.ConfirmAboveExportItems, h.Revit.ExportedFiles.Count);
                Assert.Single(Directory.GetDirectories(Path.Combine(h.Revit.ExportBaseFolder, "AIchatREVIT", "Xuat", "Project1")));

                h.Confirmation.Answer = true;
                h.Ok(DemoExportTools.Sheets, DemoExportTools.SheetsArgs(ToolLimits.ConfirmAboveExportItems + 1, "B"));
                Assert.Equal((2 * ToolLimits.ConfirmAboveExportItems) + 1, h.Revit.ExportedFiles.Count);
            }
        }

        [Fact]
        public void ExportsPerTurn_AreCapped_RefusedWithoutAsking_AndANewTurnStartsAgain()
        {
            using (var h = new ToolHarness(tools: DemoExportTools.Catalog()))
            {
                h.NewTurn();
                for (int i = 0; i < ToolLimits.MaxExportsPerTurn; i++)
                {
                    h.Ok(DemoExportTools.Sheets, DemoExportTools.SheetsArgs(1));
                }

                string error = h.Fail(DemoExportTools.Sheets, DemoExportTools.SheetsArgs(1));
                Assert.Contains(ExportErrors.TooManyExportsInTurn, error);
                h.Confirmation.Answer = true;
                Assert.Contains(ExportErrors.TooManyExportsInTurn, h.Fail(DemoExportTools.Ifc, "{}"));
                Assert.Empty(h.Confirmation.Asked);
                Assert.Equal(ToolLimits.MaxExportsPerTurn, h.Revit.ExportedFiles.Count);
                Assert.Equal(ToolLimits.MaxExportsPerTurn, Directory.GetDirectories(Path.Combine(h.Revit.ExportBaseFolder, "AIchatREVIT", "Xuat", "Project1")).Length);

                h.NewTurn();
                h.Ok(DemoExportTools.Sheets, DemoExportTools.SheetsArgs(1));

                // Lần xuất khách bấm Không không bị đếm.
                h.NewTurn();
                h.Confirmation.Answer = false;
                for (int i = 0; i < ToolLimits.MaxExportsPerTurn + 2; i++)
                {
                    h.Fail(DemoExportTools.Ifc, "{}");
                }

                Assert.Equal(ToolLimits.MaxExportsPerTurn + 2, h.Confirmation.Asked.Count);
                h.Ok(DemoExportTools.Sheets, DemoExportTools.SheetsArgs(1));
            }
        }

        [Fact]
        public void Exports_DoNotTouchTheTurnElementTotal_AndConfirmingOneDoesNotClearIt()
        {
            var confirmation = new FakeConfirmation();
            var gate = new SafetyPolicyGate(confirmation);
            gate.BeginTurn();
            Assert.True(gate.Review(new WriteIntent(ToolNames.CreateWalls, 30, false, "Vẽ 30 tường.")).Allowed);
            Assert.True(gate.Review(WriteIntent.ForExport("export_x", 20, "20 sheet", "PDF", "Documents\\AIchatREVIT\\Xuat\\P\\1")).Allowed);
            Assert.True(gate.Review(WriteIntent.ForExport("export_x", 1, "mô hình", "IFC", "Documents\\AIchatREVIT\\Xuat\\P\\2", WriteScope.ExportTemporaryTransaction)).Allowed);
            Assert.Single(confirmation.Asked);
            Assert.Equal(30, gate.UnconfirmedInTurn);
            Assert.Equal(2, gate.ExportsInTurn);

            // 30 + 30 vượt ngưỡng cả lượt: lời hỏi nêu đúng 30 phần tử trước đó (lệnh xuất không cộng vào).
            Assert.True(gate.Review(new WriteIntent(ToolNames.CreateWalls, 30, false, "Vẽ 30 tường.")).Allowed);
            Assert.Equal(30, confirmation.Asked.Last().EarlierInTurn);

            gate.BeginTurn();
            Assert.Equal(0, gate.ExportsInTurn);
            Assert.Equal(0, gate.UnconfirmedInTurn);
        }

        [Fact]
        public void ConfirmationThatThrows_CountsAsNo()
        {
            var gate = new SafetyPolicyGate(new ThrowingConfirmation());
            SafetyDecision decision = gate.Review(WriteIntent.ForExport("export_x", 1, "mô hình", "IFC", "Documents\\x", WriteScope.ExportTemporaryTransaction));
            Assert.False(decision.Allowed);
            Assert.True(decision.DeclinedByUser);
            Assert.Equal(ExportErrors.ExportDeclined, decision.Reason);
            Assert.Equal(0, gate.ExportsInTurn);
            Assert.Throws<ArgumentNullException>(() => gate.Review(null!));
        }

        [Fact]
        public void ExportThatTouchesTheModel_Fails_AndTheModelIsUnchanged()
        {
            using (var h = new ToolHarness(tools: DemoExportTools.Catalog()))
            {
                string before = h.Revit.Fingerprint();
                h.Fail(DemoExportTools.WriteInside, "{}");
                Assert.Equal(new[] { ToolNames.TransactionName(DemoExportTools.WriteInside) }, h.Revit.RolledBack);
                Assert.Empty(h.Revit.Committed);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.False(h.Revit.InTransaction);

                // Lệnh ghi thường vẫn chạy bình thường sau đó.
                h.Ok(ToolNames.CreateLevel, "{\"levels\":[{\"elevation_mm\":9000,\"name\":\"M0 Level\"}]}");
                Assert.Equal(1, h.Revit.UndoSteps);
            }
        }

        [Fact]
        public void ExportFailingHalfway_ReportsTheError_KeepsTheModel_AndOnlyItsOwnNewFolderHasFiles()
        {
            using (var h = new ToolHarness(tools: DemoExportTools.Catalog()))
            {
                string before = h.Revit.Fingerprint();
                h.Revit.FailAtWrite = 2;
                string error = h.Fail(DemoExportTools.Sheets, DemoExportTools.SheetsArgs(3));
                Assert.Contains("file thứ 2", error);
                Assert.Equal(new[] { ToolNames.TransactionName(DemoExportTools.Sheets) }, h.Revit.RolledBack);
                Assert.Equal(before, h.Revit.Fingerprint());
                string file = Assert.Single(h.Revit.ExportedFiles);
                Assert.StartsWith(Path.Combine(h.Revit.ExportBaseFolder, "AIchatREVIT", "Xuat", "Project1"), file);
            }
        }

        [Fact]
        public void ForExport_ChecksItsArguments_AndTheOrdinaryConstructorRefusesExportScopes()
        {
            const string Folder = "Documents\\AIchatREVIT\\Xuat\\P\\1";
            WriteIntent intent = WriteIntent.ForExport("export_x", 3, " 3 sheet ", " PDF ", Folder, details: new[] { "A1", "A2", "A3" });
            Assert.True(intent.IsExport);
            Assert.Equal("Xuất 3 sheet ra PDF.", intent.Summary);
            Assert.Equal(0, intent.ElementCount);
            Assert.False(intent.Destructive);
            Assert.Empty(intent.ElementIds);
            Assert.Equal(3, intent.ExportItems);
            Assert.Equal("PDF", intent.ExportFormat);
            Assert.Equal(Folder, intent.ExportFolder);
            Assert.Equal(WriteScope.Export, intent.Scope);
            Assert.Equal(new[] { "A1", "A2", "A3" }, intent.Details);

            // Bản sao gửi hộp hỏi giữ đủ phần xuất.
            WriteIntent copy = intent.WithEarlierInTurn(0);
            Assert.True(copy.IsExport);
            Assert.Equal(3, copy.ExportItems);
            Assert.Equal("PDF", copy.ExportFormat);
            Assert.Equal(Folder, copy.ExportFolder);

            Assert.False(new WriteIntent(ToolNames.CreateWalls, 1, false, "Vẽ 1 tường.").IsExport);
            Assert.Throws<ArgumentException>(() => WriteIntent.ForExport(ToolNames.CreateWalls, 1, "x", "PDF", Folder));
            Assert.Throws<ArgumentException>(() => WriteIntent.ForExport("export_x", 1, "x", "PDF", Folder, WriteScope.Normal));
            Assert.Throws<ArgumentException>(() => WriteIntent.ForExport("export_x", 1, "x", "PDF", Folder, WriteScope.StairsEdit));
            Assert.Throws<ArgumentOutOfRangeException>(() => WriteIntent.ForExport("export_x", 0, "x", "PDF", Folder));
            Assert.Throws<ArgumentException>(() => WriteIntent.ForExport("export_x", 1, " ", "PDF", Folder));
            Assert.Throws<ArgumentException>(() => WriteIntent.ForExport("export_x", 1, "x", "", Folder));
            Assert.Throws<ArgumentException>(() => WriteIntent.ForExport("export_x", 1, "x", "PDF", " "));
            Assert.Throws<ArgumentException>(() => new WriteIntent("export_x", 1, false, "x", scope: WriteScope.Export));
            Assert.Throws<ArgumentException>(() => new WriteIntent("export_x", 1, false, "x", scope: WriteScope.ExportTemporaryTransaction));
        }

        [Fact]
        public void ReasonFor_Export_IsLargeExportOnlyForIfcOrAboveTheItemLimit()
        {
            Assert.Equal(ConfirmationReason.None, SafetyPolicyGate.ReasonFor(WriteIntent.ForExport("export_x", 1, "x", "PDF", "d")));
            Assert.Equal(ConfirmationReason.None, SafetyPolicyGate.ReasonFor(WriteIntent.ForExport("export_x", ToolLimits.ConfirmAboveExportItems, "x", "DWG", "d")));
            Assert.Equal(ConfirmationReason.LargeExport, SafetyPolicyGate.ReasonFor(WriteIntent.ForExport("export_x", ToolLimits.ConfirmAboveExportItems + 1, "x", "PDF", "d")));
            Assert.Equal(ConfirmationReason.LargeExport, SafetyPolicyGate.ReasonFor(WriteIntent.ForExport("export_x", 1, "x", "IFC", "d", WriteScope.ExportTemporaryTransaction)));

            // Số phần tử cộng dồn của lượt không làm lệnh xuất phải hỏi.
            Assert.Equal(ConfirmationReason.None, SafetyPolicyGate.ReasonFor(WriteIntent.ForExport("export_x", 1, "x", "PDF", "d"), 10000));
        }

        [Fact]
        public void ExportQuestion_IsInVietnamese_SaysWhereTheFilesGo_AndThatTheModelIsNotChanged()
        {
            const string Folder = "Documents\\AIchatREVIT\\Xuat\\Nha pho\\2026-12-09_101010";
            ConfirmationText ifc = SafetyTexts.Confirmation(WriteIntent.ForExport("export_x", 1, "mô hình", "IFC", Folder, WriteScope.ExportTemporaryTransaction));
            Assert.Equal(SafetyTexts.Confirmation(new WriteIntent(ToolNames.DeleteElements, 1, true, "Xoá 1 phần tử.", elementIds: new long[] { 1 })).Title, ifc.Title);
            Assert.Equal("AIchatREVIT muốn xuất mô hình ra IFC vào thư mục " + Folder + ".", ifc.Instruction);
            Assert.Contains("luôn hỏi trước khi xuất IFC", ifc.Content);
            Assert.Contains("không thay đổi mô hình và không tạo bước hoàn tác", ifc.Content);
            Assert.Contains("không ghi đè file nào", ifc.Content);
            Assert.EndsWith("Xuất không?", ifc.Content);
            Assert.DoesNotContain("Ctrl+Z", ifc.Content);

            ConfirmationText big = SafetyTexts.Confirmation(WriteIntent.ForExport("export_x", 25, "25 sheet", "PDF", Folder, details: new[] { "A101 - Mặt bằng" }));
            Assert.Equal("AIchatREVIT muốn xuất 25 sheet ra PDF vào thư mục " + Folder + ".", big.Instruction);
            Assert.Contains("nhiều hơn " + ToolLimits.ConfirmAboveExportItems + " mục", big.Content);
            Assert.Contains("A101 - Mặt bằng", big.Content);
            Assert.DoesNotContain("IFC", big.Content);

            // Đợt LV1: thẻ hỏi trong khung chat (không còn TaskDialog): nút mặc định là Không, lời văn lấy từ SafetyTexts.
            string broker = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Tools.Core", "ApprovalBroker.cs"));
            Assert.Contains("declineIndex: 1", broker);
            Assert.Contains("SafetyTexts.Confirmation(", broker);
        }

        private sealed class ThrowingConfirmation : IUserConfirmation
        {
            public bool Confirm(WriteIntent intent) => throw new InvalidOperationException("hộp thoại hỏng");
        }
    }
}
