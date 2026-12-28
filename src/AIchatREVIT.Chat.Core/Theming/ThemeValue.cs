using System;
using System.Globalization;

namespace AIchatREVIT.Chat.Theming
{
    /// <summary>Hai bộ màu, theo giao diện sáng / tối của Revit.</summary>
    public enum ThemeKind
    {
        Light,
        Dark,
    }

    /// <summary>Loại giá trị trong theme.</summary>
    public enum ThemeValueKind
    {
        Color,
        Number,
        Thickness,
        FontFamily,
        FontWeight,
    }

    /// <summary>Một giá trị theme, chưa đổi sang kiểu của WPF (để test được trên máy không có WPF).</summary>
    public sealed class ThemeValue
    {
        private ThemeValue(ThemeValueKind kind, string text, double[] numbers)
        {
            Kind = kind;
            Text = text;
            Numbers = numbers;
        }

        public ThemeValueKind Kind { get; }

        /// <summary>Màu: "#RRGGBB". Phông: tên phông. Độ đậm: tên (vd "SemiBold").</summary>
        public string Text { get; }

        /// <summary>Số: một phần tử. Khoảng cách: trái, trên, phải, dưới.</summary>
        public double[] Numbers { get; }

        public double Number => Numbers[0];

        public static ThemeValue FromColor(string hex)
        {
            ParseHex(hex);
            return new ThemeValue(ThemeValueKind.Color, hex.ToUpperInvariant(), Array.Empty<double>());
        }

        public static ThemeValue FromNumber(double value) => new ThemeValue(ThemeValueKind.Number, string.Empty, new[] { value });

        public static ThemeValue FromThickness(double left, double top, double right, double bottom) =>
            new ThemeValue(ThemeValueKind.Thickness, string.Empty, new[] { left, top, right, bottom });

        public static ThemeValue FromFontFamily(string name) => new ThemeValue(ThemeValueKind.FontFamily, name, Array.Empty<double>());

        public static ThemeValue FromFontWeight(string name) => new ThemeValue(ThemeValueKind.FontWeight, name, Array.Empty<double>());

        /// <summary>Đọc "#RRGGBB" thành (đỏ, lục, lam). Sai định dạng thì báo lỗi ngay khi dựng theme.</summary>
        public static (byte R, byte G, byte B) ParseHex(string hex)
        {
            if (hex == null || hex.Length != 7 || hex[0] != '#')
            {
                throw new FormatException("Màu phải có dạng #RRGGBB: " + hex);
            }

            int value = int.Parse(hex.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return ((byte)((value >> 16) & 0xFF), (byte)((value >> 8) & 0xFF), (byte)(value & 0xFF));
        }

        public (byte R, byte G, byte B) Rgb => ParseHex(Text);

        public override string ToString() => Kind + ":" + (Text.Length > 0 ? Text : string.Join(",", Numbers));
    }
}
