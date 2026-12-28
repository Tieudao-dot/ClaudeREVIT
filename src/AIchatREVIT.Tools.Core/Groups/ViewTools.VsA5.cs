using System;
using System.Collections.Generic;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Vẽ shop A5: phần nâng của <c>create_views</c>: mặt bằng trần, mặt đứng, chi tiết phóng to (callout), tỷ lệ và mẫu view khi tạo.
    /// </summary>
    internal static partial class ViewTools
    {
        private static readonly string[] FacingNames = { "north", "south", "east", "west" };

        private static void Require(bool ok, string path, string message)
        {
            if (!ok)
            {
                throw new ToolException("Invalid arguments: " + path + ": " + message + ". Nothing was changed.");
            }
        }

        private static VsA5Template FindCreateTemplate(ToolContext context, ViewItem item)
        {
            IReadOnlyList<VsA5Template> templates = context.Backend.VsA5Templates();
            List<VsA5Template> named = templates.Where(t => string.Equals(t.Name, item.Template, StringComparison.OrdinalIgnoreCase)).ToList();
            if (named.Count != 1)
            {
                throw new ToolException(item.Path + ".template: " + ToolErrors.NotFound("view template", item.Template!, templates.Select(t => t.Name)) + " Nothing was changed.");
            }

            return named[0];
        }

        private static ViewPlanItem ResolveOther(ToolContext context, ViewItem item, IReadOnlyList<Nc3ViewInfo> existing)
        {
            VsA5StyleKind styleKind = item.Kind == Nc3ViewKind.CeilingPlan ? VsA5StyleKind.CeilingPlanView
                : item.Kind == Nc3ViewKind.Elevation ? VsA5StyleKind.ElevationView : VsA5StyleKind.DetailView;
            VsA5Named type = ShopAnnotateTools.Style(context, styleKind, item.ViewType, item.Path + ".view_type", "view type")!;
            var plan = new ViewPlanItem(item, new TypeInfo(type.Id, TypeKind.FloorPlanView, string.Empty, type.Name, string.Empty)) { TypeName = type.Name };
            if (item.Kind == Nc3ViewKind.CeilingPlan)
            {
                plan.Level = context.FindLevel(item.Level!, item.Path + ".level");
            }
            else if (item.Kind == Nc3ViewKind.Elevation)
            {
                plan.Marker = DrawTools.ToInternal(context, item.Start!.Value);
                List<Nc3ViewInfo> plans = existing.Where(v => v.Kind == Nc3ViewKind.FloorPlan && v.LevelId.HasValue).ToList();
                LevelInfo? lowest = context.Levels.FirstOrDefault(l => plans.Any(v => v.LevelId == l.Id));
                Nc3ViewInfo? host = lowest == null ? null : plans.FirstOrDefault(v => v.LevelId == lowest.Id);
                plan.PlanViewId = host?.Id
                    ?? throw new ToolException(item.Path + ": an elevation marker needs a floor plan in the project. Create a floor_plan first. Nothing was changed.");
            }
            else
            {
                Nc3ViewInfo parent = ShopViews.ByName(existing, item.Parent!, item.Path + ".view", ShopViews.CalloutParents);
                ShopViews.Check(parent, item.Path + ".view", ShopViews.CalloutParents);
                VsA5Frame frame = context.Backend.VsA5ViewFrame(parent.Id);
                XY a = item.Start!.Value;
                XY b = item.End!.Value;
                if (Math.Abs(a.X - b.X) < ToolLimits.MinSegmentMm || Math.Abs(a.Y - b.Y) < ToolLimits.MinSegmentMm)
                {
                    throw new ToolException("Invalid arguments: " + item.Path + ": start and end must be opposite corners of a rectangle. Nothing was changed.");
                }

                plan.PlanViewId = parent.Id;
                plan.First = ShopViews.ToModel(context, frame, a);
                plan.Second = ShopViews.ToModel(context, frame, b);
            }

            return plan;
        }

        private static Nc3CreatedView CreateOther(IRevitWriter writer, ViewPlanItem plan)
        {
            switch (plan.Item.Kind)
            {
                case Nc3ViewKind.CeilingPlan:
                    return writer.VsA5CreateCeilingPlan(plan.Type.Id, plan.Level!.Id, plan.Item.Name);
                case Nc3ViewKind.Elevation:
                {
                    XY facing = plan.Item.Facing == "north" ? new XY(0, 1) : plan.Item.Facing == "south" ? new XY(0, -1)
                        : plan.Item.Facing == "east" ? new XY(1, 0) : new XY(-1, 0);
                    return writer.VsA5CreateElevation(plan.Type.Id, plan.PlanViewId!.Value, plan.Marker, facing,
                        plan.Item.Scale ?? ToolDefaults.ElevationScale, plan.Item.Name);
                }

                default:
                    return writer.VsA5CreateCallout(plan.PlanViewId!.Value, plan.Type.Id, plan.First, plan.Second, plan.Item.Name);
            }
        }

        private static void ApplySettings(IRevitWriter writer, ViewPlanItem plan, Nc3CreatedView created)
        {
            if (plan.Item.Scale == null && plan.Template == null)
            {
                return;
            }

            writer.VsA5SetView(new VsA5ViewChange { ViewId = created.Id, Scale = plan.Item.Scale, TemplateId = plan.Template?.Id });
            if (plan.Item.Scale.HasValue)
            {
                created.Scale = plan.Item.Scale;
            }
        }
    }
}
