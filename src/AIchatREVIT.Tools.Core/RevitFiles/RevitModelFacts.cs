using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Những gì rút từ một file Revit mở ngầm. Chỉ là dữ liệu (chữ và số), không giữ đối tượng Revit nào.</summary>
    public sealed class RevitModelFacts
    {
        public bool IsFamily { get; set; }

        public string ProjectName { get; set; } = string.Empty;

        public string ProjectNumber { get; set; } = string.Empty;

        public List<ViewFact> ViewTemplates { get; } = new List<ViewFact>();

        public List<ViewFact> Views { get; } = new List<ViewFact>();

        public List<StyleFact> TextStyles { get; } = new List<StyleFact>();

        public List<StyleFact> DimensionStyles { get; } = new List<StyleFact>();

        public List<TitleBlockFact> TitleBlocks { get; } = new List<TitleBlockFact>();

        public List<SheetFact> Sheets { get; } = new List<SheetFact>();

        public List<LevelFact> Levels { get; } = new List<LevelFact>();

        public List<string> Grids { get; } = new List<string>();

        public List<CategoryFact> Categories { get; } = new List<CategoryFact>();

        public List<ScheduleFact> Schedules { get; } = new List<ScheduleFact>();

        // Family (.rfa)
        public string FamilyCategory { get; set; } = string.Empty;

        public List<FamilyParameterFact> FamilyParameters { get; } = new List<FamilyParameterFact>();

        public List<FamilyTypeFact> FamilyTypes { get; } = new List<FamilyTypeFact>();

        /// <summary>Phần đọc lỗi (tên phần): báo cho người dùng, các phần khác vẫn dùng.</summary>
        public List<string> FailedSections { get; } = new List<string>();
    }

    public sealed class ViewFact
    {
        public ViewFact(string name, string kind, int scale)
        {
            Name = name;
            Kind = kind;
            Scale = scale;
        }

        public string Name { get; }

        public string Kind { get; }

        /// <summary>Tỷ lệ 1:n; 0 là view không có tỷ lệ.</summary>
        public int Scale { get; }
    }

    public sealed class StyleFact
    {
        public StyleFact(string name, string font, double sizeMm)
        {
            Name = name;
            Font = font;
            SizeMm = sizeMm;
        }

        public string Name { get; }

        public string Font { get; }

        public double SizeMm { get; }
    }

    public sealed class TitleBlockFact
    {
        public TitleBlockFact(string family, string type, IReadOnlyList<string> parameters)
        {
            Family = family;
            Type = type;
            Parameters = parameters;
        }

        public string Family { get; }

        public string Type { get; }

        public IReadOnlyList<string> Parameters { get; }
    }

    public sealed class SheetFact
    {
        public SheetFact(string number, string name, string titleBlock, string revision)
        {
            Number = number;
            Name = name;
            TitleBlock = titleBlock;
            Revision = revision;
        }

        public string Number { get; }

        public string Name { get; }

        public string TitleBlock { get; }

        /// <summary>Lần sửa hiện hành, rỗng nếu không có.</summary>
        public string Revision { get; }
    }

    public sealed class LevelFact
    {
        public LevelFact(string name, double elevationMm)
        {
            Name = name;
            ElevationMm = elevationMm;
        }

        public string Name { get; }

        public double ElevationMm { get; }
    }

    public sealed class CategoryFact
    {
        public CategoryFact(string name, string vietnamese, int count, IReadOnlyList<string> types)
        {
            Name = name;
            Vietnamese = vietnamese;
            Count = count;
            Types = types;
        }

        /// <summary>Tên trong danh mục phần tử (<see cref="ElementCatalog"/>).</summary>
        public string Name { get; }

        public string Vietnamese { get; }

        public int Count { get; }

        /// <summary>"Family: Loại".</summary>
        public IReadOnlyList<string> Types { get; }
    }

    public sealed class ScheduleFact
    {
        public ScheduleFact(string name, string category, IReadOnlyList<string> columns)
        {
            Name = name;
            Category = category;
            Columns = columns;
        }

        public string Name { get; }

        public string Category { get; }

        public IReadOnlyList<string> Columns { get; }
    }

    public sealed class FamilyParameterFact
    {
        public FamilyParameterFact(string name, bool instance, string storage, string formula)
        {
            Name = name;
            Instance = instance;
            Storage = storage;
            Formula = formula;
        }

        public string Name { get; }

        public bool Instance { get; }

        public string Storage { get; }

        public string Formula { get; }
    }

    public sealed class FamilyTypeFact
    {
        public FamilyTypeFact(string name, IReadOnlyList<string> values)
        {
            Name = name;
            Values = values;
        }

        public string Name { get; }

        /// <summary>"Thông số = giá trị".</summary>
        public IReadOnlyList<string> Values { get; }
    }
}
