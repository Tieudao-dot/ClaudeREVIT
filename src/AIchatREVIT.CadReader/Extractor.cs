using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.Objects;
using ACadSharp.Tables;
using ACadSharp.XData;
using AIchatREVIT.Chat.Projects;
using AIchatREVIT.Json;

namespace AIchatREVIT.CadReader
{
    /// <summary>
    /// Rút dữ liệu trình bày của bản vẽ (không lấy từng nét): layer, kiểu chữ, kiểu kích thước, chữ đại diện theo layer, thống kê
    /// kích thước, block, khung tên, trang in, file tham chiếu, đối tượng không đọc được. Đi qua mỗi định nghĩa block đúng một lần,
    /// không bung block, nên block lồng vòng không làm lặp vô hạn.
    /// </summary>
    internal sealed class Extractor
    {
        private const int MaxDistinctTextsPerLayer = 2000;
        private const int MaxDistinctTexts = 40000;

        private sealed class TextSeen
        {
            public int Count;
            public string Where = string.Empty;
            public bool Legacy;
        }

        private sealed class TitleBlock
        {
            public int Inserts;
            public bool OnPaper;
            public int Attributes;
            public readonly List<JsonValue> Samples = new List<JsonValue>();
        }

        private readonly Dictionary<string, int> _layerCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Dictionary<string, TextSeen>> _texts = new Dictionary<string, Dictionary<string, TextSeen>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> _textByLayer = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _legacyStyles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> _inserts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, TitleBlock> _titles = new Dictionary<string, TitleBlock>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> _dimByType = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _dimByStyle = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> _dimValues = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly List<JsonValue> _overrides = new List<JsonValue>();
        private readonly Dictionary<string, int> _unknown = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private int _overrideTotal;
        private int _dimTotal;
        private int _textTotal;
        private int _distinct;
        private int _proxies;
        private int _entities;
        private bool _stopped;

        /// <summary><paramref name="truncated"/>: DXF thiếu dòng kết thúc, chỉ đọc được một phần; không còn đối tượng nào thì trả null.</summary>
        public static JsonValue? Extract(CadDocument document, bool dwg, int errors, bool truncated = false, string? version = null)
        {
            var extractor = new Extractor();
            foreach (BlockRecord block in document.BlockRecords)
            {
                extractor.Walk(block);
            }

            if (truncated && extractor._entities == 0)
            {
                return null;
            }

            JsonValue result = extractor.Result(document, dwg, errors, version ?? document.Header.Version.ToString());
            return result.Add("truncated", truncated);
        }

