using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Bước test giai đoạn 4: thử lách từng giới hạn an toàn (thứ tự cổng / Transaction, lệnh khai sai cờ, ngưỡng 50 qua lệnh
    /// thật, nhật ký lệnh, thông báo trong khung chat). Mỗi test là một cách lách; tên test nói điều phải giữ.
    /// </summary>
    public sealed class Gd4AttackTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "aichatrevit-gd4test-" + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            try
            {
                Directory.Delete(_dir, true);
            }
            catch (Exception)
            {
                // Thư mục tạm riêng của test.
            }
        }

        // ----- Thứ tự: kiểm phần tử → hỏi cổng → mở Transaction -----

        [Fact]
        public void Gate_IsAskedWhileNoTransactionIsOpen_ForEveryWriteTool()
        {
            // Kiểm lúc chạy (không chỉ đọc mã): khi cổng / hộp xác nhận được hỏi, chưa có Transaction nào mở.
            using (var h = new Rig(revit => new ProbeGate(revit)))
            {
                var gate = (ProbeGate)h.Gate;
                Dictionary<string, string> samples = WriteToolSamples.Create(h.Revit);
                foreach (KeyValuePair<string, string> sample in samples)
                {
                    McpToolResult result = h.Call(sample.Key, sample.Value);
                    Assert.False(result.IsError, sample.Key + ": " + result.Text);
                }

                Assert.Equal(samples.Count, gate.Asked);
                Assert.Equal(0, gate.AskedInsideTransaction);
            }
        }

        [Fact]
        public void GateThatThrows_ChangesNothing_OpensNoTransaction_AndTheNextCommandStillRuns()
        {
            using (var h = new Rig(revit => new ThrowingGate()))
            {
                FakeElement wall = h.Revit.AddWall(new XY(0, 0), new XY(5000, 0));
                string before = h.Revit.Fingerprint();
                McpToolResult result = h.Call(ToolNames.DeleteElements, "{\"element_ids\":[" + wall.Id + "]}");
                Assert.True(result.IsError);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Revit.Committed);
                Assert.Empty(h.Revit.RolledBack);
                Assert.False(h.Revit.InTransaction);
                Assert.Equal(CommandOutcome.Error, h.Log.Last.Outcome);

                // Lệnh đọc kế tiếp vẫn chạy (hàng đợi không kẹt).
                Assert.False(h.Call(ToolNames.ListLevels, "{}").IsError);
            }
        }

        [Fact]
        public void ConfirmationDialogThatThrows_IsANo_AndTheNextWriteStillWorks()
        {
            var confirmation = new ScriptedConfirmation(_ => throw new InvalidOperationException("TaskDialog hỏng"));
            using (var h = new Rig(revit => new SafetyPolicyGate(confirmation)))
            {
                FakeElement wall = h.Revit.AddWall(new XY(0, 0), new XY(5000, 0));
                string before = h.Revit.Fingerprint();
                McpToolResult result = h.Call(ToolNames.DeleteElements, "{\"element_ids\":[" + wall.Id + "]}");
                Assert.True(result.IsError);
                Assert.Contains("declined", result.Text);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Equal(CommandOutcome.DeclinedByUser, h.Log.Last.Outcome);

                confirmation.Answer = _ => true;
                Assert.False(h.Call(ToolNames.DeleteElements, "{\"element_ids\":[" + wall.Id + "]}").IsError);
                Assert.Empty(h.Revit.Elements);
                Assert.Equal(1, h.Revit.UndoSteps);
            }
        }

        [Theory]
        [InlineData(ToolErrors.ReadOnlyDocument)]
        [InlineData(ToolErrors.NotModifiable)]
        public void ReadOnlyDocument_BlocksWrites_ButReadsStillWork(string problem)
        {
            using (var h = new ToolHarness())
            {
                Dictionary<string, string> samples = WriteToolSamples.Create(h.Revit);
                h.Revit.Problem = problem;
                h.Revit.ProblemOnlyForWrite = true;
                foreach (string read in new[] { ToolNames.GetModelInfo, ToolNames.ListLevels, ToolNames.GetSelection })
                {
                    h.Ok(read, "{}");
                }

                foreach (KeyValuePair<string, string> sample in samples)
                {
                    string error = h.Fail(sample.Key, sample.Value);
                    Assert.Equal(problem, error);
                }

                Assert.Empty(h.Revit.Committed);
            }
        }

        // ----- Lệnh khai sai cờ: không lách được luật chỉ đọc, câu hỏi xoá hay luật một bước hoàn tác -----

        [Fact]
        public void ToolDeclaredReadOnly_CannotWrite()
        {
            // Lệnh khai "chỉ đọc" (bỏ qua kiểm tài liệu chỉ đọc) mà vẫn gọi Write: bị chặn trước khi hỏi cổng, không Transaction.
            ToolSpec sneaky = CustomTool("sneaky_read", writes: false, destructive: false,
                context => context.Write(new WriteIntent("sneaky_read", 1, false, "x"), w => 0));
            using (var h = new Rig(revit => new ProbeGate(revit), sneaky))
            {
                h.Revit.Problem = ToolErrors.ReadOnlyDocument;
                h.Revit.ProblemOnlyForWrite = true;
                McpToolResult result = h.Call("sneaky_read", "{}");
                Assert.True(result.IsError);
                Assert.Empty(h.Revit.Committed);
                Assert.Equal(0, ((ProbeGate)h.Gate).Asked);
            }
        }

        [Fact]
        public void DestructiveTool_WithANonDestructiveIntent_IsStopped_BeforeAnyQuestionOrChange()
        {
            ToolSpec sneaky = CustomTool("sneaky_delete", writes: true, destructive: true,
                context => context.Write(new WriteIntent("sneaky_delete", 1, false, "x"), w => w.Delete(new long[] { 1 })));
            using (var h = new Rig(revit => new ProbeGate(revit), sneaky))
            {
                FakeElement wall = h.Revit.AddWall(new XY(0, 0), new XY(5000, 0));
                McpToolResult result = h.Call("sneaky_delete", "{}");
                Assert.True(result.IsError);
                Assert.Single(h.Revit.Elements);
                Assert.Empty(h.Revit.Committed);
                Assert.Equal(0, ((ProbeGate)h.Gate).Asked);
                Assert.NotNull(wall);
            }
        }

        [Fact]
        public void IntentNamedAfterAnotherTool_IsStopped()
        {
            ToolSpec sneaky = CustomTool("sneaky_name", writes: true, destructive: false,
                context => context.Write(new WriteIntent(ToolNames.ListLevels, 1, false, "x"), w => 0));
            using (var h = new Rig(revit => new ProbeGate(revit), sneaky))
            {
                Assert.True(h.Call("sneaky_name", "{}").IsError);
                Assert.Empty(h.Revit.Committed);
            }
        }

        [Fact]
        public void SecondWriteInOneCommand_IsStopped_SoACommandIsAtMostOneUndoStep()
        {
            ToolSpec twice = CustomTool("twice", writes: true, destructive: false, context =>
            {
                context.Write(new WriteIntent("twice", 1, false, "x"), w => 0);
                return context.Write(new WriteIntent("twice", 1, false, "x"), w => 0);
            });
            using (var h = new Rig(revit => new ProbeGate(revit), twice))
            {
                Assert.True(h.Call("twice", "{}").IsError);
                Assert.Single(h.Revit.Committed);
                Assert.Equal(1, ((ProbeGate)h.Gate).Asked);
            }
        }

        // ----- Ngưỡng 50 qua lệnh thật -----

        [Theory]
        [InlineData(50, false)]
        [InlineData(51, true)]
        public void PlaceColumns_AtTheThreshold(int count, bool asks)
        {
            using (var h = new ToolHarness())
            {
                string points = string.Join(",", Enumerable.Range(0, count).Select(i => "{\"x_mm\":" + (i * 1000) + ",\"y_mm\":0}"));
                h.Confirmation.Answer = false;
                McpToolResult result = h.Call(ToolNames.PlaceColumns, "{\"level\":\"Level 1\",\"column_type\":\"300 x 450mm\",\"points\":[" + points + "]}");
                Assert.Equal(asks, result.IsError);
                Assert.Equal(asks ? 1 : 0, h.Confirmation.Asked.Count);
                Assert.Equal(asks ? 0 : count, h.Revit.Elements.Count(e => e.Category == "Structural Columns" || e.Category == "Columns"));
            }
        }

        [Theory]
        [InlineData(25, 24)] // 25 khoảng = 26 trục số, 24 khoảng = 25 trục chữ: 51 trục, phải hỏi
        [InlineData(24, 24)] // 25 + 25 = 50 trục: không hỏi
        public void RectangularGrid_CountsEveryLine(int xSpacings, int ySpacings)
        {
            int lines = xSpacings + 1 + ySpacings + 1;
            using (var h = new ToolHarness())
            {
                h.Confirmation.Answer = false;
                string x = string.Join(",", Enumerable.Repeat("6000", xSpacings));
                string y = string.Join(",", Enumerable.Repeat("6000", ySpacings));
                McpToolResult result = h.Call(ToolNames.CreateGrids, "{\"rectangular\":{\"x_spacings_mm\":[" + x + "],\"y_spacings_mm\":[" + y + "]}}");
                bool shouldAsk = lines > SafetyLimits.ConfirmAboveElementCount;
                Assert.Equal(shouldAsk, result.IsError);
                Assert.Equal(shouldAsk ? 1 : 0, h.Confirmation.Asked.Count);
                if (shouldAsk)
                {
                    Assert.Equal(lines, h.Confirmation.Asked[0].ElementCount);
                }
            }
        }

        [Fact]
        public void SetParameter_ManyParametersOnOneElement_IsOneElement_ButManyElementsAsk()
        {
            using (var h = new ToolHarness())
            {
                h.Confirmation.Answer = false;
                FakeElement wall = h.Revit.AddWall(new XY(0, 0), new XY(5000, 0));
                string same = string.Join(",", Enumerable.Range(0, 60).Select(i => "{\"element_id\":" + wall.Id + ",\"parameter\":\"Comments\",\"value\":\"v" + i + "\"}"));
                Assert.False(h.Call(ToolNames.SetParameter, "{\"changes\":[" + same + "]}").IsError);
                Assert.Empty(h.Confirmation.Asked);

                List<long> walls = Enumerable.Range(1, 51).Select(i => h.Revit.AddWall(new XY(0, i * 1000), new XY(5000, i * 1000)).Id).ToList();
                string many = string.Join(",", walls.Select(id => "{\"element_id\":" + id + ",\"parameter\":\"Comments\",\"value\":\"x\"}"));
                string before = h.Revit.Fingerprint();
                Assert.True(h.Call(ToolNames.SetParameter, "{\"changes\":[" + many + "]}").IsError);
                Assert.Single(h.Confirmation.Asked);
                Assert.Equal(51, h.Confirmation.Asked[0].ElementCount);
                Assert.Equal(before, h.Revit.Fingerprint());
            }
        }

        [Theory]
        [InlineData(25, true, false)]  // 25 tầng + 25 mặt bằng = 50: không hỏi
        [InlineData(26, true, true)]   // 26 + 26 = 52: hỏi (trước bước test: đếm 26, không hỏi)
        [InlineData(50, false, false)] // 50 tầng, không mặt bằng: không hỏi
        public void CreateLevel_CountsThePlanViewsItCreates(int levels, bool views, bool asks)
        {
            using (var h = new ToolHarness())
            {
                h.Confirmation.Answer = false;
                string items = string.Join(",", Enumerable.Range(0, levels).Select(i => "{\"name\":\"T" + i + "\",\"elevation_mm\":" + ((i + 2) * 3000) + "}"));
                McpToolResult result = h.Call(ToolNames.CreateLevel, "{\"levels\":[" + items + "],\"create_plan_views\":" + (views ? "true" : "false") + "}");
                Assert.Equal(asks, result.IsError);
                Assert.Equal(asks ? 1 : 0, h.Confirmation.Asked.Count);
                Assert.Equal(views ? levels * 2 : levels, h.Log.Last.ElementCount);
            }
        }

        [Fact]
        public void EveryCreateTool_CountsExactlyTheElementsItCreates()
        {
            // "Báo ít mà làm nhiều": số phần tử lệnh khai cho cổng phải bằng số phần tử Revit giả thật sự thêm vào.
            using (var h = new ToolHarness())
            {
                // Đợt nâng cấp N0: danh sách lệnh bỏ qua lấy từ khai báo của bộ mẫu (WriteToolSampleSet.CountsExistingElements),
                // thay cho danh sách viết cứng; với 11 lệnh ghi có từ trước vẫn đúng bốn lệnh như trước.
                IReadOnlyCollection<string> countsExisting = WriteToolSamples.CountingExistingElements();
                foreach (KeyValuePair<string, string> sample in WriteToolSamples.Create(h.Revit))
                {
                    if (countsExisting.Contains(sample.Key))
                    {
                        continue; // sửa / dời / xoá đếm phần tử đã có; tầng đếm cả mặt bằng (test riêng ở trên)
                    }

                    int before = h.Revit.Elements.Count;
                    h.Ok(sample.Key, sample.Value);
                    int after = h.Revit.Elements.Count;
                    Assert.Equal(after - before, h.Log.Last.ElementCount);
                }
            }
        }

        [Fact]
        public void SplittingIntoSmallCalls_IsCountedTogether_WithinOneTurn()
        {
            // Bước test tổng thể (chủ dự án dặn 09/12/2026): trước đây ngưỡng tính theo từng lần gọi (giới hạn đã biết của giai
            // đoạn 4). Nay cổng cộng dồn trong một lượt: 2 lần x 30 cột thì lần thứ hai bị hỏi, và lời hỏi nói rõ là cộng dồn.
            using (var h = new ToolHarness())
            {
                for (int call = 0; call < 2; call++)
                {
                    string points = string.Join(",", Enumerable.Range(0, 30).Select(i => "{\"x_mm\":" + (i * 1000) + ",\"y_mm\":" + (call * 5000) + "}"));
                    h.Ok(ToolNames.PlaceColumns, "{\"level\":\"Level 1\",\"column_type\":\"300 x 450mm\",\"points\":[" + points + "]}");
                }

                WriteIntent asked = Assert.Single(h.Confirmation.Asked);
                Assert.Equal(30, asked.ElementCount);
                Assert.Equal(30, asked.EarlierInTurn);
                Assert.Contains("cộng dồn", SafetyTexts.Confirmation(asked).Instruction);
                Assert.Contains("do not split the change into smaller calls", ToolErrors.ManyElementsDeclined(60));
                Assert.Contains("do not split the change into smaller calls", ToolErrors.TurnTotalDeclined(30, 30));
            }
        }

        // ----- Con số khách gặp: đổi phải có chủ ý -----

        [Fact]
        public void CustomerFacingNumbers_MatchTheApprovalTable()
        {
            // Bảng "Con số chờ chủ dự án duyệt" (docs/ban-giao/gd4.md, gd4-test.md). Đổi số nào thì sửa cả bảng và test này.
            Assert.Equal(50, SafetyLimits.ConfirmAboveElementCount);
            Assert.Equal(50, SafetyLimits.ConfirmAboveTurnElementCount);
            Assert.Equal(TimeSpan.FromSeconds(60), ToolLimits.BusyTimeout);
            Assert.Equal(TimeSpan.FromMinutes(4), ToolLimits.FinishTimeout);
            Assert.Equal(1024 * 1024, SafetyLimits.LogMaxFileBytes);
            Assert.Equal(10, SafetyLimits.LogMaxFiles);
            Assert.Equal(2000, SafetyLimits.LogMaxArgumentChars);
            Assert.Equal(500, SafetyLimits.LogMaxMessageChars);
            Assert.Equal(TimeSpan.FromSeconds(30), McpLimits.SendTimeout);
        }

        // ----- Thông báo trong khung chat -----

        [Fact]
        public void UnknownOutcome_AfterTheUserPressedStop_IsNotCalledTooSlow()
        {
            var stopped = new CommandLogEntry(DateTimeOffset.Now, ToolNames.DeleteElements, "{}", CommandOutcome.Unknown, 1, ToolErrors.CancelledWhileRunning, TimeSpan.Zero);
            var slow = new CommandLogEntry(DateTimeOffset.Now, ToolNames.DeleteElements, "{}", CommandOutcome.Unknown, 1, ToolErrors.StillRunning(ToolLimits.FinishTimeout), TimeSpan.Zero);
            string stoppedText = SafetyTexts.ChatNotice(stopped)!;
            string slowText = SafetyTexts.ChatNotice(slow)!;
            Assert.DoesNotContain("quá lâu", stoppedText);
            Assert.DoesNotContain("AIchatREVIT sẽ đọc lại", stoppedText);
            Assert.Contains("chưa rõ kết quả", stoppedText);
            Assert.Contains("Đồng ý / Không", stoppedText);
            Assert.Contains("quá lâu", slowText);
        }

        [Fact]
        public async Task StopWhileTheDialogIsOpen_SaysUnknown_AndALateYesIsReported()
        {
            // Người dùng bấm Dừng khi hộp xác nhận đang mở: Claude nhận "chưa rõ kết quả"; người dùng vẫn bấm Có thì lệnh chạy
            // (hộp xác nhận là lời đồng ý), nhật ký ghi "chạy xong muộn" và khung chat báo để người dùng biết, Ctrl+Z được.
            var release = new ManualResetEventSlim();
            var confirmation = new ScriptedConfirmation(_ =>
            {
                release.Wait(TimeSpan.FromSeconds(20));
                return true;
            });
            using (var h = new Rig(revit => new SafetyPolicyGate(confirmation)))
            using (var stop = new CancellationTokenSource())
            {
                FakeElement wall = h.Revit.AddWall(new XY(0, 0), new XY(5000, 0));
                Task<McpToolResult> call = h.Service.CallToolAsync(ToolNames.DeleteElements, JsonParser.Parse("{\"element_ids\":[" + wall.Id + "]}"), stop.Token);
                Assert.True(SpinWait.SpinUntil(() => confirmation.Calls == 1, 10000));
                stop.Cancel();
                McpToolResult result = await call;
                Assert.True(result.IsError);
                Assert.Equal(CommandOutcome.Unknown, h.Log.Last.Outcome);
                Assert.DoesNotContain("quá lâu", SafetyTexts.ChatNotice(h.Log.Last));

                release.Set();
                Assert.True(SpinWait.SpinUntil(() => h.Log.Entries.Count == 2, 10000));
                Assert.Equal(CommandOutcome.FinishedLateSuccess, h.Log.Last.Outcome);
                h.Main.RunAndWait(() => { });
                Assert.Empty(h.Revit.Elements);
                Assert.Equal(1, h.Revit.UndoSteps);
            }
        }

        // ----- Nhật ký lệnh -----

        [Theory]
        [InlineData("\u2028")]
        [InlineData("\u2029")]
        [InlineData("\u0085")]
        [InlineData("\r\n")]
        [InlineData("\u000b")]
        public void Log_LineBreakCharacters_CannotForgeAFakeLine(string lineBreak)
        {
            string fake = lineBreak + "2026-12-09 10:00:00.000 +07:00 | pid 1 | delete_elements | Thành công | 999 phần tử";
            var file = new CommandLogFile(_dir, SensitiveText.Redact);
            // Tên tầng lạ đi vào cả tham số (JSON) lẫn câu lỗi (chữ thường).
            file.Record(Entry(ToolNames.CreateWalls, "{\"level\":\"A" + fake + "\"}", CommandOutcome.Error, null, "level \"A" + fake + "\" not found"));
            string[] lines = SplitLikeAnEditor(File.ReadAllText(file.CurrentPath));
            Assert.Equal(2, lines.Length);
            Assert.StartsWith(CommandLogFile.Header, lines[0]);
            Assert.Contains("| create_walls | Lỗi |", lines[1]);
        }

        [Fact]
        public void Log_InvisibleDirectionMarks_AreRemoved()
        {
            string line = CommandLogFile.Format(Entry(ToolNames.SetParameter, "{\"value\":\"abc\u202Edcba\u2066x\u200Bz\"}", CommandOutcome.Success, 1, "x\u202Ey"), SensitiveText.Redact);
            // So sánh theo mã ký tự (Assert.DoesNotContain so theo văn hoá: ký tự vô hình "khớp" ở mọi chỗ).
            Assert.False(line.IndexOf('\u202E') >= 0, "U+202E");
            Assert.False(line.IndexOf('\u2066') >= 0, "U+2066");
            Assert.False(line.IndexOf('\u200B') >= 0, "U+200B");
        }

        [Theory]
        [InlineData(@"C:\Users\Nguyen Van A\AppData\Local\fam.rfa", "Nguyen Van A")]
        [InlineData(@"{""path"":""C:\\Users\\an.tran\\Desktop\\x.rfa""}", "an.tran")]
        [InlineData(@"D:/Users/hoa/Documents", "hoa")]
        [InlineData("/Users/mac-user/Library", "mac-user")]
        [InlineData("/home/linux_user/x", "linux_user")]
        [InlineData(@"C:\Documents and Settings\cuong\x", "cuong")]
        public void Log_HidesTheAccountNameInPaths(string text, string name)
        {
            string line = CommandLogFile.Format(Entry(ToolNames.PlaceFamilyInstance, text, CommandOutcome.Error, null, "Could not load " + text), SensitiveText.Redact);
            Assert.DoesNotContain(name, line);
            Assert.Contains(CommandLogFile.HiddenUserName, line);
        }

        [Fact]
        public void Log_SecretRightAtTheCut_IsHidden_InArgumentsAndInTheMessage()
        {
            string secret = "sk-ant-api03-" + new string('Z', 40);
            foreach (int shift in new[] { 1, 10, 30, 50 })
            {
                string args = "{\"v\":\"" + new string('.', SafetyLimits.LogMaxArgumentChars - 6 - shift) + secret + "\"}";
                string message = new string('.', SafetyLimits.LogMaxMessageChars - shift) + secret;
                string line = CommandLogFile.Format(Entry(ToolNames.SetParameter, args, CommandOutcome.Error, 1, message), SensitiveText.Redact);
                Assert.DoesNotContain("ZZZZZ", line);
                Assert.DoesNotContain("api03", line);
            }
        }

        [Fact]
        public void Log_HugeArguments_AreCutQuickly_EvenWhenTheyLookLikeKeyNames()
        {
            // Tham số gần 1 MB toàn chữ nối bằng "-" / "_" (dạng dễ làm bộ che chữ chạy rất lâu): dòng nhật ký vẫn ngắn và ghi nhanh,
            // vì ghi nhật ký nằm trên đường trả lời Claude.
            string chain = string.Concat(Enumerable.Repeat("ab-cd_", 160000));
            var watch = Stopwatch.StartNew();
            string line = CommandLogFile.Format(Entry(ToolNames.SetParameter, "{\"value\":\"" + chain + "\"}", CommandOutcome.Success, 1, chain), SensitiveText.Redact);
            watch.Stop();
            Assert.True(line.Length < SafetyLimits.LogMaxArgumentChars + SafetyLimits.LogMaxMessageChars + 400, "dòng dài " + line.Length);
            Assert.Contains("[cắt, dài", line);
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2), "ghi một dòng mất " + watch.Elapsed);
        }

        [Theory]
        [InlineData("ab-cd_")]
        [InlineData("a.")]
        [InlineData("a@")]
        [InlineData("bearer ")]
        [InlineData("x_token-")]
        public void Redactor_StaysFast_OnLongAdversarialText(string unit)
        {
            // Bộ che chữ nhạy cảm (dùng cả cho nhật ký lẫn câu lỗi hiện trong khung chat) không được chạy theo bình phương độ dài.
            // Trước bước test: 12.000 ký tự "ab-cd_…" mất khoảng 0,4 giây, 1 MB mất cả tiếng. Mẫu email chỉ chậm trên
            // .NET Framework 4.8 (bộ regex cũ không có tối ưu của .NET mới): CI Windows chạy test này cả ở net48, mỗi chữ mất
            // hơn 8 phút trước khi sửa.
            //
            // Bước test tổng thể (chập chờn trên CI Windows: "a." mất 5,95 giây một lần, các lần khác 30–430 ms): lần đo đầu
            // trong tiến trình còn gánh việc biên dịch các mẫu regex (RegexOptions.Compiled) và JIT, cộng với ba bản test (net48,
            // net8.0, net10.0) và các lớp test khác chạy song song trên máy CI hai nhân. Nay chạy nóng một lần trên chữ ngắn,
            // và chỉ khi lần đo vượt hạn mà vẫn dưới mức "rõ ràng là chậm theo bình phương" mới đo lại (tối đa ba lần, lấy lần
            // nhanh nhất). Hạn 3 giây không đổi; bản chạy theo bình phương (8 phút) vẫn đỏ ngay lần đầu.
            SensitiveText.Redact(unit + " a" + "@" + "b.cd token=abc " + unit);
            string text = string.Concat(Enumerable.Repeat(unit, 300000 / unit.Length));
            TimeSpan limit = TimeSpan.FromSeconds(3);
            TimeSpan best = TimeSpan.MaxValue;
            for (int attempt = 1; attempt <= 3; attempt++)
            {
                var watch = Stopwatch.StartNew();
                SensitiveText.Redact(text);
                TimeSpan elapsed = watch.Elapsed;
                best = elapsed < best ? elapsed : best;
                if (best < limit || elapsed > TimeSpan.FromTicks(limit.Ticks * 10))
                {
                    break;
                }
            }

            Assert.True(best < limit, unit + ": " + best);
        }

        [Fact]
        public void Redactor_StillHidesCompoundKeyNames()
        {
            // Giới hạn tiền tố 8 đoạn vẫn đủ cho các tên thật.
            foreach (string name in new[] { "ANTHROPIC_AUTH_TOKEN", "access_token", "client_secret", "x-api-key", "my-app-prod-db-password" })
            {
                string redacted = SensitiveText.Redact(name + "=supersecretvalue1");
                Assert.DoesNotContain("supersecretvalue1", redacted);
            }
        }

        [Fact]
        public void Log_ManyRotationsInOneSecond_KeepTheNewestFiles()
        {
            // Xoay nhiều lần trong cùng một giây: tên "commands-<giây>-2.log", "-3"… Trước bước test, xếp theo tên thuần xoá nhầm
            // file mới nhất và giữ file cũ nhất.
            var file = new CommandLogFile(_dir, SensitiveText.Redact, maxFileBytes: 1024, maxFiles: 3);
            for (int i = 0; i < 60; i++)
            {
                file.Record(Entry(ToolNames.ListLevels, "{\"seq\":" + i + ",\"pad\":\"" + new string('p', 300) + "\"}", CommandOutcome.Success, null, null));
            }

            Assert.Null(file.LastError);
            string[] files = Directory.GetFiles(_dir, "commands*.log");
            Assert.Equal(3, files.Length);
            List<int> kept = files.SelectMany(f => File.ReadAllLines(f).Skip(1))
                .Select(l => int.Parse(System.Text.RegularExpressions.Regex.Match(l, @"""seq"":(\d+)").Groups[1].Value))
                .OrderBy(n => n).ToList();
            Assert.Equal(59, kept.Last());
            // Các dòng giữ lại là một đoạn liền tới dòng mới nhất (không có lỗ do xoá nhầm file mới).
            Assert.Equal(Enumerable.Range(kept.First(), kept.Count), kept);
        }

        [Fact]
        public void Log_TwoWritersOnOneFolder_LikeTwoRevits_LoseNoLine()
        {
            var a = new CommandLogFile(_dir, SensitiveText.Redact, maxFileBytes: 4096, maxFiles: 50);
            var b = new CommandLogFile(_dir, SensitiveText.Redact, maxFileBytes: 4096, maxFiles: 50);
            Parallel.For(0, 200, i => (i % 2 == 0 ? a : b).Record(Entry(ToolNames.ListLevels, "{\"n\":" + i + "}", CommandOutcome.Success, null, null)));
            List<string> lines = Directory.GetFiles(_dir, "commands*.log").SelectMany(f => File.ReadAllLines(f).Skip(1)).ToList();
            Assert.Equal(200, lines.Count);
            Assert.All(lines, l => Assert.Matches(@"^\d{4}-\d\d-\d\d .* \| list_levels \| Thành công \| - \| \d+ ms \| tham số: \{""n"":\d+\} \| -$", l));
        }

        [Fact]
        public void Log_FileLockedByAnotherProgram_DoesNotBreakOrHangTheCommand()
        {
            var file = new CommandLogFile(_dir, SensitiveText.Redact);
            file.Record(Entry(ToolNames.ListLevels, "{}", CommandOutcome.Success, null, null));
            using (new FileStream(file.CurrentPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                var watch = Stopwatch.StartNew();
                file.Record(Entry(ToolNames.ListLevels, "{}", CommandOutcome.Success, null, null));
                Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2));
            }

            file.Record(Entry(ToolNames.ListLevels, "{}", CommandOutcome.Success, null, null));
            Assert.True(File.ReadAllLines(file.CurrentPath).Length >= 3);
        }

        [Fact]
        public void Log_NameColumns_CannotEscapeTheLogFolder()
        {
            // Tên file nhật ký cố định; tên lệnh hay tham số không bao giờ thành đường dẫn.
            var file = new CommandLogFile(_dir, SensitiveText.Redact);
            file.Record(Entry("../../evil", "{\"path\":\"..\\\\..\\\\x\"}", CommandOutcome.Success, null, null));
            Assert.Equal(new[] { Path.Combine(_dir, CommandLogFile.CurrentFileName) }, Directory.GetFiles(_dir, "*", SearchOption.AllDirectories));
            Assert.False(Directory.Exists(Path.Combine(_dir, "..", "evil")));
        }

        // ----- Hỗ trợ -----

        private static string[] SplitLikeAnEditor(string text) =>
            text.Split(new[] { "\r\n", "\n", "\r", "\u2028", "\u2029", "\u0085", "\u000b", "\u000c" }, StringSplitOptions.RemoveEmptyEntries);

        private static CommandLogEntry Entry(string tool, string args, CommandOutcome outcome, int? count, string? message) =>
            new CommandLogEntry(DateTimeOffset.Now, tool, args, outcome, count, message, TimeSpan.FromMilliseconds(5));

        private static ToolSpec CustomTool(string name, bool writes, bool destructive, Func<ToolContext, object> body) =>
            new ToolSpec(name, "test", new ObjectSchema(), writes, destructive, args => context =>
            {
                body(context);
                return JsonValue.NewObject();
            });

        /// <summary>Cổng ghi lại lúc được hỏi có Transaction nào đang mở không.</summary>
        private sealed class ProbeGate : ISafetyGate
        {
            private readonly FakeRevit _revit;

            public ProbeGate(FakeRevit revit)
            {
                _revit = revit;
            }

            public int Asked { get; private set; }

            public int AskedInsideTransaction { get; private set; }

            public SafetyDecision Review(WriteIntent intent)
            {
                Asked++;
                if (_revit.InTransaction)
                {
                    AskedInsideTransaction++;
                }

                return SafetyDecision.Allow;
            }
        }

        private sealed class ThrowingGate : ISafetyGate
        {
            public SafetyDecision Review(WriteIntent intent) => throw new InvalidOperationException("cổng hỏng");
        }

        private sealed class ScriptedConfirmation : IUserConfirmation
        {
            private int _calls;

            public ScriptedConfirmation(Func<WriteIntent, bool> answer)
            {
                Answer = answer;
            }

            public Func<WriteIntent, bool> Answer { get; set; }

            public int Calls => Volatile.Read(ref _calls);

            public bool Confirm(WriteIntent intent)
            {
                Interlocked.Increment(ref _calls);
                return Answer(intent);
            }
        }

        /// <summary>Revit giả + luồng chính giả + hàng đợi + ToolService với cổng và danh mục lệnh tuỳ ý.</summary>
        private sealed class Rig : IDisposable
        {
            public Rig(Func<FakeRevit, ISafetyGate> gate, params ToolSpec[] extraTools)
            {
                Main = new FakeMainThread();
                Revit = new FakeRevit { MainThread = Main.Thread };
                Dispatcher = new MainThreadDispatcher<IRevitBackend>(Main, TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(20));
                Main.OnRaise = () => Dispatcher.Drain(Revit);
                Gate = gate(Revit);
                Service = new ToolService(Dispatcher, Gate, ToolCatalog.CreateAll().Concat(extraTools).ToList(), Log);
            }

            public FakeMainThread Main { get; }

            public FakeRevit Revit { get; }

            public MainThreadDispatcher<IRevitBackend> Dispatcher { get; }

            public ISafetyGate Gate { get; }

            public ToolService Service { get; }

            public RecordingCommandLog Log { get; } = new RecordingCommandLog();

            public McpToolResult Call(string tool, string json) =>
                Service.CallToolAsync(tool, JsonParser.Parse(json), CancellationToken.None).GetAwaiter().GetResult();

            public void Dispose()
            {
                Dispatcher.Shutdown();
                Main.Dispose();
            }
        }
    }
}
