using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Lv1
{
    /// <summary>
    /// Đợt LV1, luồng L1: phần Revit thật không chạy được khi không có Revit, nên kiểm tĩnh trên mã: giá trị trong yêu cầu (đã đổi đơn vị ở
    /// <c>Tools.Core</c>) đi thẳng vào Revit API, mọi lỗi của phần "sau cầu thang" không làm mất cầu thang, và các chỗ chỉ-đọc không ghi.
    /// Cùng kiểu với <c>Nc2StaticTests</c>.
    /// </summary>
    public sealed class Lv1L1StaticTests
    {
        private static string Code(params string[] path) =>
            Regex.Replace(File.ReadAllText(RepoLayout.PathOf(path)), @"//[^\n]*", string.Empty);

        /// <summary>Thân phương thức bắt đầu ở <paramref name="signature"/> (tới dấu ngoặc nhọn đóng cùng cấp).</summary>
        private static string Body(string text, string signature)
        {
            int start = text.IndexOf(signature, StringComparison.Ordinal);
            Assert.True(start >= 0, "không thấy " + signature);
            int open = text.IndexOf('{', start);
            int depth = 0;
            for (int i = open; i < text.Length; i++)
            {
                if (text[i] == '{')
                {
                    depth++;
                }
                else if (text[i] == '}' && --depth == 0)
                {
                    return text.Substring(open, i - open + 1);
                }
            }

            throw new InvalidOperationException("không thấy dấu đóng của " + signature);
        }

        [Fact]
        public void CreateWall_PassesTopOffset_Arc_AndLocationLine_ToRevit()
        {
            string wall = Body(Code("src", "AIchatREVIT.Tools", "RevitWriter.cs"), "public CreatedWall CreateWall(");
            Assert.Contains("SetDouble(wall, BuiltInParameter.WALL_TOP_OFFSET, request.TopOffset,", wall);
            Assert.Contains("Arc.Create(start, end, new XYZ(request.ArcThrough.Value.X, request.ArcThrough.Value.Y, z))", wall);
            Assert.Contains("Writable(wall, BuiltInParameter.WALL_KEY_REF_PARAM)", wall);
            Assert.Contains("keyRef.Set((int)request.LocationLine.Value)", wall);
            Assert.Contains("Wall.Create(_doc, curve,", wall);
        }

        [Fact]
        public void LocationLineValues_MatchRevitsWallLocationLine()
        {
            // Số của Lv1L1LocationLine được gửi thẳng cho tham số WALL_KEY_REF_PARAM: phải trùng WallLocationLine (0 tim … 5 mép lõi trong).
            var expected = new[] { "WallCenterline", "CoreCenterline", "FinishFaceExterior", "FinishFaceInterior", "CoreFaceExterior", "CoreFaceInterior" };
            string backend = Code("src", "AIchatREVIT.Tools.Core", "Backend.Lv1L1.cs");
            var names = new[] { "Center", "CoreCenter", "FinishExterior", "FinishInterior", "CoreExterior", "CoreInterior" };
            for (int i = 0; i < names.Length; i++)
            {
                Assert.Matches(new Regex(@"\b" + names[i] + @" = " + i + @","), backend);
            }

            Assert.Equal(6, expected.Length);
        }

        [Fact]
        public void CreateFloor_BuildsOneLoopPerHole_AndPassesTheSlopeArrow()
        {
            string writer = Code("src", "AIchatREVIT.Tools", "RevitWriter.cs");
            string floor = Body(writer, "public CreatedFloor CreateFloor(");
            Assert.Contains("foreach (IReadOnlyList<XY> hole in request.Holes)", floor);
            Assert.Contains("loops.Add(LoopOf(hole, z));", floor);
            Assert.Contains("Floor.Create(_doc, loops, typeId, level.Id, false, arrow, request.SlopeTan)", floor);
            Assert.Contains("Line.CreateBound(new XYZ(request.SlopeStart.Value.X, request.SlopeStart.Value.Y, z), new XYZ(request.SlopeEnd.Value.X, request.SlopeEnd.Value.Y, z))", floor);
        }

        [Fact]
        public void CreateType_SetsShellLayersAroundTheStructure_AndUsesRequestedThickness()
        {
            string type = Body(Code("src", "AIchatREVIT.Tools", "RevitWriter.Lv1L1.cs"), "public Lv1L1CreatedType Lv1L1CreateType(");
            Assert.Contains("new CompoundStructureLayer(layer.Thickness, FunctionOf(layer.Function), materialId)", type);
            Assert.Contains("CompoundStructure.CreateSimpleCompoundStructure(layers)", type);
            Assert.Contains("structure.SetNumberOfShellLayers(ShellLayerType.Exterior, first)", type);
            Assert.Contains("structure.SetNumberOfShellLayers(ShellLayerType.Interior, layers.Count - 1 - last)", type);
            Assert.Contains("host.SetCompoundStructure(structure)", type);
            Assert.Contains("source.Duplicate(request.Name)", type);
            Assert.DoesNotContain("Delete(", type); // tạo mới, không xoá hay ghi đè loại có sẵn
        }

        [Fact]
        public void StairsFollowUp_RunsAfterTheScope_EachInItsOwnTransaction_AndFailuresBecomeWarnings()
        {
            string transactions = Code("src", "AIchatREVIT.Tools", "RevitTransactions.cs");
            string followUp = Body(transactions, "private static void RunStairsFollowUp(");
            Assert.Contains("catch (ToolException ex)", followUp);
            Assert.Contains("session.Warnings.Add(", followUp);
            Assert.Contains("RunTransaction(document, toolName, name,", followUp);
            string begin = Body(transactions, "internal static void BeginStairsGroup(");
            Assert.Contains("session.Scope.IsPermitted", begin); // group chỉ giữ khi scope vẫn được phép bắt đầu
            Assert.Contains("group.RollBack()", begin);
            string finish = Body(transactions, "private static void FinishStairsGroup(");
            Assert.Contains("group.Assimilate()", finish);

            // Chỉ lệnh cầu thang (RevitWriter.Nc2.cs) mở group, và chỉ khi khách xin nối tầng hoặc khoét sàn.
            string stairs = Body(Code("src", "AIchatREVIT.Tools", "RevitWriter.Nc2.cs"), "public CreatedStairs CreateStraightStairs(");
            Assert.Matches(new Regex(@"if \(request\.ThroughLevelIds\.Count > 0 \|\| request\.CutFloorLevelId\.HasValue \|\| request\.RemoveRailings\)\s*\{[^{}]*RevitTransactions\.BeginStairsGroup\(_doc\);"), stairs);
            Assert.Contains("QueueStairsFollowUp(stairsId, request, result, railingsBefore);", stairs);
            Assert.Equal(1, Regex.Matches(stairs, @"BeginStairsGroup").Count);
            string queue = Body(Code("src", "AIchatREVIT.Tools", "RevitWriter.Lv1L1.cs"), "private void QueueStairsFollowUp(");
            // Lan can dựng trước khi nối tầng (Revit dựng lan can cho mọi tầng của cầu thang nhiều tầng).
            Assert.True(queue.IndexOf("Railing.Create(", StringComparison.Ordinal) < queue.IndexOf("MultistoryStairs.Create(", StringComparison.Ordinal));
            // Lỗi dùng thử S10: gỡ lan can trước khi nối tầng, để cầu thang nhiều tầng không chép chúng lên.
            Assert.True(queue.IndexOf("RemoveOwnRailings(", StringComparison.Ordinal) >= 0
                && queue.IndexOf("RemoveOwnRailings(", StringComparison.Ordinal) < queue.IndexOf("MultistoryStairs.Create(", StringComparison.Ordinal));
            Assert.True(queue.IndexOf("CutFloorsOver(", StringComparison.Ordinal) < queue.IndexOf("MultistoryStairs.Create(", StringComparison.Ordinal));
        }

        [Fact]
        public void TheReadOnlyAdditions_DoNotWrite()
        {
            string backend = Code("src", "AIchatREVIT.Tools", "RevitBackend.Lv1L1.cs");
            Assert.DoesNotMatch(new Regex(@"\.(Set|Delete|Create|Duplicate|Regenerate)\("), backend);
            Assert.DoesNotContain("Transaction", backend);
        }

        [Fact]
        public void TheLv1L1Writer_NeverOpensATransaction_OrCallsUnitUtils()
        {
            foreach (string file in new[] { "RevitWriter.Lv1L1.cs", "RevitBackend.Lv1L1.cs" })
            {
                string code = Code("src", "AIchatREVIT.Tools", file);
                Assert.DoesNotContain("new Transaction", code);
                Assert.DoesNotContain("UnitUtils", code);
                Assert.Empty(Regex.Matches(code, @"#if\b").Cast<Match>());
            }
        }
    }
}