        private void Walk(BlockRecord block)
        {
            string name = block.Name ?? string.Empty;
            // Block ẩn danh *D chứa hình và chữ của chính đường kích thước: kích thước được đọc ở đối tượng kích thước.
            if (name.StartsWith("*D", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            bool model = string.Equals(name, BlockRecord.ModelSpaceName, StringComparison.OrdinalIgnoreCase);
            bool paper = !model && (name.StartsWith(BlockRecord.PaperSpaceName, StringComparison.OrdinalIgnoreCase) || block.Layout != null);
            string where = model ? "model" : paper ? "layout " + (block.Layout?.Name ?? name) : "block " + BlockName(block);
            foreach (Entity entity in block.Entities)
            {
                if (++_entities > CadLimits.MaxEntities)
                {
                    _stopped = true;
                    return;
                }

                Visit(entity, Cut(where, CadLimits.MaxNameChars), paper);
            }
        }

        private void Visit(Entity entity, string where, bool paper)
        {
            string layer = Name(entity.Layer?.Name);
            Add(_layerCounts, layer);
            switch (entity)
            {
                case AttributeDefinition _:
                    break; // chỉ là chỗ điền; giá trị thật nằm ở block được chèn
                case TextEntity text:
                    Text(layer, where, text.Value, text.Style);
                    break;
                case MText mtext:
                    Text(layer, where, DxfText.Plain(mtext.Value), mtext.Style, mtext.Value);
                    break;
                case MultiLeader leader when !string.IsNullOrEmpty(leader.ContextData?.TextLabel):
                    Text(layer, where, DxfText.Plain(leader.ContextData!.TextLabel), leader.ContextData.TextStyle, leader.ContextData.TextLabel);
                    break;
                case Dimension dimension:
                    Measure(dimension, layer);
                    break;
                case Insert insert:
                    Placed(insert, where, paper);
                    break;
                case UnknownEntity unknown:
                    Add(_unknown, Name(unknown.DxfClass?.DxfName ?? unknown.ObjectName));
                    break;
                case ProxyEntity _:
                    _proxies++;
                    break;
            }
        }

        private void Text(string layer, string where, string? value, TextStyle? style, string? raw = null)
        {
            string text = DxfText.Decode(value).Trim();
            if (text.Length == 0)
            {
                return;
            }

            _textTotal++;
            Add(_textByLayer, layer);
            text = Cut(text, CadLimits.MaxTextChars);
            if (!_texts.TryGetValue(layer, out Dictionary<string, TextSeen>? seen))
            {
                if (_texts.Count >= CadLimits.MaxLayers * 5)
                {
                    return;
                }

                _texts[layer] = seen = new Dictionary<string, TextSeen>(StringComparer.Ordinal);
            }

            if (!seen.TryGetValue(text, out TextSeen? entry))
            {
                if (seen.Count >= MaxDistinctTextsPerLayer || _distinct >= MaxDistinctTexts)
                {
                    return;
                }

                _distinct++;
                seen[text] = entry = new TextSeen { Where = where };
            }

            entry.Count++;
            entry.Legacy |= IsLegacy(text, style, raw);
        }

        private bool IsLegacy(string text, TextStyle? style, string? raw)
        {
            bool font = style != null && IsLegacyStyle(style);
            if (font)
            {
                _legacyStyles.Add(Name(style!.Name));
            }

            return (font || DxfText.UsesLegacyFontInline(raw)) && DxfText.WouldBeWrong(text);
        }

        /// <summary>Font của kiểu chữ: tên file (.ttf, .shx), font chữ lớn, và tên kiểu chữ TrueType AutoCAD ghi trong dữ liệu mở rộng.</summary>
        private static IEnumerable<string> Fonts(TextStyle style)
        {
            if (!string.IsNullOrEmpty(style.Filename))
            {
                yield return style.Filename;
            }

            if (!string.IsNullOrEmpty(style.BigFontFilename))
            {
                yield return style.BigFontFilename;
            }

            if (style.ExtendedData != null)
            {
                foreach (KeyValuePair<AppId, ExtendedData> pair in style.ExtendedData)
                {
                    foreach (ExtendedDataString record in pair.Value.Records.OfType<ExtendedDataString>())
                    {
                        yield return record.Value;
                    }
                }
            }
        }

        private static bool IsLegacyStyle(TextStyle style) => Fonts(style).Any(DxfText.IsLegacyFont);

        private void Measure(Dimension dimension, string layer)
        {
            _dimTotal++;
            string type = dimension.GetType().Name.Replace("Dimension", string.Empty);
            Add(_dimByType, type);
            string style = Name(dimension.Style?.Name);
            Add(_dimByStyle, style);

            // Góc trong file lưu bằng radian (đổi bằng hàm của thư viện đọc file, không phải đơn vị mô hình Revit). IsAngular của thư viện đúng cả với đường kính, toạ độ nên không dùng.
            bool angle = dimension is DimensionAngular2Line || dimension is DimensionAngular3Pt;
            double measured = angle ? CSMath.MathHelper.RadToDeg(dimension.Measurement) : dimension.Measurement;
            string number = double.IsNaN(measured) || double.IsInfinity(measured) ? "?" : measured.ToString("0.###", CultureInfo.InvariantCulture) + (angle ? "°" : string.Empty);
            if (_dimValues.Count < MaxDistinctTexts || _dimValues.ContainsKey(number))
            {
                Add(_dimValues, number);
            }

            string written = dimension.Text ?? string.Empty;
            if (written.Length == 0 || written == "<>")
            {
                return;
            }

            _overrideTotal++;
            if (_overrides.Count >= CadLimits.MaxDimensionOverrides)
            {
                return;
            }

            string shown = written.Trim().Length == 0 ? string.Empty : DxfText.Decode(DxfText.Plain(written)).Trim();
            _overrides.Add(JsonValue.NewObject()
                .Add("layer", layer)
                .Add("style", style)
                .Add("measured", number)
                .Add("written", Cut(shown, CadLimits.MaxTextChars))
                .Add("legacy", IsLegacy(shown, dimension.Style?.Style, written)));
        }

        /// <summary>Block động tạo bản ẩn danh *U...: đưa về tên block gốc.</summary>
        private static string BlockName(BlockRecord block)
        {
            string name = block.Name ?? string.Empty;
            if (name.StartsWith("*", StringComparison.Ordinal) && block.Source?.Name is string source)
            {
                name = source;
            }

            return Cut(name, CadLimits.MaxNameChars);
        }

        private void Placed(Insert insert, string where, bool paper)
        {
            if (insert.Block == null)
            {
                return;
            }

            string name = BlockName(insert.Block);
            Add(_inserts, name);
            if (insert.Attributes == null || insert.Attributes.Count() == 0)
            {
                return;
            }

            if (!_titles.TryGetValue(name, out TitleBlock? title))
            {
                _titles[name] = title = new TitleBlock();
            }

            title.Inserts++;
            title.OnPaper |= paper;
            title.Attributes = Math.Max(title.Attributes, insert.Attributes.Count());
            if (title.Samples.Count >= CadLimits.MaxInsertsPerTitleBlock)
            {
                return;
            }

            var values = JsonValue.NewArray();
            foreach (AttributeEntity attribute in insert.Attributes.Take(CadLimits.MaxAttributesPerInsert))
            {
                string value = DxfText.Decode(attribute.MText != null ? DxfText.Plain(attribute.MText.Value) : attribute.Value).Trim();
                value = Cut(value, CadLimits.MaxTextChars);
                values.Append(JsonValue.NewObject()
                    .Add("tag", Name(attribute.Tag))
                    .Add("value", value)
                    .Add("legacy", IsLegacy(value, attribute.Style, attribute.MText?.Value)));
            }

            title.Samples.Add(JsonValue.NewObject().Add("where", where).Add("values", values));
        }

        private JsonValue Result(CadDocument document, bool dwg, int errors, string version)
        {
            var result = JsonValue.NewObject()
                .Add("format", dwg ? "DWG" : "DXF")
                .Add("version", version)
                .Add("units", document.Header.InsUnits.ToString())
                .Add("errors", errors)
                .Add("stopped", _stopped)
                .Add("proxies", _proxies);

            // Layer: theo số đối tượng nhiều trước.
            List<Layer> layers = document.Layers.ToList();
            var layerArray = JsonValue.NewArray();
            foreach (Layer layer in layers.OrderByDescending(l => Count(_layerCounts, Name(l.Name))).ThenBy(l => l.Name, StringComparer.OrdinalIgnoreCase).Take(CadLimits.MaxLayers))
            {
                layerArray.Append(JsonValue.NewObject()
                    .Add("name", Name(layer.Name))
                    .Add("color", ColorText(layer.Color))
                    .Add("linetype", Name(layer.LineType?.Name))
                    .Add("lineweight", Weight(layer.LineWeight))
                    .Add("on", layer.IsOn)
                    .Add("frozen", (layer.Flags & LayerFlags.Frozen) != 0)
                    .Add("plot", layer.PlotFlag)
                    .Add("objects", Count(_layerCounts, Name(layer.Name))));
            }

            result.Add("layers", layerArray).Add("layerTotal", layers.Count);

            List<TextStyle> textStyles = document.TextStyles.Where(s => !s.IsShapeFile && !string.IsNullOrEmpty(s.Name)).ToList();
            var styleArray = JsonValue.NewArray();
            foreach (TextStyle style in textStyles.Take(CadLimits.MaxStyles))
            {
                styleArray.Append(JsonValue.NewObject()
                    .Add("name", Name(style.Name))
                    .Add("font", Name(string.Join(" / ", Fonts(style).Select(DxfText.FileName).Distinct())))
                    .Add("height", Number(style.Height))
                    .Add("width", Number(style.Width))
                    .Add("legacy", IsLegacyStyle(style)));
            }

            result.Add("textStyles", styleArray).Add("textStyleTotal", textStyles.Count);

            List<DimensionStyle> dimStyles = document.DimensionStyles.ToList();
            var dimStyleArray = JsonValue.NewArray();
            foreach (DimensionStyle style in dimStyles.OrderByDescending(s => Count(_dimByStyle, Name(s.Name))).Take(CadLimits.MaxStyles))
            {
                dimStyleArray.Append(JsonValue.NewObject()
                    .Add("name", Name(style.Name))
                    .Add("textHeight", Number(style.TextHeight))
                    .Add("arrow", Number(style.ArrowSize))
                    .Add("scale", Number(style.ScaleFactor))
                    .Add("linearFactor", Number(style.LinearScaleFactor))
                    .Add("decimals", style.DecimalPlaces)
                    .Add("textStyle", Name(style.Style?.Name))
                    .Add("used", Count(_dimByStyle, Name(style.Name))));
            }

            result.Add("dimStyles", dimStyleArray).Add("dimStyleTotal", dimStyles.Count);
            result.Add("texts", Texts()).Add("textTotal", _textTotal).Add("textByLayer", Counts(_textByLayer, CadLimits.MaxLayers));
            result.Add("legacyStyles", JsonValue.ArrayOf(_legacyStyles.Take(CadLimits.MaxStyles)));

            result.Add("dims", JsonValue.NewObject()
                .Add("total", _dimTotal)
                .Add("byType", Counts(_dimByType, 20))
                .Add("byStyle", Counts(_dimByStyle, CadLimits.MaxStyles))
                .Add("values", Counts(_dimValues, CadLimits.MaxDimensionValues))
                .Add("valueTotal", _dimValues.Count)
                .Add("overrides", Array(_overrides))
                .Add("overrideTotal", _overrideTotal));

            result.Add("blocks", Counts(_inserts.Where(p => !p.Key.StartsWith("*", StringComparison.Ordinal)).ToDictionary(p => p.Key, p => p.Value), CadLimits.MaxBlocks))
                .Add("blockTotal", _inserts.Keys.Count(k => !k.StartsWith("*", StringComparison.Ordinal)));

            var titles = JsonValue.NewArray();
            foreach (KeyValuePair<string, TitleBlock> pair in _titles.OrderByDescending(p => p.Value.OnPaper).ThenByDescending(p => p.Value.Attributes)
                .ThenBy(p => p.Key, StringComparer.OrdinalIgnoreCase).Take(CadLimits.MaxTitleBlocks))
            {
                titles.Append(JsonValue.NewObject()
                    .Add("block", pair.Key)
                    .Add("inserts", pair.Value.Inserts)
                    .Add("onLayout", pair.Value.OnPaper)
                    .Add("samples", Array(pair.Value.Samples)));
            }

            result.Add("titleBlocks", titles).Add("titleBlockTotal", _titles.Count);
            Layouts(document, result);
            External(document, result);
            result.Add("unknown", Counts(_unknown, CadLimits.MaxUnknownClasses)).Add("unknownTotal", _unknown.Values.Sum());
            return result;
        }

        /// <summary>Chữ đại diện: mỗi layer chữ hay gặp trước; chia đều lượt giữa các layer cho tới trần chung.</summary>
        private JsonValue Texts()
        {
            var ranked = _texts.OrderByDescending(p => p.Value.Values.Sum(v => v.Count)).ThenBy(p => p.Key, StringComparer.OrdinalIgnoreCase)
                .Select(p => (Layer: p.Key, Items: p.Value.OrderByDescending(v => v.Value.Count).Take(CadLimits.MaxTextsPerLayer).ToList()))
                .ToList();
            var taken = ranked.Select(r => 0).ToArray();
            int total = 0;
            bool more = true;
            for (int round = 0; more && total < CadLimits.MaxTexts; round++)
            {
                more = false;
                for (int i = 0; i < ranked.Count && total < CadLimits.MaxTexts; i++)
                {
                    if (round < ranked[i].Items.Count)
                    {
                        taken[i]++;
                        total++;
                        more = true;
                    }
                }
            }

            var result = JsonValue.NewArray();
            for (int i = 0; i < ranked.Count; i++)
            {
                foreach (KeyValuePair<string, TextSeen> item in ranked[i].Items.Take(taken[i]))
                {
                    result.Append(JsonValue.NewObject()
                        .Add("layer", ranked[i].Layer)
                        .Add("where", item.Value.Where)
                        .Add("text", item.Key)
                        .Add("count", item.Value.Count)
                        .Add("legacy", item.Value.Legacy));
                }
            }

            return result;
        }

        private static void Layouts(CadDocument document, JsonValue result)
        {
            var array = JsonValue.NewArray();
            List<Layout> layouts = document.Layouts == null
                ? new List<Layout>()
                : document.Layouts.Where(l => !string.Equals(l.Name, Layout.ModelLayoutName, StringComparison.OrdinalIgnoreCase)).OrderBy(l => l.TabOrder).ToList();
            foreach (Layout layout in layouts.Take(CadLimits.MaxLayouts))
            {
                var viewports = JsonValue.NewArray();
                List<Viewport> all = layout.AssociatedBlock?.Entities.OfType<Viewport>().Where(v => !v.RepresentsPaper).ToList() ?? new List<Viewport>();
                foreach (Viewport viewport in all.Take(CadLimits.MaxViewports))
                {
                    viewports.Append(JsonValue.NewObject()
                        .Add("width", Number(viewport.Width))
                        .Add("height", Number(viewport.Height))
                        .Add("modelPerPaper", viewport.Height > 0 && viewport.ViewHeight > 0 ? Number(viewport.ViewHeight / viewport.Height) : string.Empty));
                }

                array.Append(JsonValue.NewObject()
                    .Add("name", Name(layout.Name))
                    .Add("paper", Name(layout.PaperSize))
                    .Add("width", Number(layout.PaperWidth))
                    .Add("height", Number(layout.PaperHeight))
                    .Add("plotScale", layout.NumeratorScale > 0 && layout.DenominatorScale > 0 ? Number(layout.NumeratorScale) + ":" + Number(layout.DenominatorScale) : string.Empty)
                    .Add("viewportTotal", all.Count)
                    .Add("viewports", viewports));
            }

            result.Add("layouts", array).Add("layoutTotal", layouts.Count);
        }

        /// <summary>Xref, ảnh, PDF lót nền: chỉ TÊN file, không đọc.</summary>
        private static void External(CadDocument document, JsonValue result)
        {
            var files = new List<(string Kind, string Name)>();
            foreach (BlockRecord block in document.BlockRecords)
            {
                string? path = block.BlockEntity?.XRefPath;
                if (!string.IsNullOrEmpty(path))
                {
                    files.Add(("xref", DxfText.FileName(path!)));
                }
            }

            if (document.ImageDefinitions != null)
            {
                files.AddRange(document.ImageDefinitions.Select(i => ("image", DxfText.FileName(i.FileName ?? string.Empty))));
            }

            if (document.PdfDefinitions != null)
            {
                files.AddRange(document.PdfDefinitions.Select(p => ("pdf underlay", DxfText.FileName(p.File ?? string.Empty))));
            }

            files = files.Where(f => f.Name.Length > 0).Distinct().ToList();
            var array = JsonValue.NewArray();
            foreach ((string kind, string name) in files.Take(CadLimits.MaxExternalFiles))
            {
                array.Append(JsonValue.NewObject().Add("kind", kind).Add("name", Name(name)));
            }

            result.Add("external", array).Add("externalTotal", files.Count);
        }

        private static string ColorText(Color color)
        {
            if (color.IsByLayer || color.IsByBlock)
            {
                return color.IsByLayer ? "ByLayer" : "ByBlock";
            }

            return color.IsTrueColor
                ? "#" + color.R.ToString("X2", CultureInfo.InvariantCulture) + color.G.ToString("X2", CultureInfo.InvariantCulture) + color.B.ToString("X2", CultureInfo.InvariantCulture)
                : color.Index.ToString(CultureInfo.InvariantCulture);
        }

        private static string Weight(LineWeightType weight) =>
            (short)weight >= 0 ? ((short)weight / 100.0).ToString("0.00", CultureInfo.InvariantCulture) : "default";

        private static string Number(double value) =>
            double.IsNaN(value) || double.IsInfinity(value) ? "?" : value.ToString("0.###", CultureInfo.InvariantCulture);

        private static string Name(string? text) => Cut(DxfText.Decode(text), CadLimits.MaxNameChars);

        /// <summary>Cắt không tách cặp surrogate.</summary>
        private static string Cut(string text, int max)
        {
            if (text.Length <= max)
            {
                return text;
            }

            int end = char.IsHighSurrogate(text[max - 1]) ? max - 1 : max;
            return text.Substring(0, end) + "…";
        }

        private static void Add(Dictionary<string, int> counts, string key) => counts[key] = Count(counts, key) + 1;

        private static int Count(Dictionary<string, int> counts, string key) => counts.TryGetValue(key, out int value) ? value : 0;

        private static JsonValue Counts(Dictionary<string, int> counts, int max)
        {
            var array = JsonValue.NewArray();
            foreach (KeyValuePair<string, int> pair in counts.OrderByDescending(p => p.Value).ThenBy(p => p.Key, StringComparer.OrdinalIgnoreCase).Take(max))
            {
                array.Append(JsonValue.NewObject().Add("name", pair.Key).Add("count", pair.Value));
            }

            return array;
        }

        private static JsonValue Array(IEnumerable<JsonValue> items)
        {
            var array = JsonValue.NewArray();
            foreach (JsonValue item in items)
            {
                array.Append(item);
            }

            return array;
        }
    }
}
