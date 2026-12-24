using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using AIchatREVIT.Tools;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Addin
{
    /// <summary>
    /// Đợt UX 2 (U3): nút "Cho tôi xem" trên thẻ xác nhận. Revit chọn các phần tử rồi phóng tới chúng; KHÔNG mở Transaction, không ghi mô hình,
    /// không trả lời thẻ. Chỉ chạy khi khách bấm nút đó, trên luồng chính của Revit, lúc lệnh đang chờ thẻ (<see cref="ApprovalHost.EnterRevitContext"/>
    /// còn hiệu lực); ngoài lúc đó không có ngữ cảnh Revit nên trả "không chọn được". Chưa chạy trên Revit thật.
    /// </summary>
    internal sealed class RevitElementViewer : IElementViewer
    {
        public string? DocumentKey => RevitBackend.KeyOf(ApprovalHost.CurrentApplication?.ActiveUIDocument?.Document);

        public ElementViewResult Show(IReadOnlyList<long> ids)
        {
            try
            {
                UIApplication? app = ApprovalHost.CurrentApplication;
                UIDocument? active = app?.ActiveUIDocument;
                if (active == null || ids == null || ids.Count == 0)
                {
                    return ElementViewResult.Failure();
                }

                Document doc = active.Document;
                var found = new List<ElementId>(ids.Count);
                int missing = 0;
                foreach (long id in ids)
                {
                    var elementId = new ElementId(id);
                    if (doc.GetElement(elementId) != null)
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
                    return ElementViewResult.Success(0, ids.Count, missing);
                }

                active.Selection.SetElementIds(found);
                try
                {
                    active.ShowElements(found); // phóng tới; không phóng được thì phần chọn vẫn giữ
                }
                catch (Exception)
                {
                    // Không có view nào thấy được phần tử: bỏ qua.
                }

                return ElementViewResult.Success(found.Count, ids.Count, missing);
            }
            catch (Exception)
            {
                return ElementViewResult.Failure();
            }
        }
    }
}
