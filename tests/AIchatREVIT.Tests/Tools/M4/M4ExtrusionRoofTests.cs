using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.M4
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M4: <c>create_extrusion_roof</c> trên Revit giả và kiểm hình học <see cref="ProfileGeometry"/>. Loại mái giả
    /// mặc định "Basic Roof: Generic - 400mm".
    /// </summary>
    public sealed class M4ExtrusionRoofTests
    {
        /// <summary>Mái vòm cung cao 2 m trên hiên rộng 6 m (mép mái ở 3000 mm), dài 10 m về bên trái hướng (0,0) → (6000,0).</summary>
        internal const string Barrel = "{\"level\":\"Level 1\",\"plane\":[[0,0],[6000,0]],"
            + "\"shape\":[{\"u_mm\":0,\"z_mm\":3000},{\"u_mm\":3000,\"z_mm\":5000,\"arc_through\":true},{\"u_mm\":6000,\"z_mm\":3000}],"
            + "\"extrude_from_mm\":0,\"extrude_to_mm\":10000}";

        [Fact]
        public void Barrel_IsTwoElements_OneUndoStep_WithAPlaneTheUserCanSee()
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();
                JsonValue result = h.Ok(ExtrusionRoofTools.CreateExtrusionRoof, Barrel);

                Assert.Equal("AIchatREVIT roof 1", result["reference_plane"].AsString);
                Assert.Equal("Basic Roof: Generic - 400mm", result["roof_type"].AsString);
                Assert.Equal(10000, result["extrusion_length_mm"].AsDouble);
                Assert.Equal(0, result["extrude_from_mm"].AsDouble);
                Assert.Equal(10000, result["extrude_to_mm"].AsDouble);
                Assert.Equal(5000, result["top_z_mm"].AsDouble);
                Assert.Equal(6000, result["profile_width_mm"].AsDouble);
                Assert.Equal(400, result["thickness_mm"].AsDouble);
                Assert.Contains("reference plane", result["plane_note"].AsString);

                Assert.Equal(2, h.Log.Last.ElementCount);
                Assert.Empty(h.Confirmation.Asked);
                FakeElement roof = Assert.Single(h.Revit.ElementsOf("Roofs"));
                FakeElement plane = Assert.Single(h.Revit.ElementsOf("Reference Planes"));
                Assert.Equal(result["id"].AsInt64, roof.Id);
                Assert.Equal(result["reference_plane_id"].AsInt64, plane.Id);
                Assert.Equal(plane.Id, roof.Extra["m4.plane"]);

                // Biên dạng gửi Revit: một cung qua (3000, 5000), toạ độ (u, z) đã đổi sang đơn vị nội bộ.
                ExtrusionRoofRequest request = h.Revit.M4LastRoof!;
                PlanCurve arc = Assert.Single(request.Profile);
                Assert.True(arc.IsArc);
                Assert.Equal(h.Revit.Mm(3000), arc.Through!.Value.X, 6);
                Assert.Equal(h.Revit.Mm(5000), arc.Through!.Value.Y, 6);
                Assert.Equal(0, request.ExtrudeFrom, 9);
                Assert.Equal(h.Revit.Mm(10000), request.ExtrudeTo, 9);
                Assert.Equal(ExtrusionRoofTools.PlaneNamePrefix, request.PlaneNamePrefix);
                Assert.Null(request.ViewId); // chưa có mặt bằng Level 1: Revit dùng view đang mở

                Assert.Equal(new[] { ToolNames.TransactionName(ExtrusionRoofTools.CreateExtrusionRoof) }, h.Revit.Committed);
                Assert.Equal(ToolNames.TransactionName(ExtrusionRoofTools.CreateExtrusionRoof), h.Revit.Undo());
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Revit.WrongThreadCalls);
            }
        }

        [Fact]
        public void ExtrudeFromTo_AreOrdered_PlaneNamesCount_AndTheLevelPlanIsUsed()
        {
            using (var h = new ToolHarness())
            {
                FakeElement plan = h.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "Level 1", 1);
                h.Ok(ExtrusionRoofTools.CreateExtrusionRoof, Barrel);

                // Đùn ngược (to < from) và sang phải (âm): lệnh xếp lại from < to, giữ đúng phía.
                JsonValue result = h.Ok(ExtrusionRoofTools.CreateExtrusionRoof, Barrel.Replace("\"extrude_from_mm\":0,\"extrude_to_mm\":10000", "\"extrude_from_mm\":2000,\"extrude_to_mm\":-3000"));
                Assert.Equal("AIchatREVIT roof 2", result["reference_plane"].AsString);
                Assert.Equal(-3000, result["extrude_from_mm"].AsDouble);
                Assert.Equal(2000, result["extrude_to_mm"].AsDouble);
                Assert.Equal(5000, result["extrusion_length_mm"].AsDouble);
                Assert.Equal(h.Revit.Mm(-3000), h.Revit.M4LastRoof!.ExtrudeFrom, 9);
                Assert.Equal(h.Revit.Mm(2000), h.Revit.M4LastRoof!.ExtrudeTo, 9);
                Assert.Equal(plan.Id, h.Revit.M4LastRoof!.ViewId);
                Assert.Equal(2, h.Revit.UndoSteps);
            }
        }

        [Fact]
        public void Gable_IsTwoLines_AndTheRidgeIsTheTop()
        {
            using (var h = new ToolHarness())
            {
                JsonValue result = h.Ok(ExtrusionRoofTools.CreateExtrusionRoof, "{\"level\":\"Level 1\",\"roof_type\":\"Generic - 400mm\",\"plane\":[[0,0],[0,8000]],"
                    + "\"shape\":[{\"u_mm\":-300,\"z_mm\":2800},{\"u_mm\":4000,\"z_mm\":5300},{\"u_mm\":8300,\"z_mm\":2800}],\"extrude_from_mm\":-500,\"extrude_to_mm\":12500}");
                Assert.Equal(5300, result["top_z_mm"].AsDouble);
                Assert.Equal(8600, result["profile_width_mm"].AsDouble);
                Assert.Equal(13000, result["extrusion_length_mm"].AsDouble);
                Assert.Equal(2, h.Revit.M4LastRoof!.Profile.Count);
                Assert.All(h.Revit.M4LastRoof!.Profile, c => Assert.False(c.IsArc));
            }
        }

        [Theory]
        [InlineData("[{\"u_mm\":0,\"z_mm\":3000},{\"u_mm\":3000,\"z_mm\":5000},{\"u_mm\":6000,\"z_mm\":3000},{\"u_mm\":0,\"z_mm\":3000}]", "the shape is closed")]
        [InlineData("[{\"u_mm\":0,\"z_mm\":0},{\"u_mm\":4000,\"z_mm\":2000},{\"u_mm\":4000,\"z_mm\":0},{\"u_mm\":0,\"z_mm\":2000}]", "crosses or touches itself")]
        [InlineData("[{\"u_mm\":0,\"z_mm\":3000},{\"u_mm\":3000,\"z_mm\":3000,\"arc_through\":true},{\"u_mm\":6000,\"z_mm\":3000}]", "shape[1] lies on the straight line between its neighbours")]
        [InlineData("[{\"u_mm\":0,\"z_mm\":3000,\"arc_through\":true},{\"u_mm\":6000,\"z_mm\":3000}]", "shape[0]: the first and last points cannot be arc_through")]
        [InlineData("[{\"u_mm\":0,\"z_mm\":0},{\"u_mm\":1000,\"z_mm\":500,\"arc_through\":true},{\"u_mm\":2000,\"z_mm\":800,\"arc_through\":true},{\"u_mm\":3000,\"z_mm\":0}]", "two arc_through points in a row")]
        [InlineData("[{\"u_mm\":1000,\"z_mm\":0},{\"u_mm\":1000,\"z_mm\":3000}]", "the shape is vertical")]
        [InlineData("[{\"u_mm\":0,\"z_mm\":3000},{\"u_mm\":5,\"z_mm\":3000},{\"u_mm\":6000,\"z_mm\":3000}]", "shape[0] and shape[1] are closer than 10 mm")]
        [InlineData("[{\"u_mm\":0,\"z_mm\":3000},{\"u_mm\":6000,\"z_mm\":3000},{\"u_mm\":2000,\"z_mm\":3000}]", "turns back on itself")]
        [InlineData("[{\"u_mm\":0,\"z_mm\":3000}]", "shape")]
        public void BadShapes_AreRefusedBeforeRevit(string shape, string expected)
        {
            using (var h = new ToolHarness())
            {
                string error = h.Fail(ExtrusionRoofTools.CreateExtrusionRoof,
                    "{\"level\":\"Level 1\",\"plane\":[[0,0],[6000,0]],\"shape\":" + shape + ",\"extrude_from_mm\":0,\"extrude_to_mm\":10000}");
                Assert.Contains(expected, error);
                Assert.Empty(h.Revit.Committed);
                Assert.Empty(h.Revit.RolledBack);
                Assert.Empty(h.Revit.ElementsOf("Reference Planes"));
            }
        }

        [Theory]
        [InlineData("\"plane\":[[0,0],[5,0]],\"extrude_from_mm\":0,\"extrude_to_mm\":10000", "plane: start and end are closer than 10 mm")]
        [InlineData("\"plane\":[[0,0],[6000,0]],\"extrude_from_mm\":100,\"extrude_to_mm\":105", "the extrusion length")]
        [InlineData("\"plane\":[[0,0],[6000,0]],\"extrude_from_mm\":0,\"extrude_to_mm\":300001", "extrude_to_mm must be within ±300000 mm")]
        [InlineData("\"plane\":[[0,0],[6000,0]],\"extrude_from_mm\":-200000,\"extrude_to_mm\":200000", "it must be between 10 and 300000 mm")]
        [InlineData("\"plane\":[[0,0]],\"extrude_from_mm\":0,\"extrude_to_mm\":10000", "plane")]
        public void BadPlaneOrExtrusion_IsRefused(string part, string expected)
        {
            using (var h = new ToolHarness())
            {
                string error = h.Fail(ExtrusionRoofTools.CreateExtrusionRoof,
                    "{\"level\":\"Level 1\"," + part + ",\"shape\":[{\"u_mm\":0,\"z_mm\":3000},{\"u_mm\":6000,\"z_mm\":3000}]}");
                Assert.Contains(expected, error);
                Assert.Empty(h.Revit.Committed);
            }
        }

        [Fact]
        public void UnknownRoofType_PointsToListTypes()
        {
            using (var h = new ToolHarness())
            {
                string error = h.Fail(ExtrusionRoofTools.CreateExtrusionRoof, Barrel.Replace("\"level\":\"Level 1\",", "\"level\":\"Level 1\",\"roof_type\":\"Glass\","));
                Assert.Contains("kind=roof", error);
                Assert.Empty(h.Revit.Committed);
            }
        }

        [Fact]
        public void TopZ_CountsTheArcApexOnlyWhenTheArcPassesIt()
        {
            List<PlanCurve> barrel = ProfileGeometry.Build(new[]
            {
                new PathPoint(new XY(0, 3000), false), new PathPoint(new XY(3000, 5000), true), new PathPoint(new XY(6000, 3000), false),
            });
            Assert.Equal(5000, ProfileGeometry.TopZ(barrel), 6);

            // Cung võng xuống (qua đáy) thì đỉnh là hai mép.
            List<PlanCurve> valley = ProfileGeometry.Build(new[]
            {
                new PathPoint(new XY(0, 3000), false), new PathPoint(new XY(3000, 0), true), new PathPoint(new XY(6000, 3000), false),
            });
            Assert.Equal(3000, ProfileGeometry.TopZ(valley), 6);

            // Cung lệch: đi qua (1000, 4000) giữa (0, 3000) và (4000, 4500); đỉnh tròn cao hơn cả hai đầu.
            List<PlanCurve> lopsided = ProfileGeometry.Build(new[]
            {
                new PathPoint(new XY(0, 3000), false), new PathPoint(new XY(1000, 4000), true), new PathPoint(new XY(4000, 4500), false),
            });
            PlanCurve arc = Assert.Single(lopsided);
            Assert.True(ProfileGeometry.TopZ(lopsided) >= 4500);
            Assert.Equal(arc.Center.Y + arc.Radius, ProfileGeometry.TopZ(lopsided), 6);
        }

        [Fact]
        public void Build_MixesLinesAndArcs_InOrder()
        {
            List<PlanCurve> curves = ProfileGeometry.Build(new[]
            {
                new PathPoint(new XY(-500, 2800), false), new PathPoint(new XY(0, 3000), false), new PathPoint(new XY(3000, 5000), true),
                new PathPoint(new XY(6000, 3000), false), new PathPoint(new XY(6500, 2800), false),
            });
            Assert.Equal(new[] { false, true, false }, curves.Select(c => c.IsArc));
            Assert.Equal(new XY(6500, 2800), curves.Last().End);
            Assert.Throws<ToolException>(() => ProfileGeometry.Build(new[] { new PathPoint(new XY(0, 0), false) }));
            Assert.Throws<ToolException>(() => ProfileGeometry.Build(new[] { new PathPoint(new XY(0, 0), false), new PathPoint(new XY(400000, 0), false) }));
        }
    }
}
