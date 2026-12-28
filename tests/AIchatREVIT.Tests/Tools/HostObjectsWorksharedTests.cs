using System;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Bước khép K1 của đợt nâng cấp 1 (lỗi bước test N1 chuyển sang): dời, sao chép, xoá riêng một cửa làm Revit sửa lỗ cắt trên
    /// tường chủ, nên <c>move_elements</c>, <c>copy_elements</c>, <c>delete_elements</c> kiểm workshared cả tường chủ qua hàm chung
    /// <see cref="IRevitBackend.HostObjectsOf"/> (như xoay / lật của N1), không cộng tường chủ vào số phần tử trong hộp hỏi lại.
    /// Chi tiết ở <c>docs/ban-giao/nc-khep-1.md</c>.
    /// </summary>
    public sealed class HostObjectsWorksharedTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();

        public void Dispose()
        {
            Assert.Empty(_h.Revit.WrongThreadCalls);
            _h.Dispose();
        }

        public static TheoryData<string, string> DoorAloneCommands() => new TheoryData<string, string>
        {
            { ToolNames.MoveElements, ",\"dx_mm\":500" },
            { ToolNames.CopyElements, ",\"dx_mm\":2000" },
            { ToolNames.DeleteElements, string.Empty },
        };

        [Theory]
        [MemberData(nameof(DoorAloneCommands))]
        public void DoorAlone_WhoseHostWallIsOwnedByAnotherUser_IsRefusedBeforeAskingOrWriting(string tool, string rest)
        {
            (FakeElement wall, FakeElement door) = WallWithDoor();
            _h.Revit.OwnedByOthers[wall.Id] = "lan";
            string before = _h.Revit.Fingerprint();
            int count = _h.Revit.Elements.Count;

            string error = _h.Fail(tool, "{\"element_ids\":[" + door.Id + "]" + rest + "}");

            Assert.Contains("lan", error);
            Assert.Contains(wall.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), error);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Equal(count, _h.Revit.Elements.Count);
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Confirmation.Asked);
        }

        [Theory]
        [MemberData(nameof(DoorAloneCommands))]
        public void DoorAlone_WhoseHostWallChangedInCentral_IsRefusedToo(string tool, string rest)
        {
            (FakeElement wall, FakeElement door) = WallWithDoor();
            _h.Revit.ChangedInCentral.Add(wall.Id);
            string before = _h.Revit.Fingerprint();

            _h.Fail(tool, "{\"element_ids\":[" + door.Id + "]" + rest + "}");

            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Confirmation.Asked);
        }

        [Theory]
        [MemberData(nameof(DoorAloneCommands))]
        public void DoorAlone_HostWallIsCheckedButNotCounted(string tool, string rest)
        {
            // Tường chủ chỉ kiểm workshared, không phải "thêm một phần tử bị dời / chép / xoá": hộp hỏi và nhật ký vẫn ghi 1.
            (FakeElement wall, FakeElement door) = WallWithDoor();

            _h.Ok(tool, "{\"element_ids\":[" + door.Id + "]" + rest + "}");

            Assert.Equal(new[] { ToolNames.TransactionName(tool) }, _h.Revit.Committed);
            Assert.Equal(1, _h.Log.Last.ElementCount);
            if (tool == ToolNames.DeleteElements)
            {
                WriteIntent asked = Assert.Single(_h.Confirmation.Asked);
                Assert.Equal(1, asked.ElementCount);
                Assert.Contains(wall.Id, asked.ElementIds);
                Assert.Null(_h.Revit.Elements.FirstOrDefault(e => e.Id == door.Id));
                Assert.NotNull(_h.Revit.Elements.FirstOrDefault(e => e.Id == wall.Id));
            }
        }

        [Theory]
        [MemberData(nameof(DoorAloneCommands))]
        public void WallWithItsDoor_TheWallItselfIsNotCheckedTwice_AndAColumnDoesNotCheckItsLevel(string tool, string rest)
        {
            // Tường có trong danh sách thì không là "phần tử chủ thêm"; cột đặt theo tầng không kiểm tầng (tầng thường do nhóm
            // "Shared Levels and Grids" giữ, kiểm tầng sẽ chặn oan).
            (FakeElement wall, FakeElement door) = WallWithDoor();
            FakeElement column = _h.Revit.AddElement("Structural Columns", "M_Concrete-Rectangular-Column: 300 x 450mm", 1, new XY(_h.Revit.Mm(9000), _h.Revit.Mm(3000)));
            _h.Revit.OwnedByOthers[1] = "lan";

            // Revit giả chỉ cho đọc trên luồng chính giả (như Revit thật).
            _h.Main.RunAndWait(() =>
            {
                Assert.Empty(_h.Revit.HostObjectsOf(new[] { wall.Id, door.Id }));
                Assert.Empty(_h.Revit.HostObjectsOf(new[] { column.Id }));
                Assert.Equal(new[] { wall.Id }, _h.Revit.HostObjectsOf(new[] { door.Id, door.Id }));
            });

            _h.Ok(tool, "{\"element_ids\":[" + column.Id + "]" + rest + "}");
            Assert.Equal(new[] { ToolNames.TransactionName(tool) }, _h.Revit.Committed);
        }

        [Fact]
        public void MoveWall_WhoseDoorIsOwnedByAnotherUser_IsStillRefused()
        {
            // Đường cũ (phần tử đi theo) vẫn giữ sau khi thêm tường chủ.
            (FakeElement wall, FakeElement door) = WallWithDoor();
            _h.Revit.OwnedByOthers[door.Id] = "lan";
            string before = _h.Revit.Fingerprint();

            string error = _h.Fail(ToolNames.MoveElements, "{\"element_ids\":[" + wall.Id + "],\"dx_mm\":500}");

            Assert.Contains("lan", error);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
        }

        private (FakeElement Wall, FakeElement Door) WallWithDoor()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            _h.Ok(ToolNames.PlaceDoorWindow, "{\"kind\":\"door\",\"type\":\"0915 x 2134mm\",\"openings\":[{\"wall_id\":" + wall.Id + ",\"offset_mm\":1500}]}");
            _h.Revit.Committed.Clear();
            _h.Confirmation.Asked.Clear();
            _h.NewTurn();
            return (wall, _h.Revit.Elements.Single(e => e.Category == "Doors" && e.HostId == wall.Id));
        }
    }
}
