using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M5: phần đọc của đặt family gắn chủ và thư viện family (cài thật ở <c>Tools/RevitBackend.M5.cs</c>, giả
    /// ở <c>FakeRevit.M5.cs</c>). Đọc thư mục, file trên đĩa là việc của <see cref="LibraryIndex"/> (thuần .NET); backend chỉ trả
    /// những gì phải hỏi Revit.
    /// </summary>
    public partial interface IRevitBackend
    {
        /// <summary>
        /// Các thư mục thư viện Revit khai trên máy (Revit: <c>Application.GetLibraryPaths()</c>, Options › File Locations › Places):
        /// tên thư viện và đường dẫn như Revit ghi. Chưa lọc: lớp lệnh bỏ đường mạng, lối tắt, thư mục không có.
        /// </summary>
        IReadOnlyList<LibraryRoot> GetLibraryRoots();

        /// <summary>Đời Revit đã lưu một file family (Revit: <c>BasicFileInfo.Extract</c>). Không đọc được thì <see cref="FamilyFileVersion.Readable"/> = false.</summary>
        FamilyFileVersion ReadFamilyFileVersion(string fullPath);

        /// <summary>Tên mọi family nạp được (loadable family) đang có trong dự án, để không nạp đè.</summary>
        IReadOnlyList<string> GetLoadedFamilyNames();

        /// <summary>Mô tả các phần tử làm chủ (tường, sàn, trần) theo id; không có phần tử thì null ở vị trí đó.</summary>
        IReadOnlyList<PlacementHost?> DescribePlacementHosts(IReadOnlyList<long> ids);

        /// <summary>
        /// Bộ nhớ của phiên cho thư viện family: kết quả tìm đã trả Claude (để <c>load_family</c> chỉ nạp file đã tìm thấy) và số lần
        /// nạp trong lượt chat. Revit thật: một bộ dùng chung cho cả phiên Revit (<see cref="FamilyLibrarySession.Shared"/>); Revit giả:
        /// một bộ cho mỗi Revit giả. Không phải lời gọi Revit API.
        /// </summary>
        FamilyLibrarySession FamilyLibrary { get; }
    }

    /// <summary>Đợt nâng cấp 2, bước M5: thao tác ghi đặt family gắn chủ và nạp family.</summary>
    public partial interface IRevitWriter
    {
        /// <summary>Đặt một family gắn chủ (tường, sàn, trần) hoặc đặt trên mặt (face-based). Đơn vị nội bộ.</summary>
        CreatedHostedInstance PlaceHostedInstance(HostedInstanceRequest request);

        /// <summary>
        /// Nạp một file family vào dự án, không bao giờ ghi đè family đã có (Revit: <c>LoadFamily</c> / <c>LoadFamilySymbol</c> với
        /// <c>NoOverwriteFamilyLoadOptions</c>). Lỗi (loại không có trong file, Revit từ chối) thì ném <see cref="ToolException"/>.
        /// </summary>
        LoadedFamily LoadLibraryFamily(FamilyLoadRequest request);
    }

    /// <summary>Một thư mục thư viện Revit khai trên máy.</summary>
    public sealed class LibraryRoot
    {
        public LibraryRoot(string name, string path)
        {
            Name = name ?? string.Empty;
            Path = path ?? string.Empty;
        }

        /// <summary>Tên Revit đặt cho thư viện (vd "Metric Library").</summary>
        public string Name { get; }

        public string Path { get; }
    }

    /// <summary>Đời Revit đã lưu một file family.</summary>
    public sealed class FamilyFileVersion
    {
        public FamilyFileVersion(bool readable, string? format, bool savedInLaterVersion)
        {
            Readable = readable;
            Format = format;
            SavedInLaterVersion = savedInLaterVersion;
        }

        public bool Readable { get; }

        /// <summary>Đời Revit (vd "2025"), hoặc null nếu không đọc được.</summary>
        public string? Format { get; }

        /// <summary>File lưu bằng đời Revit mới hơn đời đang chạy: không nạp được.</summary>
        public bool SavedInLaterVersion { get; }
    }

    /// <summary>Loại phần tử làm chủ.</summary>
    public enum PlacementHostKind
    {
        Other,
        Wall,
        Floor,
        Ceiling,
    }

    /// <summary>Phần tử làm chủ, đủ để lớp lệnh kiểm điểm đặt trước khi ghi. Đơn vị nội bộ.</summary>
    public sealed class PlacementHost
    {
        public PlacementHost(long id, PlacementHostKind kind, string category)
        {
            Id = id;
            Kind = kind;
            Category = category ?? string.Empty;
        }

        public long Id { get; }

        public PlacementHostKind Kind { get; }

        /// <summary>Tên nhóm Revit hiển thị (vd "Walls").</summary>
        public string Category { get; }

        /// <summary>Tường: đầu và cuối đường định vị.</summary>
        public XY Start { get; set; }

        public XY End { get; set; }

        /// <summary>Tường: chiều dài đường định vị.</summary>
        public double Length { get; set; }

        /// <summary>Tường: đường định vị không thẳng (tường cong): không đặt được.</summary>
        public bool IsCurved { get; set; }

        /// <summary>Tường kính (curtain wall): không có mặt tường để gắn family; lệnh từ chối kèm gợi ý.</summary>
        public bool IsCurtain { get; set; }

        /// <summary>Tường xếp chồng (stacked wall): không đặt được; lệnh từ chối kèm gợi ý.</summary>
        public bool IsStacked { get; set; }

        /// <summary>Tường: chiều cao thực.</summary>
        public double Height { get; set; }

        /// <summary>Tường: cao độ chân tường (cao độ tầng + Base Offset).</summary>
        public double BaseZ { get; set; }

        /// <summary>Sàn: các mặt trên; trần: các mặt dưới. Mỗi mặt là các vòng biên trên mặt bằng (vòng ngoài và lỗ).</summary>
        public IReadOnlyList<IReadOnlyList<IReadOnlyList<XY>>> Faces { get; set; } = new IReadOnlyList<IReadOnlyList<XY>>[0];
    }

    /// <summary>Mặt của tường để đặt family.</summary>
    public enum HostFaceSide
    {
        Exterior,
        Interior,
    }

    /// <summary>Đơn vị nội bộ.</summary>
    public sealed class HostedInstanceRequest
    {
        public long TypeId { get; set; }

        /// <summary><see cref="PlacementKind.Hosted"/> hoặc <see cref="PlacementKind.WorkPlane"/>.</summary>
        public PlacementKind Placement { get; set; }

        public long HostId { get; set; }

        public PlacementHostKind HostKind { get; set; }

        /// <summary>Tường: khoảng cách từ đầu tường dọc đường định vị.</summary>
        public double Along { get; set; }

        /// <summary>Tường: cao độ so với chân tường.</summary>
        public double AboveBase { get; set; }

        public HostFaceSide Side { get; set; }

        /// <summary>Sàn, trần: điểm trên mặt bằng.</summary>
        public XY Point { get; set; }

        /// <summary>Sàn, trần: góc xoay quanh trục đứng (góc nội bộ).</summary>
        public double Rotation { get; set; }
    }

    public sealed class CreatedHostedInstance
    {
        public long Id { get; set; }

        /// <summary>Vị trí thực trên mặt bằng.</summary>
        public XY Location { get; set; }

        /// <summary>Cao độ thực của điểm đặt (toạ độ Z).</summary>
        public double Z { get; set; }
    }

    /// <summary>Nạp family: đường dẫn đầy đủ đã kiểm, tên family (tên file), các loại cần nạp (rỗng = cả family).</summary>
    public sealed class FamilyLoadRequest
    {
        public string FullPath { get; set; } = string.Empty;

        public string FamilyName { get; set; } = string.Empty;

        public IReadOnlyList<string> TypeNames { get; set; } = new string[0];
    }

    public sealed class LoadedFamily
    {
        public long Id { get; set; }

        public string FamilyName { get; set; } = string.Empty;

        public string Category { get; set; } = string.Empty;

        public PlacementKind Placement { get; set; }

        /// <summary>Tên các loại đã có trong dự án sau khi nạp.</summary>
        public IReadOnlyList<string> TypeNames { get; set; } = new string[0];
    }
}
