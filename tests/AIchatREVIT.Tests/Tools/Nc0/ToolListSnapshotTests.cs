using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Nc0
{
    /// <summary>
    /// Đợt nâng cấp N0 không đổi hành vi lệnh nào: danh sách lệnh gửi Claude (<c>tools/list</c>: tên, thứ tự, tên tiếng Việt, mô
    /// tả, schema, cờ) giống từng ký tự ảnh chụp lấy trước N0 (<c>Data/tools-list-truoc-nc0.txt</c>, mỗi dòng một lệnh), trừ
    /// <c>list_types</c> có thêm giá trị <c>kind</c> và câu mô tả các giá trị đó. Các đợt N1–N10 thêm lệnh vào cuối danh sách:
    /// 16 lệnh có từ trước vẫn phải giống ảnh chụp.
    /// </summary>
    public sealed class ToolListSnapshotTests
    {
        // Bước 0 của đợt nâng cấp lệnh vẽ (LV1-0): trần 80 000 duy nhất được thay bằng ba trần ở ToolListBudget; tên cũ giữ làm bí danh
        // của trần "nạp hết" để các test đợt trước không phải đổi.
        /// <summary>
        /// Trần độ dài <c>tools/list</c> (số 45 ở mục 6 của <c>docs/nang-cap/ke-hoach.md</c>; số trong test, khách không thấy): danh
        /// sách lệnh gửi Claude mỗi lượt, thêm lệnh thì tốn thêm hạn mức. Đợt nào làm vượt thì rút gọn mô tả, không nâng số này.
        /// </summary>
        public const int MaxToolListChars = ToolListBudget.EagerAllMax;

        private static readonly string[] OldKinds = { "wall", "floor", "column", "door", "window", "family" };

        private static readonly string[] NewKinds =
        {
            "beam", "roof", "stairs", "title_block", "floor_plan_view", "section_view", "view_3d", "dimension", "tag",

            // Đợt nâng cấp 2 (M0): hai giá trị kind mới, kèm một câu mô tả nối thêm.
            "curtain_wall", "mullion",

            // Đợt LV1 (luồng L1): ba giá trị kind mới (trần, lan can, vật liệu), cùng một câu mô tả nối thêm.
            "ceiling", "railing", "material",
        };

        /// <summary>
        /// Lệnh trong 16 lệnh cũ mà đợt LV1 (luồng L1) nâng cấp có chủ ý (tham số Z, lỗ và dốc của sàn, ngữ cảnh get_model_info…). Với các lệnh này
        /// test không đòi giống từng ký tự mà đòi TƯƠNG THÍCH NGƯỢC (<see cref="OldSchemaStillAccepted"/>): mọi tham số cũ còn đó, cùng kiểu,
        /// không tham số nào trở thành bắt buộc, cờ chỉ-đọc và cờ phá huỷ giữ nguyên.
        /// </summary>
        private static readonly string[] UpgradedByLv1 =
        {
            ToolNames.GetModelInfo, ToolNames.ListElements, ToolNames.CreateWalls, ToolNames.CreateFloor, ToolNames.PlaceColumns, ToolNames.PlaceDoorWindow,
        };

        [Fact]
        public void ToolsList_IsTheSameAsBeforeNc0_ExceptTheNewListTypesKinds()
        {
            string[] before = Snapshot();
            Assert.Equal(16, before.Length);
            List<string> now = ToolCatalog.CreateAll().Select(t => t.ToDefinition().ToJson().ToJson()).ToList();
            Assert.True(now.Count >= before.Length);

            for (int i = 0; i < before.Length; i++)
            {
                string name = JsonParser.Parse(before[i])["name"].AsString!;
                if (name == ToolNames.ListTypes)
                {
                    Assert.Equal(SameNumberText(ExpectedListTypesNow(before[i])), SameNumberText(now[i]));
                }
                else if (UpgradedByLv1.Contains(name))
                {
                    OldSchemaStillAccepted(JsonParser.Parse(before[i]), JsonParser.Parse(now[i]));
                }
                else
                {
                    Assert.Equal(SameNumberText(before[i]), SameNumberText(now[i]));
                }
            }
        }

        [Fact]
        public void ListTypes_KindEnum_IsTheOldSixThenTheNewKinds_AndTheOldDescriptionIsKept()
        {
            JsonValue old = JsonParser.Parse(Snapshot().Single(l => JsonParser.Parse(l)["name"].AsString == ToolNames.ListTypes));
            JsonValue now = ToolCatalog.CreateAll().Single(t => t.Name == ToolNames.ListTypes).ToDefinition().ToJson();
            JsonValue oldKind = old["inputSchema"]["properties"]["kind"];
            JsonValue newKind = now["inputSchema"]["properties"]["kind"];

            Assert.Equal(OldKinds, oldKind["enum"].Items.Select(v => v.AsString));
            Assert.Equal(OldKinds.Concat(NewKinds), newKind["enum"].Items.Select(v => v.AsString));
            Assert.StartsWith(oldKind["description"].AsString + " ", newKind["description"].AsString);
            foreach (string kind in NewKinds)
            {
                Assert.Contains(kind, newKind["description"].AsString);
            }

            Assert.Equal(old["description"].AsString, now["description"].AsString);
        }

        [Fact]
        public void ToolsList_StaysUnderTheLengthCeiling()
        {
            int length = JsonValue.NewArray().Also(a =>
            {
                foreach (ToolSpec tool in ToolCatalog.CreateAll())
                {
                    a.Append(tool.ToDefinition().ToJson());
                }
            }).ToJson().Length;
            Assert.True(length < MaxToolListChars, "tools/list dài " + length + " ký tự, trần " + MaxToolListChars + ": rút gọn mô tả lệnh");
        }

        /// <summary>Tương thích ngược của một lệnh đã nâng cấp: tham số cũ vẫn nhận, cùng kiểu; không thêm tham số bắt buộc; cờ giữ nguyên.</summary>
        private static void OldSchemaStillAccepted(JsonValue before, JsonValue now)
        {
            Assert.Equal(before["name"].AsString, now["name"].AsString);
            Assert.Equal(before["title"].AsString, now["title"].AsString);
            Assert.Equal(before["annotations"].ToJson(), now["annotations"].ToJson());
            JsonValue oldProperties = before["inputSchema"]["properties"];
            JsonValue newProperties = now["inputSchema"]["properties"];
            foreach (KeyValuePair<string, JsonValue> property in oldProperties.Properties)
            {
                Assert.True(newProperties[property.Key].HasValue, before["name"].AsString + ": tham số cũ " + property.Key + " bị mất");
                Assert.Equal(property.Value["type"].AsString, newProperties[property.Key]["type"].AsString);
                OldConstraintsNotNarrowed(before["name"].AsString + "." + property.Key, property.Value, newProperties[property.Key]);
            }

            // Bước test LV1-L1: lệnh cũ không được chặt hơn ở cấp lệnh (thêm ràng buộc loại trừ lẫn nhau, cấm tham số lạ…).
            Assert.Equal(before["inputSchema"]["additionalProperties"].ToJson(), now["inputSchema"]["additionalProperties"].ToJson());

            List<string> oldRequired = before["inputSchema"]["required"].Items.Select(v => v.AsString!).ToList();
            foreach (JsonValue required in now["inputSchema"]["required"].Items)
            {
                Assert.True(oldRequired.Contains(required.AsString!), before["name"].AsString + ": tham số " + required.AsString + " mới trở thành bắt buộc");
            }
        }

        /// <summary>Một tham số cũ sau nâng cấp không được nhận ít giá trị hơn: khoảng số, độ dài chữ, tập giá trị chữ, kiểu phần tử của mảng.</summary>
        private static void OldConstraintsNotNarrowed(string where, JsonValue before, JsonValue now)
        {
            // Đợt vẽ shop A1: enum đổi thành chữ tự do (danh mục loại mở). Độ dài chữ mới thêm không chặt hơn nếu mọi giá trị
            // enum cũ vẫn lọt.
            // Chỉ tham số "category" được mở enum; giá trị cũ còn được hiểu đúng kiểm ở ElementCatalogA1CheckTests.
            bool freedEnum = before["enum"].HasValue && !now["enum"].HasValue && where.EndsWith(".category", System.StringComparison.Ordinal);
            if (freedEnum)
            {
                Assert.All(before["enum"].Items.Select(v => v.AsString!), value =>
                    Assert.InRange(value.Length, (int)(now["minLength"].AsInt64 ?? 0), (int)(now["maxLength"].AsInt64 ?? int.MaxValue)));
            }

            foreach (string lower in new[] { "minimum", "minLength", "minItems" })
            {
                if (now[lower].HasValue && !(freedEnum && lower == "minLength"))
                {
                    Assert.True(before[lower].HasValue && now[lower].AsDouble <= before[lower].AsDouble, where + ": " + lower + " chặt hơn trước");
                }
            }

            foreach (string upper in new[] { "maximum", "maxLength", "maxItems" })
            {
                if (now[upper].HasValue && !(freedEnum && upper == "maxLength"))
                {
                    Assert.True(before[upper].HasValue && now[upper].AsDouble >= before[upper].AsDouble, where + ": " + upper + " chặt hơn trước");
                }
            }

            if (now["enum"].HasValue)
            {
                Assert.True(before["enum"].HasValue, where + ": thêm enum cho tham số vốn không có");
                List<string> nowValues = now["enum"].Items.Select(v => v.ToJson()).ToList();
                Assert.All(before["enum"].Items.Select(v => v.ToJson()), value => Assert.Contains(value, nowValues));
            }

            if (before["items"].HasValue)
            {
                Assert.True(now["items"].HasValue, where + ": mất kiểu phần tử");
                Assert.Equal(before["items"]["type"].AsString, now["items"]["type"].AsString);
            }
        }

        private static string ExpectedListTypesNow(string before)
        {
            JsonValue oldKind = JsonParser.Parse(before)["inputSchema"]["properties"]["kind"];
            JsonValue newKind = ToolCatalog.CreateAll().Single(t => t.Name == ToolNames.ListTypes).ToDefinition().ToJson()["inputSchema"]["properties"]["kind"];
            string oldDescription = JsonValue.From(oldKind["description"].AsString).ToJson();
            string newDescription = JsonValue.From(newKind["description"].AsString).ToJson();
            string oldEnum = oldKind["enum"].ToJson();
            string newEnum = newKind["enum"].ToJson();
            Assert.Equal(1, Occurrences(before, oldDescription));
            Assert.Equal(1, Occurrences(before, oldEnum));
            return before.Replace(oldDescription, newDescription).Replace(oldEnum, newEnum);
        }

        /// <summary>
        /// Ảnh chụp lấy trên net10.0. Số mũ lớn (vd trần id <c>4.611686018427388E+18</c>) net48 in thêm chữ số
        /// (<c>4.6116860184273879E+18</c>) cho cùng một giá trị, từ trước N0. Đọc lại các số dạng mũ rồi in bằng nền đang chạy
        /// để so cùng giá trị; mọi ký tự khác vẫn so nguyên văn.
        /// </summary>
        private static string SameNumberText(string json) =>
            Regex.Replace(json, @"(?<![\w.])-?\d+(\.\d+)?[eE][+-]?\d+(?![\w.])",
                m => double.Parse(m.Value, CultureInfo.InvariantCulture).ToString("R", CultureInfo.InvariantCulture));

        private static int Occurrences(string text, string part)
        {
            int count = 0;
            for (int at = text.IndexOf(part, StringComparison.Ordinal); at >= 0; at = text.IndexOf(part, at + part.Length, StringComparison.Ordinal))
            {
                count++;
            }

            return count;
        }

        private static string[] Snapshot() =>
            File.ReadAllLines(RepoLayout.PathOf("tests", "AIchatREVIT.Tests", "Tools", "Data", "tools-list-truoc-nc0.txt"), Encoding.UTF8)
                .Where(l => l.Length > 0)
                .ToArray();
    }

    internal static class JsonValueTestExtensions
    {
        public static JsonValue Also(this JsonValue value, Action<JsonValue> fill)
        {
            fill(value);
            return value;
        }
    }
}

