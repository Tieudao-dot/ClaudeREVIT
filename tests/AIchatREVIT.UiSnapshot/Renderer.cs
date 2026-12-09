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
        /// <summary>Dưới số màu này coi là ảnh trơn.</summary>
        public const int MinColors = 16;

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
        /// </summary>
        public static Shot RenderPage(Page page, double width, double minHeight, double maxHeight, double scale, string file, Action? prepare)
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

                Shot shot = Save(page, width, height, scale, file);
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
