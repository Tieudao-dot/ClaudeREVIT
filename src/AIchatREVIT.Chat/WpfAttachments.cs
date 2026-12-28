using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AIchatREVIT.Chat.Attachments;
using Microsoft.Win32;

namespace AIchatREVIT.Chat
{
    /// <summary>Nút "Đính kèm file" (feedback F2): hộp chọn file của Windows. Chỉ trả đường dẫn; đọc file là việc của <see cref="AttachmentLoader"/>.</summary>
    public sealed class WpfAttachmentPicker : IAttachmentPicker
    {
        public string[] PickAttachmentFiles()
        {
            var dialog = new OpenFileDialog
            {
                Title = ChatTexts.AttachPickerTitle,
                Filter = ChatTexts.AttachFileFilter,
                CheckFileExists = true,
                Multiselect = true,
                DereferenceLinks = true,
            };
            return dialog.ShowDialog() == true ? dialog.FileNames : new string[0];
        }
    }

    /// <summary>
    /// Giải mã, xoay theo hướng chụp, thu nhỏ và mã hoá lại ảnh bằng WPF (feedback F2). Ảnh mã hoá lại nên không còn thông tin kèm
    /// theo ảnh gốc (vị trí, máy chụp). Chạy trên luồng nền.
    /// </summary>
    public sealed class WpfImagePreparer : IImagePreparer
    {
        private static readonly int[] JpegQualities = { 85, 70, 55 };

        public PreparedImage Prepare(byte[] content, int width, int height)
        {
            bool png = content.Length > 0 && content[0] == 0x89;
            int rotation = Rotation(content);
            for (int edge = AttachmentLimits.MaxImageLongEdge; edge >= 400; edge = edge * 3 / 4)
            {
                BitmapSource image = Opaque(Decode(content, width, height, edge), rotation);
                if (png)
                {
                    // Ảnh chụp màn hình có chữ: giữ PNG cho nét khi còn đủ nhỏ.
                    byte[] bytes = Encode(new PngBitmapEncoder(), image);
                    if (bytes.Length <= AttachmentLimits.MaxEncodedImageBytes)
                    {
                        return new PreparedImage(bytes, "image/png");
                    }
                }

                foreach (int quality in JpegQualities)
                {
                    byte[] bytes = Encode(new JpegBitmapEncoder { QualityLevel = quality }, image);
                    if (bytes.Length <= AttachmentLimits.MaxEncodedImageBytes)
                    {
                        return new PreparedImage(bytes, "image/jpeg");
                    }
                }
            }

            throw new InvalidOperationException("Ảnh không thu nhỏ được đủ.");
        }

        /// <summary>Ảnh trong bộ nhớ tạm thành PNG không kênh trong suốt (ảnh chụp màn hình hay có kênh trong suốt rỗng).</summary>
        public static byte[] ClipboardPng(BitmapSource image)
        {
            if ((long)image.PixelWidth * image.PixelHeight > AttachmentLimits.MaxSourceImagePixels)
            {
                throw new InvalidOperationException("Ảnh quá lớn.");
            }

            return Encode(new PngBitmapEncoder(), new FormatConvertedBitmap(image, PixelFormats.Bgr24, null, 0));
        }

        private static BitmapSource Decode(byte[] content, int width, int height, int edge)
        {
            using (var stream = new MemoryStream(content, false))
            {
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                if (Math.Max(width, height) > edge)
                {
                    if (width >= height)
                    {
                        image.DecodePixelWidth = edge;
                    }
                    else
                    {
                        image.DecodePixelHeight = edge;
                    }
                }

                image.StreamSource = stream;
                image.EndInit();
                image.Freeze();
                return image;
            }
        }

        // Nền trắng cho phần trong suốt, rồi xoay theo hướng chụp.
        private static BitmapSource Opaque(BitmapSource source, int rotation)
        {
            var bgra = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
            int width = bgra.PixelWidth;
            int height = bgra.PixelHeight;
            var pixels = new byte[width * height * 4];
            bgra.CopyPixels(pixels, width * 4, 0);
            var flat = new byte[width * height * 3];
            for (int i = 0, j = 0; i < pixels.Length; i += 4, j += 3)
            {
                int alpha = pixels[i + 3];
                for (int c = 0; c < 3; c++)
                {
                    flat[j + c] = (byte)((pixels[i + c] * alpha + 255 * (255 - alpha)) / 255);
                }
            }

            BitmapSource result = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr24, null, flat, width * 3);
            if (rotation != 0)
            {
                result = new TransformedBitmap(result, new RotateTransform(rotation));
            }

            result.Freeze();
            return result;
        }

        private static int Rotation(byte[] content)
        {
            try
            {
                using (var stream = new MemoryStream(content, false))
                {
                    var frame = BitmapFrame.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
                    var metadata = frame.Metadata as BitmapMetadata;
                    object? value = metadata != null && metadata.ContainsQuery("/app1/ifd/{ushort=274}") ? metadata.GetQuery("/app1/ifd/{ushort=274}") : null;
                    int orientation = value is ushort number ? number : 1;
                    return orientation == 3 ? 180 : orientation == 6 ? 90 : orientation == 8 ? 270 : 0;
                }
            }
            catch (Exception)
            {
                return 0; // ảnh không có thông tin hướng chụp
            }
        }

        private static byte[] Encode(BitmapEncoder encoder, BitmapSource image)
        {
            encoder.Frames.Add(BitmapFrame.Create(image));
            using (var stream = new MemoryStream())
            {
                encoder.Save(stream);
                return stream.ToArray();
            }
        }
    }
}
