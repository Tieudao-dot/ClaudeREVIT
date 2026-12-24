using System;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Tools;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;

namespace AIchatREVIT.Addin
{
    /// <summary>
    /// Đợt vẽ shop, việc A4: chuyển việc đọc file Revit của thư mục dự án sang luồng chính (ExternalEvent riêng, cùng luật hàng
    /// đợi với lệnh MCP: Revit không nhận trong <see cref="ToolLimits.BusyTimeout"/> thì bỏ hẳn). Trong lúc mở ngầm, hộp thoại
    /// của Revit được đóng bằng nút không đồng ý gì, cảnh báo được xoá, lỗi thì rollback, để Revit không đứng chờ.
    /// Chưa chạy trên Revit thật.
    /// </summary>
    internal sealed class RevitFileHost : IRevitFileHost
    {
        private readonly MainThreadDispatcher<UIApplication> _dispatcher;
        private readonly ExternalEvent _event;

        private RevitFileHost(MainThreadDispatcher<UIApplication> dispatcher, ExternalEvent externalEvent, int year)
        {
            _dispatcher = dispatcher;
            _event = externalEvent;
            RunningYear = year;
        }

        /// <summary>Gọi trong OnStartup (tạo ExternalEvent cần ngữ cảnh Revit API); null nếu không tạo được.</summary>
        public static RevitFileHost? Instance { get; private set; }

        public int RunningYear { get; }

        public static void Register(string versionNumber)
        {
            try
            {
                var signal = new Signal();
                var dispatcher = new MainThreadDispatcher<UIApplication>(signal, ToolLimits.BusyTimeout, ToolLimits.RevitOpenTimeout);
                ExternalEvent externalEvent = ExternalEvent.Create(new Handler(dispatcher));
                signal.Event = externalEvent;
                Instance = new RevitFileHost(dispatcher, externalEvent, int.TryParse(versionNumber, out int year) ? year : 0);
            }
            catch (Exception)
            {
                Instance = null; // không đọc được file Revit; mọi thứ khác vẫn chạy
            }
        }

        public static void Shutdown()
        {
            RevitFileHost? host = Instance;
            Instance = null;
            if (host == null)
            {
                return;
            }

            try
            {
                host._dispatcher.Shutdown();
                host._event.Dispose();
            }
            catch (Exception)
            {
                // Revit đang đóng.
            }
        }

        public Task<RevitReadOutcome> ReadAsync(RevitReadRequest request, CancellationToken cancellation) =>
            _dispatcher.InvokeAsync(app => Read(app, request), cancellation);

        private static RevitReadOutcome Read(UIApplication app, RevitReadRequest request)
        {
            int dialogs = 0;
            void OnDialog(object? sender, DialogBoxShowingEventArgs e)
            {
                // Không bao giờ chọn đồng ý: TaskDialog thì "Đóng", hộp Windows thì "Huỷ".
                dialogs++;
                e.OverrideResult(e is TaskDialogShowingEventArgs ? (int)TaskDialogResult.Close : 2 /* IDCANCEL */);
            }

            void OnFailures(object? sender, FailuresProcessingEventArgs e)
            {
                var accessor = e.GetFailuresAccessor();
                Autodesk.Revit.DB.FailureSeverity severity = accessor.GetSeverity();
                if (severity == Autodesk.Revit.DB.FailureSeverity.None)
                {
                    return; // không có gì để xử lý: không được rollback một giao dịch nâng cấp file đang lành
                }

                if (severity == Autodesk.Revit.DB.FailureSeverity.Warning)
                {
                    accessor.DeleteAllWarnings();
                    e.SetProcessingResult(Autodesk.Revit.DB.FailureProcessingResult.Continue);
                }
                else
                {
                    e.SetProcessingResult(Autodesk.Revit.DB.FailureProcessingResult.ProceedWithRollBack);
                }
            }

            app.DialogBoxShowing += OnDialog;
            app.Application.FailuresProcessing += OnFailures;
            try
            {
                RevitReadOutcome outcome = request.Execute(new RevitBackgroundAccess(app.Application));
                outcome.DialogsDismissed = dialogs;
                return outcome;
            }
            finally
            {
                app.DialogBoxShowing -= OnDialog;
                app.Application.FailuresProcessing -= OnFailures;
            }
        }

        private sealed class Signal : IMainThreadSignal
        {
            public ExternalEvent? Event { get; set; }

            public void Raise() => Event?.Raise();
        }

        private sealed class Handler : IExternalEventHandler
        {
            private readonly MainThreadDispatcher<UIApplication> _dispatcher;

            public Handler(MainThreadDispatcher<UIApplication> dispatcher)
            {
                _dispatcher = dispatcher;
            }

            public void Execute(UIApplication app)
            {
                if (BackgroundDocumentScope.Active || MainThreadDrain.Active)
                {
                    // Đang mở một file, hoặc một lệnh khác đang chạy dở (đang chờ khách bấm thẻ): việc còn trong hàng đợi, được gọi lại.
                    return;
                }

                try
                {
                    _dispatcher.Drain(app);
                }
                catch (Exception)
                {
                    // Drain tự bắt lỗi của việc; không ném gì ra Revit.
                }
            }

            public string GetName() => "AIchatREVIT: đọc file Revit";
        }
    }
}
