using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M3: phần giả của cầu thang xoắn và cầu thang theo nét. Dùng quy tắc loại thang giả của N2
    /// (<see cref="Nc2StairsRules"/>: bậc cao tối đa, mặt bậc, bề rộng; mặc định 190 / 250 / 1000 mm): số bậc = trần(chiều cao tầng /
    /// bậc cao tối đa). Mỗi cầu thang là MỘT phần tử "Stairs" (vế, chiếu nghỉ ghi trong <see cref="FakeElement.Extra"/>, khoá "m3.…"),
    /// như cầu thang của N2 khai 1 phần tử cho cổng. Mỗi bước dựng (cầu thang, từng vế, từng chiếu nghỉ) gọi <see cref="WriteOp"/>
    /// để test cấy lỗi giữa chừng (<see cref="FailAtWrite"/>).
    /// </summary>
    internal sealed partial class FakeRevit
    {
        /// <summary>Revit giả không tự dựng được chiếu nghỉ (như với vế cong): lệnh phải dựng theo đa giác dự phòng.</summary>
        public bool M3NoAutomaticLanding { get; set; }

        /// <summary>Đường của các vế theo nét gửi "Revit" ở lệnh cuối (để test kiểm biên, đường bậc).</summary>
        public List<SketchedRunCurves> M3LastRuns { get; } = new List<SketchedRunCurves>();

        public CreatedSpiralStairs CreateSpiralStairs(SpiralStairsRequest request)
        {
            WriteOp();
            (TypeInfo type, LevelInfo bottom, LevelInfo top, int risers, double going, double width) = M3Start(request.TypeId, request.BaseLevelId, request.TopLevelId);
            double radius = request.Radius;
            if (risers < 2)
            {
                throw SpiralRunGeometry.TooFewRisers(risers, top.Elevation - bottom.Elevation, Units);
            }

            double included = SpiralRunGeometry.IncludedAngle(risers, going, radius);
            if (included > request.MaxIncludedAngle)
            {
                throw SpiralRunGeometry.TooManyTurns(risers, going, radius, request.MaxIncludedAngle, Units);
            }

            double runWidth = request.Width ?? width;
            if (radius <= runWidth / 2)
            {
                throw new ToolException("Revit could not create the spiral run (radius " + Units.ToMm(radius).ToString(CultureInfo.InvariantCulture)
                    + " mm): The radius is too small to generate a spiral run at the given justification. Try a larger radius or a narrower width. Nothing was changed.");
            }

            FakeElement stairs = M3Element(type, bottom, top, runWidth, risers);
            stairs.Start = request.Center;
            stairs.Extra["m3.kind"] = "spiral";
            stairs.Extra["m3.radius"] = radius;
            stairs.Extra["m3.startAngle"] = request.StartAngle;
            stairs.Extra["m3.includedAngle"] = included;
            stairs.Extra["m3.clockwise"] = request.Clockwise;
            WriteOp();
            return new CreatedSpiralStairs
            {
                Id = stairs.Id,
                Risers = risers,
                RiserHeight = (top.Elevation - bottom.Elevation) / risers,
                TreadDepth = going,
                Height = top.Elevation - bottom.Elevation,
                Radius = radius,
                StartAngle = request.StartAngle,
                IncludedAngle = included,
                Clockwise = request.Clockwise,
                Width = runWidth,
            };
        }

        public CreatedSketchedStairs CreateSketchedStairs(SketchedStairsRequest request)
        {
            WriteOp();
            (TypeInfo type, LevelInfo bottom, LevelInfo top, int risers, double going, _) = M3Start(request.TypeId, request.BaseLevelId, request.TopLevelId);
            SketchedLayout layout = request.Layout;
            int count = layout.Runs.Count;
            int[] share = SketchedRunGeometry.AllocateRisers(Enumerable.Range(0, count).Select(layout.RunLength).ToList(), risers, going, Units);
            double height = top.Elevation - bottom.Elevation;
            double riserHeight = height / risers;

            FakeElement stairs = M3Element(type, bottom, top, request.Width, risers);
            stairs.Extra["m3.kind"] = "sketched";
            M3LastRuns.Clear();
            var runs = new List<CreatedSketchedRun>();
            int made = 0;
            for (int i = 0; i < count; i++)
            {
                WriteOp();
                SketchedRunCurves curves = SketchedRunGeometry.RunCurves(layout.Runs[i], request.Width, share[i]);
                if (curves.Risers.Count != share[i] || curves.Left.Count != layout.Runs[i].Count)
                {
                    throw new InvalidOperationException("Revit giả: vế " + i + " sai số đường");
                }

                M3LastRuns.Add(curves);
                double length = layout.RunLength(i);
                runs.Add(new CreatedSketchedRun
                {
                    Id = NewId(),
                    Risers = share[i],
                    Length = length,
                    TreadDepth = length / (share[i] - 1),
                    BaseElevation = made * riserHeight,
                });
                made += share[i];
            }

            var landings = new List<string>();
            for (int i = 0; i + 1 < count; i++)
            {
                WriteOp();
                if (M3NoAutomaticLanding && layout.Landings[i].Count < 3)
                {
                    throw SketchedRunGeometry.NoLanding(i);
                }

                landings.Add(M3NoAutomaticLanding ? "sketched" : "automatic");
            }

            stairs.Extra["m3.runs"] = string.Join(";", runs.Select(r => r.Risers.ToString(CultureInfo.InvariantCulture)));
            stairs.Extra["m3.landings"] = string.Join(";", landings);
            stairs.Boundary = layout.Runs.SelectMany(r => r.Select(c => c.Start)).ToList();
            return new CreatedSketchedStairs
            {
                Id = stairs.Id,
                Risers = made,
                RiserHeight = riserHeight,
                Height = height,
                TypeTreadDepth = going,
                Runs = runs,
                Landings = landings,
            };
        }

        private (TypeInfo Type, LevelInfo Bottom, LevelInfo Top, int Risers, double Going, double Width) M3Start(long typeId, long baseLevelId, long topLevelId)
        {
            TypeInfo type = Type(typeId, TypeKind.Stairs);
            LevelInfo bottom = Level(baseLevelId);
            LevelInfo top = Level(topLevelId);
            if (top.Elevation <= bottom.Elevation)
            {
                throw new ToolException("Revit giả: Top level should be higher than base level.");
            }

            (double maxRiserMm, double goingMm, double widthMm) = Nc2StairsRules.TryGetValue(type.Id, out var rule) ? rule : (190, 250, 1000);
            int risers = (int)Math.Ceiling(((top.Elevation - bottom.Elevation) / Mm(maxRiserMm)) - 1e-9);
            return (type, bottom, top, risers, Mm(goingMm), Mm(widthMm));
        }

        private FakeElement M3Element(TypeInfo type, LevelInfo bottom, LevelInfo top, double width, int risers)
        {
            FakeElement stairs = AddElement("Stairs", type.FullName, bottom.Id, typeId: type.Id);
            stairs.TopLevelId = top.Id;
            stairs.Value = width;
            stairs.InListElements = false; // Revit thật: cầu thang không phải FamilyInstance
            stairs.Extra["m3.risers"] = risers;
            for (int i = 0; i < Nc2RailingsPerStairs; i++)
            {
                AddElement("Railings", "Railing: 900mm", bottom.Id, hostId: stairs.Id).InListElements = false;
            }

            return stairs;
        }
    }
}
