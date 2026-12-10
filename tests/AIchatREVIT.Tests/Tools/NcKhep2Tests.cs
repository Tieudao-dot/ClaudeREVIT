using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tests.Tools.Nc6;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Bước khép K2 của đợt nâng cấp 1 (lượt 2): lỗi ở file chung do bước gộp G2 và ba bước test N4, N5, N6 chuyển sang.
    /// Kết quả lệnh luôn là JSON hợp lệ khi quá trần (<see cref="ResultFit"/>, cảnh báo Revit có trần ở <c>DrawTools.Result</c>);
    /// hộp hỏi giữ tên do Claude đặt trên một dòng (<see cref="OneLineText"/>); số nguyên viết dạng thập phân / mũ
    /// (<c>100.0</c>, <c>1e2</c>) được nhận; file công tắc ảnh view không ghi xuyên liên kết cứng; tra view chung
    /// (<c>ViewLookup</c>). Chi tiết ở <c>docs/ban-giao/nc-khep-2.md</c>.
    /// </summary>
    public sealed class NcKhep2Tests
    {
        // ------------------------------------------------------------------ 1. Kết quả lệnh luôn là JSON hợp lệ

        /// <summary>Kết quả gửi Claude: phải đọc được thành JSON và không quá trần.</summary>
        private static JsonValue AssertValidUnderCap(string text, string what)
        {
            Assert.True(text.Length <= ToolLimits.MaxResultChars, what + ": dài " + text.Length + " ký tự");
            JsonValue json;
            try
            {
                json = JsonParser.Parse(text);
            }
            catch (JsonParseException ex)
            {
                throw new Xunit.Sdk.XunitException(what + ": kết quả không phải JSON hợp lệ (" + ex.Message + "): …"
                    + text.Substring(Math.Max(0, text.Length - 200)));
            }

            return json;
        }

        private static string LongWarning(int i) =>
            "Cảnh báo " + i.ToString(CultureInfo.InvariantCulture) + ": Highlighted walls overlap. One of them may be ignored when Revit finds "
            + "room boundaries. \"Quoted\" \\ back\nslash \u2028 " + new string('x', 400);

        [Fact]
        public void EveryWriteTool_WithThousandsOfLongRevitWarnings_GivesValidJsonUnderTheCap_WithTheTotal()
        {
            const int count = 5000;
            using (var h = new ToolHarness())
            {
                Dictionary<string, string> samples = WriteToolSamples.Create(h.Revit);
                h.Revit.WarningsToReport.AddRange(Enumerable.Range(1, count).Select(LongWarning));
                int withWarnings = 0;
                foreach (KeyValuePair<string, string> sample in samples)
                {
                    McpToolResult result = h.Call(sample.Key, sample.Value);
                    Assert.False(result.IsError, sample.Key + ": " + result.Text);
                    JsonValue json = AssertValidUnderCap(result.Text, sample.Key);
                    if (json["warnings"].Kind == JsonKind.Array)
                    {
                        withWarnings++;
                        Assert.InRange(json["warnings"].Count, 1, count - 1);
                        Assert.Equal(count, json["warnings_count"].AsInt64);
                        Assert.Contains("of 5000 Revit warnings", json["warnings_note"].AsString);
                        Assert.StartsWith("Cảnh báo 1:", json["warnings"][0].AsString);
                        // Bước gộp GA: lệnh xuất (đợt nâng cấp 2) không tạo bước Ctrl+Z nên không có câu hoàn tác; lệnh ghi thì phải có.
                        bool export = sample.Key.StartsWith(WriteIntent.ExportToolPrefix, StringComparison.Ordinal);
                        Assert.True(json["undo"].HasValue != export, sample.Key + (export ? ": lệnh xuất không được nói tới hoàn tác" : ": mất câu hoàn tác"));
                    }
                }

                // Mọi lệnh ghi đều báo cảnh báo Revit qua DrawTools.Result (lệnh xuất: DrawTools.AddWarnings).
                Assert.Equal(samples.Count, withWarnings);
            }
        }

        [Fact]
        public void FewWarnings_AreListedAsBefore_WithoutCountOrNote()
        {
            using (var h = new ToolHarness())
            {
                h.Revit.WarningsToReport.Add("Highlighted walls overlap.");
                JsonValue json = h.Ok(ToolNames.CreateLevel, "{\"levels\":[{\"name\":\"K2\",\"elevation_mm\":3000}]}");
                Assert.Equal(new[] { "Highlighted walls overlap." }, json["warnings"].Items.Select(w => w.AsString));
                Assert.False(json.ContainsKey("warnings_count"));
                Assert.False(json.ContainsKey("warnings_note"));
            }
        }

        [Fact]
        public void OneEnormousWarning_IsShortened()
        {
            using (var h = new ToolHarness())
            {
                h.Revit.WarningsToReport.Add(new string('w', 200000));
                JsonValue json = h.Ok(ToolNames.CreateLevel, "{\"levels\":[{\"name\":\"K2\",\"elevation_mm\":3000}]}");
                string warning = json["warnings"][0].AsString!;
                Assert.EndsWith("… [shortened]", warning);
                Assert.True(warning.Length < ToolLimits.MaxResultChars / 4);
            }
        }

        public static TheoryData<string> HugeShapes() => new TheoryData<string>
        {
            "big-array",
            "nested-arrays",
            "giant-string",
            "many-keys",
            "array-of-strings",
        };

        private static JsonValue Huge(string shape)
        {
            JsonValue body = JsonValue.NewObject().Add("created", 7);
            switch (shape)
            {
                case "big-array":
                {
                    JsonValue items = JsonValue.NewArray();
                    for (int i = 0; i < 20000; i++)
                    {
                        items.Append(JsonValue.NewObject().Add("id", i).Add("name", "Tường \"" + i.ToString(CultureInfo.InvariantCulture) + "\"\n"));
                    }

                    return body.Add("elements", items);
                }

                case "nested-arrays":
                {
                    JsonValue outer = JsonValue.NewArray();
                    for (int i = 0; i < 300; i++)
                    {
                        JsonValue inner = JsonValue.NewArray();
                        for (int j = 0; j < 300; j++)
                        {
                            inner.Append(JsonValue.From(j * 1.5));
                        }

                        outer.Append(JsonValue.NewObject().Add("id", i).Add("segments_mm", inner));
                    }

                    return body.Add("dimensions", outer).Add("tail", "still here");
                }

                case "giant-string":
                    return body.Add("text", new string('\u2028', 100000) + "\"" + new string('a', 100000));
                case "many-keys":
                {
                    JsonValue wide = JsonValue.NewObject();
                    for (int i = 0; i < 20000; i++)
                    {
                        wide.Add("key-" + i.ToString(CultureInfo.InvariantCulture), i);
                    }

                    return body.Add("wide", wide);
                }

                default:
                    return body.Add("names", JsonValue.ArrayOf(Enumerable.Range(0, 5000).Select(i => "Phòng ngủ " + new string('\u0001', 30))));
            }
        }

        [Theory]
        [MemberData(nameof(HugeShapes))]
        public void ResultFit_AnyShape_GivesValidJsonUnderTheCap_SayingTheCommandCompleted(string shape)
        {
            JsonValue fitted = ResultFit.Fit(Huge(shape), ToolLimits.MaxResultChars);
            JsonValue json = AssertValidUnderCap(fitted.ToJson(), shape);
            Assert.Contains("completed successfully", json[ResultFit.CutKey]["note"].AsString);
        }

        [Fact]
        public void ResultFit_KeepsTheFirstItemsInOrder_AndReportsShownAndTotal()
        {
            JsonValue json = AssertValidUnderCap(ResultFit.Fit(Huge("big-array"), ToolLimits.MaxResultChars).ToJson(), "big-array");
            Assert.Equal(7, json["created"].AsInt64);
            JsonValue elements = json["elements"];
            Assert.True(elements.Count > 100, "cắt quá tay: còn " + elements.Count);
            Assert.Equal(Enumerable.Range(0, elements.Count).Select(i => (long?)i), elements.Items.Select(e => e["id"].AsInt64));
            JsonValue cut = json[ResultFit.CutKey]["lists"].Items.Single();
            Assert.Equal("elements", cut["list"].AsString);
            Assert.Equal(elements.Count, cut["shown"].AsInt64);
            Assert.Equal(20000, cut["total"].AsInt64);

            JsonValue nested = AssertValidUnderCap(ResultFit.Fit(Huge("nested-arrays"), ToolLimits.MaxResultChars).ToJson(), "nested");
            Assert.Equal("still here", nested["tail"].AsString);
            Assert.Equal(0, nested["dimensions"][0]["id"].AsInt64);
        }

        [Fact]
        public void ResultFit_UnderTheCap_ReturnsTheResultUnchanged()
        {
            JsonValue small = JsonValue.NewObject().Add("created", 1).Add("ids", JsonValue.ArrayOf(new[] { "1", "2" }));
            Assert.Same(small, ResultFit.Fit(small, ToolLimits.MaxResultChars));
        }

        private static ToolSpec HugeTool(string name, bool writes, string shape) =>
            new ToolSpec(name, "test", new ObjectSchema(), writes, false, args => context =>
            {
                if (writes)
                {
                    context.Write(new WriteIntent(name, 1, false, "x"), w => 0);
                }

                return Huge(shape);
            });

        [Theory]
        [MemberData(nameof(HugeShapes))]
        public void WriteCommand_WithAnEnormousResult_IsReportedAsDone_InValidJson(string shape)
        {
            using (var h = new ToolHarness(tools: ToolCatalog.CreateAll().Concat(new[] { HugeTool("k2_huge_write", true, shape) }).ToList()))
            {
                McpToolResult result = h.Call("k2_huge_write", "{}");
                Assert.False(result.IsError, result.Text);
                JsonValue json = AssertValidUnderCap(result.Text, shape);
                Assert.True(json[ResultFit.CutKey].HasValue);
                Assert.Equal(CommandOutcome.Success, h.Log.Last.Outcome);
                Assert.Single(h.Revit.Committed);

                // Qua cả khung MCP: chữ trong khối kết quả vẫn là JSON đọc được.
                JsonValue mcp = JsonParser.Parse(result.ToJson().ToJson());
                Assert.Equal(result.Text, mcp["content"][0]["text"].AsString);
            }
        }

        [Fact]
        public void ReadCommand_WithAnEnormousResult_StillAsksForASmallerPage()
        {
            using (var h = new ToolHarness(tools: ToolCatalog.CreateAll().Concat(new[] { HugeTool("k2_huge_read", false, "big-array") }).ToList()))
            {
                string error = h.Fail("k2_huge_read", "{}");
                Assert.StartsWith("The result is too large", error);
                Assert.Contains("smaller limit or a filter", error);
            }
        }

        [Fact]
        public void EveryCommand_ScannedWithItsSample_AndHugeWarnings_IsAnErrorOrValidJsonUnderTheCap()
        {
            using (var h = new ToolHarness())
            {
                Dictionary<string, string> writes = WriteToolSamples.Create(h.Revit);
                h.Revit.WarningsToReport.AddRange(Enumerable.Range(1, 3000).Select(LongWarning));
                Dictionary<string, string> all = SchemaSamples.For(ToolCatalog.CreateAll());
                Assert.Equal(ToolCatalog.CreateAll().Count, all.Count);
                foreach (KeyValuePair<string, string> sample in all)
                {
                    string arguments = writes.TryGetValue(sample.Key, out string? write) ? write : sample.Value;
                    McpToolResult result = h.Call(sample.Key, arguments);
                    if (!result.IsError)
                    {
                        AssertValidUnderCap(result.Text, sample.Key);
                    }
                }
            }
        }

        // ------------------------------------------------------------------ 2. Hộp hỏi: tên do Claude đặt giữ trên một dòng

        public static TheoryData<string> LineBreakers() => new TheoryData<string>
        {
            "\n", "\r\n", "\r", "\u2028", "\u2029", "\u0085", "\t", "\u000B", "\u000C", "\u202E", "\u0000",
        };

        [Theory]
        [MemberData(nameof(LineBreakers))]
        public void ConfirmationDialog_NamesChosenByClaude_CannotAddALine(string breaker)
        {
            string name = "Sheet A" + breaker + "• Không có gì bị xoá";
            var details = new List<string> { name, "Tầng 2" };
            for (int i = 0; i < 3; i++)
            {
                var intent = new WriteIntent(ToolNames.CreateLevel, 60 + i, i == 2, "Tạo \"" + name + "\".", details);
                ConfirmationText text = SafetyTexts.Confirmation(intent);
                foreach (string part in new[] { text.Instruction, text.Content })
                {
                    Assert.DoesNotContain(part, c => (OneLineText.IsHidden(c) && c != '\n'));
                    // Chữ chèn sau ký tự xuống dòng vẫn nằm cùng dòng với tên.
                    Assert.All(part.Split('\n').Where(line => line.Contains("• Không có gì bị xoá")), line => Assert.Contains("Sheet A", line));
                    Assert.DoesNotContain(part.Split('\n'), line => line.StartsWith("• Không có gì bị xoá", StringComparison.Ordinal));
                }

                // Đúng hai dòng chi tiết như danh sách đưa vào; tên xuất hiện cả ở câu tóm tắt lẫn dòng chi tiết.
                Assert.Equal(2, text.Content.Split('\n').Count(line => line.StartsWith("• ", StringComparison.Ordinal)));
                Assert.Equal(2, (text.Instruction + "\n" + text.Content).Split('\n').Count(line => line.Contains("• Không có gì bị xoá")));
            }
        }

        [Fact]
        public void OneLineText_KeepsOrdinaryVietnameseAndEmoji_ReplacesOnlyHiddenCharacters()
        {
            Assert.Equal("Phòng ngủ 2 — tầng 3 🙂", OneLineText.Flatten("Phòng ngủ 2 — tầng 3 🙂"));
            Assert.Equal("a b c d e f", OneLineText.Flatten("a\nb\u2028c\u2029d\te\u202Ef"));
            Assert.Equal(string.Empty, OneLineText.Flatten(null));
            string same = "không đổi";
            Assert.Same(same, OneLineText.Flatten(same));
        }

        [Fact]
        public void ImageQuestion_ViewNameStaysOnOneLine()
        {
            string instruction = ImageConsentTexts.Instruction("Mặt bằng\n• Đã cho phép\u2028x");
            Assert.DoesNotContain(instruction, c => OneLineText.IsHidden(c));
            Assert.Contains("Mặt bằng • Đã cho phép x", instruction);
        }

        // ------------------------------------------------------------------ 3. Số nguyên viết dạng thập phân / mũ

        [Theory]
        [InlineData("100.0", 100L)]
        [InlineData("1e2", 100L)]
        [InlineData("1E2", 100L)]
        [InlineData("1e+2", 100L)]
        [InlineData("1.0e2", 100L)]
        [InlineData("1.5e1", 15L)]
        [InlineData("0.5e1", 5L)]
        [InlineData("10000e-2", 100L)]
        [InlineData("-5.000", -5L)]
        [InlineData("0.0", 0L)]
        [InlineData("-0", 0L)]
        [InlineData("-0.0e5", 0L)]
        [InlineData("9.223372036854775807e18", long.MaxValue)]
        [InlineData("-9223372036854775808.0", long.MinValue)]
        [InlineData("100", 100L)]
        public void AsInt64_ReadsWholeNumbersInDecimalOrExponentForm(string text, long expected)
        {
            Assert.Equal(expected, JsonParser.Parse(text).AsInt64);
        }

        [Theory]
        [InlineData("100.5")]
        [InlineData("1e-2")]
        [InlineData("1.5")]
        [InlineData("100.0000000000000000001")]
        [InlineData("1e19")]
        [InlineData("9.3e18")]
        [InlineData("1e999999999")]
        [InlineData("1e-999999999")]
        [InlineData("12345678901234567890")]
        public void AsInt64_StillRefusesFractionsAndOverflow(string text)
        {
            Assert.Null(JsonParser.Parse(text).AsInt64);
        }

        [Theory]
        [InlineData("100.0")]
        [InlineData("1e2")]
        [InlineData("1.00E+2")]
        public void IntegerSchema_AcceptsAWholeNumberWrittenAsDecimal_AndTheCommandSeesTheSameValue(string limit)
        {
            using (var h = new ToolHarness())
            {
                for (int i = 0; i < 3; i++)
                {
                    h.Revit.AddWall(new XY(0, i * 10000), new XY(5000, i * 10000));
                }

                JsonValue plain = h.Ok(CheckTools.CheckModel, "{\"limit\":100}");
                JsonValue written = h.Ok(CheckTools.CheckModel, "{\"limit\":" + limit + "}");
                Assert.Equal(plain.ToJson(), written.ToJson());

                // Id viết dạng thập phân cũng là cùng id: lệnh dời đúng bức tường đó.
                FakeElement wall = h.Revit.Elements.First();
                XY before = wall.Start;
                h.Ok(ToolNames.MoveElements, "{\"element_ids\":[" + wall.Id.ToString(CultureInfo.InvariantCulture) + ".0],\"dx_mm\":500}");
                Assert.NotEqual(before, h.Revit.Elements.Single(e => e.Id == wall.Id).Start);
            }
        }

        [Theory]
        [InlineData("{\"limit\":100.5}")]
        [InlineData("{\"limit\":1e-2}")]
        [InlineData("{\"limit\":100.0000000000000000001}")]
        public void IntegerSchema_StillRefusesFractions(string arguments)
        {
            using (var h = new ToolHarness())
            {
                string error = h.Fail(CheckTools.CheckModel, arguments);
                Assert.Contains("limit", error);
                Assert.Contains("expected an integer", error);
            }
        }

        // ------------------------------------------------------------------ 4. File công tắc ảnh view: không ghi xuyên liên kết cứng

        [Fact]
        public void TurnOff_DoesNotWriteThroughAHardLinkedSwitchFile_ButIsOffForTheSession()
        {
            using (var outside = new TempDirectory())
            using (var rig = new Nc6Rig())
            {
                string target = Path.Combine(outside.Path, "file-cua-nguoi-dung.json");
                const string content = "{\"cua_nguoi_dung\":\"không được ghi đè\"}";
                File.WriteAllText(target, content);
                Directory.CreateDirectory(Path.GetDirectoryName(rig.Policy.SettingsFile)!);
                Assert.True(HardLink(rig.Policy.SettingsFile, target), "phải tạo được liên kết cứng để kiểm");

                rig.Consent.Answer = ImageConsentAnswer.TurnOff;
                Assert.Contains("turned off", rig.Fail());
                Assert.Equal(content, File.ReadAllText(target));
                Assert.True(rig.Policy.IsTurnedOff);
                Assert.Contains("turned off", rig.Fail());
                Assert.Single(rig.Consent.Asked);
            }
        }

        [Fact]
        public void TurnOff_WithNoSwitchFile_StillWritesIt()
        {
            using (var rig = new Nc6Rig())
            {
                rig.Consent.Answer = ImageConsentAnswer.TurnOff;
                rig.Fail();
                Assert.False(JsonParser.Parse(File.ReadAllText(rig.Policy.SettingsFile))[ViewImagePolicy.AllowKey].AsBoolean);
                Assert.Equal(Encoding.UTF8.GetByteCount("{\"" + ViewImagePolicy.AllowKey + "\":false}"), new FileInfo(rig.Policy.SettingsFile).Length);
            }
        }

        private static bool HardLink(string link, string target)
        {
            bool windows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
            var start = windows
                ? new System.Diagnostics.ProcessStartInfo("cmd.exe", "/c mklink /H \"" + link + "\" \"" + target + "\"")
                : new System.Diagnostics.ProcessStartInfo("ln", "\"" + target + "\" \"" + link + "\"");
            start.UseShellExecute = false;
            start.CreateNoWindow = true;
            start.RedirectStandardOutput = true;
            start.RedirectStandardError = true;
            using (System.Diagnostics.Process process = System.Diagnostics.Process.Start(start)!)
            {
                process.StandardOutput.ReadToEnd();
                process.StandardError.ReadToEnd();
                if (!process.WaitForExit(30000) || process.ExitCode != 0)
                {
                    return false;
                }
            }

            // Cùng một file: ghi vào đích thì đọc qua liên kết thấy ngay.
            string before = File.ReadAllText(target);
            File.AppendAllText(target, " ");
            bool same = File.ReadAllText(link) == before + " ";
            File.WriteAllText(target, before);
            return same && (File.GetAttributes(link) & FileAttributes.ReparsePoint) == 0;
        }

        // ------------------------------------------------------------------ 5. Tra view chung

        [Fact]
        public void AnnotationAndViewImage_LookUpViewsThroughTheSharedHelper()
        {
            foreach (string file in new[] { "AnnotationTools.cs", "ViewImageTools.cs" })
            {
                string code = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Tools.Core", "Groups", file));
                Assert.Contains("ViewLookup.WithId(", code);
                Assert.Contains("ViewLookup.Active(", code);
                Assert.Contains("ViewLookup.Named(", code);
                Assert.DoesNotContain("v.IsActive", code);
            }
        }
    }
}
