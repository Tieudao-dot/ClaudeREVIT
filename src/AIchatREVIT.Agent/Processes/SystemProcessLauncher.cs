using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace AIchatREVIT.Agent.Processes
{
    /// <summary>
    /// Chạy tiến trình thật bằng <see cref="Process"/>. Ẩn cửa sổ (không tạo console), đọc / ghi byte thô qua ống để tự lo
    /// UTF-8 (netstandard2.0 và .NET Framework không đặt được bảng mã cho stdin).
    /// Dừng cả cây tiến trình: trên Windows dùng Job Object; dự phòng bằng <c>Process.Kill(true)</c> (có từ .NET Core 3.0,
    /// gọi qua reflection vì mã build cho netstandard2.0), cuối cùng <c>Process.Kill()</c>.
    /// </summary>
    public sealed class SystemProcessLauncher : IProcessLauncher
    {
        private static readonly MethodInfo? KillEntireTree =
            typeof(Process).GetMethod("Kill", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(bool) }, null);

        public IChildProcess Start(ProcessStartSpec spec)
        {
            if (spec == null)
            {
                throw new ArgumentNullException(nameof(spec));
            }

            var info = new ProcessStartInfo(spec.FileName)
            {
                Arguments = WindowsCommandLine.Join(spec.Arguments),
                UseShellExecute = false,
                CreateNoWindow = !spec.Interactive,
                RedirectStandardInput = !spec.Interactive,
                RedirectStandardOutput = !spec.Interactive,
                RedirectStandardError = !spec.Interactive,
                ErrorDialog = false,
            };

            if (!string.IsNullOrEmpty(spec.WorkingDirectory))
            {
                info.WorkingDirectory = spec.WorkingDirectory;
            }

            foreach (KeyValuePair<string, string?> variable in spec.Environment)
            {
                if (variable.Value == null)
                {
                    info.Environment.Remove(variable.Key);
                }
                else
                {
                    info.Environment[variable.Key] = variable.Value;
                }
            }

            WindowsJobObject? job = null;
            if (spec.KillTreeOnClose && RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                try
                {
                    job = WindowsJobObject.Create(spec.MemoryLimitBytes);
                }
                catch (Exception)
                {
                    job = null; // Không tạo được nhóm: vẫn chạy, dừng bằng cách dự phòng.
                }
            }

            var process = new Process { StartInfo = info, EnableRaisingEvents = true };
            var exited = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            process.Exited += (s, e) => exited.TrySetResult(SafeExitCode(process));
            try
            {
                process.Start();
            }
            catch
            {
                job?.Dispose();
                process.Dispose();
                throw;
            }

            if (job != null && !job.TryAssign(process.Handle))
            {
                // Không cho vào nhóm được (vd Revit đang chạy trong một nhóm không cho lồng): dùng cách dự phòng.
                job.Dispose();
                job = null;
            }

            if (process.HasExited)
            {
                exited.TrySetResult(SafeExitCode(process));
            }

            return new SystemChildProcess(process, job, exited.Task, spec.Interactive);
        }

        private static int SafeExitCode(Process process)
        {
            try
            {
                return process.ExitCode;
            }
            catch (Exception)
            {
                return -1;
            }
        }

        private sealed class SystemChildProcess : IChildProcess
        {
            private readonly Process _process;
            private readonly WindowsJobObject? _job;
            private int _disposed;

            public SystemChildProcess(Process process, WindowsJobObject? job, Task<int> exited, bool interactive)
            {
                _process = process;
                _job = job;
                Exited = exited;
                Id = process.Id;
                if (!interactive)
                {
                    StandardInput = process.StandardInput.BaseStream;
                    StandardOutput = process.StandardOutput.BaseStream;
                    StandardError = process.StandardError.BaseStream;
                }
            }

            public int Id { get; }

            public Stream? StandardInput { get; }

            public Stream? StandardOutput { get; }

            public Stream? StandardError { get; }

            public Task<int> Exited { get; }

            public void KillTree()
            {
                if (Volatile.Read(ref _disposed) != 0)
                {
                    return;
                }

                try
                {
                    _job?.Terminate();
                }
                catch (Exception)
                {
                    // Bỏ qua: còn cách dự phòng bên dưới.
                }

                try
                {
                    if (_process.HasExited)
                    {
                        return;
                    }

                    if (KillEntireTree != null)
                    {
                        KillEntireTree.Invoke(_process, new object[] { true });
                    }
                    else
                    {
                        _process.Kill();
                    }
                }
                catch (Exception)
                {
                    // Tiến trình vừa thoát, hoặc không còn quyền: không còn gì để tắt.
                }
            }

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _disposed, 1) != 0)
                {
                    return;
                }

                // Đóng nhóm: tiến trình nào còn sót trong nhóm bị tắt theo (cờ "tắt khi đóng").
                _job?.Dispose();
                try
                {
                    _process.Dispose();
                }
                catch (Exception)
                {
                    // Bỏ qua.
                }
            }
        }
    }
}
