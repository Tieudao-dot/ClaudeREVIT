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
    /// Schema của mọi lệnh (16 lệnh có từ trước và lệnh của các đợt nâng cấp): JSON hợp lệ, khớp bộ kiểm (cùng một nguồn), và bộ kiểm bắt được mọi kiểu tham số sai: thiếu, sai
    /// kiểu, ngoài khoảng, danh sách rỗng / quá dài, khoá lạ. Phần "sai" sinh tự động từ chính schema nên thêm tham số mới
    /// là được kiểm luôn.
    /// </summary>
    public class SchemaTests
    {
        /// <summary>
        /// Một bộ tham số hợp lệ cho mỗi lệnh của danh mục (đủ mọi khoá tuỳ chọn để kiểm được hết). Đợt nâng cấp N0: gom từ mọi
        /// hàm mang <see cref="SchemaSampleSetAttribute"/> (<see cref="SchemaSamples"/>), giữ mẫu của lệnh có trong danh mục thật.
        /// </summary>
        public static readonly Dictionary<string, string> ValidSamples = SchemaSamples.For(ToolCatalog.CreateAll());

        private static IReadOnlyList<ToolSpec> Tools => ToolCatalog.CreateAll();

        /// <summary>16 lệnh có từ trước đợt nâng cấp, đúng thứ tự (13 lệnh của kế hoạch + list_elements, move_elements, copy_elements).</summary>
        internal static readonly string[] CoreToolNames =
        {
            ToolNames.GetModelInfo, ToolNames.ListLevels, ToolNames.ListTypes, ToolNames.GetSelection, ToolNames.ListElements,
            ToolNames.CreateLevel, ToolNames.CreateGrids, ToolNames.CreateWalls, ToolNames.CreateFloor, ToolNames.PlaceColumns, ToolNames.PlaceDoorWindow,
            ToolNames.PlaceFamilyInstance, ToolNames.SetParameter, ToolNames.MoveElements, ToolNames.CopyElements, ToolNames.DeleteElements,
        };

        [Fact]
        public void Catalog_HasEveryRegisteredTool_InOrder_WithNameTitleSchemaAndSample()
        {
            // Đợt nâng cấp N0: số lệnh đếm theo danh mục (các nhóm đăng ký ở ToolGroups), không viết cứng. Trước N0 test này là
            // "đúng 16 lệnh"; 16 lệnh đó vẫn phải đứng đầu, đúng thứ tự cũ.
            int registered = ToolGroups.All.Sum(g => g.Tools.Count);
            Assert.Equal(registered, Tools.Count);
            Assert.Equal(ToolNames.All, Tools.Select(t => t.Name));
            Assert.Equal(CoreToolNames, Tools.Take(CoreToolNames.Length).Select(t => t.Name));
            Assert.Equal(Tools.Count, Tools.Select(t => t.Name).Distinct(StringComparer.Ordinal).Count());
            Assert.Equal(ToolNames.All.OrderBy(n => n, StringComparer.Ordinal), ValidSamples.Keys.OrderBy(n => n, StringComparer.Ordinal));
            Assert.All(ToolNames.All, name => Assert.True(ToolNames.DisplayNames.ContainsKey(name), name));
            foreach (ToolSpec tool in Tools)
            {
                Assert.Equal(ToolNames.DisplayNames[tool.Name], tool.Title);
                Assert.NotEqual(tool.Name, tool.Title);
                Assert.Equal("object", tool.Schema.ToJson()["type"].AsString);
            }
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
        public void ClaudeRules_MentionOnlyRealTools_AndHaveNoHardCodedToolList()
        {
            // Quy tắc gửi Claude mỗi lượt không hứa lệnh không có. Đợt nâng cấp N0 bỏ danh sách lệnh viết cứng (Claude thấy danh
            // sách lệnh qua tools/list) và câu "không tạo được view, sheet, kích thước, phòng, mái, cầu thang": thêm lệnh mới không
            // phải sửa quy tắc, và quy tắc không mâu thuẫn với lệnh mới. Lệnh nào được nhắc tên vẫn phải là lệnh có thật.
            string rules = AIchatREVIT.Agent.RevitRules.Text;
            Assert.DoesNotContain("views, sheets, dimensions", rules);
            Assert.DoesNotContain("place_family_instance, set_parameter", rules);
            Assert.Contains("If no tool does what the user asks, say so plainly and suggest how to do it by hand in Revit.", rules);
            Assert.Contains("you cannot run code", rules);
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
            // 16 lệnh có từ trước: cờ đọc / ghi đúng như trước. Đợt nâng cấp N0: lệnh của đợt khác kiểm cờ của mình trong test riêng
            // của đợt; ở đây mọi lệnh vẫn phải có chú thích MCP khớp cờ, và chỉ delete_elements là lệnh phá (SafetyBypassTests).
            var reads = new[] { ToolNames.GetModelInfo, ToolNames.ListLevels, ToolNames.ListTypes, ToolNames.GetSelection, ToolNames.ListElements };
            foreach (ToolSpec tool in Tools)
            {
                if (CoreToolNames.Contains(tool.Name))
                {
                    Assert.Equal(!reads.Contains(tool.Name), tool.Writes);
                }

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
                    if (node["additionalProperties"].AsBoolean == true)
                    {
                        // Đợt LV1 (gộp bước): object tự do (FreeObjectSchema), tham số của một bước run_steps do lược đồ của lệnh con kiểm.
                        Assert.False(string.IsNullOrWhiteSpace(node["description"].AsString), path + ": thiếu mô tả");
                        break;
                    }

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
                case FreeObjectSchema _:
                    yield return new Mutation(path, JsonValue.From(42));
                    yield return new Mutation(path, JsonValue.NewArray());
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
