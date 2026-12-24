using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Đợt nâng cấp N2: phần đọc Revit mới (cài thật ở <c>Tools/RevitBackend.Nc2.cs</c>, giả ở <c>FakeRevit.Nc2.cs</c>).</summary>
    public partial interface IRevitBackend
    {
        /// <summary>
        /// Số lan can gắn với cầu thang (đọc SAU khi bước hoàn tác của cầu thang đã đóng, vì Revit chỉ dựng lan can khi kết thúc
        /// chế độ sửa cầu thang), hoặc null nếu không đọc được.
        /// </summary>
        int? CountStairsRailings(long stairsId);
    }

    /// <summary>Đợt nâng cấp N2: thao tác ghi mới (cài thật ở <c>Tools/RevitWriter.Nc2.cs</c>, giả ở <c>FakeRevit.Nc2.cs</c>).</summary>
    public partial interface IRevitWriter
    {
        /// <summary>Một dầm (family Structural Framing) theo đoạn thẳng trên tầng.</summary>
        CreatedBeam CreateBeam(BeamRequest request);

        /// <summary>Một mái theo đường bao (footprint roof), độ dốc theo từng cạnh.</summary>
        CreatedRoof CreateFootPrintRoof(RoofRequest request);

        /// <summary>
        /// Một cầu thang một vế thẳng từ tầng dưới lên tầng trên. Chỉ chạy được khi lệnh khai <see cref="WriteScope.StairsEdit"/>:
        /// bản Revit thật tự mở chế độ sửa cầu thang (<c>StairsEditScope</c>) qua <c>RevitTransactions</c>, không có Transaction
        /// nào đang mở lúc gọi.
        /// </summary>
        CreatedStairs CreateStraightStairs(StairsRequest request);
    }

    /// <summary>Đơn vị nội bộ.</summary>
    public sealed class BeamRequest
    {
        public XY Start { get; set; }

        public XY End { get; set; }

        public long TypeId { get; set; }

        public long LevelId { get; set; }

        /// <summary>Độ lệch cao độ hai đầu dầm so với tầng (Start / End Level Offset), đơn vị nội bộ.</summary>
        public double LevelOffset { get; set; }

        /// <summary>Đợt LV1 (L1): lệch riêng của đầu đầu / đầu cuối (dầm dốc); null = dùng <see cref="LevelOffset"/>.</summary>
        public double? StartOffset { get; set; }

        public double? EndOffset { get; set; }
    }

    public sealed class CreatedBeam
    {
        public long Id { get; set; }

        /// <summary>Chiều dài đường định vị thực (đơn vị nội bộ).</summary>
        public double Length { get; set; }

        /// <summary>Độ lệch thực của hai đầu so với tầng (đơn vị nội bộ), nếu đọc được.</summary>
        public double? StartOffset { get; set; }

        public double? EndOffset { get; set; }
    }

    /// <summary>Đơn vị nội bộ; độ dốc là tỉ số dốc của Revit (cao / dài, 0,5 = 26,57°).</summary>
    public sealed class RoofRequest
    {
        /// <summary>Đường bao mái (đã cộng đua mái), ngược chiều kim đồng hồ, không lặp điểm đầu ở cuối.</summary>
        public IReadOnlyList<XY> Footprint { get; set; } = new XY[0];

        /// <summary>Tỉ số dốc của cạnh i (từ điểm i tới điểm i+1); null = cạnh không tạo dốc.</summary>
        public IReadOnlyList<double?> EdgeSlopes { get; set; } = new double?[0];

        public long TypeId { get; set; }

        public long LevelId { get; set; }

        /// <summary>Base Offset From Level, đơn vị nội bộ.</summary>
        public double BaseOffset { get; set; }
    }

    public sealed class CreatedRoof
    {
        public long Id { get; set; }

        /// <summary>Tỉ số dốc thực từng cạnh, đọc lại từ Revit (null = cạnh không tạo dốc), cùng thứ tự với yêu cầu.</summary>
        public IReadOnlyList<double?> EdgeSlopes { get; set; } = new double?[0];

        /// <summary>Base Offset From Level thực, đơn vị nội bộ, nếu đọc được.</summary>
        public double? BaseOffset { get; set; }

        /// <summary>Bề dày mái theo loại, đơn vị nội bộ, nếu đọc được.</summary>
        public double? Thickness { get; set; }
    }

    /// <summary>Đơn vị nội bộ.</summary>
    public sealed class StairsRequest
    {
        public long BaseLevelId { get; set; }

        public long TopLevelId { get; set; }

        public long TypeId { get; set; }

        /// <summary>Điểm đầu đường đi lên (giữa vế thang).</summary>
        public XY Start { get; set; }

        /// <summary>Điểm cuối do khách cho (độ dài vế đúng bằng đoạn này), hoặc null để Revit tính độ dài theo loại thang.</summary>
        public XY? End { get; set; }

        /// <summary>Hướng đi lên, véc-tơ đơn vị trên mặt bằng (dùng khi <see cref="End"/> null).</summary>
        public XY Direction { get; set; }

        /// <summary>Bề rộng vế thang, hoặc null để giữ bề rộng của loại thang.</summary>
        public double? Width { get; set; }

        /// <summary>Đợt LV1 (L1): các tầng nối thêm phía trên <see cref="TopLevelId"/> (cầu thang nhiều tầng), từ thấp lên cao; rỗng = một tầng.</summary>
        public IReadOnlyList<long> ThroughLevelIds { get; set; } = new long[0];

        /// <summary>Đợt LV1 (L1): loại lan can để dựng nếu Revit chưa tự dựng; null = không dựng thêm.</summary>
        public long? RailingTypeId { get; set; }

        /// <summary>
        /// S10 (chủ dự án duyệt 24/12/2026): khách dặn không lan can thì gỡ các lan can Revit vừa tự dựng cho CHÍNH cầu thang này, trong cùng lệnh và
        /// cùng một bước Ctrl+Z, không hỏi. Không đụng lan can nào khác.
        /// </summary>
        public bool RemoveRailings { get; set; }

        /// <summary>Đợt LV1 (L1): khoét lỗ trên sàn ở tầng này (tầng đỉnh) chỗ cầu thang xuyên qua; null = không khoét.</summary>
        public long? CutFloorLevelId { get; set; }
    }

    public sealed class CreatedStairs
    {
        public long Id { get; set; }

        /// <summary>Điểm đầu và cuối thực của đường đi lên (đơn vị nội bộ).</summary>
        public XY Start { get; set; }

        public XY End { get; set; }

        /// <summary>Số bậc đứng (riser) thực.</summary>
        public int Risers { get; set; }

        /// <summary>Chiều cao bậc thực, bề rộng mặt bậc (going) thực, bề rộng vế thực, chiều cao thang: đơn vị nội bộ.</summary>
        public double RiserHeight { get; set; }

        public double TreadDepth { get; set; }

        public double? Width { get; set; }

        public double Height { get; set; }

        /// <summary>Đợt LV1 (L1): số tầng đã nối thêm (cầu thang nhiều tầng).</summary>
        public int ConnectedLevels { get; set; }

        /// <summary>Đợt LV1 (L1): số sàn đã khoét lỗ cho cầu thang.</summary>
        public int FloorsCut { get; set; }

        /// <summary>Đợt LV1 (L1): số lan can add-in dựng thêm vì Revit chưa tự dựng (0 nếu Revit đã dựng hoặc không có loại lan can).</summary>
        public int RailingsAdded { get; set; }

        /// <summary>S10: số lan can Revit tự dựng cho cầu thang này đã được gỡ theo lời khách.</summary>
        public int RailingsRemoved { get; set; }
    }
}
