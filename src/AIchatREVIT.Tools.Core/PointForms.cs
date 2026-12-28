using System;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Hàm dùng chung đọc điểm mặt bằng (bước 0 của đợt nâng cấp lệnh vẽ, nén toạ độ): nhận cả dạng mảng <c>[x, y]</c> (dạng
    /// schema gọn quảng cáo cho Claude) lẫn dạng cũ <c>{"x_mm": …, "y_mm": …}</c> (skill, nhật ký và lệnh cũ không vỡ). Đơn vị mm.
    /// </summary>
    public static class PointForms
    {
        /// <summary>Đọc điểm; không phải điểm hợp lệ (sai dạng, thiếu số) thì trả false.</summary>
        public static bool TryRead(JsonValue value, out XY point)
        {
            point = default;
            double? x;
            double? y;
            if (value.Kind == JsonKind.Array)
            {
                if (value.Count != 2)
                {
                    return false;
                }

                x = value[0].AsDouble;
                y = value[1].AsDouble;
            }
            else if (value.Kind == JsonKind.Object)
            {
                x = value["x_mm"].AsDouble;
                y = value["y_mm"].AsDouble;
            }
            else
            {
                return false;
            }

            if (x == null || y == null || double.IsNaN(x.Value) || double.IsNaN(y.Value) || double.IsInfinity(x.Value) || double.IsInfinity(y.Value))
            {
                return false;
            }

            point = new XY(x.Value, y.Value);
            return true;
        }

        /// <summary>Như <see cref="TryRead"/> nhưng thiếu số thì coi là 0 (hành vi cũ của <c>Args.PointMm</c>, tham số đã qua bộ kiểm schema).</summary>
        public static XY Read(JsonValue value) => TryRead(value, out XY point) ? point : LegacyRead(value);

        private static XY LegacyRead(JsonValue value) => new XY(value["x_mm"].AsDouble ?? 0, value["y_mm"].AsDouble ?? 0);

        /// <summary>Điểm dạng dòng lệnh đọc (<c>{x_mm, y_mm}</c>).</summary>
        public static JsonValue ToObject(XY point) => JsonValue.NewObject().Add("x_mm", JsonValue.From(point.X)).Add("y_mm", JsonValue.From(point.Y));

        /// <summary>Điểm dạng mảng <c>[x, y]</c>.</summary>
        public static JsonValue ToArray(XY point) => JsonValue.NewArray().Append(JsonValue.From(point.X)).Append(JsonValue.From(point.Y));
    }
}
