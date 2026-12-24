using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>Vẽ shop, việc A8: đọc lần sửa, tờ kèm lần sửa và view đang đặt trên tờ nào. Chỉ đọc.</summary>
    public sealed partial class RevitBackend
    {
        public VsA8Revisions VsA8ReadRevisions()
        {
            Document doc = Doc;
            VsA8Numbering numbering = RevisionSettings.GetRevisionSettings(doc).RevisionNumbering == RevisionNumbering.PerSheet
                ? VsA8Numbering.PerSheet
                : VsA8Numbering.PerProject;
            var sequences = new List<VsA8Sequence>();
            foreach (ElementId id in RevisionNumberingSequence.GetAllRevisionNumberingSequences(doc))
            {
                if (doc.GetElement(id) is RevisionNumberingSequence sequence)
                {
                    bool numeric = sequence.HasValidRevisionSettingsForNumberType() && sequence.NumberType == RevisionNumberType.Numeric;
                    sequences.Add(new VsA8Sequence(RevitCompat.IdValue(id), sequence.SequenceName, numeric));
                }
            }

            var revisions = new List<VsA8Revision>();
            foreach (ElementId id in Revision.GetAllRevisionIds(doc))
            {
                if (doc.GetElement(id) is Revision revision)
                {
                    string? number = null;
                    if (numbering == VsA8Numbering.PerProject)
                    {
                        string text = revision.RevisionNumber;
                        number = string.IsNullOrEmpty(text) ? null : text;
                    }

                    revisions.Add(new VsA8Revision
                    {
                        Id = RevitCompat.IdValue(id),
                        Sequence = revision.SequenceNumber,
                        Number = number,
                        Description = revision.Description ?? string.Empty,
                        Date = revision.RevisionDate ?? string.Empty,
                        IssuedBy = revision.IssuedBy ?? string.Empty,
                        IssuedTo = revision.IssuedTo ?? string.Empty,
                        Issued = revision.Issued,
                    });
                }
            }

            var sheets = new List<VsA8Sheet>();
            foreach (ViewSheet sheet in new FilteredElementCollector(doc).OfClass(typeof(ViewSheet)).Cast<ViewSheet>()
                .Where(s => !s.IsPlaceholder).OrderBy(s => s.SheetNumber, StringComparer.OrdinalIgnoreCase))
            {
                ElementId current = sheet.GetCurrentRevision();
                bool has = current != null && current != ElementId.InvalidElementId;
                sheets.Add(new VsA8Sheet
                {
                    Id = RevitCompat.IdValue(sheet.Id),
                    Number = sheet.SheetNumber,
                    Name = sheet.Name,
                    RevisionIds = sheet.GetAllRevisionIds().Select(RevitCompat.IdValue).ToList(),
                    CurrentId = has ? RevitCompat.IdValue(current!) : (long?)null,
                    CurrentNumber = has ? sheet.GetRevisionNumberOnSheet(current) ?? string.Empty : string.Empty,
                });
            }

            List<string> placeholders = new FilteredElementCollector(doc).OfClass(typeof(ViewSheet)).Cast<ViewSheet>()
                .Where(s => s.IsPlaceholder).Select(s => s.SheetNumber).ToList();

            return new VsA8Revisions(numbering, sequences, revisions, sheets) { Placeholders = placeholders };
        }

        public IReadOnlyList<long> VsA8SheetsShowing(long viewId)
        {
            Document doc = Doc;
            View view = doc.GetElement(RevitCompat.ToId(viewId)) as View
                ?? throw new ToolException("View " + viewId + " no longer exists. Call list_views.");
            if (view is ViewSheet)
            {
                return new[] { viewId };
            }

            // Nét riêng của view (mây sửa đổi) dùng chung giữa view chính và các view phụ thuộc.
            ElementId primary = view.GetPrimaryViewId();
            View root = primary != ElementId.InvalidElementId && doc.GetElement(primary) is View main ? main : view;
            var family = new HashSet<long> { RevitCompat.IdValue(root.Id) };
            foreach (ElementId dependent in root.GetDependentViewIds())
            {
                family.Add(RevitCompat.IdValue(dependent));
            }

            return new FilteredElementCollector(doc).OfClass(typeof(Viewport)).Cast<Viewport>()
                .Where(v => family.Contains(RevitCompat.IdValue(v.ViewId)))
                .Select(v => RevitCompat.IdValue(v.SheetId))
                .Distinct()
                .ToList();
        }
    }
}
