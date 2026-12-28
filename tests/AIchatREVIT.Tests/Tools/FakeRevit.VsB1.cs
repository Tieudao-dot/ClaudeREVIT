using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Vẽ shop B1: phần giả. Khung tên là <c>sheet.Extra["nc3.titleblock"]</c> (khung mặc định của Revit giả, gốc 0,0); ô khung tên đọc ở tham số của
    /// tờ rồi của "Project Information". Kích thước, cao độ, ghi chú là phần tử mang <c>nc4.view</c> (kích thước) hay <c>vsa5.view</c> trỏ view.
    /// </summary>
    internal sealed partial class FakeRevit
    {
        public VsB1SheetFacts VsB1ReadSheet(long sheetId, IReadOnlyList<string> titleFields)
        {
            Touch("VsB1ReadSheet");
            FakeElement sheet = Find(sheetId)!;
            var facts = new VsB1SheetFacts { TitleBlock = sheet.Extra.TryGetValue("nc3.titleblock", out object? tb) ? (string?)tb : null };
            FakeElement? project = ElementsOf(VsA6ProjectInfoCategory).FirstOrDefault();
            foreach (string name in titleFields)
            {
                facts.Fields[name] = sheet.Params.TryGetValue(name, out FakeParam? own) ? own.Display() ?? string.Empty
                    : project != null && project.Params.TryGetValue(name, out FakeParam? shared) ? shared.Display() ?? string.Empty
                    : null;
            }

            if (facts.TitleBlock != null)
            {
                var frame = new SheetRect(0, 0, Mm(ToolDefaults.SheetWidthMm), Mm(ToolDefaults.SheetHeightMm));
                foreach (FakeElement viewport in Nc3Viewports().Where(v => v.HostId == sheetId))
                {
                    if (!SheetRect.Around(viewport.Start, (XY)viewport.Extra["nc3.size"]!).Inside(frame))
                    {
                        facts.OutsideFrame.Add(viewport.TypeId!.Value);
                    }
                }
            }

            return facts;
        }

        public IReadOnlyList<VsB1ViewMarks> VsB1ViewMarks(IReadOnlyList<long> viewIds)
        {
            Touch("VsB1ViewMarks");
            return viewIds.Select(id => new VsB1ViewMarks
            {
                Dimensions = ElementsOf(Nc4DimensionsCategory).Count(e => Equals(e.Extra.TryGetValue("nc4.view", out object? v) ? v : null, id)),
                SpotElevations = ElementsOf(VsA5SpotCategory).Count(e => Equals(e.Extra.TryGetValue("vsa5.view", out object? v) ? v : null, id)),
                TextNotes = ElementsOf(VsA5TextCategory).Count(e => Equals(e.Extra.TryGetValue("vsa5.view", out object? v) ? v : null, id)),
            }).ToList();
        }
    }
}
