using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.VsA8
{
    /// <summary>Vẽ shop A8, test độc lập: thử phá cổng, "chỉ đúng tờ", xuất bộ và phần thuần.</summary>
    public sealed class VsA8AttackTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();

        public void Dispose()
        {
            _h.Revit.DeleteExportBaseFolder();
            _h.Dispose();
        }

        private sealed class RecordingGate : ISafetyGate
        {
            public List<WriteIntent> Reviewed { get; } = new List<WriteIntent>();

            public SafetyDecision Review(WriteIntent intent)
            {
                Reviewed.Add(intent);
                return SafetyDecision.Declined("asked");
            }
        }

        private List<FakeElement> Sheets(params string[] numbers) => numbers.Select(n => _h.Revit.Nc3AddSheet(n, "Tờ " + n)).ToList();

        private string CurrentOf(string number) => _h.Revit.VsA8ReadRevisions().Sheets.Single(s => s.Number == number).CurrentNumber;

        private static WriteIntent Issue(int count) =>
            new WriteIntent("create_revisions", count, false, "Lần sửa.").RequiringConfirmation("Cảnh báo.");

        [Fact]
        public void IssuingIsAlwaysAsked_AtAnyCount_AndDecliningChangesNothing()
        {
            foreach (int count in new[] { -1, 0, 1, 50, 51, 5000 })
            {
                Assert.Equal(ConfirmationReason.Irreversible, SafetyPolicyGate.ReasonFor(Issue(count)));
            }

            Sheets("A101");
            _h.Confirmation.Answer = false;
            _h.Fail(ShopRevisionTools.CreateRevisions, "{\"description\":\"G\",\"sheets\":[\"A101\"],\"issue\":true}");
            Assert.Single(_h.Confirmation.Asked);
            Assert.Empty(_h.Revit.Committed);
            Assert.Equal("", CurrentOf("A101"));
        }

        [Fact]
        public void TheIssueCard_NamesEverySheetCarryingTheRevision_NotOnlyTheListedOnes()
        {
            Sheets("A101", "A102", "A103");
            long id = _h.Ok(ShopRevisionTools.CreateRevisions, "{\"description\":\"G\",\"sheets\":[\"A101\",\"A102\"]}")["revision"]["id"].AsInt64!.Value;
            _h.Ok(ShopRevisionTools.CreateRevisions, "{\"revision_id\":" + id + ",\"issue\":true}");
            ConfirmationText card = SafetyTexts.Confirmation(Assert.Single(_h.Confirmation.Asked));
            Assert.Contains("A101, A102", card.Content);
            Assert.DoesNotContain("A103", card.Content);
            Assert.Contains("Ctrl+Z", card.Content);
        }

        [Fact]
        public void RunSteps_NeverAcceptsRevisionsOrTheShopExport_AndItsGateStillAsksForIrreversibleWork()
        {
            var asked = new RecordingGate();
            foreach (RunStepsGate gate in new[] { RunStepsGate.Running(asked, 1000), RunStepsGate.Recording(asked) })
            {
                gate.BeginStep(StepKind.Create);
                int before = asked.Reviewed.Count;
                SafetyDecision decision = gate.Review(Issue(1));
                Assert.True(asked.Reviewed.Count == before + 1 || !decision.Allowed, "việc khó đảo lọt qua run_steps mà không hỏi");
            }

            Assert.DoesNotContain(ToolPacks.Shop.Steps, s => s.Tool == ShopRevisionTools.CreateRevisions || s.Tool == ExportShopSetTools.ExportShopSet);
        }

        [Fact]
        public void ARevisionOnlyOnOneSheet_LeavesOtherSheetsWithOldCloudsAlone_PerSheetNumbering()
        {
            _h.Revit.VsA8PerSheet = true;
            Sheets("A101", "A102", "A103");
            _h.Ok(ShopRevisionTools.CreateRevisions, "{\"description\":\"R1\",\"sheets\":[\"A101\",\"A102\"],\"clouds\":[{\"sheet\":\"A101\",\"box\":[[0,0],[100,100]]},{\"sheet\":\"A102\",\"box\":[[0,0],[100,100]]}]}");
            JsonValue second = _h.Ok(ShopRevisionTools.CreateRevisions, "{\"description\":\"R2\",\"sheets\":[\"A102\"]}");
            Assert.Equal("2", Assert.Single(second["sheets"].Items)["after"].AsString);
            Assert.Equal("1", CurrentOf("A101"));
            Assert.Equal("", CurrentOf("A103"));
        }

        [Fact]
        public void AViewThatShowsOnAnUnlistedSheet_IsRefusedBeforeAnyWriteOrCard()
        {
            List<FakeElement> sheets = Sheets("A101", "A102");
            FakeElement plan = _h.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "MB", _h.Revit.Levels[0].Id);
            FakeElement part = _h.Revit.VsA8AddDependent(plan, "MB phần A");
            _h.Revit.Nc3PlaceOnSheet(part, sheets[1]);
            string error = _h.Fail(ShopRevisionTools.CreateRevisions,
                "{\"description\":\"G\",\"sheets\":[\"A101\"],\"issue\":true,\"clouds\":[{\"view_id\":" + plan.Id + ",\"box\":[[0,0],[100,100]]}]}");
            Assert.Contains("Add them to sheets", error);
            Assert.Contains("A102", error);
            Assert.Empty(_h.Confirmation.Asked);
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void ACloudClosedByRepeatingThePoint_IsAccepted_WithoutZeroLengthEdges()
        {
            Sheets("A101");
            _h.Ok(ShopRevisionTools.CreateRevisions,
                "{\"description\":\"G\",\"sheets\":[\"A101\"],\"clouds\":[{\"sheet\":\"A101\",\"points\":[[0,0],[100,0],[100,0],[100,100],[0,0]]}]}");
            string loop = (string)_h.Revit.VsA8CloudElements()[0].Extra["vsa8.loop"]!;
            Assert.Equal(3, loop.Split(';').Length);
            Assert.Contains("3 different points", _h.Fail(ShopRevisionTools.CreateRevisions,
                "{\"description\":\"G\",\"sheets\":[\"A101\"],\"clouds\":[{\"sheet\":\"A101\",\"points\":[[0,0],[100,100],[0,0]]}]}"));
        }

        [Fact]
        public void AnExportThatFailsHalfWay_SaysWhichSheetsAreOnDisk()
        {
            List<FakeElement> sheets = Sheets("A101", "A102", "A103");
            _h.Revit.VsA8ThrowingViews.Add(sheets[1].Id);
            string error = _h.Fail(ExportShopSetTools.ExportShopSet, "{\"format\":\"dwg\",\"sheets\":[\"A101\",\"A102\",\"A103\"]}");
            Assert.Contains("file in use", error);
            Assert.Contains("stopped at sheet A102", error);
            Assert.Contains("A101 (A101 - To A101.dwg)", error);
            Assert.Contains("Not exported: A102, A103", error);
        }

        [Fact]
        public void WithXrefs_TheReportedFileIsTheSheetItself()
        {
            Sheets("A101");
            _h.Revit.VsA8WritesXrefs = true;
            JsonValue result = _h.Ok(ExportShopSetTools.ExportShopSet, "{\"format\":\"dwg\",\"merge_views\":false,\"sheets\":[\"A101\"]}");
            Assert.Equal("A101 - To A101.dwg", result["sheets"].Items[0]["file"].AsString);
            Assert.Equal(2, result["files"].Items.Count);
        }

        [Fact]
        public void ALongSheetName_DoesNotCutTheRevisionOffTheFileName()
        {
            _h.Revit.Nc3AddSheet("A101", new string('m', 200));
            _h.Ok(ShopRevisionTools.CreateRevisions, "{\"description\":\"G\",\"sheets\":[\"A101\"]}");
            string file = _h.Ok(ExportShopSetTools.ExportShopSet, "{\"format\":\"pdf\",\"combine\":false,\"sheets\":[\"A101\"]}")["sheets"].Items[0]["file"].AsString!;
            Assert.StartsWith("A101 - mmm", file);
            Assert.EndsWith("m - 1.pdf", file);
            Assert.True(file.Length <= ToolLimits.MaxExportFileNameChars + 4);
        }

        [Theory]
        [InlineData("{number} ({rev})", "", "A1")]
        [InlineData("{number} ({rev}) - {name}", "", "A1 - Ten")]
        [InlineData("{number} [{rev}]", "", "A1")]
        [InlineData("{number} ({rev})", "2", "A1 (2)")]
        public void AnEmptyRevision_LeavesNoHalfBracket(string pattern, string rev, string expected) =>
            Assert.Equal(expected, ShopSet.FileName(pattern, "A1", "Ten", rev, 1, 1));

        [Fact]
        public void HostileNames_AlwaysGiveAPlainFileName()
        {
            string[] parts = { "..", "\\", "/", ":", "*", "?", "\"", "<", ">", "|", "CON", "NUL", ".", " ", "-", "_", "{", "}", "(", ")", "đ", "中", "\u0001", "a", "1", new string('x', 90) };
            string[] patterns = { "{number}", "{name}", "{rev}", "{order}", "{number} - {name} - {rev}", "{rev}({name})", "..{name}..", "x{number}" };
            var random = new Random(24122026);
            string Text() => string.Concat(Enumerable.Range(0, random.Next(0, 6)).Select(_ => parts[random.Next(parts.Length)]));
            for (int i = 0; i < 4000; i++)
            {
                string raw = ShopSet.FileName(patterns[random.Next(patterns.Length)], "N" + Text(), Text(), Text(), 1, 100, ToolLimits.MaxExportFileNameChars);
                string stem = ExportLocations.CleanName(raw).Replace('.', '_');
                Assert.InRange(stem.Length, 1, ToolLimits.MaxExportFileNameChars);
                Assert.True(stem.IndexOfAny(new[] { '\\', '/', ':', '*', '?', '"', '<', '>', '|', '.' }) < 0, raw);
                Assert.False(SafePaths.IsReservedDeviceName(stem), raw);
            }
        }

        [Fact]
        public void LayerNamesAndCompare_HoldUnderRandomInput()
        {
            var random = new Random(8);
            const string chars = "aA1-_ <>/\\\":;?*|=`,\n";
            for (int i = 0; i < 2000; i++)
            {
                string layer = new string(Enumerable.Range(0, random.Next(0, 8)).Select(_ => chars[random.Next(chars.Length)]).ToArray());
                bool ok = layer.Trim().Length > 0 && layer.All(c => "<>/\\\":;?*|=`,\n".IndexOf(c) < 0);
                Assert.Equal(ok, ShopSet.IsValidLayerName(layer));

                List<string> wanted = Enumerable.Range(0, random.Next(0, 8)).Select(_ => (random.Next(2) == 0 ? "a" : "A") + random.Next(6).ToString(CultureInfo.InvariantCulture)).ToList();
                List<string> existing = Enumerable.Range(0, random.Next(0, 5)).Select(n => "A" + n).ToList();
                ShopSet.Match match = ShopSet.Compare(wanted, existing);
                Assert.Equal(wanted.Count, match.Found.Count + match.Missing.Count + match.Duplicates.Count);
                Assert.Equal(match.Found.Count, match.Found.Distinct().Count());
                Assert.Equal(existing.Count, match.Found.Count + match.NotListed.Count);
            }
        }

        [Fact]
        public void ListRevisions_StaysUsableOnABigProject()
        {
            List<string> numbers = Enumerable.Range(0, 100).Select(i => "KT-BAN-VE-" + i.ToString("000", CultureInfo.InvariantCulture)).ToList();
            Sheets(numbers.ToArray());
            string all = string.Join(",", numbers.Select(n => "\"" + n + "\""));
            for (int i = 0; i < 40; i++)
            {
                _h.Ok(ShopRevisionTools.CreateRevisions, "{\"description\":\"Lần " + i + "\",\"sheets\":[" + all + "]}");
                _h.NewTurn();
            }

            JsonValue list = _h.Ok(ShopRevisionTools.ListRevisions, "{}");
            Assert.Equal(40, list["total"].AsInt64);
            Assert.True(list.ToJson().Length <= ToolLimits.MaxResultChars);
        }
    }
}
