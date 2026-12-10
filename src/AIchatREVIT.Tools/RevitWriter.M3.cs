using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M3: phần ghi Revit của cầu thang xoắn và cầu thang theo nét (lớp RevitWriter chia nhiều file, xem
    /// RevitWriter.cs). Dùng đúng cửa vào scope cầu thang của N2: <c>RevitTransactions.StartNewStairs</c> (bắt đầu
    /// <c>StairsEditScope</c>, Revit tạo cầu thang rỗng) rồi MỘT lần <c>RevitTransactions.EditStairs</c> (một Transaction bên trong);
    /// cả cầu thang là một bước Ctrl+Z, lỗi ở đâu thì huỷ hết. Không sửa <c>RevitTransactions.cs</c>.
    /// <para>
    /// Tên API đối chiếu <c>RevitAPI.xml</c> của gói Nice3point 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0 (10/12/2026): <c>StairsRun.CreateSpiralRun</c>,
    /// <c>SetLocationPathForSpiralRun</c>, <c>CreateSketchedRun</c>, <c>StairsLanding.CreateAutomaticLanding</c>, <c>CreateSketchedLanding</c>,
    /// <c>Stairs.DesiredRisersNumber</c> (đặt được), <c>ActualRisersNumber</c>, <c>ActualTreadDepth</c> (đặt được), <c>StairsType.MaxRiserHeight</c>,
    /// <c>MinTreadDepth</c>, <c>StairsRun.BaseElevation</c>, <c>TopElevation</c> có cùng chữ ký ở cả bốn đời, không cần <c>RevitCompat.M3.cs</c>.
    /// Chưa chạy trên Revit thật (<c>docs/checklist-m3.md</c>).
    /// </para>
    /// </summary>
    internal sealed partial class RevitWriter
    {
        public CreatedSpiralStairs CreateSpiralStairs(SpiralStairsRequest request)
        {
            Level baseLevel = GetLevel(request.BaseLevelId);
            Level topLevel = GetLevel(request.TopLevelId);
            ElementId stairsId = RevitTransactions.StartNewStairs(_doc, baseLevel.Id, topLevel.Id);
            return RevitTransactions.EditStairs(_doc, () =>
            {
                Stairs stairs = M3Stairs(stairsId, request.TypeId);
                int needed = stairs.DesiredRisersNumber;
                if (needed < 2)
                {
                    throw SpiralRunGeometry.TooFewRisers(needed, stairs.Height, Units);
                }

                double going = stairs.ActualTreadDepth;
                double radius = request.Radius;
                double included = SpiralRunGeometry.IncludedAngle(needed, going, radius);
                if (included > request.MaxIncludedAngle)
                {
                    throw SpiralRunGeometry.TooManyTurns(needed, going, radius, request.MaxIncludedAngle, Units);
                }

                // Tài liệu API: Z của tâm là cao độ chân vế (toạ độ mô hình), không thấp hơn chân cầu thang.
                var center = new XYZ(request.Center.X, request.Center.Y, BaseZ(baseLevel));
                StairsRun run;
                try
                {
                    run = StairsRun.CreateSpiralRun(_doc, stairsId, center, radius, request.StartAngle, included, request.Clockwise, StairsRunJustification.Center);
                    if (request.Width.HasValue)
                    {
                        run.ActualRunWidth = request.Width.Value;
                    }

                    _doc.Regenerate();

                    // Revit làm tròn theo mặt bậc, có thể lệch một bậc so với cách tính trên; chỉnh góc một lần theo số bậc còn thiếu / thừa.
                    if (stairs.ActualRisersNumber != needed)
                    {
                        double adjusted = included + ((needed - stairs.ActualRisersNumber) * going / radius);
                        if (adjusted > 0 && adjusted <= request.MaxIncludedAngle)
                        {
                            StairsRun.SetLocationPathForSpiralRun(run, center, radius, request.StartAngle, adjusted, request.Clockwise, StairsRunJustification.Center);
                            included = adjusted;
                            _doc.Regenerate();
                        }
                    }
                }
                catch (Autodesk.Revit.Exceptions.ApplicationException ex)
                {
                    throw new ToolException("Revit could not create the spiral run (radius " + Mm(radius) + " mm, angle " + Deg(included)
                        + "°" + (request.Width.HasValue ? ", width " + Mm(request.Width.Value) + " mm" : string.Empty) + "): " + ex.Message
                        + " Try a larger radius or a narrower width. Nothing was changed.", ex);
                }

                if (stairs.ActualRisersNumber != stairs.DesiredRisersNumber)
                {
                    throw new ToolException("Revit made " + stairs.ActualRisersNumber + " risers but this stairs type needs " + stairs.DesiredRisersNumber
                        + " between the levels (radius " + Mm(radius) + " mm, angle " + Deg(included) + "°). Try another radius. Nothing was changed.");
                }

                return new CreatedSpiralStairs
                {
                    Id = RevitCompat.IdValue(stairsId),
                    Risers = stairs.ActualRisersNumber,
                    RiserHeight = stairs.ActualRiserHeight,
                    TreadDepth = stairs.ActualTreadDepth,
                    Height = stairs.Height,
                    Radius = radius,
                    StartAngle = request.StartAngle,
                    IncludedAngle = included,
                    Clockwise = request.Clockwise,
                    Width = run.ActualRunWidth > 0 ? run.ActualRunWidth : (double?)null,
                };
            });
        }

        /// <summary>
        /// Cầu thang theo nét: dựng từng vế (<c>CreateSketchedRun</c>: hai chuỗi biên, các đường bậc, đường đi), vế sau bắt đầu ở đỉnh
        /// vế trước, rồi chiếu nghỉ giữa hai vế liền nhau (Revit tự dựng; không được thì theo đa giác dự phòng của
        /// <see cref="SketchedRunGeometry"/>). Số bậc từng vế chia theo chiều dài; tài liệu API không nói rõ một đường bậc là một bậc
        /// hay đường cuối là mép chiếu nghỉ, nên vế đầu cho N đường bậc, đọc số bậc Revit thật sự dựng, và các vế sau bù chênh lệch
        /// (vế cuối lấy phần còn lại): tổng phải đúng số bậc loại thang cần, không thì huỷ cả cầu thang.
        /// </summary>
        public CreatedSketchedStairs CreateSketchedStairs(SketchedStairsRequest request)
        {
            Level baseLevel = GetLevel(request.BaseLevelId);
            Level topLevel = GetLevel(request.TopLevelId);
            ElementId stairsId = RevitTransactions.StartNewStairs(_doc, baseLevel.Id, topLevel.Id);
            return RevitTransactions.EditStairs(_doc, () =>
            {
                Stairs stairs = M3Stairs(stairsId, request.TypeId);
                int needed = stairs.DesiredRisersNumber;
                double going = stairs.ActualTreadDepth;
                SketchedLayout layout = request.Layout;
                int count = layout.Runs.Count;
                int[] targets = SketchedRunGeometry.AllocateRisers(Enumerable.Range(0, count).Select(layout.RunLength).ToList(), needed, going, Units);
                double z = BaseZ(baseLevel);
                var runs = new List<StairsRun>();
                var created = new List<CreatedSketchedRun>();
                int extra = 0;
                int made = 0;
                double baseElevation = 0;
                for (int i = 0; i < count; i++)
                {
                    int target = i == count - 1 ? needed - made : targets[i];
                    int lines = target - extra;
                    double length = layout.RunLength(i);
                    if (target < 2 || lines < 2)
                    {
                        throw new ToolException("Revit made " + made + " of the " + needed + " risers in the runs before runs[" + i + "], leaving too few for it. "
                            + "Make the runs' lengths closer to their share of the risers. Nothing was changed.");
                    }

                    SketchedRunCurves curves = SketchedRunGeometry.RunCurves(layout.Runs[i], request.Width, lines);
                    StairsRun run;
                    try
                    {
                        run = StairsRun.CreateSketchedRun(_doc, stairsId, baseElevation, M3Curves(curves.Boundaries, z), M3Curves(curves.Risers, z), M3Curves(curves.Path, z));
                        _doc.Regenerate(); // số bậc, cao độ đỉnh vế chỉ đúng sau khi Revit tính lại
                    }
                    catch (Autodesk.Revit.Exceptions.ApplicationException ex)
                    {
                        throw new ToolException("Revit refused runs[" + i + "] (walking line " + Mm(length) + " mm, width " + Mm(request.Width) + " mm, " + lines
                            + " riser lines, base " + Mm(baseElevation) + " mm above the stairs base): " + ex.Message
                            + " Simplify the walking line or change the width. Nothing was changed.", ex);
                    }

                    if (i == 0)
                    {
                        extra = run.ActualRisersNumber - lines;
                    }

                    made += run.ActualRisersNumber;
                    created.Add(new CreatedSketchedRun
                    {
                        Id = RevitCompat.IdValue(run.Id),
                        Risers = run.ActualRisersNumber,
                        Length = length,
                        TreadDepth = length / Math.Max(1, run.ActualRisersNumber - 1),
                        BaseElevation = run.BaseElevation,
                    });
                    runs.Add(run);
                    baseElevation = run.TopElevation;
                }

                var landings = new List<string>();
                for (int i = 0; i + 1 < count; i++)
                {
                    landings.Add(M3Landing(stairsId, runs[i], runs[i + 1], layout.Landings[i], z, i));
                }

                _doc.Regenerate();
                if (stairs.ActualRisersNumber != stairs.DesiredRisersNumber)
                {
                    throw new ToolException("The runs give " + stairs.ActualRisersNumber + " risers (" + string.Join(" + ", created.Select(r => r.Risers)) + "), but this stairs type needs "
                        + stairs.DesiredRisersNumber + " risers between the levels. Check the walking lines (total " + Mm(created.Sum(r => r.Length))
                        + " mm). Nothing was changed.");
                }

                return new CreatedSketchedStairs
                {
                    Id = RevitCompat.IdValue(stairsId),
                    Risers = stairs.ActualRisersNumber,
                    RiserHeight = stairs.ActualRiserHeight,
                    Height = stairs.Height,
                    TypeTreadDepth = going,
                    Runs = created,
                    Landings = landings,
                };
            });
        }

        /// <summary>
        /// Cầu thang rỗng vừa tạo, đổi sang loại khách chọn. Rủi ro đã biết từ bước test N2: <c>DesiredRisersNumber</c> có thể chưa
        /// tính lại theo loại mới sau <c>ChangeTypeId</c>; nên đặt lại số bậc theo chiều cao bậc tối đa của loại (không bao giờ ít
        /// hơn số Revit đang có) và mặt bậc theo mặt bậc tối thiểu của loại.
        /// </summary>
        private Stairs M3Stairs(ElementId stairsId, long typeIdValue)
        {
            Stairs stairs = _doc.GetElement(stairsId) as Stairs
                ?? throw new ToolException("Revit did not create the stairs element. Nothing was changed.");
            ElementId typeId = RevitCompat.ToId(typeIdValue);
            if (stairs.GetTypeId() != typeId)
            {
                stairs.ChangeTypeId(typeId);
            }

            _doc.Regenerate();
            if (_doc.GetElement(typeId) is StairsType type && type.MaxRiserHeight > 0 && stairs.Height > 0)
            {
                int required = (int)Math.Ceiling((stairs.Height / type.MaxRiserHeight) - 1e-9);
                if (stairs.DesiredRisersNumber < required)
                {
                    stairs.DesiredRisersNumber = required;
                }

                if (type.MinTreadDepth > 0 && stairs.ActualTreadDepth < type.MinTreadDepth)
                {
                    stairs.ActualTreadDepth = type.MinTreadDepth;
                }

                _doc.Regenerate();
            }

            if (stairs.DesiredRisersNumber < 1 || stairs.ActualTreadDepth <= 0)
            {
                throw new ToolException("The stairs type gives no risers between these levels. Choose another stairs_type. Nothing was changed.");
            }

            return stairs;
        }

        /// <summary>Chiếu nghỉ giữa hai vế: Revit tự dựng trước; không được thì dựng theo đa giác dự phòng ở đỉnh vế dưới.</summary>
        private string M3Landing(ElementId stairsId, StairsRun lower, StairsRun upper, IReadOnlyList<XY> polygon, double z, int index)
        {
            try
            {
                IList<ElementId> automatic = StairsLanding.CreateAutomaticLanding(_doc, lower.Id, upper.Id);
                if (automatic != null && automatic.Count > 0)
                {
                    return "automatic";
                }
            }
            catch (Autodesk.Revit.Exceptions.ApplicationException)
            {
                // Tài liệu API: vế cong hay vế không thẳng hàng thì Revit có thể không tự dựng được; dựng theo đa giác bên dưới.
            }

            if (polygon.Count < 3)
            {
                // Kiểu nối này không có đa giác dự phòng tránh được cả hai thân vế (SketchedRunGeometry.Landing).
                throw SketchedRunGeometry.NoLanding(index);
            }

            var loop = new CurveLoop();
            for (int k = 0; k < polygon.Count; k++)
            {
                XY a = polygon[k];
                XY b = polygon[(k + 1) % polygon.Count];
                loop.Append(Line.CreateBound(new XYZ(a.X, a.Y, z), new XYZ(b.X, b.Y, z)));
            }

            try
            {
                StairsLanding.CreateSketchedLanding(_doc, stairsId, loop, lower.TopElevation);
            }
            catch (Autodesk.Revit.Exceptions.ApplicationException ex)
            {
                throw new ToolException("Revit could not create the landing between runs[" + index + "] and runs[" + (index + 1) + "] (" + polygon.Count
                    + "-sided outline at " + Mm(lower.TopElevation) + " mm above the stairs base): " + ex.Message
                    + " Move the runs so their ends are closer together. Nothing was changed.", ex);
            }

            return "sketched";
        }

        private static IList<Curve> M3Curves(IEnumerable<PlanCurve> curves, double z) => curves.Select(c => M3Curve(c, z)).ToList();

        private static Curve M3Curve(PlanCurve curve, double z)
        {
            var start = new XYZ(curve.Start.X, curve.Start.Y, z);
            var end = new XYZ(curve.End.X, curve.End.Y, z);
            return curve.IsArc ? (Curve)Arc.Create(start, end, new XYZ(curve.Through!.Value.X, curve.Through.Value.Y, z)) : Line.CreateBound(start, end);
        }

        private static string Deg(double internalAngle) => ToolContext.Text(UnitConverterExtensions.Round(Units.FromInternal(internalAngle, Quantity.Angle), 1));
    }
}
