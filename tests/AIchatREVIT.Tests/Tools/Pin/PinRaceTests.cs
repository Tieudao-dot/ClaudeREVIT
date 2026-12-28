using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using AIchatREVIT.Tests.Projects;
using AIchatREVIT.Tests.Tools.M0;
using AIchatREVIT.Tests.Tools.M2;
using AIchatREVIT.Tools.Core;
using Xunit;
using Xunit.Abstractions;

namespace AIchatREVIT.Tests.Tools.Pin
{
    /// <summary>
    /// Tráo liên tục file / thư mục thành lối tắt trỏ ra ngoài trong lúc gọi lệnh (Revit giả mở lại theo đường dẫn như thật). Chỉ
    /// dùng lệnh công khai, nên chạy được cả trên mã cũ để đo "trước". Điều kiểm: không bao giờ lọt. Chỉ Windows mới khoá được, nên
    /// ngoài Windows các đường mà Revit mở theo đường dẫn chỉ đo và in, không kiểm (file Excel add-in tự ghi thì kiểm ở mọi nơi).
    /// </summary>
    [Collection(HeavyTests.Name)]
    public sealed class PinRaceTests
    {
        private const int Rounds = 300;
        private const string Secret = "BIMAT";

        private readonly ITestOutputHelper _output;

        public PinRaceTests(ITestOutputHelper output) => _output = output;

        private static bool Windows => RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

        /// <summary>Luồng tráo: đồ thật ↔ lối tắt dựng sẵn bên cạnh. Bị khoá (Windows) thì thử tiếp.</summary>
        private sealed class Swapper : IDisposable
        {
            private readonly Thread _thread;
            private readonly string _path;
            private readonly string _link;
            private readonly bool _directory;
            private volatile bool _stop;
            private int _swaps;

            public Swapper(string path, string link, bool directory)
            {
                _path = path;
                _link = link;
                _directory = directory;
                _thread = new Thread(Run) { IsBackground = true };
                _thread.Start();
            }

            public int Swaps => Volatile.Read(ref _swaps);

            private void Run()
            {
                string aside = _path + ".that";
                var random = new Random(1);
                while (!_stop)
                {
                    if (!Move(_path, aside))
                    {
                        Thread.Sleep(0);
                        continue;
                    }

                    if (Move(_link, _path))
                    {
                        Interlocked.Increment(ref _swaps);
                        Thread.SpinWait(random.Next(1, 4000));
                        Restore(_path, _link);
                    }

                    Restore(aside, _path);
                    Thread.SpinWait(random.Next(1, 20000));
                }
            }

            private void Restore(string from, string to)
            {
                var clock = Stopwatch.StartNew();
                while (!Move(from, to) && clock.Elapsed < TimeSpan.FromSeconds(10))
                {
                    // Lệnh đang chạy có thể vừa tạo lại thư mục ở chỗ này: Windows không đổi tên đè lên thư mục đã có (Linux đè được
                    // thư mục rỗng). Rỗng thì xoá; có file rồi thì thôi trả lại, không đứng chờ.
                    if (_directory && !RemoveIfRecreated(to))
                    {
                        return;
                    }

                    Thread.Sleep(1);
                }
            }

            private static bool RemoveIfRecreated(string path)
            {
                try
                {
                    if (!Directory.Exists(path) || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    {
                        return true;
                    }

                    Directory.Delete(path, recursive: false);
                    return true;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    return false;
                }
            }

            private bool Move(string from, string to)
            {
                try
                {
                    if (_directory)
                    {
                        Directory.Move(from, to);
                    }
                    else
                    {
                        File.Move(from, to);
                    }

                    return true;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    return false;
                }
            }

            public void Dispose()
            {
                _stop = true;
                _thread.Join();
            }
        }

