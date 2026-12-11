using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Lv1
{
    /// <summary>
    /// Đợt LV1, luồng L2: phần Revit thật (<c>RevitBackend.Lv1L2.cs</c>, <c>RevitWriter.Lv1L2.cs</c>, chỗ đặt cửa ở <c>RevitWriter.cs</c>) không chạy được
    /// khi không có Revit, nên kiểm tĩnh trên mã: giá trị trong yêu cầu đi thẳng vào Revit API, biên phòng lấy theo mép trong tường, mọi lỗi lật cửa
    /// làm hoàn tác cả lệnh, không mở Transaction riêng. Cùng kiểu với <c>Lv1L1StaticTests</c>.
    /// </summary>
    public sealed class Lv1L2StaticTests
    {
        private static string Code(params string[] path) =>
            Regex.Replace(File.ReadAllText(RepoLayout.PathOf(path)), @"//[^\n]*", string.Empty);

        [Fact]
        public void RoomBoundaries_AreTheInnerFacesOfTheWalls_AndMapToWallIds()
        {
            string code = Code("src", "AIchatREVIT.Tools", "RevitBackend.Lv1L2.cs");
            Assert.Contains("SpatialElementBoundaryLocation = SpatialElementBoundaryLocation.Finish", code);
            Assert.Contains("room.GetBoundarySegments(options)", code);
            Assert.Contains("doc.GetElement(id) is Wall", code);
            Assert.Contains("room.Location == null || room.Area <= 0", code); // chỉ phòng đã đặt và kín
            Assert.Contains("doc.get_PlanTopology(level)", code);
            Assert.Contains("circuit.IsRoomLocated", code);
        }

        [Fact]
        public void Ceiling_And_AutoRooms_UseTheRevitApiDirectly_InsideTheCallerTransaction()
        {
            string code = Code("src", "AIchatREVIT.Tools", "RevitWriter.Lv1L2.cs");
            Assert.Contains("Ceiling.Create(_doc, new List<CurveLoop> { loop }, RevitCompat.ToId(request.TypeId), level.Id)", code);
            Assert.Contains("BuiltInParameter.CEILING_HEIGHTABOVELEVEL_PARAM", code);
            Assert.Contains("request.HeightAboveLevel", code); // đã đổi đơn vị ở lớp lệnh
            Assert.Contains("_doc.Create.NewRooms2(level)", code);
            Assert.DoesNotContain("new Transaction", code);
            Assert.DoesNotContain("UnitUtils", code);
            Assert.DoesNotContain("#if", code);
            Assert.DoesNotContain(".Delete(", code);
        }

        [Fact]
        public void DoorOrientation_FlipsFailLoudly_AndTheSwingConventionIsOneConstant()
        {
            string code = Code("src", "AIchatREVIT.Tools", "RevitWriter.Lv1L2.cs");
            Assert.Equal(1, Regex.Matches(code, @"DoorSwingsAgainstFacing\s*=").Count);
            Assert.Contains("opening.CanFlipFacing", code);
            Assert.Contains("opening.flipFacing()", code);
            Assert.Contains("opening.CanFlipHand", code);
            Assert.Contains("opening.flipHand()", code);
            Assert.Contains("opening.FacingOrientation", code);
            Assert.Equal(2, Regex.Matches(code, @"throw new ToolException\(""This (door )?family cannot").Count);

            string placer = Code("src", "AIchatREVIT.Tools", "RevitWriter.cs");
            int place = placer.IndexOf("public CreatedInstance PlaceOpening(", StringComparison.Ordinal);
            Assert.True(place >= 0);
            Assert.Contains("Lv1L2OrientOpening(opening, request, out XY? facing, out XY? hand)", placer.Substring(place, 3000));
        }

        [Fact]
        public void LevelsCarryTheProjectElevation_FromRevit()
        {
            Assert.Contains("ProjectElevation = l.ProjectElevation", Code("src", "AIchatREVIT.Tools", "RevitBackend.cs"));
        }

        [Fact]
        public void Layout_And_CeilingGeometry_StayOutOfRevit()
        {
            foreach (string file in Directory.EnumerateFiles(RepoLayout.PathOf("src", "AIchatREVIT.Tools.Core", "Layout"), "*.cs"))
            {
                string code = Code("src", "AIchatREVIT.Tools.Core", "Layout", Path.GetFileName(file));
                Assert.DoesNotContain("Autodesk", code);
                Assert.DoesNotContain("IRevitBackend", code);
            }
        }
    }
}
