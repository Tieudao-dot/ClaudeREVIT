using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp N6 (09/12/2026): đọc đường nét của file CAD đã link hay nhập vào dự án (<c>read_cad_lines</c>), để Claude
    /// dựng lại bằng các lệnh vẽ (tường, sàn…; các lệnh đó vẫn qua cổng an toàn như thường). Đăng ký ở <see cref="ToolGroups"/>
    /// (<c>// nc6</c>). Lệnh đọc: không qua cổng, không mở Transaction.
    /// <para>
    /// Toạ độ trả về là mm theo gốc nội bộ của dự án (như các lệnh vẽ), đã áp phép đặt file CAD (dời, xoay, tỉ lệ), nên không phụ
    /// thuộc đơn vị của file CAD. Nét gom theo lớp (layer); đường gấp khúc và đường cong khác (spline, ellipse) trả thành đoạn
    /// thẳng; cung tròn trả ba điểm (đầu, giữa, cuối); đường tròn kín trả tâm và bán kính. Phân trang bằng <c>limit</c> /
    /// <c>offset</c> trên danh sách nét đã sắp (theo lớp, rồi theo thứ tự trong file).
    /// </para>
    /// </summary>
    internal static class CadTools
    {
        public const string ReadCadLines = "read_cad_lines";

        public static readonly IToolGroup Group = new ToolGroup(
            "nc6-cad",
            new ToolEntry(ReadCadLines, "Đọc đường nét CAD", CreateReadCadLines));

        /// <summary>Khoảng chữ dành cho phần đầu / cuối của kết quả (số kỹ thuật).</summary>
        private const int ResultReserveChars = 2000;

        /// <summary>Độ dài nhỏ nhất của một đoạn (mm) để kể (đoạn ngắn hơn là điểm trùng của đường gấp khúc; số kỹ thuật).</summary>
        private const double MinSegmentMm = 0.05;

        private static ToolSpec CreateReadCadLines()
        {
            ObjectSchema schema = new ObjectSchema()
                .Optional("cad", Schema.Name("CAD file name as listed (e.g. \"plan.dwg\"). Omit cad and cad_id to list the CAD files and their layers."))
                .Optional("cad_id", Schema.ElementId("Id of the placed CAD file (use it when the same file is placed more than once)."))
                .Optional("layers", new ArraySchema("Only these layers (case-insensitive).", Schema.Name("Layer name."), 1, ToolLimits.MaxCadLayersListed))
                .Optional("level", Schema.Name("Report the CAD elevation relative to this level."))
                .Optional("limit", new NumberSchema("Maximum number of segments to return.", 1, ToolLimits.MaxCadSegments, integer: true,
                    defaultValue: ToolLimits.MaxCadSegments))
                .Optional("offset", new NumberSchema("Skip this many segments first (next page).", 0, int.MaxValue / 2, integer: true, defaultValue: 0));

            return new ToolSpec(
                ReadCadLines,
                "Read the lines, arcs and circles of a CAD file (DWG, DXF...) linked or imported into the project, grouped by layer, in mm from "
                + "the project's internal origin (the same coordinates the drawing tools use), so you can redraw them, e.g. walls along a wall "
                + "layer. Lines are [x1,y1,x2,y2], arcs [start x,y, mid x,y, end x,y], circles [cx,cy,r]; polylines and curves come as "
                + "lines. Without cad lists the CAD files and their layers. Paged with limit/offset. Read-only.",
                schema,
                writes: false,
                destructive: false,
                prepare: args =>
                {
                    Args.NotBoth(args, "cad", "cad_id");
                    string? cad = Args.Str(args, "cad");
                    long? cadId = args["cad_id"].AsInt64;
                    List<string>? layers = Args.Has(args, "layers") ? args["layers"].Items.Select(v => v.AsString!.Trim()).ToList() : null;
                    if (layers != null && cad == null && cadId == null)
                    {
                        throw new ToolException("layers needs cad or cad_id: call read_cad_lines without arguments to list the CAD files and their "
                            + "layers, then call it again with cad and layers.");
                    }

                    string? level = Args.Str(args, "level");
                    int limit = Args.Int(args, "limit", ToolLimits.MaxCadSegments);
                    int offset = Args.Int(args, "offset", 0);
                    return context => cad == null && cadId == null
                        ? ListFiles(context, level)
                        : Read(context, Find(context, cad, cadId), layers, level, limit, offset);
                });
        }

        // ---------------- Liệt kê file CAD ----------------

        private static JsonValue ListFiles(ToolContext context, string? levelName)
        {
            LevelInfo? level = levelName != null ? context.FindLevel(levelName, "level") : null;
            List<Nc6CadImport> imports = Sorted(context.Backend.GetNc6CadImports());
            JsonValue files = JsonValue.NewArray();
            int layersLeft = ToolLimits.MaxCadLayersListed;
            bool layersCut = false;
            foreach (Nc6CadImport import in imports)
            {
                JsonValue item = Header(context, import, level);
                List<string> layers = import.Layers.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
                item.Add("layer_count", layers.Count);
                item.Add("layers", JsonValue.ArrayOf(layers.Take(layersLeft)));
                layersCut |= layers.Count > layersLeft;
                layersLeft = Math.Max(0, layersLeft - layers.Count);
                files.Append(item);
            }

            JsonValue result = JsonValue.NewObject().Add("total", imports.Count).Add("cad_files", files);
            if (imports.Count == 0)
            {
                result.Add("note", "The project has no linked or imported CAD files. Ask the user to link one (Insert > Link CAD) and try again.");
            }
            else if (layersCut)
            {
                result.Add("note", "Only " + Count(ToolLimits.MaxCadLayersListed) + " layer names are listed in total. Call read_cad_lines with cad (or "
                    + "cad_id) to see every layer of one file with its number of segments.");
            }

            return Fit(result, "cad_files");
        }

        // ---------------- Đọc nét của một file ----------------

        private static JsonValue Read(ToolContext context, Nc6CadImport import, List<string>? layerFilter, string? levelName, int limit, int offset)
        {
            LevelInfo? level = levelName != null ? context.FindLevel(levelName, "level") : null;
            Nc6CadGeometry geometry = context.Backend.ReadNc6CadGeometry(import.Id, ToolLimits.MaxCadCurvesRead);
            List<Item> all = Flatten(context, geometry);
            var counts = all.GroupBy(i => i.Layer, StringComparer.OrdinalIgnoreCase)
                .Select(g => new KeyValuePair<string, int>(g.First().Layer, g.Count()))
                .OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase)
                .ToList();

            List<Item> chosen = all;
            if (layerFilter != null)
            {
                var known = new HashSet<string>(counts.Select(c => c.Key).Concat(import.Layers), StringComparer.OrdinalIgnoreCase);
                List<string> unknown = layerFilter.Where(l => !known.Contains(l)).ToList();
                if (unknown.Count > 0)
                {
                    throw new ToolException("layers: " + ToolErrors.NotFound("layer", unknown[0], known.OrderBy(n => n, StringComparer.OrdinalIgnoreCase))
                        + " (file \"" + import.Name + "\").");
                }

                var wanted = new HashSet<string>(layerFilter, StringComparer.OrdinalIgnoreCase);
                chosen = all.Where(i => wanted.Contains(i.Layer)).ToList();
            }

            JsonValue result = Header(context, import, level)
                .Add("total", chosen.Count)
                .Add("offset", offset);

            // Nét của trang, gom theo lớp; dừng sớm nếu kết quả sắp quá MaxResultChars.
            var groups = new List<KeyValuePair<string, LayerJson>>();
            int length = 0;
            int returned = 0;
            foreach (Item item in chosen.Skip(offset).Take(limit))
            {
                length += item.Json.ToJson().Length + 1;
                if (length > ToolLimits.MaxResultChars - ResultReserveChars - (offset == 0 ? CountsLength(counts) : 0))
                {
                    break;
                }

                LayerJson layer;
                if (groups.Count == 0 || !string.Equals(groups[groups.Count - 1].Key, item.Layer, StringComparison.OrdinalIgnoreCase))
                {
                    layer = new LayerJson(item.Layer);
                    groups.Add(new KeyValuePair<string, LayerJson>(item.Layer, layer));
                }
                else
                {
                    layer = groups[groups.Count - 1].Value;
                }

                layer.Add(item);
                returned++;
            }

            JsonValue layersJson = JsonValue.NewArray();
            foreach (KeyValuePair<string, LayerJson> group in groups)
            {
                layersJson.Append(group.Value.ToJson());
            }

            result.Add("returned", returned).Add("layers", layersJson);
            if (offset == 0)
            {
                JsonValue countJson = JsonValue.NewArray();
                foreach (KeyValuePair<string, int> count in counts.Take(ToolLimits.MaxCadLayersListed))
                {
                    countJson.Append(JsonValue.NewObject().Add("name", count.Key).Add("segments", count.Value));
                }

                result.Add("layer_counts", countJson);
            }

            int approximated = chosen.Skip(offset).Take(returned).Count(i => i.Approximated);
            if (approximated > 0)
            {
                result.Add("approximated", approximated);
            }

            var notes = new List<string>();
            int shownEnd = Math.Min(chosen.Count, offset) + returned;
            if (chosen.Count > shownEnd)
            {
                notes.Add(Count(chosen.Count - shownEnd) + " more segments are not listed. Call read_cad_lines again with offset=" + Count(shownEnd)
                    + (layerFilter == null ? ", or choose layers." : "."));
            }
            else if (chosen.Count == 0)
            {
                notes.Add(layerFilter != null ? "These layers have no lines, arcs or circles." : "The CAD file has no lines, arcs or circles that Revit can read.");
            }
            else if (returned == 0)
            {
                notes.Add("offset=" + Count(offset) + " is past the end: there are only " + Count(chosen.Count) + " segments. Use a smaller offset.");
            }

            if (approximated > 0)
            {
                notes.Add(Count(approximated) + " segments approximate polylines or curves (splines, ellipses).");
            }

            if (geometry.Truncated)
            {
                notes.Add("The file has more than " + Count(ToolLimits.MaxCadCurvesRead) + " curves; only the first " + Count(ToolLimits.MaxCadCurvesRead)
                    + " were read. Ask the user to link a smaller drawing or only the needed layers.");
            }

            if (notes.Count > 0)
            {
                result.Add("note", string.Join(" ", notes));
            }

            return result;
        }

        private static JsonValue Header(ToolContext context, Nc6CadImport import, LevelInfo? level)
        {
            LevelInfo? own = import.LevelId.HasValue ? context.Levels.FirstOrDefault(l => l.Id == import.LevelId.Value) : null;
            LevelInfo? reference = level ?? own;
            JsonValue item = JsonValue.NewObject()
                .Add("id", import.Id)
                .Add("name", import.Name)
                .Add("linked", import.IsLinked);
            if (own != null)
            {
                item.Add("level", own.Name);
            }

            if (import.OwnerViewName != null)
            {
                item.Add("only_in_view", import.OwnerViewName);
            }

            return item
                .Add("elevation_mm", JsonValue.From(Round(context.Mm(import.Elevation - (reference?.Elevation ?? 0)))))
                .Add("elevation_from", reference != null ? "level " + reference.Name : "internal origin");
        }

        private static Nc6CadImport Find(ToolContext context, string? name, long? id)
        {
            List<Nc6CadImport> imports = Sorted(context.Backend.GetNc6CadImports());
            if (id.HasValue)
            {
                return imports.FirstOrDefault(i => i.Id == id.Value)
                    ?? throw new ToolException("cad_id: no CAD file is placed with the id " + id.Value.ToString(CultureInfo.InvariantCulture)
                        + ". Call read_cad_lines without arguments to list the CAD files.");
            }

            string wanted = name!.Trim();
            List<Nc6CadImport> matches = imports.Where(i => string.Equals(i.Name, wanted, StringComparison.OrdinalIgnoreCase)).ToList();
            if (matches.Count == 0)
            {
                // Cho phép bỏ đuôi file ("plan" cho "plan.dwg").
                matches = imports.Where(i => string.Equals(WithoutExtension(i.Name), wanted, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            if (matches.Count == 1)
            {
                return matches[0];
            }

            if (matches.Count > 1)
            {
                throw new ToolException("cad: the file \"" + wanted + "\" is placed more than once: "
                    + string.Join(", ", matches.Select(i => "id " + i.Id.ToString(CultureInfo.InvariantCulture)))
                    + ". Call read_cad_lines again with cad_id.");
            }

            throw new ToolException("cad: " + ToolErrors.NotFound("CAD file", wanted, imports.Select(i => i.Name))
                + " Call read_cad_lines without arguments to list the CAD files.");
        }

        private static List<Nc6CadImport> Sorted(IReadOnlyList<Nc6CadImport> imports) =>
            imports.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ThenBy(i => i.Id).ToList();

        // ---------------- Đổi nét ra toạ độ dự án (hàm thuần) ----------------

        /// <summary>Mọi nét của file, toạ độ dự án (mm), sắp theo lớp rồi theo thứ tự trong file.</summary>
        private static List<Item> Flatten(ToolContext context, Nc6CadGeometry geometry)
        {
            var items = new List<Item>();
            int order = 0;
            foreach (Nc6CadPart part in geometry.Parts)
            {
                foreach (Nc6CadCurve curve in part.Curves)
                {
                    foreach (Item item in ToItems(context, part.Transform, curve))
                    {
                        item.Order = order++;
                        items.Add(item);
                    }
                }
            }

            return items.OrderBy(i => i.Layer, StringComparer.OrdinalIgnoreCase).ThenBy(i => i.Order).ToList();
        }

        private static IEnumerable<Item> ToItems(ToolContext context, Nc6Transform transform, Nc6CadCurve curve)
        {
            List<double[]> points = curve.Points.Select(p => Mm(context, transform.Apply(p))).ToList();
            switch (curve.Kind)
            {
                case Nc6CurveKind.Circle when points.Count >= 1:
                    yield return new Item(curve.Layer, ItemKind.Circle, new[] { points[0][0], points[0][1], Round(context.Mm(curve.Radius * transform.PlanScale)) }, false);
                    break;
                case Nc6CurveKind.Arc when points.Count >= 3:
                    yield return new Item(curve.Layer, ItemKind.Arc, new[] { points[0][0], points[0][1], points[1][0], points[1][1], points[2][0], points[2][1] }, false);
                    break;
                case Nc6CurveKind.Line when points.Count >= 2:
                    if (Long(points[0], points[1]))
                    {
                        yield return Line(curve.Layer, points[0], points[1], false);
                    }

                    break;
                case Nc6CurveKind.Polyline:
                    for (int i = 1; i < points.Count; i++)
                    {
                        if (Long(points[i - 1], points[i]))
                        {
                            yield return Line(curve.Layer, points[i - 1], points[i], curve.Approximated);
                        }
                    }

                    break;
            }
        }

        private static Item Line(string layer, double[] a, double[] b, bool approximated) =>
            new Item(layer, ItemKind.Line, new[] { a[0], a[1], b[0], b[1] }, approximated);

        private static bool Long(double[] a, double[] b) => Math.Abs(a[0] - b[0]) + Math.Abs(a[1] - b[1]) >= MinSegmentMm;

        private static double[] Mm(ToolContext context, Nc6Point p) => new[] { Round(context.Mm(p.X)), Round(context.Mm(p.Y)) };

        /// <summary>Làm tròn 0,1 mm (đủ cho bản vẽ, giữ kết quả ngắn).</summary>
        private static double Round(double mm)
        {
            double value = Math.Round(mm, 1, MidpointRounding.AwayFromZero);
            return value == 0 ? 0 : value; // không trả "-0"
        }

        private static string WithoutExtension(string name)
        {
            int dot = name.LastIndexOf('.');
            return dot > 0 ? name.Substring(0, dot) : name;
        }

        private static int CountsLength(List<KeyValuePair<string, int>> counts) =>
            counts.Take(ToolLimits.MaxCadLayersListed).Sum(c => c.Key.Length + 30);

        private static string Count(int value) => value.ToString(CultureInfo.InvariantCulture);

        /// <summary>Danh sách file quá dài (rất nhiều file CAD): bớt mục cuối cho vừa <see cref="ToolLimits.MaxResultChars"/>.</summary>
        private static JsonValue Fit(JsonValue result, string arrayKey)
        {
            if (result.ToJson().Length <= ToolLimits.MaxResultChars - ResultReserveChars)
            {
                return result;
            }

            JsonValue items = result[arrayKey];
            var kept = JsonValue.NewArray();
            int length = 0;
            int count = 0;
            foreach (JsonValue item in items.Items)
            {
                length += item.ToJson().Length + 1;
                if (length > ToolLimits.MaxResultChars - (2 * ResultReserveChars))
                {
                    break;
                }

                kept.Append(item);
                count++;
            }

            return JsonValue.NewObject()
                .Add("total", result["total"].AsInt64 ?? 0)
                .Add(arrayKey, kept)
                .Add("note", "Only the first " + Count(count) + " CAD files fit in one answer. Read one file with cad or cad_id.");
        }

        private enum ItemKind
        {
            Line,
            Arc,
            Circle,
        }

        /// <summary>Một nét đã đổi ra mm theo toạ độ dự án.</summary>
        private sealed class Item
        {
            public Item(string layer, ItemKind kind, double[] numbers, bool approximated)
            {
                Layer = layer;
                Kind = kind;
                Numbers = numbers;
                Approximated = approximated;
                Json = JsonValue.NewArray();
                foreach (double n in numbers)
                {
                    Json.Append(JsonValue.From(n));
                }
            }

            public string Layer { get; }

            public ItemKind Kind { get; }

            public double[] Numbers { get; }

            public bool Approximated { get; }

            public int Order { get; set; }

            public JsonValue Json { get; }
        }

        /// <summary>Một lớp trong kết quả: <c>{"name", "lines", "arcs", "circles"}</c> (mảng rỗng thì bỏ).</summary>
        private sealed class LayerJson
        {
            private readonly string _name;
            private readonly JsonValue _lines = JsonValue.NewArray();
            private readonly JsonValue _arcs = JsonValue.NewArray();
            private readonly JsonValue _circles = JsonValue.NewArray();

            public LayerJson(string name)
            {
                _name = name;
            }

            public void Add(Item item)
            {
                switch (item.Kind)
                {
                    case ItemKind.Arc:
                        _arcs.Append(item.Json);
                        break;
                    case ItemKind.Circle:
                        _circles.Append(item.Json);
                        break;
                    default:
                        _lines.Append(item.Json);
                        break;
                }
            }

            public JsonValue ToJson()
            {
                JsonValue json = JsonValue.NewObject().Add("name", _name);
                if (_lines.Count > 0)
                {
                    json.Add("lines", _lines);
                }

                if (_arcs.Count > 0)
                {
                    json.Add("arcs", _arcs);
                }

                if (_circles.Count > 0)
                {
                    json.Add("circles", _circles);
                }

                return json;
            }
        }
    }
}
