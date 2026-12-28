using System;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using AIchatREVIT.Tests.Tools.Lv1Rs;
using Xunit;

namespace AIchatREVIT.Tests.Tools.FbDungThu
{
    /// <summary>Test độc lập cho lỗi dùng thử S3 (<c>copy_elements to_level</c>), trên Revit giả.</summary>
    public sealed class FbS3AttackTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();

        public void Dispose() => _h.Dispose();

        private FakeRevit R => _h.Revit;

        private long Level3() => _h.Ok(ToolNames.CreateLevel, "{\"levels\":[{\"elevation_mm\":8000,\"name\":\"Level 3\"}]}") is JsonValue
            ? R.Levels.Single(l => l.Name == "Level 3").Id : 0;

        private JsonValue Copy(long id, string level) => _h.Ok(ToolNames.CopyElements, "{\"element_ids\":[" + id + "],\"to_level\":\"" + level + "\"}");

        private FakeElement CopyOf(JsonValue result) => R.Find(result["elements"][0]["id"].AsInt64!.Value)!;

        private FakeElement Column(long baseLevel, long topLevel, double topOffsetMm, string category = "Structural Columns")
        {
            FakeElement column = R.AddElement(category, "UC: 305x305", baseLevel, new XY(0, 0), new XY(0, 0));
            column.TopLevelId = topLevel;
            column.Extra["lv1l1.topOffset"] = R.Mm(topOffsetMm);
            return column;
        }

        /// <summary>Mã trước đợt sửa giữ đỉnh ở chính tầng đích; bản sửa S3 đẩy sang tầng trên với độ lệch âm.</summary>
        [Theory]
        [InlineData("Columns")]
        [InlineData("Structural Columns")]
        public void Column_WhoseTopIsItsOwnBaseLevel_KeepsThatShapeOnTheTargetLevel(string category)
        {
            Level3();
            FakeElement column = Column(1, 1, 3000, category);

            FakeElement copy = CopyOf(Copy(column.Id, "Level 2"));

            Assert.Equal(2, copy.LevelId);
            Assert.Equal(2, copy.TopLevelId);
            Assert.Equal(R.Mm(3000), (double)copy.Extra["lv1l1.topOffset"]!, 9);
        }

