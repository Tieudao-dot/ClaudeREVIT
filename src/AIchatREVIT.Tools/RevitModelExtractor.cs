using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Rút chuẩn trình bày, khung tên, tờ, tầng, trục, loại cấu kiện, bảng thống kê (hay thông số family) từ một tài liệu mở
    /// ngầm. Chỉ đọc. Mỗi phần lỗi riêng được ghi tên rồi đọc tiếp phần khác.
    /// </summary>
    internal static class RevitModelExtractor
    {
        public static RevitModelFacts Extract(Document document)
        {
            var facts = new RevitModelFacts { IsFamily = document.IsFamilyDocument };
            if (facts.IsFamily)
            {
                Section(facts, "family", () => Family(document, facts));
                return facts;
            }

            Section(facts, "thông tin dự án", () =>
            {
                ProjectInfo? info = document.ProjectInformation;
                facts.ProjectName = info?.Name ?? string.Empty;
                facts.ProjectNumber = info?.Number ?? string.Empty;
            });
            Section(facts, "view và mẫu view", () => Views(document, facts));
            Section(facts, "kiểu chữ", () => Styles(document, facts.TextStyles, typeof(TextNoteType)));
            Section(facts, "kiểu kích thước", () => Styles(document, facts.DimensionStyles, typeof(DimensionType)));
            Section(facts, "khung tên", () => TitleBlocks(document, facts));
            Section(facts, "danh sách tờ", () => Sheets(document, facts));
            Section(facts, "tầng", () => facts.Levels.AddRange(new FilteredElementCollector(document).OfClass(typeof(Level)).Cast<Level>()
                .Select(l => new LevelFact(l.Name, RevitUnitConverter.Instance.FromInternal(l.ProjectElevation, Quantity.Length)))));
            Section(facts, "trục", () => facts.Grids.AddRange(new FilteredElementCollector(document).OfClass(typeof(Grid))
                .Select(g => g.Name).OrderBy(n => n, StringComparer.OrdinalIgnoreCase)));
            Section(facts, "loại cấu kiện", () => Categories(document, facts));
            Section(facts, "bảng thống kê", () => Schedules(document, facts));
            return facts;
        }

        private static void Section(RevitModelFacts facts, string name, Action read)
        {
            try
            {
                read();
            }
            catch (Exception)
            {
                facts.FailedSections.Add(name);
            }
        }

        /// <summary>Một mục lỗi không làm mất cả phần: bỏ mục đó, ghi tên phần là đọc thiếu.</summary>
        private static void Item(RevitModelFacts facts, string section, Action read)
        {
            try
            {
                read();
            }
            catch (Exception)
            {
                if (!facts.FailedSections.Contains(section))
                {
                    facts.FailedSections.Add(section);
                }
            }
        }

        private static void Views(Document document, RevitModelFacts facts)
        {
            foreach (View view in new FilteredElementCollector(document).OfClass(typeof(View)).Cast<View>()
                .OrderBy(v => v.Name, StringComparer.OrdinalIgnoreCase))
            {
                if (view is ViewSheet || view is ViewSchedule || view.ViewType == ViewType.ProjectBrowser || view.ViewType == ViewType.SystemBrowser
                    || view.ViewType == ViewType.Internal || view.ViewType == ViewType.Undefined)
                {
                    continue;
                }

                Item(facts, "view và mẫu view", () =>
                {
                    int scale = view.ViewType == ViewType.ThreeD && !view.IsTemplate ? 0 : view.Scale;
                    (view.IsTemplate ? facts.ViewTemplates : facts.Views).Add(new ViewFact(view.Name, view.ViewType.ToString(), scale));
                });
            }
        }

        private static void Styles(Document document, List<StyleFact> into, Type type)
        {
            foreach (ElementType style in new FilteredElementCollector(document).OfClass(type).Cast<ElementType>()
                .OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase))
            {
                Parameter? size = style.get_Parameter(BuiltInParameter.TEXT_SIZE);
                Parameter? font = style.get_Parameter(BuiltInParameter.TEXT_FONT);
                if (size == null && font == null)
                {
                    continue;
                }

                into.Add(new StyleFact(style.Name, font?.AsString() ?? string.Empty, size == null ? 0 : RevitUnitConverter.Instance.FromInternal(size.AsDouble(), Quantity.Length)));
            }
        }

        private static void TitleBlocks(Document document, RevitModelFacts facts)
        {
            foreach (FamilySymbol symbol in new FilteredElementCollector(document).OfCategory(BuiltInCategory.OST_TitleBlocks).OfClass(typeof(FamilySymbol))
                .Cast<FamilySymbol>().OrderBy(s => s.FamilyName, StringComparer.OrdinalIgnoreCase))
            {
                FamilyInstance? instance = new FilteredElementCollector(document).OfCategory(BuiltInCategory.OST_TitleBlocks)
                    .WhereElementIsNotElementType().OfType<FamilyInstance>().FirstOrDefault(i => i.Symbol.Id == symbol.Id);
                List<string> parameters = symbol.Parameters.Cast<Parameter>().Concat(instance?.Parameters.Cast<Parameter>() ?? Enumerable.Empty<Parameter>())
                    .Select(p => p.Definition.Name).Distinct(StringComparer.Ordinal).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
                facts.TitleBlocks.Add(new TitleBlockFact(symbol.FamilyName, symbol.Name, parameters));
            }
        }

        private static void Sheets(Document document, RevitModelFacts facts)
        {
            foreach (ViewSheet sheet in new FilteredElementCollector(document).OfClass(typeof(ViewSheet)).Cast<ViewSheet>()
                .OrderBy(s => s.SheetNumber, StringComparer.OrdinalIgnoreCase))
            {
                if (sheet.IsTemplate)
                {
                    continue;
                }

                FamilyInstance? block = new FilteredElementCollector(document, sheet.Id).OfCategory(BuiltInCategory.OST_TitleBlocks)
                    .WhereElementIsNotElementType().OfType<FamilyInstance>().FirstOrDefault();
                string revision = string.Empty;
                if (document.GetElement(sheet.GetCurrentRevision()) is Revision current)
                {
                    revision = current.SequenceNumber.ToString(CultureInfo.InvariantCulture) + " " + current.Description + " " + current.RevisionDate;
                }

                facts.Sheets.Add(new SheetFact(sheet.SheetNumber, sheet.Name, block == null ? string.Empty : block.Symbol.FamilyName + ": " + block.Symbol.Name,
                    revision.Trim()));
            }
        }

        private static void Categories(Document document, RevitModelFacts facts)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (ElementCategoryDef entry in ElementCatalog.Default.All)
            {
                if (entry.Subset || entry.Match == CategoryMatch.CurtainWall || entry.RevitCategories.Count == 0 || entry.Name == "grid" || entry.Name == "level"
                    || !seen.Add(string.Join(",", entry.RevitCategories)))
                {
                    continue;
                }

                var types = new List<string>();
                int count = 0;
                foreach (string ost in entry.RevitCategories)
                {
                    BuiltInCategory? category = RevitCompat.BuiltIn(ost);
                    if (category == null)
                    {
                        continue;
                    }

                    count += new FilteredElementCollector(document).OfCategory(category.Value).WhereElementIsNotElementType().GetElementCount();
                    types.AddRange(new FilteredElementCollector(document).OfCategory(category.Value).WhereElementIsElementType().Cast<ElementType>()
                        .Select(t => t.FamilyName + ": " + t.Name));
                }

                types.Sort(StringComparer.OrdinalIgnoreCase);
                facts.Categories.Add(new CategoryFact(entry.Name, entry.Vietnamese, count, types));
            }
        }

        private static void Schedules(Document document, RevitModelFacts facts)
        {
            foreach (ViewSchedule schedule in new FilteredElementCollector(document).OfClass(typeof(ViewSchedule)).Cast<ViewSchedule>()
                .OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase))
            {
                if (schedule.IsTemplate || schedule.IsTitleblockRevisionSchedule)
                {
                    continue;
                }

                Item(facts, "bảng thống kê", () =>
                {
                    ScheduleDefinition definition = schedule.Definition;
                    var columns = new List<string>();
                    for (int i = 0; i < definition.GetFieldCount(); i++)
                    {
                        ScheduleField field = definition.GetField(i);
                        if (!field.IsHidden)
                        {
                            columns.Add(field.ColumnHeading);
                        }
                    }

                    Category? category = Category.GetCategory(document, definition.CategoryId);
                    facts.Schedules.Add(new ScheduleFact(schedule.Name, category?.Name ?? string.Empty, columns));
                });
            }
        }

        private static void Family(Document document, RevitModelFacts facts)
        {
            facts.FamilyCategory = document.OwnerFamily.FamilyCategory?.Name ?? string.Empty;
            FamilyManager manager = document.FamilyManager;
            List<FamilyParameter> parameters = manager.Parameters.Cast<FamilyParameter>()
                .OrderBy(p => p.Definition.Name, StringComparer.OrdinalIgnoreCase).ToList();
            foreach (FamilyParameter parameter in parameters)
            {
                facts.FamilyParameters.Add(new FamilyParameterFact(parameter.Definition.Name, parameter.IsInstance, parameter.StorageType.ToString(),
                    parameter.Formula ?? string.Empty));
            }

            foreach (FamilyType type in manager.Types.Cast<FamilyType>().OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase))
            {
                var values = new List<string>();
                foreach (FamilyParameter parameter in parameters.Take(ToolLimits.MaxRevitColumns))
                {
                    string? value = parameter.StorageType == StorageType.String ? type.AsString(parameter) : type.AsValueString(parameter);
                    if (!string.IsNullOrEmpty(value))
                    {
                        values.Add(parameter.Definition.Name + " = " + value);
                    }
                }

                facts.FamilyTypes.Add(new FamilyTypeFact(type.Name, values));
            }
        }
    }
}
