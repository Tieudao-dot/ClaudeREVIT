using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using AIchatREVIT.Chat.Selection;
using AIchatREVIT.Chat.ViewModels;

namespace AIchatREVIT.Addin
{
    /// <summary>
    /// Đợt UX 2, đợt B (U2): nguồn phần đang chọn cho nhãn "Đang chọn N phần tử". Nghe sự kiện RẢNH của Revit (<c>UIControlledApplication.Idling</c>, có ở cả bốn
    /// đời) và chỉ tính lại khi phần chọn đổi (so chữ ký rẻ: số lượng và tổng mã), nên không hỏi Revit liên tục. Chỉ ĐỌC (<c>Selection.GetElementIds</c>,
    /// loại phần tử), không mở Transaction, không đổi phần chọn, không gọi Claude. Không bao giờ để lỗi lọt ra Revit. Chưa chạy trên Revit thật.
    /// </summary>
    internal static class SelectionHost
    {
        /// <summary>Số phần tử đọc loại tối đa (số kỹ thuật): chọn nhiều hơn thì loại chỉ tính trên phần đầu.</summary>
        private const int MaxKindElements = 2000;

        private static readonly SelectionTracker Tracker = new SelectionTracker();
        private static UIControlledApplication? _application;
        private static long _signature = -1;

        /// <summary>Gọi trong <c>OnStartup</c> (qua <c>ChatPaneHost.Register</c>).</summary>
        public static void Register(UIControlledApplication application)
        {
            try
            {
                Unregister();
                _application = application;
                application.Idling += OnIdling;
                application.ApplicationClosing += OnApplicationClosing;
            }
            catch (Exception)
            {
                // Không đăng ký được: không có nhãn "Đang chọn".
            }
        }

        public static void Attach(ChatViewModel viewModel)
        {
            if (_application != null)
            {
                viewModel.AttachSelection(Tracker);
            }
        }

        private static void Unregister()
        {
            UIControlledApplication? application = _application;
            _application = null;
            _signature = -1;
            if (application == null)
            {
                return;
            }

            try
            {
                application.Idling -= OnIdling;
                application.ApplicationClosing -= OnApplicationClosing;
            }
            catch (Exception)
            {
                // Revit đang đóng.
            }
        }

        private static void OnApplicationClosing(object? sender, ApplicationClosingEventArgs e) => Unregister();

        private static void OnIdling(object? sender, IdlingEventArgs e)
        {
            try
            {
                UIDocument? active = (sender as UIApplication)?.ActiveUIDocument;
                if (active == null)
                {
                    Publish(0, SelectionSnapshot.Empty);
                    return;
                }

                ICollection<ElementId> ids = active.Selection.GetElementIds();
                long signature = ids.Count;
                foreach (ElementId id in ids)
                {
                    signature = unchecked((signature * 31) + id.Value);
                }

                if (signature == _signature)
                {
                    return;
                }

                if (ids.Count == 0)
                {
                    Publish(signature, SelectionSnapshot.Empty);
                    return;
                }

                var existing = new List<long>();
                IReadOnlyList<KeyValuePair<string, int>> kinds = RevitElementKinds.Count(active.Document, ids, MaxKindElements, existing);
                IReadOnlyList<long> sendIds = ids.Count <= Ux2BLimits.SelectionMaxIds ? ids.Select(i => i.Value).ToList() : new long[0];
                Publish(signature, new SelectionSnapshot(ids.Count, kinds, sendIds));
            }
            catch (Exception)
            {
                // Đọc hỏng: giữ nhãn cũ.
            }
        }

        private static void Publish(long signature, SelectionSnapshot snapshot)
        {
            _signature = signature;
            Tracker.Set(snapshot);
        }
    }
}
