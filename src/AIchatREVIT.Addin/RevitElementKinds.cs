using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;
using AIchatREVIT.Chat.Selection;

namespace AIchatREVIT.Addin
{
    /// <summary>
    /// Đọc loại của phần tử Revit cho nhãn "Đang chọn" (U2) và thẻ "Đã tạo" (U4): tên tiếng Việt của loại (bảng ở <see cref="CategoryNames"/>, không biết thì dùng
    /// tên loại Revit trả). Chỉ ĐỌC. Gọi trên luồng chính của Revit, trong ngữ cảnh API hợp lệ (sự kiện rảnh hoặc ExternalEvent).
    /// </summary>
    internal static class RevitElementKinds
    {
        /// <summary>Loại của phần tử; null nếu phần tử không còn, là loại (type) hay không thuộc nhóm nào.</summary>
        public static string? KindOf(Document document, ElementId id)
        {
            Element? element = document.GetElement(id);
            if (element == null || element is ElementType)
            {
                return null;
            }

            Category? category = element.Category;
            if (category == null)
            {
                return null;
            }

            long value = category.Id.Value;
            string? builtIn = null;
            if (value < 0 && Enum.IsDefined(typeof(BuiltInCategory), value))
            {
                // BuiltInCategory là enum 64 bit: truyền int vào Enum.IsDefined thì ném ArgumentException.
                builtIn = ((BuiltInCategory)value).ToString();
            }

            // Loại do người dùng tạo (mã dương, vd loại phụ, kiểu đường): tên do người dùng đặt nên không dùng làm chữ hiện / gửi Claude.
            return CategoryNames.Vietnamese(builtIn, value < 0 ? category.Name : null);
        }

        /// <summary>Gộp loại của các phần tử (tối đa <paramref name="maxElements"/> phần tử đầu): số theo tên loại và các mã còn tồn tại có loại.</summary>
        public static IReadOnlyList<KeyValuePair<string, int>> Count(Document document, IEnumerable<ElementId> ids, int maxElements, List<long>? existing)
        {
            var counts = new List<KeyValuePair<string, int>>();
            int seen = 0;
            foreach (ElementId id in ids)
            {
                if (++seen > maxElements)
                {
                    break;
                }

                string? kind = KindOf(document, id);
                if (kind == null)
                {
                    continue;
                }

                existing?.Add(id.Value);
                counts.Add(new KeyValuePair<string, int>(kind, 1));
            }

            return CategoryNames.Group(counts);
        }
    }
}
