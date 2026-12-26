using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Danh mục lệnh, dựng từ các nhóm đã đăng ký ở <see cref="ToolGroups"/> (đợt nâng cấp N0): 16 lệnh có từ trước (13 lệnh
    /// theo thứ tự của kế hoạch, thêm <c>list_elements</c>, <c>move_elements</c>, <c>copy_elements</c> của bước test tổng thể),
    /// rồi lệnh của các đợt nâng cấp. Không có lệnh chạy mã tuỳ ý.
    /// </summary>
    public static class ToolCatalog
    {
        public static IReadOnlyList<ToolSpec> CreateAll() => Create(ToolGroups.All);

        /// <summary>
        /// Lõi cộng lệnh của mọi gói đi cùng add-in (việc B2). Các test an toàn quét danh mục này để lệnh của gói không lọt khỏi cổng.
        /// </summary>
        public static IReadOnlyList<ToolSpec> CreateEverything() => Create(ToolPacks.Default);

        /// <summary>Lõi cộng các gói cho trước (lệnh trùng tên lõi thì lỗi).</summary>
        public static IReadOnlyList<ToolSpec> Create(ToolPackRegistry packs) => Create(ToolGroups.All.Concat(packs.Groups));

        /// <summary>
        /// Dựng danh mục từ các nhóm cho trước, theo thứ tự nhóm rồi thứ tự lệnh trong nhóm. Tên tiếng Việt lấy từ nhóm. Lỗi
        /// đăng ký (tên lệnh trùng, lệnh dựng ra mang tên khác tên khai trong nhóm) ném <see cref="InvalidOperationException"/>:
        /// lỗi của người viết lệnh, test bắt ngay, không để tới tay khách.
        /// </summary>
        public static IReadOnlyList<ToolSpec> Create(IEnumerable<IToolGroup> groups)
        {
            if (groups == null)
            {
                throw new ArgumentNullException(nameof(groups));
            }

            var tools = new List<ToolSpec>();
            var seen = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (IToolGroup group in groups)
            {
                foreach (ToolEntry entry in group.Tools)
                {
                    if (seen.TryGetValue(entry.Name, out string? owner))
                    {
                        throw new InvalidOperationException("Lệnh " + entry.Name + " của nhóm " + group.Name + " trùng tên với lệnh của nhóm " + owner + ".");
                    }

                    seen[entry.Name] = group.Name;
                    ToolSpec spec = entry.Create() ?? throw new InvalidOperationException("Nhóm " + group.Name + ": lệnh " + entry.Name + " không dựng được.");
                    if (!string.Equals(spec.Name, entry.Name, StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException("Nhóm " + group.Name + " khai lệnh " + entry.Name + " nhưng dựng ra lệnh " + spec.Name + ".");
                    }

                    tools.Add(spec.WithTitle(entry.DisplayName));
                }
            }

            return tools;
        }
    }

    /// <summary>
    /// Nối MCP server với Revit: kiểm tham số trên luồng nền, rồi chuyển việc sang luồng chính qua
    /// <see cref="MainThreadDispatcher{TContext}"/>. Mọi lỗi trả về Claude bằng kết quả <c>isError</c>, không ném.
    /// </summary>
    public sealed class ToolService : IMcpToolProvider
    {
        private readonly MainThreadDispatcher<IRevitBackend> _dispatcher;
        private readonly ISafetyGate _gate;
        private readonly ICommandLog? _log;
        private readonly ViewImagePolicy? _images;
        private readonly ToolProgressHub? _progress;
        private readonly ElementCatalog _elements;
        private readonly IReadOnlyList<ToolSpec> _tools;
        private readonly IReadOnlyList<McpToolDefinition> _definitions;
        private readonly Dictionary<string, ToolSpec> _packTools;
        private readonly Dictionary<string, ToolSpec> _runStepsByPacks = new Dictionary<string, ToolSpec>(StringComparer.Ordinal);

        /// <param name="log">Nhật ký lệnh (giai đoạn 4): mỗi lệnh một dòng, kể cả lệnh lỗi, bị từ chối, quá hạn.</param>
        /// <param name="images">
        /// Đợt nâng cấp N6: luật cho ảnh view (hỏi người dùng, công tắc tắt hẳn, số ảnh mỗi lượt). Null = không hỏi được, nên
        /// <c>get_view_image</c> luôn bị từ chối.
        /// </param>
        /// <param name="progress">
        /// Đợt cải thiện UX, nhóm D: nơi gom tiến độ và nhận yêu cầu huỷ của lệnh ghi hàng loạt. Null = không báo tiến độ, không huỷ được.
        /// </param>
        public ToolService(MainThreadDispatcher<IRevitBackend> dispatcher, ISafetyGate gate, IReadOnlyList<ToolSpec>? tools = null, ICommandLog? log = null,
            ViewImagePolicy? images = null, ToolProgressHub? progress = null, ElementCatalog? elements = null,
            ToolPackRegistry? packs = null)
        {
            Packs = packs ?? ToolPacks.Default;
            _progress = progress;
            _elements = elements ?? ElementCatalog.Default;
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            _gate = gate ?? throw new ArgumentNullException(nameof(gate));
            _log = log;
            _images = images;
            _tools = tools ?? ToolCatalog.CreateAll();
            _definitions = _tools.Select(t => t.ToDefinition()).ToList();
            _packTools = ToolCatalog.Create(Packs).Where(t => Packs.IsPackTool(t.Name)).ToDictionary(t => t.Name, StringComparer.Ordinal);
            foreach (ToolSpec tool in _packTools.Values)
            {
                if (tool.Destructive)
                {
                    throw new InvalidOperationException("Lệnh " + tool.Name + " của gói khai là lệnh phá: xoá chỉ có ở delete_elements.");
                }
            }

            StepSet.With(Packs.Packs, _packTools); // khai bước sai thì lỗi ngay lúc dựng, không đợi tới lúc khách dùng
            _elements.With(Packs.Packs.SelectMany(p => p.ElementKinds).ToArray()); // trùng tên loại (với lõi hay giữa hai gói) thì lỗi ngay lúc dựng
        }

        /// <summary>Gói đã đăng ký (việc B2). Lệnh của gói không nằm trong <see cref="Tools"/> hay <see cref="ListTools"/>.</summary>
        public ToolPackRegistry Packs { get; }

        /// <summary>Add-in đặt: điều gói cần biết về file đang mở. Chưa đặt = <see cref="PackContext.None"/> (không gói nào bật).</summary>
        public Func<PackContext>? PackContextSource { get; set; }

        /// <summary>
        /// Add-in đặt: máy được dùng tính năng của gói không (quyền theo máy "Thư mục dự án"); chưa đặt = được. False thì không gói nào bật và
        /// lời từ chối không chỉ cách mở.
        /// </summary>
        public Func<bool>? PackFeatureSource { get; set; }

        /// <summary>
        /// Add-in đặt: dấu của file Revit đang hiện, đọc từ bộ nhớ (gọi được trên luồng chính). Lệnh của gói đã được cho phép theo file này; lúc
        /// Revit chạy lệnh mà dấu đã khác (khách đổi file trong lúc lệnh chờ) thì từ chối, không chạy trên file khác.
        /// </summary>
        public Func<string?>? PackFileStamp { get; set; }

        /// <summary>
        /// Add-in đặt: mã tài liệu khách đang xem (<see cref="IRevitBackend.DocumentKey"/>), đọc từ bộ nhớ, gọi được trên luồng nền. Lấy lúc lệnh
        /// tới; lệnh ghi chỉ chạy khi tài liệu đó vẫn đang được xem. Chưa đặt hay null = chỉ đòi tài liệu sẽ ghi là tài liệu đang xem.
        /// </summary>
        public Func<string?>? ActiveDocumentKey { get; set; }

        /// <summary>Add-in đặt: thẻ "ghi vào file này?" khi khách đổi file sau khi gửi tin. Chưa đặt = không hỏi.</summary>
        public FileSwitchGate? FileSwitch { get; set; }

        /// <summary>Vẽ shop A7: cách chọn và phóng tới phần tử cho khách xem (add-in cài; test cài bản giả).</summary>
        public IElementViewer? ElementViewer { get; set; }

        /// <summary>Vẽ shop B1: add-in đặt, trả dữ liệu shop của dự án của file đang mở (null nếu không thuộc dự án). Gọi trên luồng chính.</summary>
        public Func<IShopBook?>? ShopBook { get; set; }

        /// <summary>Mô tả đầy đủ của mọi lệnh của mọi gói, kể cả gói chưa bật (cho lớp dự án biết lệnh nào ghi mô hình).</summary>
        public IReadOnlyList<McpToolDefinition> PackDefinitions() => Packs.Packs.SelectMany(p => p.ToolNames).Select(n => _packTools[n].ToDefinition()).ToList();

        /// <summary>
        /// Gói đang bật với file đang mở. Chưa gói nào có lệnh thì không hỏi ngữ cảnh. Hỏi ngữ cảnh lỗi thì coi như không gói nào bật.
        /// Đọc đĩa: chỉ gọi trên luồng nền.
        /// </summary>
        public IReadOnlyList<ToolPack> ActivePacks()
        {
            if (!Packs.HasTools || !PackFeatureAvailable())
            {
                return new ToolPack[0];
            }

            PackContext context;
            try
            {
                context = PackContextSource?.Invoke() ?? PackContext.None;
            }
            catch (Exception)
            {
                return new ToolPack[0];
            }

            return Packs.Packs.Where(pack => IsActiveSafely(pack, context)).ToList();
        }

        /// <summary>Điều kiện của một gói ném lỗi thì chỉ gói đó tắt, gói khác không đổi.</summary>
        private static bool IsActiveSafely(ToolPack pack, PackContext context)
        {
            try
            {
                return pack.IsActive(context);
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Lệnh chỉ được phép vì gói đang bật: lệnh của gói, hay <c>run_steps</c> có bước là lệnh của gói.</summary>
        private bool NeedsPack(ToolSpec spec, JsonValue args) =>
            Packs.IsPackTool(spec.Name)
            || (spec.Name == RunStepsTools.RunSteps && args["steps"].Kind == JsonKind.Array
                && args["steps"].Items.Any(s => Packs.IsPackTool(s["tool"].AsString)));

        /// <summary>Câu giải thích cho trợ lý khi gọi lệnh của gói chưa bật; null nếu lệnh đang dùng được hay không thuộc gói nào.</summary>
        public string? InactivePackReason(string? name)
        {
            ToolPack? pack = Packs.PackOf(name);
            if (pack == null || ActivePacks().Contains(pack))
            {
                return null;
            }

            return !PackFeatureAvailable()
                ? PackInstructions.FeatureUnavailable
                : "\"" + name + "\" belongs to the \"" + pack.Code + "\" pack, which is not available for the open file. Nothing was changed. "
                    + PackInstructions.HowToEnable;
        }

        private bool PackFeatureAvailable()
        {
            try
            {
                return PackFeatureSource?.Invoke() ?? true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary><c>run_steps</c> khai thêm bước của các gói đang bật; null nếu không khác bản lõi.</summary>
        internal McpToolDefinition? RunStepsDefinition(IReadOnlyList<ToolPack> active) => RunStepsFor(active)?.ToDefinition();

        private ToolSpec? RunStepsFor(IReadOnlyList<ToolPack> active)
        {
            if (!active.Any(p => p.Steps.Count > 0))
            {
                return null;
            }

            ToolSpec? core = _tools.FirstOrDefault(t => t.Name == RunStepsTools.RunSteps);
            if (core == null)
            {
                return null;
            }

            string key = string.Join(",", active.Select(p => p.Code));
            lock (_runStepsByPacks)
            {
                if (!_runStepsByPacks.TryGetValue(key, out ToolSpec? spec))
                {
                    spec = RunStepsTools.Create(StepSet.With(active, _packTools)).WithTitle(core.Title);
                    _runStepsByPacks[key] = spec;
                }

                return spec;
            }
        }

        public IReadOnlyList<ToolSpec> Tools => _tools;

        /// <summary>
        /// Bước MG (đợt nâng cấp 2, M2 Quyết định tự chọn 10): lệnh xuất ghi vào nhật ký số file đã ghi và thư mục rút gọn
        /// (<c>Documents\AIchatREVIT\Xuat\…</c>, không phải đường dẫn đầy đủ). Không ghi tên file hay nội dung file.
        /// </summary>
        internal static string? ExportLogNote(WriteIntent? intent, JsonValue result)
        {
            if (intent == null || !intent.IsExport)
            {
                return null;
            }

            int files = result["files"].HasValue ? result["files"].Items.Count() : 0;
            return "xuất " + files.ToString(System.Globalization.CultureInfo.InvariantCulture) + " file vào " + (intent.ExportFolder ?? "-");
        }

        public IReadOnlyList<McpToolDefinition> ListTools() => _definitions;

        public async Task<McpToolResult> CallToolAsync(string name, JsonValue arguments, CancellationToken cancellation)
        {
            JsonValue args = arguments ?? JsonValue.NewObject();
            var call = new CallRecord(name, args, _log);
            call.Spec = () => _packTools.TryGetValue(name ?? string.Empty, out ToolSpec? logged) ? logged : null;
            ToolSpec? spec = _tools.FirstOrDefault(t => t.Name == name);
            if (spec == null && name != null)
            {
                _packTools.TryGetValue(name, out spec);
            }

            string? fileStamp = PackFileStamp?.Invoke(); // lấy TRƯỚC khi xét gói
            string? documentKey = ActiveDocumentKey?.Invoke(); // file khách đang xem lúc lệnh tới
            FileSwitchGate? fileSwitch = FileSwitch;
            object? turn = fileSwitch?.CurrentTurn; // lượt chat đã gọi lệnh này
            IReadOnlyList<ToolPack> active = ActivePacks();
            ToolPack? owner = spec == null ? null : Packs.PackOf(spec.Name);
            if (owner != null && !active.Contains(owner))
            {
                string hidden = InactivePackReason(name) ?? "This command is not available for the open file. Nothing was changed.";
                call.Complete(CommandOutcome.Refused, hidden);
                return McpToolResult.Error(hidden);
            }

            if (spec == null)
            {
                string unknown = "Unknown tool \"" + name + "\". Available tools: "
                    + string.Join(", ", _tools.Select(t => t.Name).Concat(active.SelectMany(p => p.ToolNames))) + ".";
                call.Complete(CommandOutcome.Error, unknown);
                return McpToolResult.Error(unknown);
            }

            if (spec.Name == RunStepsTools.RunSteps)
            {
                spec = RunStepsFor(active) ?? spec;
            }

            ElementCatalog elements = active.Any(p => p.ElementKinds.Count > 0) ? _elements.With(active.SelectMany(p => p.ElementKinds).ToArray()) : _elements;
            ToolProgressHub.CallProgress? runningProgress = null;
            try
            {
                // Điểm viết [x, y] (dạng gọn của chế độ nạp theo nhu cầu) đổi về {x_mm, y_mm} trước khi kiểm và chạy; nhật ký giữ nguyên bản Claude gửi.
                JsonValue checkedArgs = spec.Schema.Normalize(args);
                Schema.Check(spec.Schema, checkedArgs);
                Func<ToolContext, JsonValue> work = spec.Prepare(checkedArgs);
                bool boundToFile = PackFileStamp != null && NeedsPack(spec, checkedArgs);
                JsonValue result = await _dispatcher.InvokeAsync(backend =>
                {
                    try
                    {
                        if (boundToFile && !string.Equals(PackFileStamp!(), fileStamp, StringComparison.Ordinal))
                        {
                            throw new SafetyRefusalException(DocumentGuard.SwitchedFile, declinedByUser: false);
                        }

                        if (fileSwitch != null && fileSwitch.IsLeftOverInAutomaticTurn(turn))
                        {
                            throw new SafetyRefusalException(FileSwitchTexts.EarlierTurn, declinedByUser: false);
                        }

                        string? problem = backend.DocumentProblem(spec.Writes);
                        if (problem != null)
                        {
                            // Lệnh ghi bị chặn vì tài liệu (không có, family editor, chỉ đọc, đang có Transaction khác): từ chối ghi.
                            throw spec.Writes ? new SafetyRefusalException(problem, declinedByUser: false) : new ToolException(problem);
                        }

                        if (spec.Writes)
                        {
                            DocumentGuard.Check(backend, documentKey); // mọi lệnh ghi và xuất; kiểm lại ngay trước khi ghi ở ToolContext.Write
                        }

                        var context = new ToolContext(backend, _gate, spec) { Catalog = elements, ElementViewer = ElementViewer, ArrivalDocumentKey = documentKey, ShopBookSource = ShopBook, FileSwitch = fileSwitch, ArrivalTurn = turn };
                        ToolCallExtras.Bind(context, _images);
                        call.Context = context;
                        using (ToolProgressHub.ToolProgressScope? scope = _progress?.BeginCall(spec.Name))
                        {
                            if (scope != null)
                            {
                                context.Progress = scope.Call;
                                System.Threading.Volatile.Write(ref runningProgress, scope.Call);
                            }

                            JsonValue value;
                            using (CardTrace.Into(call.Cards))
                            using (AutoRecordTrace approvals = AutoRecordTrace.Begin())
                            {
                                try
                                {
                                    value = work(context);
                                }
                                catch (Exception)
                                {
                                    approvals.Failed(); // đã tự đồng ý mà lệnh lỗi: báo cáo cuối lượt ghi rõ
                                    throw;
                                }
                            }

                            call.FinishedInRevit(null);
                            return value;
                        }
                    }
                    catch (Exception ex)
                    {
                        call.FinishedInRevit(ex);
                        throw;
                    }
                }, cancellation, FinishFor(spec)).ConfigureAwait(false);

                // Đợt nâng cấp N6: lệnh đọc có thể kèm một ảnh (get_view_image). Nhật ký chỉ ghi "ảnh PNG W×H, N KB", không ghi
                // dữ liệu ảnh.
                ToolContext? finished = call.Context;
                // Đợt LV1 (luồng L3): một lệnh đọc có thể kèm nhiều ảnh (get_view_image với angles), mỗi ảnh một khối ảnh.
                IReadOnlyList<ToolImage> images = finished != null && !spec.Writes ? ToolCallExtras.TakeImages(finished) : new ToolImage[0];
                string text = Limit(spec, result);
                McpToolResult success = images.Count == 0
                    ? McpToolResult.Success(text)
                    : McpToolResult.Success(text, images.Select(i => new McpToolImage(i.Data, i.MimeType)).ToList());
                call.Complete(CommandOutcome.Success, images.Count > 0 ? string.Join("; ", images.Select(i => i.LogText)) : ExportLogNote(finished?.LastIntent, result));
                return success;
            }
            catch (SafetyRefusalException ex)
            {
                call.Complete(ex.DeclinedByUser ? CommandOutcome.DeclinedByUser : ex.CardNotAsked ? CommandOutcome.CardNotAsked : CommandOutcome.Refused, ex.Message);
                return McpToolResult.Error(ex.Message);
            }
            catch (RevitBusyException ex)
            {
                call.Complete(CommandOutcome.Busy, ex.Message);
                return McpToolResult.Error(ex.Message);
            }
            catch (OutcomeUnknownException ex)
            {
                // Bước test LV1-RS: bên chờ đã bỏ cuộc (quá hạn, hay yêu cầu bị huỷ khi lệnh đã chạy) mà lệnh nhiều bước vẫn đang chạy trên luồng
                // chính: không để nó chạy tiếp rồi commit sau lưng Claude (Claude được dặn đọc lại mô hình rồi mới thử lại, dễ dựng đôi). Báo
                // huỷ riêng lệnh đó: tới điểm kiểm kế tiếp nó hoàn tác cả nhóm. Đã xong rồi thì không có gì để huỷ.
                if (string.Equals(spec.Name, RunStepsTools.RunSteps, StringComparison.Ordinal))
                {
                    System.Threading.Volatile.Read(ref runningProgress)?.Cancel();
                }

                call.Complete(CommandOutcome.Unknown, ex.Message);
                return McpToolResult.Error(ex.Message);
            }
            catch (ToolCancelledException ex)
            {
                call.Complete(CommandOutcome.CancelledByUser, ex.Message);
                return McpToolResult.Error(ex.Message);
            }
            catch (ToolException ex)
            {
                call.Diagnose(ex); // lỗi bất ngờ đã được bọc (RevitTransactions, run_steps…)
                call.Complete(CommandOutcome.Error, ex.Message);
                return McpToolResult.Error(ex.Message);
            }
            catch (OperationCanceledException)
            {
                call.Complete(CommandOutcome.Cancelled, ToolErrors.Cancelled);
                return McpToolResult.Error(ToolErrors.Cancelled);
            }
            catch (Exception ex)
            {
                string message = ToolErrors.Unexpected(spec.Name, ex);
                call.Diagnose(ex);
                call.Complete(CommandOutcome.Error, message);
                return McpToolResult.Error(message);
            }
        }

        /// <summary>
        /// Đợt LV1 (gộp bước): hạn chạy riêng của lệnh dài (<c>run_steps</c>: <see cref="ToolLimits.RunStepsTimeout"/>), hoặc null = hạn chung của
        /// hàng đợi. Chỉ nâng hạn, không bao giờ hạ thấp hơn hạn chung.
        /// </summary>
        private TimeSpan? FinishFor(ToolSpec spec) =>
            string.Equals(spec.Name, RunStepsTools.RunSteps, StringComparison.Ordinal) && ToolLimits.RunStepsTimeout > _dispatcher.FinishTimeout
                ? ToolLimits.RunStepsTimeout
                : (TimeSpan?)null;

        /// <summary>
        /// Kết quả gửi Claude luôn là JSON hợp lệ dưới <see cref="ToolLimits.MaxResultChars"/>. Lệnh đọc quá trần: báo lỗi để Claude gọi
        /// lại với bộ lọc / trang nhỏ hơn (chưa đổi gì nên gọi lại an toàn). Lệnh ghi quá trần (đã chạy xong, không gọi lại được):
        /// bước khép K2 thu gọn bằng <see cref="ResultFit"/> (cắt danh sách, kèm tổng số và ghi chú) thay vì cắt chuỗi JSON giữa chừng.
        /// </summary>
        private static string Limit(ToolSpec spec, JsonValue result)
        {
            string text = result.ToJson();
            if (text.Length <= ToolLimits.MaxResultChars)
            {
                return text;
            }

            if (!spec.Writes)
            {
                throw new ToolException("The result is too large (" + text.Length.ToString(CultureInfo.InvariantCulture) + " characters). Call "
                    + spec.Name + " again with a smaller limit or a filter.");
            }

            return ResultFit.Fit(result, ToolLimits.MaxResultChars).ToJson();
        }
    }

    /// <summary>Đợt nâng cấp N6: một ảnh lệnh gửi kèm kết quả (PNG đã đọc vào bộ nhớ; file tạm đã xoá).</summary>
    public sealed class ToolImage
    {
        public ToolImage(byte[] data, string mimeType, int width, int height)
        {
            Data = data ?? throw new ArgumentNullException(nameof(data));
            MimeType = mimeType ?? throw new ArgumentNullException(nameof(mimeType));
            Width = width;
            Height = height;
        }

        public byte[] Data { get; }

        public string MimeType { get; }

        public int Width { get; }

        public int Height { get; }

        /// <summary>Dòng nhật ký lệnh thay cho dữ liệu ảnh: "ảnh PNG 1024×768, 85 KB".</summary>
        public string LogText => "ảnh " + (MimeType == "image/png" ? "PNG" : MimeType) + " "
            + Width.ToString(CultureInfo.InvariantCulture) + "×" + Height.ToString(CultureInfo.InvariantCulture) + ", "
            + Math.Max(1, (Data.Length + 512) / 1024).ToString(CultureInfo.InvariantCulture) + " KB";
    }

    /// <summary>
    /// Đợt nâng cấp N6: phần đi kèm một lần gọi lệnh mà <see cref="ToolContext"/> không chứa (file chung, các đợt không sửa):
    /// luật ảnh view của phiên Revit và ảnh lệnh muốn gửi kèm kết quả. Chỉ <see cref="ToolService"/> gắn (mỗi lần gọi một ngữ
    /// cảnh mới) và lấy ảnh ra; ngữ cảnh bị thu dọn thì phần đi kèm mất theo.
    /// </summary>
    internal static class ToolCallExtras
    {
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ToolContext, Extras> Table =
            new System.Runtime.CompilerServices.ConditionalWeakTable<ToolContext, Extras>();

        public static void Bind(ToolContext context, ViewImagePolicy? images)
        {
            Table.Remove(context);
            Table.Add(context, new Extras(images));
        }

        /// <summary>Luật ảnh view của lần gọi này, hoặc null (không hỏi được người dùng).</summary>
        public static ViewImagePolicy? Images(ToolContext context) => Table.TryGetValue(context, out Extras? extras) ? extras.Images : null;

        /// <summary>Gắn ảnh gửi kèm kết quả (mỗi lần gọi tối đa một ảnh).</summary>
        public static void AttachImage(ToolContext context, ToolImage image)
        {
            if (!Table.TryGetValue(context, out Extras? extras))
            {
                throw new InvalidOperationException("The image can only be attached to a command run by ToolService.");
            }

            if (extras.Image != null)
            {
                throw new InvalidOperationException("A command may return only one image.");
            }

            extras.Image = image ?? throw new ArgumentNullException(nameof(image));
        }

        public static ToolImage? TakeImage(ToolContext context)
        {
            if (!Table.TryGetValue(context, out Extras? extras))
            {
                return null;
            }

            ToolImage? image = extras.Image;
            extras.Image = null;
            return image;
        }

        /// <summary>
        /// Đợt LV1 (luồng L3): gắn nhiều ảnh gửi kèm kết quả (<c>get_view_image</c> với <c>angles</c>). Chỉ dùng khi lệnh chưa gắn ảnh nào
        /// bằng <see cref="AttachImage"/>; số ảnh tối đa <see cref="ToolLimits.MaxAnglesPerImageCall"/>.
        /// </summary>
        public static void AttachImages(ToolContext context, IReadOnlyList<ToolImage> images)
        {
            if (images == null || images.Count == 0 || images.Count > ToolLimits.MaxAnglesPerImageCall)
            {
                throw new ArgumentException("One call returns between 1 and " + ToolLimits.MaxAnglesPerImageCall.ToString(CultureInfo.InvariantCulture) + " pictures.", nameof(images));
            }

            if (!Table.TryGetValue(context, out Extras? extras))
            {
                throw new InvalidOperationException("The images can only be attached to a command run by ToolService.");
            }

            if (extras.Image != null || extras.Pictures != null)
            {
                throw new InvalidOperationException("A command may attach its pictures only once.");
            }

            extras.Pictures = images.ToList();
        }

        /// <summary>Mọi ảnh lệnh đã gắn (một ảnh của <see cref="AttachImage"/> hoặc nhiều ảnh của <see cref="AttachImages"/>); lấy xong thì xoá khỏi ngữ cảnh.</summary>
        public static IReadOnlyList<ToolImage> TakeImages(ToolContext context)
        {
            if (!Table.TryGetValue(context, out Extras? extras))
            {
                return new ToolImage[0];
            }

            var all = new List<ToolImage>();
            if (extras.Image != null)
            {
                all.Add(extras.Image);
            }

            if (extras.Pictures != null)
            {
                all.AddRange(extras.Pictures);
            }

            extras.Image = null;
            extras.Pictures = null;
            return all;
        }

        private sealed class Extras
        {
            public Extras(ViewImagePolicy? images)
            {
                Images = images;
            }

            public ViewImagePolicy? Images { get; }

            public ToolImage? Image { get; set; }

            public List<ToolImage>? Pictures { get; set; }
        }
    }

    /// <summary>
    /// Ghi nhật ký cho một lần gọi lệnh (giai đoạn 4). Thường chỉ một dòng, lúc Claude nhận câu trả lời. Riêng khi bên chờ
    /// thôi chờ mà Revit vẫn đang chạy lệnh ("chưa rõ kết quả"), lúc lệnh thật sự xong trong Revit ghi thêm một dòng
    /// "chạy xong muộn" để người đọc nhật ký biết mô hình có đổi hay không. Ghi nhật ký lỗi không bao giờ làm hỏng lệnh.
    /// </summary>
    internal sealed class CallRecord
    {
        private readonly object _gate = new object();
        private readonly string _tool;
        private readonly JsonValue _arguments;
        private readonly ICommandLog? _log;
        private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
        private ToolContext? _context;
        private bool _finishedInRevit;
        private Exception? _revitError;
        private bool _waiterGaveUp;
        private bool _lateLogged;
        private bool _diagnosed;
        private Action? _diagnosis;
        private bool _completed;

        public CallRecord(string tool, JsonValue arguments, ICommandLog? log)
        {
            _tool = tool ?? string.Empty;
            _arguments = arguments;
            _log = log;
        }

        /// <summary>Thẻ hỏi của lần gọi này (ghi trên luồng chính).</summary>
        public CardLog Cards { get; } = new CardLog();

        /// <summary>Vẽ shop B1: lệnh của gói có thể ghi nhật ký bản tóm tắt tham số thay vì nguyên văn (<see cref="ToolSpec.LogArguments"/>).</summary>
        public Func<ToolSpec?>? Spec { get; set; }

        /// <summary>Ngữ cảnh lệnh (gán trên luồng chính), để lấy số phần tử của lệnh ghi.</summary>
        public ToolContext? Context
        {
            get => Volatile.Read(ref _context);
            set => Volatile.Write(ref _context, value);
        }

        /// <summary>Lệnh kết thúc trong Revit (luồng chính), thành công (<paramref name="error"/> null) hay lỗi.</summary>
        public void FinishedInRevit(Exception? error)
        {
            if (error != null)
            {
                Diagnose(error); // lỗi S12: dựng ngay tại đây, stack còn nguyên; ghi đĩa lúc trả lời, ngoài luồng chính
            }

            bool logLate;
            lock (_gate)
            {
                _finishedInRevit = true;
                _revitError = error;
                logLate = _waiterGaveUp && !_lateLogged;
                _lateLogged |= logLate;
            }

            if (logLate)
            {
                WriteLate();
            }

            WriteDiagnosis(onlyAfterReply: true);
        }

        /// <summary>Lỗi S12: chẩn đoán của lần gọi này, nhiều nhất một lần (lỗi đã lường trước thì không có gì).</summary>
        public void Diagnose(Exception error)
        {
            lock (_gate)
            {
                if (_diagnosed || !(_log is IErrorLog errors))
                {
                    return;
                }

                try
                {
                    _diagnosis = errors.Capture(_tool, error);
                }
                catch (Exception)
                {
                    _diagnosis = null; // chẩn đoán không bao giờ làm hỏng lệnh
                }

                _diagnosed = _diagnosis != null;
            }
        }

        private void WriteDiagnosis(bool onlyAfterReply)
        {
            Action? write;
            lock (_gate)
            {
                if (onlyAfterReply && !_completed)
                {
                    return;
                }

                write = _diagnosis;
                _diagnosis = null;
            }

            try
            {
                write?.Invoke();
            }
            catch (Exception)
            {
                // Chẩn đoán không bao giờ làm hỏng lệnh.
            }
        }

        /// <summary>Claude nhận câu trả lời.</summary>
        public void Complete(CommandOutcome outcome, string? message)
        {
            bool logLate = false;
            WriteDiagnosis(onlyAfterReply: false);
            lock (_gate)
            {
                _completed = true;
                if (outcome == CommandOutcome.Unknown)
                {
                    _waiterGaveUp = true;
                    logLate = _finishedInRevit && !_lateLogged;
                    _lateLogged |= logLate;
                }
            }

            Write(outcome, message);
            if (logLate)
            {
                WriteLate();
            }
        }

        private void WriteLate()
        {
            Exception? error;
            lock (_gate)
            {
                error = _revitError;
            }

            Write(error == null ? CommandOutcome.FinishedLateSuccess : CommandOutcome.FinishedLateError, error?.Message);
        }

        private void Write(CommandOutcome outcome, string? message)
        {
            if (_log == null)
            {
                return;
            }

            try
            {
                int? count = Context?.LastIntent?.ElementCount;
                _log.Record(new CommandLogEntry(DateTimeOffset.Now, _tool, (Spec?.Invoke()?.LogArguments?.Invoke(_arguments) ?? _arguments).ToJson(), outcome, count, message, _clock.Elapsed, Cards.Ends));
            }
            catch (Exception)
            {
                // Nhật ký không bao giờ làm hỏng lệnh.
            }
        }
    }
}
