using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using AIchatREVIT.Chat.Selection;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Addin
{
    /// <summary>
    /// Đợt UX 2, đợt B (U4): phần Revit của thẻ "Đã tạo". Đếm phần tử vừa tạo theo loại, và chọn / phóng tới chúng khi khách bấm nút. Khách bấm nút ngoài
    /// ngữ cảnh lệnh của Revit nên việc chạy qua một <c>ExternalEvent</c> riêng (như <c>UndoHost</c>); chỉ ĐỌC và đổi phần chọn / khung nhìn: không mở
    /// Transaction, không ghi mô hình. Kiểm lại tài liệu đang xem trước khi chọn. Không có đường nào từ Claude, lệnh MCP hay skill. Chưa chạy trên Revit thật.
    /// </summary>
    internal static class CreatedElementsHost
    {
        private static readonly Handler Instance = new Handler();
        private static ExternalEvent? _event;

        /// <summary>Gọi trong <c>OnStartup</c> (cần ngữ cảnh Revit API hợp lệ để tạo ExternalEvent).</summary>
        public static void Register()
        {
            try
            {
                _event = ExternalEvent.Create(Instance);
            }
            catch (Exception)
            {
                _event = null; // không có thẻ "Đã tạo"
            }
        }

        public static void Attach(ChatViewModel viewModel)
        {
            if (_event != null)
            {
                viewModel.AttachCreatedElements(new Host());
            }
        }

        private sealed class Host : ICreatedElementsHost
        {
            public Task<CreatedSummary?> DescribeAsync(string documentKey, IReadOnlyList<long> ids)
            {
                var request = new Request(documentKey, ids, show: false, zoom: false);
                return Enqueue(request) ? request.Describe.Task : Task.FromResult<CreatedSummary?>(null);
            }

            public Task<ElementViewResult> ShowAsync(string documentKey, IReadOnlyList<long> ids, bool zoom)
            {
                var request = new Request(documentKey, ids, show: true, zoom: zoom);
                return Enqueue(request) ? request.Show.Task : Task.FromResult(ElementViewResult.Failure());
            }

            private static bool Enqueue(Request request)
            {
                ExternalEvent? externalEvent = _event;
                if (externalEvent == null)
                {
                    return false;
                }

                Instance.Enqueue(request);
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
                    // Revit bận hay không nhận yêu cầu.
                }

                Instance.Remove(request);
                return false;
            }
        }

        private sealed class Request
        {
            public Request(string documentKey, IReadOnlyList<long> ids, bool show, bool zoom)
            {
                DocumentKey = documentKey;
                Ids = ids;
                ShowElements = show;
                Zoom = zoom;
            }

            public string DocumentKey { get; }

            public IReadOnlyList<long> Ids { get; }

            public bool ShowElements { get; }

            public bool Zoom { get; }

            public TaskCompletionSource<CreatedSummary?> Describe { get; } =
                new TaskCompletionSource<CreatedSummary?>(TaskCreationOptions.RunContinuationsAsynchronously);

            public TaskCompletionSource<ElementViewResult> Show { get; } =
                new TaskCompletionSource<ElementViewResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        private sealed class Handler : IExternalEventHandler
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
                        if (request.ShowElements)
                        {
                            request.Show.TrySetResult(ShowIn(app, request));
                        }
                        else
                        {
                            request.Describe.TrySetResult(DescribeIn(app, request));
                        }
                    }
                    catch (Exception)
                    {
                        request.Show.TrySetResult(ElementViewResult.Failure());
                        request.Describe.TrySetResult(null);
                    }
                }
            }

            public string GetName() => "AIchatREVIT created elements";

            private static UIDocument? ActiveFor(UIApplication app, string key)
            {
                UIDocument? active = app.ActiveUIDocument;
                return active != null && string.Equals(RevitUiCompat.DocumentKey(active.Document), key, StringComparison.Ordinal) ? active : null;
            }

            private static CreatedSummary? DescribeIn(UIApplication app, Request request)
            {
                UIDocument? active = ActiveFor(app, request.DocumentKey);
                if (active == null)
                {
                    return null;
                }

                var existing = new List<long>();
                IReadOnlyList<KeyValuePair<string, int>> kinds = RevitElementKinds.Count(active.Document, request.Ids.Select(i => new ElementId(i)), int.MaxValue, existing);
                return new CreatedSummary(kinds, existing);
            }

            private static ElementViewResult ShowIn(UIApplication app, Request request)
            {
                UIDocument? active = ActiveFor(app, request.DocumentKey);
                if (active == null)
                {
                    return ElementViewResult.Failure();
                }

                var found = new List<ElementId>(request.Ids.Count);
                int missing = 0;
                foreach (long id in request.Ids)
                {
                    var elementId = new ElementId(id);
                    if (active.Document.GetElement(elementId) != null)
                    {
                        found.Add(elementId);
                    }
                    else
                    {
                        missing++;
                    }
                }

                if (found.Count == 0)
                {
                    return ElementViewResult.Success(0, request.Ids.Count, missing);
                }

                active.Selection.SetElementIds(found);
                if (request.Zoom)
                {
                    try
                    {
                        active.ShowElements(found);
                    }
                    catch (Exception)
                    {
                        // Không có khung nhìn nào thấy được phần tử: phần chọn vẫn giữ.
                    }
                }

                return ElementViewResult.Success(found.Count, request.Ids.Count, missing);
            }
        }
    }
}
