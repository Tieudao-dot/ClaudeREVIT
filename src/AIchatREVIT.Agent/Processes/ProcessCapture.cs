using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace AIchatREVIT.Agent.Processes
{
    /// <summary>Kết quả của một lệnh ngắn. Chỉ giữ trong bộ nhớ; không ghi ra nhật ký hay file.</summary>
    public sealed class CapturedOutput
    {
        public CapturedOutput(int exitCode, string standardOutput, string standardErrorTail, bool timedOut)
        {
            ExitCode = exitCode;
            StandardOutput = standardOutput;
            StandardErrorTail = standardErrorTail;
            TimedOut = timedOut;
        }

        public int ExitCode { get; }

        public string StandardOutput { get; }

        public string StandardErrorTail { get; }

        public bool TimedOut { get; }
    }

    /// <summary>Chạy một lệnh ngắn ẩn cửa sổ (claude --version, claude auth status…) và lấy đầu ra, có hạn giờ.</summary>
    public static class ProcessCapture
    {
        /// <summary>Đầu ra tối đa giữ lại (số kỹ thuật).</summary>
        public const int MaxCaptureBytes = 256 * 1024;

        public static async Task<CapturedOutput> RunAsync(IProcessLauncher launcher, ProcessStartSpec spec, TimeSpan timeout, CancellationToken cancellationToken)
        {
            using (IChildProcess process = launcher.Start(spec))
            {
                // Lệnh ngắn không đọc stdin: đóng ngay để nó không chờ.
                TryClose(process.StandardInput);

                Task<string> stdout = ReadAllAsync(process.StandardOutput, MaxCaptureBytes);
                Task<string> stderr = ReadTailAsync(process.StandardError, 4096);

                Task finished = Task.WhenAll(process.Exited, stdout, stderr);
                Task timer = Task.Delay(timeout, cancellationToken);
                bool timedOut = false;
                if (await Task.WhenAny(finished, timer).ConfigureAwait(false) != finished)
                {
                    process.KillTree();
                    timedOut = !cancellationToken.IsCancellationRequested;
                    await Task.WhenAny(finished, Task.Delay(TimeSpan.FromSeconds(5))).ConfigureAwait(false);
                    cancellationToken.ThrowIfCancellationRequested();
                }

                int exitCode = process.Exited.IsCompleted ? await process.Exited.ConfigureAwait(false) : -1;
                string output = stdout.IsCompleted ? await stdout.ConfigureAwait(false) : string.Empty;
                string errorTail = stderr.IsCompleted ? await stderr.ConfigureAwait(false) : string.Empty;
                return new CapturedOutput(exitCode, output, errorTail, timedOut);
            }
        }

        /// <summary>Đọc hết một luồng thành chữ UTF-8 (tối đa <paramref name="maxBytes"/> byte; phần thừa đọc bỏ).</summary>
        public static Task<string> ReadAllAsync(Stream? stream, int maxBytes)
        {
            if (stream == null)
            {
                return Task.FromResult(string.Empty);
            }

            return Task.Factory.StartNew(
                () =>
                {
                    var kept = new MemoryStream();
                    var buffer = new byte[8192];
                    try
                    {
                        int read;
                        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            int room = maxBytes - (int)kept.Length;
                            if (room > 0)
                            {
                                kept.Write(buffer, 0, Math.Min(room, read));
                            }
                        }
                    }
                    catch (Exception)
                    {
                        // Ống bị đóng khi tiến trình bị tắt: dùng phần đã đọc.
                    }

                    return new UTF8Encoding(false, false).GetString(kept.ToArray());
                },
                CancellationToken.None,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default);
        }

        /// <summary>Đọc hết một luồng, chỉ giữ <paramref name="tailBytes"/> byte cuối (stderr: để báo lỗi, không lưu).</summary>
        public static Task<string> ReadTailAsync(Stream? stream, int tailBytes)
        {
            if (stream == null)
            {
                return Task.FromResult(string.Empty);
            }

            return Task.Factory.StartNew(
                () =>
                {
                    var ring = new byte[tailBytes];
                    long total = 0;
                    var buffer = new byte[4096];
                    try
                    {
                        int read;
                        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            for (int i = 0; i < read; i++)
                            {
                                ring[total % tailBytes] = buffer[i];
                                total++;
                            }
                        }
                    }
                    catch (Exception)
                    {
                        // Ống bị đóng: dùng phần đã đọc.
                    }

                    int count = (int)Math.Min(total, tailBytes);
                    var tail = new byte[count];
                    long start = total - count;
                    for (int i = 0; i < count; i++)
                    {
                        tail[i] = ring[(start + i) % tailBytes];
                    }

                    // Bỏ các byte đầu nếu chúng là phần đuôi của một ký tự UTF-8 bị cắt.
                    int skip = 0;
                    while (skip < tail.Length && skip < 3 && (tail[skip] & 0xC0) == 0x80 && start > 0)
                    {
                        skip++;
                    }

                    return new UTF8Encoding(false, false).GetString(tail, skip, tail.Length - skip);
                },
                CancellationToken.None,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default);
        }

        public static void TryClose(Stream? stream)
        {
            try
            {
                stream?.Dispose();
            }
            catch (Exception)
            {
                // Tiến trình đã thoát và đóng ống trước: bỏ qua.
            }
        }
    }
}
