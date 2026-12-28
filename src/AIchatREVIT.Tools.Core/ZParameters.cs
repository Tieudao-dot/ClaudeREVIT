using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Bộ tham số Z đã đọc: chân (tầng + lệch), đỉnh (tầng + lệch) hoặc chiều cao tự do. Chưa áp vào lệnh nào.</summary>
    public sealed class ZSpec
    {
        public ZSpec(string? baseLevel, double baseOffsetMm, string? topLevel, double topOffsetMm, double? heightMm)
        {
            BaseLevel = baseLevel;
            BaseOffsetMm = baseOffsetMm;
            TopLevel = topLevel;
            TopOffsetMm = topOffsetMm;
            HeightMm = heightMm;
        }

        /// <summary>Tên tầng gốc; null thì lệnh tự dùng tầng mặc định của nó.</summary>
        public string? BaseLevel { get; }

        public double BaseOffsetMm { get; }

        /// <summary>Tên tầng đỉnh (đỉnh bám tầng đó); loại trừ với <see cref="HeightMm"/>.</summary>
        public string? TopLevel { get; }

        public double TopOffsetMm { get; }

        /// <summary>Chiều cao tự do (mm), không bám tầng đỉnh; loại trừ với <see cref="TopLevel"/>.</summary>
        public double? HeightMm { get; }
    }

    /// <summary>
    /// Bộ tham số Z dùng chung cho mọi lệnh dựng khối (bước 0 của đợt nâng cấp lệnh vẽ, mục 3A của kế hoạch): <c>base_level</c>,
    /// <c>base_offset_mm</c>, <c>top_level</c>, <c>top_offset_mm</c>, <c>height_mm</c>. Lõi không phụ thuộc Revit. Luồng L1 áp vào từng
    /// lệnh bằng <see cref="AddTo"/> và <see cref="Read"/>; bước 0 chỉ dựng hàm và test, không đổi lệnh nào.
    /// </summary>
    public static class ZParameters
    {
        public const string BaseLevel = "base_level";
        public const string BaseOffset = "base_offset_mm";
        public const string TopLevel = "top_level";
        public const string TopOffset = "top_offset_mm";
        public const string Height = "height_mm";

        /// <summary>Thêm năm tham số (đều tuỳ chọn) vào <paramref name="schema"/>; trùng khoá thì <see cref="ObjectSchema"/> ném lỗi.</summary>
        public static ObjectSchema AddTo(ObjectSchema schema)
        {
            return schema
                .Optional(BaseLevel, Schema.Name("Base level name (exact, from list_levels)."))
                .Optional(BaseOffset, Schema.Offset("Offset of the base from the base level, in mm."))
                .Optional(TopLevel, Schema.Name("Level the top is attached to. Do not combine with height_mm."))
                .Optional(TopOffset, Schema.Offset("Offset of the top from top_level, in mm."))
                .Optional(Height, Schema.PositiveLength("Free height in mm, not attached to a level. Do not combine with top_level.", ToolLimits.MaxHeightMm));
        }

        /// <summary>Đọc năm tham số từ tham số đã qua bộ kiểm; <c>height_mm</c> cùng <c>top_level</c> hoặc <c>top_offset_mm</c> thì báo lỗi.</summary>
        public static ZSpec Read(JsonValue args)
        {
            Args.NotBoth(args, Height, TopLevel);
            Args.NotBoth(args, Height, TopOffset);
            return new ZSpec(
                Args.Str(args, BaseLevel),
                Args.Num(args, BaseOffset, ToolLimits.DefaultBaseOffsetMm),
                Args.Str(args, TopLevel),
                Args.Num(args, TopOffset, ToolLimits.DefaultTopOffsetMm),
                Args.OptNum(args, Height));
        }
    }
}
