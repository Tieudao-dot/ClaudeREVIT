using System.IO;
using System.Runtime.InteropServices;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.M0
{
    /// <summary>
    /// Đợt nâng cấp 2 (M0): <see cref="SafePaths"/> (thư mục xuất của M2, thư viện family của M5) không cho đường dẫn thoát khỏi
    /// thư mục gốc: <c>..</c>, đường mạng / thiết bị, tên thiết bị Windows, luồng NTFS, dấu chấm cuối, lối tắt.
    /// </summary>
    public sealed class SafePathsTests
    {
        [Theory]
        [InlineData("..")]
        [InlineData("..\\x")]
        [InlineData("../x")]
        [InlineData("a/../../x")]
        [InlineData("a\\..\\b")]
        [InlineData("...")]
        [InlineData(" .. /x")]
        [InlineData("a/.../b")]
        [InlineData("\\\\server\\share\\x")]
        [InlineData("//server/share/x")]
        [InlineData("\\\\?\\C:\\x")]
        [InlineData("\\\\.\\COM1")]
        [InlineData("a:b")]
        [InlineData("x.pdf:stream")]
        [InlineData("CON")]
        [InlineData("nul.txt")]
        [InlineData("a/COM1/b.pdf")]
        [InlineData("lpt1")]
        [InlineData("CONOUT$")]
        [InlineData("x.")]
        [InlineData("x ")]
        [InlineData("a./b")]
        [InlineData("a\u0001b")]
        [InlineData("")]
        [InlineData("   ")]
        public void RelativeEscapes_AreRefused(string candidate)
        {
            using (var temp = new M0TempFolder())
            {
                string? problem = SafePaths.Problem(temp.Path, candidate, out string full);
                Assert.NotNull(problem);
                Assert.Equal(string.Empty, full);
            }
        }

        [Theory]
        [InlineData("a")]
        [InlineData("a/b.pdf")]
        [InlineData("a\\b\\c.dwg")]
        [InlineData("2026-12-09_101010_2")]
        [InlineData("_CON.pdf")]
        [InlineData("....x.pdf")]
        [InlineData("A101 - Mat bang.pdf")]
        [InlineData("COM10.pdf")]
        public void OrdinaryNames_AreAllowed(string candidate)
        {
            using (var temp = new M0TempFolder())
            {
                Assert.Null(SafePaths.Problem(temp.Path, candidate, out string full));
                Assert.True(SafePaths.IsInside(temp.Path, full));
                Assert.StartsWith(temp.Path, full);
            }
        }

        [Fact]
        public void AbsolutePaths_MustBeInsideTheRoot_ComparedByFolder()
        {
            using (var temp = new M0TempFolder())
            {
                string root = temp.Sub("Xuat");
                Directory.CreateDirectory(root);
                Assert.Null(SafePaths.Problem(root, Path.Combine(root, "a", "b.pdf"), out string inside));
                Assert.Equal(Path.Combine(root, "a", "b.pdf"), inside);
                Assert.Null(SafePaths.Problem(root, root, out _));
                Assert.NotNull(SafePaths.Problem(root, temp.Sub("Xuat2", "a.pdf"), out _));
                Assert.NotNull(SafePaths.Problem(root, temp.Sub("Xuat2"), out _));
                Assert.NotNull(SafePaths.Problem(root, temp.Path, out _));
                Assert.NotNull(SafePaths.Problem(root, Path.GetTempPath(), out _));
                Assert.NotNull(SafePaths.Problem(root, Path.Combine(root, "..", "Xuat2"), out _));
                Assert.NotNull(SafePaths.Problem("\\\\server\\share", "a", out _));
            }
        }

        [Fact]
        public void IsInside_ComparesWholeFolders()
        {
            string sep = Path.DirectorySeparatorChar.ToString();
            string root = sep + "tmp" + sep + "Xuat";
            Assert.True(SafePaths.IsInside(root, root));
            Assert.True(SafePaths.IsInside(root, root + sep));
            Assert.True(SafePaths.IsInside(root, root + sep + "a"));
            Assert.True(SafePaths.IsInside(root + sep, root + sep + "a"));
            Assert.False(SafePaths.IsInside(root, root + "2"));
            Assert.False(SafePaths.IsInside(root, root + "2" + sep + "a"));
            Assert.False(SafePaths.IsInside(root, sep + "tmp"));
            Assert.False(SafePaths.IsInside(root, string.Empty));
            Assert.False(SafePaths.IsInside(string.Empty, root));
            Assert.True(SafePaths.IsInside(sep, root));
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                Assert.True(SafePaths.IsInside("C:\\Users\\x\\Documents", "c:\\users\\X\\documents\\AIchatREVIT"));
                Assert.True(SafePaths.IsInside("C:\\", "C:\\Xuat"));
                Assert.False(SafePaths.IsInside("C:\\Xuat", "C:\\Xuat2"));
            }
        }

        [Fact]
        public void Helpers_RecogniseNetworkPaths_ParentSegments_AndDeviceNames()
        {
            Assert.True(SafePaths.IsNetworkPath("\\\\server\\share"));
            Assert.True(SafePaths.IsNetworkPath("//server/share"));
            Assert.True(SafePaths.IsNetworkPath("\\/server"));
            Assert.True(SafePaths.IsNetworkPath("  \\\\?\\C:\\x"));
            Assert.False(SafePaths.IsNetworkPath("C:\\x"));
            Assert.False(SafePaths.IsNetworkPath("\\x"));
            Assert.False(SafePaths.IsNetworkPath(null!));

            Assert.True(SafePaths.HasParentSegment("a/../b"));
            Assert.True(SafePaths.HasParentSegment("...."));
            Assert.False(SafePaths.HasParentSegment("a/.b/c"));
            Assert.False(SafePaths.HasParentSegment("./a"));
            Assert.False(SafePaths.HasParentSegment("..a"));

            foreach (string name in new[] { "CON", "con", "Con.txt", "PRN", "AUX", "NUL", "COM0", "COM9", "LPT0", "lpt9.pdf", "CONIN$", "CONOUT$", "CLOCK$", "NUL .txt" })
            {
                Assert.True(SafePaths.IsReservedDeviceName(name), name);
            }

            foreach (string name in new[] { "CONSOLE", "COM10", "LPT", "_CON", "xCON", "CON_1.pdf", string.Empty })
            {
                Assert.False(SafePaths.IsReservedDeviceName(name), name);
            }
        }

        [Fact]
        public void AShortcutInsideTheRoot_IsRefused_TheRootItselfOnlyWhenAsked()
        {
            using (var temp = new M0TempFolder())
            {
                string root = temp.Sub("goc");
                string elsewhere = temp.Sub("noi-khac");
                Directory.CreateDirectory(root);
                Directory.CreateDirectory(elsewhere);
                if (!M0TempFolder.TryDirectoryLink(Path.Combine(root, "lien-ket"), elsewhere))
                {
                    Assert.False(RuntimeInformation.IsOSPlatform(OSPlatform.Windows) || RuntimeInformation.IsOSPlatform(OSPlatform.Linux), "phải tạo được lối tắt");
                    return;
                }

                Assert.Contains("junction or symbolic link", SafePaths.Problem(root, "lien-ket", out _));
                Assert.Contains("junction or symbolic link", SafePaths.Problem(root, "lien-ket/a/b.pdf", out _));
                Assert.True(SafePaths.PassesThroughLink(root, Path.Combine(root, "lien-ket", "chua-co")));
                Assert.Null(SafePaths.Problem(root, "khac/a.pdf", out _));

                string linkedRoot = temp.Sub("goc-lien-ket");
                Assert.True(M0TempFolder.TryDirectoryLink(linkedRoot, elsewhere));
                Assert.Contains("junction or symbolic link", SafePaths.Problem(linkedRoot, "a.pdf", out _));
                Assert.Null(SafePaths.Problem(linkedRoot, "a.pdf", out _, checkRootForLink: false));
                Assert.True(SafePaths.PassesThroughLink(root, elsewhere)); // ngoài gốc: coi như không an toàn
            }
        }
    }
}
