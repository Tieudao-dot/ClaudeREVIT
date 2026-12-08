using System;
using System.IO;

namespace ClaudeREVIT.Tests
{
    /// <summary>Tìm thư mục gốc của repo (nơi có ClaudeREVIT.sln) từ thư mục chạy test.</summary>
    internal static class RepoLayout
    {
        private static readonly Lazy<string> RootLazy = new Lazy<string>(FindRoot);

        public static string Root => RootLazy.Value;

        public static string PathOf(params string[] parts)
        {
            string path = Root;
            foreach (string part in parts)
            {
                path = Path.Combine(path, part);
            }

            return path;
        }

        private static string FindRoot()
        {
            var directory = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (directory != null)
            {
                if (File.Exists(Path.Combine(directory.FullName, "ClaudeREVIT.sln")))
                {
                    return directory.FullName;
                }

                directory = directory.Parent;
            }

            throw new InvalidOperationException("Không tìm thấy ClaudeREVIT.sln phía trên " + AppDomain.CurrentDomain.BaseDirectory);
        }
    }
}
