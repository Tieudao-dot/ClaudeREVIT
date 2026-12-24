using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Đợt vẽ shop, việc A1: Revit giả dùng tên category tiếng Anh (như Revit hiển thị); đổi sang tên <c>OST_…</c> của danh mục
    /// ở đúng chỗ này. Category bắt đầu bằng "OST_" giữ nguyên (test thêm loại mới).
    /// </summary>
    internal sealed partial class FakeRevit
    {
        private static readonly Dictionary<string, string> Vs1Ost = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Walls"] = "OST_Walls",
            ["Floors"] = "OST_Floors",
            ["Ceilings"] = "OST_Ceilings",
            ["Roofs"] = "OST_Roofs",
            ["Columns"] = "OST_Columns",
            ["Structural Columns"] = "OST_StructuralColumns",
            ["Structural Framing"] = "OST_StructuralFraming",
            ["Doors"] = "OST_Doors",
            ["Windows"] = "OST_Windows",
            ["Rooms"] = "OST_Rooms",
            ["Stairs"] = "OST_Stairs",
            ["Railings"] = "OST_StairsRailing",
            ["Grids"] = "OST_Grids",
            ["Levels"] = "OST_Levels",
            ["Furniture"] = "OST_Furniture",
            ["Generic Models"] = "OST_GenericModel",
            ["Curtain Panels"] = "OST_CurtainWallPanels",
            ["Curtain Wall Mullions"] = "OST_CurtainWallMullions",
        };

        /// <summary>Category không phải FamilyInstance trong Revit thật.</summary>
        private static readonly string[] Vs1SystemCategories =
        {
            "OST_Walls", "OST_Floors", "OST_Ceilings", "OST_Roofs", "OST_Stairs", "OST_StairsRailing", "OST_Rooms", "OST_Grids", "OST_Levels",
            "OST_PipeCurves", "OST_DuctCurves", "OST_CableTray", "OST_Conduit",
        };

        /// <summary>Đặt trong <see cref="FakeElement.Extra"/>: phần tử dựng tại chỗ (FamilyInstance) thuộc category của lớp hệ thống.</summary>
        public const string Vs1InPlaceKey = "vs1.inPlace";

        public static string Vs1OstOf(FakeElement element) =>
            element.Category.StartsWith("OST_", StringComparison.Ordinal) ? element.Category
            : Vs1Ost.TryGetValue(element.Category, out string? ost) ? ost : element.Category;

        public ElementFacts Vs1Facts(FakeElement element)
        {
            string ost = Vs1OstOf(element);
            TypeInfo? type = ost == "OST_Walls" ? M1TypeFor(element) : null;
            bool inPlace = element.Extra.ContainsKey(Vs1InPlaceKey);
            return new ElementFacts
            {
                IsType = element.IsType,
                RevitCategory = ost,
                IsWall = ost == "OST_Walls" && !inPlace,
                IsCurtainWall = type != null && (type.Kind == TypeKind.CurtainWall || type.FamilyName == "Curtain Wall"),
                IsModelFamily = inPlace || (element.InListElements && !Vs1SystemCategories.Contains(ost)),
            };
        }

        /// <summary>Loại (của danh mục mặc định) của một phần tử giả.</summary>
        public ElementCategoryDef? Vs1KindOf(FakeElement element) => ElementCatalog.Default.PrimaryOf(Vs1Facts(element));

        /// <summary>Phần tử giả có hiện trong <c>list_elements</c> ở loại này không (không tính "level").</summary>
        public bool Vs1IsListed(ElementCategoryDef category, FakeElement element)
        {
            if (element.IsType)
            {
                return false;
            }

            string ost = Vs1OstOf(element);
            if (category.Match == CategoryMatch.OtherFamily)
            {
                // Như trước đợt danh mục: mọi phần tử còn lại hiện trong list_elements (trừ tường, sàn, cột, cửa, trục, tầng).
                return element.InListElements && ost != "OST_Walls" && ost != "OST_Floors" && ost != "OST_Grids" && ost != "OST_Levels"
                    && !category.ListExcludes.Contains(ost);
            }

            if (category.Match == CategoryMatch.CurtainWall)
            {
                return category.Has(ost) && Vs1Facts(element).IsCurtainWall;
            }

            return category.Has(ost);
        }
    }

    /// <summary>Tên gọn cho test cũ: nhóm bảng thống kê (đổi sang dòng danh mục theo tên số nhiều).</summary>
    internal enum Nc3ScheduleCategory
    {
        Walls,
        Doors,
        Windows,
        Rooms,
        Floors,
        Ceilings,
        Roofs,
        Columns,
        StructuralColumns,
        Beams,
        Stairs,
        Furniture,
        GenericModels,
    }

    /// <summary>Tên gọn cho test cũ: category của phần tử gắn tag.</summary>
    internal static class Nc4TagTarget
    {
        public const string Door = "OST_Doors";
        public const string Window = "OST_Windows";
        public const string Room = "OST_Rooms";
        public const string Wall = "OST_Walls";
    }
}