        private void Report(string what, int rounds, int swaps, int leaks, int ok, bool guaranteed)
        {
            _output.WriteLine(what + ": " + rounds + " lần gọi, " + swaps + " lần tráo, " + ok + " lần lệnh thành công, " + leaks + " lần lọt.");
            string? file = Environment.GetEnvironmentVariable("AICHAT_PIN_LOG");
            if (!string.IsNullOrEmpty(file))
            {
                File.AppendAllText(file, what + "\trounds=" + rounds + "\tswaps=" + swaps + "\tok=" + ok + "\tleaks=" + leaks + Environment.NewLine);
            }

            if (swaps == 0)
            {
                _output.WriteLine("CHƯA KIỂM: không tráo được lần nào.");
                return;
            }

            if (guaranteed)
            {
                Assert.Equal(0, leaks);
            }
            else
            {
                _output.WriteLine("CHƯA KIỂM bảo đảm: máy này không khoá được file / thư mục, số trên chỉ để tham khảo.");
            }
        }

        /// <summary>Revit giả chậm 0 đến 2 ms trước khi mở file (thay đổi theo lần, không dựa vào đó để đạt hay hỏng).</summary>
        private static Action Delay(int round) => () => Thread.Sleep(round % 3);

        private void NoLinks() => _output.WriteLine("CHƯA KIỂM: máy này không cho tạo lối tắt.");

        private void LoadRace(bool directory)
        {
            using (var lib = new M5Library())
            using (var outside = new M0TempFolder())
            {
                lib.Add("Furniture/M_Desk.rfa", types: "Trong");
                string secret = Path.Combine(outside.Path, "M_Desk.rfa");
                File.WriteAllText(secret, "format=2024\ncategory=Furniture\nplacement=one_level\ntypes=" + Secret + "\n");
                string folder = Path.Combine(lib.Root, "Furniture");
                string path = directory ? folder : Path.Combine(folder, "M_Desk.rfa");
                string link = Path.Combine(lib.Root, directory ? "lt-dir" : "lt-file");
                if (directory ? !M0TempFolder.TryDirectoryLink(link, outside.Path) : !ProjectSandbox.TryLinkFile(link, secret))
                {
                    NoLinks();
                    return;
                }

                int leaks = 0, ok = 0, swaps;
                using (var swapper = new Swapper(path, link, directory))
                {
                    for (int i = 0; i < Rounds; i++)
                    {
                        using (var h = new ToolHarness())
                        {
                            lib.On(h.Revit);
                            h.Revit.FamilyLibrary.Remember("Metric Library", "Furniture/M_Desk.rfa");
                            h.Revit.BeforeRevitTouchesFile = Delay(i);
                            var result = h.Call(LibraryFamilyTools.LoadFamily, "{\"library\":\"Metric Library\",\"rfa\":\"Furniture/M_Desk.rfa\"}");
                            ok += result.IsError ? 0 : 1;

                            // Lọt: lệnh thành công mà nội dung nạp vào là của file bên ngoài.
                            leaks += !result.IsError && result.Text.Contains(Secret) ? 1 : 0;
                        }
                    }

                    swaps = swapper.Swaps;
                }

                Report(directory ? "nạp family, tráo thư mục" : "nạp family, tráo file", Rounds, swaps, leaks, ok, Windows);
                if (directory)
                {
                    Directory.Delete(link);
                }
            }
        }

        [Fact]
        public void LoadFamily_WhileTheFileIsSwapped_NeverLoadsTheOutsideFile() => LoadRace(directory: false);

        [Fact]
        public void LoadFamily_WhileTheFolderIsSwapped_NeverLoadsTheOutsideFile() => LoadRace(directory: true);

