using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Projects
{
    /// <summary>File OLE giả chỉ có luồng BasicFileInfo, như cách file Revit ghi (chữ UTF-16LE). Không phải file Revit thật.</summary>
    internal static class TestRevitFiles
    {
        public static byte[] File(string format, string worksharing = "Not enabled", string central = "", int padding = 0, bool odd = false)
        {
            string text = "Worksharing: " + worksharing + "\r\nUsername: \r\nCentral Model Path: " + central + "\r\nFormat: " + format + "\r\nBuild: 2024\r\n";
            var body = new List<byte> { 4, 0, 0, 0 };
            if (odd)
            {
                body.Add(7);
            }

            body.AddRange(Encoding.Unicode.GetBytes(text));
            body.AddRange(new byte[padding]);
            return Ole("BasicFileInfo", body.ToArray());
        }

        /// <summary>Compound file v3 (sector 512): [FAT][directory][miniFAT][dữ liệu…]. Luồng dưới 4096 byte nằm trong dòng mini.</summary>
        public static byte[] Ole(string name, byte[] stream)
        {
            const int Sector = 512;
            bool mini = stream.Length < 4096;
            int dataSectors = (stream.Length + Sector - 1) / Sector;
            int total = 3 + dataSectors;
            var file = new byte[Sector * (total + 1)];
            new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1 }.CopyTo(file, 0);
            Put16(file, 0x18, 0x3E);
            Put16(file, 0x1A, 3);
            Put16(file, 0x1C, 0xFFFE);
            Put16(file, 0x1E, 9);
            Put16(file, 0x20, 6);
            Put32(file, 0x2C, 1);
            Put32(file, 0x30, 1);
            Put32(file, 0x38, 4096);
            Put32(file, 0x3C, mini ? 2u : 0xFFFFFFFE);
            Put32(file, 0x40, mini ? 1u : 0u);
            Put32(file, 0x44, 0xFFFFFFFE);
            for (int i = 0; i < 109; i++)
            {
                Put32(file, 0x4C + (i * 4), i == 0 ? 0u : 0xFFFFFFFF);
            }

            int At(int sector) => (sector + 1) * Sector;
            for (int i = 0; i < 128; i++)
            {
                Put32(file, At(0) + (i * 4), 0xFFFFFFFF);
            }

            Put32(file, At(0), 0xFFFFFFFD);
            Put32(file, At(0) + 4, 0xFFFFFFFE);
            Put32(file, At(0) + 8, 0xFFFFFFFE);
            for (int i = 0; i < dataSectors; i++)
            {
                Put32(file, At(0) + ((3 + i) * 4), i == dataSectors - 1 ? 0xFFFFFFFE : (uint)(4 + i));
            }

            Entry(file, At(1), "Root Entry", 5, mini ? 3u : 0xFFFFFFFE, mini ? (uint)(dataSectors * Sector) : 0u);
            Entry(file, At(1) + 128, name, 2, mini ? 0u : 3u, (uint)stream.Length);
            if (mini)
            {
                int miniSectors = (stream.Length + 63) / 64;
                for (int i = 0; i < 128; i++)
                {
                    Put32(file, At(2) + (i * 4), i < miniSectors - 1 ? (uint)(i + 1) : i == miniSectors - 1 ? 0xFFFFFFFE : 0xFFFFFFFF);
                }
            }

            stream.CopyTo(file, At(3));
            return file;
        }

        private static void Entry(byte[] file, int at, string name, byte type, uint start, uint size)
        {
            byte[] bytes = Encoding.Unicode.GetBytes(name);
            bytes.CopyTo(file, at);
            Put16(file, at + 64, (ushort)(bytes.Length + 2));
            file[at + 66] = type;
            Put32(file, at + 116, start);
            Put32(file, at + 120, size);
        }

        private static void Put16(byte[] b, int at, ushort value)
        {
            b[at] = (byte)value;
            b[at + 1] = (byte)(value >> 8);
        }

        private static void Put32(byte[] b, int at, uint value)
        {
            for (int i = 0; i < 4; i++)
            {
                b[at + i] = (byte)(value >> (8 * i));
            }
        }
    }

    /// <summary>
    /// Revit giả cho việc mở ngầm: có "luồng chính" riêng (hàng đợi thật <see cref="MainThreadDispatcher{TContext}"/>), ghi lại
    /// mọi lời gọi, và phát sự kiện tài liệu khi mở / đóng cho các chỗ nghe.
    /// </summary>
    internal sealed class FakeBackgroundRevit : IBackgroundRevit, IRevitFileHost, IMainThreadSignal, IDisposable
    {
        private readonly MainThreadDispatcher<IBackgroundRevit> _dispatcher;
        private readonly AutoResetEvent _raised = new AutoResetEvent(false);
        private readonly Thread _main;
        private volatile bool _stopped;

        public FakeBackgroundRevit(int year = 2024, TimeSpan? busy = null, TimeSpan? open = null)
        {
            RunningYear = year;
            _dispatcher = new MainThreadDispatcher<IBackgroundRevit>(this, busy ?? TimeSpan.FromSeconds(20), open ?? TimeSpan.FromSeconds(20));
            _main = new Thread(() =>
            {
                while (!_stopped)
                {
                    _raised.WaitOne(20);
                    if (Idle)
                    {
                        _dispatcher.Drain(this);
                    }
                }
            })
            { IsBackground = true };
            _main.Start();
        }

        public int RunningYear { get; }

        /// <summary>False: Revit đang bận, không nhận việc.</summary>
        public volatile bool Idle = true;

        public List<string> Calls { get; } = new List<string>();

        public List<string> OpenedPaths { get; } = new List<string>();

        public List<byte[]> OpenedBytes { get; } = new List<byte[]>();

        /// <summary>Sự kiện phát ra khi đang mở: true là chỗ nghe đã bỏ qua được (thấy đang mở ngầm).</summary>
        public List<bool> EventsSeenAsBackground { get; } = new List<bool>();

        public Func<string, RevitFileInfo> OnInspect { get; set; } = _ => new RevitFileInfo(true, 2024, false, false, false);

        public Func<IReadOnlyList<string>> OnUnloadLinks { get; set; } = () => new string[0];

        public Action? OnOpen { get; set; }

        public Func<RevitModelFacts> OnExtract { get; set; } = Sample;

        public Func<bool> OnClose { get; set; } = () => true;

        public bool OriginalIsOpen { get; set; }

        public void Raise() => _raised.Set();

        public Task<RevitReadOutcome> ReadAsync(RevitReadRequest request, CancellationToken cancellation) =>
            _dispatcher.InvokeAsync(request.Execute, cancellation);

        public bool IsOpenInRevit(string originalPath) => OriginalIsOpen;

        public RevitFileInfo Inspect(string path)
        {
            Calls.Add("inspect");
            return OnInspect(path);
        }

        public IReadOnlyList<string> UnloadLinks(string tempPath)
        {
            Calls.Add("unload");
            return OnUnloadLinks();
        }

        public IBackgroundRevitDocument Open(string tempPath, bool workshared)
        {
            Calls.Add("open" + (workshared ? " detached" : string.Empty));
            OpenedPaths.Add(tempPath);
            OpenedBytes.Add(System.IO.File.ReadAllBytes(tempPath));
            EventsSeenAsBackground.Add(BackgroundDocumentScope.Active); // như DocumentOpened
            OnOpen?.Invoke();
            return new Document(this);
        }

        public static RevitModelFacts Sample()
        {
            var facts = new RevitModelFacts { ProjectName = "Nhà mẫu", ProjectNumber = "DA-01" };
            facts.ViewTemplates.Add(new ViewFact("MB kết cấu 1-100", "FloorPlan", 100));
            facts.Views.Add(new ViewFact("MB Tầng 1", "FloorPlan", 100));
            facts.Views.Add(new ViewFact("MB Tầng 2", "FloorPlan", 100));
            facts.TextStyles.Add(new StyleFact("Ghi chú 2.5", "Arial", 2.5));
            facts.DimensionStyles.Add(new StyleFact("KT 2.0", "Arial", 2));
            facts.TitleBlocks.Add(new TitleBlockFact("Khung A1", "A1", new[] { "Tên bản vẽ", "Tỷ lệ" }));
            facts.Sheets.Add(new SheetFact("KC-01", "Mặt bằng móng", "Khung A1: A1", "2 Sửa lần 2"));
            facts.Sheets.Add(new SheetFact("KC-02", "Mặt bằng tầng 1", "Khung A1: A1", string.Empty));
            facts.Levels.Add(new LevelFact("Tầng 2", 3600));
            facts.Levels.Add(new LevelFact("Tầng 1", 0));
            facts.Grids.AddRange(new[] { "1", "2", "A" });
            facts.Categories.Add(new CategoryFact("wall", "tường", 24, new[] { "Basic Wall: Tường 220" }));
            facts.Schedules.Add(new ScheduleFact("Thống kê cửa", "Doors", new[] { "Mã", "Rộng", "Cao" }));
            return facts;
        }

        public void Dispose()
        {
            _stopped = true;
            _raised.Set();
            _main.Join(5000);
            _dispatcher.Shutdown();
        }

        private sealed class Document : IBackgroundRevitDocument
        {
            private readonly FakeBackgroundRevit _revit;

            public Document(FakeBackgroundRevit revit)
            {
                _revit = revit;
            }

            public RevitModelFacts Extract()
            {
                _revit.Calls.Add("extract");
                return _revit.OnExtract();
            }

            public bool CloseWithoutSaving()
            {
                _revit.Calls.Add("close");
                _revit.EventsSeenAsBackground.Add(BackgroundDocumentScope.Active); // như DocumentClosing / DocumentClosed
                return _revit.OnClose();
            }
        }
    }
}
