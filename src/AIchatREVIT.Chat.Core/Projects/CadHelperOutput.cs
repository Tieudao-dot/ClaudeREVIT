using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using AIchatREVIT.Json;

namespace AIchatREVIT.Chat.Projects
{
    /// <summary>
    /// Đọc đầu ra của chương trình đọc DWG (định dạng ghi ở <c>src/AIchatREVIT.CadReader/Program.cs</c>) và dựng bản tóm tắt cho
    /// trợ lý. Đầu ra là dữ liệu không tin cậy (rút từ file của khách): sai định dạng thì cả file là "không đọc được", mọi chuỗi
    /// được làm sạch và cắt lại ở đây. Chữ nghi sai do font cũ không tới trợ lý: chỉ báo số đoạn và font.
    /// </summary>
    internal static class CadHelperOutput
    {
        private const string Header = "AICHATCAD 1";

        public static DocumentContent Parse(byte[] output, ISuspectTextDetector suspect, CancellationToken token)
        {
            int position = 0;
            if (ReadLine(output, ref position) != Header)
            {
                return Failed();
            }

            switch (ReadLine(output, ref position))
            {
                case "status damaged":
                    return DocumentContent.Unreadable(ReadReason.Damaged);
                case "status toobig":
                    return DocumentContent.Unreadable(ReadReason.TooLarge);
                case "status unsupported":
                    return DocumentContent.Unreadable(ReadReason.CadUnsupportedVersion);
                case "status ok":
                    break;
                default:
                    return Failed();
            }

            string? size = ReadLine(output, ref position);
            if (size == null || !size.StartsWith("J ", StringComparison.Ordinal)
                || !int.TryParse(size.Substring(2), NumberStyles.None, CultureInfo.InvariantCulture, out int length)
                || length <= 0 || length > output.Length - position - 1 || output[position + length] != '\n')
            {
                return Failed();
            }

            string json = Encoding.UTF8.GetString(output, position, length);
            position += length + 1;
            if (ReadLine(output, ref position) != "end")
            {
                return Failed();
            }

            JsonValue data;
            try
            {
                data = JsonParser.Parse(json);
            }
            catch (JsonParseException)
            {
                return Failed();
            }

            return data.Kind == JsonKind.Object ? Summary(data, suspect, token) : Failed();
        }

        private static DocumentContent Failed() => DocumentContent.Unreadable(ReadReason.ReaderFailed);

        private static string? ReadLine(byte[] bytes, ref int position)
        {
            int end = Array.IndexOf(bytes, (byte)'\n', position);
            if (end < 0 || end - position > 100)
            {
                return null;
            }

            string line = Encoding.ASCII.GetString(bytes, position, end - position);
            position = end + 1;
            return line;
        }

        private static DocumentContent Summary(JsonValue data, ISuspectTextDetector suspect, CancellationToken token)
        {
            var writer = new Writer(data, suspect, token);
            return writer.Build();
        }

        private sealed class Writer
        {
            private readonly JsonValue _data;
            private readonly ISuspectTextDetector _suspect;
            private readonly CancellationToken _token;
            private readonly StringBuilder _text = new StringBuilder();
            private bool _withholdAll;
            private int _withheld;

            public Writer(JsonValue data, ISuspectTextDetector suspect, CancellationToken token)
            {
                _data = data;
                _suspect = suspect;
                _token = token;
            }

