using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Addin
{
    /// <summary>
    /// Nối phần đợt N8 của khung chat (gợi ý câu lệnh, "Làm lại câu trước", đính kèm bảng) với Revit:
    /// <list type="bullet">
    /// <item>đếm bước hoàn tác của add-in: sự kiện <c>DocumentChanged</c> cho biết tên các Transaction vừa ghi / hoàn tác / làm lại;
    /// chỉ tên bắt đầu bằng <see cref="ToolNames.TransactionPrefix"/> được đếm (<see cref="PromptModelTracker"/>);</item>
    /// <item>tình trạng mô hình cho câu gợi ý: đếm lưới trục, tường, lấy tên hai tầng thấp nhất của tài liệu đang xem — trong
    /// sự kiện <c>ViewActivated</c> (mở / đổi view) và <c>DocumentChanged</c> khi có phần tử thêm / xoá. Chỉ đọc, trên luồng
    /// chính của Revit (trong sự kiện), không mở Transaction, không gọi Claude;</item>
    /// <item>file đang xem đóng xong thật (<c>DocumentClosed</c> báo <c>Succeeded</c>, khớp với <c>DocumentClosing</c> bằng
    /// <c>DocumentId</c> qua <see cref="DocumentCloseTracker"/>, cùng cách với <c>HistoryHost</c>): tình trạng mô hình về "không rõ".
    /// Khách bấm Cancel ở hộp "lưu thay đổi?" thì giữ nguyên (bước khép K3);</item>
    /// <item>hộp chọn file bảng (<see cref="WpfTablePicker"/>).</item>
    /// </list>
    /// Hàm API dùng ở đây có ở cả bốn đời Revit (2024–2027, đối chiếu RevitAPI.xml / RevitAPIUI.xml của gói build ngày
    /// 09/12/2026), không cần gom vào <c>RevitUiCompat</c>. Revit đóng (<c>ApplicationClosing</c>) thì gỡ mọi đăng ký.
    /// Không bao giờ để lỗi lọt ra Revit: đọc hỏng thì gợi ý chung.
    /// </summary>
    internal static class PromptHost
    {
        private static UIControlledApplication? _application;
        private static Document? _activeDocument;
        private static string? _activeKey;

        /// <summary>Tài liệu đang đóng: cặp sự kiện DocumentClosing / DocumentClosed khớp bằng <c>DocumentId</c>.</summary>
        private static readonly DocumentCloseTracker Closing = new DocumentCloseTracker();

        /// <summary>Tình trạng mô hình và số bước hoàn tác của add-in (dùng chung một phiên Revit).</summary>
        public static PromptModelTracker Tracker { get; } = new PromptModelTracker(ToolNames.TransactionPrefix);

        /// <summary>Gọi trong <c>OnStartup</c> (qua <c>ChatPaneHost.Register</c>): đăng ký sự kiện của Revit.</summary>
        public static void Register(UIControlledApplication application)
        {
            try
            {
                Unregister();
                _application = application;
                application.ControlledApplication.DocumentChanged += OnDocumentChanged;
                application.ControlledApplication.DocumentClosing += OnDocumentClosing;
                application.ControlledApplication.DocumentClosed += OnDocumentClosed;
                application.ViewActivated += OnViewActivated;
                application.ApplicationClosing += OnApplicationClosing;
            }
            catch (Exception)
            {
                // Không đăng ký được: khung chat vẫn chạy, gợi ý chung và không có câu nhắc Ctrl+Z.
            }
        }

        /// <summary>Gắn vào khung chat vừa dựng.</summary>
        public static void Attach(ChatViewModel viewModel)
        {
            viewModel.AttachPromptTools(Tracker, new WpfTablePicker());
        }

        private static void Unregister()
        {
            UIControlledApplication? application = _application;
            _application = null;
            _activeDocument = null;
            _activeKey = null;
            Closing.Clear();
            if (application == null)
            {
                return;
            }

            try
            {
                application.ControlledApplication.DocumentChanged -= OnDocumentChanged;
                application.ControlledApplication.DocumentClosing -= OnDocumentClosing;
                application.ControlledApplication.DocumentClosed -= OnDocumentClosed;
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

                Tracker.OnTransactions(kind, e.GetTransactionNames());

                Document document = e.GetDocument();
                if (ReferenceEquals(document, _activeDocument) || (_activeDocument != null && document.Equals(_activeDocument)))
                {
                    if (e.GetAddedElementIds().Count > 0 || e.GetDeletedElementIds().Count > 0)
                    {
                        Tracker.SetSnapshot(Read(document));
                    }
                }
            }
            catch (Exception)
            {
                // Đọc hỏng: giữ tình trạng cũ.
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
                _activeDocument = e.Document;
                _activeKey = e.Document == null ? null : RevitUiCompat.DocumentKey(e.Document);
                Tracker.SetSnapshot(e.Document == null ? new PromptModelSnapshot(PromptModelState.NoDocument, null, null) : Read(e.Document));
            }
            catch (Exception)
            {
                Tracker.SetSnapshot(PromptModelSnapshot.Unknown);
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
                // Chỉ ghi nhớ: việc đóng còn có thể bị huỷ (Cancel ở hộp "lưu thay đổi?"). Tài liệu chỉ đọc được trong sự kiện này.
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
                if (key != null && string.Equals(key, _activeKey, StringComparison.Ordinal))
                {
                    // Còn tài liệu khác thì Revit báo ViewActivated; không còn thì khung chat không gợi ý gì riêng.
                    _activeDocument = null;
                    _activeKey = null;
                    Tracker.SetSnapshot(PromptModelSnapshot.Unknown);
                }
            }
            catch (Exception)
            {
                // Bỏ qua.
            }
        }

        /// <summary>Chỉ đọc: số lưới trục, số tường, tên hai tầng thấp nhất (theo cao độ dự án).</summary>
        private static PromptModelSnapshot Read(Document document)
        {
            if (document.IsFamilyDocument)
            {
                return new PromptModelSnapshot(PromptModelState.FamilyDocument, null, null);
            }

            int grids = new FilteredElementCollector(document).OfCategory(BuiltInCategory.OST_Grids).WhereElementIsNotElementType().GetElementCount();
            int walls = new FilteredElementCollector(document).OfCategory(BuiltInCategory.OST_Walls).WhereElementIsNotElementType().GetElementCount();
            List<string> levels = new FilteredElementCollector(document).OfClass(typeof(Level)).Cast<Level>()
                .OrderBy(level => level.ProjectElevation)
                .Select(level => level.Name)
                .Take(PromptModelSnapshot.MaxLevelNames)
                .ToList();
            return PromptModelSnapshot.FromCounts(grids, walls, levels);
        }
    }
}
