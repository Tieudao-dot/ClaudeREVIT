using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Nc2
{
    /// <summary>Đợt nâng cấp N2: lệnh <c>create_beams</c> trên Revit giả, luồng chính giả, cổng an toàn thật.</summary>
    public sealed class Nc2BeamTests
    {
        private const string TwoBeams = "{\"level\":\"Level 2\",\"beam_type\":\"300 x 600mm\",\"segments\":["
            + "{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":6000,\"y_mm\":0}},"
            + "{\"start\":{\"x_mm\":6000,\"y_mm\":0},\"end\":{\"x_mm\":6000,\"y_mm\":4500}}],\"z_offset_mm\":-150}";

        [Fact]
        public void CreateBeams_MakesEachBeam_InMm_InOneUndoStep()
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();
                JsonValue result = h.Ok(BeamTools.CreateBeams, TwoBeams);

                Assert.Equal(2, result["created"].AsInt64);
                Assert.Equal("Level 2", result["level"].AsString);
                Assert.Equal(4000, result["level_elevation_mm"].AsDouble);
                Assert.Equal("M_Concrete-Rectangular Beam: 300 x 600mm", result["beam_type"].AsString);
                Assert.Equal(-150, result["z_offset_mm"].AsDouble);
                Assert.Equal(6000, result["beams"][0]["length_mm"].AsDouble);
                Assert.Equal(4500, result["beams"][1]["length_mm"].AsDouble);
                Assert.Equal(-150, result["beams"][1]["start_level_offset_mm"].AsDouble);
                Assert.Equal(-150, result["beams"][1]["end_level_offset_mm"].AsDouble);
                Assert.Contains("AIchatREVIT: create_beams", result["undo"].AsString);

                FakeElement beam = h.Revit.ElementsOf("Structural Framing").First();
                Assert.Equal(h.Revit.Mm(6000), beam.End.X);
                Assert.Equal(new[] { ToolNames.TransactionName(BeamTools.CreateBeams) }, h.Revit.Committed);
                Assert.Equal(new[] { WriteScope.Normal }, h.Revit.CommittedScopes);
                Assert.Empty(h.Confirmation.Asked);

                Assert.Equal(ToolNames.TransactionName(BeamTools.CreateBeams), h.Revit.Undo());
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Revit.WrongThreadCalls);
            }
        }

        [Fact]
        public void FailureHalfway_RollsBackEveryBeam()
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();
                h.Revit.FailAtWrite = 2;
                string error = h.Fail(BeamTools.CreateBeams, TwoBeams);
                Assert.Contains("Revit giả từ chối", error);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Revit.Committed);
                Assert.Equal(new[] { ToolNames.TransactionName(BeamTools.CreateBeams) }, h.Revit.RolledBack);
            }
        }

        [Fact]
        public void MoreThanFiftyBeams_AsksFirst_AndNoMeansNoChange()
        {
            using (var h = new ToolHarness())
            {
                h.Confirmation.Answer = false;
                string before = h.Revit.Fingerprint();
                h.Fail(BeamTools.CreateBeams, Beams(SafetyLimits.ConfirmAboveElementCount + 1));
                WriteIntent asked = Assert.Single(h.Confirmation.Asked);
                Assert.Equal(SafetyLimits.ConfirmAboveElementCount + 1, asked.ElementCount);
                Assert.Equal("Vẽ 51 dầm.", asked.Summary);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Revit.Committed);
            }
        }

        [Fact]
        public void TooManyBeams_ShortBeams_AndUnknownTypes_AreRefusedWithHints()
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();
                Assert.Contains("at most " + ToolLimits.MaxBeams, h.Fail(BeamTools.CreateBeams, Beams(ToolLimits.MaxBeams + 1)));

                string shortBeam = h.Fail(BeamTools.CreateBeams, "{\"level\":\"Level 1\",\"beam_type\":\"300 x 600mm\",\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":5,\"y_mm\":0}}]}");
                Assert.Contains("segments[0] is shorter than", shortBeam);

                string unknown = h.Fail(BeamTools.CreateBeams, "{\"level\":\"Level 1\",\"beam_type\":\"W310x38\",\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":0}}]}");
                Assert.Contains("300 x 600mm", unknown);
                Assert.Contains("list_types", unknown);

                // Không nói loại: dự án giả không có dầm mặc định thì báo và liệt kê loại có sẵn.
                string noDefault = h.Fail(BeamTools.CreateBeams, "{\"level\":\"Level 1\",\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":0}}]}");
                Assert.Contains("M_Concrete-Rectangular Beam: 300 x 600mm", noDefault);

                // Template kiến trúc không có family dầm: gợi ý nạp Structural Framing.
                h.Revit.Types.RemoveAll(t => t.Kind == TypeKind.Beam);
                string none = h.Fail(BeamTools.CreateBeams, "{\"level\":\"Level 1\",\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":0}}]}");
                Assert.Contains("Structural Framing", none);
                Assert.Contains("Load Family", none);

                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Revit.Committed);
                Assert.Empty(h.Confirmation.Asked);
            }
        }

        [Fact]
        public void DefaultBeamType_IsUsedWhenTheProjectHasOne()
        {
            using (var h = new ToolHarness())
            {
                long id = h.Revit.Types.Single(t => t.Kind == TypeKind.Beam).Id;
                h.Revit.DefaultTypes[TypeKind.Beam] = id;
                JsonValue result = h.Ok(BeamTools.CreateBeams, "{\"level\":\"Level 1\",\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":0}}]}");
                Assert.Equal("M_Concrete-Rectangular Beam: 300 x 600mm", result["beam_type"].AsString);
                Assert.Equal(0, result["z_offset_mm"].AsDouble);
            }
        }

        internal static string Beams(int count) =>
            "{\"level\":\"Level 2\",\"beam_type\":\"300 x 600mm\",\"segments\":["
            + string.Join(",", Enumerable.Range(0, count).Select(i => "{\"start\":{\"x_mm\":" + (i * 1000) + ",\"y_mm\":0},\"end\":{\"x_mm\":" + (i * 1000) + ",\"y_mm\":5000}}"))
            + "]}";
    }
}