            public DocumentContent Build()
            {
                // Chữ tự do ngắn khó nhận từng đoạn: xét thêm tất cả gộp lại, nghi thì giữ lại hết.
                _withholdAll = _suspect.IsSuspect(string.Join("\n", FreeText()), _token);

                Line("# Bản vẽ " + Value(_data["format"]) + " (" + Value(_data["version"]) + "), đơn vị: " + Value(_data["units"])
                    + ". Đây là bản tóm tắt, không có hình.");
                Layers();
                TextStyles();
                DimensionStyles();
                Texts();
                Dimensions();
                Blocks();
                TitleBlocks();
                Layouts();
                External();
                Unknown();

                ReadNotes notes = ReadNotes.CheckOriginal;
                long errors = _data["errors"].AsInt64 ?? 0;
                long proxies = _data["proxies"].AsInt64 ?? 0;
                long unknown = _data["unknownTotal"].AsInt64 ?? 0;
                if (errors > 0 || _data["stopped"].AsBoolean == true)
                {
                    notes |= ReadNotes.CadReadErrors;
                    Line("\n## Lưu ý: bộ đọc gặp " + Number(errors) + " lỗi" + (_data["stopped"].AsBoolean == true ? " và dừng giữa chừng vì quá nhiều đối tượng" : string.Empty)
                        + ", kết quả có thể thiếu.");
                }

                if (_data["truncated"].AsBoolean == true)
                {
                    notes |= ReadNotes.CadReadErrors;
                    Line("\n## Lưu ý: file DXF thiếu dấu kết thúc (có thể đã bị cắt), CHỈ đọc được một phần. Nói rõ với người dùng và xin file đầy đủ.");
                }

                if (proxies + unknown > 0)
                {
                    notes |= ReadNotes.CadUnsupportedObjects;
                }

                if (_withheld > 0)
                {
                    notes |= ReadNotes.CadLegacyText;
                    string styles = string.Join(", ", _data["legacyStyles"].Items.Select(s => Name(s)));
                    Line("\n## Chữ font cũ (TCVN3, VNI): " + Number(_withheld) + " đoạn không đưa ra vì lấy ra sẽ sai"
                        + (styles.Length > 0 ? " (kiểu chữ: " + styles + ")" : string.Empty)
                        + ". Cần bản vẽ đã đổi sang Unicode, hoặc xem chữ trực tiếp trên bản vẽ. Không đoán chữ.");
                }

                DocumentContent content = DocumentContent.FromText(_text.ToString(), notes);
                content.WithheldTexts = _withheld;
                return content;
            }

            private IEnumerable<string> FreeText()
            {
                foreach (JsonValue item in _data["texts"].Items)
                {
                    yield return Clean(item["text"], CadLimits.MaxTextChars);
                }

                foreach (JsonValue block in _data["titleBlocks"].Items)
                {
                    foreach (JsonValue sample in block["samples"].Items)
                    {
                        foreach (JsonValue value in sample["values"].Items)
                        {
                            yield return Clean(value["value"], CadLimits.MaxTextChars);
                        }
                    }
                }

                foreach (JsonValue item in _data["dims"]["overrides"].Items)
                {
                    yield return Clean(item["written"], CadLimits.MaxTextChars);
                }
            }

            /// <summary>Chữ tự do để đưa ra; null nếu phải giữ lại vì font cũ.</summary>
            private string? Free(JsonValue value, JsonValue legacy)
            {
                string text = Clean(value, CadLimits.MaxTextChars);
                // Khi gộp lại bị nghi: chỉ giữ lại chữ có thể sai. Chữ toàn ASCII, hay có chữ Việt Unicode dựng sẵn, thì font nào cũng đúng.
                if (legacy.AsBoolean == true || (text.Length > 0 && ((_withholdAll && MayBeLegacy(text)) || _suspect.IsSuspect(text, _token))))
                {
                    _withheld++;
                    return null;
                }

                return "\"" + text + "\"";
            }

            private static bool MayBeLegacy(string text)
            {
                bool high = false;
                foreach (char c in text)
                {
                    if (c >= '\u1E00' && c <= '\u1EFF')
                    {
                        return false;
                    }

                    high |= c >= '\u0080';
                }

                return high;
            }

            private void Layers()
            {
                Section("Layer", _data["layers"], _data["layerTotal"], "tên | màu (ACI hoặc #RGB) | nét | độ dày mm | trạng thái | số đối tượng");
                foreach (JsonValue layer in _data["layers"].Items.Take(CadLimits.MaxLayers))
                {
                    string state = (layer["on"].AsBoolean == false ? "tắt" : "bật")
                        + (layer["frozen"].AsBoolean == true ? ", đóng băng" : string.Empty)
                        + (layer["plot"].AsBoolean == false ? ", không in" : string.Empty);
                    Line(Name(layer["name"]) + " | " + Name(layer["color"]) + " | " + Name(layer["linetype"]) + " | " + Name(layer["lineweight"]) + " | " + state
                        + " | " + Number(layer["objects"]));
                }
            }

