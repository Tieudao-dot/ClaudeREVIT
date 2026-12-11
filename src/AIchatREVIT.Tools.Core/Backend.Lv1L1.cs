using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    // =====================================================================================================================
    // ĐỢT LV1, LUỒNG L1 "Z và loại" (11/12/2026): loại / vật liệu mới và các trường thêm của yêu cầu Z. Tên phương thức mới có tiền
    // tố Lv1L1 để các luồng chạy song song không trùng. Số đo là đơn vị nội bộ (lớp lệnh đã đổi qua Units).
    // =====================================================================================================================

    /// <summary>Thao tác ghi mới của luồng L1 (cài thật ở <c>Tools/RevitWriter.Lv1L1.cs</c>, giả ở <c>FakeRevit.Lv1L1.cs</c>).</summary>
    public partial interface IRevitWriter
    {
        /// <summary>Tạo một vật liệu (Material.Create) với màu, độ trong, mẫu tô.</summary>
        Lv1L1CreatedMaterial Lv1L1CreateMaterial(Lv1L1MaterialRequest request);

        /// <summary>
        /// Tạo một loại tường / sàn / mái / trần bằng cách nhân bản loại có sẵn và đặt lớp cấu tạo (cùng một Transaction với các vật
        /// liệu mới của <see cref="Lv1L1TypeRequest.NewMaterials"/>, tạo trước).
        /// </summary>
        Lv1L1CreatedType Lv1L1CreateType(Lv1L1TypeRequest request);
    }

    /// <summary>Chức năng của một lớp cấu tạo (theo <c>MaterialFunctionAssignment</c> của Revit).</summary>
    public enum Lv1L1LayerFunction
    {
        Structure,
        Substrate,
        Insulation,
        Finish1,
        Finish2,
        Membrane,
    }

    /// <summary>Đường định vị của tường (theo <c>WallLocationLine</c>: giá trị số trùng với tham số WALL_KEY_REF_PARAM).</summary>
    public enum Lv1L1LocationLine
    {
        Center = 0,
        CoreCenter = 1,
        FinishExterior = 2,
        FinishInterior = 3,
        CoreExterior = 4,
        CoreInterior = 5,
    }

    public sealed class Lv1L1MaterialRequest
    {
        public string Name { get; set; } = string.Empty;

        public byte Red { get; set; }

        public byte Green { get; set; }

        public byte Blue { get; set; }

        /// <summary>0 (đặc) tới 100 (trong suốt hẳn).</summary>
        public int TransparencyPercent { get; set; }

        /// <summary>Tên mẫu tô bề mặt / mặt cắt (mẫu có sẵn trong dự án), hoặc null.</summary>
        public string? SurfacePattern { get; set; }

        public string? CutPattern { get; set; }
    }

    public sealed class Lv1L1CreatedMaterial
    {
        public long Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }

    public sealed class Lv1L1LayerRequest
    {
        /// <summary>Vật liệu có sẵn, hoặc null nếu dùng <see cref="NewMaterialIndex"/>.</summary>
        public long? MaterialId { get; set; }

        /// <summary>Vị trí trong <see cref="Lv1L1TypeRequest.NewMaterials"/> khi vật liệu được tạo cùng lệnh.</summary>
        public int? NewMaterialIndex { get; set; }

        /// <summary>Bề dày, đơn vị nội bộ.</summary>
        public double Thickness { get; set; }

        public Lv1L1LayerFunction Function { get; set; }
    }

    public sealed class Lv1L1TypeRequest
    {
        /// <summary>Wall, Floor, Roof hoặc Ceiling.</summary>
        public TypeKind Kind { get; set; }

        public string Name { get; set; } = string.Empty;

        /// <summary>Loại có sẵn để nhân bản.</summary>
        public long BasedOnId { get; set; }

        /// <summary>Các lớp từ ngoài (hoặc trên) vào trong (hoặc dưới).</summary>
        public IReadOnlyList<Lv1L1LayerRequest> Layers { get; set; } = new Lv1L1LayerRequest[0];

        /// <summary>Vật liệu tạo mới trước khi tạo loại (các lớp tham chiếu qua <see cref="Lv1L1LayerRequest.NewMaterialIndex"/>).</summary>
        public IReadOnlyList<Lv1L1MaterialRequest> NewMaterials { get; set; } = new Lv1L1MaterialRequest[0];
    }

    public sealed class Lv1L1CreatedType
    {
        public long Id { get; set; }

        public string Name { get; set; } = string.Empty;

        /// <summary>Tổng bề dày thực (đơn vị nội bộ), nếu đọc được.</summary>
        public double? TotalThickness { get; set; }

        public IReadOnlyList<Lv1L1CreatedMaterial> CreatedMaterials { get; set; } = new Lv1L1CreatedMaterial[0];

        /// <summary>Các lớp đọc lại từ Revit.</summary>
        public IReadOnlyList<LayerInfo> Layers { get; set; } = new LayerInfo[0];
    }

    /// <summary>Một lớp cấu tạo của loại tường / sàn / mái / trần, để Claude đọc ("tô 15 + gạch 190 + tô 15").</summary>
    public sealed class LayerInfo
    {
        public LayerInfo(string material, double thickness, string function)
        {
            Material = material;
            Thickness = thickness;
            Function = function;
        }

        /// <summary>Tên vật liệu ("&lt;by category&gt;" nếu lớp chưa có vật liệu).</summary>
        public string Material { get; }

        /// <summary>Bề dày, đơn vị nội bộ.</summary>
        public double Thickness { get; }

        /// <summary>structure, substrate, insulation, finish1, finish2, membrane, hoặc other.</summary>
        public string Function { get; }
    }

    /// <summary>Ngữ cảnh một lần của get_model_info: loại mặc định, dự án, view (đợt LV1, luồng L1).</summary>
    public sealed class ModelContext
    {
        public long? ActiveViewId { get; set; }

        public int? ActiveViewScale { get; set; }

        public int SelectionCount { get; set; }

        public string? ProjectName { get; set; }

        public string? ProjectNumber { get; set; }

        public string? ProjectAddress { get; set; }

        public string? ProjectClient { get; set; }

        public string? ProjectStatus { get; set; }

        /// <summary>Có ít nhất một khung tên (title block) nạp trong dự án.</summary>
        public bool HasTitleBlockType { get; set; }

        /// <summary>Số cảnh báo hiện có của Revit (null nếu không đọc được).</summary>
        public int? WarningCount { get; set; }
    }

    /// <summary>Vùng cao độ của phần tử (đơn vị nội bộ): hộp bao Z và độ lệch chân / đỉnh so với tầng, nếu có.</summary>
    public sealed class ZExtent
    {
        public double MinZ { get; set; }

        public double MaxZ { get; set; }

        public double? BaseOffset { get; set; }

        public double? TopOffset { get; set; }
    }

    /// <summary>Đọc ngữ cảnh get_model_info; cài thật ở <c>Tools/RevitBackend.Lv1L1.cs</c>, giả ở <c>FakeRevit.Lv1L1.cs</c>.</summary>
    public partial interface IRevitBackend
    {
        /// <summary>Phần ngữ cảnh thêm của get_model_info: view, vùng chọn, thông tin dự án, khung tên, số cảnh báo.</summary>
        ModelContext Lv1L1GetModelContext();
    }
}
