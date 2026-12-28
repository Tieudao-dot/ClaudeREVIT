using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Vẽ shop, việc A8: tạo lần sửa, mây sửa đổi, gắn vào tờ, phát hành (trong Transaction của lệnh) và xuất DWG theo bảng layer (trong lệnh
    /// xuất, không Transaction: bảng layer chỉ đặt trên bản thiết lập trong bộ nhớ, không sửa thiết lập đã lưu trong file).
    /// </summary>
    internal sealed partial class RevitWriter
    {
        public long VsA8CreateRevision(string description, string? date, string? issuedBy, string? issuedTo, long? sequenceId)
        {
            Revision revision = Revision.Create(_doc);
            revision.Description = description;
            if (date != null)
            {
                revision.RevisionDate = date;
            }

            if (issuedBy != null)
            {
                revision.IssuedBy = issuedBy;
            }

            if (issuedTo != null)
            {
                revision.IssuedTo = issuedTo;
            }

            if (sequenceId.HasValue)
            {
                revision.RevisionNumberingSequenceId = RevitCompat.ToId(sequenceId.Value);
            }

            return RevitCompat.IdValue(revision.Id);
        }

        public long VsA8CreateCloud(long viewId, long revisionId, IReadOnlyList<Vec3> loop, string? note)
        {
            View view = _doc.GetElement(RevitCompat.ToId(viewId)) as View
                ?? throw new ToolException("View " + viewId + " no longer exists. Call list_views.");
            var curves = new List<Curve>();
            for (int i = 0; i < loop.Count; i++)
            {
                Vec3 a = loop[i];
                Vec3 b = loop[(i + 1) % loop.Count];
                curves.Add(Line.CreateBound(new XYZ(a.X, a.Y, a.Z), new XYZ(b.X, b.Y, b.Z)));
            }

            RevisionCloud cloud = RevisionCloud.Create(_doc, view, RevitCompat.ToId(revisionId), curves);
            if (note != null)
            {
                cloud.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS)?.Set(note);
            }

            return RevitCompat.IdValue(cloud.Id);
        }

        public void VsA8AddSheetRevision(long sheetId, long revisionId)
        {
            ViewSheet sheet = _doc.GetElement(RevitCompat.ToId(sheetId)) as ViewSheet
                ?? throw new ToolException("Sheet " + sheetId + " no longer exists. Call list_views kind=sheet.");
            ICollection<ElementId> ids = sheet.GetAdditionalRevisionIds();
            ElementId id = RevitCompat.ToId(revisionId);
            if (!ids.Contains(id))
            {
                ids.Add(id);
                sheet.SetAdditionalRevisionIds(ids);
            }
        }

        public void VsA8IssueRevision(long revisionId)
        {
            Revision revision = _doc.GetElement(RevitCompat.ToId(revisionId)) as Revision
                ?? throw new ToolException("Revision " + revisionId + " no longer exists. Call list_revisions.");
            revision.Issued = true;
        }

        public void VsA8Regenerate() => _doc.Regenerate();

        public bool ExportVsA8Dwg(long viewId, string folder, string name, VsA8DwgOptions settings)
        {
            DWGExportOptions options;
            if (settings.Setup == null)
            {
                options = new DWGExportOptions();
            }
            else
            {
                options = DWGExportOptions.GetPredefinedOptions(_doc, settings.Setup)
                    ?? throw new ToolException(M2Errors.DwgSetupNotFound(settings.Setup, ExportDWGSettings.ListNames(_doc).ToList()));
            }

            options.MergedViews = settings.MergeViews;
            if (settings.Version != null)
            {
                options.FileVersion = VsA8Version(settings.Version);
            }

            if (settings.Layers.Count > 0)
            {
                VsA8Layers(options, settings);
            }

            ICollection<ElementId> views = new List<ElementId> { RevitCompat.ToId(viewId) };
            return M2Run("DWG", () => _doc.Export(folder, name, views, options));
        }

        private static ACADVersion VsA8Version(string version)
        {
            switch (version)
            {
                case "2007": return ACADVersion.R2007;
                case "2010": return ACADVersion.R2010;
                case "2013": return ACADVersion.R2013;
                default: return ACADVersion.R2018;
            }
        }

        private void VsA8Layers(DWGExportOptions options, VsA8DwgOptions settings)
        {
            ExportLayerTable table = options.GetExportLayerTable();
            foreach (VsA8Layer layer in settings.Layers)
            {
                bool applied = false;
                foreach (string ost in layer.RevitCategories)
                {
                    BuiltInCategory? builtIn = RevitCompat.BuiltIn(ost);
                    Category? category = builtIn.HasValue ? Category.GetCategory(_doc, builtIn.Value) : null;
                    if (category == null)
                    {
                        continue;
                    }

                    var key = new ExportLayerKey(category.Name, string.Empty, SpecialType.Default);
                    bool known = table.ContainsKey(key);
                    ExportLayerInfo info = known ? table[key] : new ExportLayerInfo();
                    if (!known)
                    {
                        info.CategoryType = category.CategoryType == CategoryType.Annotation ? LayerCategoryType.Annotation : LayerCategoryType.Model;
                    }

                    info.LayerName = layer.Layer;
                    info.CutLayerName = layer.CutLayer ?? layer.Layer;
                    if (layer.Color.HasValue)
                    {
                        info.ColorNumber = layer.Color.Value;
                        info.CutColorNumber = layer.Color.Value;
                    }

                    if (known)
                    {
                        table[key] = info;
                    }
                    else
                    {
                        // RevitAPI.xml: Add ném ArgumentException khi Revit không nhận dòng mới; coi là không đặt được, không làm hỏng cả lần xuất.
                        try
                        {
                            table.Add(key, info);
                        }
                        catch (Autodesk.Revit.Exceptions.ArgumentException)
                        {
                            continue;
                        }
                    }

                    applied = true;
                }

                if (!applied)
                {
                    settings.NotApplied.Add(layer.Category);
                }
            }

            options.SetExportLayerTable(table);
        }
    }
}