            private void TextStyles()
            {
                Section("Kiểu chữ", _data["textStyles"], _data["textStyleTotal"], "tên | font | cao (0 = tuỳ chữ) | hệ số rộng");
                foreach (JsonValue style in _data["textStyles"].Items.Take(CadLimits.MaxStyles))
                {
                    Line(Name(style["name"]) + " | " + Name(style["font"]) + " | " + Name(style["height"]) + " | " + Name(style["width"])
                        + (style["legacy"].AsBoolean == true ? " | FONT CŨ" : string.Empty));
                }
            }

            private void DimensionStyles()
            {
                Section("Kiểu kích thước", _data["dimStyles"], _data["dimStyleTotal"],
                    "tên | cao chữ | mũi tên | tỷ lệ chung | hệ số đo | số lẻ | kiểu chữ | số lần dùng");
                foreach (JsonValue style in _data["dimStyles"].Items.Take(CadLimits.MaxStyles))
                {
                    Line(Name(style["name"]) + " | " + Name(style["textHeight"]) + " | " + Name(style["arrow"]) + " | " + Name(style["scale"]) + " | "
                        + Name(style["linearFactor"]) + " | " + Number(style["decimals"]) + " | " + Name(style["textStyle"]) + " | " + Number(style["used"]));
                }
            }

            private void Texts()
            {
                long total = _data["textTotal"].AsInt64 ?? 0;
                Line("\n## Chữ đại diện theo layer (bản vẽ có " + Number(total) + " đoạn chữ; dưới đây là đoạn hay gặp)");
                Line("Số đoạn theo layer: " + Pairs(_data["textByLayer"]));
                string? layer = null;
                foreach (JsonValue item in _data["texts"].Items.Take(CadLimits.MaxTexts))
                {
                    _token.ThrowIfCancellationRequested();
                    string name = Name(item["layer"]);
                    string? text = Free(item["text"], item["legacy"]);
                    if (text == null)
                    {
                        continue;
                    }

                    if (name != layer)
                    {
                        Line("[" + name + "]");
                        layer = name;
                    }

                    long count = item["count"].AsInt64 ?? 1;
                    Line("- " + text + (count > 1 ? " ×" + Number(count) : string.Empty) + " (" + Name(item["where"]) + ")");
                }
            }

            private void Dimensions()
            {
                JsonValue dims = _data["dims"];
                Line("\n## Kích thước (tổng " + Number(dims["total"]) + ")");
                if ((dims["total"].AsInt64 ?? 0) == 0)
                {
                    return;
                }

                Line("Theo loại: " + Pairs(dims["byType"]));
                Line("Theo kiểu: " + Pairs(dims["byStyle"]));
                long values = dims["valueTotal"].AsInt64 ?? 0;
                Line("Số đo thật hay gặp (đơn vị bản vẽ, ×số lần; " + Number(values) + " giá trị khác nhau): " + Pairs(dims["values"]));
                long overrides = dims["overrideTotal"].AsInt64 ?? 0;
                if (overrides == 0)
                {
                    Line("Không có kích thước ghi đè chữ.");
                    return;
                }

                Line("Kích thước ghi đè chữ: " + Number(overrides) + " (\"<>\" là chỗ hiện số đo; số ghi khác số đo phải hỏi lại người dùng):");
                foreach (JsonValue item in dims["overrides"].Items.Take(CadLimits.MaxDimensionOverrides))
                {
                    string? written = Free(item["written"], item["legacy"]);
                    Line("- số đo " + Name(item["measured"]) + " → ghi " + (written ?? "(chữ font cũ)") + " [" + Name(item["layer"]) + ", " + Name(item["style"]) + "]");
                }

                if (overrides > CadLimits.MaxDimensionOverrides)
                {
                    Line("… còn " + Number(overrides - CadLimits.MaxDimensionOverrides) + " kích thước ghi đè nữa.");
                }
            }

            private void Blocks()
            {
                Section("Block được chèn", _data["blocks"], _data["blockTotal"], "tên ×số lần chèn");
                if (_data["blocks"].Count > 0)
                {
                    Line(Pairs(_data["blocks"]));
                }
            }

