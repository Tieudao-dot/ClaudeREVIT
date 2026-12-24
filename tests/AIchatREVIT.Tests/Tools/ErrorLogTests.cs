using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Diagnostics;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Projects;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tests.Projects;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>Lỗi S12: lỗi bất ngờ phải để lại dấu (loại lỗi, stack) trong <c>logs\errors.log</c>, mà không để lại dữ liệu của khách.</summary>
    public sealed class ErrorLogTests : IDisposable
    {
        private const string Secret = "Không đọc được C:\\Users\\Nguyen Van A\\Documents\\Nha_khach_Binh.rvt của a.nguyen" + "@" + "example.com, tường \"Phòng bà Lan\"";

        private static readonly string[] Forbidden = { "Nguyen Van A", "Nha_khach_Binh", "example.com", "Phòng bà Lan", "Không đọc được", "C:\\", "/home/", "bi-mat-tham-so" };

        private const string Walls = "{\"level\":\"Level 1\",\"segments\":[{\"start\":[0,0],\"end\":[4000,0]}]}";

        private readonly TempDirectory _temp = new TempDirectory();
        private readonly FakeMainThread _main = new FakeMainThread();
        private readonly FakeRevit _revit;
        private readonly MainThreadDispatcher<IRevitBackend> _dispatcher;
        private readonly ErrorLogFile _errors;
        private readonly RecordingCommandLog _commands = new RecordingCommandLog();
        private readonly CommandLogFanOut _log;
        private readonly ToolService _service;

        public ErrorLogTests()
        {
            _revit = new FakeRevit { MainThread = _main.Thread };
            _dispatcher = new MainThreadDispatcher<IRevitBackend>(_main, TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(20));
            _main.OnRaise = () => _dispatcher.Drain(_revit);
            _errors = new ErrorLogFile(_temp.Path, () => "26.12.7", () => "2024");
            _log = new CommandLogFanOut(_commands, _errors);
            _service = new ToolService(_dispatcher, new ConfirmDestructiveGate(new FakeConfirmation()), log: _log);
        }

        public void Dispose()
        {
            _dispatcher.Shutdown();
            _main.Dispose();
            _temp.Dispose();
        }

        private McpToolResult Call(string tool, string json) =>
            _service.CallToolAsync(tool, JsonParser.Parse(json), CancellationToken.None).GetAwaiter().GetResult();

        private string Text() => File.Exists(_errors.CurrentPath) ? File.ReadAllText(_errors.CurrentPath) : string.Empty;

        private static int Count(string text, string what) => (text.Length - text.Replace(what, string.Empty).Length) / what.Length;

        private static int Records(string text) => Count(text, " | add-in 26.12.7");

        private static void AssertClean(string text)
        {
            foreach (string word in Forbidden)
            {
                Assert.DoesNotContain(word, text, StringComparison.OrdinalIgnoreCase);
            }
        }

        /// <summary>Giống <c>Autodesk.Revit.Exceptions.ArgumentNullException</c>: không kế thừa <see cref="ArgumentException"/> của .NET.</summary>
        private sealed class FakeAutodeskArgumentNullException : Exception
        {
            public FakeAutodeskArgumentNullException(string message, string paramName)
                : base(message)
            {
                ParamName = paramName;
            }

            public string ParamName { get; }
        }

        [Fact]
        public void WriteCommand_RecordsTypeParamNameAndThrowSite_Once_WithoutCustomerData()
        {
            _revit.UnexpectedError = new FakeAutodeskArgumentNullException(Secret, "curveArray");
            _revit.FailAtWrite = 1;

            McpToolResult result = Call("create_walls", "{\"level\":\"Level 1\",\"segments\":[{\"start\":[0,0],\"end\":[4000,0]}],\"bi-mat-tham-so\":1}");
            Assert.True(result.IsError); // tham số lạ: lỗi đã lường trước, không ghi
            Assert.Equal(string.Empty, Text());

            Assert.True(Call("create_walls", Walls).IsError);

            string text = Text();
            Assert.Equal(1, Records(text));
            Assert.Contains("| create_walls | add-in 26.12.7 | Revit 2024", text);
            Assert.Contains("FakeAutodeskArgumentNullException", text);
            Assert.Contains("HResult 0x", text);
            Assert.Contains("param curveArray", text);
            Assert.Contains("FakeRevit.RevitNativeThrows(", text); // chỗ ném còn trong stack
            Assert.Contains("IL 0x", text);
            AssertClean(text);
        }

        [Fact]
        public void ReadCommand_IsRecordedOnce()
        {
            _revit.UnexpectedReadCall = "GetLevels";
            _revit.UnexpectedReadError = new InvalidOperationException(Secret);

            Assert.True(Call("list_levels", "{}").IsError);

            string text = Text();
            Assert.Equal(1, Records(text));
            Assert.Contains("| list_levels |", text);
            Assert.Contains("System.InvalidOperationException", text);
            Assert.Contains("FakeRevit.RevitNativeThrows(", text);
            AssertClean(text);
        }

        [Fact]
        public void RunSteps_InnerStepError_IsRecordedOnce_WithTheWholeChain()
        {
            _revit.UnexpectedError = new AggregateException(Secret, new IOException(Secret), new ArgumentException(Secret, "level"));
            _revit.FailAtWrite = 1;

            McpToolResult result = Call("run_steps", "{\"steps\":[{\"tool\":\"create_walls\",\"args\":" + Walls + "},"
                + "{\"tool\":\"create_walls\",\"args\":" + Walls + "}]}");

            Assert.True(result.IsError);
            string text = Text();
            Assert.Equal(1, Records(text));
            Assert.Contains("| run_steps |", text);
            Assert.Contains("System.AggregateException", text);
            Assert.Contains("System.IO.IOException", text);
            Assert.Contains("param level", text);
            Assert.Contains("FakeRevit.RevitNativeThrows(", text);
            AssertClean(text);
        }

        /// <summary>
        /// Dạng của lỗi S2: lỗi Revit được bọc trong <see cref="ToolException"/> mang câu báo riêng (<c>RevitWriter.Lv1L1.cs</c>).
        /// Điểm này theo nhật ký chẩn đoán song song <c>ErrorJournal.cs</c> (nhánh rvt/fb-dung-thu-12-loi @ 67bb8c0).
        /// </summary>
        [Fact]
        public void RevitErrorWrappedInToolException_IsRecorded()
        {
            _revit.UnexpectedError = new ToolException("Revit did not accept these layers: " + Secret, new FakeAutodeskArgumentNullException(Secret, "srcStructure"));
            _revit.FailAtWrite = 1;

            Assert.True(Call("create_walls", Walls).IsError);

            string text = Text();
            Assert.Equal(1, Records(text));
            Assert.Contains("error 2 (inner of 1)", text);
            Assert.Contains("FakeAutodeskArgumentNullException", text);
            Assert.Contains("param srcStructure", text);
            AssertClean(text);
        }

        [Fact]
        public void ExpectedErrors_AreNotRecorded()
        {
            Assert.True(Call("create_walls", "{\"level\":\"Không có\",\"segments\":[{\"start\":[0,0],\"end\":[4000,0]}]}").IsError);
            _revit.FailAtWrite = 1; // ToolException từ "Revit"
            Assert.True(Call("create_walls", Walls).IsError);
            Assert.Equal(string.Empty, Text());
        }

        [Fact]
        public void ErrorAfterTheCallerGaveUp_IsStillRecordedOnce()
        {
            using var release = new ManualResetEventSlim();
            using var cancel = new CancellationTokenSource();
            var gate = new BlockingGate(release, cancel);
            var service = new ToolService(_dispatcher, gate, log: _log);
            _revit.UnexpectedError = new InvalidOperationException(Secret);
            _revit.FailAtWrite = 1;

            McpToolResult result = service.CallToolAsync("create_walls", JsonParser.Parse(Walls), cancel.Token).GetAwaiter().GetResult();
            Assert.True(result.IsError);
            release.Set();
            _main.RunAndWait(() => { });

            Assert.Equal(1, Records(Text()));
        }

        private sealed class BlockingGate : ISafetyGate
        {
            private readonly ManualResetEventSlim _release;
            private readonly CancellationTokenSource _cancel;

            public BlockingGate(ManualResetEventSlim release, CancellationTokenSource cancel)
            {
                _release = release;
                _cancel = cancel;
            }

            public SafetyDecision Review(WriteIntent intent)
            {
                _cancel.Cancel(); // bên chờ bỏ cuộc khi lệnh đã chạy trong Revit
                _release.Wait(TimeSpan.FromSeconds(20));
                return SafetyDecision.Allow;
            }
        }

        [Fact]
        public void OtherToolProviders_AreRecordedToo()
        {
            var tools = new CommandLoggedTools(new Throwing(), _log);
            Assert.ThrowsAny<Exception>(() => tools.CallToolAsync("read_skill", JsonValue.NewObject(), CancellationToken.None).GetAwaiter().GetResult());
            string text = Text();
            Assert.Equal(1, Records(text));
            Assert.Contains("| read_skill |", text);
            Assert.Contains("Throwing.Boom(", text);
            AssertClean(text);
        }

        private sealed class Throwing : IMcpToolProvider
        {
            public IReadOnlyList<McpToolDefinition> ListTools() => new McpToolDefinition[0];

            public async Task<McpToolResult> CallToolAsync(string name, JsonValue arguments, CancellationToken cancellation)
            {
                await Task.Yield();
                Boom();
                return McpToolResult.Success("{}");
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Boom() => throw new InvalidOperationException(Secret);
        }

        [Fact]
        public void ParallelWrites_KeepEveryRecordWhole()
        {
            var second = new ErrorLogFile(_temp.Path, () => "26.12.7", () => "2024"); // như Revit thứ hai
            Parallel.For(0, 40, i => (i % 2 == 0 ? _errors : second).Capture("create_roof", Thrown())!());

            string[] lines = Text().Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0).ToArray();
            Assert.Equal(40, Records(Text()));
            Assert.Equal(40, lines.Count(l => l.StartsWith("  error 1 ", StringComparison.Ordinal)));
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].Contains(" | add-in "))
                {
                    Assert.StartsWith("  error 1 ", lines[i + 1]);
                }
            }
        }

        [Fact]
        public void Rotates_AndKeepsOnlyTheNewestFiles()
        {
            var small = new ErrorLogFile(_temp.Path, maxFileBytes: 2048, maxFiles: 3);
            for (int i = 0; i < 60; i++)
            {
                small.Capture("create_roof", Thrown())!();
            }

            Assert.Null(small.LastError);
            Assert.Equal(3, Directory.GetFiles(_temp.Path, "errors*.log").Length);
        }

        [Fact]
        public void UnwritableDirectory_IsSilent_AndTheCommandStillAnswers()
        {
            string file = Path.Combine(_temp.Path, "day-la-file");
            File.WriteAllText(file, "x");
            var broken = new ErrorLogFile(file, () => throw new InvalidOperationException(), () => null);
            var service = new ToolService(_dispatcher, new ConfirmDestructiveGate(new FakeConfirmation()), log: broken);
            _revit.UnexpectedError = new InvalidOperationException("x");
            _revit.FailAtWrite = 1;

            McpToolResult result = service.CallToolAsync("create_walls", JsonParser.Parse(Walls), CancellationToken.None).GetAwaiter().GetResult();

            Assert.True(result.IsError);
            Assert.StartsWith("Revit reported an error while running create_walls", result.Text);
            Assert.NotNull(broken.LastError);
        }

        [Fact]
        public void HostileNamesAndLongStacks_AreBounded()
        {
            var error = new FakeAutodeskArgumentNullException(Secret, Secret);
            _errors.Capture(Secret, error)!();
            string text = Text();
            AssertClean(text);
            Assert.Contains("| ? |", text);

            long before = new FileInfo(_errors.CurrentPath).Length;
            _errors.Capture("create_walls", Deep(400))!();
            Assert.Contains("RevitDeepThrow(", Text()); // chỗ ném còn, dù cắt giữa
            Assert.Contains("frames omitted", Text());
            Assert.True(new FileInfo(_errors.CurrentPath).Length - before < 64 * 1024);
        }

        private sealed class ThrowingConsent : IProjectReadConsent
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public bool Ask(ProjectReadQuestion question, CancellationToken cancel) => throw new InvalidOperationException(Secret);
        }

        [Fact]
        public void ProjectTools_AreRecordedToo()
        {
            using var box = new ProjectSandbox();
            string id = box.Store.Create("Nhà A", box.Folder).Id;
            box.Write("a.txt", "abc");
            ProjectIdentity file = ProjectSandbox.Identity("C:\\du-an\\nha.rvt");
            var session = new ProjectSession(box.Store, new ProjectDocumentReader(), new ThrowingConsent(), null, false);
            session.SetActiveFile(file);
            box.Store.BindFile(id, file);
            session.StartReadingTurn(CancellationToken.None);
            var provider = new ProjectToolProvider(new Throwing(), session, _log);
            McpToolResult Run(string tool, string json) => provider.CallToolAsync(tool, JsonParser.Parse(json), CancellationToken.None).GetAwaiter().GetResult();

            string listId = JsonParser.Parse(Run("list_project_files", "{}").Text)["list_id"].AsString!;
            Assert.True(Run("read_project_files", "{\"list_id\":\"" + listId + "\",\"numbers\":[1]}").IsError);

            string text = Text();
            Assert.Equal(1, Records(text));
            Assert.Contains("| read_project_files |", text);
            Assert.Contains("ThrowingConsent.Ask(", text);
            AssertClean(text);
        }

        private sealed class BundleLogs : ISupportBundleLogSource, ISupportBundleErrorSource
        {
            public string? Errors { get; set; }

            public string? ReadLogTail(int maxBytes) => null;

            public string? ReadErrorTail(int maxBytes) => Errors;
        }

        private static string? BundleEntry(BundleLogs logs)
        {
            using var stream = new MemoryStream();
            SupportBundleBuilder.Write(stream, null, logs, new SupportBundleInfo(), new SupportBundlePrivacy("C:\\Users\\Nguyen Van A", "Nguyen Van A", "MAY-CUA-A"));
            stream.Position = 0;
            using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
            ZipArchiveEntry? entry = zip.GetEntry(ChatTexts.BundleErrorFileName);
            if (entry == null)
            {
                return null;
            }

            using var reader = new StreamReader(entry.Open());
            return reader.ReadToEnd();
        }

        [Fact]
        public void SupportBundle_CarriesTheDiagnostics_Intact_AndDropsAnyOtherLine()
        {
            _errors.Capture("create_roof", Thrown())!();
            string intact = "    at Autodesk.Revit.DB.IFC.ExporterIFC.CreateStraightStairsWithLandingAndRailings(IFCExportOptions) [RevitAPI] IL 0x0012";
            string tail = Text() + intact + "\r\n" + Secret + "\r\n    at C:\\Users\\Nguyen Van A\\x.Boom()\r\n    at Nha_khach_Binh.rvt" + "@" + "example.com\r\n";

            string? entry = BundleEntry(new BundleLogs { Errors = tail });

            Assert.NotNull(entry);
            Assert.Contains("| create_roof | add-in 26.12.7 | Revit 2024", entry);
            Assert.Contains("RevitDeepThrow(", entry);
            Assert.Contains(intact, entry); // tên dài, tên có ".IFC." không bị bộ che chữ tự do nuốt mất
            AssertClean(entry!);
            Assert.Null(BundleEntry(new BundleLogs()));
        }

        private static Exception Thrown()
        {
            try
            {
                RevitDeepThrow(3);
                throw new InvalidOperationException();
            }
            catch (Exception ex)
            {
                return ex;
            }
        }

        private static Exception Deep(int depth)
        {
            try
            {
                RevitDeepThrow(depth);
                throw new InvalidOperationException();
            }
            catch (Exception ex)
            {
                return ex;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RevitDeepThrow(int depth)
        {
            if (depth <= 0)
            {
                throw new FormatException(Secret);
            }

            RevitDeepThrow(depth - 1);
            GC.KeepAlive(null);
        }
    }
}
