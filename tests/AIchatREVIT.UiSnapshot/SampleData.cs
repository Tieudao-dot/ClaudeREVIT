using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Diagnostics;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Progress;
using AIchatREVIT.Chat.Undo;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Skills;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.UiSnapshot
{
    /// <summary>Dữ liệu mẫu tiếng Việt cho ảnh. Chỉ là chữ minh hoạ; không gọi Claude, không đụng Revit.</summary>
    internal static class SampleText
    {
        public const string AskGrid = "Vẽ lưới trục 5 x 4, bước 6 m";

        /// <summary>Bảng toạ độ cột kiểu Việt Nam (chấm phẩy, dấu phẩy thập phân) cho cảnh "xem trước bảng" (lượt 3, N8).</summary>
        public const string ColumnTableCsv =
            "Tên;X (mm);Y (mm)\r\nC1;0;0\r\nC2;6000;0\r\nC3;12000;0\r\nC4;0;6000\r\nC5;6000;6000\r\nC6;12000;6000,5\r\n";

        public const string AnswerGrid =
            "Đã vẽ xong lưới trục **5 x 4**, bước **6.000 mm** theo cả hai phương.\n\n"
            + "## Kết quả\n\n"
            + "- Trục số **1 → 5** theo phương X, tổng dài 24.000 mm.\n"
            + "- Trục chữ **A → D** theo phương Y, tổng dài 18.000 mm.\n"
            + "- Gốc lưới ở (0, 0), là giao của trục 1 và trục A.\n\n"
            + "Lệnh đã gọi (`create_grids`):\n\n"
            + "```\ncreate_grids rectangular\n  x_spacings_mm = [6000, 6000, 6000, 6000]\n  y_spacings_mm = [6000, 6000, 6000]\n```\n\n"
            + "Muốn bỏ cả lưới thì bấm *Ctrl+Z* một lần.";

        /// <summary>Câu nhờ vẽ ở cảnh "Xem trước" (đợt N10).</summary>
        public const string AskWalls = "Vẽ 4 tường bao 10 × 8 m ở Level 1 và một cửa đi";

        public const string AnswerPreview =
            "Đang bật **Xem trước** nên mô hình chưa thay đổi gì. Các bước sẽ làm:\n\n"
            + "1. Vẽ 4 tường bao 10.000 × 8.000 mm ở Level 1, cao 3.000 mm.\n"
            + "2. Đặt 1 cửa đi 900 × 2.100 mm vào tường phía nam (vị trí chỉ mô tả bằng lời, vì tường chưa có thật).\n\n"
            + "Bấm **Làm thật** để vẽ đúng các bước này.";

        public const string AskRename = "Đổi tên trục chữ thành A1, B1, C1, D1";

        public const string AskLevel = "Thêm Tầng 2 cao 3.600 mm";

        public const string AnswerLevelPartial = "Đang tạo **Tầng 2** ở cao độ 3.600 mm, kèm mặt bằng cho tầng mới";

        public static string ToolName(string tool) => ToolNames.DisplayNames.TryGetValue(tool, out string? name) ? name : tool;
    }

    /// <summary>Bên trả lời giả: mỗi lượt chạy một kịch bản định sẵn (gửi chữ, báo trạng thái, báo lỗi, hoặc chờ mãi).</summary>
    internal sealed class ScriptedBackend : IChatBackend
    {
        private readonly Queue<Func<IChatTurnSink, CancellationToken, Task>> _turns = new Queue<Func<IChatTurnSink, CancellationToken, Task>>();

        public string ModeDescription => AgentTexts.ModeDescription;

        public void Enqueue(Func<IChatTurnSink, CancellationToken, Task> turn) => _turns.Enqueue(turn);

        public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
        {
            Func<IChatTurnSink, CancellationToken, Task> turn;
            lock (_turns)
            {
                turn = _turns.Count > 0 ? _turns.Dequeue() : (s, _) => Task.CompletedTask;
            }

            return turn(sink, cancellationToken);
        }

        public void ResetConversation()
        {
        }

        /// <summary>Lượt xem trước (đợt N10): Claude chỉ liệt kê các bước, xong.</summary>
        public static Task PreviewTurn(IChatTurnSink sink, CancellationToken token)
        {
            sink.AppendText(SampleText.AnswerPreview);
            sink.ReportCompleted("xong sau 2,1 giây");
            return Task.CompletedTask;
        }

        /// <summary>Lượt vẽ lưới trục: báo đang dùng skill, đang dùng lệnh, trả lời có markdown, xong.</summary>
        public static Task GridTurn(IChatTurnSink sink, CancellationToken token)
        {
            sink.ReportStatus(AgentTexts.StatusWaiting);
            sink.ReportNotice(SkillTexts.UsingSkill("luoi-truc-va-tang"));
            sink.ReportStatus(AgentTexts.StatusUsingTool(SampleText.ToolName(ToolNames.CreateGrids)));
            sink.ReportStatus(AgentTexts.StatusAnswering);
            sink.AppendText(SampleText.AnswerGrid);
            sink.ReportCompleted(AgentTexts.Completed(TimeSpan.FromSeconds(8.4), null));
            return Task.CompletedTask;
        }

        /// <summary>Lượt lỗi: máy chủ Claude quá tải (câu báo lỗi thật của add-in).</summary>
        public static Task ErrorTurn(IChatTurnSink sink, CancellationToken token)
        {
            sink.ReportStatus(AgentTexts.StatusWaiting);
            throw new ChatBackendException(AgentTexts.ServerBusy);
        }

        /// <summary>Lượt đang chạy: đã có một phần câu trả lời, đang dùng lệnh Tạo tầng, chờ tới khi bị huỷ.</summary>
        public static async Task RunningTurn(IChatTurnSink sink, CancellationToken token)
        {
            sink.ReportStatus(AgentTexts.StatusAnswering);
            sink.AppendText(SampleText.AnswerLevelPartial);
            sink.ReportStatus(AgentTexts.StatusUsingTool(SampleText.ToolName(ToolNames.CreateLevel)));
            await Task.Delay(Timeout.Infinite, token).ConfigureAwait(false);
        }
    }

    /// <summary>Tài khoản giả: trả đúng dòng trạng thái mà bộ đọc <c>claude auth status</c> của add-in tạo ra.</summary>
    /// <summary>Hộp chọn file bảng giả: luôn trả file CSV mẫu (không mở hộp thoại của Windows).</summary>
    internal sealed class SampleTablePicker : ITablePicker
    {
        private readonly string _path;

        public SampleTablePicker(string path)
        {
            _path = path;
        }

        public string? PickTableFile() => _path;
    }

    internal sealed class SampleAccount : IAccountService
    {
        private readonly AccountStatus _status;

        public SampleAccount(bool loggedIn, AccountPlan plan = AccountPlan.Unknown)
        {
            AccountStatus parsed = AuthStatusParser.Parse(
                loggedIn ? 0 : 1,
                loggedIn ? "{\"loggedIn\":true,\"authMethod\":\"claude.ai\"}" : "{\"loggedIn\":false,\"authMethod\":\"none\"}",
                ClaudeCodeLimits.VerifiedVersion);
            _status = loggedIn && plan != AccountPlan.Unknown ? parsed.WithPlan(plan, AgentTexts.LoggedInWithPlan(plan)) : parsed;
        }

        public Task<AccountStatus> GetStatusAsync(bool recheckInstallation, CancellationToken cancellationToken) => Task.FromResult(_status);

        public Task<AccountActionResult> LoginAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new AccountActionResult(_status, string.Empty, true));

        public Task<AccountActionResult> LogoutAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new AccountActionResult(_status, string.Empty, true));
    }

    /// <summary>Ghi lại hộp hỏi mà khung chat định hiện (để dựng đúng cửa sổ đó), trả "Huỷ".</summary>
    internal sealed class CapturingPrompts : IChatPrompts
    {
        public (string Title, string Message, string Confirm, string Cancel)? Last { get; private set; }

        public bool Confirm(string title, string message, string confirmText, string cancelText)
        {
            Last = (title, message, confirmText, cancelText);
            return false;
        }
    }

    /// <summary>Hộp thoại giả của mục Skill vẽ: ghi lại yêu cầu mở cửa sổ xem / sửa, không hiện gì.</summary>
    internal sealed class CapturingSkillDialogs : ISkillDialogs
    {
        public SkillEditorRequest? LastEditor { get; private set; }

        public List<string> Messages { get; } = new List<string>();

        public string? PickImportFile() => null;

        public string? PickExportPath(string suggestedFileName, SkillExportFormat format) => null;

        public SkillEditorResult? ShowEditor(SkillEditorRequest request)
        {
            LastEditor = request;
            return null;
        }

        public (string Title, string Message, string Confirm, string Cancel)? LastConfirm { get; private set; }

        public bool Confirm(string title, string message, string confirmText, string cancelText)
        {
            LastConfirm = (title, message, confirmText, cancelText);
            return false;
        }

        public void ShowMessage(string title, string message) => Messages.Add(title + ": " + message);
    }

    /// <summary>Máy giả có đủ Word, trình xem PDF và trình sửa Markdown; không mở file nào.</summary>
    internal sealed class SampleOpener : ISkillFileOpener
    {
        public bool CanOpen(string extension, out string reason)
        {
            reason = string.Empty;
            return true;
        }

        public void Open(string path)
        {
        }
    }

    /// <summary>Bộ in PDF giả: có máy in, nhưng lệnh in không bao giờ xong (để chụp trạng thái "Đang tạo PDF…").</summary>
    internal sealed class PendingPdfRenderer : ISkillPdfRenderer
    {
        public bool IsAvailable(out string reason)
        {
            reason = string.Empty;
            return true;
        }

        public Task RenderAsync(SkillDocument document, string pdfPath, CancellationToken cancellation) =>
            Task.Delay(Timeout.Infinite, cancellation);
    }

    /// <summary>Skill Admin mẫu (bình thường đến từ gói có chữ ký của máy chủ quản lý thiết bị).</summary>
    internal sealed class SampleAdminSkills : IAdminSkillSource
    {
        public static readonly SkillDocument Standards = new SkillDocument(
            "tieu-chuan-van-phong",
            "Quy ước của văn phòng: tên tầng, tên trục, bề dày tường thường dùng.",
            "# Quy ước của văn phòng\n\n- Tên tầng: Tầng 1, Tầng 2…\n- Trục số theo phương X, trục chữ theo phương Y.\n");

        public static readonly SkillDocument Stairs = new SkillDocument(
            "cau-thang-thang",
            "Hướng dẫn dựng cầu thang thẳng một vế giữa hai tầng.",
            "# Cầu thang thẳng\n\nHỏi lại chiều rộng vế thang và số bậc trước khi vẽ.\n");

        public IReadOnlyList<SkillDocument> Load() => new[] { Standards, Stairs };
    }

    /// <summary>Thư mục tạm cho kho skill của một ảnh; xoá khi xong.</summary>
    internal sealed class SkillSandbox : IDisposable
    {
        public SkillSandbox()
        {
            Root = Path.Combine(Path.GetTempPath(), "aichatrevit-ui-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
            string defaults = Path.Combine(AppContext.BaseDirectory, SkillLocations.DefaultFolderName);
            var locations = new SkillLocations(defaults, Path.Combine(Root, "roaming"), Path.Combine(Root, "local"));
            Library = new SkillLibrary(new SkillFileStore(locations), new SampleAdminSkills());
            Library.Reload();

            // Skill You: một skill tự tạo, một bản sửa từ skill Default (bản gốc tự tắt, bản You ghi nguồn gốc).
            Library.CreateUserSkill(new SkillDocument(
                "cot-vuong-400",
                "Đặt cột bê tông vuông 400 x 400 mm tại mọi giao điểm lưới trục.",
                "# Cột vuông 400\n\nĐặt cột bằng `place_columns` tại giao điểm các trục; hỏi lại tầng đặt cột.\n"), true);
            SkillEntry? wall = Library.Skills.FirstOrDefault(s => s.Label == SkillLabel.Default && s.Name == "tuong-bao-va-san");
            if (wall != null)
            {
                Library.Save(wall.Id, new SkillDocument(wall.Name, wall.Description, wall.Document.Body + "\n\nBản của văn phòng: tường bao dày 220 mm.\n"));
            }

            // Skill Admin: một skill đã xem và bật, một skill mới chưa xem (hiện thẻ "Admin vừa thêm skill").
            var reviewed = new SkillId(SkillLabel.Admin, SampleAdminSkills.Standards.Name);
            Library.MarkReviewed(reviewed);
            Library.SetEnabled(reviewed, true);
        }

        public string Root { get; }

        public SkillLibrary Library { get; }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Root, true);
            }
            catch (Exception)
            {
                // File tạm còn bị giữ: hệ điều hành tự dọn thư mục Temp.
            }
        }
    }
}