        [Fact]
        public void FindFamilies_WhileAFolderIsSwapped_NeverListsOutsideNames()
        {
            using (var lib = new M5Library())
            using (var outside = new M0TempFolder())
            using (var h = new ToolHarness())
            {
                lib.Add("Furniture/M_Desk.rfa");
                File.WriteAllText(Path.Combine(outside.Path, "M_" + Secret + ".rfa"), "format=2024\n");
                lib.On(h.Revit);
                string link = Path.Combine(lib.Root, "lt-dir");
                if (!M0TempFolder.TryDirectoryLink(link, outside.Path))
                {
                    NoLinks();
                    return;
                }

                int leaks = 0, ok = 0, swaps;
                using (var swapper = new Swapper(Path.Combine(lib.Root, "Furniture"), link, directory: true))
                {
                    for (int i = 0; i < Rounds * 3; i++)
                    {
                        var result = h.Call(LibraryFamilyTools.FindLibraryFamilies, "{\"name_contains\":\"M_\"}");
                        ok += result.IsError ? 0 : 1;
                        leaks += result.Text.Contains(Secret) ? 1 : 0;
                    }

                    swaps = swapper.Swaps;
                }

                Report("tìm family, tráo thư mục", Rounds * 3, swaps, leaks, ok, Windows);
                Directory.Delete(link);
            }
        }

        /// <summary>Gốc thư viện không có "vị trí mong đợi" để so: tráo chính nó đúng lúc mở cũng không được lộ tên bên ngoài.</summary>
        [Fact]
        public void FindFamilies_WhileTheLibraryRootItselfIsSwapped_NeverListsOutsideNames()
        {
            using (var lib = new M5Library())
            using (var outside = new M0TempFolder())
            using (var h = new ToolHarness())
            {
                lib.Add("M_Desk.rfa");
                File.WriteAllText(Path.Combine(outside.Path, "M_" + Secret + ".rfa"), "format=2024\n");
                lib.On(h.Revit);
                string link = lib.Root.TrimEnd('\\', '/') + "-lt";
                if (!M0TempFolder.TryDirectoryLink(link, outside.Path))
                {
                    NoLinks();
                    return;
                }

                int leaks = 0, ok = 0, swaps;
                using (var swapper = new Swapper(lib.Root.TrimEnd('\\', '/'), link, directory: true))
                {
                    for (int i = 0; i < Rounds * 3; i++)
                    {
                        var result = h.Call(LibraryFamilyTools.FindLibraryFamilies, "{\"name_contains\":\"M_\"}");
                        ok += result.IsError ? 0 : 1;
                        leaks += result.Text.Contains(Secret) ? 1 : 0;
                    }

                    swaps = swapper.Swaps;
                }

                Report("tìm family, tráo chính thư mục gốc", Rounds * 3, swaps, leaks, ok, Windows);
                Directory.Delete(link);
            }
        }

        /// <summary>
        /// Kẻ tráo đúng lúc Revit đang làm (đã qua mọi bước kiểm trước): Windows không đổi tên được nên không lọt; nơi không khoá
        /// được thì lệnh phải báo lỗi (nạp family: rollback), không báo thành công.
        /// </summary>
        [Theory]
        [InlineData("family")]
        [InlineData("pdf")]
        public void SwappedExactlyWhileRevitWorks_NeverReportsSuccessWithOutsideContent(string what)
        {
            using (var lib = new M5Library())
            using (var outside = new M0TempFolder())
            using (var h = new ToolHarness())
            {
                string link = outside.Sub("lt");
                string away = outside.Sub("ngoai");
                Directory.CreateDirectory(away);
                if (!M0TempFolder.TryDirectoryLink(link, away))
                {
                    NoLinks();
                    return;
                }

                File.WriteAllText(Path.Combine(away, "M_Desk.rfa"), "format=2024\ncategory=Furniture\nplacement=one_level\ntypes=" + Secret + "\n");
                lib.Add("Furniture/M_Desk.rfa", types: "Trong");
                lib.On(h.Revit);
                h.Revit.FamilyLibrary.Remember("Metric Library", "Furniture/M_Desk.rfa");
                h.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "Level 1");

                bool swapped = false;
                h.Revit.BeforeRevitTouchesFile = () =>
                {
                    string target = what == "family"
                        ? Path.Combine(lib.Root, "Furniture")
                        : Directory.GetDirectories(Path.Combine(h.Revit.ExportBaseFolder, "AIchatREVIT", "Xuat", "Project1")).Single();
                    try
                    {
                        Directory.Move(target, target + ".that");
                        Directory.Move(link, target);
                        swapped = true;
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    {
                    }
                };

                var result = what == "family"
                    ? h.Call(LibraryFamilyTools.LoadFamily, "{\"library\":\"Metric Library\",\"rfa\":\"Furniture/M_Desk.rfa\"}")
                    : h.Call(ExportSheetTools.ExportSheets, "{\"format\":\"pdf\",\"views\":[\"Level 1\"]}");

                int outsideFiles = Directory.GetFiles(away, "*.pdf").Length;
                _output.WriteLine(what + ": tráo được " + swapped + ", lệnh báo lỗi " + result.IsError + ", file xuất lọt ra ngoài " + outsideFiles);
                if (Windows)
                {
                    Assert.False(swapped);
                    Assert.False(result.IsError, result.Text);
                    Assert.Equal(0, outsideFiles);
                }
                else
                {
                    Assert.True(swapped);
                    Assert.True(result.IsError, result.Text);
                    Assert.DoesNotContain(Secret, result.Text, StringComparison.Ordinal);
                    if (what == "family")
                    {
                        Assert.Empty(h.Revit.Committed);
                    }
                }
            }
        }