        [Fact]
        public void Column_ToTheTopLevel_AndBackDown_KeepsItsHeight()
        {
            FakeElement column = Column(1, 2, 0);
            FakeElement up = CopyOf(Copy(column.Id, "Level 2"));
            Assert.Equal(2, up.TopLevelId);
            Assert.Equal(R.Mm(4000), (double)up.Extra["lv1l1.topOffset"]!, 9);

            // Xuống lại: đỉnh gắn tầng chân + 4000 (như mã trước đợt sửa), cao bằng cột gốc.
            FakeElement down = CopyOf(Copy(up.Id, "Level 1"));
            Assert.Equal(1, down.LevelId);
            Assert.Equal(1, down.TopLevelId);
            Assert.Equal(R.Mm(4000), (double)down.Extra["lv1l1.topOffset"]!, 9);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Wall_CopiedDown_KeepsOffsetsAndHeight(bool relevels)
        {
            R.RevitRelevelsOnCopy = relevels;
            Level3();
            FakeElement wall = R.AddWall(new XY(0, 0), new XY(6000, 0));
            wall.LevelId = 2;
            wall.TopLevelId = R.Levels.Single(l => l.Name == "Level 3").Id;
            wall.Z = R.Mm(-200);
            wall.Extra["lv1l1.topOffset"] = R.Mm(-500);

            FakeElement copy = CopyOf(Copy(wall.Id, "Level 1"));

            Assert.Equal(1, copy.LevelId);
            Assert.Equal(2, copy.TopLevelId);
            Assert.Equal(R.Mm(-200), copy.Z, 9);
            Assert.Equal(R.Mm(-500), (double)copy.Extra["lv1l1.topOffset"]!, 9);
        }

        [Fact]
        public void TwoWallsOnDifferentLevels_OneCommand_EachKeepsItsOffset()
        {
            Level3();
            FakeElement low = R.AddWall(new XY(0, 0), new XY(6000, 0));
            FakeElement high = R.AddWall(new XY(0, 3000), new XY(6000, 3000));
            high.LevelId = 2;
            high.Z = R.Mm(300);
            long third = R.Levels.Single(l => l.Name == "Level 3").Id;

            JsonValue result = _h.Ok(ToolNames.CopyElements, "{\"element_ids\":[" + low.Id + "," + high.Id + "],\"to_level\":\"Level 3\",\"dx_mm\":500}");

            Assert.Equal(2, result["created"].AsInt64);
            Assert.Equal(new[] { 0d, 300d }, R.Elements.Where(e => e.Category == "Walls" && e.LevelId == third).Select(e => Math.Round(e.Z / R.Mm(1), 6)).OrderBy(z => z).ToArray());
            Assert.Single(R.Committed, c => c == "AIchatREVIT: copy_elements");
        }

        [Fact]
        public void CopiesWithToLevel_IsRefused_BeforeAnything()
        {
            FakeElement wall = R.AddWall(new XY(0, 0), new XY(6000, 0));
            string before = R.Fingerprint();
            string error = _h.Fail(ToolNames.CopyElements, "{\"element_ids\":[" + wall.Id + "],\"to_level\":\"Level 2\",\"copies\":2}");
            Assert.Contains("exactly one copy", error);
            Assert.Equal(before, R.Fingerprint());
        }

        /// <summary>Đường nét khách chọn: mã trước đợt sửa từ chối; bản sửa S3 bỏ qua mọi đường nên chép mà không gắn lại tầng.</summary>
        [Fact]
        public void ARoomSeparationLine_IsStillRefusedWithToLevel_AndNothingChanges()
        {
            _h.Ok("create_views", "{\"views\":[{\"kind\":\"floor_plan\",\"level\":\"Level 1\"}]}");
            _h.Ok("create_room_separation_lines", "{\"level\":\"Level 1\",\"lines\":[[[0,0],[4000,0]]]}");
            long line = R.Elements.Single(e => e.Category == FakeRevit.M4RoomSeparationCategory).Id;
            string before = R.Fingerprint();

            string error = _h.Fail(ToolNames.CopyElements, "{\"element_ids\":[" + line + "],\"to_level\":\"Level 2\"}");

            Assert.Contains("cannot be put on another level", error);
            Assert.Contains("dz_mm", error);
            Assert.Equal(before, R.Fingerprint());
        }

        /// <summary>
        /// Luật "bản sao nào đi theo bản sao khác" chỉ nằm ở lớp Revit (không chạy được ở đây): sàn, trần kéo theo phác thảo và đường
        /// phác, tường kéo theo lỗ mở, family kéo theo thành phần lồng. Không cái nào được đổi tầng riêng.
        /// </summary>
        [Theory]
        [InlineData("copy is Sketch ")]
        [InlineData("copy is SketchPlane")]
        [InlineData("copy is CurveElement")]
        [InlineData("copy is Opening opening && opening.Host != null && createdSet.Contains(")]
        [InlineData("nested.SuperComponent != null && createdSet.Contains(")]
        public void TheRevitLayer_DoesNotRelevelDependentCopies(string rule)
        {
            string code = Source();
            int start = code.IndexOf("private static bool IsDependent(", StringComparison.Ordinal);
            Assert.Contains(rule, code.Substring(start, code.IndexOf("HostedState(FamilyInstance", start, StringComparison.Ordinal) - start));
        }

        [Fact]
        public void TheRevitLayer_RefusesACurveTheUserPicked()
        {
            string code = Source();
            int start = code.IndexOf("private LevelCopySource SourceOf(", StringComparison.Ordinal);
            string body = code.Substring(start, code.IndexOf("private static bool IsDependent(", start, StringComparison.Ordinal) - start);
            Assert.Contains("if (element is CurveElement)", body);
            Assert.Contains("throw CannotPut(element);", body);
        }

        [Theory]
        [InlineData(7000, 3500, false)] // hạ tầng đỉnh: đặt độ lệch trước
        [InlineData(3500, 7000, true)]
        [InlineData(7000, 7000, false)]
        public void TopLevelAndOffset_AreSetInTheOrderThatNeverDropsTheTop(double current, double next, bool levelFirst)
        {
            Assert.Equal(levelFirst, LevelCopyPlan.SetTopLevelBeforeOffset(current, next));
            const double top = 3300;
            double between = levelFirst ? next + (top - current) : current + (top - next);
            Assert.True(between >= top);
        }

        /// <summary>Cấy lỗi S3h: bỏ vòng đổi tầng cho cửa, cửa sổ ở lớp Revit mà không bài nào đỏ (Revit giả tự làm việc đó).</summary>
        [Fact]
        public void TheRevitLayer_PutsHostedDoorsOnTheTargetLevel_AfterTheirHosts()
        {
            string code = Source();
            int hosts = code.IndexOf("PutOnLevel(copy, target, group);", StringComparison.Ordinal);
            int doors = code.IndexOf("PutHostedOnLevel(element, offsetId, z, target);", StringComparison.Ordinal);
            int check = code.IndexOf("LevelCopyPlan.Moved(", StringComparison.Ordinal);
            Assert.True(hosts > 0 && doors > hosts && check > doors);
        }

        private static string Source() =>
            System.IO.File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Tools", "RevitWriter.FbS3.cs")).Replace("\r\n", "\n");

        [Fact]
        public void TheRevitLayer_OrdersTheColumnTopByThatRule() =>
            Assert.Contains("LevelCopyPlan.SetTopLevelBeforeOffset(BaseZ(current), BaseZ(newTop))", Source());

        [Fact]
        public void TheRevitLayer_KeepsAColumnTopOnTheTargetLevel()
        {
            string code = System.IO.File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Tools", "RevitWriter.FbS3.cs"));
            Assert.Contains("LevelCopyPlan.ColumnTopStaysOnBase(top, BaseZ(target)", code);
        }
    }
}
