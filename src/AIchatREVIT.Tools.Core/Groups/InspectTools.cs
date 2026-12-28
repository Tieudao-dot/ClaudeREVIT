using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt LV1, luồng L3 "Nhìn 3D" (11/12/2026): <c>inspect_element</c> (chỉ đọc) tóm tắt hình học MỘT phần tử để Claude biết nó đang ở
    /// đâu và dính với ai: hộp bao có cao độ, thể tích, số mặt và mặt lớn nhất, phần tử nối hình học (kèm bên nào cắt bên nào), phần tử
    /// cắt / bị cắt bằng khối cắt, vật liệu. Không mở Transaction, không đi qua cổng ghi. Mọi danh sách có trần (<see cref="ToolLimits"/>)
    /// kèm tổng số, nên kết quả luôn là JSON hợp lệ dưới <see cref="ToolLimits.MaxResultChars"/> (bước khép K2).
    /// </summary>
    internal static class InspectTools
    {
        public const string InspectElement = "inspect_element";

        public static ToolSpec Create()
        {
            ObjectSchema schema = new ObjectSchema()
                .Required("element_id", Schema.ElementId("Id of one model element (from list_elements, find_elements or the results of drawing commands)."));

            return new ToolSpec(
                InspectElement,
                "Summarise the geometry of ONE element: category, level and top level, 3D bounding box with heights (mm, Z included), volume (m3), "
                + "face count and the largest face (m2, normal), elements it is joined to (who cuts whom), elements it cuts or is cut by, materials. "
                + "Use it to check where a wall, floor or roof really is in height or why two elements overlap. Read-only.",
                schema,
                writes: false,
                destructive: false,
                prepare: args =>
                {
                    long id = args["element_id"].AsInt64 ?? 0;
                    return context => Run(context, id);
                });
        }

        private static JsonValue Run(ToolContext context, long id)
        {
            Lv1L3Inspection info = context.Backend.InspectLv1L3Element(id);
            JsonValue result = JsonValue.NewObject()
                .Add("id", info.Id)
                .Add("category", info.Category)
                .Add("name", info.Name);
            if (info.LevelName != null)
            {
                result.Add("level", info.LevelName);
            }

            if (info.TopLevelName != null)
            {
                result.Add("top_level", info.TopLevelName);
            }

            if (info.Box != null)
            {
                Vec3 size = info.Box.Max - info.Box.Min;
                result.Add("bbox", View3DTools.BoxJson(context, info.Box).Add("size_mm", View3DTools.Point3Json(context, size)));
            }
            else
            {
                result.Add("bbox", false);
            }

            if (info.Volume.HasValue)
            {
                result.Add("volume_m3", JsonValue.From(UnitConverterExtensions.Round(context.Units.FromInternal(info.Volume.Value, Quantity.Volume), 3)));
            }

            JsonValue faces = JsonValue.NewObject().Add("count", info.FaceCount);
            if (info.FaceCount > 0)
            {
                faces.Add("largest_m2", JsonValue.From(UnitConverterExtensions.Round(context.Units.FromInternal(info.LargestFaceArea, Quantity.Area), 3)));
                if (info.LargestFaceNormal.HasValue)
                {
                    Vec3 n = info.LargestFaceNormal.Value;
                    faces.Add("largest_normal", JsonValue.NewArray().Append(JsonValue.From(UnitConverterExtensions.Round(n.X, 2)))
                        .Append(JsonValue.From(UnitConverterExtensions.Round(n.Y, 2))).Append(JsonValue.From(UnitConverterExtensions.Round(n.Z, 2))));
                }
            }

            result.Add("faces", faces);

            JsonValue joined = JsonValue.NewArray();
            foreach (Lv1L3Joined other in info.Joined.Take(ToolLimits.MaxInspectJoined))
            {
                joined.Append(JsonValue.NewObject().Add("id", other.Id).Add("category", other.Category).Add("name", other.Name).Add("role", other.Role));
            }

            result.Add("joined_with", joined);
            int joinedTotal = Math.Max(info.JoinedTotal, info.Joined.Count);
            if (joinedTotal > joined.Count)
            {
                result.Add("joined_total", joinedTotal);
            }

            AddIds(result, "cuts", info.Cuts);
            AddIds(result, "cut_by", info.CutBy);
            result.Add("materials", JsonValue.ArrayOf(info.Materials.Take(ToolLimits.MaxInspectMaterials)));
            return result;
        }

        private static void AddIds(JsonValue result, string key, IReadOnlyList<long> ids)
        {
            result.Add(key, Args.Ids(ids.Take(ToolLimits.MaxInspectCuts)));
            if (ids.Count > ToolLimits.MaxInspectCuts)
            {
                result.Add(key + "_total", ids.Count);
            }
        }
    }
}
