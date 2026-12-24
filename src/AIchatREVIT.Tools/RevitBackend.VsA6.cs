using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;

namespace AIchatREVIT.Tools
{
    /// <summary>Vẽ shop A6: đọc số đo để gom mã, phần tử trong bảng thống kê, tag trong view. Chỉ đọc, chỉ trên luồng chính.</summary>
    public sealed partial class RevitBackend
    {
        public IReadOnlyList<VsA6Measure> VsA6Measures(IReadOnlyList<long> ids)
        {
            Document doc = Doc;
            return ids.Select(id =>
            {
                var measure = new VsA6Measure();
                Element? element = doc.GetElement(RevitCompat.ToId(id));
                if (element == null)
                {
                    return measure;
                }

                // Dầm: chiều dài cắt thật (đã trừ chỗ nối) nếu Revit có; còn lại theo đường định vị.
                measure.Length = VsA6Number(element, BuiltInParameter.STRUCTURAL_FRAME_CUT_LENGTH)
                    ?? (element.Location is LocationCurve curve && curve.Curve != null && curve.Curve.IsBound ? curve.Curve.Length : (double?)null);
                BoundingBoxXYZ? box = element.get_BoundingBox(null);
                if (box != null)
                {
                    measure.Height = box.Max.Z - box.Min.Z;
                }

                measure.Area = VsA6Number(element, BuiltInParameter.HOST_AREA_COMPUTED);
                measure.Perimeter = VsA6Number(element, BuiltInParameter.HOST_PERIMETER_COMPUTED);
                measure.Volume = VsA6Number(element, BuiltInParameter.HOST_VOLUME_COMPUTED);
                return measure;
            }).ToList();
        }

        public IReadOnlyList<long>? VsA6ScheduleElements(long scheduleId)
        {
            Document doc = Doc;
            if (!(doc.GetElement(RevitCompat.ToId(scheduleId)) is ViewSchedule schedule))
            {
                return null;
            }

            return new FilteredElementCollector(doc, schedule.Id).WhereElementIsNotElementType().ToElementIds()
                .Select(RevitCompat.IdValue).ToList();
        }

        public IReadOnlyList<VsA6Tag> VsA6TagsInView(long viewId)
        {
            Document doc = Doc;
            if (!(doc.GetElement(RevitCompat.ToId(viewId)) is View view) || view.IsTemplate || view is ViewSheet || view is ViewSchedule)
            {
                return new VsA6Tag[0];
            }

            var result = new List<VsA6Tag>();
            foreach (IndependentTag tag in new FilteredElementCollector(doc, view.Id).OfClass(typeof(IndependentTag)).Cast<IndependentTag>())
            {
                foreach (ElementId id in tag.GetTaggedLocalElementIds())
                {
                    result.Add(new VsA6Tag { Id = RevitCompat.IdValue(tag.Id), ElementId = RevitCompat.IdValue(id), Text = tag.TagText });
                }
            }

            foreach (RoomTag tag in new FilteredElementCollector(doc, view.Id).OfCategory(BuiltInCategory.OST_RoomTags).WhereElementIsNotElementType().OfType<RoomTag>())
            {
                result.Add(new VsA6Tag { Id = RevitCompat.IdValue(tag.Id), ElementId = RevitCompat.IdValue(tag.TaggedLocalRoomId), Text = tag.TagText });
            }

            return result;
        }

        private static double? VsA6Number(Element element, BuiltInParameter builtIn)
        {
            Parameter? parameter = element.get_Parameter(builtIn);
            return parameter != null && parameter.HasValue && parameter.StorageType == StorageType.Double ? parameter.AsDouble() : (double?)null;
        }
    }
}
