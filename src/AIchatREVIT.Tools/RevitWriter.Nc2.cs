using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.DB.Structure;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt nâng cấp N2: phần ghi Revit của dầm, mái, cầu thang (lớp RevitWriter chia nhiều file, xem RevitWriter.cs). Tên API đối
    /// chiếu <c>RevitAPI.xml</c> của gói Nice3point 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0 (09/12/2026): mọi hàm dùng ở đây có
    /// cùng chữ ký ở cả bốn đời, không cần <c>RevitCompat.Nc2.cs</c>. Chưa chạy trên Revit thật (<c>docs/checklist-nc2.md</c>).
    /// </summary>
    internal sealed partial class RevitWriter
    {
        public CreatedBeam CreateBeam(BeamRequest request)
        {
            FamilySymbol symbol = GetSymbol(request.TypeId);
            if (!RevitCompat.IsCategory(symbol.Category, BuiltInCategory.OST_StructuralFraming))
            {
                throw new ToolException("Family type \"" + symbol.FamilyName + ": " + symbol.Name + "\" is not a Structural Framing (beam) type. "
                    + "Call list_types kind=beam. Nothing was changed.");
            }

            Level level = GetLevel(request.LevelId);
            double z = BaseZ(level);
            Line line = Line.CreateBound(new XYZ(request.Start.X, request.Start.Y, z), new XYZ(request.End.X, request.End.Y, z));
            FamilyInstance beam = _doc.Create.NewFamilyInstance(line, symbol, level, StructuralType.Beam);
            double startOffset = request.StartOffset ?? request.LevelOffset;
            double endOffset = request.EndOffset ?? request.LevelOffset;
            if (startOffset != 0 || request.StartOffset.HasValue)
            {
                SetDouble(beam, BuiltInParameter.STRUCTURAL_BEAM_END0_ELEVATION, startOffset, "Start Level Offset");
            }

            if (endOffset != 0 || request.EndOffset.HasValue)
            {
                SetDouble(beam, BuiltInParameter.STRUCTURAL_BEAM_END1_ELEVATION, endOffset, "End Level Offset");
            }

            _doc.Regenerate();
            return new CreatedBeam
            {
                Id = RevitCompat.IdValue(beam.Id),
                Length = (beam.Location as LocationCurve)?.Curve?.Length ?? line.Length,
                StartOffset = DoubleOf(beam, BuiltInParameter.STRUCTURAL_BEAM_END0_ELEVATION),
                EndOffset = DoubleOf(beam, BuiltInParameter.STRUCTURAL_BEAM_END1_ELEVATION),
            };
        }

        public CreatedRoof CreateFootPrintRoof(RoofRequest request)
        {
            Level level = GetLevel(request.LevelId);
            RoofType type = _doc.GetElement(RevitCompat.ToId(request.TypeId)) as RoofType
                ?? throw new ToolException("Roof type " + RevitBackend.Id(request.TypeId) + " no longer exists. Call list_types kind=roof. Nothing was changed.");
            double z = BaseZ(level);
            IReadOnlyList<XY> points = request.Footprint;
            var footprint = new CurveArray();
            var lines = new List<Line>();
            for (int i = 0; i < points.Count; i++)
            {
                XY a = points[i];
                XY b = points[(i + 1) % points.Count];
                Line edge = Line.CreateBound(new XYZ(a.X, a.Y, z), new XYZ(b.X, b.Y, z));
                lines.Add(edge);
                footprint.Append(edge);
            }

            // Lỗi dùng thử S1, CÁCH SỬA THỬ, CHƯA chứng minh trên Revit thật (docs/ban-giao/fb-dung-thu-s1-nghien-cuu.md): Revit có thể đọc
            // tham số out này như tham số vào, nên đưa vào một mảng đã tạo sẵn (nhánh rvt/fb-dung-thu-12-loi @ 67bb8c0 cũng làm vậy).
            var modelCurves = new ModelCurveArray();
            FootPrintRoof roof = _doc.Create.NewFootPrintRoof(footprint, level, type, out modelCurves);
            if (roof == null)
            {
                throw new ToolException("Revit could not create a roof from this outline. Check that the boundary is a simple closed shape. Nothing was changed.");
            }

            // Ghép từng cạnh khách đưa với đường mô hình Revit tạo theo toạ độ hai đầu (không dựa vào thứ tự mảng Revit trả).
            List<ModelCurve> curves = modelCurves.Cast<ModelCurve>().ToList();
            var matched = new List<ModelCurve>();
            for (int i = 0; i < lines.Count; i++)
            {
                ModelCurve? curve = curves.FirstOrDefault(c => SameEdge(c, lines[i]));
                if (curve == null)
                {
                    throw new ToolException("Revit changed the roof outline (edge " + i + " was not kept). Simplify the boundary and try again. Nothing was changed.");
                }

                matched.Add(curve);
                double? slope = i < request.EdgeSlopes.Count ? request.EdgeSlopes[i] : null;
                roof.set_DefinesSlope(curve, slope.HasValue);
                if (slope.HasValue)
                {
                    roof.set_SlopeAngle(curve, slope.Value);
                }
            }

            if (request.BaseOffset != 0)
            {
                SetDouble(roof, BuiltInParameter.ROOF_LEVEL_OFFSET_PARAM, request.BaseOffset, "Base Offset From Level");
            }

            _doc.Regenerate();
            return new CreatedRoof
            {
                Id = RevitCompat.IdValue(roof.Id),
                EdgeSlopes = matched.Select(c => roof.get_DefinesSlope(c) ? roof.get_SlopeAngle(c) : (double?)null).ToList(),
                BaseOffset = DoubleOf(roof, BuiltInParameter.ROOF_LEVEL_OFFSET_PARAM),
                Thickness = (_doc.GetElement(roof.GetTypeId()) as RoofType)?.GetCompoundStructure()?.GetWidth(),
            };
        }

        /// <summary>
        /// Gọi khi KHÔNG có Transaction nào mở (lệnh khai <see cref="WriteScope.StairsEdit"/>): <see cref="RevitTransactions"/> bắt
        /// đầu chế độ sửa cầu thang (Revit tạo cầu thang rỗng giữa hai tầng), rồi mọi thay đổi chạy trong Transaction bên trong.
        /// Vế thang: <c>StairsRun.CreateStraightRun</c> (tài liệu: số bậc = độ dài đường đi lên làm tròn theo bề rộng mặt bậc).
        /// </summary>
        public CreatedStairs CreateStraightStairs(StairsRequest request)
        {
            Level baseLevel = GetLevel(request.BaseLevelId);
            Level topLevel = GetLevel(request.TopLevelId);
            // Lỗi dùng thử S10: chụp lan can đã có TRƯỚC khi cầu thang được tạo (những cái này không bao giờ bị gỡ).
            HashSet<long>? railingsBefore = request.RemoveRailings ? AllRailingIds() : null;
            if (request.ThroughLevelIds.Count > 0 || request.CutFloorLevelId.HasValue || request.RemoveRailings)
            {
                // Chỉ khi có việc làm sau scope mà khách chủ động xin (nối tầng, khoét sàn, không lan can) mới bọc thêm một TransactionGroup: lệnh
                // cầu thang thường (kể cả lan can bù) giữ nguyên cấu trúc cũ (chỉ scope).
                RevitTransactions.BeginStairsGroup(_doc);
            }

            ElementId stairsId = RevitTransactions.StartNewStairs(_doc, baseLevel.Id, topLevel.Id);
            CreatedStairs result = RevitTransactions.EditStairs(_doc, () =>
            {
                Stairs stairs = _doc.GetElement(stairsId) as Stairs
                    ?? throw new ToolException("Revit did not create the stairs element. Nothing was changed.");
                ElementId typeId = RevitCompat.ToId(request.TypeId);
                if (stairs.GetTypeId() != typeId)
                {
                    stairs.ChangeTypeId(typeId);
                }

                _doc.Regenerate();
                int needed = stairs.DesiredRisersNumber;
                double going = stairs.ActualTreadDepth;
                if (needed < 1 || going <= 0)
                {
                    throw new ToolException("The stairs type gives no risers between these levels. Choose another stairs_type. Nothing was changed.");
                }

                double z = BaseZ(baseLevel);
                XY start = request.Start;
                XY end;
                if (request.End.HasValue)
                {
                    end = request.End.Value;
                }
                else
                {
                    double length = (needed - 1) * going;
                    end = new XY(start.X + (request.Direction.X * length), start.Y + (request.Direction.Y * length));
                }

                StairsRun run;
                try
                {
                    run = StairsRun.CreateStraightRun(_doc, stairsId, Path(start, end, z), StairsRunJustification.Center);
                    if (request.Width.HasValue)
                    {
                        run.ActualRunWidth = request.Width.Value;
                    }

                    _doc.Regenerate();

                    // Theo hướng: số bậc phải đủ lên tới tầng trên. Revit làm tròn độ dài theo mặt bậc, có thể lệch một bậc so với
                    // cách tính trên: chỉnh độ dài một lần theo số bậc còn thiếu / thừa.
                    if (!request.End.HasValue && stairs.ActualRisersNumber != needed)
                    {
                        double length = start.DistanceTo(end) + ((needed - stairs.ActualRisersNumber) * going);
                        if (length > 0)
                        {
                            end = new XY(start.X + (request.Direction.X * length), start.Y + (request.Direction.Y * length));
                            StairsRun.SetLocationPathForStraightRun(run, Path(start, end, z));
                            _doc.Regenerate();
                        }
                    }
                }
                catch (Autodesk.Revit.Exceptions.ApplicationException ex)
                {
                    throw new ToolException("Revit could not create the stairs run: " + ex.Message + " Check the start point, the direction and the width. Nothing was changed.", ex);
                }

                if (stairs.ActualRisersNumber != stairs.DesiredRisersNumber)
                {
                    double neededLength = (stairs.DesiredRisersNumber - 1) * going;
                    throw new ToolException("The run from start to end gives " + stairs.ActualRisersNumber + " risers, but this stairs type needs "
                        + stairs.DesiredRisersNumber + " risers between the levels (a run of about " + Mm(neededLength) + " mm). "
                        + (request.End.HasValue ? "Move end so the run is about " + Mm(neededLength) + " mm long, or give direction_deg instead of end. " : string.Empty)
                        + "Nothing was changed.");
                }

                return new CreatedStairs
                {
                    Id = RevitCompat.IdValue(stairsId),
                    Start = start,
                    End = end,
                    Risers = stairs.ActualRisersNumber,
                    RiserHeight = stairs.ActualRiserHeight,
                    TreadDepth = stairs.ActualTreadDepth,
                    Width = run.ActualRunWidth > 0 ? run.ActualRunWidth : (double?)null,
                    Height = stairs.Height,
                };
            });

            QueueStairsFollowUp(stairsId, request, result, railingsBefore);
            return result;
        }

        private static Line Path(XY start, XY end, double z) => Line.CreateBound(new XYZ(start.X, start.Y, z), new XYZ(end.X, end.Y, z));

        private static bool SameEdge(ModelCurve curve, Line line)
        {
            Curve? geometry = curve.GeometryCurve;
            if (geometry == null || !geometry.IsBound)
            {
                return false;
            }

            double tolerance = Units.Mm(ToolLimits.PointToleranceMm);
            XYZ a = geometry.GetEndPoint(0), b = geometry.GetEndPoint(1), p = line.GetEndPoint(0), q = line.GetEndPoint(1);
            return (Flat(a, p) < tolerance && Flat(b, q) < tolerance) || (Flat(a, q) < tolerance && Flat(b, p) < tolerance);
        }

        /// <summary>Khoảng cách trên mặt bằng (bỏ Z: đường mô hình có thể nằm ở mặt phẳng khác cao độ tầng).</summary>
        private static double Flat(XYZ a, XYZ b) => Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y)));

        private static double? DoubleOf(Element element, BuiltInParameter id)
        {
            Parameter? parameter = element.get_Parameter(id);
            return parameter != null && parameter.HasValue && parameter.StorageType == StorageType.Double ? parameter.AsDouble() : (double?)null;
        }
    }
}
