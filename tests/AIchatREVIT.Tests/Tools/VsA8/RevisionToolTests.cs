using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.VsA8
{
    /// <summary>Vẽ shop A8: lần sửa và mây sửa đổi trên Revit giả, qua ToolService và cổng an toàn thật.</summary>
    public sealed class RevisionToolTests
    {
        private sealed class Model
        {
            public FakeElement S1 = null!;
            public FakeElement S2 = null!;
            public FakeElement S3 = null!;
            public FakeElement Plan = null!;
            public FakeElement Wall = null!;
        }

        private static Model Build(FakeRevit revit)
        {
            var m = new Model
            {
                S1 = revit.Nc3AddSheet("A101", "Mặt bằng"),
                S2 = revit.Nc3AddSheet("A102", "Mặt cắt"),
                S3 = revit.Nc3AddSheet("A103", "Chi tiết"),
                Plan = revit.Nc3AddView(Nc3ViewKind.FloorPlan, "MB tầng 1", revit.Levels[0].Id),
                Wall = revit.AddElement("Walls", "Wall", revit.Levels[0].Id, start: new XY(0, 0), end: new XY(revit.Mm(4000), 0)),
            };
            revit.Nc3PlaceOnSheet(m.Plan, m.S1);
            return m;
        }

        private static List<string> Current(FakeRevit revit, ToolHarness h) =>
            revit.VsA8ReadRevisions().Sheets.OrderBy(s => s.Number).Select(s => s.Number + "=" + s.CurrentNumber).ToList();

        private static JsonValue List(ToolHarness h) => h.Ok(ShopRevisionTools.ListRevisions, "{}");

        private static string Clouded(Model m) =>
            "{\"description\":\"Góp ý tư vấn: dời cửa\",\"date\":\"24/12/2026\",\"issued_by\":\"Nhà thầu\",\"sheets\":[\"a101\"],\"clouds\":[{\"view_id\":" + m.Plan.Id + ",\"element_ids\":["
            + m.Wall.Id + "],\"note\":\"Dời cửa 200\"}]}";

        [Fact]
        public void OneComment_OnOneSheet_OnlyThatSheetGetsTheRevision()
        {
            using (var h = new ToolHarness())
            {
                Model m = Build(h.Revit);
                JsonValue result = h.Ok(ShopRevisionTools.CreateRevisions, Clouded(m));

                JsonValue sheet = Assert.Single(result["sheets"].Items);
                Assert.Equal("", sheet["before"].AsString);
                Assert.Equal("1", sheet["after"].AsString);
                Assert.Equal(2, result["other_sheets_unchanged"].AsInt64);
                Assert.Equal(new[] { "A101=1", "A102=", "A103=" }, Current(h.Revit, h));
                Assert.Single(h.Revit.VsA8CloudElements());
                Assert.Equal("Dời cửa 200", h.Revit.VsA8CloudElements()[0].Extra["vsa8.note"]);
                Assert.Empty(h.Confirmation.Asked);
                Assert.Equal(new[] { ToolNames.TransactionName(ShopRevisionTools.CreateRevisions) }, h.Revit.Committed);

                JsonValue list = List(h);
                JsonValue revision = Assert.Single(list["revisions"].Items);
                Assert.Equal("per_project", list["numbering"].AsString);
                Assert.Equal("24/12/2026", revision["date"].AsString);
                Assert.Equal("A101", Assert.Single(revision["sheets"].Items).AsString);
                Assert.Equal("1", list["current_by_sheet"]["A101"].AsString);
            }
        }

        [Fact]
        public void TheCloud_GoesClockwise_AroundTheElement_WithAMargin()
        {
            using (var h = new ToolHarness())
            {
                Model m = Build(h.Revit);
                h.Ok(ShopRevisionTools.CreateRevisions, Clouded(m));
                List<double[]> loop = ((string)h.Revit.VsA8CloudElements()[0].Extra["vsa8.loop"]!).Split(';')
                    .Select(p => p.Split(',').Select(v => double.Parse(v, CultureInfo.InvariantCulture)).ToArray()).ToList();
                Assert.Equal(4, loop.Count);
                Assert.True(ShopSet.SignedArea(loop.Select(p => new XY(p[0], p[1])).ToList()) < 0, "phải theo chiều kim đồng hồ");
                // Lề 5 mm giấy × tỷ lệ 100 = 500 mm quanh tường.
                Assert.Equal(h.Revit.Mm(-600), loop.Min(p => p[0]), 6); // tường giả dày 200: nửa dày + lề
                Assert.Equal(h.Revit.Mm(4600), loop.Max(p => p[0]), 6);
            }
        }

        [Fact]
        public void ViewAlsoOnAnotherSheet_IsRefused_AndNothingChanges()
        {
            using (var h = new ToolHarness())
            {
                Model m = Build(h.Revit);
                FakeElement dependent = h.Revit.VsA8AddDependent(m.Plan, "MB tầng 1 - phần B");
                h.Revit.Nc3PlaceOnSheet(dependent, m.S2);
                McpToolResult result = h.Call(ShopRevisionTools.CreateRevisions, Clouded(m));
                Assert.True(result.IsError);
                Assert.Contains("A102", result.Text);
                Assert.Empty(h.Revit.Committed);
                Assert.Empty(h.Revit.VsA8CloudElements());
                Assert.Empty(List(h)["revisions"].Items);
            }
        }

        [Fact]
        public void IfRevitWouldChangeAnotherSheet_TheWholeCommandIsRolledBack()
        {
            using (var h = new ToolHarness())
            {
                Model m = Build(h.Revit);
                h.Revit.VsA8AlsoChangeSheet = m.S3.Id;
                McpToolResult result = h.Call(ShopRevisionTools.CreateRevisions, Clouded(m));
                Assert.True(result.IsError);
                Assert.Contains("A103", result.Text);
                Assert.Empty(h.Revit.Committed);
                Assert.Empty(List(h)["revisions"].Items);
                Assert.Equal(new[] { "A101=", "A102=", "A103=" }, Current(h.Revit, h));
            }
        }

        [Theory]
        [InlineData("{\"description\":\"x\",\"sheets\":[\"A999\"]}", "A999")]
        [InlineData("{\"description\":\"x\",\"clouds\":[{\"sheet\":\"A101\",\"box\":[[0,0],[10,10]]}]}", "need sheets")]
        [InlineData("{\"description\":\"x\",\"sheets\":[\"A101\"],\"clouds\":[{\"sheet\":\"A102\",\"box\":[[0,0],[10,10]]}]}", "not in sheets")]
        [InlineData("{\"description\":\"x\",\"sheets\":[\"A101\"],\"clouds\":[{\"sheet\":\"A101\",\"box\":[[0,0],[0,10]]}]}", "no area")]
        [InlineData("{\"description\":\"x\",\"sheets\":[\"A101\"],\"sequence\":\"Roman\"}", "Alphanumeric")]
        [InlineData("{\"sheets\":[\"A101\"]}", "exactly one")]
        [InlineData("{\"revision_id\":1,\"sheets\":[\"A101\"]}", "no revision")]
        public void BadRequests_AreRefused_WithoutChanges(string args, string expected)
        {
            using (var h = new ToolHarness())
            {
                Build(h.Revit);
                McpToolResult result = h.Call(ShopRevisionTools.CreateRevisions, args);
                Assert.True(result.IsError);
                Assert.Contains(expected, result.Text);
                Assert.Empty(h.Revit.Committed);
            }
        }

        [Fact]
        public void Issue_AlwaysAsks_WithAClearCard_AndDecliningDoesNothing()
        {
            using (var h = new ToolHarness())
            {
                Build(h.Revit);
                h.Confirmation.Answer = false;
                const string args = "{\"description\":\"Trình lần 2\",\"sheets\":[\"A101\"],\"issue\":true}";
                McpToolResult result = h.Call(ShopRevisionTools.CreateRevisions, args);
                Assert.True(result.IsError);
                Assert.Contains("not issued", result.Text);
                Assert.Empty(h.Revit.Committed);
                WriteIntent asked = Assert.Single(h.Confirmation.Asked);
                Assert.Equal(ConfirmationReason.Irreversible, SafetyPolicyGate.ReasonFor(asked));
                ConfirmationText card = SafetyTexts.Confirmation(asked);
                Assert.Contains("ĐÃ PHÁT HÀNH", card.Instruction);
                Assert.Contains("A101", card.Content);
                Assert.Contains("không thêm được mây", card.Content);

                h.Confirmation.Answer = true;
                JsonValue done = h.Ok(ShopRevisionTools.CreateRevisions, args);
                Assert.True(done["revision"]["issued"].AsBoolean);
                long id = done["revision"]["id"].AsInt64!.Value;

                McpToolResult cloud = h.Call(ShopRevisionTools.CreateRevisions,
                    "{\"revision_id\":" + id + ",\"sheets\":[\"A101\"],\"clouds\":[{\"sheet\":\"A101\",\"box\":[[0,0],[10,10]]}]}");
                Assert.True(cloud.IsError);
                Assert.Contains("already issued", cloud.Text);
                Assert.Empty(h.Revit.VsA8CloudElements());
            }
        }

        [Fact]
        public void ExistingUnissuedRevision_TakesMoreCloudsAndSheets_PerSheetNumbering()
        {
            using (var h = new ToolHarness())
            {
                Model m = Build(h.Revit);
                h.Revit.VsA8PerSheet = true;
                FakeElement old = h.Revit.VsA8AddRevision("Cũ", issued: true);
                h.Revit.Nc3PlaceOnSheet(h.Revit.Nc3AddView(Nc3ViewKind.Drafting, "Chi tiết A"), m.S2);
                h.Ok(ShopRevisionTools.CreateRevisions, "{\"description\":\"Góp ý\",\"sheets\":[\"A102\"]}");
                long id = List(h)["revisions"].Items.First()["id"].AsInt64!.Value;
                JsonValue result = h.Ok(ShopRevisionTools.CreateRevisions,
                    "{\"revision_id\":" + id + ",\"sheets\":[\"A101\",\"A102\"],\"clouds\":[{\"sheet\":\"A101\",\"points\":[[0,0],[100,0],[100,80]]}]}");
                Assert.Equal("per_sheet", result["numbering"].AsString);
                Assert.Equal(new[] { "1", "1" }, result["sheets"].Items.Select(s => s["after"].AsString));
                Assert.True(result["sheets"].Items.Last()["had_it_already"].AsBoolean);
                Assert.NotEqual(0, old.Id);
            }
        }

        [Fact]
        public void SectionView_CloudAroundElements_IsVertical()
        {
            using (var h = new ToolHarness())
            {
                Model m = Build(h.Revit);
                FakeElement section = h.Revit.Nc3AddView(Nc3ViewKind.Section, "Cắt 1", null);
                section.Start = new XY(0, h.Revit.Mm(-2000));
                section.End = new XY(h.Revit.Mm(4000), h.Revit.Mm(-2000));
                h.Revit.Nc3PlaceOnSheet(section, m.S2);
                h.Ok(ShopRevisionTools.CreateRevisions,
                    "{\"description\":\"x\",\"sheets\":[\"A102\"],\"clouds\":[{\"view_id\":" + section.Id + ",\"element_ids\":[" + m.Wall.Id + "],\"margin_mm\":100}]}");
                List<double> z = ((string)h.Revit.VsA8CloudElements()[0].Extra["vsa8.loop"]!).Split(';')
                    .Select(p => double.Parse(p.Split(',')[2], CultureInfo.InvariantCulture)).ToList();
                Assert.Equal(h.Revit.Mm(-100), z.Min(), 6);
                Assert.Equal(h.Revit.Mm(3100), z.Max(), 6);
            }
        }

        [Fact]
        public void ViewNotOnASheet_IsAllowed_AndSaid()
        {
            using (var h = new ToolHarness())
            {
                Model m = Build(h.Revit);
                FakeElement draft = h.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "Nháp", h.Revit.Levels[0].Id);
                JsonValue result = h.Ok(ShopRevisionTools.CreateRevisions,
                    "{\"description\":\"x\",\"sheets\":[\"A101\"],\"clouds\":[{\"view_id\":" + draft.Id + ",\"box\":[[0,0],[500,500]]}]}");
                Assert.Contains("not on any sheet", result["notes"].Items.First().AsString);
                Assert.Equal(new[] { "A101=1", "A102=", "A103=" }, Current(h.Revit, h));
            }
        }

        [Fact]
        public void TheIrreversibleMark_SurvivesCopies_AndNeverResetsTheTurnTotal()
        {
            var confirmation = new FakeConfirmation();
            var gate = new SafetyPolicyGate(confirmation);
            Assert.True(gate.Review(new WriteIntent("create_revisions", 40, false, "a")).Allowed);
            WriteIntent issue = new WriteIntent("create_revisions", 1, false, "b").RequiringConfirmation("Khó đảo\nĐã đồng ý");
            Assert.True(gate.Review(issue).Allowed);
            Assert.Equal(40, gate.UnconfirmedInTurn);
            WriteIntent asked = Assert.Single(confirmation.Asked);
            Assert.NotNull(asked.IrreversibleWarning);
            Assert.DoesNotContain("\n", asked.IrreversibleWarning);
            Assert.NotNull(issue.WithStepLines(new[] { "x" }).IrreversibleWarning);
            Assert.Throws<System.ArgumentException>(() => issue.RequiringConfirmation(" "));
            Assert.Throws<System.InvalidOperationException>(() => WriteIntent.ForExport("export_x", 1, "x", "PDF", "d").RequiringConfirmation("y"));
        }
    }
}
