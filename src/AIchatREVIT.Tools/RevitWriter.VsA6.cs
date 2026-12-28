using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Vẽ shop A6: bảng khối lượng và đặt view / bảng lên tờ, ghi ô khung tên. Đã ở trong Transaction; lỗi ném ra làm cả lệnh
    /// rollback. Không xoá, không dời những gì đã có trên tờ.
    /// </summary>
    internal sealed partial class RevitWriter
    {
        public VsA6CreatedSchedule VsA6CreateSchedule(VsA6ScheduleRequest request)
        {
            var category = new ElementId(RevitCompat.RequireBuiltIn(request.Category.ScheduleCategory ?? string.Empty));
            if (!ViewSchedule.IsValidCategoryForSchedule(category) || (request.Material && !ViewSchedule.IsValidCategoryForMaterialTakeoff(category)))
            {
                throw new ToolException("This Revit project cannot schedule " + request.Category.Plural + (request.Material ? " as a material takeoff" : string.Empty)
                    + ". Nothing was changed.");
            }

            ViewSchedule schedule = request.Material ? ViewSchedule.CreateMaterialTakeoff(_doc, category) : ViewSchedule.CreateSchedule(_doc, category);
            Nc3Rename(schedule, request.Name);

            ScheduleDefinition definition = schedule.Definition;
            List<KeyValuePair<string, SchedulableField>> available = definition.GetSchedulableFields()
                .Select(f => new KeyValuePair<string, SchedulableField>(f.GetName(_doc), f))
                .ToList();
            var added = new Dictionary<string, ScheduleField>(StringComparer.OrdinalIgnoreCase);
            var names = new List<string>();
            ScheduleField Add(string wanted)
            {
                if (added.TryGetValue(wanted, out ScheduleField? already))
                {
                    return already;
                }

                KeyValuePair<string, SchedulableField> match = available.FirstOrDefault(p => string.Equals(p.Key, wanted, StringComparison.OrdinalIgnoreCase));
                if (match.Value == null)
                {
                    throw new ToolException(Nc3Errors.FieldNotFound(wanted, request.Category, available.Select(p => p.Key)));
                }

                ScheduleField field = definition.AddField(match.Value);
                added[wanted] = field;
                return field;
            }

            foreach (VsA6Column column in request.Columns)
            {
                ScheduleField field = Add(column.Name);
                names.Add(column.Name);
                if (column.Heading != null)
                {
                    field.ColumnHeading = column.Heading;
                }

                if (column.Total)
                {
                    if (!field.CanTotal())
                    {
                        throw new ToolException("columns: \"" + column.Name + "\" cannot be totalled. Nothing was changed.");
                    }

                    field.DisplayType = ScheduleFieldDisplayType.Totals;
                }

                if (column.Unit != null || column.Decimals.HasValue)
                {
                    VsA6Format(field, column);
                }
            }

            foreach (VsA6Filter filter in request.Filters)
            {
                bool shown = added.ContainsKey(filter.Field);
                ScheduleField field = Add(filter.Field);
                if (!shown)
                {
                    field.IsHidden = true;
                }

                // length_mm đổi sang đơn vị chiều dài: dùng cho cột diện tích, thể tích thì lọc sai lặng lẽ.
                if (filter.Length.HasValue && field.GetSpecTypeId() != SpecTypeId.Length)
                {
                    throw new ToolException("filters: \"" + filter.Field + "\" is not a length column, so length_mm cannot filter it. Nothing was changed.");
                }

                try
                {
                    definition.AddFilter(VsA6MakeFilter(field, filter));
                }
                catch (Autodesk.Revit.Exceptions.ApplicationException ex)
                {
                    throw new ToolException("filters: Revit cannot filter \"" + filter.Field + "\" with " + filter.Op + " and that kind of value (" + ex.Message
                        + "). Nothing was changed.", ex);
                }
            }

            foreach (string group in request.GroupBy)
            {
                var sort = new ScheduleSortGroupField(added[group].FieldId) { ShowHeader = request.Subtotals, ShowFooter = request.Subtotals };
                definition.AddSortGroupField(sort);
            }

            definition.IsItemized = request.Itemize;
            definition.ShowGrandTotal = request.GrandTotal;
            definition.ShowGrandTotalCount = request.GrandTotal;
            _doc.Regenerate();

            return new VsA6CreatedSchedule
            {
                Id = RevitCompat.IdValue(schedule.Id),
                Name = schedule.Name,
                Fields = names,
                ElementCount = new FilteredElementCollector(_doc, schedule.Id).WhereElementIsNotElementType().GetElementCount(),
            };
        }

        private void VsA6Format(ScheduleField field, VsA6Column column)
        {
            try
            {
                FormatOptions format = field.GetFormatOptions();
                if (format.UseDefault)
                {
                    format = new FormatOptions(_doc.GetUnits().GetFormatOptions(field.GetSpecTypeId()));
                }

                if (column.Unit != null)
                {
                    format.SetUnitTypeId(RevitUnitConverter.DisplayUnit(column.Unit));
                }

                if (column.Decimals.HasValue)
                {
                    format.Accuracy = Math.Pow(10, -column.Decimals.Value);
                }

                field.SetFormatOptions(format);
            }
            catch (Autodesk.Revit.Exceptions.ApplicationException ex)
            {
                throw new ToolException("columns: Revit cannot show \"" + column.Name + "\" with that unit or number of decimals (" + ex.Message
                    + "). Nothing was changed.", ex);
            }
        }

        private static ScheduleFilter VsA6MakeFilter(ScheduleField field, VsA6Filter filter)
        {
            ScheduleFilterType type = filter.Op switch
            {
                "not_equals" => ScheduleFilterType.NotEqual,
                "contains" => ScheduleFilterType.Contains,
                "begins_with" => ScheduleFilterType.BeginsWith,
                "greater" => ScheduleFilterType.GreaterThan,
                "less" => ScheduleFilterType.LessThan,
                _ => ScheduleFilterType.Equal,
            };
            if (filter.LevelId.HasValue)
            {
                return new ScheduleFilter(field.FieldId, type, RevitCompat.ToId(filter.LevelId.Value));
            }

            return filter.Length.HasValue
                ? new ScheduleFilter(field.FieldId, type, filter.Length.Value)
                : new ScheduleFilter(field.FieldId, type, filter.Text ?? string.Empty);
        }

        public VsA6Placed VsA6PlaceOnSheet(VsA6PlaceRequest request)
        {
            ViewSheet sheet;
            if (request.SheetId.HasValue)
            {
                sheet = _doc.GetElement(RevitCompat.ToId(request.SheetId.Value)) as ViewSheet
                    ?? throw new ToolException("Sheet " + request.Number + " no longer exists. Nothing was changed.");
            }
            else
            {
                sheet = ViewSheet.Create(_doc, request.TitleBlockTypeId.HasValue ? RevitCompat.ToId(request.TitleBlockTypeId.Value) : ElementId.InvalidElementId);
                try
                {
                    sheet.SheetNumber = request.Number;
                    sheet.Name = request.Name ?? sheet.Name;
                }
                catch (Autodesk.Revit.Exceptions.ArgumentException ex)
                {
                    throw new ToolException("Revit rejected sheet number \"" + request.Number + "\" or its name (" + ex.Message + "). Nothing was changed.", ex);
                }
            }

            _doc.Regenerate();
            Element? titleBlock = new FilteredElementCollector(_doc, sheet.Id).OfCategory(BuiltInCategory.OST_TitleBlocks)
                .WhereElementIsNotElementType().FirstElement();
            BoundingBoxXYZ? frame = titleBlock?.get_BoundingBox(sheet);
            var origin = new XY(frame?.Min.X ?? 0, frame?.Min.Y ?? 0);
            double width = frame != null ? frame.Max.X - frame.Min.X : request.DefaultWidth;
            double height = frame != null ? frame.Max.Y - frame.Min.Y : request.DefaultHeight;
            var area = new SheetRect(request.Margin, request.Margin, width - request.Margin - request.ReserveRight, height - request.Margin);

            var occupied = new List<SheetRect>();
            foreach (ElementId id in sheet.GetAllViewports())
            {
                if (_doc.GetElement(id) is Viewport viewport)
                {
                    occupied.Add(SheetRect.Around(VsA6Relative(RevitCompat.ViewportCenter(viewport), origin), RevitCompat.ViewportSize(viewport)));
                }
            }

            foreach (ScheduleSheetInstance instance in new FilteredElementCollector(_doc, sheet.Id).OfClass(typeof(ScheduleSheetInstance)).Cast<ScheduleSheetInstance>())
            {
                if (!instance.IsTitleblockRevisionSchedule && instance.get_BoundingBox(sheet) is BoundingBoxXYZ box)
                {
                    occupied.Add(new SheetRect(box.Min.X - origin.X, box.Min.Y - origin.Y, box.Max.X - origin.X, box.Max.Y - origin.Y));
                }
            }

            var placed = new List<VsA6PlacedItem>();
            var made = new List<Element>();
            foreach (VsA6PlaceItem item in request.Items)
            {
                ElementId viewId = RevitCompat.ToId(item.ViewId);
                if (item.IsSchedule)
                {
                    made.Add(ScheduleSheetInstance.Create(_doc, sheet.Id, viewId, XYZ.Zero));
                }
                else
                {
                    if (!Viewport.CanAddViewToSheet(_doc, sheet.Id, viewId))
                    {
                        throw new ToolException(Nc3Errors.ViewNotPlaceable(item.ViewId, (_doc.GetElement(viewId) as View)?.Name ?? string.Empty, request.Number));
                    }

                    made.Add(Viewport.Create(_doc, sheet.Id, viewId, XYZ.Zero));
                }
            }

            _doc.Regenerate();

            // Hộp đặt theo vị trí cho trước xếp trước, hộp tự xếp né cả chúng.
            var sizes = new List<XY>();
            var centers = new XY?[made.Count];
            for (int i = 0; i < made.Count; i++)
            {
                sizes.Add(VsA6Box(made[i], sheet).Size);
                if (request.Items[i].Center is XY given)
                {
                    centers[i] = given;
                }
            }

            var overlaps = new bool[made.Count];
            for (int i = 0; i < made.Count; i++)
            {
                if (centers[i] is XY given)
                {
                    SheetRect rect = SheetRect.Around(given, sizes[i]);
                    overlaps[i] = !rect.Inside(new SheetRect(0, 0, width, height)) || occupied.Any(o => o.Overlaps(rect, 0));
                    occupied.Add(rect);
                }
            }

            for (int i = 0; i < made.Count; i++)
            {
                if (centers[i] == null)
                {
                    centers[i] = SheetPacking.Find(area, occupied, sizes[i], request.Gap)
                        ?? throw new ToolException("View " + RevitBackend.Id(request.Items[i].ViewId) + " does not fit in the free drawing area of sheet "
                            + request.Number + ". Use a smaller view scale, fewer items or another sheet. Nothing was changed.");
                    occupied.Add(SheetRect.Around(centers[i]!.Value, sizes[i]));
                }
            }

            for (int i = 0; i < made.Count; i++)
            {
                var target = new XY(centers[i]!.Value.X + origin.X, centers[i]!.Value.Y + origin.Y);
                if (made[i] is Viewport viewport)
                {
                    RevitCompat.SetViewportCenter(viewport, target);
                }
                else
                {
                    var instance = (ScheduleSheetInstance)made[i];
                    XY current = VsA6Box(instance, sheet).Center;
                    instance.Point = new XYZ(instance.Point.X + target.X - current.X, instance.Point.Y + target.Y - current.Y, 0);
                }

                placed.Add(new VsA6PlacedItem
                {
                    Id = RevitCompat.IdValue(made[i].Id),
                    ViewId = request.Items[i].ViewId,
                    Center = centers[i]!.Value,
                    Size = sizes[i],
                    Overlaps = overlaps[i],
                });
            }

            var written = new List<KeyValuePair<string, string>>();
            foreach (KeyValuePair<string, string> entry in request.Info)
            {
                written.Add(new KeyValuePair<string, string>(entry.Key, VsA6WriteInfo(sheet, titleBlock, entry.Key, entry.Value)));
            }

            return new VsA6Placed
            {
                SheetId = RevitCompat.IdValue(sheet.Id),
                Number = sheet.SheetNumber,
                Name = sheet.Name,
                Created = !request.SheetId.HasValue,
                Items = placed,
                Info = written,
            };
        }

        private static XY VsA6Relative(XY point, XY origin) => new XY(point.X - origin.X, point.Y - origin.Y);

        private (XY Center, XY Size) VsA6Box(Element made, ViewSheet sheet)
        {
            if (made is Viewport viewport)
            {
                return (RevitCompat.ViewportCenter(viewport), RevitCompat.ViewportSize(viewport));
            }

            BoundingBoxXYZ box = made.get_BoundingBox(sheet)
                ?? throw new ToolException("Revit gives no size for the schedule on the sheet (it may be empty). Nothing was changed.");
            return (new XY((box.Min.X + box.Max.X) / 2, (box.Min.Y + box.Max.Y) / 2), new XY(box.Max.X - box.Min.X, box.Max.Y - box.Min.Y));
        }

        /// <summary>Ghi một ô: tham số của tờ, rồi của khung tên, rồi của thông tin dự án (chỉ tham số sửa được).</summary>
        private string VsA6WriteInfo(ViewSheet sheet, Element? titleBlock, string name, string value)
        {
            var holders = new List<KeyValuePair<string, Element?>>
            {
                new KeyValuePair<string, Element?>("sheet", sheet),
                new KeyValuePair<string, Element?>("title_block", titleBlock),
                new KeyValuePair<string, Element?>("project_info", _doc.ProjectInformation),
            };
            foreach (KeyValuePair<string, Element?> holder in holders)
            {
                Parameter? parameter = holder.Value?.Parameters.Cast<Parameter>()
                    .FirstOrDefault(p => !p.IsReadOnly && p.Definition != null && string.Equals(p.Definition.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));
                if (parameter == null)
                {
                    continue;
                }

                bool set = parameter.StorageType == StorageType.String ? parameter.Set(value) : parameter.SetValueString(value);
                if (!set)
                {
                    throw new ToolException("Revit refused the value of \"" + name + "\" on the " + holder.Key + ". Nothing was changed.");
                }

                return holder.Key;
            }

            string available = string.Join(", ", holders.Where(h => h.Value != null).SelectMany(h => h.Value!.Parameters.Cast<Parameter>())
                .Where(p => !p.IsReadOnly && p.Definition != null && p.StorageType == StorageType.String)
                .Select(p => "\"" + p.Definition.Name + "\"").Distinct().OrderBy(n => n, StringComparer.OrdinalIgnoreCase).Take(ToolLimits.MaxNamesInBulkError));
            throw new ToolException("info: no writable parameter \"" + name + "\" on the sheet, its title block or project information. Writable: " + available
                + ". Nothing was changed.");
        }
    }
}
