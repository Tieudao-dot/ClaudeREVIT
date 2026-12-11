using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Đợt LV1, luồng L3 "Nhìn 3D": phần giả của hộp bao ba chiều, view 3D (máy ảnh, hộp cắt, ẩn nhóm, kiểu hiển thị), chụp góc 3D tạm
    /// và tóm tắt hình học. Trạng thái view 3D nằm ở <see cref="FakeElement.Extra"/> (khoá <c>lv1l3.*</c>, chữ) nên có trong
    /// <see cref="Fingerprint"/> và hoàn tác giả. Hộp bao của phần tử suy từ toạ độ giả: XY từ điểm đầu / cuối / biên, Z từ tầng gốc,
    /// tầng đỉnh hoặc chiều cao (tường), 150 mm dưới mặt sàn (sàn), 3 000 mm (phần tử khác).
    /// </summary>
    internal sealed partial class FakeRevit
    {
        /// <summary>Các góc đã chụp (theo thứ tự), kèm cỡ và thư mục.</summary>
        public List<(Lv1L3AngleShot Shot, int PixelSize, string Folder)> Lv1L3Shots { get; } = new List<(Lv1L3AngleShot, int, string)>();

        /// <summary>Lần chụp thứ mấy (đếm từ 1) thì ném lỗi Revit giả; null = không lỗi.</summary>
        public int? Lv1L3FailAtShot { get; set; }

        private readonly List<(long Joined, long Other, string Role)> _lv1l3Joins = new List<(long, long, string)>();

        /// <summary>Dựng mô hình ban đầu: hai phần tử nối hình học; <paramref name="firstCutsSecond"/>: phần tử thứ nhất cắt phần tử thứ hai.</summary>
        public void Lv1L3Join(FakeElement first, FakeElement second, bool firstCutsSecond)
        {
            _lv1l3Joins.Add((first.Id, second.Id, firstCutsSecond ? "cuts" : "cut_by"));
            _lv1l3Joins.Add((second.Id, first.Id, firstCutsSecond ? "cut_by" : "cuts"));
        }

        /// <summary>Số phần tử nối giả thêm để thử trần danh sách của <c>inspect_element</c>.</summary>
        public void Lv1L3JoinMany(FakeElement element, IEnumerable<FakeElement> others)
        {
            foreach (FakeElement other in others)
            {
                _lv1l3Joins.Add((element.Id, other.Id, "joined"));
            }
        }

        public static readonly HashSet<string> Lv1L3ModelCategories = new HashSet<string>(StringComparer.Ordinal)
        {
            "Walls", "Floors", "Roofs", "Columns", "Structural Columns", "Structural Framing", "Stairs", "Doors", "Windows", "Ceilings", "Generic Models", "Furniture",
        };

        // ---------------- IRevitBackend ----------------

        public ViewBox3? GetLv1L3ModelBox()
        {
            Touch("GetLv1L3ModelBox");
            return ViewBox3.Union(_elements.Where(e => !e.IsType && Lv1L3ModelCategories.Contains(e.Category)).Select(Lv1L3BoxOf).Where(b => b != null).Select(b => b!));
        }

        public ViewBox3 GetLv1L3ElementsBox(IReadOnlyList<long> ids)
        {
            Touch("GetLv1L3ElementsBox");
            var boxes = new List<ViewBox3>();
            foreach (long id in ids)
            {
                FakeElement element = Find(id) ?? throw new ToolException("Element " + id + " does not exist in the model.");
                ViewBox3? box = element.IsType ? null : Lv1L3BoxOf(element);
                if (box == null)
                {
                    throw new ToolException("Element " + id + " has no 3D shape.");
                }

                boxes.Add(box);
            }

            return ViewBox3.Union(boxes)!;
        }

        public void ExportLv1L3Angle(Lv1L3AngleShot shot, int pixelSize, string folder)
        {
            Touch("ExportLv1L3Angle");
            // Như Revit thật: Transaction tạm luôn huỷ (RunExport kiểm mô hình không đổi).
            RunWrite("get_view_image", WriteScope.ExportTemporaryTransaction, writer =>
            {
                Lv1L3Shots.Add((shot, pixelSize, folder));
                if (Lv1L3FailAtShot.HasValue && Lv1L3Shots.Count == Lv1L3FailAtShot.Value)
                {
                    throw new ToolException("Revit giả không chụp được góc " + shot.AngleName + ".");
                }

                int height = Math.Max(1, (int)Math.Round(pixelSize * Nc6AspectRatio));
                File.WriteAllBytes(Path.Combine(folder, "angle - " + shot.AngleName + ".png"), Nc6Png(pixelSize, height));
                return true;
            });
        }

        public Lv1L3Inspection InspectLv1L3Element(long elementId)
        {
            Touch("InspectLv1L3Element");
            FakeElement element = Find(elementId) ?? throw new ToolException("Element " + elementId + " does not exist in the model.");
            if (element.IsType || !Lv1L3ModelCategories.Contains(element.Category))
            {
                throw new ToolException("Element " + elementId + " is a " + element.Category + ", not a model element with a shape.");
            }

            ViewBox3? box = Lv1L3BoxOf(element);
            var info = new Lv1L3Inspection { Id = element.Id, Category = element.Category, Name = element.Name, Box = box };
            if (element.LevelId.HasValue)
            {
                info.LevelName = Level(element.LevelId.Value).Name;
            }

            if (element.TopLevelId.HasValue)
            {
                info.TopLevelName = Level(element.TopLevelId.Value).Name;
            }

            if (box != null)
            {
                Vec3 size = box.Max - box.Min;
                if (element.Category == "Walls")
                {
                    double length = element.Start.DistanceTo(element.End);
                    double thickness = element.TypeId.HasValue && Types.FirstOrDefault(t => t.Id == element.TypeId.Value) is TypeInfo type ? type.Thickness ?? Mm(200) : Mm(200);
                    info.Volume = length * thickness * size.Z;
                    info.FaceCount = 6;
                    info.LargestFaceArea = length * size.Z;
                    double dx = element.End.X - element.Start.X;
                    double dy = element.End.Y - element.Start.Y;
                    info.LargestFaceNormal = new Vec3(dy, -dx, 0).Normalized();
                }
                else
                {
                    info.Volume = size.X * size.Y * size.Z;
                    info.FaceCount = 6;
                    info.LargestFaceArea = Math.Max(size.X * size.Y, Math.Max(size.X * size.Z, size.Y * size.Z));
                    info.LargestFaceNormal = size.X * size.Y >= info.LargestFaceArea ? new Vec3(0, 0, 1) : new Vec3(1, 0, 0);
                }
            }

            List<(long Joined, long Other, string Role)> joins = _lv1l3Joins.Where(j => j.Joined == elementId).ToList();
            info.JoinedTotal = joins.Count;
            info.Joined = joins.Take(ToolLimits.MaxInspectJoined)
                .Select(j => Find(j.Other)).Where(o => o != null)
                .Select(o => new Lv1L3Joined(o!.Id, o.Category, o.Name, joins.First(j => j.Other == o.Id).Role)).ToList();
            info.Cuts = joins.Where(j => j.Role == "cuts").Select(j => j.Other).ToList();
            info.CutBy = joins.Where(j => j.Role == "cut_by").Select(j => j.Other).ToList();
            if (element.Extra.TryGetValue("lv1l3.materials", out object? materials) && materials is string text && text.Length > 0)
            {
                info.Materials = text.Split('|');
            }

            return info;
        }

        // ---------------- IRevitWriter ----------------

        public Lv1L3ViewResult SetLv1L3View3D(Lv1L3ViewSetup setup)
        {
            WriteOp();
            FakeElement view;
            bool created = false;
            if (setup.ViewId.HasValue)
            {
                view = Find(setup.ViewId.Value) ?? throw new ToolException("View " + setup.ViewId.Value + " is not a 3D view any more.");
                if (Nc3KindOf(view) != Nc3ViewKind.ThreeD)
                {
                    throw new ToolException("View " + setup.ViewId.Value + " is not a 3D view any more.");
                }

                if (view.Extra.TryGetValue("lv1l3.locked", out object? locked) && locked is true)
                {
                    throw new ToolException("The 3D view \"" + view.Name + "\" is locked in Revit.");
                }
            }
            else
            {
                Type(setup.NewViewTypeId, TypeKind.View3D);
                string name = setup.NewName ?? Nc3FreeName(Nc3ViewKind.ThreeD, "3D View", " {0}", startAt: 1, alwaysNumber: true);
                view = Nc3NewView(Nc3ViewKind.ThreeD, name, null);
                view.Extra["lv1l3.persp"] = setup.Perspective;
                created = true;
            }

            if (setup.Orientation != null)
            {
                view.Extra["lv1l3.eye"] = Lv1L3Text(setup.Orientation.Eye);
                view.Extra["lv1l3.up"] = Lv1L3Text(setup.Orientation.Up);
                view.Extra["lv1l3.forward"] = Lv1L3Text(setup.Orientation.Forward);
            }

            if (setup.SectionBox != null)
            {
                view.Extra["lv1l3.box.min"] = Lv1L3Text(setup.SectionBox.Min);
                view.Extra["lv1l3.box.max"] = Lv1L3Text(setup.SectionBox.Max);
            }
            else if (setup.SectionBoxOff)
            {
                view.Extra.Remove("lv1l3.box.min");
                view.Extra.Remove("lv1l3.box.max");
            }

            var skipped = new List<string>();
            HashSet<string> hidden = Lv1L3HiddenOf(view);
            var hiddenNow = new List<Lv1L3Category>();
            var shownNow = new List<Lv1L3Category>();
            bool templated = view.Extra.TryGetValue("lv1l3.template", out object? template) && template is true;
            foreach (Lv1L3Category category in setup.Hide)
            {
                if (templated)
                {
                    skipped.Add(Lv1L3Categories.NameOf(category) + ": cannot be hidden in this view (a view template or the category itself does not allow it).");
                    continue;
                }

                hidden.Add(Lv1L3Categories.NameOf(category));
                hiddenNow.Add(category);
            }

            foreach (Lv1L3Category category in setup.Unhide)
            {
                if (templated)
                {
                    skipped.Add(Lv1L3Categories.NameOf(category) + ": cannot be shown in this view (a view template or the category itself does not allow it).");
                    continue;
                }

                hidden.Remove(Lv1L3Categories.NameOf(category));
                shownNow.Add(category);
            }

            view.Extra["lv1l3.hidden"] = string.Join(",", hidden.OrderBy(h => h, StringComparer.Ordinal));
            if (setup.Style.HasValue)
            {
                view.Extra["lv1l3.style"] = Lv1L3Categories.NameOf(setup.Style.Value);
            }

            var result = new Lv1L3ViewResult
            {
                Id = view.Id,
                Name = view.Name,
                Created = created,
                IsPerspective = view.Extra.TryGetValue("lv1l3.persp", out object? persp) && persp is true,
                Hidden = hiddenNow,
                Unhidden = shownNow,
                Skipped = skipped,
                Style = setup.Style,
            };
            if (view.Extra.ContainsKey("lv1l3.box.min"))
            {
                result.SectionBoxActive = true;
                result.SectionBox = new ViewBox3(Lv1L3Parse((string)view.Extra["lv1l3.box.min"]!), Lv1L3Parse((string)view.Extra["lv1l3.box.max"]!));
            }

            if (view.Extra.ContainsKey("lv1l3.eye"))
            {
                result.Eye = Lv1L3Parse((string)view.Extra["lv1l3.eye"]!);
            }

            return result;
        }

        // ---------------- đọc trạng thái view cho test ----------------

        public Vec3? Lv1L3Forward(FakeElement view) => view.Extra.TryGetValue("lv1l3.forward", out object? v) ? Lv1L3Parse((string)v!) : (Vec3?)null;

        public Vec3? Lv1L3Eye(FakeElement view) => view.Extra.TryGetValue("lv1l3.eye", out object? v) ? Lv1L3Parse((string)v!) : (Vec3?)null;

        public Vec3? Lv1L3Up(FakeElement view) => view.Extra.TryGetValue("lv1l3.up", out object? v) ? Lv1L3Parse((string)v!) : (Vec3?)null;

        public ViewBox3? Lv1L3SectionBox(FakeElement view) => view.Extra.ContainsKey("lv1l3.box.min")
            ? new ViewBox3(Lv1L3Parse((string)view.Extra["lv1l3.box.min"]!), Lv1L3Parse((string)view.Extra["lv1l3.box.max"]!))
            : null;

        public HashSet<string> Lv1L3HiddenOf(FakeElement view) =>
            new HashSet<string>(view.Extra.TryGetValue("lv1l3.hidden", out object? v) && v is string s && s.Length > 0 ? s.Split(',') : new string[0], StringComparer.Ordinal);

        // ---------------- hộp bao giả ----------------

        private ViewBox3? Lv1L3BoxOf(FakeElement element)
        {
            var points = new List<XY> { element.Start, element.End };
            points.AddRange(element.Boundary);
            if (points.All(p => p.X == 0 && p.Y == 0) && element.Boundary.Count == 0 && element.Category != "Columns" && element.Category != "Structural Columns")
            {
                return null;
            }

            double baseZ = element.LevelId.HasValue ? Level(element.LevelId.Value).Elevation : 0;
            if (element.Params.TryGetValue("Base Offset", out FakeParam? offset) && offset.Value is double baseOffset)
            {
                baseZ += baseOffset;
            }

            baseZ += element.Z;
            double bottom = baseZ;
            double top;
            if (element.TopLevelId.HasValue)
            {
                top = Level(element.TopLevelId.Value).Elevation + element.Z;
            }
            else if (element.Category == "Walls")
            {
                top = baseZ + element.Value;
            }
            else if (element.Category == "Floors")
            {
                top = baseZ + element.Value;
                bottom = top - Mm(150);
            }
            else
            {
                top = baseZ + Mm(3000);
            }

            return new ViewBox3(
                new Vec3(points.Min(p => p.X), points.Min(p => p.Y), bottom),
                new Vec3(points.Max(p => p.X), points.Max(p => p.Y), top));
        }

        private static string Lv1L3Text(Vec3 v) =>
            v.X.ToString("R", CultureInfo.InvariantCulture) + "," + v.Y.ToString("R", CultureInfo.InvariantCulture) + "," + v.Z.ToString("R", CultureInfo.InvariantCulture);

        private static Vec3 Lv1L3Parse(string text)
        {
            string[] parts = text.Split(',');
            return new Vec3(double.Parse(parts[0], CultureInfo.InvariantCulture), double.Parse(parts[1], CultureInfo.InvariantCulture), double.Parse(parts[2], CultureInfo.InvariantCulture));
        }
    }
}