            private void TitleBlocks()
            {
                Section("Block có thuộc tính (khung tên, ký hiệu)", _data["titleBlocks"], _data["titleBlockTotal"], null);
                foreach (JsonValue block in _data["titleBlocks"].Items.Take(CadLimits.MaxTitleBlocks))
                {
                    Line("### " + Name(block["block"]) + " (" + Number(block["inserts"]) + " lần chèn" + (block["onLayout"].AsBoolean == true ? ", trên trang in" : string.Empty) + ")");
                    foreach (JsonValue sample in block["samples"].Items.Take(CadLimits.MaxInsertsPerTitleBlock))
                    {
                        var values = new List<string>();
                        foreach (JsonValue value in sample["values"].Items.Take(CadLimits.MaxAttributesPerInsert))
                        {
                            values.Add(Name(value["tag"]) + " = " + (Free(value["value"], value["legacy"]) ?? "(chữ font cũ)"));
                        }

                        Line("- " + Name(sample["where"]) + ": " + string.Join("; ", values));
                    }
                }
            }

            private void Layouts()
            {
                Section("Trang in (layout)", _data["layouts"], _data["layoutTotal"], "tỷ lệ khung nhìn = đơn vị mô hình trên một đơn vị giấy (50 là 1:50 khi cả hai là mm)");
                foreach (JsonValue layout in _data["layouts"].Items.Take(CadLimits.MaxLayouts))
                {
                    string viewports = string.Join(", ", layout["viewports"].Items.Take(CadLimits.MaxViewports)
                        .Select(v => "1:" + Name(v["modelPerPaper"]) + " (" + Name(v["width"]) + "×" + Name(v["height"]) + ")"));
                    Line(Name(layout["name"]) + " | giấy " + Name(layout["paper"]) + " " + Name(layout["width"]) + "×" + Name(layout["height"])
                        + " | tỷ lệ in " + Name(layout["plotScale"]) + " | " + Number(layout["viewportTotal"]) + " khung nhìn" + (viewports.Length > 0 ? ": " + viewports : string.Empty));
                }
            }

            private void External()
            {
                if (_data["external"].Count == 0)
                {
                    return;
                }

                Section("File tham chiếu đi kèm (chỉ tên; add-in không tự đọc; nếu có trong thư mục dự án thì xin đọc theo số)", _data["external"], _data["externalTotal"], null);
                foreach (JsonValue file in _data["external"].Items.Take(CadLimits.MaxExternalFiles))
                {
                    Line("- " + Name(file["kind"]) + ": " + Name(file["name"]));
                }
            }

            private void Unknown()
            {
                long unknown = _data["unknownTotal"].AsInt64 ?? 0;
                long proxies = _data["proxies"].AsInt64 ?? 0;
                if (unknown + proxies == 0)
                {
                    return;
                }

                Line("\n## Đối tượng KHÔNG đọc được (đối tượng riêng của Civil 3D, AutoCAD MEP...): " + Number(unknown + proxies)
                    + (unknown > 0 ? "; theo loại: " + Pairs(_data["unknown"]) : string.Empty)
                    + (proxies > 0 ? "; proxy: " + Number(proxies) : string.Empty));
            }

            private void Section(string title, JsonValue shown, JsonValue total, string? legend)
            {
                long all = total.AsInt64 ?? shown.Count;
                Line("\n## " + title + " (" + Number(all) + (all > shown.Count ? ", còn " + Number(all - shown.Count) + " không liệt kê" : string.Empty) + ")");
                if (legend != null && shown.Count > 0)
                {
                    Line(legend);
                }
            }

            private string Pairs(JsonValue counts) =>
                string.Join(", ", counts.Items.Take(CadLimits.MaxLayers).Select(p => Name(p["name"]) + " ×" + Number(p["count"])));

            private void Line(string line) => _text.Append(line).Append('\n');

            /// <summary>Tên (layer, block, font...): một dòng, có trần, và không đưa chữ font cũ ra.</summary>
            private string Name(JsonValue value)
            {
                string name = Clean(value, CadLimits.MaxNameChars * 2);
                if (name.Length > 0 && _suspect.IsSuspect(name, _token))
                {
                    _withheld++;
                    return "(tên font cũ)";
                }

                return name.Replace("|", "/");
            }

            private static string Value(JsonValue value) => Clean(value, 40);

            private static string Clean(JsonValue value, int max)
            {
                string raw = value.AsString ?? string.Empty;
                string text = ProjectIdeas.OneLine(raw);
                if (text.Length <= max + 1)
                {
                    return text;
                }

                int end = char.IsHighSurrogate(text[max - 1]) ? max - 1 : max;
                return text.Substring(0, end) + "…";
            }

            private static string Number(JsonValue value) => Number(value.AsInt64 ?? 0);

            private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
