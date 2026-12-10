using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M5: đặt family gắn chủ (<c>place_hosted_families</c>): family đặt trên tường (tủ treo, lavabo, đèn tường),
    /// trên sàn hay dưới trần (đèn ốp trần), kiểu gắn chủ (<see cref="PlacementKind.Hosted"/>) hoặc đặt trên mặt (face-based,
    /// <see cref="PlacementKind.WorkPlane"/>). Đăng ký ở ToolGroups.cs (// m5), nhóm "m5-family" (nhóm này giữ cả ba lệnh của M5).
    /// <para>
    /// Mỗi mục một chủ (<c>host_id</c>): tường thì vị trí theo khoảng cách từ đầu tường và cao độ từ chân tường, chọn mặt ngoài / trong;
    /// sàn (mặt trên) và trần (mặt dưới) thì theo điểm mặt bằng. Điểm nằm ngoài chủ bị từ chối TRƯỚC khi ghi. Một bước Ctrl+Z cho cả
    /// lần đặt. Lệnh chỉ tạo mới, chủ không bị sửa (<see cref="WriteIntent.ElementIds"/> rỗng, như kế hoạch M5).
    /// </para>
    /// </summary>
    internal static class HostedFamilyTools
    {
        public const string PlaceHostedFamilies = "place_hosted_families";

        public static readonly ToolEntry Entry = new ToolEntry(PlaceHostedFamilies, "Đặt family gắn chủ", Place);

        /// <summary>Nhóm lệnh của M5 (một dòng ở ToolGroups.cs): đặt gắn chủ, tìm thư viện, nạp family.</summary>
        public static readonly IToolGroup Group = new ToolGroup(
            "m5-family",
            Entry,
            LibraryFamilyTools.FindEntry,
            LibraryFamilyTools.LoadEntry);

        private static ToolSpec Place()
        {
            ObjectSchema instance = new ObjectSchema("One instance.")
                .Required("host_id", Schema.ElementId("Wall, floor or ceiling."))
                .Optional("along_mm", new NumberSchema("Wall: from its start.", 0, ToolLimits.MaxCoordinateMm))
                .Optional("elevation_mm", new NumberSchema("Wall: above its base.", -ToolLimits.MaxHeightMm, ToolLimits.MaxHeightMm))
                .Optional("side", new StringSchema("Wall face.", allowed: new[] { "exterior", "interior" }))
                .Optional("x_mm", Schema.Coordinate("Floor/ceiling."))
                .Optional("y_mm", Schema.Coordinate("Floor/ceiling."))
                .Optional("rotation_deg", new NumberSchema("Floor/ceiling.", -ToolLimits.MaxRotationDeg, ToolLimits.MaxRotationDeg));
            ObjectSchema schema = new ObjectSchema()
                .Required("family_type", Schema.Name("list_types kind=family."))
                .Required("instances", new ArraySchema("Instances.", instance, 1, ToolLimits.MaxHostedInstances));

            return new ToolSpec(
                PlaceHostedFamilies,
                "Place hosted or face-based families (placement hosted/work_plane) on walls, floors (top) or ceilings (bottom), one undo step. "
                + "mm; x/y from the internal origin. Level-based families: place_family_instance.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    List<JsonValue> items = args["instances"].Items.ToList();
                    for (int i = 0; i < items.Count; i++)
                    {
                        if (items[i]["x_mm"].HasValue != items[i]["y_mm"].HasValue)
                        {
                            throw new ToolException(Args.Path("instances", i) + ": give both x_mm and y_mm. Nothing was changed.");
                        }
                    }

                    return context =>
                    {
                        string name = Args.Str(args, "family_type")!;
                        TypeInfo type = FindHostedType(context, name);
                        IReadOnlyList<PlacementHost?> hosts = context.Backend.DescribePlacementHosts(items.Select(o => o["host_id"].AsInt64 ?? 0).ToList());
                        var requests = new List<HostedInstanceRequest>();
                        for (int i = 0; i < items.Count; i++)
                        {
                            requests.Add(Request(context, type, items[i], hosts[i], Args.Path("instances", i)));
                        }

                        var intent = new WriteIntent(PlaceHostedFamilies, requests.Count, false,
                            "Đặt " + DrawTools.Count(requests.Count) + " family " + OneLineText.Flatten(type.FullName) + " gắn vào " + HostSummary(requests) + ".");
                        WriteOutcome<List<CreatedHostedInstance>> outcome = context.Write(intent, writer => context.Steps(requests, r => writer.PlaceHostedInstance(r)));

                        JsonValue list = JsonValue.NewArray();
                        for (int i = 0; i < outcome.Value.Count; i++)
                        {
                            CreatedHostedInstance created = outcome.Value[i];
                            HostedInstanceRequest request = requests[i];
                            JsonValue item = JsonValue.NewObject()
                                .Add("id", created.Id)
                                .Add("host_id", request.HostId)
                                .Add("host", HostName(request.HostKind))
                                .Add("location", Args.PointJson(context, created.Location));
                            if (request.HostKind == PlacementHostKind.Wall)
                            {
                                item.Add("along_mm", context.MmJson(request.Along))
                                    .Add("elevation_mm", context.MmJson(created.Z - hosts[i]!.BaseZ))
                                    .Add("side", request.Side == HostFaceSide.Exterior ? "exterior" : "interior");
                            }
                            else
                            {
                                item.Add("z_mm", context.MmJson(created.Z));
                            }

                            list.Append(item);
                        }

                        return DrawTools.Result(PlaceHostedFamilies, outcome.Warnings, JsonValue.NewObject()
                            .Add("created", outcome.Value.Count)
                            .Add("family_type", type.FullName)
                            .Add("placement", ReadTools.PlacementName(type.Placement))
                            .Add("instances", list));
                    };
                });
        }

        /// <summary>Loại family, kiểm cách đặt: cửa, cột, family theo tầng thì chỉ sang lệnh đúng.</summary>
        private static TypeInfo FindHostedType(ToolContext context, string name)
        {
            foreach (KeyValuePair<TypeKind, string> pair in new[]
            {
                new KeyValuePair<TypeKind, string>(TypeKind.Door, "place_door_window (kind=door)"),
                new KeyValuePair<TypeKind, string>(TypeKind.Window, "place_door_window (kind=window)"),
                new KeyValuePair<TypeKind, string>(TypeKind.Column, "place_columns"),
            })
            {
                if (Matches(context.Backend.GetTypes(pair.Key), name) && !Matches(context.Backend.GetTypes(TypeKind.Family), name))
                {
                    throw new ToolException("family_type: \"" + name + "\" is a " + ToolContext.KindName(pair.Key) + "; use " + pair.Value + " instead. Nothing was changed.");
                }
            }

            TypeInfo type = context.FindType(TypeKind.Family, name, "family_type", "Call list_types with kind=family.");
            if (type.Placement != PlacementKind.Hosted && type.Placement != PlacementKind.WorkPlane)
            {
                throw new ToolException("family_type: \"" + type.FullName + "\" is placed " + ReadTools.PlacementName(type.Placement) + "; "
                    + PlacementHint(type.Placement) + " Nothing was changed.");
            }

            return type;
        }

        private static string PlacementHint(PlacementKind placement) =>
            placement == PlacementKind.OneLevel || placement == PlacementKind.TwoLevels
                ? "it is level-based: use place_family_instance."
                : "place_hosted_families only places hosted or work_plane (face-based) families.";

        private static bool Matches(IReadOnlyList<TypeInfo> types, string name) => types.Any(t =>
            string.Equals(t.FullName, name, StringComparison.OrdinalIgnoreCase) || string.Equals(t.TypeName, name, StringComparison.OrdinalIgnoreCase));

        /// <summary>Kiểm một mục với chủ của nó và đổi sang đơn vị nội bộ. Lỗi thì ném trước khi ghi.</summary>
        private static HostedInstanceRequest Request(ToolContext context, TypeInfo type, JsonValue item, PlacementHost? host, string path)
        {
            long hostId = item["host_id"].AsInt64 ?? 0;
            if (host == null)
            {
                throw new ToolException(path + ".host_id: element " + hostId + " does not exist in the model. Use list_elements or get_selection. Nothing was changed.");
            }

            var request = new HostedInstanceRequest { TypeId = type.Id, Placement = type.Placement, HostId = hostId, HostKind = host.Kind };
            switch (host.Kind)
            {
                case PlacementHostKind.Wall:
                    Forbid(item, path, "x_mm", "y_mm", "rotation_deg");
                    if (!item["along_mm"].HasValue)
                    {
                        throw new ToolException(path + ": along_mm is required for a wall (distance in mm from the wall's start). Nothing was changed.");
                    }

                    if (host.IsCurtain || host.IsStacked)
                    {
                        throw new ToolException(path + ".host_id: wall " + hostId + " is a " + (host.IsCurtain ? "curtain" : "stacked")
                            + " wall; hosted families cannot be placed on it (it has no solid wall face). "
                            + (host.IsCurtain
                                ? "Ask the user to replace a glass panel with a door or window family by hand, or place the family on a basic wall, floor or ceiling instead."
                                : "Place the family on one of its basic wall members, or ask the user to do it by hand.")
                            + " Nothing was changed.");
                    }

                    if (host.IsCurved)
                    {
                        throw new ToolException(path + ".host_id: wall " + hostId + " is curved; only straight walls are supported. Nothing was changed.");
                    }

                    double along = context.Units.Mm(Args.Num(item, "along_mm"));
                    double elevation = context.Units.Mm(Args.Num(item, "elevation_mm"));
                    if (along > host.Length)
                    {
                        throw new ToolException(path + ".along_mm " + ToolContext.Text(Args.Num(item, "along_mm")) + " is beyond the end of wall " + hostId
                            + ", which is " + ToolContext.Text(context.Mm(host.Length)) + " mm long. Nothing was changed.");
                    }

                    if (elevation < 0 || elevation > host.Height)
                    {
                        throw new ToolException(path + ".elevation_mm " + ToolContext.Text(Args.Num(item, "elevation_mm")) + " is outside wall " + hostId
                            + ", which is " + ToolContext.Text(context.Mm(host.Height)) + " mm high (0 = wall base). Nothing was changed.");
                    }

                    request.Along = along;
                    request.AboveBase = elevation;
                    request.Side = Args.Str(item, "side") == "interior" ? HostFaceSide.Interior : HostFaceSide.Exterior;
                    return request;
                case PlacementHostKind.Floor:
                case PlacementHostKind.Ceiling:
                    Forbid(item, path, "along_mm", "elevation_mm", "side");
                    if (!item["x_mm"].HasValue)
                    {
                        throw new ToolException(path + ": x_mm and y_mm are required for a " + HostName(host.Kind) + ". Nothing was changed.");
                    }

                    XY point = DrawTools.ToInternal(context, Args.PointMm(item));
                    if (!host.Faces.Any(face => Inside(face, point)))
                    {
                        throw new ToolException(path + ": point (" + ToolContext.Text(Args.Num(item, "x_mm")) + ", " + ToolContext.Text(Args.Num(item, "y_mm"))
                            + ") mm is outside " + HostName(host.Kind) + " " + hostId + Extent(context, host) + ". Nothing was changed.");
                    }

                    request.Point = point;
                    request.Rotation = context.Units.ToInternal(Args.Num(item, "rotation_deg"), Quantity.Angle);
                    return request;
                default:
                    throw new ToolException(path + ".host_id: element " + hostId + " is a " + (host.Category.Length > 0 ? host.Category : "element")
                        + ", not a wall, floor or ceiling. Nothing was changed.");
            }
        }

        private static void Forbid(JsonValue item, string path, params string[] keys)
        {
            foreach (string key in keys)
            {
                if (item[key].HasValue)
                {
                    throw new ToolException(path + "." + key + " does not apply to this host (walls: along_mm, elevation_mm, side; floors and ceilings: "
                        + "x_mm, y_mm, rotation_deg). Nothing was changed.");
                }
            }
        }

        /// <summary>Điểm nằm trong một mặt (chẵn lẻ trên mọi vòng biên của mặt: vòng ngoài và lỗ), kể cả nằm đúng trên cạnh.</summary>
        internal static bool Inside(IReadOnlyList<IReadOnlyList<XY>> loops, XY point)
        {
            bool inside = false;
            foreach (IReadOnlyList<XY> loop in loops)
            {
                for (int i = 0, j = loop.Count - 1; i < loop.Count; j = i++)
                {
                    XY a = loop[i];
                    XY b = loop[j];
                    if (OnSegment(a, b, point))
                    {
                        return true;
                    }

                    if ((a.Y > point.Y) != (b.Y > point.Y) && point.X < ((b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y)) + a.X)
                    {
                        inside = !inside;
                    }
                }
            }

            return inside;
        }

        private static bool OnSegment(XY a, XY b, XY p)
        {
            double cross = ((b.X - a.X) * (p.Y - a.Y)) - ((b.Y - a.Y) * (p.X - a.X));
            double length = a.DistanceTo(b);
            if (Math.Abs(cross) > length * 1e-9 + 1e-12)
            {
                return false;
            }

            return p.X >= Math.Min(a.X, b.X) - 1e-12 && p.X <= Math.Max(a.X, b.X) + 1e-12
                && p.Y >= Math.Min(a.Y, b.Y) - 1e-12 && p.Y <= Math.Max(a.Y, b.Y) + 1e-12;
        }

        private static string Extent(ToolContext context, PlacementHost host)
        {
            List<XY> points = host.Faces.SelectMany(f => f).SelectMany(l => l).ToList();
            if (points.Count == 0)
            {
                return string.Empty;
            }

            return " (outline from (" + ToolContext.Text(context.Mm(points.Min(p => p.X))) + ", " + ToolContext.Text(context.Mm(points.Min(p => p.Y))) + ") to ("
                + ToolContext.Text(context.Mm(points.Max(p => p.X))) + ", " + ToolContext.Text(context.Mm(points.Max(p => p.Y))) + ") mm)";
        }

        internal static string HostName(PlacementHostKind kind)
        {
            switch (kind)
            {
                case PlacementHostKind.Wall: return "wall";
                case PlacementHostKind.Floor: return "floor";
                case PlacementHostKind.Ceiling: return "ceiling";
                default: return "element";
            }
        }

        private static string HostSummary(IReadOnlyList<HostedInstanceRequest> requests)
        {
            var parts = new List<string>();
            foreach (IGrouping<PlacementHostKind, HostedInstanceRequest> group in requests.GroupBy(r => r.HostKind))
            {
                int hosts = group.Select(r => r.HostId).Distinct().Count();
                string what = group.Key == PlacementHostKind.Wall ? "tường" : group.Key == PlacementHostKind.Floor ? "sàn" : "trần";
                parts.Add(DrawTools.Count(hosts) + " " + what);
            }

            return string.Join(", ", parts);
        }
    }
}
