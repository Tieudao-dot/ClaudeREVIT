using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.M2
{
    /// <summary>
    /// Bước test M2 (agent test riêng, chưa viết M2): thử phá ba lệnh xuất và cổng đếm lệnh xuất. Mỗi test ghi lỗi nó tái hiện (nếu
    /// có) và chỗ đã sửa; xem <c>docs/ban-giao/m2-test.md</c>.
    /// </summary>
    public sealed class M2AttackTests
    {
        // ------------------------------------------------------------------------------------------------------------------
        // Cổng: đếm lệnh xuất mỗi lượt (lỗi GA nêu: xét và cộng ở hai lần khoá riêng)
        // ------------------------------------------------------------------------------------------------------------------

        private static WriteIntent SmallExport() =>
            WriteIntent.ForExport("export_sheets", 1, "1 sheet", "PDF", "Documents\\AIchatREVIT\\Xuat\\Thu\\2026-12-10_100000");

        private static WriteIntent LargeExport() =>
            WriteIntent.ForExport("export_sheets", ToolLimits.ConfirmAboveExportItems + 1, "21 sheet", "PDF", "Documents\\AIchatREVIT\\Xuat\\Thu\\2026-12-10_100000");

        private static WriteIntent IfcExport() =>
            WriteIntent.ForExport("export_ifc", 1, "mô hình", "IFC", "Documents\\AIchatREVIT\\Xuat\\Thu\\2026-12-10_100000", WriteScope.ExportTemporaryTransaction);

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task ExportLimit_ASecondExportWhileTheLastFreeOneIsAsking_CannotSlipThrough(bool large)
        {
            // Lỗi tái hiện (trước khi sửa SafetyPolicyGate.ReviewExport): 9 lệnh đã chạy; lệnh thứ 10 (xuất lớn / IFC) đang chờ hộp
            // hỏi thì một lệnh xuất nhỏ đến cùng lúc vẫn thấy 9 và chạy; khách bấm Có → 11 lệnh xuất trong một lượt.
            using (var confirmation = new BlockingConfirmation(answer: true))
            {
                var gate = new SafetyPolicyGate(confirmation);
                for (int i = 0; i < ToolLimits.MaxExportsPerTurn - 1; i++)
                {
                    Assert.True(gate.Review(SmallExport()).Allowed);
                }

                Task<SafetyDecision> asking = Task.Run(() => gate.Review(large ? LargeExport() : IfcExport()));
                Assert.True(confirmation.Entered.Wait(TimeSpan.FromSeconds(20)), "hộp hỏi không được mở");

                SafetyDecision meanwhile = gate.Review(SmallExport());
                confirmation.Release();
                SafetyDecision asked = await asking;

                Assert.True(asked.Allowed);
                Assert.False(meanwhile.Allowed);
                Assert.Contains("10 export commands", meanwhile.Reason, StringComparison.Ordinal);
                Assert.Equal(ToolLimits.MaxExportsPerTurn, gate.ExportsInTurn);
                Assert.False(gate.Review(SmallExport()).Allowed);
            }
        }

        [Fact]
        public async Task ExportLimit_ADeclinedExport_GivesItsPlaceBack()
        {
            using (var confirmation = new BlockingConfirmation(answer: false))
            {
                var gate = new SafetyPolicyGate(confirmation);
                for (int i = 0; i < ToolLimits.MaxExportsPerTurn - 1; i++)
                {
                    Assert.True(gate.Review(SmallExport()).Allowed);
                }

                Task<SafetyDecision> asking = Task.Run(() => gate.Review(IfcExport()));
                Assert.True(confirmation.Entered.Wait(TimeSpan.FromSeconds(20)));

                // Trong lúc hộp hỏi đang mở, chỗ cuối đang được giữ: lệnh khác bị từ chối (chặt hơn, không lỏng hơn).
                Assert.False(gate.Review(SmallExport()).Allowed);
                confirmation.Release();
                SafetyDecision asked = await asking;
                Assert.False(asked.Allowed);
                Assert.True(asked.DeclinedByUser);

                // Bấm Không: lần đó không bị đếm, còn đúng một chỗ.
                Assert.Equal(ToolLimits.MaxExportsPerTurn - 1, gate.ExportsInTurn);
                Assert.True(gate.Review(SmallExport()).Allowed);
                Assert.False(gate.Review(SmallExport()).Allowed);
                Assert.Equal(ToolLimits.MaxExportsPerTurn, gate.ExportsInTurn);
            }
        }

        [Fact]
        public void ExportLimit_ADialogThatThrows_IsANo_AndGivesItsPlaceBack()
        {
            var gate = new SafetyPolicyGate(new ThrowingConfirmation());
            SafetyDecision decision = gate.Review(IfcExport());
            Assert.False(decision.Allowed);
            Assert.Equal(0, gate.ExportsInTurn);
            Assert.True(gate.Review(SmallExport()).Allowed);
            Assert.Equal(1, gate.ExportsInTurn);
        }

        [Fact]
        public async Task ExportLimit_ManyExportsAtOnce_ExactlyTheLimitRuns()
        {
            var gate = new SafetyPolicyGate(new BlockingConfirmation(answer: true, block: false));
            const int Callers = 40;
            using (var start = new Barrier(Callers))
            {
                Task<bool>[] calls = Enumerable.Range(0, Callers).Select(_ => Task.Factory.StartNew(() =>
                {
                    start.SignalAndWait();
                    return gate.Review(SmallExport()).Allowed;
                }, TaskCreationOptions.LongRunning)).ToArray();
                bool[] allowed = await Task.WhenAll(calls);
                Assert.Equal(ToolLimits.MaxExportsPerTurn, allowed.Count(a => a));
                Assert.Equal(ToolLimits.MaxExportsPerTurn, gate.ExportsInTurn);
            }

            gate.BeginTurn();
            Assert.Equal(0, gate.ExportsInTurn);
            Assert.True(gate.Review(SmallExport()).Allowed);
        }

        [Fact]
        public void ExportLimit_DoesNotTouchTheElementCount_AndWritesStillRun()
        {
            var gate = new SafetyPolicyGate(new BlockingConfirmation(answer: true, block: false));
            for (int i = 0; i < ToolLimits.MaxExportsPerTurn; i++)
            {
                Assert.True(gate.Review(SmallExport()).Allowed);
            }

            Assert.False(gate.Review(SmallExport()).Allowed);
            Assert.True(gate.Review(new WriteIntent("create_walls", 3, false, "3 tường")).Allowed);
            Assert.Equal(3, gate.UnconfirmedInTurn);
        }

        // ------------------------------------------------------------------------------------------------------------------
        // Excel: ô số
        // ------------------------------------------------------------------------------------------------------------------

        [Theory]
        [InlineData("12\n")]
        [InlineData("-3.5\n")]
        [InlineData("0\r\n")]
        [InlineData("7\r")]
        [InlineData(" 12")]
        [InlineData("12 ")]
        [InlineData("\t12")]
        [InlineData("+12")]
        [InlineData("1e5")]
        [InlineData("１２")]
        [InlineData("١٢")]
        [InlineData("-")]
        [InlineData("--1")]
        [InlineData("1,5")]
        public void IsNumber_RefusesTextAroundTheNumber_IncludingATrailingNewLine(string text)
        {
            // Lỗi tái hiện (trước khi sửa XlsxWriter.NumberPattern): "$" của .NET khớp cả trước "\n" cuối, nên "12\n" thành ô số.
            Assert.False(XlsxWriter.IsNumber(text));
        }

        [Fact]
        public void CellWithANumberAndANewLine_IsWrittenAsText_WithItsNewLine()
        {
            var rows = new List<IReadOnlyList<string>>
            {
                new[] { "N", "Ghi chú" },
                new[] { "12\n", "5" },
            };
            using (var buffer = new MemoryStream())
            {
                XlsxWriter.WriteTo(buffer, new[] { new XlsxSheet("S", rows, 1) });
                buffer.Position = 0;
                List<M2XlsxReader.Cell> cells = M2XlsxReader.Open(buffer).Cells(0);
                M2XlsxReader.Cell odd = cells.Single(c => c.Ref == "A2");
                Assert.Equal("inlineStr", odd.Type);
                Assert.Equal("12\n", odd.Text.Replace("\r\n", "\n"));
                Assert.Null(cells.Single(c => c.Ref == "B2").Type);
            }
        }

        // ------------------------------------------------------------------------------------------------------------------
        // Tên file do Claude gợi ý (tham số name) ở cả ba lệnh
        // ------------------------------------------------------------------------------------------------------------------

        public static IEnumerable<object[]> HostileNames() => new[]
        {
            "..\\..\\..\\Windows\\evil",
            "../../etc/passwd",
            "C:\\Windows\\System32\\x",
            "\\\\server\\share\\x",
            "\\\\?\\C:\\x",
            "CON",
            "nul.txt",
            "COM1",
            "a:b::$DATA",
            "....",
            "  .  ",
            "x\u0000y\r\nz",
            "\u202Egpj.exe",
            "%USERPROFILE%\\x",
            "．．／．．／x",
            "Hồ sơ \"cuối\" <v2>|*?",
            new string('x', ToolLimits.MaxNameLength),
            "😀😀😀",
        }.Select(n => new object[] { n });

        [Theory]
        [MemberData(nameof(HostileNames))]
        public void HostileNameArgument_StaysInsideTheExportFolder_InEveryExportTool(string name)
        {
            using (var h = new ToolHarness())
            {
                M2TestModel.Sheets(h.Revit, 2);
                FakeElement schedule = h.Revit.Nc3AddSchedule("Door Schedule", Nc3ScheduleCategory.Doors);
                FakeElement view3d = h.Revit.Nc3AddView(Nc3ViewKind.ThreeD, "{3D}");
                string quoted = JsonValue.From(name).ToJson();
                var calls = new[]
                {
                    Tuple.Create(ExportSheetTools.ExportSheets, "{\"format\":\"pdf\",\"sheets\":[\"A101\",\"A102\"],\"name\":" + quoted + "}"),
                    Tuple.Create(ExportSheetTools.ExportSheets, "{\"format\":\"pdf\",\"sheets\":[\"A101\",\"A102\"],\"combine\":false,\"name\":" + quoted + "}"),
                    Tuple.Create(ExportSheetTools.ExportSheets, "{\"format\":\"dwg\",\"sheets\":[\"A101\"],\"name\":" + quoted + "}"),
                    Tuple.Create(ExportIfcTools.ExportIfc, "{\"view\":\"" + view3d.Id + "\",\"name\":" + quoted + "}"),
                    Tuple.Create(ExportScheduleTools.ExportSchedules, "{\"schedules\":[\"" + schedule.Id + "\"],\"name\":" + quoted + "}"),
                };

                var reported = new List<string>();
                foreach (Tuple<string, string> call in calls)
                {
                    h.NewTurn();
                    JsonValue result = h.Ok(call.Item1, call.Item2);
                    string folder = M2TestModel.FullFolder(h.Revit, result);
                    Assert.Equal(Path.GetFullPath(M2TestModel.ProjectFolder(h.Revit)), Path.GetDirectoryName(Path.GetFullPath(folder)));
                    foreach (string file in M2TestModel.FileNames(result))
                    {
                        Assert.DoesNotContain("\\", file, StringComparison.Ordinal);
                        Assert.DoesNotContain("/", file, StringComparison.Ordinal);
                        Assert.DoesNotContain(":", file, StringComparison.Ordinal);
                        Assert.All(file, c => Assert.InRange(c, ' ', '~'));
                        Assert.False(file.StartsWith(" ", StringComparison.Ordinal) || file.StartsWith(".", StringComparison.Ordinal), file);
                        string stem = Path.GetFileNameWithoutExtension(file);
                        Assert.False(SafePaths.IsReservedDeviceName(stem), file);
                        Assert.DoesNotContain(".", stem, StringComparison.Ordinal);
                        string full = Path.Combine(folder, file);
                        Assert.True(File.Exists(full), full);
                        Assert.True(full.Length <= M2Files.MaxPathChars, full);
                        reported.Add(Path.GetFullPath(full));
                    }
                }

                // Cả cây Documents giả chỉ có đúng các file lệnh đã báo (không file nào lọt ra chỗ khác).
                Assert.Equal(reported.OrderBy(f => f, StringComparer.Ordinal), M2TestModel.AllFiles(h.Revit).Select(Path.GetFullPath).OrderBy(f => f, StringComparer.Ordinal));
            }
        }

        // ------------------------------------------------------------------------------------------------------------------
        // Tham số biên của export_sheets
        // ------------------------------------------------------------------------------------------------------------------

        [Theory]
        [InlineData("{\"format\":\"pdf\",\"sheets\":[\" \"]}", "sheets[0]")]
        [InlineData("{\"format\":\"pdf\",\"views\":[\"999999999\"]}", "views:")]
        [InlineData("{\"format\":\"pdf\",\"views\":[\"-1\"]}", "views:")]
        [InlineData("{\"format\":\"pdf\",\"views\":[\"99999999999999999999999\"]}", "views:")]
        [InlineData("{\"format\":\"pdf\",\"views\":[\"A101\"]}", "views:")]
        [InlineData("{\"format\":\"pdf\",\"sheets\":[]}", "sheets")]
        [InlineData("{\"format\":\"pdf\",\"all_sheets\":false}", "all_sheets")]
        [InlineData("{\"format\":\"PDF\",\"all_sheets\":true}", "format")]
        [InlineData("{\"format\":\"dwf\",\"all_sheets\":true}", "format")]
        [InlineData("{\"format\":\"pdf\",\"all_sheets\":\"true\"}", "all_sheets")]
        [InlineData("{\"format\":\"dwg\",\"all_sheets\":true,\"dwg_setup\":\"\"}", "dwg_setup")]
        public void ExportSheets_EdgeArguments_AreRefused_AndNothingIsCreated(string args, string hint)
        {
            using (var h = new ToolHarness())
            {
                M2TestModel.Sheets(h.Revit, 2);
                h.NewTurn();
                string error = h.Fail(ExportSheetTools.ExportSheets, args);
                Assert.Contains(hint, error, StringComparison.Ordinal);
                Assert.Empty(M2TestModel.AllFiles(h.Revit));
                Assert.False(Directory.Exists(Path.Combine(h.Revit.ExportBaseFolder, "AIchatREVIT")));
                Assert.Empty(h.Revit.M2ExportCalls);
                Assert.Empty(h.Confirmation.Asked);
            }
        }

        [Fact]
        public void ExportSheets_SameSheetByNumberNameAndCase_IsExportedOnce()
        {
            using (var h = new ToolHarness())
            {
                M2TestModel.Sheets(h.Revit, 2);
                h.NewTurn();
                JsonValue result = h.Ok(ExportSheetTools.ExportSheets,
                    "{\"format\":\"dwg\",\"sheets\":[\"A101\",\"a101\",\" A101 \",\"Mặt bằng tầng 1\",\"MẶT BẰNG TẦNG 1\"]}");
                Assert.Equal(new[] { "A101 - Mat bang tang 1.dwg" }, M2TestModel.FileNames(result));
                Assert.Single(h.Revit.M2ExportCalls);
            }
        }

        [Fact]
        public void ExportSheets_AtTheLimit_Runs_OneAbove_IsRefused_DuplicatesDoNotCount()
        {
            using (var h = new ToolHarness())
            {
                M2TestModel.Sheets(h.Revit, ToolLimits.MaxExportSheetsDwg + 1);
                h.NewTurn();
                IEnumerable<string> exactly = Enumerable.Range(1, ToolLimits.MaxExportSheetsDwg).Select(i => "A1" + i.ToString("00", System.Globalization.CultureInfo.InvariantCulture));
                JsonValue ok = h.Ok(ExportSheetTools.ExportSheets, M2TestModel.SheetArgs("dwg", exactly.Concat(new[] { "A101" })));
                Assert.Equal(ToolLimits.MaxExportSheetsDwg, ok["files"].Items.Count);
                Assert.Empty(h.Confirmation.Asked); // 20 mục: chưa quá ngưỡng hỏi

                IEnumerable<string> above = Enumerable.Range(1, ToolLimits.MaxExportSheetsDwg + 1).Select(i => "A1" + i.ToString("00", System.Globalization.CultureInfo.InvariantCulture));
                string error = h.Fail(ExportSheetTools.ExportSheets, M2TestModel.SheetArgs("dwg", above));
                Assert.Contains("at most " + ToolLimits.MaxExportSheetsDwg, error, StringComparison.Ordinal);
                Assert.Empty(h.Confirmation.Asked);
            }
        }

        // ------------------------------------------------------------------------------------------------------------------
        // Kết quả gửi Claude
        // ------------------------------------------------------------------------------------------------------------------

        [Fact]
        public void CombinedPdf_RevitReportsAnErrorButWritesTheFile_ClaudeIsTold()
        {
            // Lỗi tái hiện (trước khi sửa ExportSheetTools.ExportOne): Revit trả false (một view xuất lỗi, StopOnError = false) nhưng
            // vẫn ghi file gộp; lệnh báo như thành công hoàn toàn, Claude không biết file có thể thiếu trang.
            using (var h = new ToolHarness())
            {
                List<FakeElement> sheets = M2TestModel.Sheets(h.Revit, 3);
                h.Revit.M2FailingViews.Add(sheets[1].Id);
                h.NewTurn();
                JsonValue partial = h.Ok(ExportSheetTools.ExportSheets, M2TestModel.SheetArgs("pdf", new[] { "A101", "A102", "A103" }));
                Assert.Single(partial["files"].Items);
                Assert.Empty(partial["failed"].Items);
                Assert.Single(partial["incomplete"].Items);
                Assert.Contains("check", partial["incomplete_note"].AsString, StringComparison.Ordinal);

                JsonValue clean = h.Ok(ExportSheetTools.ExportSheets, M2TestModel.SheetArgs("pdf", new[] { "A101", "A103" }));
                Assert.False(clean["incomplete"].HasValue);
                Assert.False(clean["incomplete_note"].HasValue);
            }
        }

        [Fact]
        public async Task Seconds_CountOnlyTheExport_NotTheTimeTheUserSpendsOnTheQuestion()
        {
            // Lỗi tái hiện (trước khi sửa): đồng hồ chạy từ trước context.Write, nên "seconds" gồm cả lúc khách đọc hộp hỏi.
            using (var h = new ToolHarness())
            {
                M2TestModel.Sheets(h.Revit, 1);
                var slow = new SlowConfirmation(TimeSpan.FromMilliseconds(2500));
                var service = new ToolService(h.Dispatcher, new ConfirmDestructiveGate(slow), log: h.Log);
                h.Revit.Nc3AddView(Nc3ViewKind.ThreeD, "{3D}");
                McpToolResult result = await service.CallToolAsync(ExportIfcTools.ExportIfc, JsonParser.Parse("{}"), CancellationToken.None);
                Assert.False(result.IsError, result.Text);
                TimeSpan sinceAnswered = slow.SinceAnswered.Elapsed;
                Assert.Equal(1, slow.Asked);
                Assert.True(slow.SinceAnswered.IsRunning);
                double seconds = JsonParser.Parse(result.Text)["seconds"].AsDouble ?? -1;
                // Phần xuất nằm trọn sau lúc khách trả lời, nên "seconds" không thể dài hơn quãng từ lúc đó tới giờ, máy chậm cỡ nào
                // cũng vậy (+ 0,05 vì "seconds" làm tròn một chữ số). Đồng hồ chạy từ trước hộp hỏi thì "seconds" dôi thêm 2,5 giây.
                // Không đặt trần cố định: phần xuất giả từng mất 1,9 giây trên CI net48.
                Assert.InRange(seconds, 0, sinceAnswered.TotalSeconds + 0.05);
            }
        }

        [Fact]
        public void AFileThatRevitWritesThroughALinkInsideTheExportFolder_StopsTheExport()
        {
            // Cấy lỗi 12 của bước test (bỏ kiểm "file mới nằm trong thư mục, không qua lối tắt" ở M2Files.NewFiles) trước đây không
            // test nào bắt. Lối tắt chen vào thư mục của lần xuất (vd trình xuất tạo thư mục con là lối tắt) thì file ghi qua nó nằm
            // ở chỗ khác trên đĩa: lệnh phải dừng, không báo file đó như file đã xuất.
            using (var temp = new M0.M0TempFolder())
            {
                string elsewhere = temp.Sub("elsewhere");
                Directory.CreateDirectory(elsewhere);
                var locations = new ExportLocations(temp.Sub("Documents"), () => new DateTime(2026, 12, 10, 12, 0, 0), _ => null);
                ExportFolder folder = locations.Plan("P");
                folder.Create();
                HashSet<string> before = M2Files.Snapshot(folder);

                if (!M0.M0TempFolder.TryDirectoryLink(Path.Combine(folder.FullPath, "sub"), elsewhere))
                {
                    Assert.False(System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.Windows)
                        || System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.Linux), "phải tạo được lối tắt");
                    return;
                }

                File.WriteAllText(Path.Combine(elsewhere, "Project.pdf"), "x");
                ToolException error = Assert.Throws<ToolException>(() => M2Files.NewFiles(folder, before));
                Assert.Contains("outside the export folder", error.Message, StringComparison.Ordinal);

                // Đối chứng: file thật trong thư mục của lần xuất thì được nhận.
                Directory.Delete(Path.Combine(folder.FullPath, "sub"));
                File.WriteAllText(Path.Combine(folder.FullPath, "Project.pdf"), "x");
                Assert.Equal(new[] { Path.Combine(folder.FullPath, "Project.pdf") }, M2Files.NewFiles(folder, before));
            }
        }

        // ------------------------------------------------------------------------------------------------------------------
        // Excel: tên trang, bảng độc
        // ------------------------------------------------------------------------------------------------------------------

        [Fact]
        public void Schedules_WithHostileNamesAndCells_GiveAValidWorkbook_SheetNamesMatchTheResult()
        {
            using (var h = new ToolHarness())
            {
                string[] names =
                {
                    "History", "history", "Door [A]: *?/\\", "'Quoted'", new string('d', 40), new string('d', 41), "Bảng\u0007cửa\r\n",
                };
                var schedules = names.Select(n => h.Revit.Nc3AddSchedule(n, Nc3ScheduleCategory.Doors)).ToList();
                h.Revit.M2SetScheduleRows(schedules[0], new[] { "Mark", "Comments" }, new[]
                {
                    new[] { "=HYPERLINK(\"http://x\")", "@SUM(1)" },
                    new[] { "-1+1", "12\n" },
                    new[] { "\uD800lone", "x\u0001y" },
                });
                h.NewTurn();
                JsonValue ok = h.Ok(ExportScheduleTools.ExportSchedules, "{\"schedules\":[" + string.Join(",", schedules.Select(s => "\"" + s.Id + "\"")) + "]}");
                M2XlsxReader book = M2XlsxReader.Open(Path.Combine(M2TestModel.FullFolder(h.Revit, ok), M2TestModel.FileNames(ok).Single()));

                List<string> sheetNames = book.SheetNames;
                Assert.Equal(ok["sheets"].Items.Select(s => s["sheet"].AsString), sheetNames);
                Assert.Equal(names.Length, sheetNames.Distinct(StringComparer.OrdinalIgnoreCase).Count());
                Assert.All(sheetNames, n =>
                {
                    Assert.InRange(n.Length, 1, XlsxWriter.MaxSheetNameChars);
                    Assert.DoesNotContain(n, c => "[]:*?/\\".IndexOf(c) >= 0 || char.IsControl(c));
                    Assert.False(n.StartsWith("'", StringComparison.Ordinal) || n.EndsWith("'", StringComparison.Ordinal), n);
                    Assert.NotEqual("history", n.ToLowerInvariant());
                });

                List<M2XlsxReader.Cell> cells = book.Cells(0);
                Assert.All(cells, c => Assert.False(c.HasFormula));
                Assert.Equal("inlineStr", cells.Single(c => c.Ref == "A3").Type);
                Assert.Equal("inlineStr", cells.Single(c => c.Ref == "B3").Type);
                Assert.Equal("inlineStr", cells.Single(c => c.Ref == "A4").Type);
                Assert.Equal("inlineStr", cells.Single(c => c.Ref == "B4").Type);
                Assert.Equal("lone", cells.Single(c => c.Ref == "A5").Text);
                Assert.Equal("xy", cells.Single(c => c.Ref == "B5").Text);
            }
        }

        [Fact]
        public void Schedules_EmptyTable_IsStillASheet_AndAllUnsupported_LeavesNoFile()
        {
            using (var h = new ToolHarness())
            {
                FakeElement empty = h.Revit.Nc3AddSchedule("Empty", Nc3ScheduleCategory.Doors);
                h.Revit.M2SetScheduleRows(empty, new[] { "Mark" }, new string[0][]);
                FakeElement panel = h.Revit.Nc3AddSchedule("Panel", Nc3ScheduleCategory.Walls);
                panel.Extra["m2.unsupported"] = "graphical";
                h.NewTurn();
                JsonValue ok = h.Ok(ExportScheduleTools.ExportSchedules, "{\"schedules\":[\"Empty\",\"Panel\"]}");
                Assert.Equal(0, ok["sheets"].Items.Single()["rows"].AsInt64);
                Assert.Equal("Panel", ok["skipped"].Items.Single()["item"].AsString);

                h.NewTurn();
                int filesBefore = M2TestModel.AllFiles(h.Revit).Count;
                string error = h.Fail(ExportScheduleTools.ExportSchedules, "{\"schedules\":[\"Panel\"]}");
                Assert.Contains("graphical", error, StringComparison.Ordinal);
                Assert.Equal(filesBefore, M2TestModel.AllFiles(h.Revit).Count);
            }
        }

        // ------------------------------------------------------------------------------------------------------------------
        // Lớp Revit (chỉ kiểm được bằng đọc mã: không có Revit trên máy build)
        // ------------------------------------------------------------------------------------------------------------------

        private static string Code(string project, string rel) =>
            StaticSources.Of(project).Single(s => s.Rel.EndsWith(rel, StringComparison.Ordinal)).Code;

        [Fact]
        public void RevitLayer_SetsTheExportOptionsThePlanNeeds()
        {
            string writer = Code("AIchatREVIT.Tools", "RevitWriter.M2.cs");
            string pdf = Method(writer, "public bool ExportM2Pdf(");
            Assert.Contains("Combine = true", pdf, StringComparison.Ordinal);
            Assert.Contains("FileName = fileName", pdf, StringComparison.Ordinal);
            Assert.Contains("PaperFormat = ExportPaperFormat.Default", pdf, StringComparison.Ordinal);
            Assert.Contains("StopOnError = false", pdf, StringComparison.Ordinal);
            Assert.Contains("RevitCompat.PdfInForeground(options)", pdf, StringComparison.Ordinal);
            Assert.Contains("M2Run(", pdf, StringComparison.Ordinal);

            string dwg = Method(writer, "public bool ExportM2Dwg(");
            Assert.Contains("options.MergedViews = ToolDefaults.DwgMergedViews", dwg, StringComparison.Ordinal);
            Assert.Contains("GetPredefinedOptions(_doc, setup)", dwg, StringComparison.Ordinal);
            Assert.Contains("M2Run(", dwg, StringComparison.Ordinal);
            Assert.True(dwg.IndexOf("MergedViews", StringComparison.Ordinal) > dwg.IndexOf("GetPredefinedOptions", StringComparison.Ordinal),
                "MergedViews phải đặt SAU khi đọc thiết lập đã lưu, để thiết lập không ghi đè số 18");

            string ifc = Method(writer, "public bool ExportM2Ifc(");
            Assert.Contains("FileVersion = M2IfcFileVersion(version)", ifc, StringComparison.Ordinal);
            Assert.Contains("FilterViewId", ifc, StringComparison.Ordinal);
            Assert.Contains("M2Run(", ifc, StringComparison.Ordinal);
            Assert.DoesNotContain("IFC4x3", writer, StringComparison.Ordinal);

            string read = Method(writer, "public M2ScheduleTable ReadM2Schedule(");
            Assert.Contains("IsTitleblockRevisionSchedule", read, StringComparison.Ordinal);
            Assert.Contains("IsInternalKeynoteSchedule", read, StringComparison.Ordinal);
            Assert.Contains("Math.Min(bodyRows, maxRows)", read, StringComparison.Ordinal);
            Assert.DoesNotContain(".Export(", read, StringComparison.Ordinal); // không dùng ViewSchedule.Export (file .txt)

            // Không hộp thoại: không PrintManager, không máy in, không lệnh giao diện của Revit.
            foreach (string banned in new[] { "PrintManager", "SubmitPrint", "PostableCommand", "PostCommand", "Microsoft Print to PDF", "UIDocument" })
            {
                Assert.DoesNotContain(banned, writer, StringComparison.Ordinal);
            }
        }

        [Fact]
        public void ExportFolderButton_PassesOnlyTheRoot_AndDoesNotTieExplorerToRevit()
        {
            string command = Code("AIchatREVIT.Addin", "Commands/OpenExportFolderCommand.cs");
            Assert.Contains("new[] { locations.Root }", command, StringComparison.Ordinal);
            Assert.Contains("Interactive = true", command, StringComparison.Ordinal);

            // KillTreeOnClose gom Explorer vào nhóm tiến trình của add-in: đóng nhóm là tắt luôn cửa sổ thư mục (hoặc cả Explorer).
            Assert.DoesNotContain("KillTreeOnClose", command, StringComparison.Ordinal);
            Assert.DoesNotContain("BaseFolder }", command, StringComparison.Ordinal);
            Assert.True(command.IndexOf("SafePaths.Problem(", StringComparison.Ordinal) < command.IndexOf("Directory.CreateDirectory(", StringComparison.Ordinal),
                "kiểm đường dẫn trước khi tạo thư mục");
        }

        private static string Method(string code, string signature)
        {
            int start = code.IndexOf(signature, StringComparison.Ordinal);
            Assert.True(start >= 0, signature);
            int next = code.IndexOf("\n        public ", start + signature.Length, StringComparison.Ordinal);
            int nextPrivate = code.IndexOf("\n        private ", start + signature.Length, StringComparison.Ordinal);
            int end = new[] { next, nextPrivate, code.Length }.Where(i => i > 0).Min();
            return code.Substring(start, end - start);
        }

        // ------------------------------------------------------------------------------------------------------------------
        // Phụ trợ
        // ------------------------------------------------------------------------------------------------------------------

        /// <summary>Hộp hỏi giả: báo khi được mở, chờ test cho phép mới trả lời.</summary>
        private sealed class BlockingConfirmation : IUserConfirmation, IDisposable
        {
            private readonly bool _answer;
            private readonly bool _block;
            private readonly ManualResetEventSlim _release = new ManualResetEventSlim(false);

            public BlockingConfirmation(bool answer, bool block = true)
            {
                _answer = answer;
                _block = block;
            }

            public ManualResetEventSlim Entered { get; } = new ManualResetEventSlim(false);

            public bool Confirm(WriteIntent intent)
            {
                Entered.Set();
                if (_block && !_release.Wait(TimeSpan.FromSeconds(30)))
                {
                    throw new TimeoutException("test không thả hộp hỏi");
                }

                return _answer;
            }

            public void Release() => _release.Set();

            public void Dispose()
            {
                _release.Set();
                _release.Dispose();
                Entered.Dispose();
            }
        }

        private sealed class ThrowingConfirmation : IUserConfirmation
        {
            public bool Confirm(WriteIntent intent) => throw new InvalidOperationException("hộp thoại lỗi");
        }

        /// <summary>Hộp hỏi giả: khách đọc lâu rồi bấm Có.</summary>
        private sealed class SlowConfirmation : IUserConfirmation
        {
            private readonly TimeSpan _delay;

            public SlowConfirmation(TimeSpan delay)
            {
                _delay = delay;
            }

            public int Asked { get; private set; }

            /// <summary>Chạy từ lúc khách bấm Có (hộp hỏi vừa đóng).</summary>
            public System.Diagnostics.Stopwatch SinceAnswered { get; } = new System.Diagnostics.Stopwatch();

            public bool Confirm(WriteIntent intent)
            {
                Asked++;
                Thread.Sleep(_delay);
                SinceAnswered.Start();
                return true;
            }
        }
    }
}
