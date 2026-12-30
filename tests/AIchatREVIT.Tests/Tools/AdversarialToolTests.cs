using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Bước test giai đoạn 3: tham số ác ý / biên cho 13 lệnh, lỗi tìm được khi rà mã (sửa thông số của loại, hộp xác nhận
    /// xoá không nói số phần tử phụ thuộc, huỷ sau khi Revit đã chạy, thời gian chờ của Claude Code), và các con số khách gặp
    /// phải nằm ở <see cref="ToolLimits"/>.
    /// </summary>
    public class AdversarialToolTests : IDisposable
    {
        private const string Wall = "{\"level\":\"Level 1\",\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":6000,\"y_mm\":0}}]}";
        private readonly ToolHarness _h = new ToolHarness();

        public void Dispose()
        {
            Assert.Empty(_h.Revit.WrongThreadCalls);
            _h.Dispose();
        }

        // ----- set_parameter không được sửa thông số của loại (type) -----

        [Fact]
        public void SetParameter_OnATypeId_IsRefused_AndNothingChanges()
        {
            FakeElement type = _h.Revit.AddTypeElement("Walls", "Basic Wall: Generic - 200mm");
            string error = _h.Fail(ToolNames.SetParameter, "{\"changes\":[{\"element_id\":" + type.Id + ",\"parameter\":\"Width\",\"value\":500}]}");
            Assert.Contains("is a type", error);
            Assert.Contains("Nothing was changed", error);
            Assert.Equal(_h.Revit.Mm(200), (double)type.Params["Width"].Value!, 9);
            Assert.Empty(_h.Revit.Committed);

            // Một thay đổi hợp lệ đi kèm một thay đổi trên loại: không đổi gì cả.
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(5000, 0));
            _h.Fail(ToolNames.SetParameter, "{\"changes\":[{\"element_id\":" + wall.Id + ",\"parameter\":\"Comments\",\"value\":\"ok\"},"
                + "{\"element_id\":" + type.Id + ",\"parameter\":\"Comments\",\"value\":\"x\"}]}");
            Assert.Null(wall.Params["Comments"].Value);
            Assert.Empty(_h.Revit.Committed);
        }

        // ----- delete_elements: hộp xác nhận nói đúng số phần tử sẽ mất -----

        [Fact]
        public void Delete_WallWithDoor_ConfirmationCountsTheDoor()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            _h.Ok(ToolNames.PlaceDoorWindow, "{\"kind\":\"door\",\"type\":\"0915 x 2134mm\",\"openings\":[{\"wall_id\":" + wall.Id + ",\"offset_mm\":1500}]}");
            _h.Confirmation.Answer = false;
            _h.Fail(ToolNames.DeleteElements, "{\"element_ids\":[" + wall.Id + "]}");

            WriteIntent asked = _h.Confirmation.Asked.Single();
            Assert.Contains("1 phần tử phụ thuộc", asked.Summary);
            Assert.Contains("tổng 2", asked.Summary);
            Assert.Equal(2, asked.ElementCount);
            Assert.Equal(2, _h.Revit.Elements.Count);
        }

        [Fact]
        public void Delete_Level_ConfirmationWarnsAboutEverythingOnIt()
        {
            JsonValue created = _h.Ok(ToolNames.CreateLevel, "{\"levels\":[{\"elevation_mm\":8000,\"name\":\"Roof\"}]}");
            long levelId = created["levels"][0]["id"].AsInt64!.Value;
            _h.Ok(ToolNames.CreateWalls, "{\"level\":\"Roof\",\"height_mm\":1000,\"polyline\":{\"closed\":true,\"points\":["
                + "{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":5000,\"y_mm\":0},{\"x_mm\":5000,\"y_mm\":5000},{\"x_mm\":0,\"y_mm\":5000}]}}");

            _h.Confirmation.Answer = false;
            Assert.Equal(ToolErrors.DeleteDeclined, _h.Fail(ToolNames.DeleteElements, "{\"element_ids\":[" + levelId + "]}"));
            WriteIntent asked = _h.Confirmation.Asked.Single();
            Assert.Contains("4 phần tử phụ thuộc", asked.Summary);
            Assert.Equal(5, asked.ElementCount);
            Assert.Equal(5, _h.Revit.Elements.Count);
            Assert.Equal(3, _h.Revit.Levels.Count);

            _h.Confirmation.Answer = true;
            JsonValue deleted = _h.Ok(ToolNames.DeleteElements, "{\"element_ids\":[" + levelId + "]}");
            Assert.Equal(5, deleted["deleted_total"].AsInt64);
            Assert.Empty(_h.Revit.Elements);
        }

        [Fact]
        public void Delete_Type_ConfirmationSaysEveryElementOfTheTypeGoes()
        {
            FakeElement type = _h.Revit.AddTypeElement("Walls", "Basic Wall: Generic - 200mm");
            for (int i = 0; i < 3; i++)
            {
                _h.Revit.AddWall(new XY(0, i * 1000), new XY(4000, i * 1000)).TypeId = type.Id;
            }

            _h.Confirmation.Answer = false;
            _h.Fail(ToolNames.DeleteElements, "{\"element_ids\":[" + type.Id + "]}");
            WriteIntent asked = _h.Confirmation.Asked.Single();
            Assert.Contains("3 phần tử phụ thuộc", asked.Summary);
            Assert.Contains(asked.Details, d => d.Contains("(loại)"));
            Assert.Contains(asked.Details, d => d.Contains("mọi phần tử đang dùng loại đó"));
            Assert.Equal(4, _h.Revit.Elements.Count);
        }

        [Fact]
        public void Delete_ElementAndItsDependent_DoesNotCountTwice()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            JsonValue door = _h.Ok(ToolNames.PlaceDoorWindow, "{\"kind\":\"door\",\"type\":\"0915 x 2134mm\",\"openings\":[{\"wall_id\":" + wall.Id + ",\"offset_mm\":1500}]}");
            long doorId = door["doors"][0]["id"].AsInt64!.Value;
            _h.Ok(ToolNames.DeleteElements, "{\"element_ids\":[" + wall.Id + "," + doorId + "]}");
            WriteIntent asked = _h.Confirmation.Asked.Single();
            Assert.Equal("AIchatREVIT muốn xoá 2 phần tử khỏi mô hình.", asked.Summary);
            Assert.Equal(2, asked.ElementCount);
        }

        [Fact]
        public void Delete_ResultForClaude_IsEnglish_DialogIsVietnamese()
        {
            FakeElement type = _h.Revit.AddTypeElement("Walls", "Basic Wall: X");
            JsonValue result = _h.Ok(ToolNames.DeleteElements, "{\"element_ids\":[" + type.Id + "]}");
            Assert.Equal("Walls (type): 1", result["deleted"][0].AsString);
            Assert.Contains("Walls (loại): 1", _h.Confirmation.Asked.Single().Details);
        }

        // ----- tham số ác ý / biên -----

        [Theory]
        [InlineData("1e400")]
        [InlineData("-1e400")]
        [InlineData("1e308")]
        [InlineData("\"NaN\"")]
        [InlineData("\"Infinity\"")]
        [InlineData("null")]
        [InlineData("true")]
        [InlineData("[0]")]
        public void Coordinates_ThatAreNotFiniteNumbers_AreRefusedBeforeRevit(string x)
        {
            string error = _h.Fail(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"segments\":[{\"start\":{\"x_mm\":" + x + ",\"y_mm\":0},\"end\":{\"x_mm\":6000,\"y_mm\":0}}]}");
            Assert.StartsWith("Invalid arguments:", error);
            Assert.Contains("segments[0].start.x_mm", error);
            Assert.Equal(0, _h.Revit.Reads);
        }

        [Theory]
        [InlineData("{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":0,\"y_mm\":0}}")]
        [InlineData("{\"start\":{\"x_mm\":5,\"y_mm\":5},\"end\":{\"x_mm\":9,\"y_mm\":5}}")]
        public void ZeroOrTinyWall_IsRefused_WithThePath(string segment)
        {
            string error = _h.Fail(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"segments\":[" + segment + "]}");
            Assert.Contains("segments[0]", error);
            Assert.Contains("shorter than", error);
            Assert.Equal(0, _h.Revit.Reads);
        }

        [Fact]
        public void Polyline_WithRepeatedPoint_IsRefused()
        {
            string error = _h.Fail(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"polyline\":{\"points\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":3000,\"y_mm\":0}]}}");
            Assert.Contains("polyline.points[0→1]", error);
            Assert.Empty(_h.Revit.Committed);
        }

        [Theory]
        [InlineData("Level\n2")]
        [InlineData("Lv[1]")]
        [InlineData("a:b")]
        [InlineData("   ")]
        public void LevelAndGridNames_WithCharactersRevitRefuses_AreRefused(string name)
        {
            string quoted = JsonValue.From(name).ToJson();
            _h.Fail(ToolNames.CreateLevel, "{\"levels\":[{\"elevation_mm\":9000,\"name\":" + quoted + "}]}");
            _h.Fail(ToolNames.CreateGrids, "{\"lines\":[{\"name\":" + quoted + ",\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":0,\"y_mm\":9000}}]}");
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void CaseOnlyDifferentNames_CountAsDuplicates()
        {
            Assert.Contains("already exists", _h.Fail(ToolNames.CreateLevel, "{\"levels\":[{\"elevation_mm\":9000,\"name\":\"LEVEL 1\"}]}"));
            Assert.Contains("used twice", _h.Fail(ToolNames.CreateGrids, "{\"lines\":[{\"name\":\"a\",\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":0,\"y_mm\":9000}},"
                + "{\"name\":\"A\",\"start\":{\"x_mm\":1000,\"y_mm\":0},\"end\":{\"x_mm\":1000,\"y_mm\":9000}}]}"));
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void Opening_InAMissingOrNonWallHost_RollsBackEverything()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            int before = _h.Revit.Elements.Count;
            string missing = _h.Fail(ToolNames.PlaceDoorWindow, "{\"kind\":\"door\",\"type\":\"0915 x 2134mm\",\"openings\":["
                + "{\"wall_id\":" + wall.Id + ",\"offset_mm\":1500},{\"wall_id\":987654,\"offset_mm\":500}]}");
            Assert.Contains("987654", missing);
            Assert.Equal(before, _h.Revit.Elements.Count);
            Assert.Equal(new[] { "AIchatREVIT: place_door_window" }, _h.Revit.RolledBack);

            JsonValue grid = _h.Ok(ToolNames.CreateGrids, "{\"lines\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":0,\"y_mm\":9000}}]}");
            long gridId = grid["grids"][0]["id"].AsInt64!.Value;
            Assert.Contains("not a wall", _h.Fail(ToolNames.PlaceDoorWindow, "{\"kind\":\"window\",\"type\":\"0915 x 1220mm\",\"openings\":[{\"wall_id\":" + gridId + ",\"offset_mm\":500}]}"));
            Assert.Equal(before + 1, _h.Revit.Elements.Count);
        }

        [Fact]
        public void Opening_BeyondTheEndOfTheWall_IsRefused()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(3000, 0));
            Assert.Contains("beyond the end", _h.Fail(ToolNames.PlaceDoorWindow, "{\"kind\":\"door\",\"type\":\"0915 x 2134mm\",\"openings\":[{\"wall_id\":" + wall.Id + ",\"offset_mm\":3500}]}"));
            Assert.Single(_h.Revit.Elements);
        }

        [Fact]
        public void SetParameter_UnknownElementOrParameter_SaysWhatExists()
        {
            Assert.Contains("does not exist", _h.Fail(ToolNames.SetParameter, "{\"changes\":[{\"element_id\":424242,\"parameter\":\"Comments\",\"value\":\"x\"}]}"));
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(5000, 0));
            string error = _h.Fail(ToolNames.SetParameter, "{\"changes\":[{\"element_id\":" + wall.Id + ",\"parameter\":\"Colour\",\"value\":\"red\"}]}");
            Assert.Contains("Comments", error);
            Assert.Contains("Unconnected Height", error);
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void SetParameter_WrongValueKinds_AreRefused_BeforeAnyWrite()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(5000, 0));
            string id = wall.Id.ToString(CultureInfo.InvariantCulture);
            Assert.Contains("millimetres", _h.Fail(ToolNames.SetParameter, "{\"changes\":[{\"element_id\":" + id + ",\"parameter\":\"Unconnected Height\",\"value\":\"3 m\"}]}"));
            Assert.Contains("longer than", _h.Fail(ToolNames.SetParameter, "{\"changes\":[{\"element_id\":" + id + ",\"parameter\":\"Comments\",\"value\":\"" + new string('x', ToolLimits.MaxTextValueLength + 1) + "\"}]}"));
            Assert.Contains("expected a number, a string or a boolean", _h.Fail(ToolNames.SetParameter, "{\"changes\":[{\"element_id\":" + id + ",\"parameter\":\"Comments\",\"value\":{\"x\":1}}]}"));
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void ErrorsForClaude_AreSentences_NotStackTraces()
        {
            _h.Revit.FailAtWrite = 1;
            _h.Revit.FailWithUnexpected = true;
            string error = _h.Fail(ToolNames.CreateWalls, Wall);
            Assert.Contains("rolled back", error);
            Assert.DoesNotContain("   at ", error);
            Assert.DoesNotContain(".cs:line", error);
            Assert.DoesNotContain("Exception", error);
        }

        [Fact]
        public void NoToolAcceptsCodePathsOrClassNames()
        {
            // Không lệnh nào có tham số nhận mã, đường dẫn file, tên lớp hay biểu thức để chạy.
            var suspicious = new Regex(@"(?i)(script|code|python|csharp|macro|expression|eval|path|file|assembly|class|command|dll|url)");
            foreach (McpToolDefinition tool in _h.Service.ListTools())
            {
                foreach (string key in PropertyNames(tool.InputSchema))
                {
                    Assert.False(suspicious.IsMatch(key), tool.Name + "." + key);
                }
            }
        }

        // ----- bận, huỷ, tắt -----

        [Fact]
        public async Task TwoCommandsWhileBusy_BothCancelled_AndTheNextOneRunsNormally()
        {
            // Hạn nhận 3 giây: lệnh list_levels ở cuối phải được Revit giả nhận TRONG hạn này, máy CI bận có lúc chậm hơn 300 ms.
            using (var h = new ToolHarness(startTimeout: TimeSpan.FromSeconds(3)))
            {
                h.Main.Busy = true;
                Task<McpToolResult> a = h.Service.CallToolAsync(ToolNames.CreateLevel, JsonParser.Parse("{\"levels\":[{\"elevation_mm\":8000}]}"), CancellationToken.None);
                Task<McpToolResult> b = h.Service.CallToolAsync(ToolNames.CreateWalls, JsonParser.Parse(Wall), CancellationToken.None);
                Assert.Contains("Revit is busy", (await a).Text);
                Assert.Contains("Revit is busy", (await b).Text);

                h.Main.Busy = false;
                h.Ok(ToolNames.ListLevels, "{}");
                Assert.Empty(h.Revit.Committed);
                Assert.Empty(h.Revit.Elements);
                Assert.Equal(0, h.Dispatcher.PendingCount);
                Assert.Empty(h.Revit.WrongThreadCalls);
            }
        }

        [Fact]
        public async Task CancelledAfterRevitStarted_SaysOutcomeUnknown_NotNothingChanged()
        {
            var signal = new ManualSignal();
            // Hạn chạy (300 giây) phải dài hơn hạn chặn treo của việc giả bên dưới (60 giây): ngắn hơn thì dispatcher bỏ qua lệnh
            // huỷ vẫn ném OutcomeUnknownException khi hết hạn chạy, và test đạt oan.
            var dispatcher = new MainThreadDispatcher<int>(signal, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(300));
            using (var cancel = new CancellationTokenSource())
            using (var release = new ManualResetEventSlim())
            {
                var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                Task<int> call = dispatcher.InvokeAsync(ctx =>
                {
                    started.TrySetResult(true);
                    // vd hộp xác nhận xoá đang mở. Test tự thả sau khi kiểm. Nếu dispatcher không nghe lệnh huỷ, việc tự xong sau 60
                    // giây, bên chờ nhận kết quả thay vì "chưa rõ kết quả" và test đỏ. 60 giây (không ngắn hơn) để nhóm luồng nghẽn
                    // vài giây không làm việc tự xong trước khi bên chờ kịp thấy lệnh huỷ.
                    release.Wait(TimeSpan.FromSeconds(60));
                    return 1;
                }, cancel.Token);
                SpinWait.SpinUntil(() => dispatcher.PendingCount == 1, 5000);
                // Luồng chính giả là một luồng riêng (LongRunning), và test chờ nó mà không giữ luồng của nhóm: bộ test chạy song song có
                // lúc làm nghẽn nhóm luồng quá 5 giây, khi đó Task.Run chưa kịp chạy Drain (CI 22/12/2026).
                Task drain = Task.Factory.StartNew(() => dispatcher.Drain(0), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                Assert.True(await Task.WhenAny(started.Task, Task.Delay(TimeSpan.FromSeconds(30))) == started.Task, "việc chưa được chạy");

                cancel.Cancel();
                ToolException error = await Assert.ThrowsAsync<OutcomeUnknownException>(() => call);
                Assert.Equal(ToolErrors.CancelledWhileRunning, error.Message);
                Assert.DoesNotContain("nothing was changed", error.Message, StringComparison.OrdinalIgnoreCase);
                release.Set();
                await drain;
            }
        }

        [Fact]
        public async Task CommandArrivingWhileShuttingDown_IsRefused_AndNeverRuns()
        {
            var dispatcher = new MainThreadDispatcher<int>(new ManualSignal(), TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30));
            int ran = 0;
            Task<int> pending = dispatcher.InvokeAsync(ctx => Interlocked.Increment(ref ran), CancellationToken.None);
            SpinWait.SpinUntil(() => dispatcher.PendingCount == 1, 5000);
            dispatcher.Shutdown();
            Assert.Equal(ToolErrors.Closing, (await Assert.ThrowsAsync<ToolException>(() => pending)).Message);
            Assert.Equal(ToolErrors.Closing, (await Assert.ThrowsAsync<ToolException>(() => dispatcher.InvokeAsync(ctx => Interlocked.Increment(ref ran), CancellationToken.None))).Message);
            Assert.Equal(0, dispatcher.Drain(0));
            Assert.Equal(0, ran);
        }

        // ----- con số -----

        [Fact]
        public void ClaudeCodeWaitsLongerThanTheAddinCanTake()
        {
            // Lệnh chờ Revit gần hết BusyTimeout rồi chạy gần hết FinishTimeout: add-in vẫn phải trả lời trước khi Claude Code bỏ
            // cuộc, để Claude nhận câu báo rõ ràng.
            Assert.True(ToolLimits.BusyTimeout + ToolLimits.FinishTimeout + ToolLimits.ClaudeTimeoutMargin <= ToolLimits.ClaudeToolTimeout);
            Assert.True(ToolLimits.ClaudeTimeoutMargin >= TimeSpan.FromSeconds(10));
            string json = McpClientConfigFile.BuildJson("http://127.0.0.1:1/mcp", McpToken.Generate(), ToolLimits.ClaudeToolTimeout);
            Assert.Equal((long)ToolLimits.ClaudeToolTimeout.TotalMilliseconds, JsonParser.Parse(json)["mcpServers"]["aichatrevit"]["timeout"].AsInt64);
        }

        [Fact]
        public void SchemaNumbers_ComeFromToolLimits()
        {
            JsonValue grids = Schema(ToolNames.CreateGrids)["properties"]["rectangular"]["properties"];
            Assert.Equal(ToolLimits.MaxGridOverhangMm, grids["overhang_mm"]["maximum"].AsDouble);
            Assert.Equal(ToolLimits.MaxGridFirstNumber, grids["first_number"]["maximum"].AsDouble);
            Assert.Equal(ToolLimits.MaxGridLetterLength, grids["first_letter"]["maxLength"].AsInt64);
            Assert.Equal(ToolLimits.MaxRotationDeg, Schema(ToolNames.PlaceColumns)["properties"]["points"]["items"]["properties"]["rotation_deg"]["maximum"].AsDouble);
            Assert.Equal(ToolLimits.MaxFilterLength, Schema(ToolNames.ListTypes)["properties"]["name_contains"]["maxLength"].AsInt64);
            Assert.Equal(ToolLimits.MaxNameLength, Schema(ToolNames.CreateWalls)["properties"]["level"]["maxLength"].AsInt64);
        }

        [Fact]
        public void ToolCore_HasNoCustomerNumbersOutsideToolLimits()
        {
            // Số trong khai báo schema chỉ được là 0–3 (số phần tử tối thiểu); mọi giới hạn khác lấy từ ToolLimits.
            // Đợt nâng cấp N0: ToolLimits chia file (ToolLimits.cs và ToolLimits.Nc<N>.cs), lệnh mới nằm ở thư mục Groups/: quét mọi
            // thư mục con, bỏ mọi file ToolLimits*.cs (test ToolLimitFiles_DeclareOnlyNumberClasses giữ các file đó chỉ chứa số).
            var literal = new Regex(@"(?<![\w.])\d+(\.\d+)?(?![\w.])");
            string folder = RepoLayout.PathOf("src", "AIchatREVIT.Tools.Core");
            string sep = Path.DirectorySeparatorChar.ToString();
            List<string> files = Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Contains(sep + "obj" + sep) && !f.Contains(sep + "bin" + sep))
                .Where(f => !IsToolLimitsFile(f))
                .ToList();
            Assert.Contains(files, f => f.EndsWith(sep + "DrawTools.cs", StringComparison.Ordinal));
            Assert.Contains(files, f => f.EndsWith(sep + "Groups" + sep + "CoreTools.cs", StringComparison.Ordinal));
            foreach (string file in files)
            {
                foreach (string line in File.ReadAllLines(file).Where(l => Regex.IsMatch(l, @"new (Number|String|Array|Boolean)Schema\(")))
                {
                    string code = Regex.Replace(line, "\"(\\\\.|[^\"\\\\])*\"", "\"\"");
                    foreach (Match match in literal.Matches(code))
                    {
                        Assert.True(double.Parse(match.Value, CultureInfo.InvariantCulture) <= 3, Path.GetFileName(file) + ": " + line.Trim());
                    }
                }

                // Bước test N0: đọc thêm trọn lời gọi "new XxxSchema(…)" khi tham số xuống dòng (vòng trên chỉ đọc dòng có chữ
                // "new XxxSchema(", nên số ở dòng tiếp theo lọt qua: cấy lỗi M05 trong docs/ban-giao/nc0-test.md).
                string text = string.Join("\n", File.ReadAllLines(file).Select(l => l.TrimStart().StartsWith("//", StringComparison.Ordinal) ? string.Empty : l));
                text = Regex.Replace(text, "\"(\\\\.|[^\"\\\\])*\"", "\"\"");
                text = Regex.Replace(Regex.Replace(text, @"'(\\.|[^'\\\n])'", "' '"), @"//[^\n]*", string.Empty);
                foreach (Match call in Regex.Matches(text, @"new (Number|String|Array|Boolean)Schema\("))
                {
                    string code = SchemaCallArguments(text, call.Index + call.Length);
                    foreach (Match match in literal.Matches(code))
                    {
                        Assert.True(double.Parse(match.Value, CultureInfo.InvariantCulture) <= 3,
                            Path.GetFileName(file) + ": " + Regex.Replace(call.Value + code + ")", @"\s+", " "));
                    }
                }
            }
        }

        /// <summary>Tham số của lời gọi bắt đầu ngay sau dấu "(" ở <paramref name="start"/> (chuỗi trong mã đã làm rỗng).</summary>
        private static string SchemaCallArguments(string text, int start)
        {
            int depth = 1;
            for (int i = start; i < text.Length; i++)
            {
                if (text[i] == '(')
                {
                    depth++;
                }
                else if (text[i] == ')' && --depth == 0)
                {
                    return text.Substring(start, i - start);
                }
            }

            throw new InvalidOperationException("Không tìm thấy dấu đóng ngoặc của lời gọi schema.");
        }

        [Fact]
        public void ToolLimitFiles_DeclareOnlyNumberClasses()
        {
            // Đợt nâng cấp N0: file ToolLimits*.cs được miễn kiểm số ở trên, nên chỉ được chứa các lớp số (ToolLimits, ToolDefaults,
            // và SafetyLimits ở file gốc), không chứa lệnh hay mã khác.
            string folder = RepoLayout.PathOf("src", "AIchatREVIT.Tools.Core");
            List<string> limitFiles = Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories).Where(IsToolLimitsFile).ToList();
            Assert.Contains(limitFiles, f => Path.GetFileName(f) == "ToolLimits.cs");
            var declaration = new Regex(@"\b(class|struct|interface|enum|record|delegate)\s+(\w+)");
            foreach (string file in limitFiles)
            {
                string code = string.Join("\n", File.ReadAllLines(file).Select(l => l.TrimStart().StartsWith("//", StringComparison.Ordinal) ? string.Empty : l));
                string[] allowed = Path.GetFileName(file) == "ToolLimits.cs" ? new[] { "ToolLimits", "ToolDefaults", "SafetyLimits" } : new[] { "ToolLimits", "ToolDefaults" };
                foreach (Match match in declaration.Matches(code))
                {
                    Assert.True(match.Groups[1].Value == "class" && allowed.Contains(match.Groups[2].Value), Path.GetFileName(file) + ": " + match.Value);
                }

                if (Path.GetFileName(file) != "ToolLimits.cs")
                {
                    Assert.DoesNotContain("Schema(", code);
                    Assert.Matches(@"public\s+static\s+partial\s+class\s+(ToolLimits|ToolDefaults)\b", code);
                }
            }
        }

        private static bool IsToolLimitsFile(string path) => Regex.IsMatch(Path.GetFileName(path), @"^ToolLimits(\.[A-Za-z0-9]+)*\.cs$");

        private JsonValue Schema(string tool) => _h.Service.ListTools().Single(t => t.Name == tool).InputSchema;

        private static IEnumerable<string> PropertyNames(JsonValue schema)
        {
            foreach (KeyValuePair<string, JsonValue> property in schema["properties"].Properties)
            {
                yield return property.Key;
                foreach (string inner in PropertyNames(property.Value))
                {
                    yield return inner;
                }

                foreach (string inner in PropertyNames(property.Value["items"]))
                {
                    yield return inner;
                }
            }
        }

        private sealed class ManualSignal : IMainThreadSignal
        {
            public void Raise()
            {
            }
        }
    }
}
