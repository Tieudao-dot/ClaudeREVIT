using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Đợt nâng cấp N0: đánh dấu một hàm tĩnh trả mẫu tham số hợp lệ cho các lệnh ghi
    /// (<c>static Dictionary&lt;string, string&gt; Ten(FakeRevit revit)</c>: tên lệnh → JSON tham số). <see cref="WriteToolSamples"/>
    /// tự gom mọi hàm mang thuộc tính này trong bộ test (đọc bằng reflection), nên mỗi đợt thêm mẫu ở file riêng
    /// <c>WriteToolSamples.Nc&lt;N&gt;.cs</c> mà không sửa file chung.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
    internal sealed class WriteToolSampleSetAttribute : Attribute
    {
        /// <summary>
        /// Lệnh ghi trong bộ này mà số phần tử khai cho cổng KHÔNG phải số phần tử mới thêm vào mô hình: lệnh sửa, dời, xoay,
        /// xoá phần tử đã có (đếm phần tử bị đổi), tạo tầng (đếm cả mặt bằng). Các lệnh còn lại phải khai đúng số phần tử tạo ra
        /// (<c>Gd4AttackTests.EveryCreateTool_CountsExactlyTheElementsItCreates</c>). Ví dụ:
        /// <c>[WriteToolSampleSet(CountsExistingElements = new[] { TransformTools.RotateElements })]</c>.
        /// </summary>
        public string[] CountsExistingElements { get; set; } = new string[0];
    }

    /// <summary>
    /// Tham số hợp lệ cho từng lệnh ghi (để thử mọi lệnh ghi một lượt: cổng an toàn, tài liệu chỉ đọc, workshared…).
    /// <para>
    /// Đợt nâng cấp N0: lớp chia nhiều file (<c>partial</c>). Mẫu của 11 lệnh ghi có từ trước ở <see cref="Core"/> (file này);
    /// mẫu của đợt nâng cấp N&lt;N&gt; ở <c>WriteToolSamples.Nc&lt;N&gt;.cs</c>, trong một hàm mang
    /// <see cref="WriteToolSampleSetAttribute"/>. <see cref="Create"/> chạy mọi hàm đó (bộ của <see cref="Core"/> trước, các bộ
    /// khác theo tên lớp rồi tên hàm), báo lỗi nếu hai bộ cùng có mẫu một lệnh, rồi giữ mẫu của các lệnh có trong danh mục.
    /// <c>SafetyBypassTests.EveryWriteTool_HasASample_…</c> đỏ nếu một lệnh ghi không có mẫu;
    /// <c>Nc0ChoCamTests.EveryGatheredSample_BelongsToARealOrTestOnlyTool</c> đỏ nếu một mẫu không thuộc lệnh nào.
    /// </para>
    /// </summary>
    internal static partial class WriteToolSamples
    {
        /// <summary>Mẫu của mọi lệnh ghi trong danh mục thật (<see cref="ToolCatalog.CreateAll"/>).</summary>
        public static Dictionary<string, string> Create(FakeRevit revit) => Create(revit, ToolCatalog.CreateAll());

        /// <summary>Mẫu của mọi lệnh ghi trong <paramref name="tools"/> (test dùng danh mục có thêm nhóm lệnh thử).</summary>
        public static Dictionary<string, string> Create(FakeRevit revit, IEnumerable<ToolSpec> tools)
        {
            var names = new HashSet<string>(tools.Select(t => t.Name), StringComparer.Ordinal);
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> sample in All(revit))
            {
                if (names.Contains(sample.Key))
                {
                    result.Add(sample.Key, sample.Value);
                }
            }

            return result;
        }

        /// <summary>Mọi mẫu của mọi bộ (kể cả mẫu của lệnh không có trong danh mục thật, như nhóm lệnh thử của test).</summary>
        public static Dictionary<string, string> All(FakeRevit revit)
        {
            var all = new Dictionary<string, string>(StringComparer.Ordinal);
            var owner = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (MethodInfo method in SampleSets())
            {
                string where = method.DeclaringType!.Name + "." + method.Name;
                var set = (IReadOnlyDictionary<string, string>)method.Invoke(null, new object[] { revit })!;
                foreach (KeyValuePair<string, string> sample in set)
                {
                    if (owner.TryGetValue(sample.Key, out string? first))
                    {
                        throw new InvalidOperationException("Lệnh " + sample.Key + " có mẫu ở cả " + first + " và " + where + ".");
                    }

                    owner[sample.Key] = where;
                    all.Add(sample.Key, sample.Value);
                }
            }

            return all;
        }

        /// <summary>
        /// Lệnh ghi khai ở <see cref="WriteToolSampleSetAttribute.CountsExistingElements"/> của mọi bộ (lệnh mà số phần tử khai
        /// cho cổng không phải số phần tử mới thêm vào).
        /// </summary>
        public static IReadOnlyCollection<string> CountingExistingElements() => new HashSet<string>(
            SampleSets().SelectMany(m => m.GetCustomAttribute<WriteToolSampleSetAttribute>()!.CountsExistingElements),
            StringComparer.Ordinal);

        /// <summary>
        /// Các hàm mang <see cref="WriteToolSampleSetAttribute"/> trong bộ test, đã kiểm đúng dạng
        /// (<c>static</c>, một tham số <see cref="FakeRevit"/>, trả bảng tên lệnh → JSON). Sai dạng thì ném lỗi, không bỏ qua.
        /// </summary>
        public static IReadOnlyList<MethodInfo> SampleSets()
        {
            const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            List<MethodInfo> methods = typeof(WriteToolSamples).Assembly.GetTypes()
                .SelectMany(t => t.GetMethods(Any))
                .Where(m => m.GetCustomAttribute<WriteToolSampleSetAttribute>() != null)
                .OrderBy(m => m.DeclaringType == typeof(WriteToolSamples) && m.Name == nameof(Core) ? 0 : 1)
                .ThenBy(m => m.DeclaringType!.FullName, StringComparer.Ordinal)
                .ThenBy(m => m.Name, StringComparer.Ordinal)
                .ToList();
            foreach (MethodInfo method in methods)
            {
                System.Reflection.ParameterInfo[] parameters = method.GetParameters();
                bool shapeOk = method.IsStatic
                    && parameters.Length == 1 && parameters[0].ParameterType == typeof(FakeRevit)
                    && typeof(IReadOnlyDictionary<string, string>).IsAssignableFrom(method.ReturnType);
                if (!shapeOk)
                {
                    throw new InvalidOperationException(method.DeclaringType!.Name + "." + method.Name
                        + ": hàm mẫu phải là static Dictionary<string, string> Ten(FakeRevit revit).");
                }
            }

            return methods;
        }

        /// <summary>Mẫu của 11 lệnh ghi có từ trước đợt nâng cấp (giai đoạn 3 và bước test tổng thể).</summary>
        [WriteToolSampleSet(CountsExistingElements = new[] { ToolNames.SetParameter, ToolNames.DeleteElements, ToolNames.CreateLevel, ToolNames.MoveElements })]
        internal static Dictionary<string, string> Core(FakeRevit revit)
        {
            FakeElement wall = revit.AddWall(new XY(0, 0), new XY(6000, 0));
            FakeElement other = revit.AddWall(new XY(0, 3000), new XY(6000, 3000));
            return new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [ToolNames.CreateLevel] = "{\"levels\":[{\"elevation_mm\":8000,\"name\":\"Level 3\"}]}",
                [ToolNames.CreateGrids] = "{\"rectangular\":{\"x_spacings_mm\":[6000],\"y_spacings_mm\":[6000]}}",
                [ToolNames.CreateWalls] = "{\"level\":\"Level 1\",\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":9000},\"end\":{\"x_mm\":5000,\"y_mm\":9000}}]}",
                [ToolNames.CreateFloor] = "{\"level\":\"Level 1\",\"boundary\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":6000,\"y_mm\":0},{\"x_mm\":6000,\"y_mm\":4000},{\"x_mm\":0,\"y_mm\":4000}]}",
                [ToolNames.PlaceColumns] = "{\"level\":\"Level 1\",\"column_type\":\"300 x 450mm\",\"points\":[{\"x_mm\":0,\"y_mm\":0}]}",
                [ToolNames.PlaceDoorWindow] = "{\"kind\":\"door\",\"type\":\"0915 x 2134mm\",\"openings\":[{\"wall_id\":" + wall.Id + ",\"offset_mm\":1500}]}",
                [ToolNames.PlaceFamilyInstance] = "{\"family_type\":\"M_Table: 1525 x 762mm\",\"level\":\"Level 1\",\"instances\":[{\"x_mm\":1000,\"y_mm\":1000}]}",
                [ToolNames.SetParameter] = "{\"changes\":[{\"element_id\":" + wall.Id + ",\"parameter\":\"Comments\",\"value\":\"x\"}]}",
                [ToolNames.MoveElements] = "{\"element_ids\":[" + wall.Id + "],\"dx_mm\":500}",
                [ToolNames.CopyElements] = "{\"element_ids\":[" + wall.Id + "],\"dy_mm\":6000}",
                [ToolNames.DeleteElements] = "{\"element_ids\":[" + other.Id + "]}",
            };
        }
    }
}
