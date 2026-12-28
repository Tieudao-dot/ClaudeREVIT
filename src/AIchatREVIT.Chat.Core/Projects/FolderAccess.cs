using System;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Chat.Projects
{
    /// <summary>
    /// Truy cập thư mục của khách: kiểm đường dẫn (cho phép ổ mạng / UNC, khác <see cref="SafePaths.Problem"/>), chạy việc đĩa
    /// có hạn chờ, ghi file nguyên tử.
    /// </summary>
    internal static class FolderAccess
    {
        /// <summary>Đường dẫn đầy đủ, hoặc null nếu không dùng làm thư mục dự án được (chỉ xét chữ, không chạm đĩa).</summary>
        public static string? Normalize(string? folder)
        {
            string input = folder ?? string.Empty;
            if (string.IsNullOrWhiteSpace(input) || input.Any(char.IsControl) || SafePaths.HasParentSegment(input))
            {
                return null;
            }

            bool windows = Path.DirectorySeparatorChar == '\\';
            string path = windows ? input.Replace('/', '\\') : input;
            if (windows)
            {
                // \\?\ và \\.\ là đường thiết bị; \\server\share (ổ mạng) được phép.
                bool unc = path.StartsWith(@"\\", StringComparison.Ordinal);
                if (unc && (path.StartsWith(@"\\?", StringComparison.Ordinal) || path.StartsWith(@"\\.", StringComparison.Ordinal)))
                {
                    return null;
                }

                bool drive = path.Length >= 3 && char.IsLetter(path[0]) && path[1] == ':' && path[2] == '\\';
                if (!unc && !drive)
                {
                    return null;
                }
            }
            else if (path[0] != '/')
            {
                return null;
            }

            try
            {
                string full = Path.GetFullPath(path);
                string trimmed = full.TrimEnd(Path.DirectorySeparatorChar);
                return trimmed.Length == 0 || trimmed.EndsWith(":", StringComparison.Ordinal) ? full : trimmed;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is IOException || ex is System.Security.SecurityException)
            {
                return null;
            }
        }

        /// <summary>Cả một ổ đĩa ("D:\", ổ ánh xạ, "/"). Gốc chia sẻ mạng: xem <see cref="IsWholeVolume"/>.</summary>
        public static bool IsDriveRoot(string path) =>
            (path.Length > 0 && path.All(c => c == '/'))
            || ((path.Length == 2 || (path.Length == 3 && path[2] == '\\')) && char.IsLetter(path[0]) && path[1] == ':');

        /// <summary>
        /// Chữ khách đưa vào chỉ tới cả một ổ đĩa hay nguyên ổ chung mạng <c>\\máy\chia-sẻ</c> (chủ dự án chốt 22/12/2026: từ chối;
        /// thư mục con bên trong vẫn nhận). Chỉ xét chữ, kể cả dạng <c>\\?\</c> mà <see cref="Normalize"/> không nhận.
        /// </summary>
        public static bool IsWholeVolume(string? folder)
        {
            string path = (folder ?? string.Empty).Replace('/', '\\');
            if (path.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase))
            {
                path = @"\\" + path.Substring(8);
            }
            else if (path.StartsWith(@"\\?\", StringComparison.Ordinal))
            {
                path = path.Substring(4);
            }

            string[] parts = path.Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries).Where(p => p != ".").ToArray();
            return path.StartsWith(@"\\", StringComparison.Ordinal)
                ? parts.Length == 2 && parts[0] != "?"
                : parts.Length == 1 && path[0] != '\\' && IsDriveRoot(parts[0]);
        }

        public static bool IsLink(FileSystemInfo info) => (info.Attributes & FileAttributes.ReparsePoint) != 0;

        /// <summary>
        /// Chạy <paramref name="work"/> trên luồng nền riêng, chờ tối đa <paramref name="timeout"/>. Ổ mạng treo thì luồng gọi vẫn
        /// được trả về (<see cref="TimeoutException"/>); luồng treo bị bỏ lại và được báo huỷ qua token.
        /// </summary>
        public static T Run<T>(Func<CancellationToken, T> work, TimeSpan timeout, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var cancel = CancellationTokenSource.CreateLinkedTokenSource(token);
            var done = new TaskCompletionSource<T>();
            CancellationToken inner = cancel.Token;
            var thread = new Thread(() =>
            {
                try
                {
                    done.SetResult(work(inner));
                }
                catch (Exception ex)
                {
                    done.SetException(ex);
                }
            })
            {
                IsBackground = true,
                Name = "AIchatREVIT folder",
            };
            thread.Start();
            try
            {
                if (!done.Task.Wait((int)Math.Max(-1, timeout.TotalMilliseconds), token))
                {
                    cancel.Cancel();
                    throw new TimeoutException();
                }
            }
            catch (AggregateException ex)
            {
                ExceptionDispatchInfo.Capture(ex.InnerException!).Throw();
            }

            return done.Task.Result;
        }

        /// <summary>
        /// Đọc một file mà chương trình khác (hay phiên Revit khác) có thể đang thay: <c>File.Replace</c> của Windows đổi tên hai
        /// lần nên file đích vắng mặt một khoảnh khắc, hoặc đang bị giữ. Thử lại trong khoảng 300 ms rồi mới ném lỗi ra.
        /// <paramref name="read"/> phải mở thẳng file (không hỏi <c>File.Exists</c> trước) để vắng mặt cũng được thử lại.
        /// </summary>
        public static T ReadSteadily<T>(Func<T> read, CancellationToken token = default)
        {
            for (int attempt = 1; ; attempt++)
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    return read();
                }
                catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) && attempt < 20)
                {
                    Thread.Sleep(15);
                }
            }
        }

        /// <summary>Ghi ra file tạm cạnh đích rồi đổi tên; <paramref name="backup"/> khác null thì giữ bản trước ở đó.</summary>
        public static void WriteAtomic(string path, byte[] bytes, string? backup, CancellationToken token, Action<FileStream>? check = null)
        {
            string temporary = Path.Combine(Path.GetDirectoryName(path)!, "~" + Guid.NewGuid().ToString("N").Substring(0, 12) + ".tmp");
            string? refusedAt = null;
            try
            {
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    // Trước khi ghi byte nào: ném ra ở đây thì file tạm bị xoá, đích không đổi.
                    try
                    {
                        check?.Invoke(stream);
                    }
                    catch
                    {
                        // Thư mục có thể vừa bị tráo lối tắt rồi trả lại: nhớ chỗ thật của file tạm để xoá đúng chỗ đó.
                        refusedAt = RealPaths.OfHandle(stream);
                        throw;
                    }

                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }

                for (int attempt = 1; ; attempt++)
                {
                    token.ThrowIfCancellationRequested();
                    try
                    {
                        if (File.Exists(path))
                        {
                            File.Replace(temporary, path, backup);
                        }
                        else
                        {
                            File.Move(temporary, path);
                        }

                        return;
                    }
                    catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) && attempt < 5)
                    {
                        // File đang bị giữ (phiên Revit khác, trình diệt virus): thử lại.
                        Thread.Sleep(50);
                    }
                }
            }
            finally
            {
                try
                {
                    File.Delete(temporary);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    // Còn sót một file tạm của add-in, không ảnh hưởng dữ liệu.
                }

                // Chỉ xoá đúng file tạm của mình (tên ngẫu nhiên), còn rỗng.
                if (refusedAt != null && string.Equals(Path.GetFileName(refusedAt), Path.GetFileName(temporary), StringComparison.Ordinal))
                {
                    try
                    {
                        File.Delete(refusedAt);
                    }
                    catch (Exception ex) when (IsDiskError(ex))
                    {
                        // Như trên.
                    }
                }
            }
        }

        /// <summary>Lỗi đĩa / mạng bình thường (không phải lỗi lập trình).</summary>
        public static bool IsDiskError(Exception ex) =>
            ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException || ex is ArgumentException
            || ex is System.Security.SecurityException || ex is TimeoutException;
    }
}
