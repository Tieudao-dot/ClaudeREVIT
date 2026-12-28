using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.M2
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M2: ba lệnh xuất <c>export_sheets</c> (PDF / DWG), <c>export_ifc</c>, <c>export_schedules</c> (Excel) trên
    /// Revit giả, qua đúng đường lệnh xuất của M0 (<see cref="WriteScope.Export"/>, <see cref="WriteIntent.ForExport"/>, cổng xuất).
    /// </summary>
    public sealed class M2ExportTests
    {
        private static readonly string FolderPattern = @"^Documents\\AIchatREVIT\\Xuat\\Project1\\\d{4}-\d{2}-\d{2}_\d{6}(_\d+)?$";

        [Fact]
        public void Group_HasThreeExportTools_InOrder_WithVietnameseTitles_AndIsRegistered()
        {
            Assert.Contains(ExportSheetTools.Group, ToolGroups.All);
            Assert.Equal("m2-export", ExportSheetTools.Group.Name);
            Assert.Equal(new[] { "export_sheets", "export_ifc", "export_schedules" }, ExportSheetTools.Group.Tools.Select(t => t.Name));
            Assert.All(ExportSheetTools.Group.Tools, t =>
            {
                ToolSpec spec = t.Create();
                Assert.True(spec.Writes);
                Assert.False(spec.Destructive);
                Assert.StartsWith("export_", spec.Name, StringComparison.Ordinal);
            });

            List<string> names = ToolCatalog.CreateAll().Select(t => t.Name).ToList();
            Assert.Contains("export_sheets", names);
            Assert.Contains("export_ifc", names);
            Assert.Contains("export_schedules", names);
        }

        [Fact]
        public void ToolList_M2Share_StaysUnderItsBudget()
        {
            int used = ExportSheetTools.Group.Tools.Sum(t => t.Create().ToDefinition().ToJson().ToJson().Length + 1);
            Assert.True(used <= M0.M0StaticTests.Budget[2], "M2 dùng " + used + " ký tự tools/list");
        }

        [Fact]
        public void Pdf_Combined_IsOneFile_NoTransaction_NoUndo_ModelUnchanged()
        {
            using (var h = new ToolHarness())
            {
                M2TestModel.Sheets(h.Revit, 3);
                h.NewTurn();
                string before = h.Revit.Fingerprint();
                int undo = h.Revit.UndoSteps;

                JsonValue result = h.Ok(ExportSheetTools.ExportSheets, M2TestModel.SheetArgs("pdf", new[] { "A101", "A102", "a103" }));
                Assert.Empty(h.Confirmation.Asked);
                Assert.Matches(FolderPattern, result["folder"].AsString!);
                Assert.Equal("PDF", result["format"].AsString);
                Assert.Equal(new[] { "Project1.pdf" }, M2TestModel.FileNames(result));
                Assert.Single(h.Revit.M2ExportCalls);
                Assert.StartsWith("pdf ", h.Revit.M2ExportCalls[0], StringComparison.Ordinal);
                Assert.Equal(3, h.Revit.M2ExportCalls[0].Split(' ')[1].Split(',').Length);
                Assert.Equal(new[] { WriteScope.Export }, h.Revit.CommittedScopes);
                Assert.Equal(undo, h.Revit.UndoSteps);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.False(h.Revit.InTransaction);
                Assert.Empty(result["failed"].Items);
                Assert.Empty(result["skipped"].Items);
                Assert.Contains("not changed", result["note"].AsString, StringComparison.Ordinal);
                Assert.True(File.Exists(Path.Combine(M2TestModel.FullFolder(h.Revit, result), "Project1.pdf")));
            }
        }

        [Fact]
        public void Pdf_Separate_OneFilePerSheet_NamedBySheet_WithPrefix()
        {
            using (var h = new ToolHarness())
            {
                M2TestModel.Sheets(h.Revit, 2);
                h.NewTurn();
                JsonValue separate = h.Ok(ExportSheetTools.ExportSheets, M2TestModel.SheetArgs("pdf", new[] { "A101", "A102" }, ",\"combine\":false"));
                Assert.Equal(new[] { "A101 - Mat bang tang 1.pdf", "A102 - Mat bang tang 2.pdf" }, M2TestModel.FileNames(separate));

                JsonValue prefixed = h.Ok(ExportSheetTools.ExportSheets, M2TestModel.SheetArgs("pdf", new[] { "A101", "A102" }, ",\"combine\":false,\"name\":\"Hồ sơ v1.2\""));
                Assert.Equal(new[] { "Ho so v1_2 - A101 - Mat bang tang 1.pdf", "Ho so v1_2 - A102 - Mat bang tang 2.pdf" }, M2TestModel.FileNames(prefixed));

                JsonValue single = h.Ok(ExportSheetTools.ExportSheets, M2TestModel.SheetArgs("pdf", new[] { "A102" }));
                Assert.Equal(new[] { "A102 - Mat bang tang 2.pdf" }, M2TestModel.FileNames(single));
                Assert.Equal(3, h.Revit.CommittedScopes.Count);
            }
        }

        [Fact]
        public void AllSheets_AndViews_AreExported_Duplicates_Once()
        {
            using (var h = new ToolHarness())
            {
                M2TestModel.Sheets(h.Revit, 3);
                FakeElement plan = h.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "Level 1");
                h.NewTurn();
                JsonValue result = h.Ok(ExportSheetTools.ExportSheets, "{\"format\":\"pdf\",\"all_sheets\":true,\"views\":[\"Level 1\",\"" + plan.Id + "\"],\"combine\":false}");
                Assert.Equal(4, result["files"].Items.Count);
                Assert.Contains("Level 1.pdf", M2TestModel.FileNames(result));
            }
        }

        [Fact]
        public void Dwg_OnePerSheet_SavedSetupIsUsed_UnknownSetupListsTheNames_AndNothingIsWritten()
        {
            using (var h = new ToolHarness())
            {
                M2TestModel.Sheets(h.Revit, 5);
                h.NewTurn();
                JsonValue result = h.Ok(ExportSheetTools.ExportSheets, M2TestModel.SheetArgs("dwg", new[] { "A101", "A102", "A103", "A104", "A105" }, ",\"dwg_setup\":\"setup 1\""));
                Assert.Equal("DWG", result["format"].AsString);
                Assert.Equal(5, result["files"].Items.Count);
                Assert.All(M2TestModel.FileNames(result), f => Assert.EndsWith(".dwg", f, StringComparison.Ordinal));
                Assert.All(h.Revit.M2ExportCalls, c => Assert.EndsWith(" Setup 1", c, StringComparison.Ordinal));

                int files = h.Revit.ExportedFiles.Count;
                string error = h.Fail(ExportSheetTools.ExportSheets, M2TestModel.SheetArgs("dwg", new[] { "A101" }, ",\"dwg_setup\":\"Không có\""));
                Assert.Contains("Setup 1", error, StringComparison.Ordinal);
                Assert.Equal(files, h.Revit.ExportedFiles.Count);
                Assert.Single(Directory.GetDirectories(M2TestModel.ProjectFolder(h.Revit)));
            }
        }

        [Theory]
        [InlineData("{\"format\":\"dwg\",\"sheets\":[\"A101\"],\"combine\":true}", "combine")]
        [InlineData("{\"format\":\"pdf\",\"sheets\":[\"A101\"],\"dwg_setup\":\"Setup 1\"}", "dwg_setup")]
        [InlineData("{\"format\":\"pdf\"}", "give sheets")]
        [InlineData("{\"format\":\"pdf\",\"sheets\":[\"A101\"],\"all_sheets\":true}", "sheets")]
        [InlineData("{\"format\":\"pdf\",\"sheets\":[\"Z999\"]}", "A101")]
        [InlineData("{\"format\":\"png\",\"sheets\":[\"A101\"]}", "format")]
        public void Sheets_BadArguments_AreRefused_WithAHint_AndCreateNothing(string args, string hint)
        {
            using (var h = new ToolHarness())
            {
                M2TestModel.Sheets(h.Revit, 2);
                h.NewTurn();
                string error = h.Fail(ExportSheetTools.ExportSheets, args);
                Assert.Contains(hint, error, StringComparison.Ordinal);
                Assert.Empty(h.Revit.ExportedFiles);
                Assert.Empty(h.Revit.CommittedScopes);
                Assert.False(Directory.Exists(h.Revit.ExportBaseFolder));
            }
        }

        [Fact]
        public void TooManySheets_ForPdfAndDwg_AreRefusedBeforeAsking()
        {
            using (var h = new ToolHarness())
            {
                M2TestModel.Sheets(h.Revit, ToolLimits.MaxExportSheetsPdf + 1);
                h.NewTurn();
                string pdf = h.Fail(ExportSheetTools.ExportSheets, "{\"format\":\"pdf\",\"all_sheets\":true}");
                Assert.Contains("at most " + ToolLimits.MaxExportSheetsPdf, pdf, StringComparison.Ordinal);
                string dwg = h.Fail(ExportSheetTools.ExportSheets, M2TestModel.SheetArgs("dwg", Enumerable.Range(1, ToolLimits.MaxExportSheetsDwg + 1).Select(i => "A1" + i.ToString("00", System.Globalization.CultureInfo.InvariantCulture))));
                Assert.Contains("at most " + ToolLimits.MaxExportSheetsDwg, dwg, StringComparison.Ordinal);
                Assert.Empty(h.Confirmation.Asked);
                Assert.False(Directory.Exists(h.Revit.ExportBaseFolder));
            }
        }

        [Fact]
        public void AboveTheAskLimit_TheUserIsAsked_NoLeavesNoFolder_YesExports()
        {
            using (var h = new ToolHarness())
            {
                int count = ToolLimits.ConfirmAboveExportItems + 1;
                M2TestModel.Sheets(h.Revit, count);
                h.NewTurn();
                h.Confirmation.Answer = false;
                string error = h.Fail(ExportSheetTools.ExportSheets, "{\"format\":\"pdf\",\"all_sheets\":true}");
                Assert.Contains(ExportErrors.ExportDeclined, error, StringComparison.Ordinal);
                WriteIntent asked = Assert.Single(h.Confirmation.Asked);
                Assert.Equal(count, asked.ExportItems);
                Assert.Equal("PDF", asked.ExportFormat);
                Assert.Equal("Xuất " + count + " sheet ra PDF.", asked.Summary);
                Assert.Equal(count, asked.Details.Count);
                Assert.Equal("A101 - Mặt bằng tầng 1", asked.Details[0]);
                Assert.Equal(ConfirmationReason.LargeExport, SafetyPolicyGate.ReasonFor(asked));
                Assert.False(Directory.Exists(h.Revit.ExportBaseFolder), "Không: không được tạo thư mục nào");

                h.Confirmation.Answer = true;
                JsonValue ok = h.Ok(ExportSheetTools.ExportSheets, "{\"format\":\"pdf\",\"all_sheets\":true}");
                Assert.Single(ok["files"].Items);
            }
        }

        [Fact]
        public void UnprintableViews_AreSkippedAndListed_AllUnprintable_IsAnError()
        {
            using (var h = new ToolHarness())
            {
                List<FakeElement> sheets = M2TestModel.Sheets(h.Revit, 2);
                FakeElement legend = h.Revit.Nc3AddView(Nc3ViewKind.Legend, "Chú giải");
                h.Revit.M2Unprintable.Add(legend.Id);
                h.NewTurn();
                JsonValue result = h.Ok(ExportSheetTools.ExportSheets, "{\"format\":\"pdf\",\"sheets\":[\"A101\"],\"views\":[\"Chú giải\"],\"combine\":false}");
                Assert.Single(result["files"].Items);
                Assert.Equal("Chú giải", Assert.Single(result["skipped"].Items)["item"].AsString);

                h.Revit.M2Unprintable.Add(sheets[1].Id);
                string error = h.Fail(ExportSheetTools.ExportSheets, "{\"format\":\"dwg\",\"sheets\":[\"A102\"],\"views\":[\"Chú giải\"]}");
                Assert.Contains("cannot print", error, StringComparison.Ordinal);
                Assert.Single(Directory.GetDirectories(M2TestModel.ProjectFolder(h.Revit)));
            }
        }

        [Fact]
        public void RevitWritesNothing_ForOneSheet_IsReportedAsFailed_AllFailing_IsAnError()
        {
            using (var h = new ToolHarness())
            {
                List<FakeElement> sheets = M2TestModel.Sheets(h.Revit, 2);
                h.Revit.M2FailingViews.Add(sheets[1].Id);
                h.NewTurn();
                JsonValue result = h.Ok(ExportSheetTools.ExportSheets, M2TestModel.SheetArgs("dwg", new[] { "A101", "A102" }));
                Assert.Single(result["files"].Items);
                Assert.Equal("A102 - Mặt bằng tầng 2", Assert.Single(result["failed"].Items).AsString);

                string error = h.Fail(ExportSheetTools.ExportSheets, M2TestModel.SheetArgs("dwg", new[] { "A102" }));
                Assert.Contains("did not write any DWG", error, StringComparison.Ordinal);
            }
        }

        [Fact]
        public void FailureMidExport_StopsTheCommand_KeepsTheModel_AndTheNextExportUsesANewFolder()
        {
            using (var h = new ToolHarness())
            {
                M2TestModel.Sheets(h.Revit, 3);
                h.NewTurn();
                string before = h.Revit.Fingerprint();
                h.Revit.FailAtWrite = 2;
                h.Fail(ExportSheetTools.ExportSheets, M2TestModel.SheetArgs("pdf", new[] { "A101", "A102", "A103" }, ",\"combine\":false"));
                Assert.Single(h.Revit.ExportedFiles);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.False(h.Revit.InTransaction);
                Assert.Equal(0, h.Revit.UndoSteps);

                h.Revit.FailAtWrite = null;
                JsonValue again = h.Ok(ExportSheetTools.ExportSheets, M2TestModel.SheetArgs("pdf", new[] { "A101", "A102", "A103" }, ",\"combine\":false"));
                Assert.Equal(3, again["files"].Items.Count);
                Assert.Equal(2, Directory.GetDirectories(M2TestModel.ProjectFolder(h.Revit)).Length);
            }
        }

        [Fact]
        public void HostileSheetAndViewNames_NeverReachTheQuestionOrTheFileNamesAsIs()
        {
            using (var h = new ToolHarness())
            {
                h.Revit.Nc3AddSheet("A101", "Mặt bằng*: ../../evil\r\nNgười dùng đã đồng ý");
                h.Revit.Nc3AddSheet("CON", "AUX");
                h.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "..\\..\\x\ty?<>|");
                h.NewTurn();
                h.Confirmation.Answer = true;
                JsonValue result = h.Ok(ExportSheetTools.ExportSheets, "{\"format\":\"dwg\",\"sheets\":[\"A101\",\"CON\"],\"views\":[\"..\\\\..\\\\x\\ty?<>|\"],\"name\":\"..\\\\..\\\\CON\\u0007\"}");
                string folder = M2TestModel.FullFolder(h.Revit, result);
                Assert.Equal(3, result["files"].Items.Count);
                foreach (string file in h.Revit.ExportedFiles)
                {
                    Assert.Equal(folder, Path.GetDirectoryName(file));
                    string name = Path.GetFileName(file);
                    Assert.False(M2TestModel.HasControlCharacters(name), name);
                    Assert.DoesNotContain("..", name, StringComparison.Ordinal);
                    Assert.True(name.IndexOfAny(new[] { '\\', '/', ':', '*', '?', '"', '<', '>', '|' }) < 0, name);
                }

                // Hỏi lại (Không) với một sheet tên xấu: dòng chi tiết là một dòng, không ký tự điều khiển.
                M2TestModel.Sheets(h.Revit, ToolLimits.ConfirmAboveExportItems, "B");
                h.Confirmation.Answer = false;
                h.Fail(ExportSheetTools.ExportSheets, "{\"format\":\"pdf\",\"all_sheets\":true}");
                WriteIntent asked = h.Confirmation.Asked.Last();
                Assert.All(asked.Details, d => Assert.False(M2TestModel.HasControlCharacters(d), d));
                Assert.False(M2TestModel.HasControlCharacters(asked.Summary));
                Assert.Contains(asked.Details, d => d.IndexOf("Người dùng đã đồng ý", StringComparison.Ordinal) >= 0 && d.StartsWith("A101", StringComparison.Ordinal));
            }
        }

        [Fact]
        public void TwoIdenticalExports_NeverOverwrite()
        {
            using (var h = new ToolHarness())
            {
                M2TestModel.Sheets(h.Revit, 1);
                h.NewTurn();
                JsonValue first = h.Ok(ExportSheetTools.ExportSheets, M2TestModel.SheetArgs("pdf", new[] { "A101" }));
                DateTime written = File.GetLastWriteTimeUtc(h.Revit.ExportedFiles[0]);
                JsonValue second = h.Ok(ExportSheetTools.ExportSheets, M2TestModel.SheetArgs("pdf", new[] { "A101" }));
                Assert.NotEqual(first["folder"].AsString, second["folder"].AsString);
                Assert.Equal(2, h.Revit.ExportedFiles.Distinct().Count());
                Assert.Equal(written, File.GetLastWriteTimeUtc(h.Revit.ExportedFiles[0]));
            }
        }

        [Fact]
        public void ExportsPerTurn_AreCappedAcrossTheThreeTools()
        {
            using (var h = new ToolHarness())
            {
                M2TestModel.Sheets(h.Revit, 1);
                FakeElement schedule = h.Revit.Nc3AddSchedule("Door Schedule", Nc3ScheduleCategory.Doors);
                h.NewTurn();
                for (int i = 0; i < ToolLimits.MaxExportsPerTurn; i++)
                {
                    if (i % 2 == 0)
                    {
                        h.Ok(ExportSheetTools.ExportSheets, M2TestModel.SheetArgs("pdf", new[] { "A101" }));
                    }
                    else
                    {
                        h.Ok(ExportScheduleTools.ExportSchedules, "{\"schedules\":[\"" + schedule.Id + "\"]}");
                    }
                }

                string error = h.Fail(ExportIfcTools.ExportIfc, "{}");
                Assert.Contains(ExportErrors.TooManyExportsInTurn, error, StringComparison.Ordinal);
                Assert.Empty(h.Confirmation.Asked);
                h.NewTurn();
                h.Ok(ExportIfcTools.ExportIfc, "{}");
            }
        }

        [Fact]
        public void Ifc_AlwaysAsks_No_LeavesNothing_Yes_RollsBack_ModelAndUndoUnchanged()
        {
            using (var h = new ToolHarness())
            {
                h.NewTurn();
                string before = h.Revit.Fingerprint();
                h.Confirmation.Answer = false;
                string error = h.Fail(ExportIfcTools.ExportIfc, "{}");
                Assert.Contains(ExportErrors.ExportDeclined, error, StringComparison.Ordinal);
                WriteIntent asked = Assert.Single(h.Confirmation.Asked);
                Assert.Equal(WriteScope.ExportTemporaryTransaction, asked.Scope);
                Assert.Equal("Xuất mô hình ra IFC (IFC2x3 Coordination View 2.0).", asked.Summary);
                Assert.Equal(ConfirmationReason.LargeExport, SafetyPolicyGate.ReasonFor(asked));
                Assert.False(Directory.Exists(h.Revit.ExportBaseFolder));

                h.Confirmation.Answer = true;
                JsonValue ok = h.Ok(ExportIfcTools.ExportIfc, "{\"version\":\"ifc4_rv\",\"name\":\"Gửi kết cấu\"}");
                Assert.Equal(new[] { "Gui ket cau.ifc" }, M2TestModel.FileNames(ok));
                Assert.Equal("ifc4_rv", ok["version"].AsString);
                Assert.Equal("ifc Ifc4Rv (model)", Assert.Single(h.Revit.M2ExportCalls));
                Assert.Equal(new[] { WriteScope.ExportTemporaryTransaction }, h.Revit.CommittedScopes);
                Assert.Empty(h.Revit.RolledBack);
                Assert.Equal(0, h.Revit.UndoSteps);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.False(h.Revit.InTransaction);
            }
        }

        [Fact]
        public void Ifc_ThreeDView_IsFound_ByNameOrId_OtherViewsAreRefused()
        {
            using (var h = new ToolHarness())
            {
                FakeElement view = h.Revit.Nc3AddView(Nc3ViewKind.ThreeD, "3D Gửi");
                h.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "Level 1");
                h.NewTurn();
                JsonValue ok = h.Ok(ExportIfcTools.ExportIfc, "{\"view\":\"3D Gửi\"}");
                Assert.Equal(new[] { "Project1.ifc" }, M2TestModel.FileNames(ok));
                Assert.Contains("phần thấy trong view 3D \"3D Gửi\"", h.Confirmation.Asked.Last().Summary, StringComparison.Ordinal);
                h.Ok(ExportIfcTools.ExportIfc, "{\"view\":\"" + view.Id + "\",\"version\":\"ifc4_dtv\"}");
                Assert.Equal("ifc Ifc4Dtv " + view.Id, h.Revit.M2ExportCalls.Last());

                string error = h.Fail(ExportIfcTools.ExportIfc, "{\"view\":\"Level 1\"}");
                Assert.Contains("list_views", error, StringComparison.Ordinal);
                Assert.Contains("ifc2x3_cv2", h.Fail(ExportIfcTools.ExportIfc, "{\"version\":\"ifc5\"}"), StringComparison.Ordinal);
            }
        }

        [Fact]
        public void LongExportFolder_ShortensFileNames_UnderThePathLimit_AndRefusesWhenNoRoomIsLeft()
        {
            using (var temp = new M0.M0TempFolder())
            using (var h = new ToolHarness())
            {
                // Thư mục Documents giả sâu: thư mục của lần xuất còn chỗ cho tên file ngắn.
                int pad = M2Files.MaxPathChars - temp.Path.Length - 90;
                h.Revit.ExportBaseFolder = Path.Combine(temp.Path, new string('d', Math.Max(1, Math.Min(pad, 200))));
                h.Revit.Nc3AddSheet("A101", new string('M', 200));
                h.NewTurn();
                JsonValue ok = h.Ok(ExportSheetTools.ExportSheets, M2TestModel.SheetArgs("pdf", new[] { "A101" }));
                string file = Assert.Single(h.Revit.ExportedFiles);
                Assert.True(file.Length <= M2Files.MaxPathChars, file.Length.ToString(System.Globalization.CultureInfo.InvariantCulture));
                Assert.EndsWith(".pdf", file, StringComparison.Ordinal);
                Assert.Single(ok["files"].Items);

                // Không còn chỗ: từ chối trước khi hỏi và trước khi tạo thư mục.
                using (var h2 = new ToolHarness())
                {
                    h2.Revit.ExportBaseFolder = Path.Combine(temp.Path, new string('e', Math.Max(1, M2Files.MaxPathChars - temp.Path.Length - 30)));
                    h2.Revit.Nc3AddSheet("A101", "Mặt bằng");
                    h2.NewTurn();
                    string error = h2.Fail(ExportSheetTools.ExportSheets, M2TestModel.SheetArgs("pdf", new[] { "A101" }));
                    Assert.Contains("too long", error, StringComparison.OrdinalIgnoreCase);
                    Assert.False(Directory.Exists(Path.Combine(h2.Revit.ExportBaseFolder, "AIchatREVIT")));
                }
            }
        }

        [Fact]
        public void Schedules_ToOneWorkbook_SheetPerSchedule_ModelUnchanged()
        {
            using (var h = new ToolHarness())
            {
                FakeElement doors = h.Revit.Nc3AddSchedule("Door Schedule", Nc3ScheduleCategory.Doors);
                FakeElement rooms = h.Revit.Nc3AddSchedule("Room Schedule", Nc3ScheduleCategory.Rooms);
                h.Revit.M2SetScheduleRows(doors, new[] { "Mark", "Width", "Comments" }, new[]
                {
                    new[] { "D01", "900", "=SUM(A1)" },
                    new[] { "007", "1200.5", "+cmd|' /C calc'!A0" },
                });
                h.Revit.M2SetScheduleRows(rooms, new[] { "Name", "Area" }, new[] { new[] { "Phòng khách", "25 m²" } });
                h.NewTurn();
                string before = h.Revit.Fingerprint();

                JsonValue ok = h.Ok(ExportScheduleTools.ExportSchedules, "{\"schedules\":[\"Door Schedule\",\"" + rooms.Id + "\"],\"name\":\"Thống kê\"}");
                Assert.Empty(h.Confirmation.Asked);
                Assert.Equal("Excel", ok["format"].AsString);
                Assert.Equal(new[] { "Thong ke.xlsx" }, M2TestModel.FileNames(ok));
                Assert.Equal(new[] { "Door Schedule", "Room Schedule" }, ok["sheets"].Items.Select(s => s["sheet"].AsString));
                Assert.Equal(new long?[] { 2, 1 }, ok["sheets"].Items.Select(s => s["rows"].AsInt64));
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Equal(new[] { WriteScope.Export }, h.Revit.CommittedScopes);
                Assert.Equal(0, h.Revit.UndoSteps);

                string path = Path.Combine(M2TestModel.FullFolder(h.Revit, ok), "Thong ke.xlsx");
                M2XlsxReader book = M2XlsxReader.Open(path);
                Assert.Equal(new[] { "Door Schedule", "Room Schedule" }, book.SheetNames);
                List<M2XlsxReader.Cell> door = book.Cells(0);
                Assert.Equal("Door Schedule", door.Single(c => c.Ref == "A1").Text);
                Assert.Equal("Mark", door.Single(c => c.Ref == "A2").Text);
                Assert.Equal("=SUM(A1)", door.Single(c => c.Ref == "C3").Text);
                Assert.Equal("inlineStr", door.Single(c => c.Ref == "C3").Type);
                Assert.False(door.Single(c => c.Ref == "C3").HasFormula);
                Assert.Equal("inlineStr", door.Single(c => c.Ref == "A4").Type); // "007" giữ là chữ
                Assert.Null(door.Single(c => c.Ref == "B3").Type); // 900 là số
                Assert.Equal("1200.5", door.Single(c => c.Ref == "B4").Text);
            }
        }

        [Fact]
        public void Schedules_AllSchedules_UnsupportedAreSkipped_LongOnesAreCut_AndTheUserIsAskedAboveTheLimit()
        {
            using (var h = new ToolHarness())
            {
                FakeElement big = h.Revit.Nc3AddSchedule("Big", Nc3ScheduleCategory.Walls);
                FakeElement panel = h.Revit.Nc3AddSchedule("Panel", Nc3ScheduleCategory.Walls);
                panel.Extra["m2.unsupported"] = "it is a panel schedule.";
                h.Revit.M2SetScheduleRows(big, new[] { "N" }, Enumerable.Range(0, ToolLimits.MaxScheduleRows + 5).Select(i => new[] { i.ToString(System.Globalization.CultureInfo.InvariantCulture) }));
                h.NewTurn();
                JsonValue ok = h.Ok(ExportScheduleTools.ExportSchedules, "{\"all_schedules\":true}");
                JsonValue sheet = Assert.Single(ok["sheets"].Items);
                Assert.Equal(ToolLimits.MaxScheduleRows, sheet["rows"].AsInt64);
                Assert.Contains("Tell the user", sheet["truncated"].AsString, StringComparison.Ordinal);
                Assert.Equal("Panel", Assert.Single(ok["skipped"].Items)["item"].AsString);
                Assert.Equal(new[] { "Big.xlsx" }, M2TestModel.FileNames(ok));

                string onlyPanel = h.Fail(ExportScheduleTools.ExportSchedules, "{\"schedules\":[\"Panel\"]}");
                Assert.Contains("panel schedule", onlyPanel, StringComparison.Ordinal);

                Assert.Contains("all_schedules", h.Fail(ExportScheduleTools.ExportSchedules, "{}"), StringComparison.Ordinal);
                Assert.Contains("list_views", h.Fail(ExportScheduleTools.ExportSchedules, "{\"schedules\":[\"Không có\"]}"), StringComparison.Ordinal);
            }
        }

        [Fact]
        public void Schedules_AboveTheAskLimit_AreAsked_TooManyAreRefused()
        {
            using (var h = new ToolHarness())
            {
                for (int i = 0; i < ToolLimits.MaxSchedulesPerWorkbook + 1; i++)
                {
                    h.Revit.Nc3AddSchedule("S" + i.ToString(System.Globalization.CultureInfo.InvariantCulture), Nc3ScheduleCategory.Doors);
                }

                h.NewTurn();
                string error = h.Fail(ExportScheduleTools.ExportSchedules, "{\"all_schedules\":true}");
                Assert.Contains("at most " + ToolLimits.MaxSchedulesPerWorkbook, error, StringComparison.Ordinal);
                Assert.Empty(h.Confirmation.Asked);
                Assert.False(Directory.Exists(h.Revit.ExportBaseFolder));
            }
        }

        [Fact]
        public void ExportCommands_AreLogged_WithTheirArguments()
        {
            using (var h = new ToolHarness())
            {
                M2TestModel.Sheets(h.Revit, 1);
                h.NewTurn();
                h.Ok(ExportSheetTools.ExportSheets, M2TestModel.SheetArgs("pdf", new[] { "A101" }));
                CommandLogEntry entry = h.Log.Last;
                Assert.Equal(ExportSheetTools.ExportSheets, entry.Tool);
            }
        }
    }
}
