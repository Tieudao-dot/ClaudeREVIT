using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Đợt nâng cấp N4: phần giả của kích thước và tag. Kích thước và tag là phần tử trong kho chung (không hiện trong
    /// <c>list_elements</c>); liên kết tới phần tử được đo / gắn tag ghi ở <see cref="FakeElement.Extra"/> (khoá tiền tố <c>nc4.</c>), không
    /// dùng <see cref="FakeElement.HostId"/> để không đổi cách dời, chép, kiểm workshared của các lệnh cũ.
    /// <list type="bullet">
    /// <item>Phần tử thấy được trong một view mặt bằng: cùng tầng với view, không có cờ <c>nc4.hidden</c>.</item>
    /// <item>Tường giả: <see cref="FakeElement.Start"/> / <see cref="FakeElement.End"/> là tim; bề dày lấy theo loại tường cùng tên. Cờ
    /// <c>nc4.noFaces</c>: Revit không cho mặt bên (tường nhiều lớp bị nối); cờ <c>nc4.measureOff</c>: Revit đo lệch 10 mm (tham chiếu sai),
    /// để thử lệnh rollback.</item>
    /// <item>Chữ của tag: phòng là tên và số phòng, phần tử khác là thông số "Mark" (nếu có).</item>
    /// </list>
    /// </summary>
    internal sealed partial class FakeRevit
    {
        public const string Nc4DimensionsCategory = "Dimensions";

        /// <summary>Độ lệch (mm) của số đo khi tường có cờ <c>nc4.measureOff</c>.</summary>
        public const double Nc4MeasureOffMm = 10;

        private static readonly Dictionary<string, string> Nc4TagCategoryNames = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["OST_DoorTags"] = "Door Tags",
            ["OST_WindowTags"] = "Window Tags",
            ["OST_RoomTags"] = "Room Tags",
            ["OST_WallTags"] = "Wall Tags",
            ["OST_ColumnTags"] = "Column Tags",
            ["OST_StructuralColumnTags"] = "Structural Column Tags",
            ["OST_StructuralFramingTags"] = "Structural Framing Tags",
        };

        private static string Nc4TagName(TagTarget target) =>
            Nc4TagCategoryNames.TryGetValue(target.TagCategory, out string? name) ? name : target.TagCategory;

        private static TagTarget Nc4TargetOf(FakeElement element) =>
            ElementCatalog.Default.TagTargets.First(t => t.ElementCategory == Vs1OstOf(element));

        /// <summary>Số lần đọc mỗi hàm N4 (test kiểm không đọc thừa).</summary>
        public int Nc4Reads { get; private set; }

        /// <summary>Các tag giả đã có trong mô hình.</summary>
        public IReadOnlyList<FakeElement> Nc4Tags() =>
            Elements.Where(e => !e.IsType && e.Extra.ContainsKey("nc4.tagged")).ToList();

        public IReadOnlyList<FakeElement> Nc4Dimensions() => ElementsOf(Nc4DimensionsCategory);

        /// <summary>Thêm sẵn một lưới trục (toạ độ mm), như vẽ tay trong Revit.</summary>
        public FakeElement Nc4AddGrid(string name, XY startMm, XY endMm)
        {
            GridNames.Add(name);
            return AddElement("Grids", name, null, new XY(Mm(startMm.X), Mm(startMm.Y)), new XY(Mm(endMm.X), Mm(endMm.Y)));
        }

        /// <summary>Gắn sẵn một tag cho phần tử trong view (dựng mô hình ban đầu, không qua Transaction).</summary>
        public FakeElement Nc4AddTag(FakeElement view, FakeElement element)
        {
            string tagCategory = Nc4TagName(Nc4TargetOf(element));
            FakeElement tag = AddElement(tagCategory, "Tag", view.LevelId, element.Start);
            tag.InListElements = false;
            tag.Extra["nc4.tagged"] = element.Id;
            tag.Extra["nc4.view"] = view.Id;
            return tag;
        }

        // ---------------- IRevitBackend ----------------

        public IReadOnlyList<Nc4Grid> Nc4ListGrids()
        {
            Touch("Nc4ListGrids");
            Nc4Reads++;
            return ElementsOf("Grids").Select(g => new Nc4Grid(g.Id, g.Name, g.Start, g.End, !g.Extra.ContainsKey("nc4.curved"))).ToList();
        }

        public IReadOnlyList<Nc4Wall?> Nc4DescribeWalls(IReadOnlyList<long> ids)
        {
            Touch("Nc4DescribeWalls");
            Nc4Reads++;
            return ids.Select(id =>
            {
                FakeElement? wall = Find(id);
                if (wall == null || wall.IsType || wall.Category != "Walls")
                {
                    return null;
                }

                var info = new Nc4Wall(wall.Id, wall.Name) { Start = wall.Start, End = wall.End, IsStraight = !wall.Extra.ContainsKey("nc4.curved") };
                double? width = Nc4WidthOf(wall);
                if (width == null)
                {
                    info.Problem = "wall " + wall.Id + " is a curtain wall; it has no single pair of faces to dimension. Ask the user to dimension it by hand.";
                }
                else if (wall.Extra.ContainsKey("nc4.noFaces"))
                {
                    info.Problem = "Revit does not give two flat side faces for wall " + wall.Id + " (layered, joined, sloped or edited-profile wall). "
                        + "Ask the user to dimension it by hand.";
                }
                else
                {
                    info.Width = width.Value;
                }

                return (Nc4Wall?)info;
            }).ToList();
        }

        public IReadOnlyList<Nc4Taggable> Nc4TaggablesInView(long viewId, IReadOnlyList<TagTarget> targets)
        {
            Touch("Nc4TaggablesInView");
            Nc4Reads++;
            FakeElement? view = Find(viewId);
            bool vertical = view != null && VsA6IsVertical(view);
            if (view == null || (view.LevelId == null && !vertical))
            {
                return new Nc4Taggable[0];
            }

            HashSet<long> tagged = new HashSet<long>(Nc4Tags()
                .Where(t => Equals(t.Extra["nc4.view"], viewId))
                .Select(t => (long)t.Extra["nc4.tagged"]!));
            var result = new List<Nc4Taggable>();
            foreach (TagTarget target in targets)
            {
                foreach (FakeElement element in Elements.Where(e => !e.IsType && Vs1OstOf(e) == target.ElementCategory))
                {
                    if ((!vertical && element.LevelId != view.LevelId) || element.Extra.ContainsKey("nc4.hidden") || element.Extra.ContainsKey("nc1.unplaced"))
                    {
                        continue;
                    }

                    XY point = element.Category == "Walls" || element.Category == "Structural Framing"
                        ? new XY((element.Start.X + element.End.X) / 2, (element.Start.Y + element.End.Y) / 2)
                        : element.Start;
                    Vec3? center = vertical && element.LevelId.HasValue ? new Vec3(point.X, point.Y, Level(element.LevelId.Value).ProjectElevation + element.Z) : (Vec3?)null;
                    result.Add(new Nc4Taggable(element.Id, target, element.Name, point) { IsTagged = tagged.Contains(element.Id), Center = center });
                }
            }

            return result;
        }

        public IReadOnlyList<Nc4TagType> Nc4TagTypes(IReadOnlyList<TagTarget> targets)
        {
            Touch("Nc4TagTypes");
            Nc4Reads++;
            var result = new List<Nc4TagType>();
            foreach (TypeInfo type in Types.Where(t => t.Kind == TypeKind.Tag))
            {
                TagTarget? target = targets.FirstOrDefault(t => Nc4TagName(t) == type.Category);
                if (target == null)
                {
                    continue;
                }

                result.Add(new Nc4TagType(type.Id, type.FullName, target)
                {
                    IsDefault = Nc4DefaultTags.TryGetValue(target.ElementCategory, out long id) && id == type.Id,
                });
            }

            return result;
        }

        /// <summary>Loại tag mặc định của từng nhóm (như <c>Document.GetDefaultFamilyTypeId</c>); trống thì lệnh lấy loại đầu tiên.</summary>
        public Dictionary<string, long> Nc4DefaultTags { get; } = new Dictionary<string, long>();

        // ---------------- IRevitWriter ----------------

        public Nc4CreatedDimension Nc4CreateDimension(Nc4DimensionRequest request)
        {
            WriteOp();
            FakeElement view = Find(request.ViewId) ?? throw new ToolException("View " + request.ViewId + " no longer exists. Call list_views.");
            var measured = new List<double>();
            foreach (Nc4DimensionReference reference in request.References)
            {
                FakeElement element = Find(reference.ElementId) ?? throw new ToolException("Element " + reference.ElementId + " no longer exists.");
                double center = Dot(element.Start, request.Normal);
                double off = element.Extra.ContainsKey("nc4.measureOff") ? Mm(Nc4MeasureOffMm) : 0;
                switch (reference.Kind)
                {
                    case Nc4ReferenceKind.Grid:
                        measured.Add(center);
                        break;
                    case Nc4ReferenceKind.WallCenter:
                        measured.Add(center + off);
                        break;
                    default:
                        double half = (Nc4WidthOf(element) ?? 0) / 2;
                        double[] faces = { center - half, center + half };
                        if (!faces.Any(p => Math.Abs(p - reference.Position) <= request.Tolerance))
                        {
                            throw new ToolException("Revit gives no face reference of wall " + reference.ElementId + " at the expected place (layered or joined wall). "
                                + "Ask the user to dimension it by hand.");
                        }

                        measured.Add(faces.First(p => Math.Abs(p - reference.Position) <= request.Tolerance) + off);
                        break;
                }
            }

            List<double> sorted = measured.OrderBy(v => v).ToList();
            var values = new List<double>();
            for (int i = 1; i < sorted.Count; i++)
            {
                values.Add(sorted[i] - sorted[i - 1]);
            }

            FakeElement dimension = AddElement(Nc4DimensionsCategory, "Linear Dimension", view.LevelId, request.LineStart, request.LineEnd, typeId: request.TypeId);
            dimension.InListElements = false;
            dimension.Extra["nc4.view"] = view.Id;
            dimension.Extra["nc4.refs"] = string.Join(",", request.References.Select(r => r.ElementId.ToString(CultureInfo.InvariantCulture)));
            return new Nc4CreatedDimension
            {
                Id = dimension.Id,
                Values = values,
                Texts = values.Select(v => Math.Round(Units.FromInternal(v, Quantity.Length)).ToString(CultureInfo.InvariantCulture)).ToList(),
            };
        }

        public Nc4CreatedTag Nc4CreateTag(Nc4TagRequest request)
        {
            WriteOp();
            FakeElement view = Find(request.ViewId) ?? throw new ToolException("View " + request.ViewId + " no longer exists. Call list_views.");
            FakeElement element = Find(request.ElementId) ?? throw new ToolException("Element " + request.ElementId + " no longer exists.");
            TypeInfo type = TypeOf(request.TypeId, TypeKind.Tag);
            if (type.Category != Nc4TagName(request.Target) || Vs1OstOf(element) != request.Target.ElementCategory)
            {
                throw new ToolException("Revit giả: loại tag " + type.FullName + " không gắn được cho " + element.Category + ".");
            }

            FakeElement tag = AddElement(Nc4TagName(request.Target), type.FullName, view.LevelId, request.Point, typeId: type.Id);
            tag.InListElements = false;
            tag.Extra["nc4.tagged"] = element.Id;
            tag.Extra["nc4.view"] = view.Id;
            tag.Extra["nc4.leader"] = request.Leader;
            if (request.Head is Vec3 head)
            {
                tag.Extra["vsa6.head"] = head.X.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "," + head.Y.ToString("R", System.Globalization.CultureInfo.InvariantCulture)
                    + "," + head.Z.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            }
            string? text = request.Target.ElementCategory == "OST_Rooms"
                ? element.Name + " " + (string?)element.Extra["nc1.number"]
                : element.Params.TryGetValue("Mark", out FakeParam? mark) ? mark.Display() : null;
            return new Nc4CreatedTag { Id = tag.Id, Text = text, Point = request.Point };
        }

        private double? Nc4WidthOf(FakeElement wall) =>
            Types.FirstOrDefault(t => t.Kind == TypeKind.Wall && t.FullName == wall.Name)?.Thickness;

        private static double Dot(XY point, XY axis) => (point.X * axis.X) + (point.Y * axis.Y);
    }
}
