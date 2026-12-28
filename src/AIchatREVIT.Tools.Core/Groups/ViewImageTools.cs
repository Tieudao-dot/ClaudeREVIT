using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp N6 (09/12/2026): Claude xem ảnh chụp một view (<c>get_view_image</c>). Đăng ký ở <see cref="ToolGroups"/>
    /// (<c>// nc6</c>). Lệnh đọc (không qua cổng an toàn, không mở Transaction) nhưng gửi ảnh ra ngoài máy (tới Anthropic qua
    /// Claude Code), nên trước khi chụp phải được người dùng cho phép (<see cref="ViewImagePolicy"/>: hộp hỏi mặc định "Không",
    /// không hỏi được là Không, công tắc tắt hẳn, tối đa <see cref="ToolLimits.MaxImagesPerTurn"/> ảnh một lượt chat).
    /// <para>
    /// File PNG tạm nằm trong một thư mục con mới của <c>%LocalAppData%\AIchatREVIT\tmp\</c> cho mỗi lần chụp và bị xoá ngay
    /// sau khi đọc vào bộ nhớ, kể cả khi lỗi; thư mục con sót lại (Revit sập giữa chừng) bị xoá ở lần chụp sau. Nhật ký lệnh chỉ
    /// ghi "ảnh PNG W×H, N KB". View chọn theo hợp đồng <c>list_views</c> của đợt N3 (tên, id; không đổi hợp đồng đó).
    /// </para>
    /// </summary>
    internal static partial class ViewImageTools
    {
        public const string GetViewImage = "get_view_image";

        /// <summary>Tiền tố thư mục con của mỗi lần chụp trong thư mục tạm.</summary>
        public const string CaptureFolderPrefix = "view-";

        public const string PngMimeType = "image/png";

        public static readonly IToolGroup Group = new ToolGroup(
            "nc6-view-image",
            new ToolEntry(GetViewImage, "Xem ảnh chụp view", CreateGetViewImage));

        private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        private static ToolSpec CreateGetViewImage()
        {
            ObjectSchema schema = new ObjectSchema()
                .Optional("view", Schema.Name("View name as listed by list_views. Omit view and view_id for the view open in Revit."))
                .Optional("kind", new StringSchema("Only views of this kind when matching view by name (a floor plan and a ceiling plan may share a name).",
                    allowed: ViewTools.KindNames.Select(k => k.Key).ToArray()))
                .Optional("view_id", Schema.ElementId("View id from list_views."))
                .Optional("max_size_px", new NumberSchema("Longest side of the picture in pixels.", ToolLimits.ViewImageMinPx, ToolLimits.ViewImageMaxPx,
                    integer: true, defaultValue: ToolLimits.ViewImageDefaultPx))
                .Optional("angles", new ArraySchema("Instead of view: one 3D picture of the whole model per angle (iso_ne, iso_se, iso_sw, iso_nw, top, front, back, left, right); "
                    + "each counts as one picture of the turn. Temporary views are made and removed.",
                    new StringSchema(null, allowed: View3DAngles.Names.ToArray()), 1, ToolLimits.MaxAnglesPerImageCall))
                .Optional("level", Schema.Name("angles only: show only this level's storey (section box)."))
                .Optional("hide", View3DTools.CategoriesSchema("angles only: hide these groups (roofs, ceilings… to look inside)."));

            return new ToolSpec(
                GetViewImage,
                "Look at a PNG picture of a view, sheet or 3D view, e.g. to check that walls close or a layout looks right. The user must allow "
                + "it in Revit first because the picture is sent to Anthropic; if they decline, do not ask again this turn and work from model "
                + "data. At most " + ToolLimits.MaxImagesPerTurn.ToString(CultureInfo.InvariantCulture) + " pictures per chat turn. Read-only. "
                + "angles takes up to " + ToolLimits.MaxAnglesPerImageCall.ToString(CultureInfo.InvariantCulture) + " 3D angles at once.",
                schema,
                writes: false,
                destructive: false,
                prepare: args =>
                {
                    Args.NotBoth(args, "view", "view_id");
                    if (Args.Has(args, "angles"))
                    {
                        AnglesPlan angles = ParseAngles(args);
                        int anglesSize = Args.Int(args, "max_size_px", ToolLimits.ViewImageDefaultPx);
                        return context => RunAngles(context, angles, anglesSize);
                    }

                    AnglesOnlyCheck(args);
                    string? name = Args.Str(args, "view");
                    long? id = args["view_id"].AsInt64;
                    string? kindName = Args.Str(args, "kind");
                    Nc3ViewKind? kind = kindName != null ? ViewTools.ParseKind(kindName) : (Nc3ViewKind?)null;
                    int size = Args.Int(args, "max_size_px", ToolLimits.ViewImageDefaultPx);
                    return context => Run(context, name, kind, id, size);
                });
        }

        private static JsonValue Run(ToolContext context, string? name, Nc3ViewKind? kind, long? id, int size)
        {
            Nc3ViewInfo view = FindView(context, name, kind, id);
            ViewImagePolicy? policy = ToolCallExtras.Images(context);
            ImageDecision decision = policy == null ? ImageDecision.CannotAsk : policy.Decide(new ImageConsentRequest(view.Name, size));
            if (decision != ImageDecision.Allowed)
            {
                throw new SafetyRefusalException(Refusal(decision, view.Name),
                    declinedByUser: decision == ImageDecision.Declined || decision == ImageDecision.TurnedOffNow,
                    cardNotAsked: decision == ImageDecision.NotAsked || decision == ImageDecision.NotAskedAgain);
            }

            ToolImage image = Capture(context, policy!.TempDirectory, view, size);
            policy.CountImage();
            ToolCallExtras.AttachImage(context, image);

            JsonValue result = JsonValue.NewObject()
                .Add("view", view.Name)
                .Add("view_id", view.Id)
                .Add("kind", ViewTools.KindName(view.Kind));
            if (view.Scale.HasValue)
            {
                result.Add("scale", view.Scale.Value);
            }

            return result
                .Add("image", JsonValue.NewObject()
                    .Add("format", "png")
                    .Add("width", image.Width)
                    .Add("height", image.Height)
                    .Add("kb", Math.Max(1, (image.Data.Length + 512) / 1024)))
                .Add("pictures_left_this_turn", Math.Max(0, ToolLimits.MaxImagesPerTurn - policy.ImagesThisTurn))
                .Add("note", "The picture follows as an image. It shows the view as Revit draws it (crop region, visibility, scale).");
        }

        /// <summary>Câu gửi Claude khi không được chụp (tiếng Anh, có cách làm tiếp).</summary>
        public static string Refusal(ImageDecision decision, string viewName)
        {
            string view = "view \"" + viewName + "\"";
            switch (decision)
            {
                case ImageDecision.NotAsked:
                    return CardMissTexts.MayRetryOnce;
                case ImageDecision.NotAskedAgain:
                    return CardMissTexts.DoNotRetry;
                case ImageDecision.Declined:
                    return "The user chose not to let you see a picture of " + view + " (pictures are sent to Anthropic). Nothing was sent. "
                        + "Do not ask for a picture again in this turn; work from model data (list_elements, get_selection, list_views) or ask "
                        + "the user to describe what they see.";
                case ImageDecision.TurnedOffNow:
                case ImageDecision.TurnedOff:
                    return "The user has turned off view pictures in AIchatREVIT on this computer, so no picture of " + view + " was taken. "
                        + "Nothing was sent. Work from model data. To turn pictures back on, the user deletes the file "
                        + "%LocalAppData%\\AIchatREVIT\\" + ViewImagePolicy.SettingsFolderName + "\\" + ViewImagePolicy.SettingsFileName
                        + "; AIchatREVIT then asks again.";
                case ImageDecision.TurnLimit:
                    return "Only " + ToolLimits.MaxImagesPerTurn.ToString(CultureInfo.InvariantCulture) + " view pictures are allowed per chat "
                        + "turn and this turn has used them all, so no picture of " + view + " was taken. Nothing was sent. Work from the pictures "
                        + "and data you already have; if you need another look, tell the user and ask again in their next message.";
                default:
                    return "AIchatREVIT cannot ask the user for permission to send a picture of " + view + " here, so no picture was taken. "
                        + "Nothing was sent. Work from model data instead.";
            }
        }

        private static Nc3ViewInfo FindView(ToolContext context, string? name, Nc3ViewKind? kind, long? id)
        {
            IReadOnlyList<Nc3ViewInfo> views = context.Backend.GetNc3Views();
            if (id.HasValue)
            {
                return ViewLookup.WithId(views, id.Value)
                    ?? throw new ToolException("view_id: no view, sheet or 3D view has the id " + id.Value.ToString(CultureInfo.InvariantCulture)
                        + ". Call list_views to see the view ids.");
            }

            if (name == null)
            {
                return ViewLookup.Active(views)
                    ?? throw new ToolException("No view is open in Revit. Give view or view_id (call list_views to see the views).");
            }

            string wanted = name.Trim();
            // Phần tra dùng chung ViewLookup với create_dimensions / tag_elements (bước khép K2); lọc theo kind là của lệnh này.
            List<Nc3ViewInfo> matches = ViewLookup.Named(views, wanted)
                .Where(v => kind == null || v.Kind == kind.Value)
                .ToList();
            if (matches.Count == 1)
            {
                return matches[0];
            }

            if (matches.Count > 1)
            {
                throw new ToolException("view: more than one view is named \"" + wanted + "\": "
                    + string.Join(", ", matches.Select(v => "id " + v.Id.ToString(CultureInfo.InvariantCulture) + " (" + ViewTools.KindName(v.Kind) + ")"))
                    + ". Call get_view_image again with kind or view_id.");
            }

            IEnumerable<string> available = views.Where(v => kind == null || v.Kind == kind.Value).Select(v => v.Name);
            throw new ToolException("view: " + ToolErrors.NotFound(kind == null ? "view" : ViewTools.KindName(kind.Value) + " view", wanted, available)
                + " Call list_views to see every view.");
        }

        /// <summary>
        /// Chụp view vào một thư mục con mới của <paramref name="tempRoot"/>, đọc file PNG vào bộ nhớ, xoá thư mục con (kể cả khi
        /// lỗi). Trả ảnh đã kiểm (đúng PNG, không quá <see cref="ToolLimits.ViewImageMaxBytes"/>).
        /// </summary>
        public static ToolImage Capture(ToolContext context, string tempRoot, Nc3ViewInfo view, int size) =>
            Capture(context, tempRoot, view.Name, size, folder => context.Backend.ExportNc6ViewImage(view.Id, size, folder));

        /// <summary>
        /// Như <see cref="Capture(ToolContext, string, Nc3ViewInfo, int)"/> nhưng việc chụp do <paramref name="export"/> làm (đợt LV1:
        /// chụp góc 3D tạm); <paramref name="label"/> là tên hiện trong câu báo lỗi.
        /// </summary>
        public static ToolImage Capture(ToolContext context, string tempRoot, string label, int size, Action<string> export)
        {
            Directory.CreateDirectory(tempRoot);
            if (!IsLink(tempRoot))
            {
                // Chính thư mục tmp\ là lối tắt: không dọn gì ở đích của nó (bước test N6), chỉ dùng và xoá thư mục chụp của mình.
                DeleteLeftovers(tempRoot);
            }

            string folder = Path.Combine(tempRoot, CaptureFolderPrefix + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                export(folder);
                if (IsLink(folder))
                {
                    // Thư mục chụp bị tráo thành lối tắt giữa lúc tạo và lúc đọc (bước test N6): không đọc gì ở đích của nó.
                    throw new ToolException("The temporary folder for the picture of view \"" + label + "\" was replaced while Revit was "
                        + "saving it, so the picture was not sent. Try again once; if it happens again, work from model data.");
                }

                // Revit ghi file ngay trong thư mục chụp: không tìm trong thư mục con, bỏ qua file là lối tắt (bước test N6).
                string? file = Directory.GetFiles(folder, "*.png", SearchOption.TopDirectoryOnly)
                    .Where(f => !IsLink(f))
                    .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                    .FirstOrDefault();
                if (file == null)
                {
                    throw new ToolException("Revit did not produce a picture of view \"" + label + "\". Try another view, or ask the user to "
                        + "open this view once in Revit and try again.");
                }

                long length = new FileInfo(file).Length;
                if (length > ToolLimits.ViewImageMaxBytes)
                {
                    throw new ToolException("The picture of view \"" + label + "\" is too large (" + Kb(length) + " KB, limit "
                        + Kb(ToolLimits.ViewImageMaxBytes) + " KB). Call get_view_image again with a smaller max_size_px. It was not sent.");
                }

                byte[] data = File.ReadAllBytes(file);
                if (!TryReadPngSize(data, out int width, out int height))
                {
                    throw new ToolException("Revit produced a file for view \"" + label + "\" that is not a PNG picture. It was not sent.");
                }

                return new ToolImage(data, PngMimeType, width, height);
            }
            finally
            {
                DeleteFolder(folder);
            }
        }

        /// <summary>Đọc rộng × cao trong khối IHDR của PNG; false nếu không phải PNG.</summary>
        public static bool TryReadPngSize(byte[] data, out int width, out int height)
        {
            width = 0;
            height = 0;
            const int headerLength = 24; // 8 byte chữ ký + 4 độ dài + "IHDR" + 4 rộng + 4 cao
            if (data == null || data.Length < headerLength || !data.Take(PngSignature.Length).SequenceEqual(PngSignature)
                || data[12] != (byte)'I' || data[13] != (byte)'H' || data[14] != (byte)'D' || data[15] != (byte)'R')
            {
                return false;
            }

            width = BigEndian(data, 16);
            height = BigEndian(data, 20);
            return width > 0 && height > 0;
        }

        private static int BigEndian(byte[] data, int offset) =>
            (data[offset] << 24) | (data[offset + 1] << 16) | (data[offset + 2] << 8) | data[offset + 3];

        private static string Kb(long bytes) => Math.Max(1, (bytes + 512) / 1024).ToString(CultureInfo.InvariantCulture);

        /// <summary>
        /// Xoá thư mục con còn sót của các lần chụp trước (Revit sập, file bị khoá lúc xoá). Chỉ xoá thư mục cũ hơn
        /// <see cref="ToolLimits.ViewImageLeftoverMinutes"/> phút: hai Revit trên cùng máy dùng chung <c>tmp\</c>, thư mục vừa tạo
        /// có thể là lần chụp đang chạy của Revit kia (bước test N6).
        /// </summary>
        private static void DeleteLeftovers(string tempRoot)
        {
            try
            {
                DateTime before = DateTime.UtcNow.AddMinutes(-ToolLimits.ViewImageLeftoverMinutes);
                foreach (string old in Directory.GetDirectories(tempRoot, CaptureFolderPrefix + "*"))
                {
                    if (Directory.GetLastWriteTimeUtc(old) > before)
                    {
                        continue;
                    }

                    DeleteFolder(old);
                }
            }
            catch (Exception)
            {
                // Không liệt kê được: để lần sau.
            }
        }

        /// <summary>
        /// Xoá thư mục chụp; xoá cả thư mục không được thì xoá từng file. Không ném lỗi. Không bao giờ đi xuyên lối tắt
        /// (junction, symlink): <c>Directory.Delete</c> chỉ gỡ lối tắt, còn lối xoá từng file bỏ qua mọi thư mục là lối tắt (bước
        /// gộp G2: trước đây lối này liệt kê cả file ở đích của lối tắt rồi xoá).
        /// </summary>
        public static void DeleteFolder(string folder)
        {
            try
            {
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, true);
                }
            }
            catch (Exception)
            {
                DeleteFilesNotThroughLinks(folder);
            }
        }

        private static void DeleteFilesNotThroughLinks(string folder)
        {
            try
            {
                if (IsLink(folder))
                {
                    return;
                }

                foreach (string file in Directory.GetFiles(folder))
                {
                    try
                    {
                        File.Delete(file);
                    }
                    catch (Exception)
                    {
                        // File đang bị khoá: lần chụp sau xoá.
                    }
                }

                foreach (string child in Directory.GetDirectories(folder))
                {
                    DeleteFilesNotThroughLinks(child);
                }
            }
            catch (Exception)
            {
                // Bỏ qua.
            }
        }

        /// <summary>Đường dẫn là lối tắt (junction, symlink; cả lối tắt hỏng). Không có hay không đọc được thì false.</summary>
        public static bool IsLink(string path)
        {
            try
            {
                return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException)
            {
                return false;
            }
        }
    }
}
