using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M5: phần giả của đặt family gắn chủ và thư viện family.
    /// <para>
    /// Thư viện giả là thư mục tạm thật trên đĩa (test dựng lúc chạy, xem <see cref="M5Library"/>); file ".rfa" giả là file chữ, mỗi dòng
    /// <c>khoá=giá trị</c>: <c>format=2024</c> (đời Revit đã lưu; thiếu = Revit không đọc được), <c>category=Furniture</c>,
    /// <c>placement=hosted|work_plane|one_level|two_levels</c>, <c>types=A|B</c>. Không có file family thật của Autodesk nào.
    /// </para>
    /// <para>
    /// Nạp family tạo một phần tử "family" (loại, không hiện trong list_elements) và một phần tử cho mỗi loại, rồi thêm loại vào
    /// <see cref="Types"/>. <see cref="Types"/> không nằm trong ảnh chụp hoàn tác của Revit giả (file chung), nên sau Ctrl+Z test gọi
    /// <see cref="M5SyncTypes"/> (các hàm đọc của M5 tự gọi) để bỏ loại của family đã mất.
    /// </para>
    /// </summary>
    internal sealed partial class FakeRevit
    {
        private readonly FamilyLibrarySession _m5Library = new FamilyLibrarySession();

        private readonly HashSet<long> _m5LoadedTypeIds = new HashSet<long>();

        /// <summary>Thư mục thư viện Revit giả khai trên máy (Options › File Locations › Places).</summary>
        public List<LibraryRoot> M5LibraryRoots { get; } = new List<LibraryRoot>();

        /// <summary>Đường dẫn đầy đủ của các file Revit giả đã nạp, theo thứ tự.</summary>
        public List<string> M5LoadedFiles { get; } = new List<string>();

        public FamilyLibrarySession FamilyLibrary => _m5Library;

        public IReadOnlyList<LibraryRoot> GetLibraryRoots()
        {
            Touch("GetLibraryRoots");
            return M5LibraryRoots.ToList();
        }

        public FamilyFileVersion ReadFamilyFileVersion(string fullPath)
        {
            Touch("ReadFamilyFileVersion");
            Dictionary<string, string> info = M5ReadFile(fullPath);
            if (!info.TryGetValue("format", out string? format))
            {
                return new FamilyFileVersion(false, null, false);
            }

            bool later = int.TryParse(format, NumberStyles.Integer, CultureInfo.InvariantCulture, out int year) && year > 2025;
            return new FamilyFileVersion(true, format, later);
        }

        public IReadOnlyList<string> GetLoadedFamilyNames()
        {
            Touch("GetLoadedFamilyNames");
            M5SyncTypes();
            return Types.Where(t => t.Kind == TypeKind.Family || t.Kind == TypeKind.Door || t.Kind == TypeKind.Window || t.Kind == TypeKind.Column)
                .Select(t => t.FamilyName)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public IReadOnlyList<PlacementHost?> DescribePlacementHosts(IReadOnlyList<long> ids)
        {
            Touch("DescribePlacementHosts");
            return ids.Select(id => Find(id) is FakeElement element ? M5Host(element) : null).ToList();
        }

        public CreatedHostedInstance PlaceHostedInstance(HostedInstanceRequest request)
        {
            WriteOp();
            TypeInfo type = Types.First(t => t.Id == request.TypeId);
            FakeElement host = Find(request.HostId) ?? throw new ToolException("Element " + request.HostId + " no longer exists.");
            PlacementHost described = M5Host(host);
            XY point;
            double z;
            if (described.Kind == PlacementHostKind.Wall)
            {
                double t = described.Length == 0 ? 0 : request.Along / described.Length;
                point = new XY(host.Start.X + ((host.End.X - host.Start.X) * t), host.Start.Y + ((host.End.Y - host.Start.Y) * t));
                z = described.BaseZ + request.AboveBase;
            }
            else
            {
                point = request.Point;
                z = M5LevelZ(host) + host.Value;
            }

            var instance = new FakeElement
            {
                Id = _nextId++,
                Category = type.Category,
                Name = type.FullName,
                LevelId = host.LevelId,
                HostId = host.Id,
                Start = point,
                Z = z,
            };
            instance.Params["Rotation"] = new FakeParam(ParameterKind.Angle, true, request.Rotation);
            if (described.Kind == PlacementHostKind.Wall)
            {
                instance.Extra["m5.side"] = request.Side == HostFaceSide.Exterior ? "exterior" : "interior";
            }

            instance.Extra["m5.placement"] = request.Placement.ToString();
            Add(instance);
            return new CreatedHostedInstance { Id = instance.Id, Location = point, Z = z };
        }

        public LoadedFamily LoadLibraryFamily(FamilyLoadRequest request)
        {
            WriteOp();
            Dictionary<string, string> info = M5ReadFile(request.FullPath);
            string category = info.TryGetValue("category", out string? c) ? c : "Generic Models";
            PlacementKind placement = M5Placement(info.TryGetValue("placement", out string? p) ? p : null);
            List<string> inFile = (info.TryGetValue("types", out string? t) ? t : request.FamilyName).Split('|').Where(n => n.Length > 0).ToList();
            var wanted = new List<string>();
            foreach (string name in request.TypeNames)
            {
                string actual = inFile.FirstOrDefault(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase))
                    ?? throw new ToolException("Type \"" + name + "\" was not found in family \"" + request.FamilyName + "\". Nothing was changed.");
                wanted.Add(actual);
            }

            if (wanted.Count == 0)
            {
                wanted.AddRange(inFile);
            }

            var family = new FakeElement { Id = _nextId++, Category = category, Name = request.FamilyName, IsType = true, InListElements = false };
            family.Extra["m5.family"] = Path.GetFileName(request.FullPath);
            Add(family);
            TypeKind kind = category == "Doors" ? TypeKind.Door : category == "Windows" ? TypeKind.Window
                : category == "Columns" || category == "Structural Columns" ? TypeKind.Column : TypeKind.Family;
            var added = new List<TypeInfo>();
            foreach (string name in wanted)
            {
                var typeElement = new FakeElement { Id = _nextId++, Category = category, Name = request.FamilyName + ": " + name, IsType = true, TypeId = family.Id, InListElements = false };
                Add(typeElement);
                added.Add(new TypeInfo(typeElement.Id, kind, request.FamilyName, name, category) { Placement = placement });
            }

            // Thêm loại sau cùng: lỗi giữa chừng đã ném ở trên, nên Types không giữ loại của lần nạp bị rollback.
            Types.AddRange(added);
            foreach (TypeInfo type in added)
            {
                _m5LoadedTypeIds.Add(type.Id);
            }

            M5LoadedFiles.Add(request.FullPath);
            return new LoadedFamily
            {
                Id = family.Id,
                FamilyName = request.FamilyName,
                Category = category,
                Placement = placement,
                TypeNames = wanted.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList(),
            };
        }

        /// <summary>Bỏ khỏi <see cref="Types"/> loại của family đã nạp mà phần tử loại không còn (sau Ctrl+Z, rollback).</summary>
        public void M5SyncTypes()
        {
            foreach (long id in _m5LoadedTypeIds.ToList())
            {
                if (Find(id) == null)
                {
                    Types.RemoveAll(t => t.Id == id);
                    _m5LoadedTypeIds.Remove(id);
                }
            }
        }

        /// <summary>Thêm sàn (Floors) hay trần (Ceilings) giả có biên (mm) trên tầng 1, cao độ mặt đặt so với tầng (mm).</summary>
        public FakeElement M5AddSlab(string category, IEnumerable<XY> boundaryMm, double offsetMm = 0)
        {
            FakeElement slab = AddElement(category, category == "Ceilings" ? "Compound Ceiling: 600 x 600mm Grid" : "Floor: Generic 150mm", 1);
            slab.Boundary = boundaryMm.Select(p => new XY(Mm(p.X), Mm(p.Y))).ToList();
            slab.Value = Mm(offsetMm);
            return slab;
        }

        /// <summary>Đánh dấu một tường giả là tường cong.</summary>
        public void M5MakeCurved(FakeElement wall) => wall.Extra["m5.curved"] = true;

        private PlacementHost M5Host(FakeElement element)
        {
            switch (element.Category)
            {
                case "Walls":
                    double height = element.Value > 0 ? element.Value
                        : element.Params.TryGetValue("Unconnected Height", out FakeParam? h) && h.Value is double hv ? hv : 0;
                    double baseOffset = element.Params.TryGetValue("Base Offset", out FakeParam? b) && b.Value is double bv ? bv : 0;
                    return new PlacementHost(element.Id, PlacementHostKind.Wall, "Walls")
                    {
                        Start = element.Start,
                        End = element.End,
                        Length = element.Start.DistanceTo(element.End),
                        IsCurved = element.Extra.ContainsKey("m5.curved"),
                        Height = height,
                        BaseZ = M5LevelZ(element) + baseOffset,
                    };
                case "Floors":
                case "Ceilings":
                    return new PlacementHost(element.Id, element.Category == "Floors" ? PlacementHostKind.Floor : PlacementHostKind.Ceiling, element.Category)
                    {
                        Faces = new IReadOnlyList<IReadOnlyList<XY>>[] { new IReadOnlyList<XY>[] { element.Boundary.ToList() } },
                    };
                default:
                    return new PlacementHost(element.Id, PlacementHostKind.Other, element.Category);
            }
        }

        private double M5LevelZ(FakeElement element) =>
            element.LevelId.HasValue ? Levels.FirstOrDefault(l => l.Id == element.LevelId.Value)?.Elevation ?? 0 : 0;

        private static PlacementKind M5Placement(string? text)
        {
            switch (text)
            {
                case "hosted": return PlacementKind.Hosted;
                case "work_plane": return PlacementKind.WorkPlane;
                case "one_level": return PlacementKind.OneLevel;
                case "two_levels": return PlacementKind.TwoLevels;
                default: return PlacementKind.Other;
            }
        }

        /// <summary>Đọc tối đa 4 KB đầu của file giả (file lớn trong test là file thưa toàn số 0).</summary>
        private static Dictionary<string, string> M5ReadFile(string fullPath)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            byte[] buffer = new byte[4096];
            int read;
            try
            {
                using (var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    read = stream.Read(buffer, 0, buffer.Length);
                }
            }
            catch (IOException)
            {
                return result;
            }

            foreach (string line in Encoding.UTF8.GetString(buffer, 0, read).Split('\n'))
            {
                int eq = line.IndexOf('=');
                if (eq > 0)
                {
                    result[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                }
            }

            return result;
        }
    }

    /// <summary>
    /// Đợt nâng cấp 2, bước M5: thư viện family giả trong thư mục tạm ngẫu nhiên (test tự xoá khi xong: <see cref="Dispose"/>).
    /// </summary>
    internal sealed class M5Library : IDisposable
    {
        public M5Library(string name = "Metric Library")
        {
            Name = name;
            Root = Path.Combine(Path.GetTempPath(), "aichat-m5-lib-" + Guid.NewGuid().ToString("N").Substring(0, 12));
            Directory.CreateDirectory(Root);
        }

        public string Name { get; }

        public string Root { get; }

        public LibraryRoot AsRoot => new LibraryRoot(Name, Root);

        /// <summary>Ghi một file family giả (đường dẫn tương đối dùng '/'). Trả đường dẫn đầy đủ.</summary>
        public string Add(string relativePath, string category = "Furniture", string placement = "one_level", string types = "Standard", string? format = "2024")
        {
            string full = Path.Combine(Root, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            var text = new StringBuilder();
            if (format != null)
            {
                text.Append("format=").Append(format).Append('\n');
            }

            text.Append("category=").Append(category).Append('\n')
                .Append("placement=").Append(placement).Append('\n')
                .Append("types=").Append(types).Append('\n');
            File.WriteAllText(full, text.ToString());
            return full;
        }

        /// <summary>Đăng ký thư viện với Revit giả.</summary>
        public M5Library On(FakeRevit revit)
        {
            revit.M5LibraryRoots.Add(AsRoot);
            return this;
        }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(Root))
                {
                    Directory.Delete(Root, true);
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
