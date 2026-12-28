using System;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Bước test quản lý thiết bị (bước 17): rà độc lập ba việc thêm của bước test tổng thể. Các ca dưới đây là chỗ cấy lỗi cho
    /// thấy bộ test cũ chưa giữ: phần tử gắn theo (cửa trên tường bị dời) cũng phải sửa được trong tài liệu workshared, và
    /// sao chép nhiều bản cộng dồn vào ngưỡng của lượt như mọi lệnh ghi.
    /// </summary>
    public sealed class Buoc15RaSoatTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();

        public void Dispose()
        {
            Assert.Empty(_h.Revit.WrongThreadCalls);
            _h.Dispose();
        }

        [Fact]
        public void MoveElements_DoorOnTheWallHeldByAnotherUser_IsRefusedBeforeAsking()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            _h.Ok(ToolNames.PlaceDoorWindow, "{\"kind\":\"door\",\"type\":\"0915 x 2134mm\",\"openings\":[{\"wall_id\":" + wall.Id + ",\"offset_mm\":1500}]}");
            FakeElement door = _h.Revit.Elements.Single(e => e.HostId == wall.Id);
            _h.Revit.OwnedByOthers[door.Id] = "lan";
            _h.Revit.Committed.Clear();
            string before = _h.Revit.Fingerprint();

            // Dời tường thì Revit dời cả cửa: cửa do người khác giữ thì phải từ chối rõ trước khi hỏi, không để Revit hỏng lúc commit.
            Assert.Contains("lan", _h.Fail(ToolNames.MoveElements, "{\"element_ids\":[" + wall.Id + "],\"dx_mm\":100}"));
            Assert.Equal(CommandOutcome.Refused, _h.Log.Last.Outcome);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Confirmation.Asked);
        }

        [Fact]
        public void MoveElements_WallAndItsDoorBothListed_CountTheDoorOnce()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            _h.Ok(ToolNames.PlaceDoorWindow, "{\"kind\":\"door\",\"type\":\"0915 x 2134mm\",\"openings\":[{\"wall_id\":" + wall.Id + ",\"offset_mm\":1500}]}");
            FakeElement door = _h.Revit.Elements.Single(e => e.HostId == wall.Id);

            JsonValue result = _h.Ok(ToolNames.MoveElements, "{\"element_ids\":[" + wall.Id + "," + door.Id + "],\"dx_mm\":500}");
            Assert.Equal(2, result["moved"].AsInt64);
            Assert.Equal(0, result["moved_along"].AsInt64);
            Assert.Equal(2, _h.Log.Last.ElementCount);
        }

        [Fact]
        public void CopyElements_ArraysInOneTurn_AddUp_AndTheCallThatCrossesTheTurnLimitIsAsked()
        {
            int limit = SafetyLimits.ConfirmAboveTurnElementCount;
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            FakeElement other = _h.Revit.AddWall(new XY(0, 1000), new XY(6000, 1000));
            int copies = (limit / 4) + 1; // hai tường × số bản: mỗi lệnh dưới ngưỡng, hai lệnh thì vượt
            Assert.InRange(copies, 1, ToolLimits.MaxCopies);
            Assert.True(2 * copies <= limit && 4 * copies > limit);
            string ids = wall.Id + "," + other.Id;
            _h.Confirmation.Answer = false;
            _h.Gate.BeginTurn();

            _h.Ok(ToolNames.CopyElements, "{\"element_ids\":[" + ids + "],\"dy_mm\":3000,\"copies\":" + copies + "}");
            Assert.Empty(_h.Confirmation.Asked);
            string before = _h.Revit.Fingerprint();

            // Chia nhỏ thành nhiều lệnh trong cùng lượt không lách được ngưỡng cộng dồn.
            Assert.Contains("already changed in this chat turn", _h.Fail(ToolNames.CopyElements, "{\"element_ids\":[" + ids + "],\"dy_mm\":-3000,\"copies\":" + copies + "}"));
            Assert.Single(_h.Confirmation.Asked);
            Assert.Equal(before, _h.Revit.Fingerprint());

            // Lượt chat mới (khách gửi tin) đếm lại từ 0.
            _h.Gate.BeginTurn();
            _h.Ok(ToolNames.CopyElements, "{\"element_ids\":[" + ids + "],\"dy_mm\":-3000,\"copies\":" + copies + "}");
            Assert.Single(_h.Confirmation.Asked);
        }
    }
}
