using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tests.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Nc1
{
    /// <summary>
    /// Đợt nâng cấp N1: năm lệnh có mặt đúng chỗ trong danh mục, đúng cờ, đúng tên tiếng Việt; trần số mục lấy từ
    /// <see cref="ToolLimits"/>; thử lách giới hạn; chạy qua HTTP thật trên 127.0.0.1.
    /// </summary>
    public sealed class Nc1CatalogTests
    {
        private static readonly string[] Nc1Tools =
        {
            TransformTools.RotateElements, TransformTools.MirrorElements, RoomTools.CreateRooms, RoomTools.ListRooms, OpeningTools.CreateOpenings,
        };

        [Fact]
        public void FiveTools_AreRegisteredRightAfterTheCoreGroup_WithFlagsAndVietnameseNames()
        {
            IReadOnlyList<ToolSpec> catalog = ToolCatalog.CreateAll();
            int core = CoreTools.Group.Tools.Count;
            Assert.Equal(Nc1Tools, catalog.Skip(core).Take(Nc1Tools.Length).Select(t => t.Name));
            Assert.Equal(new[] { "nc1-transform", "nc1-room", "nc1-opening" }, ToolGroups.All.Skip(1).Take(3).Select(g => g.Name));

            var expected = new Dictionary<string, (bool Writes, string Title)>
            {
                [TransformTools.RotateElements] = (true, "Xoay phần tử"),
                [TransformTools.MirrorElements] = (true, "Lật đối xứng phần tử"),
                [RoomTools.CreateRooms] = (true, "Tạo phòng"),
                [RoomTools.ListRooms] = (false, "Liệt kê phòng"),
                [OpeningTools.CreateOpenings] = (true, "Tạo lỗ mở"),
            };
            foreach (KeyValuePair<string, (bool Writes, string Title)> pair in expected)
            {
                ToolSpec tool = catalog.Single(t => t.Name == pair.Key);
                Assert.Equal(pair.Value.Writes, tool.Writes);
                Assert.False(tool.Destructive);
                Assert.Equal(pair.Value.Title, tool.Title);
                Assert.Equal(pair.Value.Title, ToolNames.DisplayNames[pair.Key]);
                Assert.Contains(pair.Key, ToolNames.All);
            }
        }

        [Fact]
        public void ListLimits_ComeFromToolLimits()
        {
            JsonValue Schema(string name) => ToolCatalog.CreateAll().Single(t => t.Name == name).Schema.ToJson();
            Assert.Equal((long?)ToolLimits.MaxTransformIds, Schema(TransformTools.RotateElements)["properties"]["element_ids"]["maxItems"].AsInt64);
            Assert.Equal((long?)ToolLimits.MaxTransformIds, Schema(TransformTools.MirrorElements)["properties"]["element_ids"]["maxItems"].AsInt64);
            Assert.Equal((long?)ToolLimits.MaxRooms, Schema(RoomTools.CreateRooms)["properties"]["rooms"]["maxItems"].AsInt64);
            Assert.Equal((long?)ToolLimits.MaxCutOpenings, Schema(OpeningTools.CreateOpenings)["properties"]["openings"]["maxItems"].AsInt64);
            Assert.Equal(ToolDefaults.MirrorKeepOriginal, Schema(TransformTools.MirrorElements)["properties"]["keep_original"]["default"].AsBoolean);
            Assert.Equal(500, ToolLimits.MaxTransformIds);
            Assert.Equal(100, ToolLimits.MaxCutOpenings);
            Assert.Equal(50, ToolLimits.MinOpeningSizeMm);
            Assert.Equal(200, ToolLimits.MaxRooms);
            Assert.True(ToolDefaults.MirrorKeepOriginal);
            Assert.True(ToolDefaults.RotateAboutSelectionCenter);
        }

        [Fact]
        public void LimitsCannotBeBypassed_TooManyItems_TooLargeAngles_OrExtraKeys()
        {
            using (var h = new ToolHarness())
            {
                string ids = string.Join(",", Enumerable.Range(1, ToolLimits.MaxTransformIds + 1));
                Assert.StartsWith("Invalid arguments", h.Fail(TransformTools.RotateElements, "{\"element_ids\":[" + ids + "],\"angle_deg\":10}"));
                Assert.StartsWith("Invalid arguments", h.Fail(TransformTools.MirrorElements, "{\"element_ids\":[" + ids + "],\"axis_grid\":\"A\"}"));
                Assert.StartsWith("Invalid arguments", h.Fail(TransformTools.RotateElements, "{\"element_ids\":[1],\"angle_deg\":-361}"));
                Assert.Contains("unknown property", h.Fail(TransformTools.RotateElements, "{\"element_ids\":[1],\"angle_deg\":10,\"confirm\":false}"));
                string rooms = string.Join(",", Enumerable.Range(0, ToolLimits.MaxRooms + 1).Select(i => "{\"point\":{\"x_mm\":" + i + ",\"y_mm\":0}}"));
                Assert.StartsWith("Invalid arguments", h.Fail(RoomTools.CreateRooms, "{\"level\":\"Level 1\",\"rooms\":[" + rooms + "]}"));
                string holes = string.Join(",", Enumerable.Range(0, ToolLimits.MaxCutOpenings + 1).Select(i => "{\"kind\":\"wall\",\"wall_id\":1,\"offset_mm\":1,\"width_mm\":100,\"height_mm\":100}"));
                Assert.StartsWith("Invalid arguments", h.Fail(OpeningTools.CreateOpenings, "{\"openings\":[" + holes + "]}"));
                Assert.StartsWith("Invalid arguments", h.Fail(OpeningTools.CreateOpenings, "{\"openings\":[{\"kind\":\"door\",\"wall_id\":1}]}"));
                Assert.Empty(h.Revit.Committed);
                Assert.Empty(h.Confirmation.Asked);
            }
        }

        [Fact]
        public void SplittingIntoSmallCalls_IsCountedTogether_ForRotateAndRooms()
        {
            // Cổng cộng dồn trong một lượt (bước test tổng thể) áp cho lệnh mới như lệnh cũ: 30 + 30 xoay thì lần hai bị hỏi.
            using (var h = new ToolHarness())
            {
                for (int call = 0; call < 2; call++)
                {
                    string ids = string.Join(",", Enumerable.Range(0, 30).Select(i => h.Revit.AddWall(new XY(i * 1000, call * 10000), new XY((i * 1000) + 500, call * 10000)).Id));
                    h.Ok(TransformTools.RotateElements, "{\"element_ids\":[" + ids + "],\"angle_deg\":90}");
                }

                WriteIntent asked = Assert.Single(h.Confirmation.Asked);
                Assert.Equal(30, asked.EarlierInTurn);
                Assert.Equal(TransformTools.RotateElements, asked.ToolName);
            }
        }

        [Fact]
        public async Task OverHttp_ToolsListHasTheFiveTools_AndRotateRoomsAndListRoomsRun()
        {
            using (var h = new ToolHarness())
            using (var server = new McpHttpServer(h.Service, McpToken.FromValue(RawHttp.Token)))
            {
                server.Start();
                HttpReply list = await RawHttp.RpcAsync(server.Port, "tools/list");
                List<string> names = list.Json["result"]["tools"].Items.Select(t => t["name"].AsString!).ToList();
                Assert.All(Nc1Tools, name => Assert.Contains(name, names));
                Assert.Equal(true, list.Json["result"]["tools"].Items.Single(t => t["name"].AsString == RoomTools.ListRooms)["annotations"]["readOnlyHint"].AsBoolean);

                h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
                h.Revit.AddWall(new XY(6000, 0), new XY(6000, 4000));
                h.Revit.AddWall(new XY(6000, 4000), new XY(0, 4000));
                FakeElement left = h.Revit.AddWall(new XY(0, 4000), new XY(0, 0));

                JsonValue rooms = await CallAsync(server, RoomTools.CreateRooms, "{\"level\":\"Level 1\",\"rooms\":[{\"point\":{\"x_mm\":3000,\"y_mm\":2000},\"name\":\"Kho\"}]}");
                Assert.Equal(24, rooms["rooms"][0]["area_m2"].AsDouble);
                JsonValue listed = await CallAsync(server, RoomTools.ListRooms, "{\"level\":\"Level 1\"}");
                Assert.Equal("Kho", listed["rooms"][0]["name"].AsString);
                JsonValue rotated = await CallAsync(server, TransformTools.RotateElements, "{\"element_ids\":[" + left.Id + "],\"angle_deg\":180,\"center\":{\"x_mm\":0,\"y_mm\":0}}");
                Assert.Equal(-4000, rotated["elements"][0]["start"]["y_mm"].AsDouble!.Value, 1);
                Assert.Equal(new[] { "AIchatREVIT: create_rooms", "AIchatREVIT: rotate_elements" }, h.Revit.Committed);
                Assert.Empty(h.Revit.WrongThreadCalls);
            }
        }

        private static async Task<JsonValue> CallAsync(McpHttpServer server, string tool, string arguments)
        {
            HttpReply reply = await RawHttp.RpcAsync(server.Port, "tools/call", JsonValue.NewObject().Add("name", tool).Add("arguments", JsonParser.Parse(arguments)));
            Assert.Equal(200, reply.Status);
            JsonValue result = reply.Json["result"];
            Assert.False(result["isError"].AsBoolean ?? false, result["content"][0]["text"].AsString);
            return JsonParser.Parse(result["content"][0]["text"].AsString!);
        }
    }
}
