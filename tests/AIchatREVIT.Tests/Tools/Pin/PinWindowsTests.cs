using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using AIchatREVIT.Tests.Projects;
using AIchatREVIT.Tests.Tools.M0;
using AIchatREVIT.Tools.Core;
using Microsoft.Win32.SafeHandles;
using Xunit;
using Xunit.Abstractions;

namespace AIchatREVIT.Tests.Tools.Pin
{
    /// <summary>
    /// Bước test độc lập việc giữ file / thư mục: bố cục struct Windows (chạy mọi nơi) và hành vi chỉ Windows mới có (hardlink, tên
    /// ngắn 8.3, ổ subst, quyền liệt kê, junction tại chỗ). Máy không phải Windows in "CHƯA KIỂM".
    /// </summary>
    [Collection(HeavyTests.Name)]
    public sealed class PinWindowsTests : IDisposable
    {
        private readonly M0TempFolder _temp = new M0TempFolder();
        private readonly ITestOutputHelper _output;

        public PinWindowsTests(ITestOutputHelper output) => _output = output;

        public void Dispose() => _temp.Dispose();

        private bool Windows()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                return true;
            }

            _output.WriteLine("CHƯA KIỂM: chỉ có trên Windows.");
            return false;
        }

        private string Folder(params string[] parts)
        {
            string path = _temp.Sub(parts);
            Directory.CreateDirectory(path);
            return path;
        }

        private static string Write(string path, string text = "x")
        {
            File.WriteAllText(path, text);
            return path;
        }

        // BY_HANDLE_FILE_INFORMATION (fileapi.h): DWORD, ba FILETIME (2 DWORD mỗi cái), sáu DWORD. Khai long mà quên Pack thì mọi
        // trường sau Attributes lệch 4 byte: số tên (nNumberOfLinks) đọc nhầm thành nFileIndexHigh, mọi file xuất bị coi là hardlink.
        [Theory]
        [InlineData("Attributes", 0)]
        [InlineData("Created", 4)]
        [InlineData("Accessed", 12)]
        [InlineData("Written", 20)]
        [InlineData("Volume", 28)]
        [InlineData("SizeHigh", 32)]
        [InlineData("SizeLow", 36)]
        [InlineData("Links", 40)]
        [InlineData("IndexHigh", 44)]
        [InlineData("IndexLow", 48)]
        public void FileInformation_HasTheNativeLayout(string field, int offset)
        {
            Assert.Equal(offset, Marshal.OffsetOf(typeof(PathPin.FileInformation), field).ToInt32());
            Assert.Equal(52, Marshal.SizeOf(typeof(PathPin.FileInformation)));
        }

        [Theory]
        [InlineData("~0123abcf.tmp", true)]
        [InlineData("~0123ABCF.tmp", true)]
        [InlineData("~0123abc.tmp", false)]
        [InlineData("~0123abcg.tmp", false)]
        [InlineData("a0123abcf.tmp", false)]
        [InlineData("~0123abcf.pdf", false)]
        public void KeeperNames_AreRecognised(string name, bool keeper) => Assert.Equal(keeper, PathPin.IsKeeperName(name));

        [Fact]
        public void TheKeeperOfAnotherRevit_IsNeverListedAsAnExportedFile()
        {
            var locations = new ExportLocations(Folder("Documents"));
            ExportFolder folder = locations.Plan("du an");
            folder.Create();
            HashSet<string> before = M2Files.Snapshot(folder);
            Write(Path.Combine(folder.FullPath, "~0123abcf.tmp"), string.Empty);
            Write(Path.Combine(folder.FullPath, "A101.pdf"));
            Assert.Equal(new[] { "A101.pdf" }, M2Files.NewFiles(folder, before).Select(Path.GetFileName));
        }

        [Fact]
        public void AnOrdinaryExportedFile_HasOneName_AndAHardlinkIsRefused()
        {
            if (!Windows())
            {
                return;
            }

            string root = Folder("Documents");
            string folder = _temp.Sub("Documents", "lan");
            PinChain.CreateFolders(root, folder);
            string victim = Write(Path.Combine(Folder("ngoai"), "nan-nhan.pdf"), "cu");
            using (ExportHold hold = ExportHold.Acquire(root, folder))
            {
                string normal = Write(Path.Combine(folder, "thuong.pdf"));
                Assert.False(PathPin.IsLinkedFile(normal));
                Assert.False(PathPin.IsHardLinked(normal));
                hold.CheckWritten(new[] { normal });
                hold.CheckBeforeWrite(); // file thường và file giữ chỗ không bị coi là lối tắt

                string hard = Path.Combine(folder, "cung.pdf");
                Assert.True(NativeTest.CreateHardLink(hard, victim, IntPtr.Zero), "CreateHardLink: " + Marshal.GetLastWin32Error());
                Assert.True(PathPin.IsLinkedFile(hard));
                Assert.True(PathPin.IsHardLinked(hard));
                Assert.Throws<ToolException>(() => hold.CheckWritten(new[] { hard }));
                Assert.Throws<ToolException>(() => hold.CheckBeforeWrite());
                File.Delete(hard);
            }

            Assert.Equal("cu", File.ReadAllText(victim));
        }

        [Fact]
        public void InAHeldExportFolder_FilesCanBeReplacedAndRenamed_ByTwoExportsAtOnce()
        {
            string root = Folder("Documents");
            string first = _temp.Sub("Documents", "du an", "lan");
            string second = _temp.Sub("Documents", "du an", "lan_2");
            PinChain.CreateFolders(root, first);
            PinChain.CreateFolders(root, second);
            using (ExportHold.Acquire(root, first))
            using (ExportHold.Acquire(root, first))
            using (ExportHold.Acquire(root, second))
            {
                foreach (string folder in new[] { first, second })
                {
                    string target = Write(Path.Combine(folder, "A101.pdf"), "cu");
                    string temporary = Write(Path.Combine(folder, "A101.tmp"), "moi");
                    File.Replace(temporary, target, null);
                    Assert.Equal("moi", File.ReadAllText(target));
                    File.Move(target, Path.Combine(folder, "B.pdf"));
                    File.WriteAllText(Path.Combine(folder, "B.pdf"), "de");
                    Directory.CreateDirectory(Path.Combine(folder, "kem"));
                    Write(Path.Combine(folder, "kem", "x.txt"));
                }
            }

            Assert.Equal(new[] { "B.pdf" }, Directory.GetFiles(first).Select(Path.GetFileName));
            Assert.Equal(new[] { "B.pdf" }, Directory.GetFiles(second).Select(Path.GetFileName));
        }

        [Fact]
        public void AfterARefusal_NothingStaysHeld()
        {
            string root = Folder("goc");
            string folder = Folder("goc", "a", "b");
            Assert.Throws<PinException>(() => PinChain.Acquire(root, Path.Combine(folder, "khong-co.rfa"), targetIsFile: true));
            Assert.Throws<PinException>(() => PinChain.Acquire(root, Path.Combine(folder, "khong-co"), targetIsFile: false));
            Directory.Move(_temp.Sub("goc", "a"), _temp.Sub("goc", "c"));
            Directory.Move(root, root + "-that");
        }

        [Fact]
        public void ShortNames_AndOtherLetterCase_AreNotRefused()
        {
            if (!Windows())
            {
                return;
            }

            string longFolder = Folder("Thu muc co ten that dai");
            string longFile = Write(Path.Combine(longFolder, "Ban lam viec that dai.rfa"));
            string shortFolder = NativeTest.Short(longFolder);
            string shortFile = NativeTest.Short(longFile);
            if (shortFolder == longFolder || shortFile == longFile)
            {
                _output.WriteLine("CHƯA KIỂM: ổ này tắt tên ngắn 8.3.");
            }

            foreach (var pair in new[]
            {
                (_temp.Path, shortFile),
                (shortFolder, shortFile),
                (shortFolder, longFile),
                (longFolder, shortFile),
                (longFolder.ToUpperInvariant(), longFile.ToLowerInvariant()),
            })
            {
                using (PinChain chain = PinChain.Acquire(pair.Item1, pair.Item2, targetIsFile: true))
                {
                    Assert.True(chain.Unchanged());
                    Assert.Equal("x", File.ReadAllText(chain.PathForRevit));
                }
            }

            string documents = shortFolder;
            string export = Path.Combine(documents, "Xuat", "lan");
            PinChain.CreateFolders(documents, export);
            using (ExportHold hold = ExportHold.Acquire(documents, export))
            {
                hold.CheckBeforeWrite();
                string path = Path.Combine(export, "bang.xlsx");
                XlsxWriter.Write(path, new[] { new XlsxSheet("S", new IReadOnlyList<string>[] { new[] { "a" } }, 0) });
                hold.CheckWritten(new[] { path });
            }
        }

        [Fact]
        public void ASubstDrive_GivesTheRealLocation_AndExportsThere()
        {
            if (!Windows())
            {
                return;
            }

            string real = Folder("o-that");
            char letter = "ZYXWVUT".FirstOrDefault(c => !Directory.Exists(c + ":\\"));
            if (letter == default(char) || !Run("subst.exe", letter + ": \"" + real + "\""))
            {
                _output.WriteLine("CHƯA KIỂM: không tạo được ổ subst.");
                return;
            }

            try
            {
                string root = letter + @":\Documents";
                string folder = root + @"\Xuat\lan";
                PinChain.CreateFolders(root, folder);
                using (ExportHold hold = ExportHold.Acquire(root, folder))
                {
                    Assert.DoesNotContain(letter + ":", hold.RevitFolder, StringComparison.OrdinalIgnoreCase);
                    hold.CheckBeforeWrite();
                    string path = folder + @"\bang.xlsx";
                    XlsxWriter.Write(path, new[] { new XlsxSheet("S", new IReadOnlyList<string>[] { new[] { "a" } }, 0) });
                    hold.CheckWritten(new[] { path });
                }

                Assert.True(File.Exists(Path.Combine(real, "Documents", "Xuat", "lan", "bang.xlsx")));
            }
            finally
            {
                Run("subst.exe", letter + ": /d");
            }
        }

        [Fact]
        public void AFolderThatOnlyLetsPeopleThrough_IsStillHeld_AndAFolderWithoutAnyRightIsRefused()
        {
            if (!Windows())
            {
                return;
            }

            string root = Folder("goc");
            string folder = Folder("goc", "chiquaduoc");
            string user = "\"" + Environment.UserDomainName + "\\" + Environment.UserName + "\"";
            try
            {
                if (!Run("icacls.exe", "\"" + folder + "\" /deny " + user + ":(RD)"))
                {
                    _output.WriteLine("CHƯA KIỂM: không đặt được quyền.");
                    return;
                }

                if (Record.Exception(() => Directory.GetFiles(folder)) == null)
                {
                    _output.WriteLine("CHƯA KIỂM: tài khoản chạy test vẫn liệt kê được dù đã cấm.");
                    return;
                }

                using (PinChain.Acquire(root, folder, targetIsFile: false))
                {
                    Assert.ThrowsAny<Exception>(() => Directory.Move(folder, folder + "-that"));
                }

                Directory.Move(folder, folder + "-that");
                Directory.Move(folder + "-that", folder);

                Assert.True(Run("icacls.exe", "\"" + folder + "\" /deny " + user + ":(RD,X)"));
                Assert.Throws<PinException>(() => PinChain.Acquire(root, folder, targetIsFile: false));
            }
            finally
            {
                Run("icacls.exe", "\"" + folder + "\" /remove:d " + user);
            }
        }

        [Fact]
        public void TheHeldExportFolder_CannotBeTurnedIntoAJunctionInPlace()
        {
            if (!Windows())
            {
                return;
            }

            string root = Folder("Documents");
            string away = Folder("ngoai");
            string control = Folder("rong");
            if (!NativeTest.TryMakeJunctionInPlace(control, away))
            {
                _output.WriteLine("CHƯA KIỂM: máy này không biến được thư mục rỗng thành junction.");
                return;
            }

            Directory.Delete(control);
            string folder = _temp.Sub("Documents", "lan");
            PinChain.CreateFolders(root, folder);
            using (ExportHold hold = ExportHold.Acquire(root, folder))
            {
                Assert.False(NativeTest.TryMakeJunctionInPlace(folder, away), "thư mục đang giữ bị biến thành junction");
                hold.CheckBeforeWrite();
            }
        }

        // Hai bài dưới tráo tất định. Windows: tay cầm cản ngay việc tráo. Máy không khoá được: tráo được, và bước so vị trí thật là thứ
        // duy nhất còn lại, nên phải từ chối (bỏ bước so thì đỏ ở mọi máy).
        [Fact]
        public void AParentSwappedUnderAPin_IsCaughtByTheRealLocation()
        {
            string root = Folder("goc");
            Write(Path.Combine(Folder("goc", "a"), "f.rfa"));
            string away = Folder("ngoai");
            Write(Path.Combine(away, "f.rfa"), "BIMAT");
            string link = _temp.Sub("lt");
            if (!M0TempFolder.TryDirectoryLink(link, away))
            {
                _output.WriteLine("CHƯA KIỂM: máy này không cho tạo lối tắt.");
                return;
            }

            using (PathPin pin = PathPin.Root(root, checkLink: true))
            using (PathPin folder = pin.Child("a", isFile: false))
            {
                if (!TrySwap(folder.FullPath, link))
                {
                    return;
                }

                Assert.Throws<PinException>(() => folder.Child("f.rfa", isFile: true).Dispose());
            }
        }

        [Fact]
        public void AnExportFolderSwappedBeforeExcelIsCreated_GetsNoContent()
        {
            string root = Folder("Documents");
            string folder = _temp.Sub("Documents", "lan");
            PinChain.CreateFolders(root, folder);
            string away = Folder("ngoai");
            string link = _temp.Sub("lt");
            if (!M0TempFolder.TryDirectoryLink(link, away))
            {
                _output.WriteLine("CHƯA KIỂM: máy này không cho tạo lối tắt.");
                return;
            }

            using (ExportHold.Acquire(root, folder))
            {
                if (!TrySwap(folder, link))
                {
                    return;
                }

                var sheets = new[] { new XlsxSheet("S", new IReadOnlyList<string>[] { new[] { "BIMAT" } }, 0) };
                Assert.ThrowsAny<Exception>(() => XlsxWriter.Write(Path.Combine(folder, "bang.xlsx"), sheets));
                Assert.All(Directory.GetFiles(away), f => Assert.Equal(0, new FileInfo(f).Length));
            }
        }

        /// <summary>false: bị khoá (đúng trên Windows).</summary>
        private bool TrySwap(string folder, string link)
        {
            try
            {
                Directory.Move(folder, folder + "-that");
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Assert.True(RuntimeInformation.IsOSPlatform(OSPlatform.Windows), ex.ToString());
                return false;
            }

            Assert.False(RuntimeInformation.IsOSPlatform(OSPlatform.Windows), "Windows đổi tên được thư mục đang giữ: " + folder);
            Directory.Move(link, folder);
            return true;
        }

        private static bool Run(string program, string arguments)
        {
            var start = new ProcessStartInfo(program, arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            using (Process process = Process.Start(start)!)
            {
                process.StandardOutput.ReadToEnd();
                process.StandardError.ReadToEnd();
                return process.WaitForExit(30000) && process.ExitCode == 0;
            }
        }

        private static class NativeTest
        {
            [DllImport("kernel32.dll", EntryPoint = "CreateHardLinkW", CharSet = CharSet.Unicode, SetLastError = true)]
            public static extern bool CreateHardLink(string newName, string existing, IntPtr security);

            [DllImport("kernel32.dll", EntryPoint = "GetShortPathNameW", CharSet = CharSet.Unicode, SetLastError = true)]
            private static extern uint GetShortPathName(string path, StringBuilder buffer, uint length);

            [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
            private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

            [DllImport("kernel32.dll", SetLastError = true)]
            private static extern bool DeviceIoControl(SafeFileHandle device, uint code, byte[] input, uint inputSize, IntPtr output, uint outputSize, out uint returned, IntPtr overlapped);

            public static string Short(string path)
            {
                var buffer = new StringBuilder(1024);
                uint length = GetShortPathName(path, buffer, (uint)buffer.Capacity);
                return length == 0 || length >= buffer.Capacity ? path : buffer.ToString();
            }

            /// <summary>FSCTL_SET_REPARSE_POINT (mount point): đúng cách một chương trình khác biến thư mục rỗng thành junction.</summary>
            public static bool TryMakeJunctionInPlace(string folder, string target)
            {
                byte[] name = Encoding.Unicode.GetBytes(@"\??\" + target);
                var data = new MemoryStream();
                using (var writer = new BinaryWriter(data))
                {
                    writer.Write(0xA0000003u); // IO_REPARSE_TAG_MOUNT_POINT
                    writer.Write((ushort)(8 + name.Length + 4));
                    writer.Write((ushort)0);
                    writer.Write((ushort)0);
                    writer.Write((ushort)name.Length);
                    writer.Write((ushort)(name.Length + 2));
                    writer.Write((ushort)0);
                    writer.Write(name);
                    writer.Write(0); // hai ký tự kết thúc
                    writer.Flush();
                    byte[] buffer = data.ToArray();
                    using (SafeFileHandle handle = CreateFile(folder, 0x40000000, 7, IntPtr.Zero, 3, 0x02200000, IntPtr.Zero))
                    {
                        return !handle.IsInvalid && DeviceIoControl(handle, 0x000900A4, buffer, (uint)buffer.Length, IntPtr.Zero, 0, out _, IntPtr.Zero);
                    }
                }
            }
        }
    }
}
