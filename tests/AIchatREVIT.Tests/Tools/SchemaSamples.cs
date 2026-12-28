using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Đợt nâng cấp N0: đánh dấu một hàm tĩnh trả một bộ tham số hợp lệ ĐỦ MỌI KHOÁ cho từng lệnh
    /// (<c>static Dictionary&lt;string, string&gt; Ten()</c>: tên lệnh → JSON), để <see cref="SchemaTests"/> tự sinh tham số sai từ
    /// đó. Mỗi đợt thêm mẫu ở file riêng <c>SchemaSamples.Nc&lt;N&gt;.cs</c>, không sửa file chung.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
    internal sealed class SchemaSampleSetAttribute : Attribute
    {
    }

    /// <summary>
    /// Mẫu tham số đủ khoá cho mọi lệnh (đọc và ghi). Khác <see cref="WriteToolSamples"/>: mẫu ở đây chỉ cần qua được kiểm
    /// schema (có thể có cả hai khoá loại trừ nhau), không cần chạy được.
    /// <para>
    /// Đợt nâng cấp N0: lớp chia nhiều file (<c>partial</c>). Mẫu của 16 lệnh có từ trước ở <see cref="Core"/> (file này, chuyển
    /// nguyên từ <c>SchemaTests.ValidSamples</c>); đợt nâng cấp N&lt;N&gt; thêm hàm mang <see cref="SchemaSampleSetAttribute"/> ở
    /// <c>SchemaSamples.Nc&lt;N&gt;.cs</c>. <c>SchemaTests.Catalog_…</c> đỏ nếu lệnh nào thiếu mẫu.
    /// </para>
    /// </summary>
    internal static partial class SchemaSamples
    {
        /// <summary>Mẫu của các lệnh trong <paramref name="tools"/>, theo thứ tự gom.</summary>
        public static Dictionary<string, string> For(IEnumerable<ToolSpec> tools)
        {
            var names = new HashSet<string>(tools.Select(t => t.Name), StringComparer.Ordinal);
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> sample in All())
            {
                if (names.Contains(sample.Key))
                {
                    result.Add(sample.Key, sample.Value);
                }
            }

            return result;
        }

        /// <summary>Mọi mẫu của mọi bộ (bộ <see cref="Core"/> trước, các bộ khác theo tên lớp rồi tên hàm). Hai bộ cùng có một lệnh thì lỗi.</summary>
        public static Dictionary<string, string> All()
        {
            var all = new Dictionary<string, string>(StringComparer.Ordinal);
            var owner = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (MethodInfo method in SampleSets())
            {
                string where = method.DeclaringType!.Name + "." + method.Name;
                var set = (IReadOnlyDictionary<string, string>)method.Invoke(null, new object[0])!;
                foreach (KeyValuePair<string, string> sample in set)
                {
                    if (owner.TryGetValue(sample.Key, out string? first))
                    {
                        throw new InvalidOperationException("Lệnh " + sample.Key + " có mẫu schema ở cả " + first + " và " + where + ".");
                    }

                    owner[sample.Key] = where;
                    all.Add(sample.Key, sample.Value);
                }
            }

            return all;
        }

        /// <summary>Các hàm mang <see cref="SchemaSampleSetAttribute"/>, đã kiểm đúng dạng (static, không tham số, trả bảng tên → JSON).</summary>
        public static IReadOnlyList<MethodInfo> SampleSets()
        {
            const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            List<MethodInfo> methods = typeof(SchemaSamples).Assembly.GetTypes()
                .SelectMany(t => t.GetMethods(Any))
                .Where(m => m.GetCustomAttribute<SchemaSampleSetAttribute>() != null)
                .OrderBy(m => m.DeclaringType == typeof(SchemaSamples) && m.Name == nameof(Core) ? 0 : 1)
                .ThenBy(m => m.DeclaringType!.FullName, StringComparer.Ordinal)
                .ThenBy(m => m.Name, StringComparer.Ordinal)
                .ToList();
            foreach (MethodInfo method in methods)
            {
                if (!method.IsStatic || method.GetParameters().Length != 0 || !typeof(IReadOnlyDictionary<string, string>).IsAssignableFrom(method.ReturnType))
                {
                    throw new InvalidOperationException(method.DeclaringType!.Name + "." + method.Name
                        + ": hàm mẫu schema phải là static Dictionary<string, string> Ten().");
                }
            }

            return methods;
        }

        /// <summary>Mẫu của 16 lệnh có từ trước đợt nâng cấp.</summary>
        [SchemaSampleSet]
        internal static Dictionary<string, string> Core() => new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [ToolNames.GetModelInfo] = "{}",
            [ToolNames.ListLevels] = "{}",
            [ToolNames.ListTypes] = "{\"kind\":\"wall\",\"name_contains\":\"Generic\",\"limit\":10}",
            [ToolNames.GetSelection] = "{\"limit\":5}",
            [ToolNames.ListElements] = "{\"category\":\"column\",\"level\":\"Level 1\",\"selected_only\":false,\"name_contains\":\"300\",\"limit\":10,\"offset\":0}",
            [ToolNames.CreateLevel] = "{\"levels\":[{\"elevation_mm\":8000,\"name\":\"Level 3\"}],\"create_plan_views\":true}",
            [ToolNames.CreateGrids] = "{\"rectangular\":{\"origin\":{\"x_mm\":0,\"y_mm\":0},\"x_spacings_mm\":[6000,6000],\"y_spacings_mm\":[6000],"
                + "\"first_number\":1,\"first_letter\":\"A\",\"overhang_mm\":1500},"
                + "\"lines\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":0,\"y_mm\":9000},\"name\":\"X1\"}]}",
            [ToolNames.CreateWalls] = "{\"level\":\"Level 1\",\"wall_type\":\"Basic Wall: Generic - 200mm\",\"height_mm\":3000,\"top_level\":\"Level 2\","
                + "\"base_offset_mm\":0,\"structural\":false,\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":6000,\"y_mm\":0}}],"
                + "\"polyline\":{\"points\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":6000,\"y_mm\":0}],\"closed\":false}}",
            [ToolNames.CreateFloor] = "{\"level\":\"Level 1\",\"floor_type\":\"Generic 150mm\",\"boundary\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":6000,\"y_mm\":0},"
                + "{\"x_mm\":6000,\"y_mm\":4000}],\"offset_mm\":0}",
            [ToolNames.PlaceColumns] = "{\"level\":\"Level 1\",\"column_type\":\"300 x 450mm\",\"height_mm\":3000,\"top_level\":\"Level 2\",\"base_offset_mm\":0,"
                + "\"points\":[{\"x_mm\":0,\"y_mm\":0,\"rotation_deg\":0}]}",
            [ToolNames.PlaceDoorWindow] = "{\"kind\":\"door\",\"type\":\"0915 x 2134mm\",\"openings\":[{\"wall_id\":123,\"offset_mm\":1000,\"from\":\"end\",\"sill_height_mm\":0,"
                + "\"flip_hand\":false,\"flip_facing\":false,\"swing_toward_room\":\"A\"}]}",
            [ToolNames.PlaceFamilyInstance] = "{\"family_type\":\"M_Table: 1525 x 762mm\",\"level\":\"Level 1\","
                + "\"instances\":[{\"x_mm\":1000,\"y_mm\":1000,\"offset_mm\":0,\"rotation_deg\":90}]}",
            [ToolNames.SetParameter] = "{\"changes\":[{\"element_id\":5,\"parameter\":\"Comments\",\"value\":\"x\"}]}",
            [ToolNames.MoveElements] = "{\"element_ids\":[5],\"dx_mm\":500,\"dy_mm\":0,\"dz_mm\":0}",
            [ToolNames.CopyElements] = "{\"element_ids\":[5],\"dx_mm\":0,\"dy_mm\":6000,\"dz_mm\":0,\"copies\":2,\"to_level\":\"Level 2\"}",
            [ToolNames.DeleteElements] = "{\"element_ids\":[5]}",
        };
    }
}
