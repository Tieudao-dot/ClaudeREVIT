using System;
using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Đợt nâng cấp N6: đọc mới của Revit (chụp ảnh view, đọc hình của file CAD đã link / nhập).</summary>
    public partial interface IRevitBackend
    {
        /// <summary>
        /// Chụp view <paramref name="viewId"/> thành ảnh PNG, cạnh dài <paramref name="pixelSize"/> điểm ảnh, vào thư mục
        /// <paramref name="folder"/> (đã tạo, rỗng, riêng cho lần chụp này). Revit tự đặt tên file; bên gọi đọc file PNG trong thư
        /// mục rồi xoá cả thư mục. Không mở Transaction. Lỗi của Revit ném <see cref="ToolException"/> (câu tiếng Anh).
        /// </summary>
        void ExportNc6ViewImage(long viewId, int pixelSize, string folder);

        /// <summary>Các file CAD đã link hoặc nhập vào dự án (mỗi lần đặt một <c>ImportInstance</c>), kèm tên lớp.</summary>
        IReadOnlyList<Nc6CadImport> GetNc6CadImports();

        /// <summary>
        /// Hình của một file CAD: từng phần (thường một) gồm phép đặt vào dự án và các nét theo toạ độ riêng của phần đó. Đọc tối
        /// đa <paramref name="maxCurves"/> nét; nhiều hơn thì <see cref="Nc6CadGeometry.Truncated"/>.
        /// </summary>
        Nc6CadGeometry ReadNc6CadGeometry(long importId, int maxCurves);
    }

    /// <summary>Một điểm 3D, đơn vị dài nội bộ.</summary>
    public struct Nc6Point
    {
        public Nc6Point(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public double X { get; }

        public double Y { get; }

        public double Z { get; }
    }

    /// <summary>
    /// Phép đặt file CAD vào dự án (như <c>Transform</c> của Revit): điểm gốc và ba trục, đơn vị nội bộ. Điểm trong file CAD
    /// đổi ra toạ độ dự án bằng <see cref="Apply"/> (hàm thuần, test được không cần Revit).
    /// </summary>
    public sealed class Nc6Transform
    {
        public Nc6Transform(Nc6Point origin, Nc6Point basisX, Nc6Point basisY, Nc6Point basisZ)
        {
            Origin = origin;
            BasisX = basisX;
            BasisY = basisY;
            BasisZ = basisZ;
        }

        public static Nc6Transform Identity { get; } =
            new Nc6Transform(new Nc6Point(0, 0, 0), new Nc6Point(1, 0, 0), new Nc6Point(0, 1, 0), new Nc6Point(0, 0, 1));

        public Nc6Point Origin { get; }

        public Nc6Point BasisX { get; }

        public Nc6Point BasisY { get; }

        public Nc6Point BasisZ { get; }

        public Nc6Point Apply(Nc6Point p) => new Nc6Point(
            Origin.X + (p.X * BasisX.X) + (p.Y * BasisY.X) + (p.Z * BasisZ.X),
            Origin.Y + (p.X * BasisX.Y) + (p.Y * BasisY.Y) + (p.Z * BasisZ.Y),
            Origin.Z + (p.X * BasisX.Z) + (p.Y * BasisY.Z) + (p.Z * BasisZ.Z));

        /// <summary>Hệ số phóng của phép đặt theo mặt bằng (độ dài trục X), để đổi bán kính đường tròn.</summary>
        public double PlanScale => Math.Sqrt((BasisX.X * BasisX.X) + (BasisX.Y * BasisX.Y));
    }

    /// <summary>Một file CAD đã đặt trong dự án.</summary>
    public sealed class Nc6CadImport
    {
        public Nc6CadImport(long id, string name, bool isLinked)
        {
            Id = id;
            Name = name ?? string.Empty;
            IsLinked = isLinked;
        }

        public long Id { get; }

        /// <summary>Tên file CAD (vd "Mat bang tang 1.dwg") như Revit hiện trong Manage Links / Visibility.</summary>
        public string Name { get; }

        /// <summary>Đã link (true) hay nhập hẳn vào dự án (false).</summary>
        public bool IsLinked { get; }

        /// <summary>Tầng gắn với file CAD (nếu có).</summary>
        public long? LevelId { get; set; }

        /// <summary>File CAD chỉ nằm trong một view (nhập "Current view only"): tên view đó; null nếu hiện ở mọi view.</summary>
        public string? OwnerViewName { get; set; }

        /// <summary>Cao độ đặt file (toạ độ Z nội bộ của điểm gốc file).</summary>
        public double Elevation { get; set; }

        /// <summary>Tên các lớp (layer) của file.</summary>
        public IReadOnlyList<string> Layers { get; set; } = new string[0];
    }

    /// <summary>Loại nét CAD.</summary>
    public enum Nc6CurveKind
    {
        /// <summary>Đoạn thẳng: hai điểm.</summary>
        Line,

        /// <summary>Cung tròn: điểm đầu, điểm giữa, điểm cuối.</summary>
        Arc,

        /// <summary>Đường tròn kín: một điểm (tâm) và <see cref="Nc6CadCurve.Radius"/>.</summary>
        Circle,

        /// <summary>Đường gấp khúc (polyline của CAD, hoặc đường cong khác Revit chia thành đoạn thẳng): các đỉnh nối nhau.</summary>
        Polyline,
    }

    /// <summary>Một nét của file CAD, toạ độ riêng của file (trước phép đặt), đơn vị nội bộ.</summary>
    public sealed class Nc6CadCurve
    {
        public Nc6CadCurve(string layer, Nc6CurveKind kind, IReadOnlyList<Nc6Point> points, double radius = 0, bool approximated = false)
        {
            Layer = layer ?? string.Empty;
            Kind = kind;
            Points = points ?? throw new ArgumentNullException(nameof(points));
            Radius = radius;
            Approximated = approximated;
        }

        public string Layer { get; }

        public Nc6CurveKind Kind { get; }

        public IReadOnlyList<Nc6Point> Points { get; }

        public double Radius { get; }

        /// <summary>Đường cong không phải đoạn thẳng / cung (spline, ellipse…) đã được chia thành đoạn thẳng.</summary>
        public bool Approximated { get; }
    }

    /// <summary>Một phần hình của file CAD: phép đặt vào dự án và các nét theo toạ độ riêng của phần.</summary>
    public sealed class Nc6CadPart
    {
        public Nc6CadPart(Nc6Transform transform, IReadOnlyList<Nc6CadCurve> curves)
        {
            Transform = transform ?? throw new ArgumentNullException(nameof(transform));
            Curves = curves ?? throw new ArgumentNullException(nameof(curves));
        }

        public Nc6Transform Transform { get; }

        public IReadOnlyList<Nc6CadCurve> Curves { get; }
    }

    /// <summary>Hình của một file CAD.</summary>
    public sealed class Nc6CadGeometry
    {
        public Nc6CadGeometry(IReadOnlyList<Nc6CadPart> parts, bool truncated)
        {
            Parts = parts ?? throw new ArgumentNullException(nameof(parts));
            Truncated = truncated;
        }

        public IReadOnlyList<Nc6CadPart> Parts { get; }

        /// <summary>File có nhiều nét hơn số được đọc.</summary>
        public bool Truncated { get; }
    }
}
