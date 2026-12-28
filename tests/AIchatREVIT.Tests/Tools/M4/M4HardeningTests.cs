using System;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;
using Xunit.Abstractions;

namespace AIchatREVIT.Tests.Tools.M4
{
    /// <summary>
    /// Đợt nâng cấp 2, bước test M4: thử phá ba lệnh bằng tham số biên (số âm / 0 / quá lớn, sai kiểu, chuỗi dài hoặc có ký tự điều
    /// khiển, danh sách rỗng / quá dài, tầng không có), cộng dồn ngưỡng trong lượt, hai lần gọi nối nhau. Mọi ca bị từ chối phải
    /// không đổi mô hình, không mở Transaction.
    /// </summary>
    public sealed class M4HardeningTests
    {
        private readonly ITestOutputHelper _output;

        public M4HardeningTests(ITestOutputHelper output)
        {
            _output = output;
        }

        private const string Wall = "\"level\":\"Level 1\",\"curtain_type\":\"Storefront\",\"height_mm\":3000";

        private const string Shape = "\"shape\":[{\"u_mm\":0,\"z_mm\":3000},{\"u_mm\":6000,\"z_mm\":3000}]";

        [Theory]
        [InlineData("{" + Wall + ",\"segments\":[]}")]
        [InlineData("{" + Wall + ",\"segments\":[[[0,0],[6000,0],[9000,0]]]}")]
        [InlineData("{" + Wall + ",\"segments\":[[[0,0]]]}")]
        [InlineData("{" + Wall + ",\"segments\":[[[0,\"a\"],[6000,0]]]}")]
        [InlineData("{" + Wall + ",\"segments\":[[[0,null],[6000,0]]]}")]
        [InlineData("{" + Wall + ",\"segments\":[[[0,true],[6000,0]]]}")]
        [InlineData("{" + Wall + ",\"segments\":{\"a\":1}}")]
        [InlineData("{" + Wall + ",\"segments\":\"x\"}")]
        [InlineData("{" + Wall + ",\"segments\":[[[5,5],[5,5]]]}")]
        [InlineData("{" + Wall + ",\"segments\":[[[0,0],[1e999,0]]]}")]
        [InlineData("{\"level\":\"Level 1\",\"curtain_type\":\"Storefront\",\"height_mm\":0,\"segments\":[[[0,0],[6000,0]]]}")]
        [InlineData("{\"level\":\"Level 1\",\"curtain_type\":\"Storefront\",\"height_mm\":-3000,\"segments\":[[[0,0],[6000,0]]]}")]
        [InlineData("{\"level\":\"Level 1\",\"curtain_type\":\"Storefront\",\"height_mm\":1e12,\"segments\":[[[0,0],[6000,0]]]}")]
        [InlineData("{\"level\":\"Level 1\",\"curtain_type\":\"Storefront\",\"height_mm\":\"3000\",\"segments\":[[[0,0],[6000,0]]]}")]
        [InlineData("{" + Wall + ",\"base_offset_mm\":1e12,\"segments\":[[[0,0],[6000,0]]]}")]
        [InlineData("{" + Wall + ",\"base_offset_mm\":\"x\",\"segments\":[[[0,0],[6000,0]]]}")]
        [InlineData("{\"level\":\"Level 1\",\"curtain_type\":\"Storefront\",\"top_level\":\"Level 1\",\"segments\":[[[0,0],[6000,0]]]}")]
        [InlineData("{\"level\":\"Level 2\",\"curtain_type\":\"Storefront\",\"top_level\":\"Level 1\",\"segments\":[[[0,0],[6000,0]]]}")]
        [InlineData("{\"level\":\"No Level\",\"curtain_type\":\"Storefront\",\"height_mm\":3000,\"segments\":[[[0,0],[6000,0]]]}")]
        [InlineData("{\"level\":\"Level 1\\u0000\\u0007\",\"curtain_type\":\"Storefront\",\"height_mm\":3000,\"segments\":[[[0,0],[6000,0]]]}")]
        [InlineData("{\"curtain_type\":\"Storefront\",\"height_mm\":3000,\"segments\":[[[0,0],[6000,0]]]}")]
        [InlineData("{\"level\":\"Level 1\",\"height_mm\":3000,\"segments\":[[[0,0],[6000,0]]]}")]
        [InlineData("{" + Wall + ",\"segments\":[[[0,0],[6000,0]]],\"grid\":{}}")]
        [InlineData("{" + Wall + ",\"segments\":[[[0,0],[6000,0]]],\"grid\":[]}")]
        [InlineData("{" + Wall + ",\"segments\":[[[0,0],[6000,0]]],\"grid\":{\"vertical_spacing_mm\":0}}")]
        [InlineData("{" + Wall + ",\"segments\":[[[0,0],[6000,0]]],\"grid\":{\"vertical_spacing_mm\":-1500}}")]
        [InlineData("{" + Wall + ",\"segments\":[[[0,0],[6000,0]]],\"grid\":{\"horizontal_spacing_mm\":1e9}}")]
        [InlineData("{" + Wall + ",\"segments\":[[[0,0],[6000,0]]],\"grid\":{\"vertical_spacing_mm\":\"1500\"}}")]
        [InlineData("{" + Wall + ",\"segments\":[[[0,0],[6000,0]]],\"grid\":{\"vertical_spacing_mm\":1500,\"mullion_type\":\"No Such Mullion\"}}")]
        [InlineData("{" + Wall + ",\"segments\":[[[0,0],[6000,0]]],\"grid\":{\"vertical_spacing_mm\":1500,\"mullion_type\":\"Storefront\"}}")]
        public void CurtainWalls_BadInput_IsRefused_AndChangesNothing(string args)
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();
                string error = h.Fail(CurtainWallTools.CreateCurtainWalls, args);
                Assert.NotEmpty(error);
                Assert.Empty(h.Revit.Committed);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Equal(0, h.Revit.UndoSteps);
                Assert.Empty(h.Revit.WrongThreadCalls);
            }
        }

        [Fact]
        public void CurtainWalls_51Segments_AreRefused_50AreAccepted()
        {
            using (var h = new ToolHarness())
            {
                string Segments(int n) => string.Join(",", Enumerable.Range(0, n).Select(i => "[[0," + (i * 1000) + "],[500," + (i * 1000) + "]]"));
                Assert.NotEmpty(h.Fail(CurtainWallTools.CreateCurtainWalls, "{" + Wall + ",\"segments\":[" + Segments(ToolLimits.MaxCurtainWalls + 1) + "]}"));
                Assert.Empty(h.Revit.Committed);
                h.Confirmation.Answer = true;
                JsonValue ok = h.Ok(CurtainWallTools.CreateCurtainWalls, "{" + Wall + ",\"segments\":[" + Segments(ToolLimits.MaxCurtainWalls) + "]}");
                Assert.Equal(ToolLimits.MaxCurtainWalls, ok["created"].AsInt64);
                Assert.Equal(1, h.Revit.UndoSteps);
            }
        }

        [Fact]
        public void CurtainWalls_ExactlyTheLimitOfGridLines_IsAccepted_OneMoreIsRefused()
        {
            using (var h = new ToolHarness())
            {
                // 200 đường đứng: tường dài 200 × 300 + 5 mm (đường thứ 200 cách đầu kia 5 mm thì bị bỏ => dùng 200 × 300 + 20).
                h.Confirmation.Answer = true;
                JsonValue wall = h.Ok(CurtainWallTools.CreateCurtainWalls,
                    "{" + Wall + ",\"segments\":[[[0,0],[60020,0]]],\"grid\":{\"vertical_spacing_mm\":300}}")["walls"][0];
                Assert.Equal(200, wall["vertical_lines"].AsInt64);
                h.NewTurn();
                string error = h.Fail(CurtainWallTools.CreateCurtainWalls,
                    "{" + Wall + ",\"segments\":[[[0,1000],[60320,1000]]],\"grid\":{\"vertical_spacing_mm\":300}}");
                Assert.Contains("at most 200 per wall", error);
            }
        }

        [Fact]
        public void CurtainWalls_VerticalAndHorizontalLinesShareTheTrunk()
        {
            using (var h = new ToolHarness())
            {
                // 150 đứng + 51 ngang = 201 > 200 trên một tường.
                string error = h.Fail(CurtainWallTools.CreateCurtainWalls,
                    "{\"level\":\"Level 1\",\"curtain_type\":\"Storefront\",\"height_mm\":15500,\"segments\":[[[0,0],[45020,0]]],\"grid\":{\"vertical_spacing_mm\":300,\"horizontal_spacing_mm\":300}}");
                Assert.Contains("grid lines; at most 200 per wall", error);
                Assert.Empty(h.Revit.Committed);
            }
        }

        [Fact]
        public void CurtainWalls_TopLevelWithBaseOffset_GridHeightsFollowTheRealWallHeight()
        {
            using (var h = new ToolHarness())
            {
                // Level 2 cao hơn Level 1 4000; chân tường +1000 => cao 3000; ngang cách 1000 => 2 đường (1000, 2000), ô trên cùng 1000.
                JsonValue wall = h.Ok(CurtainWallTools.CreateCurtainWalls,
                    "{\"level\":\"Level 1\",\"curtain_type\":\"Storefront\",\"top_level\":\"Level 2\",\"base_offset_mm\":1000,\"segments\":[[[0,0],[2000,0]]],\"grid\":{\"horizontal_spacing_mm\":1000}}")["walls"][0];
                Assert.Equal(3000, wall["height_mm"].AsDouble);
                Assert.Equal(2, wall["horizontal_lines"].AsInt64);
                Assert.Equal(1000, wall["top_cell_height_mm"].AsDouble);
                Assert.Equal(3, wall["cells"].AsInt64);
            }
        }

        [Fact]
        public void CurtainWalls_TwoCallsInOneTurn_CountTogether_AndTheSecondAsks()
        {
            using (var h = new ToolHarness())
            {
                // Mỗi lệnh: 1 tường + 3 đường + 10 đố = 14 phần tử (6 m × 3 m, ô 1500). Lần 4 vượt 50 cộng dồn => hỏi.
                const string args = "{" + Wall + ",\"segments\":[[[0,0],[6000,0]]],\"grid\":{\"vertical_spacing_mm\":1500,\"horizontal_spacing_mm\":1500,\"mullion_type\":\"50 x 150mm\"}}";
                for (int i = 0; i < 3; i++)
                {
                    h.Ok(CurtainWallTools.CreateCurtainWalls, args);
                }

                Assert.Empty(h.Confirmation.Asked);
                h.Confirmation.Answer = false;
                string error = h.Fail(CurtainWallTools.CreateCurtainWalls, args);
                Assert.NotEmpty(error);
                Assert.Single(h.Confirmation.Asked);
                Assert.Equal(3, h.Revit.UndoSteps);
            }
        }

        [Theory]
        [InlineData("\"plane\":[[0,0],[6000,0]],\"shape\":[],\"extrude_from_mm\":0,\"extrude_to_mm\":1000")]
        [InlineData("\"plane\":[[0,0],[6000,0]],\"shape\":[{\"u_mm\":0},{\"u_mm\":6000,\"z_mm\":3000}],\"extrude_from_mm\":0,\"extrude_to_mm\":1000")]
        [InlineData("\"plane\":[[0,0],[6000,0]],\"shape\":[{\"u_mm\":\"0\",\"z_mm\":3000},{\"u_mm\":6000,\"z_mm\":3000}],\"extrude_from_mm\":0,\"extrude_to_mm\":1000")]
        [InlineData("\"plane\":[[0,0],[6000,0]],\"shape\":[{\"u_mm\":0,\"z_mm\":3000},{\"u_mm\":6000,\"z_mm\":3000,\"arc_through\":\"yes\"},{\"u_mm\":9000,\"z_mm\":3000}],\"extrude_from_mm\":0,\"extrude_to_mm\":1000")]
        [InlineData("\"plane\":[[0,0],[6000,0]],\"shape\":[{\"u_mm\":0,\"z_mm\":3000},{\"u_mm\":6000,\"z_mm\":1e12}],\"extrude_from_mm\":0,\"extrude_to_mm\":1000")]
        [InlineData("\"plane\":[[0,0],[6000,0]],\"shape\":[{\"u_mm\":-1e9,\"z_mm\":3000},{\"u_mm\":6000,\"z_mm\":3000}],\"extrude_from_mm\":0,\"extrude_to_mm\":1000")]
        [InlineData("\"plane\":[[0,0],[6000,0]]," + Shape + ",\"extrude_from_mm\":0,\"extrude_to_mm\":0")]
        [InlineData("\"plane\":[[0,0],[6000,0]]," + Shape + ",\"extrude_from_mm\":\"0\",\"extrude_to_mm\":1000")]
        [InlineData("\"plane\":[[0,0],[6000,0]]," + Shape + ",\"extrude_from_mm\":0")]
        [InlineData("\"plane\":[[0,0],[6000,0]]," + Shape + ",\"extrude_from_mm\":-1e9,\"extrude_to_mm\":1e9")]
        [InlineData("\"plane\":[[5,5],[5,5]]," + Shape + ",\"extrude_from_mm\":0,\"extrude_to_mm\":1000")]
        [InlineData("\"plane\":[[0,0],[1e999,0]]," + Shape + ",\"extrude_from_mm\":0,\"extrude_to_mm\":1000")]
        [InlineData("\"plane\":{\"start\":[0,0],\"end\":[6000,0]}," + Shape + ",\"extrude_from_mm\":0,\"extrude_to_mm\":1000")]
        [InlineData("" + Shape + ",\"extrude_from_mm\":0,\"extrude_to_mm\":1000")]
        [InlineData("\"plane\":[[0,0],[6000,0]],\"extrude_from_mm\":0,\"extrude_to_mm\":1000")]
        public void ExtrusionRoof_BadInput_IsRefused_AndChangesNothing(string part)
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();
                string error = h.Fail(ExtrusionRoofTools.CreateExtrusionRoof, "{\"level\":\"Level 1\"," + part + "}");
                Assert.NotEmpty(error);
                Assert.Empty(h.Revit.Committed);
                Assert.Empty(h.Revit.ElementsOf("Reference Planes"));
                Assert.Equal(before, h.Revit.Fingerprint());
            }
        }

        [Fact]
        public void ExtrusionRoof_51Points_NoLevel_ControlCharacters_AreRefused()
        {
            using (var h = new ToolHarness())
            {
                string points = string.Join(",", Enumerable.Range(0, ToolLimits.MaxRoofProfilePoints + 1).Select(i => "{\"u_mm\":" + (i * 100) + ",\"z_mm\":" + (3000 + (i * 10)) + "}"));
                Assert.NotEmpty(h.Fail(ExtrusionRoofTools.CreateExtrusionRoof,
                    "{\"level\":\"Level 1\",\"plane\":[[0,0],[6000,0]],\"shape\":[" + points + "],\"extrude_from_mm\":0,\"extrude_to_mm\":1000}"));
                Assert.NotEmpty(h.Fail(ExtrusionRoofTools.CreateExtrusionRoof,
                    "{\"level\":\"Nope\",\"plane\":[[0,0],[6000,0]]," + Shape + ",\"extrude_from_mm\":0,\"extrude_to_mm\":1000}"));
                Assert.NotEmpty(h.Fail(ExtrusionRoofTools.CreateExtrusionRoof,
                    "{\"level\":\"Level 1\",\"roof_type\":\"Basic\\u0000Roof\\u001b[31m\",\"plane\":[[0,0],[6000,0]]," + Shape + ",\"extrude_from_mm\":0,\"extrude_to_mm\":1000}"));
                Assert.Empty(h.Revit.Committed);
                Assert.Empty(h.Revit.ElementsOf("Reference Planes"));

                // đúng 50 điểm thì qua (đa tuyến tăng dần, không tự cắt)
                string fifty = string.Join(",", Enumerable.Range(0, ToolLimits.MaxRoofProfilePoints).Select(i => "{\"u_mm\":" + (i * 100) + ",\"z_mm\":" + (3000 + (i * 10)) + "}"));
                h.Ok(ExtrusionRoofTools.CreateExtrusionRoof,
                    "{\"level\":\"Level 1\",\"plane\":[[0,0],[6000,0]],\"shape\":[" + fifty + "],\"extrude_from_mm\":0,\"extrude_to_mm\":1000}");
            }
        }

        [Fact]
        public void ExtrusionRoof_ReferencePlaneNumbers_SkipUsedOnes_AndUndoFreesTheNumber()
        {
            using (var h = new ToolHarness())
            {
                string args = "{\"level\":\"Level 1\",\"plane\":[[0,0],[6000,0]]," + Shape + ",\"extrude_from_mm\":0,\"extrude_to_mm\":1000}";
                Assert.Equal("AIchatREVIT roof 1", h.Ok(ExtrusionRoofTools.CreateExtrusionRoof, args)["reference_plane"].AsString);
                Assert.Equal("AIchatREVIT roof 2", h.Ok(ExtrusionRoofTools.CreateExtrusionRoof, args)["reference_plane"].AsString);
                h.Revit.Undo();
                Assert.Equal("AIchatREVIT roof 2", h.Ok(ExtrusionRoofTools.CreateExtrusionRoof, args)["reference_plane"].AsString);
                Assert.Equal(2, h.Revit.ElementsOf("Roofs").Count());
                Assert.Equal(2, h.Revit.ElementsOf("Reference Planes").Count());
            }
        }

        [Theory]
        [InlineData("[]")]
        [InlineData("[[[0,0],[0,5000],[0,9000]]]")]
        [InlineData("[[[0,0]]]")]
        [InlineData("[[[0,\"x\"],[0,5000]]]")]
        [InlineData("[[[0,0],[0,0]]]")]
        [InlineData("[[[0,0],[1e12,0]]]")]
        [InlineData("[{\"start\":[0,0],\"end\":[0,5000]}]")]
        [InlineData("[[[0,0],[0,5000]],null]")]
        [InlineData("\"x\"")]
        public void RoomSeparation_BadInput_IsRefused_AndChangesNothing(string lines)
        {
            using (var h = new ToolHarness())
            {
                h.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "Level 1", 1);
                string before = h.Revit.Fingerprint();
                Assert.NotEmpty(h.Fail(RoomSeparationTools.CreateRoomSeparationLines, "{\"level\":\"Level 1\",\"lines\":" + lines + "}"));
                Assert.Empty(h.Revit.Committed);
                Assert.Equal(before, h.Revit.Fingerprint());
            }
        }

        [Fact]
        public void RoomSeparation_200Lines_AreOneUndoStep_AndTheDeclaredCountIs201()
        {
            // 200 đường là lô lớn nhất: trên CI Windows đang tải nặng, hạn chờ xong 20 giây (giờ thật) của ToolHarness bị vượt dù
            // lệnh vẫn đúng. Chỉ test này nới hạn (vẫn dưới mốc báo treo 5 phút); mặc định của harness và add-in giữ nguyên.
            using (var h = new ToolHarness(finishTimeout: TimeSpan.FromSeconds(120)))
            {
                h.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "Level 1", 1);
                h.Confirmation.Answer = true;
                string lines = string.Join(",", Enumerable.Range(0, ToolLimits.MaxRoomSeparationLines).Select(i => "[[" + (i * 100) + ",0],[" + (i * 100) + ",1000]]"));
                Stopwatch watch = Stopwatch.StartNew();
                JsonValue result = h.Ok(RoomSeparationTools.CreateRoomSeparationLines, "{\"level\":\"Level 1\",\"lines\":[" + lines + "]}");
                _output.WriteLine("Gọi 200 đường phân phòng mất " + watch.ElapsedMilliseconds + " ms");
                Assert.Equal(200, result["created"].AsInt64);
                Assert.Equal(201, h.Log.Last.ElementCount);
                Assert.Equal(201, h.Revit.ElementsOf(FakeRevit.M4RoomSeparationCategory).Count() + h.Revit.ElementsOf("Sketch Planes").Count());
                Assert.Equal(1, h.Revit.UndoSteps);
            }
        }

        [Fact]
        public void RoomSeparation_TwoSeparateCalls_MakeTwoSketchPlanes_AndTwoUndoSteps()
        {
            using (var h = new ToolHarness())
            {
                h.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "Level 1", 1);
                h.Ok(RoomSeparationTools.CreateRoomSeparationLines, "{\"level\":\"Level 1\",\"lines\":[[[0,0],[0,5000]]]}");
                h.Ok(RoomSeparationTools.CreateRoomSeparationLines, "{\"level\":\"Level 1\",\"lines\":[[[0,0],[0,5000]]]}");
                Assert.Equal(2, h.Revit.ElementsOf("Sketch Planes").Count());
                Assert.Equal(2, h.Revit.UndoSteps);
            }
        }

        private static string Box(int x, int y, int w, int h) => "{\"level\":\"Level 1\",\"segments\":["
            + "{\"start\":{\"x_mm\":" + x + ",\"y_mm\":" + y + "},\"end\":{\"x_mm\":" + (x + w) + ",\"y_mm\":" + y + "}},"
            + "{\"start\":{\"x_mm\":" + (x + w) + ",\"y_mm\":" + y + "},\"end\":{\"x_mm\":" + (x + w) + ",\"y_mm\":" + (y + h) + "}},"
            + "{\"start\":{\"x_mm\":" + (x + w) + ",\"y_mm\":" + (y + h) + "},\"end\":{\"x_mm\":" + x + ",\"y_mm\":" + (y + h) + "}},"
            + "{\"start\":{\"x_mm\":" + x + ",\"y_mm\":" + (y + h) + "},\"end\":{\"x_mm\":" + x + ",\"y_mm\":" + y + "}}]}";

        [Fact]
        public void RoomSeparation_OnlyReportsWhatChanged_NotUntouchedRoomsOrOldOpenAreas()
        {
            using (var h = new ToolHarness())
            {
                h.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "Level 1", 1);
                h.Ok(ToolNames.CreateWalls, Box(0, 0, 8000, 5000));      // hộp A, 40 m², sẽ có phòng và bị chia
                h.Ok(ToolNames.CreateWalls, Box(20000, 0, 4000, 3000));  // hộp B, 12 m², kín nhưng chưa có phòng (không đổi)
                h.Ok(ToolNames.CreateWalls, Box(30000, 0, 4000, 3000));  // hộp C, 12 m², có phòng (không đổi)
                h.Ok(RoomTools.CreateRooms, "{\"level\":\"Level 1\",\"rooms\":[{\"point\":{\"x_mm\":2000,\"y_mm\":2500},\"name\":\"A\"},{\"point\":{\"x_mm\":32000,\"y_mm\":1500},\"name\":\"C\"}]}");

                JsonValue result = h.Ok(RoomSeparationTools.CreateRoomSeparationLines, "{\"level\":\"Level 1\",\"lines\":[[[5000,0],[5000,5000]]]}");
                JsonValue changed = Assert.Single(result["rooms_changed"].Items);
                Assert.Equal("A", changed["name"].AsString);
                JsonValue fresh = Assert.Single(result["new_areas_without_room"].Items);
                Assert.Equal(15, fresh["area_m2"].AsDouble);
            }
        }

        [Fact]
        public void TheFloorPlanInUse_IsPreferred_ForRoofPlaneAndSeparationLines()
        {
            using (var h = new ToolHarness())
            {
                h.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "A first", 1);
                FakeElement inUse = h.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "Z in use", 1);
                inUse.Extra["nc3.active"] = true;
                h.Ok(ExtrusionRoofTools.CreateExtrusionRoof, M4ExtrusionRoofTests.Barrel);
                Assert.Equal(inUse.Id, h.Revit.M4LastRoof!.ViewId);
                Assert.Equal("Z in use", h.Ok(RoomSeparationTools.CreateRoomSeparationLines, "{\"level\":\"Level 1\",\"lines\":[[[0,0],[0,5000]]]}")["view"].AsString);
            }
        }

        [Fact]
        public void RevitWriterM4_ChecksGridDirection_AndTheLineCount_AndKeepsVerticalOppositeToHorizontal()
        {
            string writer = M4StaticTests.Code("src", "AIchatREVIT.Tools", "RevitWriter.M4.cs");
            // Hướng đường lưới: vừa thêm phải trả về, sai hướng thì ném lỗi (rollback).
            Assert.Matches(new Regex(@"if \(isVertical != vertical\)\s*\{\s*throw new ToolException\("), writer);
            Assert.Matches(new Regex(@"if \(line == null\)\s*\{\s*throw new ToolException\("), writer);
            // Đường đứng và đường ngang luôn khác hướng U / V (đổi hằng M4VerticalIsU là đủ khi thử tay thấy ngược).
            Assert.Contains("grid.AddGridLine(M4VerticalIsU, point, false), vertical: true", writer);
            Assert.Contains("grid.AddGridLine(!M4VerticalIsU, point, false), vertical: false", writer);
            // Số đường Revit tạo phải bằng số đường lệnh gửi.
            Assert.Matches(new Regex(@"lines == null \|\| lines\.Size != request\.Starts\.Count\)\s*\{\s*throw new ToolException\("), writer);
        }
    }
}
