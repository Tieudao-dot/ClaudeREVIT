namespace AIchatREVIT.Tools.Core
{
    // ===================================================================================================================
    // ĐỢT LV1, LUỒNG L1 "Z và loại" (11/12/2026): các con số khách gặp của create_type, create_material và phần nâng cấp Z. Số đề xuất,
    // chờ chủ dự án duyệt (bảng "Con số chờ chủ dự án duyệt" trong docs/ban-giao/lv1-l1.md). Đổi số thì đổi ở đây.
    // ===================================================================================================================

    public static partial class ToolLimits
    {
        /// <summary>Số lớp cấu tạo tối đa của một loại tường / sàn / mái / trần mới.</summary>
        public const int MaxTypeLayers = 12;

        /// <summary>Bề dày một lớp: nhỏ nhất và lớn nhất, mm (chặn nhập nhầm đơn vị).</summary>
        public const double MinLayerThicknessMm = 0.5;

        public const double MaxLayerThicknessMm = 2000;

        /// <summary>Độ dài tối đa của tên loại / vật liệu (kể cả tiền tố).</summary>
        public const int MaxCreatedNameLength = 120;

        /// <summary>Kênh màu lớn nhất (0–255) và độ trong lớn nhất (phần trăm) của vật liệu.</summary>
        public const int MaxColorChannel = 255;

        public const int MaxTransparencyPercent = 100;

        /// <summary>Số lỗ tối đa trong một sàn.</summary>
        public const int MaxFloorHoles = 20;

        /// <summary>Độ dốc sàn lớn nhất nhận được, độ (chặn số vô lý; sàn dốc thật thường dưới 15°).</summary>
        public const double MaxFloorSlopeDeg = 30;

        /// <summary>Số tầng tối đa một cầu thang nhiều tầng nối thêm phía trên tầng đỉnh.</summary>
        public const int MaxStairsThroughLevels = 10;

        /// <summary>Cung tường: ba điểm gần thẳng hàng hơn mức này (khoảng cách từ điểm giữa tới dây cung, mm) thì từ chối, vì Revit không dựng được cung.</summary>
        public const double MinArcSagittaMm = 5;
    }

    public static partial class ToolDefaults
    {
        /// <summary>Tiền tố tên loại và vật liệu add-in tạo, để khách nhận ra nguồn gốc ("AIchatREVIT – Tường 220").</summary>
        public const string CreatedNamePrefix = "AIchatREVIT – ";

        /// <summary>Mẫu loại tường 220: tô 15 + gạch 190 + tô 15 (mm), nhà phố thông dụng.</summary>
        public const double Wall220PlasterMm = 15;

        public const double Wall220BrickMm = 190;

        /// <summary>Mẫu loại tường 110: tô 10 + gạch 90 + tô 10 (mm), tường ngăn.</summary>
        public const double Wall110PlasterMm = 10;

        public const double Wall110BrickMm = 90;

        /// <summary>Tên vật liệu mẫu tô và gạch tạo cho các mẫu tường (chưa có thì tạo; có rồi thì dùng lại).</summary>
        public const string PresetPlasterMaterial = CreatedNamePrefix + "Vữa tô";

        public const string PresetBrickMaterial = CreatedNamePrefix + "Gạch";

        /// <summary>Màu (đỏ, xanh lá, xanh dương) của vật liệu mẫu: vữa tô xám nhạt, gạch đỏ nâu.</summary>
        public static readonly byte[] PresetPlasterColor = { 225, 222, 214 };

        public static readonly byte[] PresetBrickColor = { 178, 98, 72 };

        /// <summary>Mặc định của create_material khi không nói màu: xám trung tính; độ trong 0 (đặc).</summary>
        public static readonly byte[] MaterialColor = { 160, 160, 160 };

        public const int MaterialTransparencyPercent = 0;

        /// <summary>Lan can tự dựng cho cầu thang nếu Revit chưa tự dựng (khách tắt bằng <c>railings:false</c>).</summary>
        public const bool StairsAutoRailing = true;
    }
}
