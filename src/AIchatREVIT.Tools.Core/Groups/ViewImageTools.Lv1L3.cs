using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt LV1, luồng L3 "Nhìn 3D" (11/12/2026): <c>get_view_image</c> với <c>angles</c> chụp nhiều góc 3D của cả mô hình trong MỘT
    /// lệnh. Luật ảnh giữ nguyên (<see cref="ViewImagePolicy"/>, <see cref="IImageConsent"/> không đổi): vẫn hỏi người dùng trước (một
    /// lần cho cả lệnh), vẫn tối đa <see cref="ToolLimits.MaxImagesPerTurn"/> ảnh một lượt, mỗi góc đếm một ảnh; lệnh xin nhiều góc hơn
    /// số ảnh còn lại thì báo lỗi trước khi hỏi. Mỗi góc dựng một view 3D tạm trong Transaction tạm luôn huỷ
    /// (<see cref="IRevitBackend.ExportLv1L3Angle"/>), nên không để lại view và không có bước Ctrl+Z.
    /// </summary>
    internal static partial class ViewImageTools
    {
        private sealed class AnglesPlan
        {
            public List<View3DAngle> Angles = new List<View3DAngle>();
            public string? Level;
            public List<Lv1L3Category> Hide = new List<Lv1L3Category>();
            public int Size;
        }

        private static AnglesPlan ParseAngles(JsonValue args)
        {
            foreach (string key in new[] { "view", "view_id", "kind" })
            {
                if (Args.Has(args, key))
                {
                    throw new ToolException("Invalid arguments: " + key + " cannot be combined with angles (angles takes pictures of the whole model from the chosen angles). Nothing was sent.");
                }
            }

            return new AnglesPlan
            {
                Angles = args["angles"].Items.Select(a => View3DAngles.Parse(a.AsString ?? string.Empty)).Distinct().ToList(),
                Level = Args.Str(args, "level"),
                Hide = View3DTools.ReadCategories(args["hide"]),
                Size = Args.Int(args, "max_size_px", ToolLimits.ViewImageDefaultPx),
            };
        }

        /// <summary><c>level</c> và <c>hide</c> chỉ dùng cùng <c>angles</c>.</summary>
        private static void AnglesOnlyCheck(JsonValue args)
        {
            foreach (string key in new[] { "level", "hide" })
            {
                if (Args.Has(args, key))
                {
                    throw new ToolException("Invalid arguments: " + key + " is only used together with angles. Nothing was sent.");
                }
            }
        }

        private static JsonValue RunAngles(ToolContext context, AnglesPlan plan, int size)
        {
            // Tài liệu chỉ đọc (hay đang có Transaction khác): mỗi góc cần Transaction tạm, nên báo lỗi TRƯỚC khi hỏi người dùng.
            string? documentProblem = context.Backend.DocumentProblem(true);
            if (documentProblem != null)
            {
                throw new ToolException(documentProblem + " Pictures from several angles need a temporary view, so they cannot be taken now. Nothing was sent.");
            }

            string label = "3D: " + string.Join(", ", plan.Angles.Select(View3DAngles.NameOf));
            ViewImagePolicy? policy = ToolCallExtras.Images(context);
            int left = policy == null ? ToolLimits.MaxImagesPerTurn : ToolLimits.MaxImagesPerTurn - policy.ImagesThisTurn;
            if (left > 0 && plan.Angles.Count > left)
            {
                throw new ToolException("angles: " + Num(plan.Angles.Count) + " angles were asked for but only " + Num(left) + " picture(s) are left this chat turn (at most "
                    + Num(ToolLimits.MaxImagesPerTurn) + " per turn). Call get_view_image again with at most " + Num(left) + " angle(s). Nothing was sent.");
            }

            // Việc dựng kế hoạch chạy trước khi hỏi: lỗi (mô hình trống, tầng sai…) không làm người dùng phải trả lời một câu hỏi vô ích.
            ViewBox3 model = View3DTools.ModelBox(context, "angles");
            ViewBox3? section = plan.Level != null
                ? View3DTools.LevelsBox(context, new[] { plan.Level }, ToolDefaults.SectionMarginMm, "level")
                : null;
            long typeId = context.FindType(TypeKind.View3D, null, "angles", "Use list_types kind=view_3d.").Id;
            var shots = plan.Angles.Select(a => new Lv1L3AngleShot(View3DAngles.NameOf(a), View3DAngles.FromAngle(a, section ?? model), typeId)
            {
                SectionBox = section,
                Hide = plan.Hide,
            }).ToList();

            ImageDecision decision = policy == null ? ImageDecision.CannotAsk : policy.Decide(new ImageConsentRequest(label, size, plan.Angles.Count));
            if (decision != ImageDecision.Allowed)
            {
                throw new SafetyRefusalException(Refusal(decision, label),
                    declinedByUser: decision == ImageDecision.Declined || decision == ImageDecision.TurnedOffNow,
                    cardNotAsked: decision == ImageDecision.NotAsked || decision == ImageDecision.NotAskedAgain);
            }

            var images = new List<ToolImage>();
            JsonValue pictures = JsonValue.NewArray();
            string? stopped = null;
            foreach (Lv1L3AngleShot shot in shots)
            {
                try
                {
                    Lv1L3AngleShot current = shot;
                    ToolImage image = Capture(context, policy!.TempDirectory, "3D " + shot.AngleName, size, folder => context.Backend.ExportLv1L3Angle(current, size, folder));
                    policy.CountImage();
                    images.Add(image);
                    pictures.Append(JsonValue.NewObject()
                        .Add("angle", shot.AngleName)
                        .Add("width", image.Width)
                        .Add("height", image.Height)
                        .Add("kb", Math.Max(1, (image.Data.Length + 512) / 1024)));
                }
                catch (ToolException ex) when (images.Count > 0)
                {
                    // Đã có ảnh trước đó (đã đếm vào lượt): giữ chúng và báo góc hỏng, không bỏ phí.
                    stopped = "Stopped at angle " + shot.AngleName + ": " + ex.Message;
                    break;
                }
            }

            ToolCallExtras.AttachImages(context, images);
            JsonValue result = JsonValue.NewObject()
                .Add("views", label)
                .Add("pictures", pictures)
                .Add("pictures_left_this_turn", Math.Max(0, ToolLimits.MaxImagesPerTurn - policy!.ImagesThisTurn));
            if (section != null)
            {
                result.Add("level", plan.Level);
            }

            if (plan.Hide.Count > 0)
            {
                result.Add("hidden", JsonValue.ArrayOf(plan.Hide.Select(Lv1L3Categories.NameOf)));
            }

            if (stopped != null)
            {
                result.Add("stopped", stopped);
            }

            return result.Add("note", "The pictures follow as images, in the order listed. They show temporary 3D views (removed again); the model and the user's views are unchanged.");
        }

        private static string Num(int value) => value.ToString(CultureInfo.InvariantCulture);
    }
}
