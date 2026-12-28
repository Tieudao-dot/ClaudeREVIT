using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AIchatREVIT.Chat.Theming;

namespace AIchatREVIT.Chat.Icons
{
    /// <summary>
    /// Biểu tượng nút ribbon, vẽ bằng mã (không cần file ảnh): cỡ lớn 32×32 và cỡ nhỏ 16×16 điểm ảnh ở 96 DPI, mỗi cỡ
    /// có bản cho giao diện sáng và tối (theo hướng dẫn biểu tượng ribbon của Autodesk). Màu lấy từ file theme:
    /// nét xám đậm trên nền sáng, nét sáng trên nền tối; không dùng màu thương hiệu.
    /// </summary>
    public static class RibbonIcons
    {
        public const int LargeSize = 32;
        public const int SmallSize = 16;

        // Hình được vẽ riêng cho từng cỡ, toạ độ lẻ .5 để nét 1 điểm ảnh rơi đúng điểm ảnh (sắc nét ở 100%).
        private const string ChatBubble32 = "M 3.5,5.5 H 28.5 V 22.5 H 14.5 L 8.5,28.5 V 22.5 H 3.5 Z";
        private const string ChatBubble16 = "M 1.5,2.5 H 14.5 V 11.5 H 7.5 L 4.5,14.5 V 11.5 H 1.5 Z";

        /// <summary>Nút "Chat": khung lời thoại có các dòng chữ.</summary>
        public static BitmapSource Chat(int size, ThemeKind kind)
        {
            return Render(size, dc =>
            {
                Pen stroke = MakePen(kind);
                Brush fill = MakeBrush(kind, ThemeKeys.IconFill);
                Brush detail = MakeBrush(kind, ThemeKeys.IconDetail);

                if (size >= LargeSize)
                {
                    dc.DrawGeometry(fill, stroke, Geometry.Parse(ChatBubble32));
                    dc.DrawRectangle(detail, null, new Rect(8, 9, 16, 2));
                    dc.DrawRectangle(detail, null, new Rect(8, 13, 16, 2));
                    dc.DrawRectangle(detail, null, new Rect(8, 17, 10, 2));
                }
                else
                {
                    dc.DrawGeometry(fill, stroke, Geometry.Parse(ChatBubble16));
                    dc.DrawRectangle(detail, null, new Rect(4, 5, 8, 1));
                    dc.DrawRectangle(detail, null, new Rect(4, 8, 5, 1));
                }
            });
        }

        /// <summary>Nút "Giới thiệu": chữ i trong vòng tròn.</summary>
        public static BitmapSource About(int size, ThemeKind kind)
        {
            return Render(size, dc =>
            {
                Pen stroke = MakePen(kind);
                Brush fill = MakeBrush(kind, ThemeKeys.IconFill);
                Brush detail = MakeBrush(kind, ThemeKeys.IconDetail);

                if (size >= LargeSize)
                {
                    dc.DrawEllipse(fill, stroke, new Point(16, 16), 12.5, 12.5);
                    dc.DrawRectangle(detail, null, new Rect(15, 9, 2, 2));
                    dc.DrawRectangle(detail, null, new Rect(15, 13, 2, 10));
                }
                else
                {
                    dc.DrawEllipse(fill, stroke, new Point(8, 8), 6.5, 6.5);
                    dc.DrawRectangle(detail, null, new Rect(7, 4, 2, 2));
                    dc.DrawRectangle(detail, null, new Rect(7, 7, 2, 5));
                }
            });
        }

        // Bước gộp GA (đợt nâng cấp 2): thư mục có tai, cho nút "Thư mục xuất" của M2.
        private const string Folder32 = "M 2.5,7.5 H 12.5 L 15.5,10.5 H 29.5 V 26.5 H 2.5 Z";
        private const string Folder16 = "M 1.5,3.5 H 6.5 L 8.5,5.5 H 14.5 V 13.5 H 1.5 Z";

        /// <summary>Nút "Thư mục xuất" (đợt nâng cấp 2, M2): thư mục, có vạch trong lòng như tờ giấy đã xuất.</summary>
        public static BitmapSource ExportFolder(int size, ThemeKind kind)
        {
            return Render(size, dc =>
            {
                Pen stroke = MakePen(kind);
                Brush fill = MakeBrush(kind, ThemeKeys.IconFill);
                Brush detail = MakeBrush(kind, ThemeKeys.IconDetail);

                if (size >= LargeSize)
                {
                    dc.DrawGeometry(fill, stroke, Geometry.Parse(Folder32));
                    dc.DrawRectangle(detail, null, new Rect(7, 15, 18, 2));
                    dc.DrawRectangle(detail, null, new Rect(7, 19, 12, 2));
                }
                else
                {
                    dc.DrawGeometry(fill, stroke, Geometry.Parse(Folder16));
                    dc.DrawRectangle(detail, null, new Rect(4, 8, 8, 1));
                    dc.DrawRectangle(detail, null, new Rect(4, 10, 5, 1));
                }
            });
        }

        private delegate void DrawAction(DrawingContext dc);

        private static BitmapSource Render(int size, DrawAction draw)
        {
            var visual = new DrawingVisual();
            using (DrawingContext dc = visual.RenderOpen())
            {
                draw(dc);
            }

            var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            bitmap.Freeze();
            return bitmap;
        }

        private static Pen MakePen(ThemeKind kind)
        {
            var pen = new Pen(MakeBrush(kind, ThemeKeys.IconStroke), 1);
            pen.Freeze();
            return pen;
        }

        private static Brush MakeBrush(ThemeKind kind, string key)
        {
            var brush = new SolidColorBrush(ThemeResources.ColorOf(kind, key));
            brush.Freeze();
            return brush;
        }
    }
}
