using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools.Nc4
{
    /// <summary>
    /// Đợt nâng cấp N4: mô hình mẫu cho test kích thước và tag. Lưới trục 1–5 (đứng, cách 6 000 mm) và A–E (ngang, cách 4 500 mm);
    /// tường bao chạy theo trục 1, 5, A, E và một tường giữa theo trục 3 (tất cả "Generic - 200mm", tầng 1); ba cửa đi trên tường
    /// trục A và một cửa sổ, hai phòng ở tầng 1; một cửa đi ở tầng 2; các view mặt bằng của template (mặt bằng tầng 1 đang mở).
    /// </summary>
    internal sealed class Nc4Model
    {
        public const double GridSpacingNumbersMm = 6000;
        public const double GridSpacingLettersMm = 4500;

        private Nc4Model(FakeRevit revit)
        {
            Revit = revit;
            revit.Nc3SeedTemplateViews();
            for (int i = 0; i < 5; i++)
            {
                double x = i * GridSpacingNumbersMm;
                revit.Nc4AddGrid((i + 1).ToString(CultureInfo.InvariantCulture), new XY(x, -2000), new XY(x, 20000));
            }

            for (int i = 0; i < 5; i++)
            {
                double y = i * GridSpacingLettersMm;
                revit.Nc4AddGrid(((char)('A' + i)).ToString(), new XY(-2000, y), new XY(26000, y));
            }

            WallA = revit.AddWall(new XY(0, 0), new XY(24000, 0));
            Wall5 = revit.AddWall(new XY(24000, 0), new XY(24000, 18000));
            WallE = revit.AddWall(new XY(24000, 18000), new XY(0, 18000));
            Wall1 = revit.AddWall(new XY(0, 18000), new XY(0, 0));
            Wall3 = revit.AddWall(new XY(12000, 0), new XY(12000, 18000));
            for (int i = 0; i < 3; i++)
            {
                FakeElement door = revit.AddElement("Doors", "M_Single-Flush: 0915 x 2134mm", 1, new XY(revit.Mm(3000 + (i * 6000)), 0), hostId: WallA.Id);
                door.Params["Mark"] = new FakeParam(ParameterKind.Text, false, "D" + (i + 1).ToString(CultureInfo.InvariantCulture));
                Doors.Add(door);
            }

            Window = revit.AddElement("Windows", "M_Fixed: 0915 x 1220mm", 1, new XY(revit.Mm(24000), revit.Mm(9000)), hostId: Wall5.Id);
            Rooms.Add(revit.Nc1AddRoom(1, new XY(6000, 9000), "Living", "101"));
            Rooms.Add(revit.Nc1AddRoom(1, new XY(18000, 9000), "Bedroom", "102"));
            UpperDoor = revit.AddElement("Doors", "M_Single-Flush: 0915 x 2134mm", 2, new XY(revit.Mm(3000), 0));
            Plan1 = revit.Nc3Views().First(v => v.Name == "Level 1" && FakeRevit.Nc3KindOf(v) == Nc3ViewKind.FloorPlan);
            Plan2 = revit.Nc3Views().First(v => v.Name == "Level 2" && FakeRevit.Nc3KindOf(v) == Nc3ViewKind.FloorPlan);
        }

        public FakeRevit Revit { get; }

        public FakeElement WallA { get; }

        public FakeElement Wall5 { get; }

        public FakeElement WallE { get; }

        public FakeElement Wall1 { get; }

        public FakeElement Wall3 { get; }

        public List<FakeElement> Doors { get; } = new List<FakeElement>();

        public FakeElement Window { get; }

        public List<FakeElement> Rooms { get; } = new List<FakeElement>();

        public FakeElement UpperDoor { get; }

        public FakeElement Plan1 { get; }

        public FakeElement Plan2 { get; }

        public static Nc4Model Build(FakeRevit revit) => new Nc4Model(revit);
    }
}
