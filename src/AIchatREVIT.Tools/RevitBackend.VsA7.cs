using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt vẽ shop, việc A7 "Dò va chạm": đọc file liên kết, hộp bao, khối đặc, phần giao và lưới tam giác. CHỈ ĐỌC: không mở Transaction.
    /// Khối của phần tử liên kết được đổi về toạ độ mô hình đang mở bằng <c>GetTotalTransform</c> của bản đặt
    /// (<c>SolidUtils.CreateTransformed</c>). Liên kết lồng trong liên kết không đọc. Hành vi thật (độ đúng của phép giao với hình khó,
    /// quan hệ nối / cắt) chưa thử trên Revit thật.
    /// </summary>
    public sealed partial class RevitBackend
    {
        public IReadOnlyList<VsA7Link> VsA7Links()
        {
            Document doc = Doc;
            var links = new List<VsA7Link>();
            foreach (RevitLinkInstance instance in new FilteredElementCollector(doc).OfClass(typeof(RevitLinkInstance)).Cast<RevitLinkInstance>())
            {
                Document? linked = instance.GetLinkDocument();
                string name = linked?.Title ?? doc.GetElement(instance.GetTypeId())?.Name ?? instance.Name;
                var link = new VsA7Link(RevitCompat.IdValue(instance.Id), name, linked != null);
                if (linked != null)
                {
                    Transform t = instance.GetTotalTransform();
                    link.Transform = new VsA7Transform(VsA7Point(t.Origin), VsA7Point(t.BasisX), VsA7Point(t.BasisY), VsA7Point(t.BasisZ));
                }

                links.Add(link);
            }

            return links;
        }

        public IVsA7Session VsA7Open() => new VsA7ClashSession(Doc);

        internal static Vec3 VsA7Point(XYZ p) => new Vec3(p.X, p.Y, p.Z);
    }
}
