using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace AIchatREVIT.Agent.Processes
{
    /// <summary>
    /// Nhóm tiến trình của Windows (Job Object) có cờ "tắt cả nhóm khi đóng". Tiến trình con do tiến trình trong nhóm tạo
    /// ra cũng tự vào nhóm, nên <see cref="Terminate"/> tắt được cả cây; khi Revit thoát (kể cả thoát đột ngột) hệ điều
    /// hành đóng nhóm và tắt cả cây. Chạy được trên .NET Framework 4.8, .NET 8 và .NET 10 (chỉ gọi kernel32).
    /// Tài liệu: Microsoft Learn, "Job Objects", "SetInformationJobObject", "JOBOBJECT_EXTENDED_LIMIT_INFORMATION".
    /// </summary>
    internal sealed class WindowsJobObject : IDisposable
    {
        private const int JobObjectExtendedLimitInformation = 9;
        private const uint JobObjectLimitKillOnJobClose = 0x00002000;
        private const uint JobObjectLimitProcessMemory = 0x00000100;

        private IntPtr _handle;

        private WindowsJobObject(IntPtr handle)
        {
            _handle = handle;
        }

        /// <summary>Tạo nhóm; lỗi thì ném <see cref="Win32Exception"/>.</summary>
        /// <param name="processMemoryLimit">Trần bộ nhớ mỗi tiến trình (byte); 0: không giới hạn.</param>
        public static WindowsJobObject Create(long processMemoryLimit = 0)
        {
            IntPtr handle = CreateJobObject(IntPtr.Zero, null);
            if (handle == IntPtr.Zero)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            var info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
            info.BasicLimitInformation.LimitFlags = JobObjectLimitKillOnJobClose;
            if (processMemoryLimit > 0)
            {
                info.BasicLimitInformation.LimitFlags |= JobObjectLimitProcessMemory;
                info.ProcessMemoryLimit = (UIntPtr)(ulong)processMemoryLimit;
            }
            int size = Marshal.SizeOf(typeof(JOBOBJECT_EXTENDED_LIMIT_INFORMATION));
            IntPtr buffer = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(info, buffer, false);
                if (!SetInformationJobObject(handle, JobObjectExtendedLimitInformation, buffer, (uint)size))
                {
                    int error = Marshal.GetLastWin32Error();
                    CloseHandle(handle);
                    throw new Win32Exception(error);
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }

            return new WindowsJobObject(handle);
        }

        /// <summary>Cho tiến trình vào nhóm; trả false nếu không được (tiến trình đã thoát, không có quyền…).</summary>
        public bool TryAssign(IntPtr processHandle)
        {
            IntPtr handle = _handle;
            return handle != IntPtr.Zero && AssignProcessToJobObject(handle, processHandle);
        }

        /// <summary>Tắt mọi tiến trình trong nhóm. Không chờ, không ném lỗi.</summary>
        public void Terminate()
        {
            IntPtr handle = _handle;
            if (handle != IntPtr.Zero)
            {
                TerminateJobObject(handle, 1);
            }
        }

        /// <summary>Đóng nhóm. Tiến trình còn trong nhóm bị tắt theo (cờ "tắt khi đóng").</summary>
        public void Dispose()
        {
            IntPtr handle = _handle;
            _handle = IntPtr.Zero;
            if (handle != IntPtr.Zero)
            {
                CloseHandle(handle);
            }
        }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateJobObject(IntPtr lpJobAttributes, string? lpName);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetInformationJobObject(IntPtr hJob, int jobObjectInfoClass, IntPtr lpJobObjectInfo, uint cbJobObjectInfoLength);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool AssignProcessToJobObject(IntPtr hJob, IntPtr hProcess);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool TerminateJobObject(IntPtr hJob, uint uExitCode);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr hObject);

        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_BASIC_LIMIT_INFORMATION
        {
            public long PerProcessUserTimeLimit;
            public long PerJobUserTimeLimit;
            public uint LimitFlags;
            public UIntPtr MinimumWorkingSetSize;
            public UIntPtr MaximumWorkingSetSize;
            public uint ActiveProcessLimit;
            public UIntPtr Affinity;
            public uint PriorityClass;
            public uint SchedulingClass;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IO_COUNTERS
        {
            public ulong ReadOperationCount;
            public ulong WriteOperationCount;
            public ulong OtherOperationCount;
            public ulong ReadTransferCount;
            public ulong WriteTransferCount;
            public ulong OtherTransferCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
        {
            public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
            public IO_COUNTERS IoInfo;
            public UIntPtr ProcessMemoryLimit;
            public UIntPtr JobMemoryLimit;
            public UIntPtr PeakProcessMemoryUsed;
            public UIntPtr PeakJobMemoryUsed;
        }
    }
}
