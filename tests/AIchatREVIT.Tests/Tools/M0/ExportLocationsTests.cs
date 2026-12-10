using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.M0
{
    /// <summary>
    /// Đợt nâng cấp 2 (M0, Đ2): <see cref="ExportLocations"/> chọn thư mục xuất <c>Documents\AIchatREVIT\Xuat\&lt;dự án&gt;\&lt;ngày_giờ&gt;</c>,
    /// tên làm sạch, mỗi lần một thư mục mới, không đi qua lối tắt, kiểm dung lượng ổ. Gốc là thư mục tạm, không đụng Documents thật.
    /// </summary>
    public sealed class ExportLocationsTests
    {
        private static readonly DateTime Noon = new DateTime(2026, 12, 9, 10, 10, 10);

        [Theory]
        [InlineData("Nhà phố Đà Nẵng", "Nha pho Da Nang")]
        [InlineData("Trường học ƯỚC MƠ", "Truong hoc UOC MO")]
        [InlineData("..\\..\\Windows\\x", "....Windowsx")]
        [InlineData("../../etc/passwd", "....etcpasswd")]
        [InlineData("a/b:c*d?e\"f<g>h|i", "abcdefghi")]
        [InlineData("CON", "_CON")]
        [InlineData("nul.txt", "_nul.txt")]
        [InlineData("com1", "_com1")]
        [InlineData("...", ExportLocations.FallbackName)]
        [InlineData(" . . ", ExportLocations.FallbackName)]
        [InlineData("", ExportLocations.FallbackName)]
        [InlineData(null, ExportLocations.FallbackName)]
        [InlineData("Tầng 1.", "Tang 1")]
        [InlineData("日本の家", "____")]
        [InlineData("a\u0001b\tc\r\nd", "abcd")]
        [InlineData("A101 - Mặt bằng tầng 1", "A101 - Mat bang tang 1")]
        public void CleanName_MakesSafeAsciiNames(string? name, string expected)
        {
            Assert.Equal(expected, ExportLocations.CleanName(name));
        }

        [Fact]
        public void CleanName_CutsLongNames_AndEveryResultIsASafeSingleSegment()
        {
            string longName = new string('x', 300);
            Assert.Equal(ToolLimits.MaxExportFileNameChars, ExportLocations.CleanName(longName).Length);
            Assert.Equal(new string('A', ToolLimits.MaxExportFileNameChars), ExportLocations.CleanName(new string('A', 200)));
            Assert.Equal("ab", ExportLocations.CleanName("ab" + new string(' ', ToolLimits.MaxExportFileNameChars) + "cd"));

            using (var temp = new M0TempFolder())
            {
                string[] nasty =
                {
                    "..", "..\\..", "C:\\Windows", "\\\\server\\share", "//server/share", "\\\\?\\C:\\x", "a:b", "CON", "con.pdf", "LPT9.dwg",
                    "x.", "x ", ". ", new string('.', 300), new string('đ', 300) + "...", "\u0000", "Ổ đĩa D:", "<>|*?", "   ", "CLOCK$",
                    "ab" + new string(' ', 100) + ".",
                };
                foreach (string name in nasty)
                {
                    string clean = ExportLocations.CleanName(name);
                    Assert.False(string.IsNullOrWhiteSpace(clean), name);
                    Assert.True(clean.Length <= ToolLimits.MaxExportFileNameChars, name);
                    Assert.DoesNotContain('\\', clean);
                    Assert.DoesNotContain('/', clean);
                    Assert.DoesNotContain(':', clean);
                    Assert.All(clean, c => Assert.InRange(c, ' ', '~'));
                    Assert.True(SafePaths.Problem(temp.Path, clean, out string full) == null, name + " → " + clean);
                    Assert.Equal(temp.Path, Path.GetDirectoryName(full));
                    Assert.True(SafePaths.Problem(temp.Path, clean + ".pdf", out _) == null, name + " → " + clean + ".pdf");
                }
            }
        }

        [Fact]
        public void Plan_PicksTheFolder_WithoutCreatingAnything_ThenCreateMakesIt()
        {
            using (var temp = new M0TempFolder())
            {
                var locations = new ExportLocations(temp.Path, () => Noon, _ => null);
                Assert.Equal(Path.Combine(temp.Path, "AIchatREVIT", "Xuat"), locations.Root);

                ExportFolder folder = locations.Plan("Nhà phố Đà Nẵng.rvt");
                Assert.Equal("Nha pho Da Nang", folder.ProjectName);
                Assert.Equal("2026-12-09_101010", folder.Name);
                Assert.Equal(Path.Combine(locations.Root, "Nha pho Da Nang", "2026-12-09_101010"), folder.FullPath);
                Assert.Equal("Documents\\AIchatREVIT\\Xuat\\Nha pho Da Nang\\2026-12-09_101010", folder.DisplayPath);
                Assert.False(folder.Created);
                Assert.Empty(Directory.GetFileSystemEntries(temp.Path));
                Assert.Throws<InvalidOperationException>(() => folder.FilePath("A1", ".pdf"));

                folder.Create();
                Assert.True(folder.Created);
                Assert.True(Directory.Exists(folder.FullPath));
                folder.Create(); // gọi lại không làm gì
                Assert.Single(Directory.GetDirectories(Path.Combine(locations.Root, "Nha pho Da Nang")));

                Assert.Equal(Path.Combine(folder.FullPath, "A101 - Mat bang.pdf"), folder.FilePath("A101 - Mặt bằng", ".pdf"));
                Assert.Equal(Path.Combine(folder.FullPath, "_CON.dwg"), folder.FilePath("CON", ".dwg"));
                Assert.Equal(Path.Combine(folder.FullPath, "....x.pdf"), folder.FilePath("..\\..\\x", ".pdf"));
                Assert.Throws<ArgumentException>(() => folder.FilePath("A1", "pdf"));
                Assert.Throws<ArgumentException>(() => folder.FilePath("A1", ".p/f"));
                Assert.Throws<ArgumentException>(() => folder.FilePath("A1", ".toolongext"));
                Assert.Throws<ArgumentException>(() => folder.FilePath("A1", null!));
            }
        }

        [Fact]
        public void TwoExportsInTheSameSecond_GetTwoFolders_AndAFolderWithFilesIsNeverReused()
        {
            using (var temp = new M0TempFolder())
            {
                var locations = new ExportLocations(temp.Path, () => Noon, _ => null);
                ExportFolder first = locations.Plan("P");
                ExportFolder second = locations.Plan("P");
                // Bước khép lượt A: chọn cùng lúc, chưa ai tạo, nhưng tên đã chọn cho hộp hỏi được giữ: lần sau lấy _2 ngay từ lúc chọn.
                Assert.Equal("2026-12-09_101010", first.Name);
                Assert.Equal("2026-12-09_101010_2", second.Name);

                first.Create();
                second.Create();
                Assert.Equal("2026-12-09_101010", first.Name);
                Assert.Equal("2026-12-09_101010_2", second.Name);
                Assert.NotEqual(first.FullPath, second.FullPath);

                ExportFolder third = locations.Plan("P");
                Assert.Equal("2026-12-09_101010_3", third.Name);

                // Một thư mục trống mang tên kế tiếp nhưng có file (ai đó chép vào): bỏ qua, chọn tên sau.
                Directory.CreateDirectory(third.FullPath);
                File.WriteAllText(Path.Combine(third.FullPath, "cua-khach.txt"), "giữ nguyên");
                third.Create();
                Assert.Equal("2026-12-09_101010_4", third.Name);
                Assert.Equal("giữ nguyên", File.ReadAllText(Path.Combine(locations.Root, "P", "2026-12-09_101010_3", "cua-khach.txt")));
            }
        }

        [Fact]
        public void FilePath_NeverPointsAtAnExistingFile()
        {
            using (var temp = new M0TempFolder())
            {
                ExportFolder folder = new ExportLocations(temp.Path, () => Noon, _ => null).Plan("P");
                folder.Create();
                string a1 = folder.FilePath("A1", ".pdf");
                File.WriteAllText(a1, "1");
                string again = folder.FilePath("A1", ".pdf");
                Assert.Equal(Path.Combine(folder.FullPath, "A1_2.pdf"), again);
                File.WriteAllText(again, "2");
                Assert.Equal(Path.Combine(folder.FullPath, "A1_3.pdf"), folder.FilePath("A1", ".pdf"));

                // Hai sheet khác tên nhưng làm sạch ra cùng tên.
                File.WriteAllText(folder.FilePath("Mặt bằng", ".pdf"), "x");
                Assert.Equal(Path.Combine(folder.FullPath, "Mat bang_2.pdf"), folder.FilePath("Mat bang", ".pdf"));
            }
        }

        [Fact]
        public void LowDiskSpace_IsRefusedBeforeAnythingIsCreated_UnreadableSpaceIsAllowed()
        {
            using (var temp = new M0TempFolder())
            {
                long limit = ToolLimits.ExportMinFreeDiskMb * 1024 * 1024;
                var low = new ExportLocations(temp.Path, () => Noon, _ => limit - 1);
                ToolException error = Assert.Throws<ToolException>(() => low.Plan("P"));
                Assert.Equal(ExportErrors.NotEnoughDiskSpace((limit - 1) / (1024 * 1024)), error.Message);
                Assert.Contains(ToolLimits.ExportMinFreeDiskMb.ToString(System.Globalization.CultureInfo.InvariantCulture), error.Message);
                Assert.Empty(Directory.GetFileSystemEntries(temp.Path));

                Assert.NotNull(new ExportLocations(temp.Path, () => Noon, _ => limit).Plan("P"));
                Assert.NotNull(new ExportLocations(temp.Path, () => Noon, _ => null).Plan("P"));
                Assert.Empty(Directory.GetFileSystemEntries(temp.Path));
            }
        }

        [Fact]
        public void MissingOrNetworkDocumentsFolder_IsRefused()
        {
            Assert.Throws<ToolException>(() => new ExportLocations(string.Empty, () => Noon, _ => null).Plan("P"));
            Assert.Throws<ToolException>(() => new ExportLocations("\\\\server\\share\\Documents", () => Noon, _ => null).Plan("P"));
            Assert.Throws<ToolException>(() => new ExportLocations("//server/share/Documents", () => Noon, _ => null).Plan("P"));
            ToolException error = Assert.Throws<ToolException>(() => new ExportLocations("\\\\?\\C:\\Users\\x\\Documents", () => Noon, _ => null).Plan("P"));
            Assert.Contains("network", error.Message);
        }

        [Theory]
        [InlineData("AIchatREVIT")]
        [InlineData("AIchatREVIT/Xuat")]
        [InlineData("AIchatREVIT/Xuat/P")]
        public void AShortcutAnywhereUnderDocuments_IsRefused_AndNothingIsWrittenThroughIt(string linkAt)
        {
            using (var temp = new M0TempFolder())
            {
                string documents = temp.Sub("Documents");
                string elsewhere = temp.Sub("noi-khac");
                Directory.CreateDirectory(elsewhere);
                string link = Path.Combine(new[] { documents }.Concat(linkAt.Split('/')).ToArray());
                Directory.CreateDirectory(Path.GetDirectoryName(link)!);
                bool made = M0TempFolder.TryDirectoryLink(link, elsewhere);
                if (!made)
                {
                    // Linux, macOS, Windows (junction) đều tạo được; máy khác không có cách tạo thì không kiểm được.
                    Assert.False(RuntimeInformation.IsOSPlatform(OSPlatform.Windows) || RuntimeInformation.IsOSPlatform(OSPlatform.Linux), "phải tạo được lối tắt");
                    return;
                }

                var locations = new ExportLocations(documents, () => Noon, _ => null);
                ToolException error = Assert.Throws<ToolException>(() => locations.Plan("P"));
                Assert.Contains("junction or symbolic link", error.Message);
                Assert.Empty(Directory.GetFileSystemEntries(elsewhere));
            }
        }

        [Fact]
        public void AShortcutPlantedAfterPlan_IsCaughtByCreate()
        {
            using (var temp = new M0TempFolder())
            {
                string documents = temp.Sub("Documents");
                string elsewhere = temp.Sub("noi-khac");
                Directory.CreateDirectory(elsewhere);
                var locations = new ExportLocations(documents, () => Noon, _ => null);
                ExportFolder folder = locations.Plan("P");

                Directory.CreateDirectory(Path.Combine(locations.Root));
                if (!M0TempFolder.TryDirectoryLink(Path.Combine(locations.Root, "P"), elsewhere))
                {
                    Assert.False(RuntimeInformation.IsOSPlatform(OSPlatform.Windows) || RuntimeInformation.IsOSPlatform(OSPlatform.Linux), "phải tạo được lối tắt");
                    return;
                }

                ToolException error = Assert.Throws<ToolException>(() => folder.Create());
                Assert.Contains("junction or symbolic link", error.Message);
                Assert.False(folder.Created);
            }
        }

        [Fact]
        public void TheDocumentsFolderItself_MayBeAShortcut()
        {
            // Documents của khách chuyển sang ổ khác bằng lối tắt là việc của họ: chỉ thư mục con của add-in bị kiểm.
            using (var temp = new M0TempFolder())
            {
                string real = temp.Sub("that");
                Directory.CreateDirectory(real);
                string documents = temp.Sub("Documents");
                if (!M0TempFolder.TryDirectoryLink(documents, real))
                {
                    return;
                }

                ExportFolder folder = new ExportLocations(documents, () => Noon, _ => null).Plan("P");
                folder.Create();
                Assert.True(Directory.Exists(Path.Combine(real, "AIchatREVIT", "Xuat", "P", "2026-12-09_101010")));
            }
        }
    }
}
