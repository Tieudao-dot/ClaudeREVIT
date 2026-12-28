using System;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Nc2
{
    /// <summary>
    /// Đợt nâng cấp N2: lệnh <c>create_stairs</c> trên Revit giả. Lệnh khai <see cref="WriteScope.StairsEdit"/>: vẫn qua cổng an
    /// toàn, là MỘT bước hoàn tác tên "AIchatREVIT: create_stairs", lỗi giữa chừng thì không còn gì. Phần Revit thật
    /// (<c>RevitTransactions.RunStairsScope</c>) chỉ kiểm tĩnh được (<c>Nc2StaticTests</c>, <c>StaticRulesTests</c>).
    /// Loại thang giả mặc định: bậc cao tối đa 190 mm, mặt bậc 250 mm; Level 1 → Level 2 cao 4000 mm: 22 bậc, vế dài 21 × 250.
    /// </summary>
    public sealed class Nc2StairsTests
    {
        private const string Up = "{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"start\":{\"x_mm\":2000,\"y_mm\":3000},\"direction_deg\":90,\"width_mm\":1200}";

        [Fact]
        public void Stairs_AreOneUndoStep_InTheStairsEditScope_WithRisersFromTheType()
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();
                JsonValue result = h.Ok(StairsTools.CreateStairs, Up);

                Assert.Equal(22, result["risers"].AsInt64);
                Assert.Equal(Math.Round(4000.0 / 22, 1), result["riser_height_mm"].AsDouble);
                Assert.Equal(250, result["tread_depth_mm"].AsDouble);
                Assert.Equal(4000, result["height_mm"].AsDouble);
                Assert.Equal(1200, result["width_mm"].AsDouble);
                Assert.Equal(5250, result["run_length_mm"].AsDouble);
                Assert.Equal("Assembled Stair: 190mm max riser 250mm going", result["stairs_type"].AsString);
                Assert.Equal(2000, result["start"]["x_mm"].AsDouble);

                // Hướng 90°: góc đi qua bộ đổi đơn vị (Revit giả dùng hệ số lạ), không tự nhân π/180.
                double angle = 90 * FakeUnits.Angle;
                Assert.Equal(Math.Round(2000 + (5250 * Math.Cos(angle)), 1), result["end"]["x_mm"].AsDouble);
                Assert.Equal(Math.Round(3000 + (5250 * Math.Sin(angle)), 1), result["end"]["y_mm"].AsDouble);

                // Đợt LV1 (luồng L1): Revit giả không tự dựng lan can; dự án có loại lan can mặc định nên add-in dựng bù (railings mặc định true).
                // Cách cũ (không dựng bù, kèm câu gợi ý) vẫn có bằng railings=false: xem Lv1L1StairsTests.
                Assert.Equal(1, result["railings"].AsInt64);
                Assert.Equal(1, result["railings_added"].AsInt64);
                Assert.False(result["railings_note"].HasValue);
                Assert.Contains("AIchatREVIT: create_stairs", result["undo"].AsString);

                Assert.Equal(new[] { ToolNames.TransactionName(StairsTools.CreateStairs) }, h.Revit.Committed);
                Assert.Equal(new[] { WriteScope.StairsEdit }, h.Revit.CommittedScopes);
                Assert.Equal(1, h.Revit.UndoSteps);
                FakeElement stairs = Assert.Single(h.Revit.ElementsOf("Stairs"));
                Assert.Equal(2L, stairs.TopLevelId);
                Assert.Equal(h.Revit.Mm(1200), stairs.Value);

                // Một Ctrl+Z bỏ hết cầu thang.
                Assert.Equal(ToolNames.TransactionName(StairsTools.CreateStairs), h.Revit.Undo());
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Revit.WrongThreadCalls);
            }
        }

        [Fact]
        public void RailingsRevitCreates_AreReported_AfterTheUndoStepIsClosed()
        {
            using (var h = new ToolHarness())
            {
                h.Revit.Nc2RailingsPerStairs = 2;
                JsonValue result = h.Ok(StairsTools.CreateStairs, Up);
                Assert.Equal(2, result["railings"].AsInt64);
                Assert.False(result["railings_note"].HasValue);
                h.Revit.Undo();
                Assert.Empty(h.Revit.ElementsOf("Railings"));
            }
        }

        [Fact]
        public void EndPoint_MustGiveTheRightRiserCount()
        {
            using (var h = new ToolHarness())
            {
                JsonValue ok = h.Ok(StairsTools.CreateStairs, "{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":5250,\"y_mm\":0}}");
                Assert.Equal(5250, ok["end"]["x_mm"].AsDouble);
                Assert.Equal("end point given", ok["length_source"].AsString);
                Assert.Equal(1000, ok["width_mm"].AsDouble);

                string before = h.Revit.Fingerprint();
                string error = h.Fail(StairsTools.CreateStairs, "{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":3000,\"y_mm\":0}}");
                Assert.Contains("needs 22 risers", error);
                Assert.Contains("5250", error);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Equal(new[] { ToolNames.TransactionName(StairsTools.CreateStairs) }, h.Revit.RolledBack);
            }
        }

        [Fact]
        public void TopLevelNotAboveBase_IsRefused_BeforeTheGate()
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();
                string down = h.Fail(StairsTools.CreateStairs, "{\"base_level\":\"Level 2\",\"top_level\":\"Level 1\",\"start\":{\"x_mm\":0,\"y_mm\":0},\"direction_deg\":0}");
                Assert.Contains("is not above base_level", down);
                Assert.Contains("swap the levels", down);
                string same = h.Fail(StairsTools.CreateStairs, "{\"base_level\":\"Level 1\",\"top_level\":\"Level 1\",\"start\":{\"x_mm\":0,\"y_mm\":0},\"direction_deg\":0}");
                Assert.Contains("is not above base_level", same);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Confirmation.Asked);
                Assert.Empty(h.Revit.Committed);
                Assert.Empty(h.Revit.RolledBack);
            }
        }

        [Fact]
        public void BadArguments_AreRefused_WithHints()
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();
                const string Levels = "\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"start\":{\"x_mm\":0,\"y_mm\":0}";
                Assert.Contains("exactly one of \"direction_deg\" or \"end\"", h.Fail(StairsTools.CreateStairs, "{" + Levels + "}"));
                Assert.Contains("not both", h.Fail(StairsTools.CreateStairs, "{" + Levels + ",\"direction_deg\":0,\"end\":{\"x_mm\":5250,\"y_mm\":0}}"));
                Assert.Contains("must be at least 600", h.Fail(StairsTools.CreateStairs, "{" + Levels + ",\"direction_deg\":0,\"width_mm\":500}"));
                Assert.Contains("must be at most 3000", h.Fail(StairsTools.CreateStairs, "{" + Levels + ",\"direction_deg\":0,\"width_mm\":3500}"));
                Assert.Contains("almost the same point", h.Fail(StairsTools.CreateStairs, "{" + Levels + ",\"end\":{\"x_mm\":1,\"y_mm\":0}}"));
                string type = h.Fail(StairsTools.CreateStairs, "{" + Levels + ",\"direction_deg\":0,\"stairs_type\":\"Monolithic\"}");
                Assert.Contains("Assembled Stair: 190mm max riser 250mm going", type);
                Assert.Contains("list_types", type);
                Assert.Contains("Level 1", h.Fail(StairsTools.CreateStairs, "{\"base_level\":\"Tang 1\",\"top_level\":\"Level 2\",\"start\":{\"x_mm\":0,\"y_mm\":0},\"direction_deg\":0}"));
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Revit.Committed);
            }
        }

        [Fact]
        public void OtherStairsType_ChangesRisersAndGoing()
        {
            using (var h = new ToolHarness())
            {
                TypeInfo steep = h.Revit.AddType(TypeKind.Stairs, "Monolithic Stair", "200mm max riser 280mm going", "Stairs");
                h.Revit.Nc2StairsRules[steep.Id] = (200, 280, 1100);
                JsonValue result = h.Ok(StairsTools.CreateStairs, "{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"start\":{\"x_mm\":0,\"y_mm\":0},\"direction_deg\":0,"
                    + "\"stairs_type\":\"Monolithic Stair: 200mm max riser 280mm going\"}");
                Assert.Equal(20, result["risers"].AsInt64);
                Assert.Equal(200, result["riser_height_mm"].AsDouble);
                Assert.Equal(19 * 280, result["run_length_mm"].AsDouble);
                Assert.Equal(1100, result["width_mm"].AsDouble);
            }
        }

        [Fact]
        public void FailureHalfway_LeavesNoStairs_AndGateDeclined_ChangesNothing()
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();
                h.Revit.FailAtWrite = 1;
                h.Fail(StairsTools.CreateStairs, Up);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Equal(new[] { ToolNames.TransactionName(StairsTools.CreateStairs) }, h.Revit.RolledBack);
                Assert.Empty(h.Revit.Committed);
                Assert.Equal(0, h.Revit.UndoSteps);
            }
        }

        [Fact]
        public void StairsAfterFiftyBeamsInTheSameTurn_AreAskedFirst_WithTheStairsScope()
        {
            using (var h = new ToolHarness())
            {
                h.NewTurn();
                h.Ok(BeamTools.CreateBeams, Nc2BeamTests.Beams(SafetyLimits.ConfirmAboveTurnElementCount));
                Assert.Empty(h.Confirmation.Asked);
                string middle = h.Revit.Fingerprint();

                h.Confirmation.Answer = false;
                h.Fail(StairsTools.CreateStairs, Up);
                WriteIntent asked = Assert.Single(h.Confirmation.Asked);
                Assert.Equal(StairsTools.CreateStairs, asked.ToolName);
                Assert.Equal(WriteScope.StairsEdit, asked.Scope);
                Assert.Equal(1, asked.ElementCount);
                Assert.Equal(SafetyLimits.ConfirmAboveTurnElementCount, asked.EarlierInTurn);
                Assert.Equal("Vẽ 1 cầu thang từ Level 1 lên Level 2.", asked.Summary);
                Assert.Equal(middle, h.Revit.Fingerprint());
                Assert.Single(h.Revit.Committed);

                // Lượt mới đếm lại từ 0: cầu thang không bị hỏi.
                h.NewTurn();
                h.Confirmation.Answer = true;
                h.Ok(StairsTools.CreateStairs, Up);
                Assert.Single(h.Confirmation.Asked);
                Assert.Equal(new[] { WriteScope.Normal, WriteScope.StairsEdit }, h.Revit.CommittedScopes);
            }
        }
    }
}
