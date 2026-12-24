using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using AIchatREVIT.Tests.Tools.Lv1Rs;
using Xunit;

namespace AIchatREVIT.Tests.Tools.FbDungThu
{
    /// <summary>Lỗi dùng thử 26.12.6 trên Revit 2024 (docs/dung-thu/selftest-26-12-6.md): S6, S7, S8, S9.</summary>
    public sealed partial class FbS6789Tests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();

        public void Dispose() => _h.Dispose();

        private FakeRevit R => _h.Revit;

        // ----- S6: cột kết cấu có hai thông số có sẵn trùng tên -----

        private FakeElement Column()
        {
            FakeElement column = R.AddElement("Structural Columns", "UC: 305x305", 1, new XY(0, 0), new XY(0, 0));
            column.Params["Base Offset"] = new FakeParam(ParameterKind.Length, false, R.Mm(0));
            column.Extra[FakeRevit.FbBuiltInTwinPrefix + "Base Offset"] = true;
            return column;
        }

        [Fact]
        public void S6_SetByFilter_OnTwoBuiltInParametersOfOneName_WritesTheOneSetParameterWrites()
        {
            FakeElement column = Column();
            _h.Ok(BulkTools.SetParametersByFilter, "{\"element_ids\":[" + column.Id + "],\"changes\":[{\"parameter\":\"Base Offset\",\"value\":150}]}");
            Assert.Equal(R.Mm(150), (double)column.Params["Base Offset"].Value!, 9);
        }

        [Fact]
        public void S6_FindElements_FiltersOnThatParameter_AndSetParameterStillWorks()
        {
            FakeElement column = Column();
            JsonValue found = _h.Ok(BulkTools.FindElements, "{\"category\":\"column\",\"where\":[{\"parameter\":\"Base Offset\",\"op\":\"equals\",\"value\":0}]}");
            Assert.Equal(1, found["total"].AsInt64);
            _h.Ok(ToolNames.SetParameter, "{\"changes\":[{\"element_id\":" + column.Id + ",\"parameter\":\"Base Offset\",\"value\":80}]}");
            Assert.Equal(R.Mm(80), (double)column.Params["Base Offset"].Value!, 9);
        }

        [Fact]
        public void S6_ASharedParameterWithTheSameName_IsStillRefused_AndTheMessageSaysWhy()
        {
            FakeElement column = Column();
            column.Extra[FakeRevit.M1DuplicatePrefix + "Base Offset"] = 2;
            string before = R.Fingerprint();
            string error = _h.Fail(BulkTools.SetParametersByFilter, "{\"element_ids\":[" + column.Id + "],\"changes\":[{\"parameter\":\"Base Offset\",\"value\":150}]}");
            Assert.Contains("2 parameters named \"Base Offset\"", error);
            Assert.Contains("not built into Revit", error);
            Assert.Equal(before, R.Fingerprint());
        }

        // ----- S7: check_model duplicates -----

        [Fact]
        public void S7_SubPartsAreNotDuplicates_ButRealOnesStillAre_EvenAtTheOrigin()
        {
            for (int i = 0; i < 2; i++)
            {
                R.Nc5AddPoint("Balusters", "Baluster - Square: 1\"", new XY(0, 0), typeId: 900);
                R.Nc5AddPoint("Curtain Wall Mullions", "Rectangular Mullion: 50 x 150mm", new XY(5000, 0), typeId: 901);
                R.Nc5AddPoint("Curtain Panels", "System Panel: Glazed", new XY(6000, 0), typeId: 902);
                R.Nc5AddPoint("Furniture", "Chair leg", new XY(7000, 0), typeId: 903).Extra[FakeRevit.FbNestedKey] = true;
            }

            FakeElement tableA = R.Nc5AddPoint("Furniture", "Table: 1200", new XY(0, 0), typeId: 904);
            FakeElement tableB = R.Nc5AddPoint("Furniture", "Table: 1200", new XY(0, 0), typeId: 904);
            FakeElement columnA = R.Nc5AddPoint("Columns", "Column: 300", new XY(9000, 0), typeId: 905);
            FakeElement columnB = R.Nc5AddPoint("Columns", "Column: 300", new XY(9000, 0), typeId: 905);

            JsonValue section = _h.Ok(CheckTools.CheckModel, "{\"checks\":[\"duplicates\"]}")[CheckTools.Duplicates];
            List<string> found = section["findings"].Items.Select(f => string.Join(",", f["element_ids"].Items.Select(i => i.AsInt64!.Value))).OrderBy(s => s, StringComparer.Ordinal).ToList();
            Assert.Equal(new[] { tableA.Id + "," + tableB.Id, columnA.Id + "," + columnB.Id }.OrderBy(s => s, StringComparer.Ordinal), found);
        }