namespace AIchatREVIT.UiSnapshot
{
    /// <summary>Nguồn "Kiểm tra hệ thống" giả cho ảnh (đợt cải thiện UX, nhóm B): bốn mục Đạt, hai mục Lỗi để thấy cách sửa.</summary>
    internal sealed class SampleCheckHost : AIchatREVIT.Chat.ViewModels.ISupportBundleHost, ISystemCheckSource
    {
        private readonly string _dataDirectory;

        public SampleCheckHost(string dataDirectory)
        {
            _dataDirectory = dataDirectory;
        }

        public ISystemCheckSource CheckSource => this;

        public string DescribeInstallation() =>
            "Phiên bản add-in: 0.0.1\nBản build cho Revit: 2025\nRevit đang chạy: Autodesk Revit 2025 (2025.2, build 25.2.0.51)\n.NET: .NET 8.0.8\n"
            + "Hệ điều hành: Microsoft Windows 10.0.22631\nThư mục add-in: C:\\Users\\<tên>\\AppData\\Roaming\\Autodesk\\Revit\\Addins\\2025\\AIchatREVIT";

        public ISupportBundleLogSource? Logs => null;

        public SupportBundlePrivacy Privacy => new SupportBundlePrivacy(null, null, null);

        public string? DesktopFolder => null;

