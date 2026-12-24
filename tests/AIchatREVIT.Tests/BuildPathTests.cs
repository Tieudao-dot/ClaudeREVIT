using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;

namespace AIchatREVIT.Tests
{
    /// <summary>
    /// File giao cho khách không mang đường dẫn thư mục mã nguồn của máy build (chủ dự án chốt 24/12/2026): có thể lộ tên tài khoản máy.
    /// Ba chỗ từng mang: đường dẫn .pdb ghi trong .dll / .exe, tên file mã trong .pdb, và bảng Source Link trong .pdb.
    /// </summary>
    public sealed class BuildPathTests
    {
        private const string CommonRoot = "/_/";

        /// <summary>Các file AIchatREVIT vừa build: cạnh bộ test (luôn có), và cả bốn đời trong <c>out/</c> nếu đã build add-in.</summary>
        private static List<string> BuiltFiles()
        {
            var folders = new List<string> { AppContext.BaseDirectory };
            string output = Path.Combine(RepoLayout.Root, "out");
            if (Directory.Exists(output))
            {
                folders.AddRange(Directory.GetDirectories(output, "Revit20*"));
            }

            return folders.SelectMany(f => Directory.GetFiles(f, "AIchatREVIT.*", SearchOption.AllDirectories))
                .Where(f => new[] { ".dll", ".exe", ".pdb" }.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
                .Where(f => !Path.GetFileName(f).StartsWith("AIchatREVIT.Tests.", StringComparison.Ordinal) // chỉ xét thứ giao cho khách
                    && !Path.GetFileName(f).StartsWith("AIchatREVIT.FakeClaude", StringComparison.Ordinal))
                .ToList();
        }

        [Fact]
        public void BuiltFiles_DoNotCarryTheSourceFolderOfTheBuildMachine()
        {
            List<string> files = BuiltFiles();
            Assert.Contains(files, f => f.EndsWith("AIchatREVIT.Tools.Core.dll", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(files, f => f.EndsWith("AIchatREVIT.Tools.Core.pdb", StringComparison.OrdinalIgnoreCase));

            string root = RepoLayout.Root.TrimEnd('/', '\\');
            // Tên file mã trong .pdb được cắt theo dấu gạch chéo, mỗi đoạn kèm một byte độ dài: tìm tên thư mục gốc ở dạng đó.
            byte[] leaf = Encoding.UTF8.GetBytes(Path.GetFileName(root));
            byte[] leafPart = new[] { (byte)leaf.Length }.Concat(leaf).ToArray();
            var patterns = new List<byte[]>();
            foreach (string text in new[] { root, root.Replace('\\', '/'), root.Replace("\\", "\\\\") }.Distinct())
            {
                patterns.Add(Encoding.UTF8.GetBytes(text));
                patterns.Add(Encoding.Unicode.GetBytes(text));
            }

            var bad = new List<string>();
            foreach (string file in files)
            {
                byte[] bytes = File.ReadAllBytes(file);
                bool symbols = file.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase);
                if (patterns.Any(p => Contains(bytes, p)) || (symbols && leaf.Length < 128 && Contains(bytes, leafPart)))
                {
                    bad.Add(file);
                }
            }

            Assert.True(bad.Count == 0, "File còn mang đường dẫn máy build (file cũ trong out/ thì build lại): " + string.Join("; ", bad.Take(10)));
        }

#if NET
        /// <summary>Dò lỗi vẫn được: .pdb giữ tên từng file mã, dưới gốc chung.</summary>
        [Fact]
        public void Symbols_KeepEverySourceFile_UnderTheCommonRoot()
        {
            foreach (string file in BuiltFiles().Where(f => f.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase)))
            {
                using (FileStream stream = File.OpenRead(file))
                using (var provider = System.Reflection.Metadata.MetadataReaderProvider.FromPortablePdbStream(stream))
                {
                    System.Reflection.Metadata.MetadataReader reader = provider.GetMetadataReader();
                    List<string> names = reader.Documents.Select(d => reader.GetString(reader.GetDocument(d).Name)).ToList();
                    Assert.NotEmpty(names);
                    Assert.All(names, n => Assert.StartsWith(CommonRoot, n));
                    Assert.Contains(names, n => n.StartsWith(CommonRoot + "src/AIchatREVIT.", StringComparison.Ordinal) && n.EndsWith(".cs", StringComparison.Ordinal));
                }
            }
        }

        [Fact]
        public void AStackTrace_StillNamesTheFileAndLine_WithoutTheBuildFolder()
        {
            string trace = Assert.ThrowsAny<Exception>(() => AIchatREVIT.Json.JsonParser.Parse("{")).StackTrace ?? string.Empty;
            Assert.Contains(CommonRoot + "src/AIchatREVIT.Json/JsonParser.cs:line ", trace);
            Assert.DoesNotContain(RepoLayout.Root, trace);
        }
#endif

        /// <summary>Một chỗ duy nhất đặt, áp cho mọi project (kể cả hai chương trình phụ đi kèm bộ cài).</summary>
        [Fact]
        public void ThePathMap_IsSetInOnePlace()
        {
            string props = File.ReadAllText(Path.Combine(RepoLayout.Root, "Directory.Build.props"));
            Assert.Contains("<PathMap>", props);
            Assert.Contains("<EnableSourceLink>false</EnableSourceLink>", props);
            foreach (string folder in new[] { "src", "tests", "build" })
            {
                foreach (string file in Directory.GetFiles(Path.Combine(RepoLayout.Root, folder), "*.*proj", SearchOption.AllDirectories)
                    .Concat(Directory.GetFiles(Path.Combine(RepoLayout.Root, folder), "*.props", SearchOption.AllDirectories))
                    .Concat(Directory.GetFiles(Path.Combine(RepoLayout.Root, folder), "*.targets", SearchOption.AllDirectories))
                    .Where(f => !f.Replace('\\', '/').Contains("/obj/")))
                {
                    string text = File.ReadAllText(file);
                    Assert.False(text.Contains("PathMap") || text.Contains("EnableSourceLink"), file);
                }
            }
        }

        private static bool Contains(byte[] data, byte[] wanted)
        {
            for (int at = Array.IndexOf(data, wanted[0]); at >= 0 && at <= data.Length - wanted.Length; at = Array.IndexOf(data, wanted[0], at + 1))
            {
                int i = 1;
                while (i < wanted.Length && data[at + i] == wanted[i])
                {
                    i++;
                }

                if (i == wanted.Length)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
