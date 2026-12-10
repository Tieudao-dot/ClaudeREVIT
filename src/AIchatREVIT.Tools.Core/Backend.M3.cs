using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M3: thao tác ghi cầu thang xoắn và cầu thang theo nét (cài thật ở <c>Tools/RevitWriter.M3.cs</c>, giả ở
    /// <c>FakeRevit.M3.cs</c>). Cả hai chỉ chạy được khi lệnh khai <see cref="WriteScope.StairsEdit"/>: bản Revit thật bắt đầu chế
    /// độ sửa cầu thang (<c>StairsEditScope</c>) qua <c>RevitTransactions.StartNewStairs</c> rồi dựng vế, chiếu nghỉ trong
    /// <c>RevitTransactions.EditStairs</c>; cả cầu thang là MỘT bước Ctrl+Z, lỗi ở đâu thì huỷ hết.
    /// </summary>
    public partial interface IRevitWriter
    {
        /// <summary>Một cầu thang một vế cong quanh tâm (vế xoắn, <c>StairsRun.CreateSpiralRun</c>) từ tầng dưới lên tầng trên.</summary>
        CreatedSpiralStairs CreateSpiralStairs(SpiralStairsRequest request);

        /// <summary>
        /// Một cầu thang nhiều vế theo nét (<c>StairsRun.CreateSketchedRun</c>), chiếu nghỉ giữa các vế liền nhau. Đường đi, chiếu
        /// nghỉ dự phòng đã tính sẵn ở <see cref="SketchedLayout"/>; số bậc từng vế chia theo <see cref="SketchedRunGeometry.AllocateRisers"/>.
        /// </summary>
        CreatedSketchedStairs CreateSketchedStairs(SketchedStairsRequest request);
    }

    /// <summary>Đơn vị nội bộ; góc là góc nội bộ (radian trên Revit thật).</summary>
    public sealed class SpiralStairsRequest
    {
        public long BaseLevelId { get; set; }

        public long TopLevelId { get; set; }

        public long TypeId { get; set; }

        /// <summary>Tâm cung đường đi trên mặt bằng.</summary>
        public XY Center { get; set; }

        /// <summary>Bán kính đường đi giữa vế.</summary>
        public double Radius { get; set; }

        /// <summary>Góc của điểm đầu đường đi, đo ngược chiều kim đồng hồ từ trục +X.</summary>
        public double StartAngle { get; set; }

        /// <summary>Góc quay tính theo số bậc của loại thang (<see cref="SpiralRunGeometry.IncludedAngle"/>) lớn nhất nhận được (<see cref="ToolLimits.MaxSpiralAngleDeg"/> đã đổi sang góc nội bộ).</summary>
        public double MaxIncludedAngle { get; set; }

        public bool Clockwise { get; set; }

        /// <summary>Bề rộng vế, hoặc null để giữ bề rộng của loại thang.</summary>
        public double? Width { get; set; }
    }

    public sealed class CreatedSpiralStairs
    {
        public long Id { get; set; }

        public int Risers { get; set; }

        /// <summary>Chiều cao bậc, bề rộng mặt bậc (đo trên đường đi), chiều cao thang, bán kính: đơn vị nội bộ.</summary>
        public double RiserHeight { get; set; }

        public double TreadDepth { get; set; }

        public double Height { get; set; }

        public double Radius { get; set; }

        /// <summary>Góc đầu và góc quay thực (góc nội bộ).</summary>
        public double StartAngle { get; set; }

        public double IncludedAngle { get; set; }

        public bool Clockwise { get; set; }

        public double? Width { get; set; }
    }

    /// <summary>Đơn vị nội bộ.</summary>
    public sealed class SketchedStairsRequest
    {
        public long BaseLevelId { get; set; }

        public long TopLevelId { get; set; }

        public long TypeId { get; set; }

        /// <summary>Bề rộng vế.</summary>
        public double Width { get; set; }

        /// <summary>Đường đi từng vế (đã cắt bớt ở chiếu nghỉ góc) và chiếu nghỉ dự phòng, đã đổi sang đơn vị nội bộ.</summary>
        public SketchedLayout Layout { get; set; } = new SketchedLayout(new List<IReadOnlyList<PlanCurve>>(), new List<IReadOnlyList<XY>>(), new List<bool>());
    }

    public sealed class CreatedSketchedStairs
    {
        public long Id { get; set; }

        /// <summary>Tổng số bậc thực, chiều cao bậc thực, chiều cao thang (đơn vị nội bộ).</summary>
        public int Risers { get; set; }

        public double RiserHeight { get; set; }

        public double Height { get; set; }

        /// <summary>Bề rộng mặt bậc của loại thang (đơn vị nội bộ): vế nào có mặt bậc ngắn hơn thì kết quả nhắc Claude.</summary>
        public double TypeTreadDepth { get; set; }

        public IReadOnlyList<CreatedSketchedRun> Runs { get; set; } = new CreatedSketchedRun[0];

        /// <summary>Cách dựng từng chiếu nghỉ, theo thứ tự: "automatic" (Revit tự dựng) hoặc "sketched" (theo đa giác dự phòng).</summary>
        public IReadOnlyList<string> Landings { get; set; } = new string[0];
    }

    public sealed class CreatedSketchedRun
    {
        public long Id { get; set; }

        public int Risers { get; set; }

        /// <summary>Độ dài đường đi, bề rộng mặt bậc trung bình (độ dài / số mặt bậc), cao độ chân vế so với chân thang.</summary>
        public double Length { get; set; }

        public double TreadDepth { get; set; }

        public double BaseElevation { get; set; }
    }
}
