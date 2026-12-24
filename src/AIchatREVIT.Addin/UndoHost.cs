using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Autodesk.Revit.DB;
using Autodesk.Revit.ApplicationServices;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Undo;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Addin
{
    /// <summary>
    /// Nối nút Hoàn tác của khung chat (đợt LV1-HT, <see cref="UndoController"/>) với Revit. Làm hai việc:
    /// <list type="bullet">
    /// <item><b>Nghe</b> các sự kiện tài liệu (ghi / hoàn tác / làm lại, đóng file, đồng bộ trung tâm, tải lại bản mới nhất, đổi view) và đưa vào sổ bước
    /// (<see cref="UndoLedger"/>). Chỉ đọc tên Transaction và mã phần tử tạo mới; không mở Transaction, không đổi gì.</item>
    /// <item><b>Gửi lệnh Undo / Redo</b> (<see cref="RevitUndoEnvironment"/>): CHỖ DUY NHẤT trong add-in gọi <c>UIApplication.PostCommand</c> (test tĩnh
    /// <c>UndoStaticTests</c> kiểm). Chỉ chạy khi nút Hoàn tác do khách bấm (<see cref="UndoController"/>), qua một <c>ExternalEvent</c> riêng để có
    /// <see cref="UIApplication"/> hợp lệ; mỗi lần đúng MỘT lệnh, kiểm lại tài liệu đang xem ngay lúc gửi. Không có đường nào từ lệnh MCP, skill hay tin nhắn.</item>
    /// </list>
    /// Hành vi thật của <c>PostCommand(Undo / Redo)</c> từ add-in chưa kiểm trên Revit thật (checklist <c>docs/checklist-lv1.md</c>, phần HT); công tắc ở
    /// Cài đặt, mục Thử nghiệm, mặc định tắt. Không bao giờ để lỗi lọt ra Revit.
    /// </summary>
    internal static class UndoHost
    {
        private static readonly UndoLedger SharedLedger = new UndoLedger(ToolNames.TransactionPrefix, ToolNames.InnerTransactionPrefix);
        private static readonly DocumentCloseTracker Closing = new DocumentCloseTracker();
        private static readonly RequestHandler Handler = new RequestHandler();
        private static UIControlledApplication? _application;
        private static ExternalEvent? _event;
        private static UndoController? _controller;
        private static string? _activeKey;

        /// <summary>Mã tài liệu đang xem theo sự kiện của Revit (null nếu chưa biết).</summary>
        internal static string? ActiveKey => _activeKey;

        /// <summary>Gọi trong <c>OnStartup</c>: đăng ký sự kiện và tạo ExternalEvent (cần ngữ cảnh Revit API hợp lệ).</summary>
        public static void Register(UIControlledApplication application)
        {
            try
            {
                Unregister();
                _application = application;
                _event = ExternalEvent.Create(Handler);
                ControlledApplication app = application.ControlledApplication;
                app.DocumentChanged += OnDocumentChanged;
                app.DocumentClosing += OnDocumentClosing;
                app.DocumentClosed += OnDocumentClosed;
                app.DocumentSynchronizedWithCentral += OnDocumentSynchronized;
                app.DocumentReloadedLatest += OnDocumentReloaded;
                application.ViewActivated += OnViewActivated;
                application.ApplicationClosing += OnApplicationClosing;
            }
            catch (Exception)
            {
                // Không đăng ký được: khung chat vẫn chạy, nút Hoàn tác không có (không gắn bộ điều khiển) hoặc chỉ hướng dẫn.
            }
        }

        /// <summary>Gắn nút Hoàn tác vào khung chat vừa dựng (sau khi đã gắn thẻ xác nhận). Nhật ký lệnh ghi một dòng riêng mỗi lần hoàn tác / trả lại.</summary>
        public static void Attach(ChatViewModel viewModel, IUiDispatcher dispatcher)
        {
            if (_event == null)
            {
                return; // chưa đăng ký sự kiện: không có nút
            }

            var controller = new UndoController(SharedLedger, new RevitUndoEnvironment(), dispatcher, SafetyServices.Log);
            _controller = controller;
            viewModel.AttachUndo(controller);
        }

        private static void Unregister()
        {
            UIControlledApplication? application = _application;
            _application = null;
            _event = null;
            _activeKey = null;
            Closing.Clear();
            SharedLedger.ResetAll();
            if (application == null)
            {
                return;
            }

            try
            {
                ControlledApplication app = application.ControlledApplication;
                app.DocumentChanged -= OnDocumentChanged;
                app.DocumentClosing -= OnDocumentClosing;
                app.DocumentClosed -= OnDocumentClosed;
                app.DocumentSynchronizedWithCentral -= OnDocumentSynchronized;
                app.DocumentReloadedLatest -= OnDocumentReloaded;
                application.ViewActivated -= OnViewActivated;
                application.ApplicationClosing -= OnApplicationClosing;
            }
            catch (Exception)
            {
                // Revit đang đóng: bỏ qua.
            }
        }

        private static void OnApplicationClosing(object? sender, ApplicationClosingEventArgs e) => Unregister();

        private static void OnDocumentChanged(object? sender, DocumentChangedEventArgs e)
        {
            if (BackgroundDocumentScope.Active)
            {
                return; // tài liệu mở ngầm (việc A4)
            }

            try
            {
                ModelChangeKind kind;
                switch (e.Operation)
                {
                    case UndoOperation.TransactionCommitted:
                        kind = ModelChangeKind.Committed;
                        break;
                    case UndoOperation.TransactionUndone:
                        kind = ModelChangeKind.Undone;
                        break;
                    case UndoOperation.TransactionRedone:
                        kind = ModelChangeKind.Redone;
                        break;
                    default:
                        kind = ModelChangeKind.Other;
                        break;
                }

                if (kind == ModelChangeKind.Other)
                {
                    return; // huỷ Transaction giữa chừng không đổi ngăn xếp hoàn tác
                }

                string key = RevitUiCompat.DocumentKey(e.GetDocument());
                IList<string> names = e.GetTransactionNames();
                var added = new List<long>();
                if (kind == ModelChangeKind.Committed)
                {
                    foreach (ElementId id in e.GetAddedElementIds())
                    {
                        if (added.Count > UndoLedger.MaxAddedIdsPerEntry)
                        {
                            break;
                        }

                        added.Add(id.Value);
                    }
                }

                // Việc add-in ghi luôn nằm ở tài liệu đang xem: nếu chưa biết tài liệu đang xem (khung chat dựng sau khi mở file) thì nhận từ đây.
                if (_activeKey == null && kind == ModelChangeKind.Committed && names.Any(SharedLedger.IsAddInName))
                {
                    _activeKey = key;
                }

                UndoController? controller = _controller;
                if (controller != null)
                {
                    controller.OnDocumentChanged(key, kind, names, added);
                }
                else
                {
                    SharedLedger.OnChange(key, kind, names, added);
                }
            }
            catch (Exception)
            {
                // Đọc hỏng: sổ có thể lệch; hàng rào ở bộ điều khiển bắt lúc hoàn tác.
            }
        }

        private static void OnViewActivated(object? sender, ViewActivatedEventArgs e)
        {
            if (BackgroundDocumentScope.Active)
            {
                return; // tài liệu mở ngầm (việc A4)
            }

            try
            {
                _activeKey = e.Document == null ? null : RevitUiCompat.DocumentKey(e.Document);
                _controller?.OnActiveDocumentChanged();
            }
            catch (Exception)
            {
                _activeKey = null;
            }
        }

        private static void OnDocumentClosing(object? sender, DocumentClosingEventArgs e)
        {
            if (BackgroundDocumentScope.Active)
            {
                return; // tài liệu mở ngầm (việc A4)
            }

            try
            {
                // Chỉ ghi nhớ: việc đóng còn có thể bị huỷ (Cancel ở hộp "lưu thay đổi?").
                if (e.Document != null)
                {
                    Closing.Closing(e.DocumentId, RevitUiCompat.DocumentKey(e.Document));
                }
            }
            catch (Exception)
            {
                // Bỏ qua.
            }
        }

        private static void OnDocumentClosed(object? sender, DocumentClosedEventArgs e)
        {
            if (BackgroundDocumentScope.Active)
            {
                return; // tài liệu mở ngầm (việc A4)
            }

            try
            {
                string? key = Closing.Closed(e.DocumentId, e.Status == RevitAPIEventStatus.Succeeded);
                if (key == null)
                {
                    return;
                }

                if (string.Equals(key, _activeKey, StringComparison.Ordinal))
                {
                    _activeKey = null;
                }

                if (_controller != null)
                {
                    _controller.OnDocumentClosed(key);
                }
                else
                {
                    SharedLedger.ResetDocument(key);
                }
            }
            catch (Exception)
            {
                // Bỏ qua.
            }
        }

        private static void OnDocumentSynchronized(object? sender, DocumentSynchronizedWithCentralEventArgs e) => ResetDocument(e.Document);

        private static void OnDocumentReloaded(object? sender, DocumentReloadedLatestEventArgs e) => ResetDocument(e.Document);

        /// <summary>Đồng bộ trung tâm / tải lại bản mới nhất: Revit có thể bỏ ngăn xếp hoàn tác (chưa xác minh), nên sổ quên và nút tắt.</summary>
        private static void ResetDocument(Document? document)
        {
            if (BackgroundDocumentScope.Active)
            {
                return; // tài liệu mở ngầm (việc A4)
            }

            try
            {
                if (document == null)
                {
                    return;
                }

                string key = RevitUiCompat.DocumentKey(document);
                if (_controller != null)
                {
                    _controller.OnDocumentReset(key);
                }
                else
                {
                    SharedLedger.ResetDocument(key);
                }
            }
            catch (Exception)
            {
                // Bỏ qua.
            }
        }

        /// <summary>Phần Revit của <see cref="UndoController"/>: gửi Undo / Redo và đếm phần tử, đều qua ExternalEvent.</summary>
        private sealed class RevitUndoEnvironment : IUndoEnvironment
        {
            public string? ActiveDocumentKey => _activeKey;

            public Task<UndoPostResult> PostAsync(UndoStepKind kind, string expectedDocumentKey)
            {
                var request = new Request(kind, expectedDocumentKey, null);
                if (!Enqueue(request))
                {
                    return Task.FromResult(UndoPostResult.Busy);
                }

                return request.PostCompletion.Task;
            }

            public Task<int?> CountExistingAsync(string documentKey, IReadOnlyList<long> ids)
            {
                var request = new Request(null, documentKey, ids);
                if (!Enqueue(request))
                {
                    return Task.FromResult<int?>(null);
                }

                return request.CountCompletion.Task;
            }

            private static bool Enqueue(Request request)
            {
                ExternalEvent? externalEvent = _event;
                if (externalEvent == null)
                {
                    return false;
                }

                Handler.Enqueue(request);
                try
                {
                    ExternalEventRequest raised = externalEvent.Raise();
                    if (raised == ExternalEventRequest.Accepted || raised == ExternalEventRequest.Pending)
                    {
                        return true;
                    }
                }
                catch (Exception)
                {
                    // Không gửi được: coi như Revit bận.
                }

                Handler.Remove(request);
                return false;
            }
        }

        private sealed class Request
        {
            public Request(UndoStepKind? kind, string documentKey, IReadOnlyList<long>? ids)
            {
                Kind = kind;
                DocumentKey = documentKey;
                Ids = ids;
            }

            /// <summary>Undo / Redo; null = chỉ đếm phần tử.</summary>
            public UndoStepKind? Kind { get; }

            public string DocumentKey { get; }

            public IReadOnlyList<long>? Ids { get; }

            public TaskCompletionSource<UndoPostResult> PostCompletion { get; } =
                new TaskCompletionSource<UndoPostResult>(TaskCreationOptions.RunContinuationsAsynchronously);

            public TaskCompletionSource<int?> CountCompletion { get; } =
                new TaskCompletionSource<int?>(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        /// <summary>Chạy trên luồng của Revit với <see cref="UIApplication"/> hợp lệ: gửi lệnh Undo / Redo hoặc đếm phần tử, mỗi lần một yêu cầu.</summary>
        private sealed class RequestHandler : IExternalEventHandler
        {
            private readonly object _gate = new object();
            private readonly Queue<Request> _queue = new Queue<Request>();

            public void Enqueue(Request request)
            {
                lock (_gate)
                {
                    _queue.Enqueue(request);
                }
            }

            public void Remove(Request request)
            {
                lock (_gate)
                {
                    var keep = _queue.Where(r => !ReferenceEquals(r, request)).ToList();
                    _queue.Clear();
                    foreach (Request r in keep)
                    {
                        _queue.Enqueue(r);
                    }
                }
            }

            public void Execute(UIApplication app)
            {
                while (true)
                {
                    Request? request;
                    lock (_gate)
                    {
                        request = _queue.Count > 0 ? _queue.Dequeue() : null;
                    }

                    if (request == null)
                    {
                        return;
                    }

                    try
                    {
                        if (request.Kind.HasValue)
                        {
                            request.PostCompletion.TrySetResult(Post(app, request.Kind.Value, request.DocumentKey));
                        }
                        else
                        {
                            request.CountCompletion.TrySetResult(Count(app, request.DocumentKey, request.Ids ?? new long[0]));
                        }
                    }
                    catch (Exception)
                    {
                        request.PostCompletion.TrySetResult(UndoPostResult.Failed);
                        request.CountCompletion.TrySetResult(null);
                    }

                    if (request.Kind.HasValue)
                    {
                        return; // một lệnh Undo / Redo mỗi lần Execute: Revit chỉ nhận một lệnh chờ
                    }
                }
            }

            public string GetName() => "AIchatREVIT undo";

            private static UndoPostResult Post(UIApplication app, UndoStepKind kind, string expectedKey)
            {
                UIDocument? active = app.ActiveUIDocument;
                if (active == null)
                {
                    return UndoPostResult.WrongDocument;
                }

                string key = RevitUiCompat.DocumentKey(active.Document);
                _activeKey = key;
                if (!string.Equals(key, expectedKey, StringComparison.Ordinal))
                {
                    return UndoPostResult.WrongDocument;
                }

                try
                {
                    RevitCommandId command = RevitCommandId.LookupPostableCommandId(kind == UndoStepKind.Undo ? PostableCommand.Undo : PostableCommand.Redo);
                    if (command == null || !app.CanPostCommand(command))
                    {
                        return UndoPostResult.Busy;
                    }

                    app.PostCommand(command); // CHỖ DUY NHẤT gọi PostCommand của add-in
                    return UndoPostResult.Posted;
                }
                catch (InvalidOperationException)
                {
                    return UndoPostResult.Busy; // đã có lệnh khác đang chờ trong hàng đợi của Revit
                }
            }

            private static int? Count(UIApplication app, string key, IReadOnlyList<long> ids)
            {
                UIDocument? active = app.ActiveUIDocument;
                if (active == null || !string.Equals(RevitUiCompat.DocumentKey(active.Document), key, StringComparison.Ordinal))
                {
                    return null;
                }

                int found = 0;
                foreach (long id in ids)
                {
                    if (active.Document.GetElement(new ElementId(id)) != null)
                    {
                        found++;
                    }
                }

                return found;
            }
        }
    }
}
