using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Schema của 16 lệnh: JSON hợp lệ, khớp bộ kiểm (cùng một nguồn), và bộ kiểm bắt được mọi kiểu tham số sai: thiếu, sai
    /// kiểu, ngoài khoảng, danh sách rỗng / quá dài, khoá lạ. Phần "sai" sinh tự động từ chính schema nên thêm tham số mới
    /// là được kiểm luôn.
    /// </summary>
    public class SchemaTests
    {
        /// <summary>Một bộ tham số hợp lệ cho mỗi lệnh (đủ mọi khoá tuỳ chọn để kiểm được hết).</summary>
        public static readonly Dictionary<string, string> ValidSamples = new Dictionary<string, string>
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
            [ToolNames.PlaceDoorWindow] = "{\"kind\":\"door\",\"type\":\"0915 x 2134mm\",\"openings\":[{\"wall_id\":123,\"offset_mm\":1000,\"sill_height_mm\":0}]}",
            [ToolNames.PlaceFamilyInstance] = "{\"family_type\":\"M_Table: 1525 x 762mm\",\"level\":\"Level 1\","
                + "\"instances\":[{\"x_mm\":1000,\"y_mm\":1000,\"offset_mm\":0,\"rotation_deg\":90}]}",
            [ToolNames.SetParameter] = "{\"changes\":[{\"element_id\":5,\"parameter\":\"Comments\",\"value\":\"x\"}]}",
            [ToolNames.MoveElements] = "{\"element_ids\":[5],\"dx_mm\":500,\"dy_mm\":0,\"dz_mm\":0}",
            [ToolNames.CopyElements] = "{\"element_ids\":[5],\"dx_mm\":0,\"dy_mm\":6000,\"dz_mm\":0,\"copies\":2,\"to_level\":\"Level 2\"}",
            [ToolNames.DeleteElements] = "{\"element_ids\":[5]}",
        };

        private static IReadOnlyList<ToolSpec> Tools => ToolCatalog.CreateAll();

        [Fact]
        public void Catalog_HasExactlyThe16Tools_InOrder()
        {
            // 13 lệnh của kế hoạch + list_elements, move_elements, copy_elements (bước test tổng thể, chủ dự án dặn 09/12/2026).
            Assert.Equal(ToolNames.All, Tools.Select(t => t.Name));
            Assert.Equal(16, Tools.Count);
            Assert.Equal(ToolNames.All.OrderBy(n => n), ValidSamples.Keys.OrderBy(n => n));
            Assert.All(ToolNames.All, name => Assert.True(ToolNames.DisplayNames.ContainsKey(name), name));
        }

        [Fact]
        public void Catalog_HasNoArbitraryCodeTool()
        {
            string[] banned = { "code", "script", "eval", "exec", "python", "macro", "csharp", "dynamo", "shell", "command" };
            foreach (ToolSpec tool in Tools)
            {
                Assert.DoesNotContain(banned, word => tool.Name.Contains(word));
                Assert.DoesNotContain(tool.Schema.Properties, p => banned.Any(word => p.Name.Contains(word)));
            }
        }

        [Fact]
        public void ClaudeRules_ListExactlyTheRealTools()
        {
            // Quy tắc gửi Claude mỗi lượt khớp đúng 16 lệnh: không hứa lệnh không có.
            string rules = AIchatREVIT.Agent.RevitRules.Text;
            Assert.All(ToolNames.All, name => Assert.Contains(name, rules));
            string[] mentioned = System.Text.RegularExpressions.Regex.Matches(rules, @"\b[a-z]+(?:_[a-z]+)+\b")
                .Cast<System.Text.RegularExpressions.Match>().Select(m => m.Value).Distinct().ToArray();
            // Giai đoạn 5: quy tắc nhắc thêm hai lệnh đọc Skill vẽ (do kho skill cung cấp, không thuộc 16 lệnh vẽ).
            string[] known = ToolNames.All
                .Concat(new[] { AIchatREVIT.Skills.SkillToolProvider.ListSkillsName, AIchatREVIT.Skills.SkillToolProvider.ReadSkillName })
                .ToArray();
            Assert.All(mentioned, word => Assert.Contains(word, known));
            Assert.Equal(McpServerDefaults.ServerName, new AIchatREVIT.Agent.ClaudeCodeOptions().McpServerName);
        }

        [Fact]
        public void ReadAndWriteFlags_AreCorrect()
        {
            var reads = new[] { ToolNames.GetModelInfo, ToolNames.ListLevels, ToolNames.ListTypes, ToolNames.GetSelection, ToolNames.ListElements };
            foreach (ToolSpec tool in Tools)
            {
                Assert.Equal(!reads.Contains(tool.Name), tool.Writes);
                Assert.Equal(tool.Name == ToolNames.DeleteElements, tool.Destructive);
                McpToolDefinition definition = tool.ToDefinition();
                Assert.Equal(!tool.Writes, definition.ReadOnly);
                Assert.Equal(tool.Destructive, definition.Destructive);
            }
        }

        [Fact]
        public void Schemas_AreValidJsonObjectSchemas()
        {
            foreach (ToolSpec tool in Tools)
            {
                JsonValue schema = JsonParser.Parse(tool.ToDefinition().ToJson().ToJson())["inputSchema"];
                Assert.Equal("object", schema["type"].AsString);
                CheckNode(schema, tool.Name);
            }
        }

        [Fact]
        public void Descriptions_AreEnglish_AndMentionMillimetresWhereLengthsAreUsed()
        {
            foreach (ToolSpec tool in Tools)
            {
                string json = tool.Schema.ToJson().ToJson() + tool.Description;
                Assert.False(HasVietnamese(json), tool.Name + " có chữ tiếng Việt trong mô tả cho Claude");
                Assert.InRange(tool.Description.Length, 40, 800);
                if (json.Contains("_mm"))
                {
                    Assert.Contains("mm", tool.Description + json);
                }
            }
        }

        [Fact]
        public void ValidSamples_PassValidation()
        {
            foreach (ToolSpec tool in Tools)
            {
                Schema.Check(tool.Schema, JsonParser.Parse(ValidSamples[tool.Name]));
            }
        }

        [Fact]
        public void EveryKindOfInvalidArgument_IsRejected_ForAll16Tools()
        {
            int checkedCases = 0;
            foreach (ToolSpec tool in Tools)
            {
                JsonValue sample = JsonParser.Parse(ValidSamples[tool.Name]);
                foreach (Mutation mutation in Mutations(tool.Schema, sample, new List<object>()))
                {
                    JsonValue broken = Replace(sample, mutation.Path, mutation.Value);
                    ToolException error = Assert.Throws<ToolException>(() => Schema.Check(tool.Schema, broken));
                    Assert.StartsWith("Invalid arguments:", error.Message);
                    Assert.Contains("Nothing was changed", error.Message);
                    checkedCases++;
                }
            }

            Assert.True(checkedCases > 150, "Chỉ sinh được " + checkedCases + " trường hợp sai");
        }

        [Fact]
        public void Errors_NameThePathAndTheAllowedProperties()
        {
            var tool = Tools.Single(t => t.Name == ToolNames.CreateWalls);
            ToolException error = Assert.Throws<ToolException>(() => Schema.Check(tool.Schema,
                JsonParser.Parse("{\"level\":\"Level 1\",\"heigth_mm\":3000,\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":\"a\",\"y_mm\":0}}]}")));
            Assert.Contains("heigth_mm: unknown property", error.Message);
            Assert.Contains("height_mm", error.Message);
            Assert.Contains("segments[0].end.x_mm: expected a number", error.Message);
        }

        [Fact]
        public void Errors_AreCapped()
        {
            var tool = Tools.Single(t => t.Name == ToolNames.DeleteElements);
            string ids = string.Join(",", Enumerable.Repeat("\"x\"", 100));
            ToolException error = Assert.Throws<ToolException>(() => Schema.Check(tool.Schema, JsonParser.Parse("{\"element_ids\":[" + ids + "]}")));
            int count = error.Message.Split(new[] { "expected an integer" }, StringSplitOptions.None).Length - 1;
            Assert.InRange(count, 1, Schema.MaxErrors);
        }

        [Fact]
        public void ListLimits_ComeFromToolLimits()
        {
            JsonValue walls = Tools.Single(t => t.Name == ToolNames.CreateWalls).Schema.ToJson();
            Assert.Equal((long?)ToolLimits.MaxWalls, walls["properties"]["segments"]["maxItems"].AsInt64);
            JsonValue delete = Tools.Single(t => t.Name == ToolNames.DeleteElements).Schema.ToJson();
            Assert.Equal((long?)ToolLimits.MaxDeleteIds, delete["properties"]["element_ids"]["maxItems"].AsInt64);
            JsonValue columns = Tools.Single(t => t.Name == ToolNames.PlaceColumns).Schema.ToJson();
            Assert.Equal((long?)ToolLimits.MaxColumns, columns["properties"]["points"]["maxItems"].AsInt64);
        }

        private static void CheckNode(JsonValue node, string path)
        {
            Assert.True(node.Kind == JsonKind.Object, path);
            JsonValue type = node["type"];
            Assert.True(type.HasValue, path + ": thiếu type");
            switch (type.AsString)
            {
                case "object":
                    Assert.Equal(JsonKind.Object, node["properties"].Kind);
                    Assert.True(node["additionalProperties"].AsBoolean == false, path + ": thiếu additionalProperties false");
                    foreach (JsonValue required in node["required"].Items)
                    {
                        Assert.True(node["properties"].ContainsKey(required.AsString!), path + ": required " + required.AsString + " không có trong properties");
                    }

                    foreach (KeyValuePair<string, JsonValue> property in node["properties"].Properties)
                    {
                        Assert.False(string.IsNullOrWhiteSpace(property.Value["description"].AsString), path + "." + property.Key + ": thiếu mô tả");
                        CheckNode(property.Value, path + "." + property.Key);
                    }

                    break;
                case "array":
                    Assert.True(node["minItems"].AsInt64 <= node["maxItems"].AsInt64, path);
                    CheckNode(node["items"], path + "[]");
                    break;
                case "number":
                case "integer":
                    double? min = node["minimum"].AsDouble ?? node["exclusiveMinimum"].AsDouble;
                    double? max = node["maximum"].AsDouble;
                    Assert.True(min == null || max == null || min <= max, path);
                    break;
                case "string":
                    Assert.True(node["enum"].HasValue || node["maxLength"].AsInt64 > 0, path);
                    break;
                case "boolean":
                    break;
                default:
                    Assert.Equal(JsonKind.Array, type.Kind);
                    break;
            }
        }

        private static bool HasVietnamese(string text) =>
            text.Any(c => (c >= 'Ạ' && c <= 'ỹ') || "đĐơƠưƯăĂ".IndexOf(c) >= 0);

        internal sealed class Mutation
        {
            public Mutation(List<object> path, JsonValue? value)
            {
                Path = path;
                Value = value;
            }

            public List<object> Path { get; }

            /// <summary>Giá trị mới; null = bỏ khoá.</summary>
            public JsonValue? Value { get; }
        }

        private static IEnumerable<Mutation> Mutations(SchemaNode schema, JsonValue sample, List<object> path)
        {
            List<object> At(object step) => new List<object>(path) { step };

            switch (schema)
            {
                case ObjectSchema obj:
                    yield return new Mutation(path, JsonValue.From(42)); // sai kiểu
                    yield return new Mutation(At("zz_unknown"), JsonValue.From(1)); // khoá lạ
                    foreach (ObjectSchema.Property property in obj.Properties)
                    {
                        if (property.IsRequired)
                        {
                            yield return new Mutation(At(property.Name), null);
                        }

                        if (sample[property.Name].HasValue)
                        {
                            foreach (Mutation inner in Mutations(property.Schema, sample[property.Name], At(property.Name)))
                            {
                                yield return inner;
                            }
                        }
                    }

                    break;
                case ArraySchema array:
                    yield return new Mutation(path, JsonValue.NewObject());
                    if (array.MinItems > 0)
                    {
                        yield return new Mutation(path, JsonValue.NewArray());
                    }

                    JsonValue tooMany = JsonValue.NewArray();
                    for (int i = 0; i <= array.MaxItems; i++)
                    {
                        tooMany.Append(sample[0]);
                    }

                    yield return new Mutation(path, tooMany);
                    foreach (Mutation inner in Mutations(array.Items, sample[0], At(0)))
                    {
                        yield return inner;
                    }

                    break;
                case NumberSchema number:
                    yield return new Mutation(path, JsonValue.From("12"));
                    yield return new Mutation(path, JsonValue.True);
                    if (number.Minimum.HasValue)
                    {
                        double below = number.ExclusiveMinimum ? number.Minimum.Value : number.Minimum.Value - Math.Max(1, Math.Abs(number.Minimum.Value));
                        yield return new Mutation(path, JsonValue.From(below));
                    }

                    if (number.Maximum.HasValue)
                    {
                        yield return new Mutation(path, JsonValue.From(number.Maximum.Value + Math.Max(1, Math.Abs(number.Maximum.Value))));
                    }

                    if (number.Integer)
                    {
                        yield return new Mutation(path, JsonValue.From(1.5));
                    }

                    yield return new Mutation(path, JsonParser.Parse("1e400"));
                    break;
                case StringSchema text:
                    yield return new Mutation(path, JsonValue.From(5));
                    if (text.Allowed != null)
                    {
                        yield return new Mutation(path, JsonValue.From("zzz"));
                    }
                    else
                    {
                        yield return new Mutation(path, JsonValue.From("   "));
                        yield return new Mutation(path, JsonValue.From(new string('a', text.MaxLength + 1)));
                    }

                    break;
                case BooleanSchema _:
                    yield return new Mutation(path, JsonValue.From("true"));
                    yield return new Mutation(path, JsonValue.From(1));
                    break;
                case ScalarSchema _:
                    yield return new Mutation(path, JsonValue.NewArray());
                    yield return new Mutation(path, JsonValue.NewObject());
                    yield return new Mutation(path, JsonValue.From(new string('a', 4001)));
                    break;
                default:
                    throw new InvalidOperationException("Chưa có cách làm hỏng " + schema.GetType().Name);
            }
        }

        /// <summary>Bản sao của <paramref name="root"/> với giá trị tại <paramref name="path"/> thay (hoặc bỏ nếu null).</summary>
        private static JsonValue Replace(JsonValue root, IReadOnlyList<object> path, JsonValue? value)
        {
            if (path.Count == 0)
            {
                return value ?? JsonValue.Null;
            }

            List<object> rest = path.Skip(1).ToList();
            if (path[0] is string key)
            {
                JsonValue copy = JsonValue.NewObject();
                foreach (KeyValuePair<string, JsonValue> pair in root.Properties)
                {
                    if (pair.Key != key)
                    {
                        copy.Add(pair.Key, pair.Value);
                    }
                    else if (rest.Count > 0 || value != null)
                    {
                        copy.Add(pair.Key, Replace(pair.Value, rest, value));
                    }
                }

                if (!root.ContainsKey(key) && value != null && rest.Count == 0)
                {
                    copy.Add(key, value);
                }

                return copy;
            }

            int index = (int)path[0];
            JsonValue array = JsonValue.NewArray();
            for (int i = 0; i < root.Count; i++)
            {
                array.Append(i == index ? Replace(root[i], rest, value) : root[i]);
            }

            return array;
        }
    }
}
