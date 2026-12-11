using System;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Lv1
{
    /// <summary>Đợt LV1, luồng L3: hình học thuần của máy ảnh view 3D (không Revit): hướng nhìn, hướng lên, vị trí mắt.</summary>
    public sealed class Lv1L3GeometryTests
    {
        private static readonly ViewBox3 House = new ViewBox3(new Vec3(0, 0, 0), new Vec3(24, 18, 8));

        [Fact]
        public void EveryAngle_GivesAUnitForwardAndUp_AtRightAnglesToEachOther_AimedAtTheBoxCentre()
        {
            foreach (View3DAngle angle in Enum.GetValues(typeof(View3DAngle)))
            {
                View3DOrientation o = View3DAngles.FromAngle(angle, House);
                Assert.Equal(1, o.Forward.Length, 9);
                Assert.Equal(1, o.Up.Length, 9);
                Assert.Equal(0, o.Forward.Dot(o.Up), 9);

                // Mắt + hướng nhìn × khoảng cách đúng bằng tâm hộp: máy ảnh nhìn vào giữa mô hình.
                double distance = (o.Eye - House.Center).Length;
                Assert.Equal(House.Diagonal * ToolLimits.ViewEyeDistanceFactor, distance, 9);
                Vec3 back = o.Eye + (o.Forward * distance);
                Assert.Equal(0, (back - House.Center).Length, 9);
            }
        }

        [Fact]
        public void Names_AreOneToOneWithTheEnum_AndRoundTrip()
        {
            Assert.Equal(Enum.GetValues(typeof(View3DAngle)).Length, View3DAngles.Names.Count);
            foreach (View3DAngle angle in Enum.GetValues(typeof(View3DAngle)))
            {
                Assert.Equal(angle, View3DAngles.Parse(View3DAngles.NameOf(angle)));
            }

            Assert.Equal(View3DAngles.Names.Count, View3DAngles.Names.Distinct().Count());
            Assert.Throws<ToolException>(() => View3DAngles.Parse("iso_up"));
        }

        [Theory]
        [InlineData("iso_ne", 1, 1, 1)]
        [InlineData("iso_se", 1, -1, 1)]
        [InlineData("iso_sw", -1, -1, 1)]
        [InlineData("iso_nw", -1, 1, 1)]
        [InlineData("top", 0, 0, 1)]
        [InlineData("front", 0, -1, 0)]
        [InlineData("back", 0, 1, 0)]
        [InlineData("left", -1, 0, 0)]
        [InlineData("right", 1, 0, 0)]
        public void TheEye_SitsOnTheNamedSideOfTheModel(string name, int sx, int sy, int sz)
        {
            Vec3 eye = View3DAngles.FromAngle(View3DAngles.Parse(name), House).Eye;
            Vec3 c = House.Center;
            Assert.Equal(sx, Math.Sign(Math.Round(eye.X - c.X, 9)));
            Assert.Equal(sy, Math.Sign(Math.Round(eye.Y - c.Y, 9)));
            Assert.Equal(sz, Math.Sign(Math.Round(eye.Z - c.Z, 9)));
        }

        [Fact]
        public void UpPointsToTheSky_ExceptLookingStraightDown_WhereNorthIsUp()
        {
            foreach (View3DAngle angle in Enum.GetValues(typeof(View3DAngle)))
            {
                View3DOrientation o = View3DAngles.FromAngle(angle, House);
                if (angle == View3DAngle.Top)
                {
                    Assert.Equal(new Vec3(0, 1, 0), new Vec3(Math.Round(o.Up.X, 9), Math.Round(o.Up.Y, 9) + 0, Math.Round(o.Up.Z, 9)));
                }
                else
                {
                    Assert.True(o.Up.Z > 0.5, angle + ": " + o.Up.Z);
                }
            }
        }

        [Fact]
        public void EyeAndTarget_GiveTheDirection_AndRefuseTheSamePoint()
        {
            View3DOrientation o = View3DAngles.FromEyeAndTarget(new Vec3(0, -20, 5), new Vec3(0, 0, 5));
            Assert.Equal(new Vec3(0, 1, 0), new Vec3(Math.Round(o.Forward.X, 9) + 0, Math.Round(o.Forward.Y, 9), Math.Round(o.Forward.Z, 9) + 0));
            Assert.Equal(new Vec3(0, -20, 5), o.Eye);
            Assert.Equal(1, o.Up.Z, 9);

            View3DOrientation down = View3DAngles.FromEyeAndTarget(new Vec3(3, 4, 30), new Vec3(3, 4, 0));
            Assert.Equal(1, down.Up.Length, 9);
            Assert.Equal(0, down.Forward.Dot(down.Up), 9);

            ToolException same = Assert.Throws<ToolException>(() => View3DAngles.FromEyeAndTarget(new Vec3(1, 2, 3), new Vec3(1, 2, 3)));
            Assert.Contains("same point", same.Message);
        }

        [Fact]
        public void RandomEyesAndTargets_AlwaysGiveAValidCamera()
        {
            var random = new Random(20261211);
            for (int i = 0; i < 2000; i++)
            {
                var eye = new Vec3(random.NextDouble() * 200 - 100, random.NextDouble() * 200 - 100, random.NextDouble() * 60 - 10);
                var target = new Vec3(random.NextDouble() * 200 - 100, random.NextDouble() * 200 - 100, random.NextDouble() * 60 - 10);
                if ((target - eye).Length < 0.01)
                {
                    continue;
                }

                View3DOrientation o = View3DAngles.FromEyeAndTarget(eye, target);
                Assert.Equal(1, o.Forward.Length, 9);
                Assert.Equal(1, o.Up.Length, 9);
                Assert.True(Math.Abs(o.Forward.Dot(o.Up)) < 1e-9);
                Assert.Equal(0, (o.Forward - ((target - eye) * (1 / (target - eye).Length))).Length, 9);
            }
        }

        [Fact]
        public void Box_NormalisesCorners_GrowsAndUnites()
        {
            var box = new ViewBox3(new Vec3(5, 6, 7), new Vec3(1, 2, 3));
            Assert.Equal(new Vec3(1, 2, 3), box.Min);
            Assert.Equal(new Vec3(5, 6, 7), box.Max);
            Assert.Equal(new Vec3(3, 4, 5), box.Center);
            Assert.Equal(new Vec3(0, 1, 2), box.Grown(1).Min);
            Assert.Equal(new Vec3(0, 1, 3), box.WithPlanMargin(1).Min);
            Assert.Equal(new Vec3(6, 7, 7), box.WithPlanMargin(1).Max);
            ViewBox3? union = ViewBox3.Union(new[] { box, new ViewBox3(new Vec3(-1, 0, 0), new Vec3(2, 2, 20)) });
            Assert.Equal(new Vec3(-1, 0, 0), union!.Min);
            Assert.Equal(new Vec3(5, 6, 20), union.Max);
            Assert.Null(ViewBox3.Union(new ViewBox3[0]));
        }

        [Fact]
        public void TheNumbers_AreAllInToolLimits()
        {
            Assert.Equal(4, ToolLimits.MaxAnglesPerImageCall);
            Assert.True(ToolLimits.MaxAnglesPerImageCall <= ToolLimits.MaxImagesPerTurn);
            Assert.Equal(5, ToolLimits.MaxImagesPerTurn); // luật ảnh không đổi ở đợt LV1
        }
    }
}
