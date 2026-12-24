using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Đợt nâng cấp N2: phần giả của dầm, mái, cầu thang. Dùng kho phần tử chung; mọi thao tác ghi gọi <see cref="WriteOp"/> đầu
    /// tiên, thao tác đọc gọi <see cref="Touch"/>. Cầu thang giả tính số bậc như Revit: số bậc = trần(chiều cao tầng / chiều cao
    /// bậc tối đa của loại), độ dài vế = (số bậc − 1) × bề rộng mặt bậc.
    /// </summary>
    internal sealed partial class FakeRevit
    {
        /// <summary>Quy tắc của loại thang giả: chiều cao bậc tối đa, bề rộng mặt bậc, bề rộng vế mặc định (mm).</summary>
        public Dictionary<long, (double MaxRiserMm, double GoingMm, double WidthMm)> Nc2StairsRules { get; } =
            new Dictionary<long, (double MaxRiserMm, double GoingMm, double WidthMm)>();

        /// <summary>Số lan can Revit giả tự dựng cho mỗi cầu thang (mặc định 0, như khi tạo qua API chưa thấy lan can).</summary>
        public int Nc2RailingsPerStairs { get; set; }

        /// <summary>
        /// Bước test N2: Revit giả từ chối cầu thang SAU khi đã dựng cầu thang và lan can (như Revit thật báo lỗi khi đóng chế độ sửa
        /// cầu thang): thử "lỗi giữa chừng không để cầu thang dở".
        /// </summary>
        public bool Nc2FailAfterStairsBuilt { get; set; }

        /// <summary>Số lần đọc lan can của cầu thang (bước test N2: không đọc khi lệnh đã lỗi).</summary>
        public int Nc2RailingReads { get; private set; }

        public CreatedBeam CreateBeam(BeamRequest request)
        {
            WriteOp();
            TypeInfo type = Type(request.TypeId, TypeKind.Beam);
            Level(request.LevelId);
            FakeElement beam = AddElement(type.Category, type.FullName, request.LevelId, request.Start, request.End, typeId: type.Id);
            beam.Value = request.Start.DistanceTo(request.End);
            beam.Extra["nc2.levelOffset"] = request.LevelOffset;
            double startOffset = request.StartOffset ?? request.LevelOffset;
            double endOffset = request.EndOffset ?? request.LevelOffset;
            if (request.StartOffset.HasValue || request.EndOffset.HasValue)
            {
                beam.Extra["lv1l1.startOffset"] = startOffset;
                beam.Extra["lv1l1.endOffset"] = endOffset;
            }

            return new CreatedBeam { Id = beam.Id, Length = beam.Value, StartOffset = startOffset, EndOffset = endOffset };
        }

        public CreatedRoof CreateFootPrintRoof(RoofRequest request)
        {
            WriteOp();
            TypeInfo type = Type(request.TypeId, TypeKind.Roof);
            Level(request.LevelId);
            if (request.Footprint.Count < 3 || request.EdgeSlopes.Count != request.Footprint.Count)
            {
                throw new InvalidOperationException("Mái giả: đường bao và độ dốc không khớp");
            }

            if (PlanGeometry.SignedArea(request.Footprint) <= 0)
            {
                throw new InvalidOperationException("Mái giả: đường bao phải ngược chiều kim đồng hồ");
            }

            FakeElement roof = AddElement("Roofs", type.FullName, request.LevelId, typeId: type.Id);
            roof.Boundary = request.Footprint.ToList();
            roof.Value = request.BaseOffset;
            roof.InListElements = false; // Revit thật: mái không phải FamilyInstance, list_elements không liệt kê
            roof.Extra["nc2.slopes"] = string.Join(";", request.EdgeSlopes.Select(s => s.HasValue ? s.Value.ToString("R", CultureInfo.InvariantCulture) : "-"));
            return new CreatedRoof { Id = roof.Id, EdgeSlopes = request.EdgeSlopes.ToList(), BaseOffset = request.BaseOffset, Thickness = Mm(400) };
        }

        public CreatedStairs CreateStraightStairs(StairsRequest request)
        {
            WriteOp();
            HashSet<long> railingsBefore = FbS10RailingIds();
            TypeInfo type = Type(request.TypeId, TypeKind.Stairs);
            LevelInfo bottom = Level(request.BaseLevelId);
            LevelInfo top = Level(request.TopLevelId);
            if (top.Elevation <= bottom.Elevation)
            {
                throw new ToolException("Revit giả: Top level should be higher than base level.");
            }

            (double maxRiserMm, double goingMm, double widthMm) = Nc2StairsRules.TryGetValue(type.Id, out var rule) ? rule : (190, 250, 1000);
            double height = top.Elevation - bottom.Elevation;
            double going = Mm(goingMm);
            int risers = (int)Math.Ceiling((height / Mm(maxRiserMm)) - 1e-9);
            double needed = (risers - 1) * going;
            XY end;
            if (request.End.HasValue)
            {
                end = request.End.Value;
                int actual = (int)Math.Round(request.Start.DistanceTo(end) / going) + 1;
                if (actual != risers)
                {
                    throw new ToolException("The run from start to end gives " + actual + " risers, but this stairs type needs " + risers
                        + " risers between the levels (a run of about " + Units.ToMm(needed).ToString(CultureInfo.InvariantCulture) + " mm). Nothing was changed.");
                }
            }
            else
            {
                end = new XY(request.Start.X + (request.Direction.X * needed), request.Start.Y + (request.Direction.Y * needed));
            }

            double width = request.Width ?? Mm(widthMm);
            FakeElement stairs = AddElement("Stairs", type.FullName, bottom.Id, request.Start, end, typeId: type.Id);
            stairs.TopLevelId = top.Id;
            stairs.Value = width;
            stairs.InListElements = false; // Revit thật: cầu thang không phải FamilyInstance
            stairs.Extra["nc2.risers"] = risers;
            for (int i = 0; i < Nc2RailingsPerStairs; i++)
            {
                AddElement("Railings", "Railing: 900mm", bottom.Id, hostId: stairs.Id).InListElements = false;
            }

            if (Nc2FailAfterStairsBuilt)
            {
                throw new ToolException("Revit rejected the stairs. Revit said: fake failure. The whole command was rolled back; nothing was changed.");
            }

            var result = new CreatedStairs
            {
                Id = stairs.Id,
                Start = request.Start,
                End = end,
                Risers = risers,
                RiserHeight = height / risers,
                TreadDepth = going,
                Width = width,
                Height = height,
            };
            FbS10RemoveRailings(stairs, request, result, railingsBefore);
            Lv1L1StairsFollowUp(stairs, request, result);
            return result;
        }

        public int? CountStairsRailings(long stairsId)
        {
            Touch("CountStairsRailings");
            Nc2RailingReads++;
            return ElementsOf("Railings").Count(e => e.HostId == stairsId);
        }
    }
}