        public string? DataDirectory => _dataDirectory;

        public System.Threading.Tasks.Task<SupportBundleInfo> GetInfoAsync(CancellationToken cancellationToken) =>
            System.Threading.Tasks.Task.FromResult(new SupportBundleInfo());

        public string? ChooseSavePath(string suggestedFileName) => null;

        public System.Threading.Tasks.Task<ClaudeProbe> ProbeClaudeAsync(CancellationToken cancellationToken) =>
            System.Threading.Tasks.Task.FromResult(new ClaudeProbe { Found = true, Version = new ClaudeVersion(2, 1, 340), Check = ClaudeVersionCheck.Verified });

        public System.Threading.Tasks.Task<AccountStatus?> ProbeAccountAsync(CancellationToken cancellationToken) =>
            System.Threading.Tasks.Task.FromResult<AccountStatus?>(new AccountStatus(AccountState.LoggedIn, "Đã đăng nhập", plan: AccountPlan.Pro));

        public McpProbe ProbeMcp() => new McpProbe { Listening = false, Problem = "Cổng nội bộ bị phần mềm khác chiếm." };

        public RevitProbe ProbeRevit() => new RevitProbe { RunningVersion = "2026", BuiltForVersion = "2025", Framework = ".NET 8.0" };

        public DeviceProbe ProbeDevice() => new DeviceProbe { State = DeviceProbeState.NotConnected };
    }

    /// <summary>Nguồn tiến độ lệnh giả cho ảnh (đợt cải thiện UX, nhóm D).</summary>
    internal sealed class SampleProgressFeed : IToolProgressFeed
    {
        public event Action<ToolProgressSnapshot?>? Changed;

        public bool RequestCancel() => false;

        public void Raise(ToolProgressSnapshot? snapshot) => Changed?.Invoke(snapshot);
    }

    /// <summary>Revit giả cho ảnh nút Hoàn tác: không gửi gì (ảnh chỉ vẽ giao diện).</summary>
    internal sealed class SampleUndoEnvironment : IUndoEnvironment
    {
        public string? ActiveDocumentKey => "doc:1";

        public Task<UndoPostResult> PostAsync(UndoStepKind kind, string expectedDocumentKey) => Task.FromResult(UndoPostResult.Busy);

        public Task<int?> CountExistingAsync(string documentKey, IReadOnlyList<long> ids) => Task.FromResult<int?>(null);
    }
}
