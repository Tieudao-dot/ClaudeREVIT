using System;
using System.Collections.Generic;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Đợt LV1, luồng L3 "Nhìn 3D" (11/12/2026): phần đọc Revit mới (hộp bao, ảnh góc 3D, tóm tắt hình học phần tử).</summary>
    public partial interface IRevitBackend
    {
        /// <summary>Hộp bao ba chiều của mọi phần tử mô hình (tường, sàn, mái, cột…), hoặc null khi mô hình chưa có gì. Đơn vị nội bộ.</summary>
        ViewBox3? GetLv1L3ModelBox();

        /// <summary>
        /// Hộp bao ba chiều của các phần tử đã có (mọi id phải là phần tử mô hình có hình). Id sai hoặc phần tử không có hình thì ném
        /// <see cref="ToolException"/> kèm id đó.
        /// </summary>
        ViewBox3 GetLv1L3ElementsBox(IReadOnlyList<long> ids);

        /// <summary>
        /// Chụp một góc 3D: dựng view 3D tạm (trục đo), đặt máy ảnh và hộp cắt, ẩn nhóm phần tử rồi xuất PNG vào <paramref name="folder"/>,
        /// sau đó huỷ hết (Transaction tạm luôn rollback: mô hình và danh sách view không đổi, không có bước Ctrl+Z). Không hỏi người dùng:
        /// việc hỏi nằm ở <c>get_view_image</c> (<see cref="ViewImagePolicy"/>).
        /// </summary>
        void ExportLv1L3Angle(Lv1L3AngleShot shot, int pixelSize, string folder);

        /// <summary>Tóm tắt hình học một phần tử (<c>inspect_element</c>). Id không phải phần tử mô hình thì ném <see cref="ToolException"/>.</summary>
        Lv1L3Inspection InspectLv1L3Element(long elementId);
    }

    /// <summary>Đợt LV1, luồng L3: thao tác ghi view 3D (chạy bên trong <see cref="IRevitBackend.RunWrite{T}"/>).</summary>
    public partial interface IRevitWriter
    {
        /// <summary>Tạo hoặc chỉnh view 3D: máy ảnh, hộp cắt, ẩn nhóm phần tử, kiểu hiển thị.</summary>
        Lv1L3ViewResult SetLv1L3View3D(Lv1L3ViewSetup setup);
    }

    /// <summary>Nhóm phần tử Claude gọi tên để ẩn trong view 3D (<c>hide</c>). Thứ tự = thứ tự trong <see cref="Lv1L3Categories.Names"/>.</summary>
    public enum Lv1L3Category
    {
        Roofs,
        Ceilings,
        Floors,
        Walls,
        Doors,
        Windows,
        Columns,
        Beams,
        Stairs,
        Railings,
        Furniture,
        Rooms,
        Grids,
        Levels,
    }

    /// <summary>Tên nhóm phần tử và tên kiểu hiển thị Claude dùng.</summary>
    public static class Lv1L3Categories
    {
        public static readonly IReadOnlyList<string> Names = new[]
        {
            "roofs", "ceilings", "floors", "walls", "doors", "windows", "columns", "beams", "stairs", "railings", "furniture", "rooms", "grids", "levels",
        };

        public static Lv1L3Category Parse(string name)
        {
            int index = Array.IndexOf(Names.ToArray(), name);
            if (index < 0)
            {
                throw new ToolException("Unknown category \"" + name + "\". Use one of: " + string.Join(", ", Names) + ".");
            }

            return (Lv1L3Category)index;
        }

        public static string NameOf(Lv1L3Category category) => Names[(int)category];

        /// <summary>Tên kiểu hiển thị (<c>style</c>) theo thứ tự <see cref="Lv1L3Style"/>.</summary>
        public static readonly IReadOnlyList<string> StyleNames = new[] { "wireframe", "hidden_line", "shaded", "shaded_edges", "realistic" };

        public static Lv1L3Style ParseStyle(string name)
        {
            int index = Array.IndexOf(StyleNames.ToArray(), name);
            if (index < 0)
            {
                throw new ToolException("Unknown style \"" + name + "\". Use one of: " + string.Join(", ", StyleNames) + ".");
            }

            return (Lv1L3Style)index;
        }

        public static string NameOf(Lv1L3Style style) => StyleNames[(int)style];
    }

    /// <summary>Kiểu hiển thị của view 3D (Revit <c>DisplayStyle</c>: Wireframe, HLR, Shading, ShadingWithEdges, Realistic).</summary>
    public enum Lv1L3Style
    {
        Wireframe,
        HiddenLine,
        Shaded,
        ShadedEdges,
        Realistic,
    }

    /// <summary>Một lần đặt view 3D: tạo mới (<see cref="NewViewTypeId"/>) hoặc sửa view có sẵn (<see cref="ViewId"/>).</summary>
    public sealed class Lv1L3ViewSetup
    {
        /// <summary>View 3D có sẵn cần sửa; null khi tạo mới.</summary>
        public long? ViewId { get; set; }

        /// <summary>Loại view 3D khi tạo mới.</summary>
        public long NewViewTypeId { get; set; }

        /// <summary>Tên view mới (null: Revit tự đặt).</summary>
        public string? NewName { get; set; }

        /// <summary>Tạo view phối cảnh thay vì trục đo (chỉ khi tạo mới).</summary>
        public bool Perspective { get; set; }

        /// <summary>Máy ảnh mới; null: giữ nguyên.</summary>
        public View3DOrientation? Orientation { get; set; }

        /// <summary>Hộp cắt mới (bật); null: giữ nguyên.</summary>
        public ViewBox3? SectionBox { get; set; }

        /// <summary>Tắt hộp cắt.</summary>
        public bool SectionBoxOff { get; set; }

        public IReadOnlyList<Lv1L3Category> Hide { get; set; } = new Lv1L3Category[0];

        public IReadOnlyList<Lv1L3Category> Unhide { get; set; } = new Lv1L3Category[0];

        public Lv1L3Style? Style { get; set; }
    }

    /// <summary>Kết quả <see cref="IRevitWriter.SetLv1L3View3D"/>.</summary>
    public sealed class Lv1L3ViewResult
    {
        public long Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public bool Created { get; set; }

        public bool IsPerspective { get; set; }

        public bool SectionBoxActive { get; set; }

        /// <summary>Hộp cắt đang bật sau khi chỉnh (đọc lại từ view), hoặc null.</summary>
        public ViewBox3? SectionBox { get; set; }

        public Vec3? Eye { get; set; }

        public IReadOnlyList<Lv1L3Category> Hidden { get; set; } = new Lv1L3Category[0];

        public IReadOnlyList<Lv1L3Category> Unhidden { get; set; } = new Lv1L3Category[0];

        /// <summary>Việc không làm được và lý do (tiếng Anh, gửi Claude): ví dụ view mẫu (template) đang khoá việc ẩn nhóm.</summary>
        public IReadOnlyList<string> Skipped { get; set; } = new string[0];

        public Lv1L3Style? Style { get; set; }
    }

    /// <summary>Một góc chụp tạm (<c>get_view_image</c> với <c>angles</c>).</summary>
    public sealed class Lv1L3AngleShot
    {
        public Lv1L3AngleShot(string angleName, View3DOrientation orientation, long viewTypeId)
        {
            AngleName = angleName;
            Orientation = orientation;
            ViewTypeId = viewTypeId;
        }

        public string AngleName { get; }

        public View3DOrientation Orientation { get; }

        /// <summary>Loại view 3D (trục đo) để dựng view tạm.</summary>
        public long ViewTypeId { get; }

        public ViewBox3? SectionBox { get; set; }

        public IReadOnlyList<Lv1L3Category> Hide { get; set; } = new Lv1L3Category[0];
    }

    /// <summary>Một phần tử nối hình học (<c>JoinGeometryUtils</c>) với phần tử đang xem.</summary>
    public sealed class Lv1L3Joined
    {
        public Lv1L3Joined(long id, string category, string name, string role)
        {
            Id = id;
            Category = category;
            Name = name;
            Role = role;
        }

        public long Id { get; }

        public string Category { get; }

        public string Name { get; }

        /// <summary><c>cuts</c> (phần tử đang xem cắt phần tử này), <c>cut_by</c> (bị phần tử này cắt) hoặc <c>joined</c> (nối, không bên nào cắt).</summary>
        public string Role { get; }
    }

    /// <summary>Tóm tắt hình học một phần tử (<c>inspect_element</c>). Số đo ở đơn vị nội bộ; lớp lệnh đổi sang mm, m², m³.</summary>
    public sealed class Lv1L3Inspection
    {
        public long Id { get; set; }

        public string Category { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public string? LevelName { get; set; }

        public string? TopLevelName { get; set; }

        /// <summary>Hộp bao ba chiều (có cao độ Z), hoặc null khi phần tử không có hình.</summary>
        public ViewBox3? Box { get; set; }

        /// <summary>Thể tích (đơn vị nội bộ khối); null khi phần tử không có khối đặc.</summary>
        public double? Volume { get; set; }

        public int FaceCount { get; set; }

        /// <summary>Diện tích mặt lớn nhất (đơn vị nội bộ vuông), 0 khi không có mặt.</summary>
        public double LargestFaceArea { get; set; }

        /// <summary>Hướng pháp tuyến của mặt lớn nhất, hoặc null.</summary>
        public Vec3? LargestFaceNormal { get; set; }

        /// <summary>Tổng số phần tử nối hình học (danh sách <see cref="Joined"/> có thể bị cắt ngắn).</summary>
        public int JoinedTotal { get; set; }

        public IReadOnlyList<Lv1L3Joined> Joined { get; set; } = new Lv1L3Joined[0];

        /// <summary>Phần tử bị cắt bởi khối rỗng / khối cắt gắn với phần tử đang xem hoặc cắt nó (id).</summary>
        public IReadOnlyList<long> CutBy { get; set; } = new long[0];

        public IReadOnlyList<long> Cuts { get; set; } = new long[0];

        /// <summary>Vật liệu (tên) tạo nên phần tử.</summary>
        public IReadOnlyList<string> Materials { get; set; } = new string[0];
    }
}
