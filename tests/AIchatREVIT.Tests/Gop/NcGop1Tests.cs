using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Skills;
using AIchatREVIT.Tests.Mcp;
using AIchatREVIT.Tests.Skills;
using AIchatREVIT.Tests.Tools;
using AIchatREVIT.Tests.Tools.Nc0;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Gop
{
    /// <summary>
    /// Bước gộp G1 của đợt nâng cấp (09/12/2026): N1 (xoay, lật, phòng, lỗ mở), N2 (dầm, mái, cầu thang), N3 (view, sheet, bảng
    /// thống kê) cùng nằm trên một nhánh. Kiểm chỗ giao nhau mà test riêng của từng đợt không thấy: đủ nhóm theo đúng thứ tự
    /// chỗ giữ trong <see cref="ToolGroups"/>, không trùng tên lệnh hay tên tiếng Việt giữa các đợt, và danh sách lệnh MCP thật
    /// (kể cả hai lệnh Skill vẽ) vẫn dưới trần độ dài.
    /// </summary>
    public sealed class NcGop1Tests
    {
        private static readonly string[] GroupOrder =
        {
            "core",
            "nc1-transform", "nc1-room", "nc1-opening",
            "nc2-beam", "nc2-roof", "nc2-stairs",
            "nc3-view", "nc3-sheet", "nc3-schedule",
        };

        private static readonly string[] Lot1Tools =
        {
            "rotate_elements", "mirror_elements", "create_rooms", "list_rooms", "create_openings",
            "create_beams", "create_roof", "create_stairs",
            "list_views", "create_views", "create_sheets", "create_schedule",
        };

        [Fact]
        public void Catalog_IsTheOld16ThenN1N2N3_InTheOrderOfTheirPlaceholders()
        {
            // Nhóm của các đợt sau (N4…) sẽ nối vào cuối: chỉ so phần đầu để G2, G3 không phải sửa test này.
            Assert.Equal(GroupOrder, ToolGroups.All.Take(GroupOrder.Length).Select(g => g.Name));

            List<ToolSpec> tools = ToolCatalog.CreateAll().ToList();
            Assert.Equal(16, ToolGroups.All[0].Tools.Count);
            Assert.Equal(Lot1Tools, tools.Skip(16).Take(Lot1Tools.Length).Select(t => t.Name));
            Assert.Equal(tools.Count, tools.Select(t => t.Name).Distinct(StringComparer.Ordinal).Count());
            Assert.Equal(tools.Count, ToolNames.All.Count);

            // Tên tiếng Việt hiện ở dòng trạng thái khung chat: hai lệnh của hai đợt trùng tên thì khách không phân biệt được.
            List<string> display = ToolGroups.All.SelectMany(g => g.Tools).Select(t => t.DisplayName).ToList();
            Assert.Equal(display.Count, display.Distinct(StringComparer.Ordinal).Count());

            // Lượt 1 thêm 2 lệnh đọc (list_rooms, list_views) và 10 lệnh ghi.
            List<ToolSpec> lot1 = tools.Skip(16).Take(Lot1Tools.Length).ToList();
            Assert.Equal(new[] { "list_rooms", "list_views" }, lot1.Where(t => !t.Writes).Select(t => t.Name));
            Assert.Equal(10, lot1.Count(t => t.Writes));
        }

        [Fact]
        public void TurnTotal_AddsUpAcrossBatches_DeclinedLeavesTheModelUnchanged_AndANewTurnStartsFromZero()
        {
            // Ngưỡng cộng dồn một lượt chat (bước test tổng thể) phải cộng cả lệnh của hai đợt khác nhau: 30 dầm (N2) rồi 21 lỗ
            // shaft (N1) là 51 > 50 nên lệnh thứ hai bị hỏi; khách bấm Không thì không có lỗ mở nào được tạo.
            int limit = SafetyLimits.ConfirmAboveTurnElementCount;
            int beams = limit - 20;
            int shafts = 21;
            using (var h = new ToolHarness())
            {
                h.Confirmation.Answer = false;
                string beamArgs = "{\"level\":\"Level 2\",\"beam_type\":\"300 x 600mm\",\"segments\":["
                    + string.Join(",", Enumerable.Range(0, beams).Select(i =>
                        "{\"start\":{\"x_mm\":" + (500000 + i * 1000) + ",\"y_mm\":0},\"end\":{\"x_mm\":" + (500000 + i * 1000) + ",\"y_mm\":6000}}"))
                    + "]}";
                string shaftArgs = "{\"openings\":["
                    + string.Join(",", Enumerable.Range(0, shafts).Select(i =>
                    {
                        int x = 600000 + i * 3000;
                        return "{\"kind\":\"shaft\",\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"boundary\":[{\"x_mm\":" + x + ",\"y_mm\":0},{\"x_mm\":"
                            + (x + 1000) + ",\"y_mm\":0},{\"x_mm\":" + (x + 1000) + ",\"y_mm\":1000},{\"x_mm\":" + x + ",\"y_mm\":1000}]}";
                    }))
                    + "]}";

                h.Ok(BeamTools.CreateBeams, beamArgs);
                Assert.Empty(h.Confirmation.Asked);

                int before = h.Revit.Elements.Count;
                h.Fail(OpeningTools.CreateOpenings, shaftArgs);
                WriteIntent asked = Assert.Single(h.Confirmation.Asked);
                Assert.Equal(OpeningTools.CreateOpenings, asked.ToolName);
                Assert.Equal(beams, asked.EarlierInTurn);
                Assert.Equal(shafts, asked.ElementCount);
                Assert.Equal(before, h.Revit.Elements.Count);

                h.NewTurn();
                h.Ok(OpeningTools.CreateOpenings, shaftArgs);
                Assert.Single(h.Confirmation.Asked);
                Assert.Equal(before + shafts, h.Revit.Elements.Count);
            }
        }

        [Fact]
        public async Task McpToolsList_WithTheSkillTools_HasEveryToolOnce_AndStaysUnderTheLengthCeiling()
        {
            using (var box = new SkillSandbox())
            using (var h = new ToolHarness())
            {
                IMcpToolProvider tools = new CompositeToolProvider(h.Service, new CommandLoggedTools(new SkillToolProvider(box.Library()), h.Log));
                using (var server = new McpHttpServer(tools, McpToken.FromValue(RawHttp.Token), new McpServerOptions()))
                {
                    server.Start();
                    HttpReply reply = await RawHttp.RpcAsync(server.Port, "tools/list");
                    Assert.Equal(200, reply.Status);

                    JsonValue list = reply.Json["result"]["tools"];
                    List<string> names = list.Items.Select(t => t["name"].AsString ?? string.Empty).ToList();
                    List<string> expected = ToolCatalog.CreateAll().Select(t => t.Name)
                        .Concat(new[] { SkillToolProvider.ListSkillsName, SkillToolProvider.ReadSkillName }).ToList();
                    Assert.Equal(expected, names);
                    foreach (string name in Lot1Tools)
                    {
                        Assert.Contains(name, names);
                    }

                    // Trần đo trên mảng lệnh Claude Code nhận (cả hai lệnh Skill vẽ), không chỉ danh mục lệnh Revit.
                    int length = list.ToJson().Length;
                    Assert.True(length < ToolListSnapshotTests.MaxToolListChars,
                        "tools/list qua MCP dài " + length + " ký tự, trần " + ToolListSnapshotTests.MaxToolListChars + ": rút gọn mô tả lệnh");
                }
            }
        }
    }
}