namespace AIchatREVIT.Tests.Tools.Nc0
{
    /// <summary>
    /// Các trần chữ của <c>tools/list</c> (số trong test, khách không thấy). Thay trần 80 000 duy nhất bằng ba trần
    /// (điều chỉnh 11/12/2026 của luồng điều phối, <c>docs/cai-thien/ke-hoach-lenh-ve.md</c> mục "Chốt 11/12/2026").
    /// </summary>
    public static class ToolListBudget
    {
        /// <summary>
        /// Trần tổng chữ ở chế độ NẠP HẾT (công tắc tắt, mặc định) trong đợt 1. Hiện khoảng 78 000. 80 000 cũ là ngân sách test tự đặt,
        /// không phải sức chứa cứng của Claude Code. Đợt 1 cần hơn thì báo luồng điều phối trước khi nới số này.
        /// </summary>
        public const int EagerAllMax = 110000;

        /// <summary>Trần phần nạp sẵn khi công tắc BẬT (các lệnh lõi đánh dấu <c>alwaysLoad</c>).</summary>
        public const int OnDemandEagerMax = 24000;

        /// <summary>Trần cả kho lệnh (mọi lệnh cộng lại).</summary>
        public const int AllToolsMax = 180000;

        /// <summary>
        /// Việc B2 (vẽ shop): trần riêng cho mỗi gói lệnh (dạng gọn, đo phần lệnh của gói). Ước lượng A5, A7, A8, B1 cần 15 000–25 000 ký tự,
        /// thêm biên 5 000. Việc B1 nâng 30 000 lên 34 000 (đo thật 33 057 với bốn lệnh B1, sau A5–A8 đã 28 155; tổng khi bật vẫn dưới ActiveTotalMax
        /// 145 000). <see cref="EagerAllMax"/> vẫn là trần của lõi (không gói).
        /// </summary>
        public const int PackMax = 34000;

        /// <summary>
        /// Trần CẢ danh sách ở file thuộc dự án (lõi + Skill vẽ + hỏi đáp + thư mục dự án + mọi gói đang bật), khoảng 36 000 token mỗi lượt.
        /// Đo 24/12/2026 trước gói: 111 006. Thêm gói thứ hai thì phải xét lại.
        /// </summary>
        public const int ActiveTotalMax = 145000;

        /// <summary>Mô tả một lệnh và lời dặn server tối đa (Claude Code cắt phần dài hơn).</summary>
        public const int DescriptionMax = 4096;
    }
}
