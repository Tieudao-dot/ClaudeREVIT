using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Agent.Processes;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tests.Projects;
using AIchatREVIT.Tests.Tools.M0;
using AIchatREVIT.Tools.Core;
using Xunit;
using Xunit.Abstractions;

namespace AIchatREVIT.Tests.Tools.Pin
{
    /// <summary>
    /// Tiến trình con do add-in chạy (claude, Notepad) không được kế thừa tay cầm giữ file / thư mục: nếu kế thừa, nhả rồi mà
    /// file .rfa / thư mục xuất vẫn bị khoá và file giữ chỗ không tự mất tới khi tiến trình con thoát. Tiến trình con chạy bằng
    /// chính <see cref="SystemProcessLauncher"/> của add-in, TRONG LÚC đang giữ. Máy không phải Windows in "CHƯA KIỂM".
    /// </summary>
    [Collection(HeavyTests.Name)]
    public sealed class PinInheritanceTests : IDisposable
    {
        private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

        private readonly M0TempFolder _temp = new M0TempFolder();
        private readonly TempDirectory _scenarios = new TempDirectory();
        private readonly ITestOutputHelper _output;

        public PinInheritanceTests(ITestOutputHelper output) => _output = output;

        public void Dispose()
        {
            _temp.Dispose();
            _scenarios.Dispose();
        }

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

        // Đối chứng: tay cầm CỐ Ý cho kế thừa thì tiến trình con giữ được file. Không có bài này thì hai bài dưới có thể xanh
        // chỉ vì tiến trình con không kế thừa gì cả.
        [Fact]
        public async Task Control_AnInheritableHandle_StaysLockedByTheChild()
        {
            if (!Windows())
            {
                return;
            }

            string file = Path.Combine(Folder("doi-chung"), "f.rfa");
            File.WriteAllText(file, "x");
            IChildProcess child;
            using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Inheritable))
            {
                child = await StartChildAsync();
            }

            try
            {
                Assert.Throws<IOException>(() => File.Delete(file));
                Assert.False(child.Exited.IsCompleted, "tiến trình con phải còn sống lúc kiểm");
            }
            finally
            {
                await KillAsync(child);
            }
        }

        [Fact]
        public async Task PinnedFamilyFile_IsFreeAtOnce_WhileAChildStartedDuringTheHoldIsAlive()
        {
            if (!Windows())
            {
                return;
            }

            string root = Folder("thu-vien");
            string folder = Folder("thu-vien", "cua");
            string file = Path.Combine(folder, "f.rfa");
            File.WriteAllText(file, "x");
            IChildProcess? child = null;
            try
            {
                using (PinChain.Acquire(root, file, targetIsFile: true))
                {
                    child = await StartChildAsync();
                }

                File.WriteAllText(file, "ghi lại");
                string renamed = Path.Combine(folder, "g.rfa");
                File.Move(file, renamed);
                File.Delete(renamed);
                Directory.Move(folder, folder + "-moi");
                Directory.Delete(folder + "-moi");
                Directory.Delete(root);
                Assert.False(child.Exited.IsCompleted, "tiến trình con phải còn sống lúc kiểm");
            }
            finally
            {
                if (child != null)
                {
                    await KillAsync(child);
                }
            }
        }

        [Fact]
        public async Task ExportFolderAndKeeper_AreGoneAtOnce_WhileAChildStartedDuringTheHoldIsAlive()
        {
            if (!Windows())
            {
                return;
            }

            string root = Folder("xuat");
            string folder = Path.Combine(root, "lan");
            PinChain.CreateFolders(root, folder);
            string file = Path.Combine(folder, "bang.xlsx");
            IChildProcess? child = null;
            try
            {
                using (ExportHold.Acquire(root, folder))
                using (FileStream written = ExportHold.CreateNewFile(file, FileMode.CreateNew))
                {
                    Assert.Contains(Directory.GetFiles(folder), f => PathPin.IsKeeperName(Path.GetFileName(f)));
                    child = await StartChildAsync();
                }

                // File giữ chỗ tự mất ngay khi nhả.
                Assert.Equal(new[] { "bang.xlsx" }, Directory.GetFileSystemEntries(folder).Select(Path.GetFileName).ToArray());
                File.Delete(file);
                Directory.Move(folder, folder + "-moi");
                Directory.Delete(folder + "-moi");
                Directory.Delete(root);
                Assert.False(child.Exited.IsCompleted, "tiến trình con phải còn sống lúc kiểm");
            }
            finally
            {
                if (child != null)
                {
                    await KillAsync(child);
                }
            }
        }

        /// <summary>Chạy claude giả bằng bộ chạy thật của add-in (ống stdin / stdout / stderr), chờ nó báo đã chạy rồi để nó ngủ.</summary>
        private async Task<IChildProcess> StartChildAsync()
        {
            string scenario = Path.Combine(_scenarios.Path, "ngu-" + Guid.NewGuid().ToString("N") + ".txt");
            File.WriteAllText(scenario, "@say san-sang\n@sleep 120000\n", new UTF8Encoding(false));
            ClaudeProgram program = RealProcessTests.FakeClaude(scenario);
            var spec = new ProcessStartSpec(program.FileName, program.With(Array.Empty<string>())) { KillTreeOnClose = true };

            IChildProcess child = new SystemProcessLauncher().Start(spec);
            bool ready = false;
            try
            {
                Task<string?> line = new StreamReader(child.StandardOutput!, new UTF8Encoding(false)).ReadLineAsync();
                Assert.True(line == await Task.WhenAny(line, Task.Delay(Limit)), "tiến trình con không báo đã chạy");
                Assert.Contains("san-sang", await line);
                ready = true;
                return child;
            }
            finally
            {
                if (!ready)
                {
                    await KillAsync(child);
                }
            }
        }

        private static async Task KillAsync(IChildProcess child)
        {
            try
            {
                child.KillTree();
                await Task.WhenAny(child.Exited, Task.Delay(Limit));
            }
            finally
            {
                child.Dispose();
            }
        }
    }
}
