using System;
using System.IO;
using System.Threading;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Chat.Projects
{
    /// <summary>
    /// Thư mục tạm riêng của add-in cho bản sao file Revit: <c>%LocalAppData%\AIchatREVIT\temp\revit-read\&lt;mã&gt;\</c>. Mỗi bản
    /// có một file khoá mở độc quyền khi đang dùng, nên lần sau dọn được bản còn sót mà không đụng bản của Revit đang chạy khác.
    /// </summary>
    public sealed class RevitTempCopies
    {
        private const string LockName = ".lock";

        public RevitTempCopies(string directory)
        {
            if (string.IsNullOrEmpty(directory))
            {
                throw new ArgumentException("Cần thư mục tạm.", nameof(directory));
            }

            Directory = Path.GetFullPath(directory);
        }

        public static RevitTempCopies ForCurrentUser()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return new RevitTempCopies(Path.Combine(string.IsNullOrEmpty(local) ? Path.GetTempPath() : local, "AIchatREVIT", "temp", "revit-read"));
        }

        public string Directory { get; }

        /// <summary>Cho test: chỗ đĩa còn trống; mặc định hỏi hệ điều hành.</summary>
        internal Func<string, long?> FreeBytes { get; set; } = path =>
        {
            try
            {
                return new DriveInfo(Path.GetPathRoot(path)!).AvailableFreeSpace;
            }
            catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is UnauthorizedAccessException)
            {
                return null;
            }
        };

        /// <summary>Chỗ trống đủ cho bản sao và phần Revit dùng thêm khi mở.</summary>
        internal bool HasRoom(long size)
        {
            System.IO.Directory.CreateDirectory(Directory);
            long? free = FreeBytes(Directory);
            return free == null || free.Value >= (size * 2) + ToolLimits.RevitDiskSpareBytes;
        }

        /// <summary>Tạo chỗ cho một bản sao, giữ đúng tên file (tên family lấy từ tên file).</summary>
        internal Copy Create(string fileName)
        {
            Sweep();
            string folder = Path.Combine(Directory, Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(folder);
            var held = new FileStream(Path.Combine(folder, LockName), FileMode.Create, FileAccess.ReadWrite, FileShare.None);
            return new Copy(folder, Path.Combine(folder, Path.GetFileName(fileName)), held);
        }

        /// <summary>
        /// Xoá bản tạm còn sót (không ai giữ khoá). Chỉ đụng thư mục do <see cref="Create"/> đặt tên (32 chữ số hex) và không
        /// phải lối tắt; thư mục gốc là lối tắt thì không dọn gì. Lỗi thì thôi, lần sau thử lại.
        /// </summary>
        public void Sweep()
        {
            try
            {
                if (!System.IO.Directory.Exists(Directory) || IsLink(Directory))
                {
                    return;
                }

                foreach (string folder in System.IO.Directory.GetDirectories(Directory))
                {
                    try
                    {
                        if (!Guid.TryParseExact(Path.GetFileName(folder), "N", out _) || IsLink(folder))
                        {
                            continue;
                        }

                        string lockFile = Path.Combine(folder, LockName);
                        if (File.Exists(lockFile))
                        {
                            using (new FileStream(lockFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                            {
                            }
                        }

                        System.IO.Directory.Delete(folder, true);
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    {
                    }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
            }
        }

        private static bool IsLink(string directory) => (File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0;

        internal sealed class Copy
        {
            private readonly string _folder;
            private FileStream? _lock;
            private int _removed;

            public Copy(string folder, string filePath, FileStream held)
            {
                _folder = folder;
                FilePath = filePath;
                _lock = held;
            }

            public string FilePath { get; }

            /// <summary>Ghi bản sao (ghi đè nếu lần thử trước dở dang).</summary>
            public void Write(Stream source, long limit, CancellationToken token)
            {
                using (var target = new FileStream(FilePath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    var buffer = new byte[1 << 16];
                    long total = 0;
                    int read;
                    while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        token.ThrowIfCancellationRequested();
                        total += read;
                        if (total > limit)
                        {
                            throw new TooLargeException();
                        }

                        target.Write(buffer, 0, read);
                    }
                }
            }

            /// <summary>Xoá cả thư mục của bản sao (cả file Revit tự sinh cạnh nó). Gọi nhiều lần được.</summary>
            public void Remove()
            {
                if (Interlocked.Exchange(ref _removed, 1) != 0)
                {
                    return;
                }

                try
                {
                    _lock?.Dispose();
                    _lock = null;
                    System.IO.Directory.Delete(_folder, true);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    // Revit còn giữ: lần sau Sweep dọn.
                }
            }
        }

        internal sealed class TooLargeException : IOException
        {
        }
    }
}
