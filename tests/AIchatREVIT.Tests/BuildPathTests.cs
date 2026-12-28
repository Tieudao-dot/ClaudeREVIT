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
                .Where(f => new[] { ".dll", ".exe", ".pdb", ".json", ".config", ".addin" }.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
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
            // So không phân biệt hoa thường (ASCII): trên Windows ổ đĩa có thể ghi "d:" ở chỗ này và "D:" ở chỗ kia. Tên file mã trong .pdb bị
            // cắt đoạn nên không tìm được bằng cách này: bài Symbols_KeepEverySourceFile_UnderTheCommonRoot đọc và xét từng tên.
            var patterns = new List<byte[]>();
            foreach (string text in new[] { root, root.Replace('\\', '/'), root.Replace("\\", "\\\\") }.Distinct())
            {
                patterns.Add(Lower(Encoding.UTF8.GetBytes(text)));
                patterns.Add(Lower(Encoding.Unicode.GetBytes(text)));
            }

            var bad = new List<string>();
            foreach (string file in files)
            {
                byte[] bytes = Lower(File.ReadAllBytes(file));
                if (patterns.Any(p => Contains(bytes, p)))
                {
                    bad.Add(file);
                }
            }

            Assert.True(bad.Count == 0, "File còn mang đường dẫn máy build (file cũ trong out/ thì build lại): " + string.Join("; ", bad.Take(10)));
        }

        /// <summary>Dò lỗi vẫn được: .pdb giữ tên từng file mã, dưới gốc chung; không tên nào còn nằm ở thư mục của máy build.</summary>
        [Fact]
        public void Symbols_KeepEverySourceFile_UnderTheCommonRoot()
        {
            List<string> symbols = BuiltFiles().Where(f => f.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase)).ToList();
            Assert.NotEmpty(symbols);
            foreach (string file in symbols)
            {
                List<string> names = DocumentNames(File.ReadAllBytes(file));
                Assert.NotEmpty(names);
                string? outside = names.FirstOrDefault(n => !n.StartsWith(CommonRoot, StringComparison.Ordinal));
                Assert.True(outside == null, file + " (file cũ trong out/ thì build lại) còn tên file mã ngoài gốc chung: " + outside);
                Assert.Contains(names, n => n.StartsWith(CommonRoot + "src/AIchatREVIT.", StringComparison.Ordinal) && n.EndsWith(".cs", StringComparison.Ordinal));
            }
        }

#if NET
        /// <summary>Bộ đọc tên file tự viết (net48 không có sẵn System.Reflection.Metadata) phải ra đúng như bộ đọc của .NET.</summary>
        [Fact]
        public void TheDocumentNameReader_AgreesWithTheRuntimeReader()
        {
            foreach (string file in BuiltFiles().Where(f => f.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase)))
            {
                using (FileStream stream = File.OpenRead(file))
                using (var provider = System.Reflection.Metadata.MetadataReaderProvider.FromPortablePdbStream(stream))
                {
                    System.Reflection.Metadata.MetadataReader reader = provider.GetMetadataReader();
                    Assert.Equal(reader.Documents.Select(d => reader.GetString(reader.GetDocument(d).Name)), DocumentNames(File.ReadAllBytes(file)));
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

        /// <summary>
        /// Tên mọi file mã trong một portable PDB (ECMA-335 II.24 và đặc tả PortablePdb, bảng Document). Mỗi tên lưu thành ký tự ngăn cách
        /// kèm chỉ số từng đoạn trong heap #Blob.
        /// </summary>
        private static List<string> DocumentNames(byte[] pdb)
        {
            Assert.Equal(0x424A5342u, BitConverter.ToUInt32(pdb, 0)); // "BSJB": không phải portable PDB thì đỏ, không bỏ qua
            int at = 16 + BitConverter.ToInt32(pdb, 12);
            int streams = BitConverter.ToUInt16(pdb, at + 2);
            at += 4;
            int tables = -1;
            int blobs = -1;
            for (int i = 0; i < streams; i++)
            {
                int offset = BitConverter.ToInt32(pdb, at);
                int end = Array.IndexOf(pdb, (byte)0, at + 8);
                string name = Encoding.ASCII.GetString(pdb, at + 8, end - at - 8);
                at += 8 + ((end - at - 8 + 4) & ~3);
                if (name == "#~")
                {
                    tables = offset;
                }
                else if (name == "#Blob")
                {
                    blobs = offset;
                }
            }

            Assert.True(tables >= 0 && blobs >= 0);
            int heapSizes = pdb[tables + 6];
            ulong valid = BitConverter.ToUInt64(pdb, tables + 8);
            Assert.Equal(1UL << 0x30, valid & ((1UL << 0x31) - 1)); // Document là bảng đầu tiên của PDB đứng riêng
            int rows = BitConverter.ToInt32(pdb, tables + 24);
            int present = 0;
            for (ulong bits = valid; bits != 0; bits &= bits - 1)
            {
                present++;
            }

            int blobIndex = (heapSizes & 4) != 0 ? 4 : 2;
            int guidIndex = (heapSizes & 2) != 0 ? 4 : 2;
            int row = tables + 24 + (4 * present);
            var names = new List<string>();
            for (int i = 0; i < rows; i++, row += (2 * blobIndex) + (2 * guidIndex))
            {
                int blob = blobs + (blobIndex == 4 ? BitConverter.ToInt32(pdb, row) : BitConverter.ToUInt16(pdb, row));
                int length = Compressed(pdb, ref blob);
                int last = blob + length;
                string separator = pdb[blob] == 0 ? string.Empty : ((char)pdb[blob]).ToString();
                blob++;
                var parts = new List<string>();
                while (blob < last)
                {
                    int part = blobs + Compressed(pdb, ref blob);
                    int size = Compressed(pdb, ref part);
                    parts.Add(Encoding.UTF8.GetString(pdb, part, size));
                }

                names.Add(string.Join(separator, parts));
            }

            return names;
        }

        private static int Compressed(byte[] data, ref int at)
        {
            int first = data[at++];
            if ((first & 0x80) == 0)
            {
                return first;
            }

            if ((first & 0x40) == 0)
            {
                return ((first & 0x3F) << 8) | data[at++];
            }

            int value = ((first & 0x1F) << 24) | (data[at] << 16) | (data[at + 1] << 8) | data[at + 2];
            at += 3;
            return value;
        }

        private static byte[] Lower(byte[] data)
        {
            var lower = new byte[data.Length];
            for (int i = 0; i < data.Length; i++)
            {
                lower[i] = data[i] >= (byte)'A' && data[i] <= (byte)'Z' ? (byte)(data[i] + 32) : data[i];
            }

            return lower;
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
