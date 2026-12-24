using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Vẽ shop, việc A8: lần sửa, mây sửa đổi và tờ mang lần sửa trong Revit giả. Lần sửa, mây là phần tử thường (rollback, hoàn tác đúng);
    /// "Revisions on Sheet" ghi ở <c>sheet.Extra["vsa8.additional"]</c>; view phụ thuộc trỏ view chính bằng <c>Extra["vsa8.primary"]</c>. Tờ mang
    /// lần sửa qua mây trên tờ, mây trong view đang đặt trên tờ, hoặc phần thêm tay, như Revit.
    /// </summary>
    internal sealed partial class FakeRevit
    {
        private const string VsA8Revisions_ = "Revisions";
        private const string VsA8Clouds = "Revision Clouds";

        public bool VsA8PerSheet { get; set; }

        /// <summary>Số của các tờ giữ chỗ (không phải view tờ thật).</summary>
        public List<string> VsA8Placeholders { get; } = new List<string>();

        public List<VsA8Sequence> VsA8SequenceList { get; } = new List<VsA8Sequence> { new VsA8Sequence(9001, "Numeric", true), new VsA8Sequence(9002, "Alphanumeric", false) };

        /// <summary>Loại không có trong bảng layer của Revit giả.</summary>
        public HashSet<string> VsA8UnknownCategories { get; } = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Giả Revit đổi cả tờ khác khi vẽ mây (test kiểm lệnh tự hoàn tác).</summary>
        public long? VsA8AlsoChangeSheet { get; set; }

        /// <summary>Không gộp view thì ghi thêm một file xref như Revit.</summary>
        public bool VsA8WritesXrefs { get; set; }

        /// <summary>Xuất DWG các view này thì ném lỗi như Revit (file bị khoá).</summary>
        public HashSet<long> VsA8ThrowingViews { get; } = new HashSet<long>();

        /// <summary>Thiết lập của các lần xuất DWG có bảng layer, theo thứ tự.</summary>
        public List<VsA8DwgOptions> VsA8DwgExports { get; } = new List<VsA8DwgOptions>();

        public FakeElement VsA8AddRevision(string description, bool issued = false)
        {
            FakeElement revision = AddElement(VsA8Revisions_, description);
            revision.InListElements = false;
            revision.Extra["vsa8.issued"] = issued;
            return revision;
        }

        public FakeElement VsA8AddDependent(FakeElement view, string name)
        {
            FakeElement dependent = Nc3AddView(Nc3KindOf(view), name, view.LevelId);
            dependent.Extra["vsa8.primary"] = view.Id;
            return dependent;
        }

        public IReadOnlyList<FakeElement> VsA8CloudElements() => ElementsOf(VsA8Clouds);

        private static List<long> VsA8Ids(object? text) =>
            text is string s && s.Length > 0 ? s.Split(',').Select(p => long.Parse(p, CultureInfo.InvariantCulture)).ToList() : new List<long>();

        private List<long> VsA8OnSheet(FakeElement sheet)
        {
            var onSheet = new HashSet<long>(VsA8Ids(sheet.Extra.TryGetValue("vsa8.additional", out object? more) ? more : null));
            var views = new HashSet<long>(Nc3Viewports().Where(v => v.HostId == sheet.Id).Select(v => v.TypeId!.Value)) { sheet.Id };
            foreach (FakeElement cloud in ElementsOf(VsA8Clouds))
            {
                if (VsA8FamilyOf(cloud.HostId!.Value).Any(views.Contains))
                {
                    onSheet.Add(cloud.TypeId!.Value);
                }
            }

            return ElementsOf(VsA8Revisions_).Select(r => r.Id).Where(onSheet.Contains).ToList();
        }

        private HashSet<long> VsA8FamilyOf(long viewId)
        {
            FakeElement? view = Find(viewId);
            long root = view != null && view.Extra.TryGetValue("vsa8.primary", out object? primary) ? (long)primary! : viewId;
            var family = new HashSet<long> { root };
            family.UnionWith(Nc3Views().Where(v => v.Extra.TryGetValue("vsa8.primary", out object? p) && (long)p! == root).Select(v => v.Id));
            return family;
        }

        private static string VsA8Number(int index) => index.ToString(CultureInfo.InvariantCulture);

        public VsA8Revisions VsA8ReadRevisions()
        {
            Touch("VsA8ReadRevisions");
            List<FakeElement> all = ElementsOf(VsA8Revisions_).ToList();
            var revisions = all.Select((r, i) => new VsA8Revision
            {
                Id = r.Id,
                Sequence = i + 1,
                Number = VsA8PerSheet ? null : VsA8Number(i + 1),
                Description = r.Name,
                Date = r.Extra.TryGetValue("vsa8.date", out object? d) ? (string)d! : string.Empty,
                IssuedBy = r.Extra.TryGetValue("vsa8.by", out object? b) ? (string)b! : string.Empty,
                IssuedTo = r.Extra.TryGetValue("vsa8.to", out object? t) ? (string)t! : string.Empty,
                Issued = (bool)r.Extra["vsa8.issued"]!,
            }).ToList();
            var sheets = Nc3Views().Where(v => v.Category == Nc3SheetsCategory).Select(s =>
            {
                List<long> ids = VsA8OnSheet(s);
                long? current = ids.Count == 0 ? (long?)null : ids[ids.Count - 1];
                int number = current == null ? 0 : VsA8PerSheet ? ids.Count : all.FindIndex(r => r.Id == current) + 1;
                return new VsA8Sheet
                {
                    Id = s.Id,
                    Number = (string)s.Extra["nc3.number"]!,
                    Name = s.Name,
                    RevisionIds = ids,
                    CurrentId = current,
                    CurrentNumber = current == null ? string.Empty : VsA8Number(number),
                };
            }).ToList();
            return new VsA8Revisions(VsA8PerSheet ? VsA8Numbering.PerSheet : VsA8Numbering.PerProject, VsA8SequenceList.ToList(), revisions, sheets) { Placeholders = VsA8Placeholders.ToList() };
        }

        public IReadOnlyList<long> VsA8SheetsShowing(long viewId)
        {
            Touch("VsA8SheetsShowing");
            FakeElement view = Find(viewId) ?? throw new ToolException("View " + viewId + " no longer exists. Call list_views.");
            if (view.Category == Nc3SheetsCategory)
            {
                return new[] { viewId };
            }

            HashSet<long> family = VsA8FamilyOf(viewId);
            return Nc3Viewports().Where(v => family.Contains(v.TypeId!.Value)).Select(v => v.HostId!.Value).Distinct().ToList();
        }

        public long VsA8CreateRevision(string description, string? date, string? issuedBy, string? issuedTo, long? sequenceId)
        {
            WriteOp();
            FakeElement revision = VsA8AddRevision(description);
            revision.Extra["vsa8.date"] = date ?? string.Empty;
            revision.Extra["vsa8.by"] = issuedBy ?? string.Empty;
            revision.Extra["vsa8.to"] = issuedTo ?? string.Empty;
            revision.Extra["vsa8.sequence"] = sequenceId;
            return revision.Id;
        }

        public long VsA8CreateCloud(long viewId, long revisionId, IReadOnlyList<Vec3> loop, string? note)
        {
            WriteOp();
            FakeElement revision = Find(revisionId)!;
            if ((bool)revision.Extra["vsa8.issued"]!)
            {
                throw new InvalidOperationException("Mây trên lần sửa đã phát hành: lớp lệnh phải chặn trước");
            }

            FakeElement cloud = AddElement(VsA8Clouds, "Cloud", hostId: viewId, typeId: revisionId);
            cloud.InListElements = false;
            cloud.Extra["vsa8.loop"] = string.Join(";", loop.Select(p => string.Format(CultureInfo.InvariantCulture, "{0:R},{1:R},{2:R}", p.X, p.Y, p.Z)));
            cloud.Extra["vsa8.note"] = note;
            if (VsA8AlsoChangeSheet.HasValue)
            {
                VsA8AddSheetRevision(VsA8AlsoChangeSheet.Value, revisionId);
            }

            return cloud.Id;
        }

        public void VsA8AddSheetRevision(long sheetId, long revisionId)
        {
            WriteOp();
            FakeElement sheet = Find(sheetId)!;
            List<long> ids = VsA8Ids(sheet.Extra.TryGetValue("vsa8.additional", out object? more) ? more : null);
            ids.Add(revisionId);
            sheet.Extra["vsa8.additional"] = string.Join(",", ids.Distinct());
        }

        public void VsA8IssueRevision(long revisionId)
        {
            WriteOp();
            Find(revisionId)!.Extra["vsa8.issued"] = true;
        }

        public void VsA8Regenerate() => Touch("VsA8Regenerate");

        public bool ExportVsA8Dwg(long viewId, string folder, string name, VsA8DwgOptions options)
        {
            M2CheckViews(new[] { viewId });
            VsA8DwgExports.Add(options);
            foreach (VsA8Layer layer in options.Layers.Where(l => VsA8UnknownCategories.Contains(l.Category)))
            {
                options.NotApplied.Add(layer.Category);
            }

            M2ExportCalls.Add("dwg8 " + viewId.ToString(CultureInfo.InvariantCulture) + " " + (options.Setup ?? "(default)"));
            if (VsA8ThrowingViews.Contains(viewId))
            {
                throw new ToolException("Revit could not write the DWG file (file in use).");
            }

            if (M2FailingViews.Contains(viewId))
            {
                Touch("export");
                return false;
            }

            if (VsA8WritesXrefs && !options.MergeViews)
            {
                // Như Revit: mỗi view trên tờ thành một file xref "<tên>-<view>", đứng TRƯỚC file của tờ khi sắp theo tên.
                File.WriteAllText(Path.Combine(folder, name + "-View.dwg"), "xref");
            }

            ExportOp(WriteScope.Export, Path.Combine(folder, name + ".dwg"));
            return true;
        }
    }
}
