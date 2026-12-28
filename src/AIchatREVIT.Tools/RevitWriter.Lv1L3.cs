using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt LV1, luồng L3 "Nhìn 3D": tạo / chỉnh view 3D (<see cref="SetLv1L3View3D"/>) và chụp một góc 3D tạm
    /// (<see cref="ExportLv1L3AngleImage"/>, chỉ chạy trong Transaction tạm luôn huỷ của <see cref="RevitBackend"/>). Các hàm Revit API
    /// dùng ở đây (<c>View3D.CreateIsometric / CreatePerspective / SetOrientation / SetSectionBox</c>, <c>View.SetCategoryHidden</c>,
    /// <c>View.DisplayStyle</c>) có cùng chữ ký ở cả bốn đời 2024 – 2027 (kiểm RevitAPI.xml của gói Nice3point, 11/12/2026), nên không
    /// cần <c>RevitCompat.Lv1L3.cs</c>. Số đo vào là đơn vị nội bộ.
    /// </summary>
    internal sealed partial class RevitWriter
    {
        public Lv1L3ViewResult SetLv1L3View3D(Lv1L3ViewSetup setup)
        {
            View3D view;
            bool created = false;
            if (setup.ViewId.HasValue)
            {
                view = _doc.GetElement(RevitCompat.ToId(setup.ViewId.Value)) as View3D
                    ?? throw new ToolException("View " + RevitBackend.Id(setup.ViewId.Value) + " is not a 3D view any more. Call list_views kind=3d. Nothing was changed.");
                if (view.IsLocked)
                {
                    throw new ToolException("The 3D view \"" + view.Name + "\" is locked in Revit, so its camera and section box cannot be changed. "
                        + "Use create:true to make a new 3D view instead. Nothing was changed.");
                }
            }
            else
            {
                ElementId typeId = RevitCompat.ToId(setup.NewViewTypeId);
                view = setup.Perspective ? View3D.CreatePerspective(_doc, typeId) : View3D.CreateIsometric(_doc, typeId);
                created = true;
                Nc3Rename(view, setup.NewName);
            }

            ApplyLv1L3Camera(view, setup.Orientation);
            ApplyLv1L3SectionBox(view, setup.SectionBox, setup.SectionBoxOff);
            var skipped = new List<string>();
            List<Lv1L3Category> hidden = SetLv1L3Hidden(view, setup.Hide, true, skipped);
            List<Lv1L3Category> shown = SetLv1L3Hidden(view, setup.Unhide, false, skipped);
            Lv1L3Style? style = null;
            if (setup.Style.HasValue)
            {
                view.DisplayStyle = Lv1L3DisplayStyle(setup.Style.Value);
                style = setup.Style;
            }

            var result = new Lv1L3ViewResult
            {
                Id = RevitCompat.IdValue(view.Id),
                Name = view.Name,
                Created = created,
                IsPerspective = view.IsPerspective,
                Hidden = hidden,
                Unhidden = shown,
                Skipped = skipped,
                Style = style,
            };

            if (view.IsSectionBoxActive)
            {
                result.SectionBoxActive = true;
                result.SectionBox = Lv1L3WorldBox(view.GetSectionBox());
            }

            try
            {
                XYZ eye = view.GetOrientation().EyePosition;
                result.Eye = new Vec3(eye.X, eye.Y, eye.Z);
            }
            catch (Autodesk.Revit.Exceptions.ApplicationException)
            {
                // Không đọc lại được máy ảnh: lớp lệnh dùng mắt đã đặt.
            }

            return result;
        }

        /// <summary>
        /// Dựng view 3D tạm, đặt máy ảnh / hộp cắt / ẩn nhóm rồi xuất PNG vào <paramref name="folder"/>. CHỈ gọi trong Transaction tạm
        /// luôn huỷ (<see cref="RevitBackend.ExportLv1L3Angle"/>): view tạm biến mất cùng Transaction. Chưa xác minh trên Revit thật:
        /// <c>Document.ExportImage</c> khi Transaction còn mở và view chưa commit; lỗi thì báo kèm cách dùng set_view_3d create:true
        /// rồi get_view_image view=… (view đã commit).
        /// </summary>
        public void ExportLv1L3AngleImage(Lv1L3AngleShot shot, int pixelSize, string folder)
        {
            View3D view = View3D.CreateIsometric(_doc, RevitCompat.ToId(shot.ViewTypeId));
            ApplyLv1L3Camera(view, shot.Orientation);
            ApplyLv1L3SectionBox(view, shot.SectionBox, false);
            var skipped = new List<string>();
            SetLv1L3Hidden(view, shot.Hide, true, skipped);
            _doc.Regenerate();
            try
            {
                var options = new ImageExportOptions
                {
                    ExportRange = ExportRange.SetOfViews,
                    ZoomType = ZoomFitType.FitToPage,
                    PixelSize = pixelSize,
                    FitDirection = FitDirectionType.Horizontal,
                    HLRandWFViewsFileType = ImageFileType.PNG,
                    ShadowViewsFileType = ImageFileType.PNG,
                    FilePath = System.IO.Path.Combine(folder, "angle"),
                };
                options.SetViewsAndSheets(new List<ElementId> { view.Id });
                _doc.ExportImage(options);
            }
            catch (Autodesk.Revit.Exceptions.ApplicationException ex)
            {
                throw new ToolException("Revit could not take the 3D picture (" + shot.AngleName + "): " + ex.Message
                    + " Make a 3D view with set_view_3d create:true and look at it with get_view_image view=<name> instead.", ex);
            }
        }

        private static void ApplyLv1L3Camera(View3D view, View3DOrientation? orientation)
        {
            if (orientation == null)
            {
                return;
            }

            try
            {
                view.SetOrientation(new ViewOrientation3D(Lv1L3Xyz(orientation.Eye), Lv1L3Xyz(orientation.Up), Lv1L3Xyz(orientation.Forward)));
            }
            catch (Autodesk.Revit.Exceptions.ApplicationException ex)
            {
                throw new ToolException("Revit rejected the camera of 3D view \"" + view.Name + "\" (" + ex.Message + "). Nothing was changed.", ex);
            }
        }

        private static void ApplyLv1L3SectionBox(View3D view, ViewBox3? box, bool off)
        {
            try
            {
                if (box != null)
                {
                    view.SetSectionBox(new BoundingBoxXYZ { Min = Lv1L3Xyz(box.Min), Max = Lv1L3Xyz(box.Max) });
                    view.IsSectionBoxActive = true;
                }
                else if (off)
                {
                    view.IsSectionBoxActive = false;
                }
            }
            catch (Autodesk.Revit.Exceptions.ApplicationException ex)
            {
                throw new ToolException("Revit rejected the section box of 3D view \"" + view.Name + "\" (" + ex.Message + "). Nothing was changed.", ex);
            }
        }

        /// <summary>Ẩn (hoặc hiện lại) nhóm phần tử trong view; nhóm không ẩn được (view mẫu khoá, nhóm không có trong dự án) ghi vào <paramref name="skipped"/>.</summary>
        private List<Lv1L3Category> SetLv1L3Hidden(View view, IReadOnlyList<Lv1L3Category> categories, bool hide, List<string> skipped)
        {
            var done = new List<Lv1L3Category>();
            foreach (Lv1L3Category category in categories)
            {
                bool any = false;
                foreach (BuiltInCategory builtIn in Lv1L3BuiltIn(category))
                {
                    try
                    {
                        Category? found = _doc.Settings.Categories.get_Item(builtIn);
                        if (found == null)
                        {
                            continue;
                        }

                        if (!view.CanCategoryBeHidden(found.Id))
                        {
                            skipped.Add(Lv1L3Categories.NameOf(category) + ": cannot be " + (hide ? "hidden" : "shown") + " in this view (a view template or the category itself does not allow it).");
                            any = false;
                            break;
                        }

                        view.SetCategoryHidden(found.Id, hide);
                        any = true;
                    }
                    catch (Autodesk.Revit.Exceptions.ApplicationException ex)
                    {
                        skipped.Add(Lv1L3Categories.NameOf(category) + ": Revit refused (" + ex.Message + ").");
                        any = false;
                        break;
                    }
                }

                if (any)
                {
                    done.Add(category);
                }
            }

            return done;
        }

        private static IEnumerable<BuiltInCategory> Lv1L3BuiltIn(Lv1L3Category category)
        {
            switch (category)
            {
                case Lv1L3Category.Roofs: return new[] { BuiltInCategory.OST_Roofs };
                case Lv1L3Category.Ceilings: return new[] { BuiltInCategory.OST_Ceilings };
                case Lv1L3Category.Floors: return new[] { BuiltInCategory.OST_Floors };
                case Lv1L3Category.Walls: return new[] { BuiltInCategory.OST_Walls };
                case Lv1L3Category.Doors: return new[] { BuiltInCategory.OST_Doors };
                case Lv1L3Category.Windows: return new[] { BuiltInCategory.OST_Windows };
                case Lv1L3Category.Columns: return new[] { BuiltInCategory.OST_Columns, BuiltInCategory.OST_StructuralColumns };
                case Lv1L3Category.Beams: return new[] { BuiltInCategory.OST_StructuralFraming };
                case Lv1L3Category.Stairs: return new[] { BuiltInCategory.OST_Stairs };
                case Lv1L3Category.Railings: return new[] { BuiltInCategory.OST_StairsRailing };
                case Lv1L3Category.Furniture: return new[] { BuiltInCategory.OST_Furniture };
                case Lv1L3Category.Rooms: return new[] { BuiltInCategory.OST_Rooms };
                case Lv1L3Category.Grids: return new[] { BuiltInCategory.OST_Grids };
                default: return new[] { BuiltInCategory.OST_Levels };
            }
        }

        private static DisplayStyle Lv1L3DisplayStyle(Lv1L3Style style)
        {
            switch (style)
            {
                case Lv1L3Style.Wireframe: return DisplayStyle.Wireframe;
                case Lv1L3Style.HiddenLine: return DisplayStyle.HLR;
                case Lv1L3Style.Shaded: return DisplayStyle.Shading;
                case Lv1L3Style.ShadedEdges: return DisplayStyle.ShadingWithEdges;
                default: return DisplayStyle.Realistic;
            }
        }

        private static XYZ Lv1L3Xyz(Vec3 v) => new XYZ(v.X, v.Y, v.Z);

        /// <summary>Hộp cắt đọc từ view, đổi sang toạ độ dự án (hộp có thể mang phép biến đổi nếu người dùng đã xoay nó).</summary>
        private static ViewBox3 Lv1L3WorldBox(BoundingBoxXYZ box)
        {
            XYZ a = box.Transform.OfPoint(box.Min);
            XYZ b = box.Transform.OfPoint(box.Max);
            return new ViewBox3(new Vec3(a.X, a.Y, a.Z), new Vec3(b.X, b.Y, b.Z));
        }
    }
}