        private void ExportRace(bool excel)
        {
            using (var outside = new M0TempFolder())
            {
                int leaks = 0, ok = 0, swaps = 0, empty = 0;
                for (int i = 0; i < Rounds; i++)
                {
                    string away = outside.Sub("lan-" + i);
                    Directory.CreateDirectory(away);
                    using (var h = new ToolHarness())
                    {
                        string tool, args;
                        if (excel)
                        {
                            h.Revit.Nc3AddSchedule("Door Schedule", Nc3ScheduleCategory.Doors);
                            tool = ExportScheduleTools.ExportSchedules;
                            args = "{\"all_schedules\":true}";
                        }
                        else
                        {
                            h.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "Level 1");
                            tool = ExportSheetTools.ExportSheets;
                            args = "{\"format\":\"pdf\",\"views\":[\"Level 1\"]}";
                        }

                        string xuat = Path.Combine(h.Revit.ExportBaseFolder, "AIchatREVIT", "Xuat");
                        Directory.CreateDirectory(xuat);
                        string link = Path.Combine(h.Revit.ExportBaseFolder, "lt-dir");
                        if (!M0TempFolder.TryDirectoryLink(link, away))
                        {
                            NoLinks();
                            return;
                        }

                        h.Revit.BeforeRevitTouchesFile = Delay(i);
                        using (var swapper = new Swapper(xuat, link, directory: true))
                        {
                            // Chờ luồng tráo chạy rồi mới gọi.
                            var clock = Stopwatch.StartNew();
                            while (swapper.Swaps == 0 && clock.Elapsed < TimeSpan.FromSeconds(5))
                            {
                                Thread.Sleep(0);
                            }

                            ok += h.Call(tool, args).IsError ? 0 : 1;
                            swaps += swapper.Swaps;
                        }

                        string[] files = Directory.GetFiles(away, "*", SearchOption.AllDirectories);
                        leaks += files.Any(f => new FileInfo(f).Length > 0) ? 1 : 0;
                        empty += files.Length > 0 && files.All(f => new FileInfo(f).Length == 0) ? 1 : 0;
                        if (Directory.Exists(link))
                        {
                            Directory.Delete(link);
                        }
                    }
                }

                _output.WriteLine("file rỗng lọt ra ngoài: " + empty + " lần.");
                Report((excel ? "xuất Excel" : "xuất PDF") + ", tráo thư mục Xuat (rỗng ngoài: " + empty + ")", Rounds, swaps, leaks, ok, Windows || excel);
            }
        }

        [Fact]
        public void ExportPdf_WhileTheExportFolderIsSwapped_NeverWritesOutside() => ExportRace(excel: false);

        [Fact]
        public void ExportExcel_WhileTheExportFolderIsSwapped_NeverWritesContentOutside() => ExportRace(excel: true);
    }
}
