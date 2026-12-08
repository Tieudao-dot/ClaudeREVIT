using System;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Autodesk.Revit.UI;
using ClaudeREVIT.Addin.Commands;

namespace ClaudeREVIT.Addin
{
    /// <summary>Tạo tab "ClaudeREVIT" và các nút trên ribbon.</summary>
    internal static class RibbonSetup
    {
        internal const string TabName = "ClaudeREVIT";
        internal const string PanelName = "ClaudeREVIT";

        public static void Create(UIControlledApplication application)
        {
            try
            {
                application.CreateRibbonTab(TabName);
            }
            catch (Autodesk.Revit.Exceptions.ArgumentException)
            {
                // Tab đã có (vd add-in khác cùng tên tab): dùng lại.
            }

            RibbonPanel panel = application.CreateRibbonPanel(TabName, PanelName);

            string assemblyPath = Assembly.GetExecutingAssembly().Location;
            var aboutButton = new PushButtonData(
                "ClaudeREVIT.About",
                "Giới thiệu",
                assemblyPath,
                typeof(AboutCommand).FullName)
            {
                ToolTip = "Kiểm tra ClaudeREVIT đã nạp đúng: hiện phiên bản add-in, đời Revit và nền .NET đang chạy.",
            };

            TrySetIcons(aboutButton);
            panel.AddItem(aboutButton);
        }

        /// <summary>
        /// Vẽ biểu tượng bằng mã (không cần file ảnh). Lỗi vẽ thì bỏ qua: nút vẫn hiện chữ.
        /// </summary>
        private static void TrySetIcons(PushButtonData button)
        {
            try
            {
                button.LargeImage = DrawIcon(32);
                button.Image = DrawIcon(16);
            }
            catch (Exception)
            {
                // Không có biểu tượng thì nút chỉ hiện chữ; không chặn việc nạp add-in.
            }
        }

        private static BitmapSource DrawIcon(int size)
        {
            var visual = new DrawingVisual();
            using (DrawingContext dc = visual.RenderOpen())
            {
                var background = new SolidColorBrush(Color.FromRgb(0xD9, 0x77, 0x57));
                background.Freeze();
                dc.DrawRoundedRectangle(background, null, new Rect(0, 0, size, size), size / 5.0, size / 5.0);

                var text = new FormattedText(
                    "C",
                    System.Globalization.CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight,
                    new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                    size * 0.7,
                    Brushes.White,
                    1.0);
                dc.DrawText(text, new Point((size - text.Width) / 2, (size - text.Height) / 2));
            }

            var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            bitmap.Freeze();
            return bitmap;
        }
    }
}
