using System;
using System.Collections.Generic;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt vẽ shop, việc A1: DANH MỤC LOẠI PHẦN TỬ. Mọi chỗ cần biết "loại nào" (liệt kê, tìm, thống kê, gắn tag, đánh số,
    /// sửa hàng loạt; A7 dò va chạm) đọc ở đây. Thêm một loại = thêm MỘT DÒNG vào <see cref="DefaultEntries"/>, không sửa lệnh
    /// nào và không sửa lớp Revit (tên category là chuỗi <c>OST_…</c> của <c>BuiltInCategory</c>; lớp Revit đổi sang enum ở đúng
    /// một chỗ, <c>RevitCompat.BuiltIn</c>).
    /// <para>
    /// Thứ tự dòng là thứ tự ưu tiên khi xác định "loại" của một phần tử (<see cref="PrimaryOf"/>) và thứ tự tên trong câu lỗi.
    /// </para>
    /// <list type="bullet">
    /// <item><see cref="ElementCategoryDef.Primary"/>: loại gốc có từ trước (tường, sàn, cột, dầm, cửa, phòng…): phần tử family
    /// thuộc category đó mang loại này. Loại thêm sau mà phần tử là family (đồ đạc, thiết bị…) thì "loại" của phần tử vẫn là
    /// <c>family</c> như trước; nó chỉ hiện ra khi được gọi đúng tên.</item>
    /// <item><see cref="ElementCategoryDef.Subset"/>: một phần của loại khác (cột kết cấu trong "column"), không bao giờ là loại gốc.</item>
    /// </list>
    /// </summary>
    public sealed class ElementCatalog
    {
        private const string Walls = "OST_Walls";

        /// <summary>Số ký tự của tên sai được nhắc lại trong câu lỗi (không phải con số khách thấy trên mô hình).</summary>
        private const int MaxShownName = 40;

        /// <summary>
        /// Một dòng một loại. Tên: số ít (list_elements, find_elements), số nhiều (create_schedule, tag_elements). <c>ost</c>:
        /// category Revit. <c>schedule</c>: category của bảng thống kê (null = không lập bảng). <c>tags</c>: cặp category gắn tag.
        /// </summary>
        private static readonly ElementCategoryDef[] DefaultEntries =
        {
            Def("wall", "walls", "tường", Walls, Walls, Tag(Walls, "OST_WallTags", "wall", "walls", "tường", 4), primary: true, match: CategoryMatch.BasicWall, renumber: true),
            Def("curtain_wall", "curtain_walls", "tường kính", Walls, null, primary: true, match: CategoryMatch.CurtainWall, renumber: true),
            Def("floor", "floors", "sàn", "OST_Floors", "OST_Floors", Tag("OST_Floors", "OST_FloorTags", "floor", "floors", "sàn", 20), primary: true, renumber: true),
            Def("ceiling", "ceilings", "trần", "OST_Ceilings", "OST_Ceilings", Tag("OST_Ceilings", "OST_CeilingTags", "ceiling", "ceilings", "trần", 21), primary: true, renumber: true),
            Def("roof", "roofs", "mái", "OST_Roofs", "OST_Roofs", Tag("OST_Roofs", "OST_RoofTags", "roof", "roofs", "mái", 22), primary: true, renumber: true),
            Def("column", "columns", "cột", "OST_Columns,OST_StructuralColumns", "OST_Columns", new[]
            {
                Tag("OST_Columns", "OST_ColumnTags", "column", "columns", "cột", 5),
                Tag("OST_StructuralColumns", "OST_StructuralColumnTags", "column", "structural columns", "cột kết cấu", 6),
            }, primary: true, renumber: true, scheduleVietnamese: "cột kiến trúc"),
            Def("beam", "beams", "dầm", "OST_StructuralFraming", "OST_StructuralFraming",
                Tag("OST_StructuralFraming", "OST_StructuralFramingTags", "beam", "beams", "dầm", 7), primary: true, renumber: true, levelFromParameters: true),
            Def("door", "doors", "cửa đi", "OST_Doors", "OST_Doors", Tag("OST_Doors", "OST_DoorTags", "door", "doors", "cửa đi", 1), primary: true,
                renumber: true, byRoom: true),
            Def("window", "windows", "cửa sổ", "OST_Windows", "OST_Windows", Tag("OST_Windows", "OST_WindowTags", "window", "windows", "cửa sổ", 2), primary: true,
                renumber: true, byRoom: true),
            Def("room", "rooms", "phòng", "OST_Rooms", "OST_Rooms", Tag("OST_Rooms", "OST_RoomTags", "room", "rooms", "phòng", 3), primary: true,
                renumber: true, numberParameter: "Number"),
            Def("stairs", "stairs", "cầu thang", "OST_Stairs", "OST_Stairs", Tag("OST_Stairs", "OST_StairsTags", "stairs", "stairs", "cầu thang", 23), primary: true, renumber: true,
                levelFromParameters: true),
            Def("railing", "railings", "lan can", "OST_StairsRailing", "OST_StairsRailing",
                Tag("OST_StairsRailing", "OST_StairsRailingTags", "railing", "railings", "lan can", 24), primary: true, renumber: true, levelFromParameters: true),
            Def("family", "families", "family", "", null, primary: true, renumber: true, match: CategoryMatch.OtherFamily,
                listExcludes: "OST_Doors,OST_Windows,OST_Columns,OST_StructuralColumns"),
            Def("grid", "grids", "trục", "OST_Grids", null, find: false, hasLevel: false),
            Def("level", "levels", "tầng", "OST_Levels", null, find: false, hasLevel: false),

            // Loại thêm ở việc A1 (chung cho mọi bộ môn, chỉ ở mức liệt kê / tìm / thống kê / gắn tag / đánh số; không có lệnh vẽ riêng).
            Def("structural_column", "structural_columns", "cột kết cấu", "OST_StructuralColumns", "OST_StructuralColumns",
                Tag("OST_StructuralColumns", "OST_StructuralColumnTags", "column", "structural columns", "cột kết cấu", 6), subset: true,
                renumber: true, levelFromParameters: true),
            Def("architectural_column", "architectural_columns", "cột kiến trúc", "OST_Columns", null,
                Tag("OST_Columns", "OST_ColumnTags", "column", "columns", "cột", 5), subset: true, renumber: true),
            Def("curtain_panel", "curtain_panels", "tấm tường kính", "OST_CurtainWallPanels", "OST_CurtainWallPanels",
                Tag("OST_CurtainWallPanels", "OST_CurtainWallPanelTags", "curtain panel", "curtain panels", "tấm tường kính", 25), renumber: true,
                levelFromParameters: true),
            Def("mullion", "mullions", "đố tường kính", "OST_CurtainWallMullions", "OST_CurtainWallMullions", renumber: true, levelFromParameters: true),
            Common("foundation", "foundations", "móng", "OST_StructuralFoundation", "OST_StructuralFoundationTags"),
            Common("furniture", "furniture", "đồ đạc", "OST_Furniture", "OST_FurnitureTags"),
            Common("generic_model", "generic_models", "mô hình chung", "OST_GenericModel", "OST_GenericModelTags"),
            Common("casework", "casework", "tủ bếp, tủ gắn tường", "OST_Casework", "OST_CaseworkTags"),
            Common("specialty_equipment", "specialty_equipment", "thiết bị chuyên dụng", "OST_SpecialityEquipment", "OST_SpecialityEquipmentTags"),
            Common("plumbing_fixture", "plumbing_fixtures", "thiết bị vệ sinh", "OST_PlumbingFixtures", "OST_PlumbingFixtureTags"),
            Common("mechanical_equipment", "mechanical_equipment", "thiết bị cơ", "OST_MechanicalEquipment", "OST_MechanicalEquipmentTags"),
            Common("electrical_equipment", "electrical_equipment", "thiết bị điện", "OST_ElectricalEquipment", "OST_ElectricalEquipmentTags"),
            Common("electrical_fixture", "electrical_fixtures", "ổ cắm, công tắc", "OST_ElectricalFixtures", "OST_ElectricalFixtureTags"),
            Common("lighting_fixture", "lighting_fixtures", "đèn", "OST_LightingFixtures", "OST_LightingFixtureTags"),
            Common("pipe", "pipes", "ống nước", "OST_PipeCurves", "OST_PipeTags"),
            Common("pipe_fitting", "pipe_fittings", "phụ kiện ống nước", "OST_PipeFitting", "OST_PipeFittingTags"),
            Common("duct", "ducts", "ống gió", "OST_DuctCurves", "OST_DuctTags"),
            Common("duct_fitting", "duct_fittings", "phụ kiện ống gió", "OST_DuctFitting", "OST_DuctFittingTags"),
            Common("air_terminal", "air_terminals", "miệng gió", "OST_DuctTerminal", "OST_DuctTerminalTags"),
            Common("cable_tray", "cable_trays", "máng cáp", "OST_CableTray", "OST_CableTrayTags"),
            Common("conduit", "conduits", "ống luồn dây điện", "OST_Conduit", "OST_ConduitTags"),
        };

        /// <summary>Danh mục đi kèm add-in.</summary>
        public static readonly ElementCatalog Default = new ElementCatalog(DefaultEntries);

        public ElementCatalog(IEnumerable<ElementCategoryDef> entries)
        {
            All = entries.ToList();
            List<string> repeated = All.GroupBy(e => e.Name, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => g.Key)
                .Concat(All.GroupBy(e => e.Plural, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => g.Key)).ToList();
            if (repeated.Count > 0)
            {
                throw new ArgumentException("Duplicate category names: " + string.Join(", ", repeated));
            }
        }

        public IReadOnlyList<ElementCategoryDef> All { get; }

        /// <summary>Danh mục này cộng thêm các dòng mới (test thêm loại giả; không sửa danh mục mặc định).</summary>
        public ElementCatalog With(params ElementCategoryDef[] more) => new ElementCatalog(All.Concat(more));

        public IEnumerable<ElementCategoryDef> Listable => All.Where(e => e.List);

        public IEnumerable<ElementCategoryDef> Findable => All.Where(e => e.Find);

        public IEnumerable<ElementCategoryDef> Schedulable => All.Where(e => e.ScheduleCategory != null);

        public IEnumerable<ElementCategoryDef> Taggable => All.Where(e => e.Tags.Count > 0);

        public IEnumerable<ElementCategoryDef> Renumberable => All.Where(e => e.Renumber);

        /// <summary>Mọi cặp gắn tag, mỗi category phần tử một lần, theo <see cref="TagTarget.Order"/> (thứ tự tag được đặt).</summary>
        public IReadOnlyList<TagTarget> TagTargets => All.SelectMany(e => e.Tags)
            .GroupBy(t => t.ElementCategory, StringComparer.Ordinal).Select(g => g.First())
            .OrderBy(t => t.Order).ToList();

        /// <summary>Loại theo tên số ít trong các loại <paramref name="allowed"/>; sai tên thì lỗi liệt kê tên hợp lệ.</summary>
        public ElementCategoryDef Parse(string name, IEnumerable<ElementCategoryDef> allowed, bool plural = false, string path = "category")
        {
            List<ElementCategoryDef> list = allowed.ToList();
            ElementCategoryDef? found = list.FirstOrDefault(e => (plural ? e.Plural : e.Name) == name);
            if (found != null)
            {
                return found;
            }

            // Tên do trợ lý gửi: thành một dòng, cắt ngắn (không cắt đôi cặp surrogate) trước khi đưa vào câu lỗi.
            string shown = OneLineText.Flatten(name);
            if (shown.Length > MaxShownName)
            {
                shown = shown.Substring(0, char.IsHighSurrogate(shown[MaxShownName - 1]) ? MaxShownName - 1 : MaxShownName) + "…";
            }

            throw new ToolException("Invalid arguments: " + path + ": unknown category \"" + shown
                + "\". Use one of: " + string.Join(", ", list.Select(e => "\"" + (plural ? e.Plural : e.Name) + "\"")) + ". Nothing was changed.");
        }

        /// <summary>Loại theo tên số ít (mã nội bộ; tên phải có).</summary>
        public ElementCategoryDef this[string name] => All.First(e => e.Name == name);

        /// <summary>Phần tử (không phải loại) có nằm trong <paramref name="category"/> khi TÌM / đánh số (find_elements) không.</summary>
        public bool Matches(ElementCategoryDef category, ElementFacts element)
        {
            if (element.IsType)
            {
                return false;
            }

            switch (category.Match)
            {
                case CategoryMatch.BasicWall:
                    return element.IsWall && category.Has(element.RevitCategory) && !element.IsCurtainWall;
                case CategoryMatch.CurtainWall:
                    return element.IsWall && category.Has(element.RevitCategory) && element.IsCurtainWall;
                case CategoryMatch.OtherFamily:
                    return PrimaryOf(element) == category;
                default:
                    return category.Has(element.RevitCategory);
            }
        }

        /// <summary>
        /// "Loại" của một phần tử, hoặc null (tầng, trục, view, chú thích, category không có trong danh mục). Thứ tự: loại gốc theo
        /// category; rồi <c>family</c> với family mô hình khác (trừ tấm kính và đố); rồi loại thêm sau tìm được.
        /// </summary>
        public ElementCategoryDef? PrimaryOf(ElementFacts element)
        {
            if (element.IsType)
            {
                return null;
            }

            // Chỉ lớp Wall của Revit là "tường". Tường dựng tại chỗ (FamilyInstance) vẫn là family, DirectShape xếp vào Walls
            // không thuộc loại nào, như trước đợt danh mục.
            if (element.RevitCategory == Walls && element.IsWall)
            {
                return All.FirstOrDefault(e => e.Primary && e.Match == (element.IsCurtainWall ? CategoryMatch.CurtainWall : CategoryMatch.BasicWall));
            }

            ElementCategoryDef? primary = All.FirstOrDefault(e => e.Primary && e.Find && e.Match == CategoryMatch.Category && e.Has(element.RevitCategory));
            if (primary != null)
            {
                return primary;
            }

            if (element.IsModelFamily && element.RevitCategory != "OST_CurtainWallPanels" && element.RevitCategory != "OST_CurtainWallMullions")
            {
                return All.FirstOrDefault(e => e.Match == CategoryMatch.OtherFamily);
            }

            return All.FirstOrDefault(e => !e.Primary && !e.Subset && e.Find && e.Has(element.RevitCategory));
        }

        /// <summary>
        /// Loại dùng để đánh số phần tử này: loại gốc nếu đánh số được, không thì loại thêm sau đầu tiên khớp và đánh số được
        /// (đồ đạc là family); không có thì loại gốc (để câu lỗi nêu đúng). Null nếu phần tử không thuộc loại nào.
        /// </summary>
        public ElementCategoryDef? RenumberKindOf(ElementFacts element)
        {
            ElementCategoryDef? primary = PrimaryOf(element);
            // Family của loại thêm sau (đồ đạc, thiết bị…) đánh số theo loại đó, không theo nhóm "family" chung.
            if (primary == null || (primary.Renumber && primary.Match != CategoryMatch.OtherFamily))
            {
                return primary;
            }

            return All.FirstOrDefault(e => e.Renumber && !e.Primary && !e.Subset && Matches(e, element)) ?? primary;
        }

        private static ElementCategoryDef Common(string name, string plural, string vietnamese, string ost, string tagOst) =>
            Def(name, plural, vietnamese, ost, ost, Tag(ost, tagOst, name.Replace('_', ' '), plural.Replace('_', ' '), vietnamese, 100), renumber: true,
                levelFromParameters: true);

        private static TagTarget Tag(string element, string tag, string word, string words, string vietnamese, int order) =>
            new TagTarget(element, tag, word, words, vietnamese, order);

        private static ElementCategoryDef Def(string name, string plural, string vietnamese, string ost, string? schedule, TagTarget? tag = null,
            bool primary = false, bool subset = false, bool find = true, bool renumber = false, bool byRoom = false, bool hasLevel = true,
            bool levelFromParameters = false, string numberParameter = "Mark", string? scheduleVietnamese = null, string listExcludes = "",
            CategoryMatch match = CategoryMatch.Category) =>
            Def(name, plural, vietnamese, ost, schedule, tag == null ? new TagTarget[0] : new[] { tag }, primary, subset, find, renumber, byRoom, hasLevel,
                levelFromParameters, numberParameter, scheduleVietnamese, listExcludes, match);

        private static ElementCategoryDef Def(string name, string plural, string vietnamese, string ost, string? schedule, TagTarget[] tags,
            bool primary = false, bool subset = false, bool find = true, bool renumber = false, bool byRoom = false, bool hasLevel = true,
            bool levelFromParameters = false, string numberParameter = "Mark", string? scheduleVietnamese = null, string listExcludes = "",
            CategoryMatch match = CategoryMatch.Category) =>
            new ElementCategoryDef(name, plural, vietnamese, Split(ost))
            {
                ScheduleCategory = schedule,
                ScheduleVietnamese = scheduleVietnamese ?? vietnamese,
                Tags = tags,
                Primary = primary,
                Subset = subset,
                Find = find,
                Renumber = renumber,
                NumberByRoom = byRoom,
                HasLevel = hasLevel,
                LevelFromParameters = levelFromParameters,
                NumberParameter = numberParameter,
                ListExcludes = Split(listExcludes),
                Match = match,
            };

        private static string[] Split(string list) => list.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>Cách một loại chọn phần tử ngoài category Revit.</summary>
    public enum CategoryMatch
    {
        Category,

        /// <summary>Tường không phải tường kính (liệt kê thì gồm mọi tường, như trước).</summary>
        BasicWall,

        CurtainWall,

        /// <summary>Family mô hình không thuộc loại gốc nào.</summary>
        OtherFamily,
    }

    /// <summary>Một dòng của danh mục.</summary>
    public sealed class ElementCategoryDef
    {
        public ElementCategoryDef(string name, string plural, string vietnamese, IReadOnlyList<string> revitCategories)
        {
            Name = name;
            Plural = plural;
            Vietnamese = vietnamese;
            RevitCategories = revitCategories;
            ScheduleVietnamese = vietnamese;
        }

        /// <summary>Tên số ít cho trợ lý (list_elements, find_elements).</summary>
        public string Name { get; }

        /// <summary>Tên số nhiều cho trợ lý (create_schedule, tag_elements).</summary>
        public string Plural { get; }

        /// <summary>Tên tiếng Việt người dùng thấy (hộp hỏi).</summary>
        public string Vietnamese { get; }

        /// <summary>Category Revit (<c>OST_…</c>).</summary>
        public IReadOnlyList<string> RevitCategories { get; }

        public bool List { get; set; } = true;

        public bool Find { get; set; } = true;

        public string? ScheduleCategory { get; set; }

        public string ScheduleVietnamese { get; set; }

        public IReadOnlyList<TagTarget> Tags { get; set; } = new TagTarget[0];

        public bool Renumber { get; set; }

        /// <summary>Đánh số theo phòng được (cửa đi, cửa sổ); loại này phải nói rõ kiểu đánh số.</summary>
        public bool NumberByRoom { get; set; }

        /// <summary>Thông số mã số: "Number" (phòng) hoặc "Mark".</summary>
        public string NumberParameter { get; set; } = "Mark";

        public bool HasLevel { get; set; } = true;

        /// <summary>Tầng đọc thêm từ thông số khi <c>Element.LevelId</c> trống (dầm, cầu thang, thiết bị…) lúc liệt kê.</summary>
        public bool LevelFromParameters { get; set; }

        public bool Primary { get; set; }

        public bool Subset { get; set; }

        public CategoryMatch Match { get; set; }

        /// <summary>Category bị loại khi liệt kê nhóm "family".</summary>
        public IReadOnlyList<string> ListExcludes { get; set; } = new string[0];

        public bool Has(string? revitCategory) => revitCategory != null && RevitCategories.Contains(revitCategory, StringComparer.Ordinal);
    }

    /// <summary>Gắn tag được: category phần tử và category tag của Revit, kèm chữ.</summary>
    public sealed class TagTarget
    {
        public TagTarget(string elementCategory, string tagCategory, string word, string words, string vietnamese, int order = 100)
        {
            ElementCategory = elementCategory;
            TagCategory = tagCategory;
            Word = word;
            Words = words;
            Vietnamese = vietnamese;
            Order = order;
        }

        public string ElementCategory { get; }

        public string TagCategory { get; }

        /// <summary>Chữ tiếng Anh gửi trợ lý trong kết quả.</summary>
        public string Word { get; }

        /// <summary>Số nhiều tiếng Anh, dùng trong câu lỗi.</summary>
        public string Words { get; }

        public string Vietnamese { get; }

        public int Order { get; }
    }

    /// <summary>Điều một phần tử cho biết về loại của nó (lớp Revit đọc, danh mục quyết định).</summary>
    public sealed class ElementFacts
    {
        /// <summary>Tên <c>BuiltInCategory</c> (<c>OST_…</c>), null nếu không phải category có sẵn.</summary>
        public string? RevitCategory { get; set; }

        /// <summary>FamilyInstance thuộc category mô hình.</summary>
        public bool IsModelFamily { get; set; }

        /// <summary>Phần tử là lớp <c>Wall</c> của Revit (không phải tường dựng tại chỗ hay DirectShape thuộc category Walls).</summary>
        public bool IsWall { get; set; }

        public bool IsCurtainWall { get; set; }

        public bool IsType { get; set; }
    }
}
