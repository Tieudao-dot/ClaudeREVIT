using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>Đợt nâng cấp N3: đọc danh sách view, sheet, bảng thống kê cho <c>list_views</c>.</summary>
    public sealed partial class RevitBackend
    {
        public IReadOnlyList<Nc3ViewInfo> GetNc3Views()
        {
            Document doc = Doc;
            var sheets = new Dictionary<long, Nc3SheetRef>();
            var placed = new Dictionary<long, List<Nc3SheetRef>>();
            var perSheet = new Dictionary<long, int>();

            foreach (Viewport viewport in new FilteredElementCollector(doc).OfClass(typeof(Viewport)).Cast<Viewport>())
            {
                Place(doc, sheets, placed, perSheet, viewport.ViewId, viewport.SheetId);
            }

            foreach (ScheduleSheetInstance instance in new FilteredElementCollector(doc).OfClass(typeof(ScheduleSheetInstance)).Cast<ScheduleSheetInstance>())
            {
                if (!instance.IsTitleblockRevisionSchedule)
                {
                    Place(doc, sheets, placed, perSheet, instance.ScheduleId, instance.OwnerViewId);
                }
            }

            ElementId? activeId = doc.ActiveView?.Id;
            var result = new List<Nc3ViewInfo>();
            foreach (View view in new FilteredElementCollector(doc).OfClass(typeof(View)).Cast<View>())
            {
                Nc3ViewKind? kind = Nc3KindOf(view);
                if (kind == null || view.IsTemplate)
                {
                    continue;
                }

                long id = RevitCompat.IdValue(view.Id);
                var info = new Nc3ViewInfo(id, view.Name, kind.Value)
                {
                    IsActive = activeId != null && activeId == view.Id,
                    OnSheets = placed.TryGetValue(id, out List<Nc3SheetRef>? on) ? on : new List<Nc3SheetRef>(),
                };
                Level? level = view.GenLevel;
                if (level != null)
                {
                    info.LevelId = RevitCompat.IdValue(level.Id);
                    info.LevelName = level.Name;
                }

                if (view is ViewSheet sheet)
                {
                    info.SheetNumber = sheet.SheetNumber;
                    info.PlacedViewCount = perSheet.TryGetValue(id, out int count) ? count : 0;
                }
                else if (kind != Nc3ViewKind.Schedule)
                {
                    info.Scale = view.Scale > 0 ? view.Scale : (int?)null;
                }

                result.Add(info);
            }

            return result;
        }

        private static void Place(Document doc, Dictionary<long, Nc3SheetRef> sheets, Dictionary<long, List<Nc3SheetRef>> placed,
            Dictionary<long, int> perSheet, ElementId viewId, ElementId sheetId)
        {
            long sheetKey = RevitCompat.IdValue(sheetId);
            if (!sheets.TryGetValue(sheetKey, out Nc3SheetRef? sheetRef))
            {
                if (!(doc.GetElement(sheetId) is ViewSheet sheet))
                {
                    return;
                }

                sheetRef = new Nc3SheetRef(sheetKey, sheet.SheetNumber, sheet.Name);
                sheets[sheetKey] = sheetRef;
            }

            long viewKey = RevitCompat.IdValue(viewId);
            if (!placed.TryGetValue(viewKey, out List<Nc3SheetRef>? list))
            {
                list = new List<Nc3SheetRef>();
                placed[viewKey] = list;
            }

            if (list.All(s => s.Id != sheetKey))
            {
                list.Add(sheetRef);
            }

            perSheet[sheetKey] = (perSheet.TryGetValue(sheetKey, out int count) ? count : 0) + 1;
        }

        /// <summary>Loại view theo <c>ViewType</c>; null: view nội bộ của Revit, không hiện trong Project Browser.</summary>
        private static Nc3ViewKind? Nc3KindOf(View view)
        {
            if (view is ViewSchedule schedule && (schedule.IsTitleblockRevisionSchedule || schedule.IsInternalKeynoteSchedule))
            {
                return null;
            }

            switch (view.ViewType)
            {
                case ViewType.FloorPlan:
                    return Nc3ViewKind.FloorPlan;
                case ViewType.CeilingPlan:
                    return Nc3ViewKind.CeilingPlan;
                case ViewType.EngineeringPlan:
                    return Nc3ViewKind.StructuralPlan;
                case ViewType.AreaPlan:
                    return Nc3ViewKind.AreaPlan;
                case ViewType.Elevation:
                    return Nc3ViewKind.Elevation;
                case ViewType.Section:
                    return Nc3ViewKind.Section;
                case ViewType.Detail:
                    return Nc3ViewKind.Detail;
                case ViewType.ThreeD:
                    return Nc3ViewKind.ThreeD;
                case ViewType.DraftingView:
                    return Nc3ViewKind.Drafting;
                case ViewType.Legend:
                    return Nc3ViewKind.Legend;
                case ViewType.DrawingSheet:
                    return Nc3ViewKind.Sheet;
                case ViewType.Schedule:
                case ViewType.ColumnSchedule:
                case ViewType.PanelSchedule:
                    return Nc3ViewKind.Schedule;
                case ViewType.ProjectBrowser:
                case ViewType.SystemBrowser:
                case ViewType.Internal:
                case ViewType.Undefined:
                    return null;
                default:
                    return Nc3ViewKind.Other;
            }
        }
    }
}
