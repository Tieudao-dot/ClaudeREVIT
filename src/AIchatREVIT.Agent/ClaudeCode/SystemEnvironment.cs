using System;
using System.IO;
using System.Runtime.InteropServices;

namespace AIchatREVIT.Agent
{
    /// <summary>Phạm vi của biến môi trường (Windows giữ PATH riêng cho tiến trình, người dùng và máy).</summary>
    public enum EnvironmentScope
    {
        Process,
        User,
        Machine,
    }

    /// <summary>Những gì bộ tìm Claude Code cần đọc từ máy. Bản thật: <see cref="SystemEnvironment"/>; test dùng bản giả.</summary>
    public interface ISystemEnvironment
    {
        bool IsWindows { get; }

        string? GetVariable(string name, EnvironmentScope scope);

        bool FileExists(string path);

        /// <summary>Đọc tối đa <paramref name="count"/> byte đầu file; lỗi thì trả mảng rỗng.</summary>
        byte[] ReadFirstBytes(string path, int count);
    }

    /// <summary>Đọc biến môi trường và file thật.</summary>
    public sealed class SystemEnvironment : ISystemEnvironment
    {
        public static readonly SystemEnvironment Instance = new SystemEnvironment();

        public bool IsWindows => RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

        public string? GetVariable(string name, EnvironmentScope scope)
        {
            try
            {
                switch (scope)
                {
                    case EnvironmentScope.User:
                        return IsWindows ? Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.User) : null;
                    case EnvironmentScope.Machine:
                        return IsWindows ? Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.Machine) : null;
                    default:
                        return Environment.GetEnvironmentVariable(name);
                }
            }
            catch (Exception)
            {
                // Không đọc được registry (quyền, chính sách): coi như không có biến.
                return null;
            }
        }

        public bool FileExists(string path)
        {
            try
            {
                return File.Exists(path);
            }
            catch (Exception)
            {
                return false;
            }
        }

        public byte[] ReadFirstBytes(string path, int count)
        {
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    var buffer = new byte[count];
                    int total = 0;
                    int read;
                    while (total < count && (read = stream.Read(buffer, total, count - total)) > 0)
                    {
                        total += read;
                    }

                    if (total == count)
                    {
                        return buffer;
                    }

                    var shorter = new byte[total];
                    Array.Copy(buffer, shorter, total);
                    return shorter;
                }
            }
            catch (Exception)
            {
                return new byte[0];
            }
        }
    }
}
