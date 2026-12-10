using System;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.M3
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M3: lệnh <c>create_spiral_stairs</c> trên Revit giả (cổng an toàn thật). Loại thang giả mặc định: bậc
    /// cao tối đa 190 mm, mặt bậc 250 mm, rộng 1000 mm; Level 1 → Level 2 cao 4000 mm: 22 bậc, 21 mặt bậc. Revit giả đổi góc với hệ
    /// số lạ (<see cref="FakeUnits.Angle"/>) để bắt việc tự nhân π/180: góc nội bộ dùng như radian khi tính cung.
    /// </summary>
    public sealed class M3SpiralTests
    {
        private const string Spiral = "{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"center\":{\"x_mm\":5000,\"y_mm\":5000},\"radius_mm\":1000,\"start_angle_deg\":0";

        [Fact]
        public void SpiralStairs_AreOneUndoStep_WithTheAngleComputedFromTheRisers()
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();
                JsonValue result = h.Ok(StairsSpiralTools.CreateSpiralStairs, Spiral + "}");

                // Góc quay = 21 mặt bậc × 250 mm / bán kính 1000 mm (radian), đọc ra độ qua bộ đổi đơn vị.
                double included = 21 * 250.0 / 1000;
                Assert.Equal(22, result["risers"].AsInt64);
                Assert.Equal(Math.Round(4000.0 / 22, 1), result["riser_height_mm"].AsDouble);
                Assert.Equal(250, result["tread_depth_mm"].AsDouble);
                Assert.Equal(4000, result["height_mm"].AsDouble);
                Assert.Equal(1000, result["radius_mm"].AsDouble);
                Assert.Equal(1000, result["width_mm"].AsDouble);
                Assert.Equal(0, result["start_angle_deg"].AsDouble);
                Assert.Equal(Math.Round(included / FakeUnits.Angle, 1), result["included_angle_deg"].AsDouble);
                Assert.Equal(Math.Round(included / FakeUnits.Angle, 1), result["end_angle_deg"].AsDouble);
                Assert.Equal(false, result["clockwise"].AsBoolean);
                Assert.Equal(5000, result["center"]["x_mm"].AsDouble);
                Assert.Equal(6000, result["start"]["x_mm"].AsDouble);
                Assert.Equal(5000, result["start"]["y_mm"].AsDouble);
                Assert.Equal(Math.Round(5000 + (1000 * Math.Cos(included)), 1), result["end"]["x_mm"].AsDouble);
                Assert.Equal(Math.Round(5000 + (1000 * Math.Sin(included)), 1), result["end"]["y_mm"].AsDouble);
                Assert.Equal("Assembled Stair: 190mm max riser 250mm going", result["stairs_type"].AsString);
                Assert.Equal(0, result["railings"].AsInt64);
                Assert.Contains("AIchatREVIT: create_spiral_stairs", result["undo"].AsString);

                Assert.Equal(new[] { ToolNames.TransactionName(StairsSpiralTools.CreateSpiralStairs) }, h.Revit.Committed);
                Assert.Equal(new[] { WriteScope.StairsEdit }, h.Revit.CommittedScopes);
                Assert.Equal(1, h.Revit.UndoSteps);
                FakeElement stairs = Assert.Single(h.Revit.ElementsOf("Stairs"));
                Assert.Equal("spiral", stairs.Extra["m3.kind"]);
                Assert.Equal(h.Revit.Mm(1000), (double)stairs.Extra["m3.radius"]!, 9);
                Assert.Equal(2L, stairs.TopLevelId);
                Assert.Equal(1, h.Log.Last.ElementCount);

                Assert.Equal(ToolNames.TransactionName(StairsSpiralTools.CreateSpiralStairs), h.Revit.Undo());
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Revit.WrongThreadCalls);
            }
        }

        [Fact]
        public void Clockwise_StartAngle_Width_AndTheChosenType_AreUsed()
        {
            using (var h = new ToolHarness())
            {
                TypeInfo steep = h.Revit.AddType(TypeKind.Stairs, "Monolithic Stair", "200mm max riser 280mm going", "Stairs");
                h.Revit.Nc2StairsRules[steep.Id] = (200, 280, 1100);
                JsonValue result = h.Ok(StairsSpiralTools.CreateSpiralStairs, Spiral.Replace("\"radius_mm\":1000", "\"radius_mm\":1500").Replace("\"start_angle_deg\":0", "\"start_angle_deg\":90")
                    + ",\"clockwise\":true,\"width_mm\":1200,\"stairs_type\":\"Monolithic Stair: 200mm max riser 280mm going\"}");

                double start = 90 * FakeUnits.Angle;
                double included = 19 * 280.0 / 1500;
                Assert.Equal(20, result["risers"].AsInt64);
                Assert.Equal(280, result["tread_depth_mm"].AsDouble);
                Assert.Equal(1200, result["width_mm"].AsDouble);
                Assert.Equal(true, result["clockwise"].AsBoolean);
                Assert.Equal(90, result["start_angle_deg"].AsDouble);
                Assert.Equal(Math.Round((start - included) / FakeUnits.Angle, 1), result["end_angle_deg"].AsDouble);
                Assert.Equal(Math.Round(5000 + (1500 * Math.Cos(start)), 1), result["start"]["x_mm"].AsDouble);
                Assert.Equal(Math.Round(5000 + (1500 * Math.Sin(start - included)), 1), result["end"]["y_mm"].AsDouble);
                FakeElement stairs = Assert.Single(h.Revit.ElementsOf("Stairs"));
                Assert.Equal(true, stairs.Extra["m3.clockwise"]);
                Assert.Equal(steep.Id, stairs.TypeId);
                Assert.Equal(h.Revit.Mm(1200), stairs.Value, 9);
            }
        }

        [Fact]
        public void MoreThanOneTurn_IsRefused_WithTheSmallestRadius()
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();
                string error = h.Fail(StairsSpiralTools.CreateSpiralStairs, Spiral.Replace("\"radius_mm\":1000", "\"radius_mm\":600") + ",\"width_mm\":600}");
                Assert.Contains("needs 22 risers", error);
                Assert.Contains("more than 360°", error);

                // Bán kính tối thiểu = 21 × 250 / góc tối đa (360° đổi qua bộ đổi đơn vị).
                double minRadius = Math.Ceiling(21 * 250 / (360 * FakeUnits.Angle));
                Assert.Contains("at least " + minRadius + " mm", error);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Revit.Committed);
                Assert.Equal(0, h.Revit.UndoSteps);

                // Bán kính gợi ý thì được.
                h.Ok(StairsSpiralTools.CreateSpiralStairs, Spiral.Replace("\"radius_mm\":1000", "\"radius_mm\":" + minRadius) + ",\"width_mm\":600}");
            }
        }

        [Fact]
        public void BadArguments_AreRefused_BeforeTheGate_WithHints()
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();
                Assert.Contains("must be at least 500", h.Fail(StairsSpiralTools.CreateSpiralStairs, Spiral.Replace("\"radius_mm\":1000", "\"radius_mm\":499") + "}"));
                Assert.Contains("must be at most 10000", h.Fail(StairsSpiralTools.CreateSpiralStairs, Spiral.Replace("\"radius_mm\":1000", "\"radius_mm\":10001") + "}"));
                Assert.Contains("too small for width_mm 2000", h.Fail(StairsSpiralTools.CreateSpiralStairs, Spiral + ",\"width_mm\":2000}"));
                Assert.Contains("width_mm must be between 600 and 3000", h.Fail(StairsSpiralTools.CreateSpiralStairs, Spiral + ",\"width_mm\":500}"));
                Assert.Contains("start_angle_deg must be between -360 and 360", h.Fail(StairsSpiralTools.CreateSpiralStairs, Spiral.Replace("\"start_angle_deg\":0", "\"start_angle_deg\":400") + "}"));
                Assert.Contains("coordinates must be within", h.Fail(StairsSpiralTools.CreateSpiralStairs, Spiral.Replace("\"x_mm\":5000", "\"x_mm\":2e9") + "}"));
                Assert.Contains("is not above base_level", h.Fail(StairsSpiralTools.CreateSpiralStairs, Spiral.Replace("\"top_level\":\"Level 2\"", "\"top_level\":\"Level 1\"") + "}"));
                string type = h.Fail(StairsSpiralTools.CreateSpiralStairs, Spiral + ",\"stairs_type\":\"Spiral\"}");
                Assert.Contains("Assembled Stair: 190mm max riser 250mm going", type);
                Assert.Contains("list_types", type);
                Assert.Contains("unknown property", h.Fail(StairsSpiralTools.CreateSpiralStairs, Spiral + ",\"included_angle_deg\":270}"));
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Confirmation.Asked);
                Assert.Empty(h.Revit.Committed);
                Assert.Empty(h.Revit.RolledBack);
            }
        }

        [Fact]
        public void FailureHalfway_LeavesNothing_AndADeclinedGate_ChangesNothing()
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();

                // Lỗi sau khi đã thêm cầu thang (bước dựng thứ hai): cả scope huỷ.
                h.Revit.FailAtWrite = 2;
                h.Fail(StairsSpiralTools.CreateSpiralStairs, Spiral + "}");
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Equal(new[] { ToolNames.TransactionName(StairsSpiralTools.CreateSpiralStairs) }, h.Revit.RolledBack);
                Assert.Empty(h.Revit.Committed);
                Assert.Equal(0, h.Revit.UndoSteps);
                h.Revit.FailAtWrite = null;

                // Sau 50 phần tử trong lượt: cổng hỏi, khách bấm Không.
                h.NewTurn();
                h.Ok(BeamTools.CreateBeams, Nc2.Nc2BeamTests.Beams(SafetyLimits.ConfirmAboveTurnElementCount));
                string middle = h.Revit.Fingerprint();
                h.Confirmation.Answer = false;
                h.Fail(StairsSpiralTools.CreateSpiralStairs, Spiral + "}");
                WriteIntent asked = Assert.Single(h.Confirmation.Asked);
                Assert.Equal(WriteScope.StairsEdit, asked.Scope);
                Assert.Equal(1, asked.ElementCount);
                Assert.Equal("Vẽ 1 cầu thang xoắn bán kính 1000 mm từ Level 1 lên Level 2.", asked.Summary);
                Assert.Equal(middle, h.Revit.Fingerprint());
            }
        }
    }
}
