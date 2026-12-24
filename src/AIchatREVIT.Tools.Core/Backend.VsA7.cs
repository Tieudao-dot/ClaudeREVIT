using System;
using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt vẽ shop, việc A7 (dò va chạm, <c>check_3d</c>): phần đọc Revit. CHỈ ĐỌC, không mở Transaction. Bản thật ở
    /// <c>Tools/RevitBackend.VsA7.cs</c>, bản giả ở <c>tests/…/Tools/FakeRevit.VsA7.cs</c>. Số đo là đơn vị nội bộ.
    /// </summary>
    public partial interface IRevitBackend
    {
        /// <summary>Mọi bản đặt file Revit liên kết trong mô hình đang mở (kể cả bản chưa nạp). Liên kết lồng trong liên kết không tính.</summary>
        IReadOnlyList<VsA7Link> VsA7Links();

        /// <summary>Mở một lượt soát: giữ khối đặc đã đọc trong lượt, đo thời gian đã dùng.</summary>
        IVsA7Session VsA7Open();
    }

    /// <summary>Một lượt soát va chạm. Mọi khối đặc / lưới tam giác trả về nằm trong hệ toạ độ của mô hình đang mở.</summary>
    public interface IVsA7Session : IDisposable
    {
        /// <summary>Thời gian đã trôi từ lúc mở lượt.</summary>
        TimeSpan Elapsed { get; }

        /// <summary>
        /// Phần tử (không phải loại) của mô hình đang mở (<paramref name="linkId"/> = 0) hoặc của một bản đặt liên kết đã nạp, thuộc các category
        /// <c>OST_…</c> cho trước (kèm mọi family mô hình nếu <paramref name="allFamilies"/>), hoặc theo <paramref name="ids"/> (khi có thì
        /// bỏ qua category). Hộp bao của phần tử ở hệ toạ độ của chính tài liệu đó (chưa đổi theo liên kết).
        /// </summary>
        IReadOnlyList<VsA7Element> Collect(long linkId, IReadOnlyList<string> ostCategories, bool allFamilies, IReadOnlyList<long>? ids);

        /// <summary>
        /// Tài liệu (0 = mô hình đang mở, khác 0 = bản đặt liên kết đã nạp) có workset của người dùng đang đóng: phần tử trong đó
        /// không được đọc, nên không được nói là sạch.
        /// </summary>
        bool HasClosedWorksets(long linkId);

        /// <summary>Quan hệ hiển nhiên đúng giữa hai phần tử CÙNG tài liệu (cùng bản đặt liên kết).</summary>
        VsA7Relation Related(long linkId, long a, long b);

        /// <summary>Phần giao khối đặc của hai phần tử (chỉ khi hai hộp bao gần nhau).</summary>
        VsA7Intersection Intersect(VsA7Element a, VsA7Element b);

        /// <summary>Lưới tam giác của phần tử để đo khoảng hở; null nếu phần tử không có khối.</summary>
        IReadOnlyList<VsA7Triangle>? Mesh(VsA7Element element);
    }

    /// <summary>Phép đổi toạ độ của một bản đặt liên kết (Revit: <c>GetTotalTransform</c>).</summary>
    public readonly struct VsA7Transform
    {
        public VsA7Transform(Vec3 origin, Vec3 basisX, Vec3 basisY, Vec3 basisZ)
        {
            Origin = origin;
            BasisX = basisX;
            BasisY = basisY;
            BasisZ = basisZ;
        }

        public static VsA7Transform Identity => new VsA7Transform(default, new Vec3(1, 0, 0), new Vec3(0, 1, 0), new Vec3(0, 0, 1));

        public Vec3 Origin { get; }

        public Vec3 BasisX { get; }

        public Vec3 BasisY { get; }

        public Vec3 BasisZ { get; }

        public Vec3 Apply(Vec3 p) => Origin + (BasisX * p.X) + (BasisY * p.Y) + (BasisZ * p.Z);
    }

    /// <summary>Một bản đặt file liên kết.</summary>
    public sealed class VsA7Link
    {
        public VsA7Link(long instanceId, string fileName, bool loaded)
        {
            InstanceId = instanceId;
            FileName = fileName;
            Loaded = loaded;
        }

        /// <summary>Id của <c>RevitLinkInstance</c> trong mô hình đang mở (khác 0).</summary>
        public long InstanceId { get; }

        public string FileName { get; }

        public bool Loaded { get; }

        public VsA7Transform Transform { get; set; } = VsA7Transform.Identity;

        /// <summary>File liên kết này lại liên kết (kiểu Attachment) file khác: phần lồng đó không được soát.</summary>
        public bool NestedLinks { get; set; }
    }

    /// <summary>Một phần tử đọc cho việc soát.</summary>
    public sealed class VsA7Element
    {
        public VsA7Element(long linkId, long id, ElementFacts facts)
        {
            LinkId = linkId;
            Id = id;
            Facts = facts;
        }

        /// <summary>0 = mô hình đang mở; khác 0 = id bản đặt liên kết.</summary>
        public long LinkId { get; }

        public long Id { get; }

        public ElementFacts Facts { get; }

        /// <summary>Tên category Revit hiển thị.</summary>
        public string Category { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        /// <summary>Hộp bao ở toạ độ tài liệu chứa phần tử; null khi không có hình.</summary>
        public ViewBox3? Box { get; set; }

        /// <summary>Phần tử đã bị phá dỡ ở một giai đoạn.</summary>
        public bool Demolished { get; set; }

        /// <summary>Thuộc một phương án thiết kế không phải phương án chính.</summary>
        public bool SecondaryOption { get; set; }
    }

    public enum VsA7Relation
    {
        None,

        /// <summary>Đã nối hình học (Join, hay đầu tường nối nhau, hay đã cắt nhau bằng lệnh cắt).</summary>
        Joined,

        /// <summary>Một bên là chủ của bên kia (cửa trong tường, lỗ mở, lan can trên cầu thang, tấm tường kính).</summary>
        Hosted,

        /// <summary>Cùng nằm trong một family lớn (thành phần lồng).</summary>
        PartOf,
    }

    /// <summary>Một khối giao (đơn vị nội bộ; hộp ở toạ độ mô hình đang mở).</summary>
    public sealed class VsA7Piece
    {
        public VsA7Piece(double volume, double area, ViewBox3 box)
        {
            Volume = volume;
            Area = area;
            Box = box;
        }

        public double Volume { get; }

        public double Area { get; }

        public ViewBox3 Box { get; }

        /// <summary>Bề rộng nhỏ nhất đo theo pháp tuyến các mặt phẳng của khối; null khi khối không có mặt phẳng.</summary>
        public double? Width { get; set; }
    }

    public sealed class VsA7Intersection
    {
        public VsA7Intersection(IReadOnlyList<VsA7Piece>? pieces, string? failure)
        {
            Pieces = pieces ?? new VsA7Piece[0];
            Failure = failure;
        }

        public static VsA7Intersection NoGeometry => new VsA7Intersection(null, "no solid geometry");

        public IReadOnlyList<VsA7Piece> Pieces { get; }

        /// <summary>Không soát được (không có khối đặc, hoặc Revit không tính được phần giao); null khi đã soát đủ.</summary>
        public string? Failure { get; }
    }

    public readonly struct VsA7Triangle
    {
        public VsA7Triangle(Vec3 a, Vec3 b, Vec3 c)
        {
            A = a;
            B = b;
            C = c;
        }

        public Vec3 A { get; }

        public Vec3 B { get; }

        public Vec3 C { get; }
    }
}
