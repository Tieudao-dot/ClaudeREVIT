using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt LV1, luồng L1 (11/12/2026): <c>create_material</c> (vật liệu: màu, độ trong, mẫu tô) và <c>create_type</c> (loại tường / sàn /
    /// mái / trần mới do nhân bản loại có sẵn rồi đặt lớp cấu tạo). Đăng ký ở <see cref="ToolGroups"/> (<c>// lv1-l1:</c>). Tên loại và
    /// vật liệu luôn có tiền tố <see cref="ToolDefaults.CreatedNamePrefix"/> để khách nhận ra nguồn gốc; tên đã có thì lỗi (không ghi
    /// đè). Mỗi lệnh là một Transaction; <c>create_type</c> tạo luôn các vật liệu mẫu còn thiếu trong cùng bước hoàn tác.
    /// </summary>
    internal static class TypeMaterialTools
    {
        public const string CreateMaterial = "create_material";
        public const string CreateType = "create_type";

        private const string PresetWall220 = "wall_220";
        private const string PresetWall110 = "wall_110";

        private static readonly KeyValuePair<string, TypeKind>[] Kinds =
        {
            new KeyValuePair<string, TypeKind>("wall", TypeKind.Wall),
            new KeyValuePair<string, TypeKind>("floor", TypeKind.Floor),
            new KeyValuePair<string, TypeKind>("roof", TypeKind.Roof),
            new KeyValuePair<string, TypeKind>("ceiling", TypeKind.Ceiling),
        };

        private static readonly KeyValuePair<string, Lv1L1LayerFunction>[] Functions =
        {
            new KeyValuePair<string, Lv1L1LayerFunction>("structure", Lv1L1LayerFunction.Structure),
            new KeyValuePair<string, Lv1L1LayerFunction>("substrate", Lv1L1LayerFunction.Substrate),
            new KeyValuePair<string, Lv1L1LayerFunction>("insulation", Lv1L1LayerFunction.Insulation),
            new KeyValuePair<string, Lv1L1LayerFunction>("finish1", Lv1L1LayerFunction.Finish1),
            new KeyValuePair<string, Lv1L1LayerFunction>("finish2", Lv1L1LayerFunction.Finish2),
            new KeyValuePair<string, Lv1L1LayerFunction>("membrane", Lv1L1LayerFunction.Membrane),
        };

        public static readonly IToolGroup Group = new ToolGroup(
            "lv1-l1-type",
            new ToolEntry(CreateMaterial, "Tạo vật liệu", Material),
            new ToolEntry(CreateType, "Tạo loại", Type));

        // ----- create_material -----

        private static ToolSpec Material()
        {
            ObjectSchema schema = new ObjectSchema()
                .Required("name", new StringSchema("Material name; the prefix \"" + ToolDefaults.CreatedNamePrefix + "\" is added if missing.", 1, ToolLimits.MaxCreatedNameLength))
                .Optional("color_rgb", new ArraySchema("Colour as [red, green, blue], each 0-255 (default mid grey).", ChannelSchema(), 3, 3))
                .Optional("transparency_percent", new NumberSchema("0 = opaque, 100 = fully transparent (glass is about 70-90).", 0, ToolLimits.MaxTransparencyPercent, integer: true, defaultValue: ToolDefaults.MaterialTransparencyPercent))
                .Optional("surface_pattern", Schema.Name("Name of an existing fill pattern for the surface (for example \"<Solid fill>\"; the < > are optional)."))
                .Optional("cut_pattern", Schema.Name("Name of an existing fill pattern for the cut face in sections and plans."));

            return new ToolSpec(
                CreateMaterial,
                "Create a material (colour, transparency, fill patterns) in one undo step, for create_type layers or for finishes. The name gets the "
                + "prefix \"" + ToolDefaults.CreatedNamePrefix + "\"; an existing name is an error (list_types kind=material shows the materials). "
                + "Returns the id, the final name and the colour.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    string name = CreatedName(Args.Str(args, "name")!, "name");
                    byte[] color = ColorOf(args);
                    int transparency = Args.Int(args, "transparency_percent", ToolDefaults.MaterialTransparencyPercent);
                    string? surface = Args.Str(args, "surface_pattern");
                    string? cut = Args.Str(args, "cut_pattern");
                    return context =>
                    {
                        CheckMaterialNameFree(context, name);
                        var intent = new WriteIntent(CreateMaterial, 1, false, "Tạo 1 vật liệu \"" + OneLineText.Flatten(name) + "\".");
                        WriteOutcome<Lv1L1CreatedMaterial> outcome = context.Write(intent, writer => writer.Lv1L1CreateMaterial(new Lv1L1MaterialRequest
                        {
                            Name = name,
                            Red = color[0],
                            Green = color[1],
                            Blue = color[2],
                            TransparencyPercent = transparency,
                            SurfacePattern = surface,
                            CutPattern = cut,
                        }));

                        return DrawTools.Result(CreateMaterial, outcome.Warnings, JsonValue.NewObject()
                            .Add("id", outcome.Value.Id)
                            .Add("name", outcome.Value.Name)
                            .Add("color", Hex(color))
                            .Add("transparency_percent", transparency));
                    };
                });
        }

        // ----- create_type -----

        private static ToolSpec Type()
        {
            ObjectSchema layer = new ObjectSchema("One layer, listed from the outside (or top) to the inside (or bottom).")
                .Required("material", Schema.Name("Material name (exact, from list_types kind=material, or one made with create_material)."))
                .Required("thickness_mm", new NumberSchema("Layer thickness in mm.", ToolLimits.MinLayerThicknessMm, ToolLimits.MaxLayerThicknessMm))
                .Optional("function", new StringSchema("structure, substrate, insulation, finish1 (outer), finish2 (inner) or membrane. Default: the thickest layer is the structure; "
                    + "layers before it finish1, after it finish2.", allowed: Functions.Select(f => f.Key).ToArray()));
            ObjectSchema schema = new ObjectSchema()
                .Required("kind", new StringSchema("wall, floor, roof or ceiling.", allowed: Kinds.Select(k => k.Key).ToArray()))
                .Required("name", new StringSchema("Name of the new type; the prefix \"" + ToolDefaults.CreatedNamePrefix + "\" is added if missing.", 1, ToolLimits.MaxCreatedNameLength))
                .Optional("based_on", Schema.Name("Existing type to copy, \"Family: Type\" or the type name (from list_types). Default: the project's default type of this kind."))
                .Optional("layers", new ArraySchema("Layers of the new type. Give layers or a preset, not both.", layer, 1, ToolLimits.MaxTypeLayers))
                .Optional("preset", new StringSchema("wall_220: plaster 15 + brick 190 + plaster 15 (220 mm). wall_110: plaster 10 + brick 90 + plaster 10 (110 mm). Walls only; the "
                    + "plaster and brick materials are created if missing.", allowed: new[] { PresetWall220, PresetWall110 }));

            return new ToolSpec(
                CreateType,
                "Create a new wall, floor, roof or ceiling type in one undo step by copying an existing type and setting its layers (material and "
                + "thickness, outside to inside). The name gets the prefix \"" + ToolDefaults.CreatedNamePrefix + "\"; an existing name is an error. Use the "
                + "result's name in wall_type / floor_type / roof_type. Only basic walls can be copied (not curtain walls). Returns the id, name, total "
                + "thickness and the layers.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    Args.ExactlyOne(args, "layers", "preset");
                    TypeKind kind = Kinds.First(k => k.Key == Args.Str(args, "kind")).Value;
                    string? preset = Args.Str(args, "preset");
                    if (preset != null && kind != TypeKind.Wall)
                    {
                        throw new ToolException("Invalid arguments: preset " + preset + " is for walls; with kind=" + Args.Str(args, "kind") + " give layers. Nothing was changed.");
                    }

                    string name = CreatedName(Args.Str(args, "name")!, "name");
                    List<LayerPlan> plan = preset != null ? PresetPlan(preset) : LayersPlan(args["layers"]);
                    return context => Run(context, args, kind, name, plan);
                });
        }

        private static JsonValue Run(ToolContext context, JsonValue args, TypeKind kind, string name, List<LayerPlan> plan)
        {
            TypeInfo basedOn = context.FindType(kind, Args.Str(args, "based_on"), "based_on", "Call list_types with kind=" + Args.Str(args, "kind") + ".");
            if (kind == TypeKind.Wall && !basedOn.Thickness.HasValue)
            {
                throw new ToolException("based_on: \"" + basedOn.FullName + "\" is not a basic wall type (curtain and stacked walls have no layers). Choose a basic wall type "
                    + "(list_types kind=wall shows thickness_mm). Nothing was changed.");
            }

            if (context.Backend.GetTypes(kind).Any(t => string.Equals(t.TypeName, name, StringComparison.OrdinalIgnoreCase) || string.Equals(t.FullName, name, StringComparison.OrdinalIgnoreCase)))
            {
                throw new ToolException("name: a " + ToolContext.KindName(kind) + " called \"" + name + "\" already exists. Use it as is (list_types kind=" + Args.Str(args, "kind")
                    + "), or give another name. Nothing was changed.");
            }

            IReadOnlyList<TypeInfo> materials = context.Backend.GetTypes(TypeKind.Material);
            var newMaterials = new List<Lv1L1MaterialRequest>();
            var layers = new List<Lv1L1LayerRequest>();
            for (int i = 0; i < plan.Count; i++)
            {
                LayerPlan item = plan[i];
                var layer = new Lv1L1LayerRequest { Thickness = context.Units.Mm(item.ThicknessMm), Function = item.Function };
                TypeInfo? existing = materials.FirstOrDefault(m => string.Equals(m.TypeName, item.Material, StringComparison.OrdinalIgnoreCase));
                if (existing != null)
                {
                    layer.MaterialId = existing.Id;
                }
                else if (item.NewMaterialColor != null)
                {
                    int index = newMaterials.FindIndex(m => string.Equals(m.Name, item.Material, StringComparison.OrdinalIgnoreCase));
                    if (index < 0)
                    {
                        newMaterials.Add(new Lv1L1MaterialRequest { Name = item.Material, Red = item.NewMaterialColor[0], Green = item.NewMaterialColor[1], Blue = item.NewMaterialColor[2] });
                        index = newMaterials.Count - 1;
                    }

                    layer.NewMaterialIndex = index;
                }
                else
                {
                    throw new ToolException(Args.Path("layers", i) + ".material: " + ToolErrors.NotFound("material", item.Material, materials.Select(m => m.TypeName))
                        + " Create it first with create_material, or pick one from list_types kind=material. Nothing was changed.");
                }

                layers.Add(layer);
            }

            double total = plan.Sum(p => p.ThicknessMm);
            var intent = new WriteIntent(CreateType, 1 + newMaterials.Count, false,
                "Tạo loại " + KindVietnamese(kind) + " \"" + OneLineText.Flatten(name) + "\" gồm " + DrawTools.Count(layers.Count) + " lớp, dày " + ToolContext.Text(total) + " mm"
                + (newMaterials.Count > 0 ? ", kèm " + DrawTools.Count(newMaterials.Count) + " vật liệu mới." : "."));
            WriteOutcome<Lv1L1CreatedType> outcome = context.Write(intent, writer => writer.Lv1L1CreateType(new Lv1L1TypeRequest
            {
                Kind = kind,
                Name = name,
                BasedOnId = basedOn.Id,
                Layers = layers,
                NewMaterials = newMaterials,
            }));

            Lv1L1CreatedType created = outcome.Value;
            JsonValue layerList = JsonValue.NewArray();
            foreach (LayerInfo layer in created.Layers)
            {
                layerList.Append(JsonValue.NewObject()
                    .Add("material", layer.Material)
                    .Add("thickness_mm", context.MmJson(layer.Thickness))
                    .Add("function", layer.Function));
            }

            JsonValue body = JsonValue.NewObject()
                .Add("id", created.Id)
                .Add("name", created.Name)
                .Add("kind", Args.Str(args, "kind"))
                .Add("based_on", basedOn.FullName)
                .Add("total_thickness_mm", created.TotalThickness.HasValue ? context.MmJson(created.TotalThickness.Value) : JsonValue.From(total))
                .Add("layers", layerList);
            if (created.CreatedMaterials.Count > 0)
            {
                body.Add("created_materials", JsonValue.ArrayOf(created.CreatedMaterials.Select(m => m.Name).ToList()));
            }

            return DrawTools.Result(CreateType, outcome.Warnings, body);
        }

        // ----- kế hoạch các lớp (luồng nền, chưa chạm Revit) -----

        private sealed class LayerPlan
        {
            public string Material { get; set; } = string.Empty;

            public double ThicknessMm { get; set; }

            public Lv1L1LayerFunction Function { get; set; }

            /// <summary>Màu nếu vật liệu chưa có thì tạo (chỉ mẫu có sẵn); null = bắt buộc phải có sẵn.</summary>
            public byte[]? NewMaterialColor { get; set; }
        }

        private static List<LayerPlan> PresetPlan(string preset)
        {
            bool is220 = preset == PresetWall220;
            double plaster = is220 ? ToolDefaults.Wall220PlasterMm : ToolDefaults.Wall110PlasterMm;
            double brick = is220 ? ToolDefaults.Wall220BrickMm : ToolDefaults.Wall110BrickMm;
            return new List<LayerPlan>
            {
                new LayerPlan { Material = ToolDefaults.PresetPlasterMaterial, ThicknessMm = plaster, Function = Lv1L1LayerFunction.Finish1, NewMaterialColor = ToolDefaults.PresetPlasterColor },
                new LayerPlan { Material = ToolDefaults.PresetBrickMaterial, ThicknessMm = brick, Function = Lv1L1LayerFunction.Structure, NewMaterialColor = ToolDefaults.PresetBrickColor },
                new LayerPlan { Material = ToolDefaults.PresetPlasterMaterial, ThicknessMm = plaster, Function = Lv1L1LayerFunction.Finish2, NewMaterialColor = ToolDefaults.PresetPlasterColor },
            };
        }

        private static List<LayerPlan> LayersPlan(JsonValue layers)
        {
            var plan = new List<LayerPlan>();
            var declared = new List<Lv1L1LayerFunction?>();
            for (int i = 0; i < layers.Count; i++)
            {
                JsonValue item = layers[i];
                plan.Add(new LayerPlan { Material = Args.Str(item, "material")!, ThicknessMm = Args.Num(item, "thickness_mm") });
                string? function = Args.Str(item, "function");
                declared.Add(function == null ? (Lv1L1LayerFunction?)null : Functions.First(f => f.Key == function).Value);
            }

            if (declared.Any(f => f.HasValue))
            {
                // Có khai chức năng thì khai đủ cho mọi lớp (tránh đoán sai lớp nào là kết cấu).
                for (int i = 0; i < plan.Count; i++)
                {
                    if (!declared[i].HasValue)
                    {
                        throw new ToolException("Invalid arguments: " + Args.Path("layers", i) + ".function is missing: give a function for every layer, or for none (then the thickest layer is the structure). Nothing was changed.");
                    }

                    plan[i].Function = declared[i]!.Value;
                }
            }
            else
            {
                int core = 0;
                for (int i = 1; i < plan.Count; i++)
                {
                    if (plan[i].ThicknessMm > plan[core].ThicknessMm)
                    {
                        core = i;
                    }
                }

                for (int i = 0; i < plan.Count; i++)
                {
                    plan[i].Function = i == core ? Lv1L1LayerFunction.Structure : i < core ? Lv1L1LayerFunction.Finish1 : Lv1L1LayerFunction.Finish2;
                }
            }

            if (!plan.Any(p => p.Function == Lv1L1LayerFunction.Structure))
            {
                throw new ToolException("Invalid arguments: layers need at least one layer with function \"structure\". Nothing was changed.");
            }

            return plan;
        }

        // ----- tên, màu, kiểm tra -----

        /// <summary>Tên đã làm sạch và có tiền tố; lỗi nếu rỗng, quá dài hay có ký tự Revit không cho.</summary>
        internal static string CreatedName(string raw, string path)
        {
            string name = raw.Trim();
            string? problem = GridLabels.CheckName(name);
            if (problem != null)
            {
                throw new ToolException("Invalid arguments: " + path + " " + problem + ". Nothing was changed.");
            }

            if (!name.StartsWith(ToolDefaults.CreatedNamePrefix, StringComparison.Ordinal))
            {
                name = ToolDefaults.CreatedNamePrefix + name;
            }

            if (name.Length > ToolLimits.MaxCreatedNameLength)
            {
                throw new ToolException("Invalid arguments: " + path + " is too long (" + name.Length.ToString(CultureInfo.InvariantCulture) + " characters with the prefix; at most "
                    + ToolLimits.MaxCreatedNameLength.ToString(CultureInfo.InvariantCulture) + "). Nothing was changed.");
            }

            return name;
        }

        private static void CheckMaterialNameFree(ToolContext context, string name)
        {
            if (context.Backend.GetTypes(TypeKind.Material).Any(m => string.Equals(m.TypeName, name, StringComparison.OrdinalIgnoreCase)))
            {
                throw new ToolException("name: a material called \"" + name + "\" already exists. Use it as is (list_types kind=material), or give another name. Nothing was changed.");
            }
        }

        private static SchemaNode ChannelSchema() => new NumberSchema("Colour channel 0-255.", 0, ToolLimits.MaxColorChannel, integer: true);

        private static byte[] ColorOf(JsonValue args)
        {
            if (!Args.Has(args, "color_rgb"))
            {
                return ToolDefaults.MaterialColor;
            }

            return args["color_rgb"].Items.Select(v => (byte)(v.AsInt64 ?? 0)).ToArray();
        }

        private static string Hex(byte[] rgb) => "#" + rgb[0].ToString("X2", CultureInfo.InvariantCulture) + rgb[1].ToString("X2", CultureInfo.InvariantCulture) + rgb[2].ToString("X2", CultureInfo.InvariantCulture);

        private static string KindVietnamese(TypeKind kind)
        {
            switch (kind)
            {
                case TypeKind.Wall: return "tường";
                case TypeKind.Floor: return "sàn";
                case TypeKind.Roof: return "mái";
                default: return "trần";
            }
        }
    }
}
