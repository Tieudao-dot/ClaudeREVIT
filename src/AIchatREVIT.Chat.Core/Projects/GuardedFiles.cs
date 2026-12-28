using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Chat.Projects
{
    /// <summary>Đường dẫn đi qua lối tắt, hay file đang mở không nằm trong vị trí thật của thư mục dự án (hoặc không hỏi được).</summary>
    internal sealed class UnsafePathException : IOException
    {
    }

    /// <summary>
    /// Mở file trong thư mục của khách. Kiểm lối tắt theo đường dẫn (<see cref="SafePaths.PassesThroughLink"/>) không đủ: file có
    /// thể bị tráo giữa lúc kiểm và lúc mở. Chốt quyết định là vị trí thật của CHÍNH file đang mở, hỏi hệ điều hành qua tay cầm.
    /// Mọi lần "không chắc" (đang được thay nên vắng một khoảnh khắc, có lối tắt, ở ngoài, không hỏi được) thử lại CẢ vòng trong
    /// khoảng 300 ms (<see cref="FolderAccess.ReadSteadily{T}"/>), hết hạn thì từ chối; không bước nào được bỏ qua.
    /// Chạm đĩa: gọi trên luồng có hạn chờ (<see cref="FolderAccess.Run{T}"/>).
    /// </summary>
    internal sealed class GuardedFiles
    {
        /// <summary>Đường dẫn thật của file đang mở, null là không hỏi được (bị từ chối). Test thay được.</summary>
        internal Func<FileStream, string?> HandlePath { get; set; } = RealPaths.OfHandle;

        /// <summary>Cho test: chen vào giữa lần kiểm đường dẫn và lúc mở file để đọc.</summary>
        internal Action? BeforeOpen { get; set; }

        /// <summary>Cho test: chen vào ngay sau khi mở file để đọc, trước khi kiểm lại.</summary>
        internal Action? AfterOpen { get; set; }

        /// <summary>Cho test: chen vào giữa lần kiểm đường dẫn và lúc tạo file tạm để ghi.</summary>
        internal Action? BeforeWrite { get; set; }

        /// <summary>
        /// Mở <paramref name="path"/> để đọc, chỉ gọi <paramref name="read"/> khi file đang mở nằm trong <paramref name="root"/>.
        /// Ném <see cref="UnsafePathException"/> khi không an toàn, <see cref="FileNotFoundException"/> khi vẫn không có file.
        /// </summary>
        public T Read<T>(string root, string path, Func<FileStream, T> read, CancellationToken token) =>
            FolderAccess.ReadSteadily(
                () =>
                {
                    List<string> roots = RealPaths.RootForms(root);
                    CheckLinks(root, path);
                    BeforeOpen?.Invoke();
                    using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    {
                        AfterOpen?.Invoke();
                        CheckLinks(root, path);
                        CheckInside(root, roots, stream);
                        return read(stream);
                    }
                },
                token);

        /// <summary>Đường dẫn không đi qua lối tắt. File đang được thay đúng lúc kiểm thì kiểm lại, hết hạn coi là có lối tắt.</summary>
        public bool LinkFree(string root, string path, CancellationToken token)
        {
            try
            {
                return FolderAccess.ReadSteadily(
                    () =>
                    {
                        CheckLinks(root, path);
                        return true;
                    },
                    token);
            }
            catch (UnsafePathException)
            {
                return false;
            }
        }

        /// <summary>
        /// File đang mở phải nằm trong vị trí thật của thư mục dự án, cả theo lần lần ra trước khi mở (<paramref name="before"/>)
        /// lẫn lần này: thư mục dự án bị tráo thành lối tắt đúng một trong hai lúc thì không nới được vùng cho phép.
        /// </summary>
        public void CheckInside(string root, List<string> before, FileStream stream)
        {
            string? real = HandlePath(stream);
            if (real == null || !IsUnder(before, real) || !IsUnder(RealPaths.RootForms(root), real))
            {
                throw new UnsafePathException();
            }
        }

        private static bool IsUnder(List<string> roots, string path) => roots.Any(root => SafePaths.IsInside(root, path));

        private static void CheckLinks(string root, string path)
        {
            if (SafePaths.PassesThroughLink(root, path))
            {
                throw new UnsafePathException();
            }
        }
    }
}
