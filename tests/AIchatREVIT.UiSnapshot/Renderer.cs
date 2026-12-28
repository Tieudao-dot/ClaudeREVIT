using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace AIchatREVIT.UiSnapshot
{
    /// <summary>Kết quả vẽ một ảnh.</summary>
    internal sealed class Shot
    {
        public Shot(string file, int pixelWidth, int pixelHeight, int colors, double transparentPercent)
        {
            File = file;
            PixelWidth = pixelWidth;
            PixelHeight = pixelHeight;
            Colors = colors;
            TransparentPercent = transparentPercent;
        }

        public string File { get; }

        public int PixelWidth { get; }

        public int PixelHeight { get; }

        /// <summary>Số màu khác nhau trong ảnh: ít quá nghĩa là ảnh trơn (trắng / đen), vẽ hỏng.</summary>
        public int Colors { get; }

        public double TransparentPercent { get; }

        public bool LooksBlank => Colors < Renderer.MinColors || TransparentPercent > 50;
    }

    /// <summary>
    /// Vẽ control WPF ra PNG ngoài màn hình: trang (khung chat) đặt làm gốc của một cửa sổ ẩn (HwndSource, để sự kiện Loaded
    /// chạy như trong Revit), cửa sổ (hộp xác nhận, cửa sổ xem skill) mở ở ngoài vùng màn hình. Vẽ bằng RenderTargetBitmap ở
    /// 96 DPI (100%) hoặc 144 DPI (150%).
    /// </summary>
    internal static class Renderer
    {
        /// <summary>Dưới số màu này coi là ảnh trơn (hộp xác nhận nhỏ ở 100% chỉ có khoảng 14 màu).</summary>
        public const int MinColors = 8;

        private const int WsPopup = unchecked((int)0x80000000);
        private const double OffScreen = -20000;

        /// <summary>Chạy hết việc đang chờ của luồng giao diện (bố cục, binding, việc do view model gửi về).</summary>
        public static void Settle()
        {
            for (int i = 0; i < 3; i++)
            {
                Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));
            }
        }

        /// <summary>Bơm luồng giao diện tới khi <paramref name="done"/> đúng hoặc quá hạn. Trả về <paramref name="done"/> lúc cuối.</summary>
        public static bool PumpUntil(Func<bool> done, TimeSpan timeout)
        {
            var watch = Stopwatch.StartNew();
            while (!done() && watch.Elapsed < timeout)
            {
                var frame = new DispatcherFrame();
                var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(20) };
                timer.Tick += (s, e) =>
                {
                    timer.Stop();
                    frame.Continue = false;
                };
                timer.Start();
                Dispatcher.PushFrame(frame);
            }

            Settle();
            return done();
        }

        /// <summary>
        /// Vẽ một trang rộng <paramref name="width"/>; cao theo nội dung, trong khoảng [<paramref name="minHeight"/>,
        /// <paramref name="maxHeight"/>]. <paramref name="prepare"/> chạy sau khi trang đã hiện (đã Loaded) và trước khi đo.
        /// <paramref name="part"/> có giá trị thì ảnh là phần đó (vd nội dung một Popup đang mở) thay cho cả trang.
        /// </summary>
        public static Shot RenderPage(Page page, double width, double minHeight, double maxHeight, double scale, string file, Action? prepare, Func<FrameworkElement>? part = null)
        {
            var parameters = new HwndSourceParameters("AIchatREVIT UiSnapshot")
            {
                WindowStyle = WsPopup,
                PositionX = (int)OffScreen,
                PositionY = (int)OffScreen,
                Width = (int)Math.Ceiling(width),
                Height = (int)Math.Ceiling(maxHeight),
            };

            // Canh trái, trên: trang thấp hơn cửa sổ ẩn thì không bị đẩy vào giữa (ảnh sẽ lệch).
            page.Width = width;
            page.HorizontalAlignment = HorizontalAlignment.Left;
            page.VerticalAlignment = VerticalAlignment.Top;
            using (var source = new HwndSource(parameters) { SizeToContent = SizeToContent.Manual })
            {
                source.RootVisual = page;
                TrySetDpi(page, scale);
                Settle();
                prepare?.Invoke();
                Settle();

                page.Measure(new Size(width, double.PositiveInfinity));
                double height = Math.Max(minHeight, Math.Min(maxHeight, Math.Ceiling(page.DesiredSize.Height)));
                page.Height = height;
                page.Measure(new Size(width, height));
                page.Arrange(new Rect(0, 0, width, height));
                page.UpdateLayout();
                Settle();

                FrameworkElement? shown = part?.Invoke();
                Shot shot = shown == null ? Save(page, width, height, scale, file) : Save(shown, shown.ActualWidth, shown.ActualHeight, scale, file);
                source.RootVisual = null;
                return shot;
            }
        }

        /// <summary>Mở cửa sổ ngoài vùng màn hình, vẽ phần nội dung (không có thanh tiêu đề của Windows), rồi đóng.</summary>
        public static Shot RenderWindow(Window window, double scale, string file)
        {
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = OffScreen;
            window.Top = OffScreen;
            window.ShowActivated = false;
            window.ShowInTaskbar = false;
            window.Show();
            try
            {
                Settle();
                TrySetDpi(window, scale);
                Settle();
                var root = (FrameworkElement)VisualTreeHelper.GetChild(window, 0);
                root.UpdateLayout();
                Settle();
                return Save(root, root.ActualWidth, root.ActualHeight, scale, file);
            }
            finally
            {
                window.Close();
                Settle();
            }
        }

        /// <summary>
        /// Thay cho mắt người trên máy không xem được ảnh: ghi vào log mọi dòng chữ một dòng (TextBlock không xuống dòng) đang bị
        /// cắt bớt hay tràn khỏi chỗ của nó, kèm phần đầu của chữ (ASCII).
        /// </summary>
        private static void ReportTrimmedText(Visual root, string file)
        {
            var pending = new Stack<DependencyObject>();
            pending.Push(root);
            int count = 0;
            while (pending.Count > 0)
            {
                DependencyObject node = pending.Pop();
                for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
                {
                    pending.Push(VisualTreeHelper.GetChild(node, i));
                }

                if (!(node is TextBlock text) || !text.IsVisible || text.TextWrapping != TextWrapping.NoWrap || string.IsNullOrEmpty(text.Text))
                {
                    continue;
                }

                var formatted = new FormattedText(
                    text.Text,
                    System.Globalization.CultureInfo.CurrentUICulture,
                    text.FlowDirection,
                    new Typeface(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch),
                    text.FontSize,
                    Brushes.Black,
                    VisualTreeHelper.GetDpi(text).PixelsPerDip);
                double needed = formatted.WidthIncludingTrailingWhitespace + text.Padding.Left + text.Padding.Right;
                if (needed > text.ActualWidth + 1)
                {
                    count++;
                    string shown = text.Text.Length > 60 ? text.Text.Substring(0, 60) + "..." : text.Text;
                    Program.Log("trimmed=" + file + " need=" + Math.Ceiling(needed) + " have=" + Math.Floor(text.ActualWidth)
                        + " text=\"" + Program.Ascii(shown.Replace("\n", " ")) + "\"");
                }
            }

            Program.Log("trimmed-count=" + file + " " + count);
        }

        /// <summary>Đặt DPI cho gốc cây giao diện (chữ và làm tròn bố cục theo đúng tỉ lệ), nếu nền cho phép.</summary>
        private static void TrySetDpi(Visual root, double scale)
        {
            if (Math.Abs(scale - 1) < 0.01)
            {
                return;
            }

            try
            {
                VisualTreeHelper.SetRootDpi(root, new DpiScale(scale, scale));
            }
            catch (Exception ex)
            {
                Program.Log("dpi-warning=" + ex.GetType().Name + ": " + Program.Ascii(ex.Message));
            }
        }

        private static Shot Save(Visual visual, double width, double height, double scale, string file)
        {
            ReportTrimmedText(visual, Path.GetFileName(file));

            int pixelWidth = Math.Max(1, (int)Math.Ceiling(width * scale));
            int pixelHeight = Math.Max(1, (int)Math.Ceiling(height * scale));
            var bitmap = new RenderTargetBitmap(pixelWidth, pixelHeight, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            bitmap.Freeze();

            int stride = pixelWidth * 4;
            var pixels = new byte[stride * pixelHeight];
            bitmap.CopyPixels(pixels, stride, 0);
            var colors = new HashSet<int>();
            long transparent = 0;
            for (int i = 0; i < pixels.Length; i += 4)
            {
                if (pixels[i + 3] == 0)
                {
                    transparent++;
                }

                if (colors.Count < 100000)
                {
                    colors.Add(BitConverter.ToInt32(pixels, i));
                }
            }

            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (FileStream stream = File.Create(file))
            {
                encoder.Save(stream);
            }

            return new Shot(Path.GetFileName(file), pixelWidth, pixelHeight, colors.Count, 100.0 * transparent / (pixels.Length / 4));
        }
    }
}
