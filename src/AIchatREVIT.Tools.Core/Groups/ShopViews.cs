using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Vẽ shop A5: phần chung của các lệnh bản vẽ: tra view (<c>view</c> / <c>view_id</c> / đang mở), hệ toạ độ của view và kiểm
    /// mẫu view đang khoá phần nào. Toạ độ: mặt bằng, bản vẽ phụ, sheet là [x, y] mm; mặt cắt, mặt đứng là [dọc theo phương phải
    /// của view, cao độ z] mm.
    /// </summary>
    internal static class ShopViews
    {
        public const string PointHelp = "[x, y] mm in plans and sheets; in sections and elevations [distance along the view's right axis, height z] mm.";

        public static ObjectSchema WithView(ObjectSchema schema) => schema
            .Optional("view", Schema.Name("View name (list_views). Default: active view."))
            .Optional("view_id", Schema.ElementId("View id, instead of view."));

        public static Nc3ViewInfo Resolve(ToolContext context, JsonValue args, params Nc3ViewKind[] allowed)
        {
            IReadOnlyList<Nc3ViewInfo> views = context.Backend.GetNc3Views();
            Nc3ViewInfo view;
            if (Args.Has(args, "view_id"))
            {
                long id = args["view_id"].AsInt64!.Value;
                view = ViewLookup.WithId(views, id)
                    ?? throw new ToolException("view_id: no view has id " + id.ToString(CultureInfo.InvariantCulture) + " (view templates are not views). Call list_views. Nothing was changed.");
            }
            else if (Args.Has(args, "view"))
            {
                view = ByName(views, Args.Str(args, "view")!, "view", allowed);
            }
            else
            {
                view = ViewLookup.Active(views)
                    ?? throw new ToolException("No view is open in Revit. Give view or view_id (call list_views). Nothing was changed.");
            }

            Check(view, "view", allowed);
            return view;
        }

        public static Nc3ViewInfo ByName(IReadOnlyList<Nc3ViewInfo> views, string name, string path, params Nc3ViewKind[] allowed)
        {
            List<Nc3ViewInfo> named = ViewLookup.Named(views, name);
            if (named.Count == 0)
            {
                IEnumerable<string> names = views.Where(v => allowed.Length == 0 || allowed.Contains(v.Kind)).Select(v => v.Name);
                throw new ToolException(path + ": " + ToolErrors.NotFound("view", name, names) + " Call list_views. Nothing was changed.");
            }

            List<Nc3ViewInfo> fitting = allowed.Length == 0 ? named : named.Where(v => allowed.Contains(v.Kind)).ToList();
            if (fitting.Count > 1)
            {
                throw new ToolException(path + ": several views are named \"" + name + "\": "
                    + string.Join(", ", fitting.Select(v => v.Id.ToString(CultureInfo.InvariantCulture) + " (" + ViewTools.KindName(v.Kind) + ")"))
                    + ". Give view_id instead. Nothing was changed.");
            }

            return fitting.Count == 1 ? fitting[0] : named[0];
        }

        public static void Check(Nc3ViewInfo view, string path, Nc3ViewKind[] allowed)
        {
            if (allowed.Length > 0 && !allowed.Contains(view.Kind))
            {
                throw new ToolException(path + ": \"" + view.Name + "\" is a " + ViewTools.KindName(view.Kind) + " view. This command works on: "
                    + string.Join(", ", allowed.Select(ViewTools.KindName)) + " (list_views kind=...). Nothing was changed.");
            }
        }

        public static readonly Nc3ViewKind[] Plans =
        {
            Nc3ViewKind.FloorPlan, Nc3ViewKind.CeilingPlan, Nc3ViewKind.StructuralPlan, Nc3ViewKind.AreaPlan,
        };

        public static readonly Nc3ViewKind[] Vertical = { Nc3ViewKind.Section, Nc3ViewKind.Elevation, Nc3ViewKind.Detail };

        /// <summary>View cha của callout: loại Detail không đặt được trên mặt bằng trần; mặt bằng diện tích không có callout.</summary>
        public static readonly Nc3ViewKind[] CalloutParents =
        {
            Nc3ViewKind.FloorPlan, Nc3ViewKind.StructuralPlan, Nc3ViewKind.Section, Nc3ViewKind.Elevation, Nc3ViewKind.Detail,
        };

        public static Nc3ViewKind[] PlanOrVertical => Plans.Concat(Vertical).ToArray();

        /// <summary>Mọi loại view có hình (không phải bảng thống kê, sheet, khác).</summary>
        public static Nc3ViewKind[] Graphical => PlanOrVertical.Concat(new[] { Nc3ViewKind.ThreeD, Nc3ViewKind.Drafting, Nc3ViewKind.Legend }).ToArray();

        /// <summary>View nhìn từ trên xuống (mặt bằng, sheet, bản vẽ phụ, callout của mặt bằng).</summary>
        public static bool IsFlat(VsA5Frame frame) => Math.Abs(frame.Direction.Z) > 0.5;

        /// <summary>Toạ độ view (mm) thành toạ độ dự án (đơn vị nội bộ).</summary>
        public static Vec3 ToModel(ToolContext context, VsA5Frame frame, XY mm) => ToModelInternal(frame, context.Units.Mm(mm.X), context.Units.Mm(mm.Y));

        /// <summary>Như <see cref="ToModel"/> với toạ độ view đã là đơn vị nội bộ.</summary>
        public static Vec3 ToModelInternal(VsA5Frame frame, double u, double v)
        {
            if (IsFlat(frame))
            {
                return new Vec3(u, v, frame.PlanZ);
            }

            double depth = frame.Origin.Dot(frame.Direction);
            return (frame.Right * u) + (frame.Direction * depth) + new Vec3(0, 0, v);
        }

        /// <summary>Phần mẫu view đang khoá thì lỗi, nói rõ mẫu nào và cách xử lý.</summary>
        public static void CheckUnlocked(VsA5Frame frame, string viewName, VsA5Locked wanted, string what)
        {
            if ((frame.Locked & wanted) != 0)
            {
                throw new ToolException("View \"" + viewName + "\" uses view template \"" + frame.TemplateName + "\", which locks its " + what
                    + ". Change the template (manage_view_templates action=update), or remove it from the view (set_view_settings template=\"none\"). Nothing was changed.");
            }
        }

        public static JsonValue ViewRef(Nc3ViewInfo view) => JsonValue.NewObject()
            .Add("id", view.Id)
            .Add("name", view.Name)
            .Add("kind", ViewTools.KindName(view.Kind));
    }
}
