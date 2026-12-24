using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using AIchatREVIT.Tests.Projects;
using AIchatREVIT.Tests.Tools.M0;
using AIchatREVIT.Tools.Core;
using Xunit;
using Xunit.Abstractions;

namespace AIchatREVIT.Tests.Tools.Pin
{
    /// <summary>
    /// Giữ file / thư mục trong lúc Revit làm (<c>Files/PathPin.cs</c>). Các bài "khoá" chỉ kiểm được trên Windows; máy khác in
    /// "CHƯA KIỂM".
    /// </summary>
    [Collection(HeavyTests.Name)]
    public sealed class PathPinTests : IDisposable
    {
        private readonly M0TempFolder _temp = new M0TempFolder();
        private readonly ITestOutputHelper _output;

        public PathPinTests(ITestOutputHelper output) => _output = output;

        public void Dispose() => _temp.Dispose();

        private bool Windows()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                return true;
            }

            _output.WriteLine("CHƯA KIỂM: chỉ Windows mới khoá được.");
            return false;
        }

        private string Make(string relative, string text = "x")
        {
            string path = _temp.Sub(relative.Split('/'));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text);
            return path;
        }

        private static void Refused(Action action)
        {
            Exception ex = Assert.ThrowsAny<Exception>(action);
            Assert.True(ex is IOException || ex is UnauthorizedAccessException, ex.ToString());
        }

        private static void ReadBack(string path, FileShare share)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, share))
            using (var reader = new StreamReader(stream))
            {
                Assert.Equal("x", reader.ReadToEnd());
            }
        }

        [Fact]
        public void WhileAFileIsHeld_ItCanBeReadAgain_ButNotWrittenRenamedDeletedOrReplaced()
        {
            if (!Windows())
            {
                return;
            }

            string root = _temp.Sub("goc");
            string file = Make("goc/a/b/family.rfa");
            string other = Make("goc/khac.rfa", "y");
            using (PinChain.Acquire(root, file, targetIsFile: true))
            {
                // Revit cùng tiến trình mở lại để đọc trong lúc add-in giữ: phải được, cả hai kiểu chia sẻ.
                ReadBack(file, FileShare.Read);
                ReadBack(file, FileShare.ReadWrite | FileShare.Delete);

                Refused(() => File.WriteAllText(file, "z"));
                Refused(() => File.Delete(file));
                Refused(() => File.Move(file, file + ".that"));
                Refused(() => File.Replace(other, file, null));
                Refused(() => Directory.Move(_temp.Sub("goc", "a", "b"), _temp.Sub("goc", "a", "c")));
                Refused(() => Directory.Move(_temp.Sub("goc", "a"), _temp.Sub("goc", "c")));
                Refused(() => Directory.Move(root, root + "-that"));
                Refused(() => Directory.Delete(_temp.Sub("goc", "a"), true));
                ReadBack(file, FileShare.Read);
            }

            // Nhả thì làm được.
            File.WriteAllText(file, "z");
            File.Move(file, file + ".that");
            File.Move(file + ".that", file);
            File.Delete(file);
            Directory.Move(_temp.Sub("goc", "a"), _temp.Sub("goc", "c"));
            Directory.Move(root, root + "-that");
        }

        [Fact]
        public void WhileAFolderIsHeld_FilesCanBeMadeInIt_ButItCannotBeMovedOrDeleted()
        {
            if (!Windows())
            {
                return;
            }

            string root = _temp.Sub("Documents");
            string folder = _temp.Sub("Documents", "a", "lan");
            PinChain.CreateFolders(root, folder);
            using (ExportHold.Acquire(root, folder))
            {
                string made = Path.Combine(folder, "moi.tmp");
                File.WriteAllText(made, "x");
                File.Move(made, Path.Combine(folder, "moi.pdf"));
                File.Delete(Path.Combine(folder, "moi.pdf"));
                Assert.Single(Directory.GetFiles(folder)); // file giữ chỗ: thư mục không bao giờ rỗng
                Refused(() => File.Delete(Directory.GetFiles(folder)[0]));
                Refused(() => Directory.Move(folder, folder + "-that"));
                Refused(() => Directory.Move(_temp.Sub("Documents", "a"), _temp.Sub("Documents", "b")));
            }

            Assert.Empty(Directory.GetFileSystemEntries(folder));
            Directory.Move(folder, folder + "-that");
        }

        [Fact]
        public void AFileSomeoneIsWriting_IsNotHeld_AndTheReasonIsSaid()
        {
            if (!Windows())
            {
                return;
            }

            string file = Make("goc/f.rfa");
            using (new FileStream(file, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
            {
                PinException ex = Assert.Throws<PinException>(() => PinChain.Acquire(_temp.Sub("goc"), file, targetIsFile: true));
                Assert.Contains("cannot be held", ex.Message, StringComparison.Ordinal);
            }
        }

        [Fact]
        public void ReadOnlyFiles_AndLongPaths_CanStillBeHeld()
        {
            string root = _temp.Sub("goc");
            string deep = "goc/" + string.Join("/", Enumerable.Range(0, 4).Select(i => new string((char)('a' + i), 40))) + "/họ cửa.rfa";
            string file;
            try
            {
                file = Make(deep);
            }
            catch (IOException)
            {
                _output.WriteLine("CHƯA KIỂM: máy này không tạo được đường dẫn dài.");
                return;
            }

            File.SetAttributes(file, FileAttributes.ReadOnly);
            try
            {
                using (PinChain chain = PinChain.Acquire(root, file, targetIsFile: true))
                {
                    Assert.True(chain.Unchanged());
                    Assert.Equal(Path.GetFullPath(file), chain.PathForRevit); // TEMP kiểu RUNNER~1 được đổi sang tên dài
                }
            }
            finally
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }
        }

        /// <summary>
        /// .NET Framework 4.8 trên CI: tên ngắn của gốc (đã có) được đổi thành tên dài, của đích chưa có thì không, nên đích bị coi
        /// là nằm ngoài gốc. Ở đây truyền sẵn hai cách viết: hàm "GetFullPath" giả chỉ đổi tên khi cả đường dẫn đã có.
        /// </summary>
        [Fact]
        public void ATargetNotThereYet_IsWrittenTheSameWayAsItsRoot()
        {
            string shortRoot = _temp.Sub("THUMUC~1");
            string longRoot = _temp.Sub("Thu muc dai");
            bool Exists(string p) => p == shortRoot || p == longRoot;
            string Full(string p) => Exists(p) ? longRoot : p;
            string target = Path.Combine(shortRoot, "Xuat", "lan");

            string root = PinChain.Normalize(shortRoot, Exists, Full);
            Assert.False(SafePaths.IsInside(root, Full(target))); // cách cũ
            string full = PinChain.Normalize(target, Exists, Full);
            Assert.Equal(Path.Combine(longRoot, "Xuat", "lan"), full);
            Assert.True(SafePaths.IsInside(root, full));

            // Nằm ngoài vẫn là ngoài; không chặng nào có thật thì giữ nguyên.
            Assert.False(SafePaths.IsInside(root, PinChain.Normalize(_temp.Sub("khac", "a"), Exists, Full)));
            Assert.Equal(target, PinChain.Normalize(target, _ => false, p => p));
        }

        [Fact]
        public void LinksAndOutsidePaths_AreRefused()
        {
            string root = _temp.Sub("goc");
            string inside = Make("goc/a/f.rfa");
            string outside = Make("ngoai/f.rfa");
            Assert.Throws<PinException>(() => PinChain.Acquire(root, outside, targetIsFile: true));
            Assert.Throws<PinException>(() => PinChain.Acquire(root, _temp.Sub("goc", "khong-co.rfa"), targetIsFile: true));

            string dirLink = _temp.Sub("goc", "lt");
            if (M0TempFolder.TryDirectoryLink(dirLink, _temp.Sub("ngoai")))
            {
                Assert.Throws<PinException>(() => PinChain.Acquire(root, Path.Combine(dirLink, "f.rfa"), targetIsFile: true));
                Directory.Delete(dirLink);
            }

            string fileLink = _temp.Sub("goc", "lt.rfa");
            if (ProjectSandbox.TryLinkFile(fileLink, inside))
            {
                Assert.Throws<PinException>(() => PinChain.Acquire(root, fileLink, targetIsFile: true));
            }
        }

        [Fact]
        public void ALinkAboveTheRoot_GivesRevitTheRealLocation()
        {
            Make("that/goc/f.rfa");
            string alias = _temp.Sub("qua-loi-tat");
            if (!M0TempFolder.TryDirectoryLink(alias, _temp.Sub("that")))
            {
                _output.WriteLine("CHƯA KIỂM: máy này không cho tạo lối tắt.");
                return;
            }

            string root = Path.Combine(alias, "goc");
            using (PinChain chain = PinChain.Acquire(root, Path.Combine(root, "f.rfa"), targetIsFile: true))
            {
                Assert.DoesNotContain("qua-loi-tat", chain.PathForRevit, StringComparison.Ordinal);
                Assert.EndsWith("f.rfa", chain.PathForRevit, StringComparison.Ordinal);
            }

            Directory.Delete(alias);
        }

        [Fact]
        public void Excel_IsNeverCreatedThroughALinkPlantedAtItsName()
        {
            string target = _temp.Sub("ngoai", "nan-nhan.xlsx");
            Directory.CreateDirectory(_temp.Sub("ngoai"));
            Directory.CreateDirectory(_temp.Sub("trong"));
            string path = _temp.Sub("trong", "bang.xlsx");
            if (!ProjectSandbox.TryLinkFile(path, target))
            {
                _output.WriteLine("CHƯA KIỂM: máy này không cho tạo lối tắt file.");
                return;
            }

            var sheets = new[] { new XlsxSheet("S", new IReadOnlyList<string>[] { new[] { "a" } }, 0) };
            Assert.ThrowsAny<IOException>(() => XlsxWriter.Write(path, sheets));
            Assert.False(File.Exists(target));
        }

        /// <summary>Lần giữ nhả ở luồng khác (vd sau <c>await</c>): luồng đã giữ không được dùng lại lần giữ đã nhả đó.</summary>
        [Fact]
        public void AHoldReleasedOnAnotherThread_IsNotUsedByTheNextExcel()
        {
            string root = _temp.Sub("Documents");
            string folder = _temp.Sub("Documents", "lan");
            PinChain.CreateFolders(root, folder);
            ExportHold hold = ExportHold.Acquire(root, folder);
            var other = new Thread(hold.Dispose);
            other.Start();
            other.Join();

            string path = Path.Combine(folder, "bang.xlsx");
            XlsxWriter.Write(path, new[] { new XlsxSheet("S", new IReadOnlyList<string>[] { new[] { "a" } }, 0) });
            Assert.True(new FileInfo(path).Length > 0);
        }

        [Fact]
        public void ALinkPlantedInTheExportFolder_StopsBeforeRevitWrites()
        {
            string root = _temp.Sub("Documents");
            string folder = _temp.Sub("Documents", "lan");
            PinChain.CreateFolders(root, folder);
            string victim = Make("ngoai/nan-nhan.pdf", "cu");
            using (ExportHold hold = ExportHold.Acquire(root, folder))
            {
                hold.CheckBeforeWrite();
                if (!ProjectSandbox.TryLinkFile(Path.Combine(folder, "Project.pdf"), victim))
                {
                    _output.WriteLine("CHƯA KIỂM: máy này không cho tạo lối tắt file.");
                    return;
                }

                Assert.Throws<ToolException>(() => hold.CheckBeforeWrite());
                Assert.Throws<ToolException>(() => hold.CheckWritten(new[] { Path.Combine(folder, "Project.pdf") }));
            }

            File.Delete(Path.Combine(folder, "Project.pdf"));
        }

        [Fact]
        public void WhenRevitFailsWhileTheAddInHolds_TheErrorSaysSo()
        {
            using (var h = new ToolHarness())
            {
                h.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "Level 1");
                h.Revit.FailAtWrite = 1;
                string error = h.Fail(ExportSheetTools.ExportSheets, "{\"format\":\"pdf\",\"views\":[\"Level 1\"]}");
                Assert.Contains("locked against renaming and deleting", error, StringComparison.Ordinal);
            }

            using (var lib = new M5Library())
            using (var h = new ToolHarness())
            {
                string file = lib.Add("Furniture/M_Desk.rfa");
                lib.On(h.Revit);
                h.Revit.FamilyLibrary.Remember("Metric Library", "Furniture/M_Desk.rfa");
                h.Revit.BeforeRevitTouchesFile = () => throw new IOException("sharing violation");
                string error = h.Fail(LibraryFamilyTools.LoadFamily, "{\"library\":\"Metric Library\",\"rfa\":\"Furniture/M_Desk.rfa\"}");
                Assert.Contains("sharing violation", error, StringComparison.Ordinal);
                Assert.Contains("open for reading only", error, StringComparison.Ordinal);
                Assert.Contains("Nothing was loaded", error, StringComparison.Ordinal);
                Assert.Empty(h.Revit.M5LoadedFiles);

                // Nhả hết sau lỗi.
                File.Delete(file);
            }
        }
    }
}
