using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M1: bộ lọc phần tử của <c>find_elements</c>, và phần kiểm <c>element_ids</c> chung cho ba lệnh ghi
    /// (<c>change_types</c>, <c>set_parameters_by_filter</c>, <c>renumber_elements</c> nhận id lấy từ <c>find_elements</c>). Chỉ đọc
    /// tham số và so sánh; đọc mô hình qua <see cref="IRevitBackend"/> (luồng chính), không gọi Revit API trực tiếp.
    /// <para>
    /// Bộ lọc: <c>category</c> (bắt buộc), <c>level</c>, <c>type</c>, <c>selected_only</c>, <c>where</c> (tối đa
    /// <see cref="ToolLimits.MaxFilterConditions"/> điều kiện, tất cả phải đúng). Điều kiện đọc thông số của phần tử trước, không có
    /// thì thông số của loại (lọc theo thông số loại được; sửa thì không). Số so theo mm / độ / m² / m³ (đổi qua
    /// <see cref="IUnitConverter"/>); "equals" của chiều dài có dung sai <see cref="ToolLimits.PointToleranceMm"/>; chữ không phân biệt
    /// hoa thường. Phần tử không có thông số đó không khớp điều kiện nào; thông số có mà trống chỉ khớp <c>not_equals</c>, <c>is_empty</c>.
    /// </para>
    /// </summary>
    internal static class ElementFilter
    {
        public const string Equal = "equals";
        public const string NotEqual = "not_equals";
        public const string Contains = "contains";
        public const string GreaterThan = "greater_than";
        public const string LessThan = "less_than";
        public const string IsEmpty = "is_empty";
        public const string IsNotEmpty = "is_not_empty";

        public static readonly string[] Operators = { Equal, NotEqual, Contains, GreaterThan, LessThan, IsEmpty, IsNotEmpty };

        /// <summary>Tên nhóm Claude gửi → nhóm của M1, kèm chữ tiếng Việt cho hộp hỏi. Thứ tự này là thứ tự trong schema.</summary>
        public static readonly IReadOnlyList<CategoryName> Categories = new[]
        {
            new CategoryName("wall", M1Category.Wall, "tường"),
            new CategoryName("curtain_wall", M1Category.CurtainWall, "tường kính"),
            new CategoryName("floor", M1Category.Floor, "sàn"),
            new CategoryName("ceiling", M1Category.Ceiling, "trần"),
            new CategoryName("roof", M1Category.Roof, "mái"),
            new CategoryName("column", M1Category.Column, "cột"),
            new CategoryName("beam", M1Category.Beam, "dầm"),
            new CategoryName("door", M1Category.Door, "cửa đi"),
            new CategoryName("window", M1Category.Window, "cửa sổ"),
            new CategoryName("room", M1Category.Room, "phòng"),
            new CategoryName("stairs", M1Category.Stairs, "cầu thang"),
            new CategoryName("railing", M1Category.Railing, "lan can"),
            new CategoryName("family", M1Category.Family, "family"),
        };

        public static CategoryName NameOf(M1Category category) => Categories.First(c => c.Category == category);

        public static CategoryName Parse(string name) =>
            Categories.FirstOrDefault(c => c.Name == name) ?? throw new ToolException("Invalid arguments: unknown category \"" + name + "\". Use one of: "
                + string.Join(", ", Categories.Select(c => c.Name)) + ". Nothing was changed.");

        /// <summary>
        /// Các khoá của bộ lọc, đặt thẳng vào lược đồ của <c>find_elements</c> (không bọc trong một object <c>filter</c>, để giữ
        /// ngân sách <c>tools/list</c>; mô tả ngắn vì cùng lý do).
        /// </summary>
        public static ObjectSchema FilterSchema()
        {
            ObjectSchema condition = new ObjectSchema("Condition.")
                .Required("parameter", Schema.Name("Instance, else type, parameter."))
                .Required("op", new StringSchema("Comparison.", allowed: Operators))
                .Optional("value", new ScalarSchema("mm, degrees, m2, text or true/false."));
            return new ObjectSchema()
                .Required("category", new StringSchema("Category.", allowed: Categories.Select(c => c.Name).ToArray()))
                .Optional("level", Schema.Name("Level name."))
                .Optional("type", Schema.Name("\"Family: Type\" or type name."))
                .Optional("selected_only", new BooleanSchema("Only the user's selection."))
                .Optional("where", new ArraySchema("All must match.", condition, 1, ToolLimits.MaxFilterConditions));
        }

        /// <summary>Đọc bộ lọc đã qua kiểm schema (luồng nền, chưa chạm Revit).</summary>
        public static Spec ParseSpec(JsonValue filter)
        {
            var spec = new Spec(Parse(Args.Str(filter, "category")!))
            {
                Level = Args.Str(filter, "level"),
                Type = Args.Str(filter, "type"),
                SelectedOnly = Args.Bool(filter, "selected_only", false),
            };
            List<JsonValue> where = filter["where"].Items.ToList();
            for (int i = 0; i < where.Count; i++)
            {
                string at = Args.Path("where", i);
                string op = Args.Str(where[i], "op")!;
                JsonValue value = where[i]["value"];
                bool needsValue = op != IsEmpty && op != IsNotEmpty;
                if (needsValue && !value.HasValue)
                {
                    throw new ToolException("Invalid arguments: " + at + ".value is required for op \"" + op + "\". Nothing was changed.");
                }

                if (!needsValue && value.HasValue)
                {
                    throw new ToolException("Invalid arguments: " + at + ".value must be left out for op \"" + op + "\". Nothing was changed.");
                }

                if ((op == Contains || op == GreaterThan || op == LessThan) && value.Kind == JsonKind.Boolean)
                {
                    throw new ToolException("Invalid arguments: " + at + ".value: op \"" + op + "\" needs a number or text, not true/false. Nothing was changed.");
                }

                spec.Where.Add(new Condition(at, Args.Str(where[i], "parameter")!, op, value));
            }

            return spec;
        }

        /// <summary>Tên mọi thông số bộ lọc cần đọc.</summary>
        public static List<string> ParameterNames(Spec? spec, IEnumerable<string>? more = null) =>
            (spec?.Where.Select(w => w.Parameter) ?? Enumerable.Empty<string>()).Concat(more ?? Enumerable.Empty<string>())
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        /// <summary>Phần tử khớp bộ lọc, theo id tăng dần. Tên tầng / loại / thông số sai thì lỗi có gợi ý.</summary>
        public static List<M1Element> Select(ToolContext context, Spec spec, IReadOnlyList<string> parameterNames)
        {
            List<M1Element> all = context.Backend.M1ListElements(spec.Category.Category, parameterNames).OrderBy(e => e.Id).ToList();
            IEnumerable<M1Element> query = all;
            if (spec.Type != null)
            {
                string wanted = spec.Type;
                List<M1Element> ofType = all.Where(e => SameText(e.Name, wanted) || SameText(e.TypeName, wanted)).ToList();
                if (ofType.Count == 0 && all.Count > 0)
                {
                    throw new ToolException("type: no " + spec.Category.Name + " in the model has the type " + BulkText.Quote(wanted) + ". Types in use: "
                        + BulkText.Names(all.Select(e => e.Name).OrderBy(n => n, StringComparer.OrdinalIgnoreCase)) + ". Nothing was changed.");
                }

                query = ofType;
            }

            if (spec.Level != null)
            {
                LevelInfo level = context.FindLevel(spec.Level, "level");
                query = query.Where(e => e.LevelId == level.Id);
            }

            if (spec.SelectedOnly)
            {
                var selected = new HashSet<long>(context.Backend.GetSelection(int.MaxValue, out int _).Select(e => e.Id));
                query = query.Where(e => selected.Contains(e.Id));
            }

            List<M1Element> candidates = query.ToList();
            foreach (Condition condition in spec.Where)
            {
                CheckParameterExists(context, candidates, condition.Parameter, condition.Path + ".parameter");
                candidates = candidates.Where(e => Matches(context.Units, e, condition)).ToList();
            }

            return candidates;
        }

        /// <summary>
        /// Phần tử theo id (cho lệnh nhận <c>element_ids</c>): phải có trong mô hình, không phải loại, thuộc một nhóm M1 nhận
        /// (<paramref name="allowed"/>: chỉ các nhóm này). Sai thì lỗi nêu id và cách sửa.
        /// </summary>
        public static List<M1Element> ByIds(ToolContext context, IReadOnlyList<long> ids, IReadOnlyList<string> parameterNames, IReadOnlyCollection<M1Category>? allowed = null)
        {
            List<long> repeated = ids.GroupBy(id => id).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            if (repeated.Count > 0)
            {
                throw new ToolException("Invalid arguments: element_ids lists the same id more than once: " + BulkText.IdList(repeated) + ". Nothing was changed.");
            }

            IReadOnlyList<M1Element?> found = context.Backend.M1DescribeElements(ids, parameterNames);
            List<long> missing = ids.Where((id, i) => i >= found.Count || found[i] == null).ToList();
            if (missing.Count > 0)
            {
                throw new ToolException("These element ids do not exist in the model: " + BulkText.IdList(missing)
                    + ". Nothing was changed. Find the ids with find_elements.");
            }

            List<M1Element> elements = found.Select(e => e!).ToList();
            List<M1Element> types = elements.Where(e => e.IsType).ToList();
            if (types.Count > 0)
            {
                throw new ToolException("These ids are types, not elements placed in the model: " + BulkText.IdList(types.Select(t => t.Id))
                    + ". Changing a type changes every element of that type; AIchatREVIT does not do that in bulk. Nothing was changed.");
            }

            List<M1Element> other = elements.Where(e => e.Kind == null || (allowed != null && !allowed.Contains(e.Kind.Value))).ToList();
            if (other.Count > 0)
            {
                IEnumerable<string> names = allowed == null ? Categories.Select(c => c.Name) : Categories.Where(c => allowed.Contains(c.Category)).Select(c => c.Name);
                throw new ToolException("These elements are not in a category this command changes: " + BulkText.IdList(other.Select(e => e.Id))
                    + " (" + BulkText.Names(other.Select(e => e.Category)) + "). Allowed: " + string.Join(", ", names)
                    + ". Levels and grids are not changed in bulk because that moves other elements; use set_parameter for them. Nothing was changed.");
            }

            return elements;
        }

        /// <summary>Phần tử trong nhóm (group) không sửa được từng cái: lỗi nêu id và cách sửa.</summary>
        public static void RefuseGrouped(IEnumerable<M1Element> elements)
        {
            List<long> grouped = elements.Where(e => e.InGroup).Select(e => e.Id).ToList();
            if (grouped.Count > 0)
            {
                throw new ToolException("These elements are inside a Revit group and cannot be changed one by one: " + BulkText.IdList(grouped)
                    + ". Leave them out (find_elements shows \"in_group\"), or ask the user to edit the group (Edit Group) or ungroup it in Revit first. Nothing was changed.");
            }
        }

        /// <summary>Không phần tử nào trong tập có thông số này: lỗi liệt kê tên thông số của phần tử đầu tiên.</summary>
        public static void CheckParameterExists(ToolContext context, IReadOnlyList<M1Element> elements, string parameter, string path)
        {
            if (elements.Count == 0 || elements.Any(e => e.Parameters.ContainsKey(parameter)))
            {
                return;
            }

            M1ParameterNames names = context.Backend.M1ParameterNamesOf(elements[0].Id);
            throw new ToolException(path + ": no parameter named " + BulkText.Quote(parameter) + " on these elements. Parameters of element "
                + elements[0].Id.ToString(CultureInfo.InvariantCulture) + ": " + BulkText.Names(names.Instance)
                + (names.Type.Count > 0 ? "; of its type: " + BulkText.Names(names.Type) : string.Empty)
                + ". Names follow the language of the user's Revit; use one of these exact names. Nothing was changed.");
        }

        /// <summary>Phần tử khớp một điều kiện. Giá trị sai kiểu với thông số thì lỗi (nêu thông số và cách đưa giá trị).</summary>
        public static bool Matches(IUnitConverter units, M1Element element, Condition condition)
        {
            if (!element.Parameters.TryGetValue(condition.Parameter, out M1Parameter? parameter))
            {
                return false;
            }

            if (parameter.SameNameCount > 1)
            {
                throw new ToolException(condition.Path + ".parameter: element " + element.Id.ToString(CultureInfo.InvariantCulture) + " has "
                    + BulkText.Count(parameter.SameNameCount) + " parameters named " + BulkText.Quote(parameter.Name)
                    + " (a shared or project parameter has the same name as another one); AIchatREVIT cannot tell which one is meant. Ask the user to "
                    + "rename one of them in Revit. Nothing was changed.");
            }

            switch (condition.Op)
            {
                case IsEmpty:
                    return IsBlank(parameter);
                case IsNotEmpty:
                    return !IsBlank(parameter);
                case Contains:
                    return !IsBlank(parameter) && (parameter.Display ?? parameter.Text ?? string.Empty).IndexOf(ValueText(condition.Value), StringComparison.OrdinalIgnoreCase) >= 0;
            }

            int? comparison = Compare(units, parameter, condition);
            if (comparison == null)
            {
                return condition.Op == NotEqual;
            }

            switch (condition.Op)
            {
                case Equal: return comparison.Value == 0;
                case NotEqual: return comparison.Value != 0;
                case GreaterThan: return comparison.Value > 0;
                default: return comparison.Value < 0;
            }
        }

        /// <summary>So giá trị thông số với giá trị Claude đưa: âm / 0 / dương; null nếu thông số không có giá trị.</summary>
        private static int? Compare(IUnitConverter units, M1Parameter parameter, Condition condition)
        {
            bool ordered = condition.Op == GreaterThan || condition.Op == LessThan;
            switch (parameter.Kind)
            {
                case ParameterKind.Length:
                case ParameterKind.Angle:
                case ParameterKind.Area:
                case ParameterKind.Volume:
                case ParameterKind.Number:
                {
                    double wanted = NumberValue(parameter, condition);
                    if (!parameter.HasValue || parameter.Number == null)
                    {
                        return null;
                    }

                    double actual = InUserUnits(units, parameter.Kind, parameter.Number.Value);
                    double tolerance = parameter.Kind == ParameterKind.Length
                        ? ToolLimits.PointToleranceMm
                        : ToolLimits.FilterNumberTolerance * Math.Max(1, Math.Abs(wanted));
                    // Trong dung sai thì coi là bằng, cả với greater_than / less_than (3000,4 mm không "lớn hơn" 3000 mm).
                    return Math.Abs(actual - wanted) <= tolerance ? 0 : actual.CompareTo(wanted);
                }

                case ParameterKind.YesNo:
                {
                    if (ordered)
                    {
                        throw new ToolException(condition.Path + ": parameter " + BulkText.Quote(parameter.Name) + " is Yes/No; use equals or not_equals with true or false. Nothing was changed.");
                    }

                    bool wanted = condition.Value.AsBoolean ?? (condition.Value.AsInt64 == 1 ? true : condition.Value.AsInt64 == 0 ? false
                        : throw new ToolException(condition.Path + ".value: parameter " + BulkText.Quote(parameter.Name) + " is Yes/No; give true or false. Nothing was changed."));
                    if (!parameter.HasValue || parameter.Integer == null)
                    {
                        return null;
                    }

                    return (parameter.Integer.Value != 0) == wanted ? 0 : 1;
                }

                case ParameterKind.Integer:
                {
                    long? wanted = condition.Value.AsInt64 ?? (long.TryParse(condition.Value.AsString, NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsed) ? parsed : (long?)null);
                    if (wanted == null)
                    {
                        throw new ToolException(condition.Path + ".value: parameter " + BulkText.Quote(parameter.Name) + " is a whole number; give a whole number. Nothing was changed.");
                    }

                    return !parameter.HasValue || parameter.Integer == null ? (int?)null : parameter.Integer.Value.CompareTo(wanted.Value);
                }

                case ParameterKind.ElementId:
                    if (ordered)
                    {
                        throw new ToolException(condition.Path + ": parameter " + BulkText.Quote(parameter.Name) + " refers to another element; use equals or not_equals "
                            + "with its name as shown in Revit or its id. Nothing was changed.");
                    }

                    if (!parameter.HasValue)
                    {
                        return null;
                    }

                    if (condition.Value.AsInt64 is long id)
                    {
                        return parameter.Integer == id ? 0 : 1;
                    }

                    return SameText(parameter.Display, ValueText(condition.Value)) ? 0 : 1;

                case ParameterKind.Text:
                {
                    if (!parameter.HasValue || string.IsNullOrEmpty(parameter.Text ?? parameter.Display))
                    {
                        return null;
                    }

                    string actual = (parameter.Text ?? parameter.Display)!.Trim();
                    if (ordered)
                    {
                        // Chữ dạng số (vd Mark "101") so như số; chữ khác không khớp.
                        double wanted = condition.Value.AsDouble ?? (TryNumber(condition.Value.AsString, out double n) ? n
                            : throw new ToolException(condition.Path + ".value: greater_than / less_than on the text parameter " + BulkText.Quote(parameter.Name)
                                + " needs a number (texts that are numbers, like \"101\", are compared as numbers). Nothing was changed."));
                        return TryNumber(actual, out double number) ? number.CompareTo(wanted) : (int?)null;
                    }

                    return SameText(actual, ValueText(condition.Value)) ? 0 : 1;
                }

                default:
                    // Số có đơn vị AIchatREVIT không đổi (độ dốc, tiền…) và thông số khác: so chữ Revit hiển thị.
                    if (ordered)
                    {
                        throw new ToolException(condition.Path + ": parameter " + BulkText.Quote(parameter.Name) + " uses a unit AIchatREVIT does not convert; use equals, "
                            + "not_equals or contains with the value as Revit shows it (for example " + BulkText.Quote(parameter.Display ?? "1:50") + "). Nothing was changed.");
                    }

                    return string.IsNullOrEmpty(parameter.Display) ? (int?)null : SameText(parameter.Display, ValueText(condition.Value)) ? 0 : 1;
            }
        }

        private static double NumberValue(M1Parameter parameter, Condition condition)
        {
            if (condition.Value.AsDouble is double number)
            {
                return number;
            }

            if (TryNumber(condition.Value.AsString, out double parsed))
            {
                return parsed;
            }

            string unit = parameter.Kind == ParameterKind.Length ? "a number of millimetres"
                : parameter.Kind == ParameterKind.Angle ? "a number of degrees"
                : parameter.Kind == ParameterKind.Area ? "a number of square metres"
                : parameter.Kind == ParameterKind.Volume ? "a number of cubic metres" : "a number";
            throw new ToolException(condition.Path + ".value: parameter " + BulkText.Quote(parameter.Name) + " needs " + unit + ", got "
                + BulkText.Quote(condition.Value.ToJson()) + ". Nothing was changed.");
        }

        /// <summary>Số đơn vị nội bộ → đơn vị khách dùng (mm, độ, m², m³); số thường giữ nguyên.</summary>
        public static double InUserUnits(IUnitConverter units, ParameterKind kind, double value)
        {
            switch (kind)
            {
                case ParameterKind.Length: return units.FromInternal(value, Quantity.Length);
                case ParameterKind.Angle: return units.FromInternal(value, Quantity.Angle);
                case ParameterKind.Area: return units.FromInternal(value, Quantity.Area);
                case ParameterKind.Volume: return units.FromInternal(value, Quantity.Volume);
                default: return value;
            }
        }

        private static bool IsBlank(M1Parameter parameter) =>
            !parameter.HasValue || (parameter.Kind == ParameterKind.Text && string.IsNullOrEmpty(parameter.Text ?? parameter.Display));

        private static string ValueText(JsonValue value) =>
            (value.AsString ?? value.NumberText ?? (value.AsBoolean == true ? "true" : value.AsBoolean == false ? "false" : string.Empty)).Trim();

        /// <summary>
        /// Chữ là một số hữu hạn. "NaN", "Infinity" (double.TryParse nhận được) không phải số: so với NaN mọi phần tử đều "lớn hơn"
        /// (bước test M1).
        /// </summary>
        private static bool TryNumber(string? text, out double number) =>
            double.TryParse((text ?? string.Empty).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out number)
            && !double.IsNaN(number) && !double.IsInfinity(number);

        public static bool SameText(string? a, string? b) => a != null && b != null && string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);

        /// <summary>Một nhóm trong <c>category</c> của bộ lọc.</summary>
        internal sealed class CategoryName
        {
            public CategoryName(string name, M1Category category, string vietnamese)
            {
                Name = name;
                Category = category;
                Vietnamese = vietnamese;
            }

            public string Name { get; }

            public M1Category Category { get; }

            /// <summary>Chữ tiếng Việt cho hộp hỏi (vd "cửa đi").</summary>
            public string Vietnamese { get; }
        }

        /// <summary>Bộ lọc đã đọc.</summary>
        internal sealed class Spec
        {
            public Spec(CategoryName category)
            {
                Category = category;
            }

            public CategoryName Category { get; }

            public string? Level { get; set; }

            public string? Type { get; set; }

            public bool SelectedOnly { get; set; }

            public List<Condition> Where { get; } = new List<Condition>();
        }

        /// <summary>Một điều kiện <c>where</c>.</summary>
        internal sealed class Condition
        {
            public Condition(string path, string parameter, string op, JsonValue value)
            {
                Path = path;
                Parameter = parameter;
                Op = op;
                Value = value;
            }

            /// <summary>Đường dẫn trong tham số (vd "where[0]") cho câu lỗi.</summary>
            public string Path { get; }

            public string Parameter { get; }

            public string Op { get; }

            public JsonValue Value { get; }
        }
    }
}