        // ----- S8: xoá phần tử không xoá riêng được -----

        private (FakeElement Wall, FakeElement Mullion) CurtainWall()
        {
            FakeElement wall = R.AddWall(new XY(0, 0), new XY(4000, 0));
            FakeElement mullion = R.AddElement("Curtain Wall Mullions", "Rectangular Mullion: 50 x 150mm", 1, new XY(0, 0), new XY(0, 0), hostId: wall.Id);
            mullion.Extra[FakeRevit.FbUndeletableKey] = true;
            return (wall, mullion);
        }

        [Fact]
        public void S8_AnElementThatCannotBeDeleted_IsReportedBeforeAsking_AndNothingIsDeleted()
        {
            (FakeElement wall, FakeElement mullion) = CurtainWall();
            FakeElement other = R.AddWall(new XY(0, 3000), new XY(4000, 3000));
            string before = R.Fingerprint();
            string error = _h.Fail(ToolNames.DeleteElements, "{\"element_ids\":[" + other.Id + "," + mullion.Id + "]}");

            Assert.Empty(_h.Confirmation.Asked);
            Assert.Equal(before, R.Fingerprint());
            Assert.Empty(R.Committed);
            Assert.Contains(mullion.Id.ToString(), error);
            Assert.Contains("Curtain Wall Mullions", error);
            Assert.Contains("element " + wall.Id, error);
            Assert.Contains("Nothing was deleted", error);
        }

        [Fact]
        public void S8_DeletingTheHost_StillAsks_AndWorks()
        {
            (FakeElement wall, FakeElement mullion) = CurtainWall();
            _h.Ok(ToolNames.DeleteElements, "{\"element_ids\":[" + wall.Id + "]}");
            Assert.Single(_h.Confirmation.Asked);
            Assert.DoesNotContain(R.Elements, e => e.Id == mullion.Id);
        }

        [Fact]
        public void S8_InRunSteps_TheStepIsRefusedBeforeAnyCard()
        {
            (_, FakeElement mullion) = CurtainWall();
            string before = R.Fingerprint();
            // 60 cột: kế hoạch tạo mới quá ngưỡng nên thường sẽ có thẻ kế hoạch; không được hỏi khi một bước xoá chắc chắn hỏng.
            string points = string.Join(",", Enumerable.Range(0, 60).Select(i => "{\"x_mm\":" + (i * 1000) + ",\"y_mm\":9000}"));
            string columns = "{\"tool\":\"place_columns\",\"args\":{\"level\":\"Level 1\",\"column_type\":\"300 x 450mm\",\"points\":[" + points + "]}}";
            string delete = "{\"tool\":\"delete_elements\",\"args\":{\"element_ids\":[" + mullion.Id + "]}}";

            string error = _h.Fail(RunStepsTools.RunSteps, RunStepsTests.Steps(columns, delete));

            Assert.Empty(_h.Confirmation.Asked);
            Assert.Contains("Step 2", error);
            Assert.Contains("cannot be deleted on their own", error);
            Assert.Equal(before, R.Fingerprint());
            Assert.Empty(R.Committed);
        }

        // ----- phần quyết định thuần và lớp Revit thật (không chạy được ở đây: giữ bằng test tĩnh) -----

        [Fact]
        public void TheRevitLayer_UsesTheOneParameterChooser_AndTheSharedRules()
        {
            string Read(string file) => System.IO.File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Tools", file));

            Assert.Contains("ParameterNamed(element, found.Definition.Name)", Read("RevitBackend.M1.cs"));
            Assert.Contains("SameNameParameters.UnclearCount(", Read("RevitBackend.M1.cs"));
            Assert.Contains("RevitCompat.IdValue(p.Id) < 0", Read("RevitBackend.M1.cs"));
            Assert.Contains("Parameter? parameter = ParameterNamed(element, parameterName);", Read("RevitBackend.cs"));
            Assert.Contains("RevitBackend.ParameterNamed(element, parameterName)", Read("RevitWriter.cs"));
            Assert.Contains("PlacedParts.IsPartOfAnother(RevitCompat.OstName(element.Category)", Read("RevitBackend.Nc5.cs"));
            Assert.Contains("DocumentValidation.CanDeleteElement(doc, elementId)", Read("RevitBackend.FbS6789.cs"));
        }
    }
}
