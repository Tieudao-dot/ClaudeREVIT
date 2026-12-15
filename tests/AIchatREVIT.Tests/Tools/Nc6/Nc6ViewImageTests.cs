using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Nc6
{
    /// <summary>Hộp hỏi xem ảnh giả: trả lời theo hàng đợi (hết thì lấy <see cref="Answer"/>), ghi câu hỏi và luồng hỏi.</summary>
    internal sealed class FakeImageConsent : IImageConsent
    {
        public ImageConsentAnswer Answer { get; set; } = ImageConsentAnswer.ThisTime;

        public Queue<ImageConsentAnswer> Next { get; } = new Queue<ImageConsentAnswer>();

        public bool Throw { get; set; }

        public List<ImageConsentRequest> Asked { get; } = new List<ImageConsentRequest>();

        public List<Thread> Threads { get; } = new List<Thread>();

        public ImageConsentAnswer Ask(ImageConsentRequest request)
        {
            Asked.Add(request);
            Threads.Add(Thread.CurrentThread);
            if (Throw)
            {
                throw new InvalidOperationException("Revit không mở được hộp thoại");
            }

            return Next.Count > 0 ? Next.Dequeue() : Answer;
        }
    }

    /// <summary>Ráp cho N6: harness thường + luật ảnh view (hộp hỏi giả, thư mục dữ liệu tạm) + ToolService có luật đó.</summary>
    internal sealed class Nc6Rig : IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();

        public Nc6Rig(bool canAsk = true)
        {
            H = new ToolHarness();
            H.Revit.Nc3SeedTemplateViews();
            DataDirectory = Path.Combine(_temp.Path, "AIchatREVIT");
            Policy = new ViewImagePolicy(canAsk ? Consent : null, DataDirectory);
            Service = new ToolService(H.Dispatcher, H.Gate, log: H.Log, images: Policy);
        }

        public ToolHarness H { get; }

        public FakeImageConsent Consent { get; } = new FakeImageConsent();

        public string DataDirectory { get; }

        public ViewImagePolicy Policy { get; }

        public ToolService Service { get; }

        public McpToolResult Call(string tool, string json) =>
            Service.CallToolAsync(tool, JsonParser.Parse(json), CancellationToken.None).GetAwaiter().GetResult();

        public McpToolResult Ok(string json = "{}")
        {
            McpToolResult result = Call(ViewImageTools.GetViewImage, json);
            Assert.False(result.IsError, result.Text);
            return result;
        }

        public string Fail(string json = "{}")
        {
            McpToolResult result = Call(ViewImageTools.GetViewImage, json);
            Assert.True(result.IsError, result.Text);
            Assert.Null(result.Image);
            return result.Text;
        }

        /// <summary>Thư mục con còn lại trong thư mục tạm (phải luôn rỗng sau mỗi lệnh).</summary>
        public string[] TempLeft() =>
            Directory.Exists(Policy.TempDirectory) ? Directory.GetFileSystemEntries(Policy.TempDirectory) : new string[0];

        public long ViewId(string name, Nc3ViewKind kind) =>
            H.Revit.Nc3Views().Single(v => v.Name == name && FakeRevit.Nc3KindOf(v) == kind).Id;

        public void Dispose()
        {
            Assert.Empty(H.Revit.WrongThreadCalls);
            H.Dispose();
            _temp.Dispose();
        }
    }

    /// <summary>
    /// Đợt nâng cấp N6: lệnh <c>get_view_image</c>. Hỏi trước khi gửi (mặc định Không, không hỏi được là Không, công tắc tắt
    /// hẳn), giới hạn cỡ và số ảnh mỗi lượt, file PNG tạm luôn bị xoá, nhật ký không chứa dữ liệu ảnh, không chạm mô hình.
    /// </summary>
    public sealed class Nc6ViewImageTests : IDisposable
    {
        private readonly Nc6Rig _r = new Nc6Rig();

        public void Dispose() => _r.Dispose();

        [Fact]
        public void Catalog_HasGetViewImage_ReadOnly_WithTheViewSelectors()
        {
            ToolSpec spec = ToolCatalog.CreateAll().Single(t => t.Name == ViewImageTools.GetViewImage);
            Assert.False(spec.Writes);
            Assert.False(spec.Destructive);
            JsonValue schema = spec.ToDefinition().ToJson()["inputSchema"];
            Assert.Equal(new[] { "view", "kind", "view_id", "max_size_px", "angles", "level", "hide" }, schema["properties"].Properties.Select(p => p.Key)); // angles, level, hide: đợt LV1, luồng L3
            Assert.False(schema["required"].HasValue && schema["required"].Items.Any());
            JsonValue size = schema["properties"]["max_size_px"];
            Assert.Equal(ToolLimits.ViewImageMinPx, size["minimum"].AsDouble);
            Assert.Equal(ToolLimits.ViewImageMaxPx, size["maximum"].AsDouble);
            Assert.Equal(ToolLimits.ViewImageDefaultPx, size["default"].AsDouble);
            Assert.Equal(ViewTools.KindNames.Select(k => k.Key), schema["properties"]["kind"]["enum"].Items.Select(v => v.AsString));
            Assert.Contains("Anthropic", spec.Description);
        }

        [Fact]
        public void ActiveView_AllowedThisTime_ReturnsJsonAndOnePngImage_AndDeletesTheTempFile()
        {
            McpToolResult result = _r.Ok();

            JsonValue json = JsonParser.Parse(result.Text);
            Assert.Equal("Level 1", json["view"].AsString);
            Assert.Equal("floor_plan", json["kind"].AsString);
            Assert.Equal(_r.ViewId("Level 1", Nc3ViewKind.FloorPlan), json["view_id"].AsInt64);
            Assert.Equal("png", json["image"]["format"].AsString);
            Assert.Equal(ToolLimits.ViewImageDefaultPx, json["image"]["width"].AsDouble);
            Assert.Equal(768, json["image"]["height"].AsDouble);
            Assert.Equal(ToolLimits.MaxImagesPerTurn - 1, json["pictures_left_this_turn"].AsDouble);

            Assert.NotNull(result.Image);
            Assert.Equal("image/png", result.Image!.MimeType);
            byte[] png = result.Image.GetBytes();
            Assert.Equal(FakeRevit.Nc6Png(1024, 768), png);
            Assert.Equal(png, Convert.FromBase64String(result.Image.Base64()));

            // Hỏi đúng một lần, trên luồng chính, với tên view và cỡ ảnh.
            ImageConsentRequest asked = Assert.Single(_r.Consent.Asked);
            Assert.Equal("Level 1", asked.ViewName);
            Assert.Equal(ToolLimits.ViewImageDefaultPx, asked.PixelSize);
            Assert.Same(_r.H.Main.Thread, _r.Consent.Threads.Single());

            // Một lần chụp, vào thư mục con của tmp\, và thư mục đó đã bị xoá.
            var export = Assert.Single(_r.H.Revit.Nc6Exports);
            Assert.Equal(ToolLimits.ViewImageDefaultPx, export.PixelSize);
            Assert.StartsWith(Path.Combine(_r.DataDirectory, ViewImagePolicy.TempFolderName, ViewImageTools.CaptureFolderPrefix), export.Folder);
            Assert.False(Directory.Exists(export.Folder));
            Assert.Empty(_r.TempLeft());

            // Lệnh đọc: không qua cổng an toàn, không Transaction, không bước hoàn tác.
            Assert.Empty(_r.H.Revit.Committed);
            Assert.Empty(_r.H.Revit.RolledBack);
            Assert.Empty(_r.H.Confirmation.Asked);
            Assert.Equal(0, _r.H.Revit.UndoSteps);
        }

        [Fact]
        public void ByName_ById_AndKind_PickTheRightView()
        {
            _r.Consent.Answer = ImageConsentAnswer.ThisTime;
            long ceiling = _r.ViewId("Level 2", Nc3ViewKind.CeilingPlan);

            Assert.Equal(ceiling, JsonParser.Parse(_r.Ok("{\"view_id\":" + ceiling + "}").Text)["view_id"].AsInt64);
            Assert.Equal(ceiling, JsonParser.Parse(_r.Ok("{\"view\":\"level 2\",\"kind\":\"ceiling_plan\"}").Text)["view_id"].AsInt64);
            Assert.Equal("elevation", JsonParser.Parse(_r.Ok("{\"view\":\" North \"}").Text)["kind"].AsString);
            Assert.Equal(new[] { ceiling, ceiling, _r.ViewId("North", Nc3ViewKind.Elevation) }, _r.H.Revit.Nc6Exports.Select(e => e.ViewId));
        }

        [Fact]
        public void AmbiguousName_NotFound_BadId_BothSelectors_AreErrors_WithoutAskingOrCapturing()
        {
            string ambiguous = _r.Fail("{\"view\":\"Level 1\"}");
            Assert.Contains("more than one view", ambiguous);
            Assert.Contains("(floor_plan)", ambiguous);
            Assert.Contains("(ceiling_plan)", ambiguous);
            Assert.Contains("kind or view_id", ambiguous);

            string missing = _r.Fail("{\"view\":\"Level 9\"}");
            Assert.Contains("Level 9", missing);
            Assert.Contains("list_views", missing);

            Assert.Contains("view_id", _r.Fail("{\"view_id\":987654}"));
            Assert.Contains("view", _r.Fail("{\"view\":\"North\",\"view_id\":1}"));
            Assert.Contains("max_size_px", _r.Fail("{\"max_size_px\":" + (ToolLimits.ViewImageMaxPx + 1) + "}"));
            Assert.Contains("max_size_px", _r.Fail("{\"max_size_px\":" + (ToolLimits.ViewImageMinPx - 1) + "}"));
            Assert.Contains("max_size_px", _r.Fail("{\"max_size_px\":800.5}"));
            Assert.Contains("kind", _r.Fail("{\"view\":\"North\",\"kind\":\"FLOOR\"}"));

            Assert.Empty(_r.Consent.Asked);
            Assert.Empty(_r.H.Revit.Nc6Exports);
        }

        [Fact]
        public void NoActiveView_SaysSo()
        {
            _r.H.Revit.Nc3Views().Single(v => v.Extra.ContainsKey("nc3.active")).Extra.Remove("nc3.active");
            Assert.Contains("No view is open", _r.Fail());
            Assert.Empty(_r.Consent.Asked);
        }

        [Fact]
        public void MaxSize_IsPassedToRevit_AndReportedInTheResult()
        {
            JsonValue json = JsonParser.Parse(_r.Ok("{\"view\":\"South\",\"max_size_px\":" + ToolLimits.ViewImageMaxPx + "}").Text);
            Assert.Equal(ToolLimits.ViewImageMaxPx, _r.H.Revit.Nc6Exports.Single().PixelSize);
            Assert.Equal(ToolLimits.ViewImageMaxPx, json["image"]["width"].AsDouble);
            Assert.Equal(ToolLimits.ViewImageMaxPx, _r.Consent.Asked.Single().PixelSize);
        }

        [Fact]
        public void No_SendsNothing_DoesNotCapture_AndIsLoggedAsDeclinedByUser()
        {
            _r.Consent.Answer = ImageConsentAnswer.No;
            string text = _r.Fail();
            Assert.Contains("chose not to", text);
            Assert.Contains("Do not ask for a picture again in this turn", text);
            Assert.Empty(_r.H.Revit.Nc6Exports);
            Assert.False(Directory.Exists(_r.Policy.TempDirectory));

            CommandLogEntry entry = _r.H.Log.Last;
            Assert.Equal(ViewImageTools.GetViewImage, entry.Tool);
            Assert.Equal(CommandOutcome.DeclinedByUser, entry.Outcome);

            // Không nhớ câu Không: lần sau vẫn hỏi (không có "Không tới khi đóng Revit"; muốn khỏi hỏi thì tắt hẳn).
            _r.Consent.Answer = ImageConsentAnswer.ThisTime;
            _r.Ok();
            Assert.Equal(2, _r.Consent.Asked.Count);
        }

        [Fact]
        public void ThisTime_AsksEveryTime_UntilRevitCloses_AsksOnce()
        {
            _r.Consent.Answer = ImageConsentAnswer.ThisTime;
            _r.Ok();
            _r.Ok();
            Assert.Equal(2, _r.Consent.Asked.Count);

            _r.Consent.Answer = ImageConsentAnswer.UntilRevitCloses;
            _r.Ok();
            _r.Consent.Answer = ImageConsentAnswer.No; // không được hỏi nữa
            _r.Policy.NewChatTurn();
            _r.Ok();
            _r.Ok();
            Assert.Equal(3, _r.Consent.Asked.Count);
        }

        [Fact]
        public void TurnOff_WritesTheSwitch_ThenRefusesWithoutAsking_EvenInANewPolicy_UntilTheFileIsDeleted()
        {
            _r.Consent.Answer = ImageConsentAnswer.TurnOff;
            string first = _r.Fail();
            Assert.Contains("turned off view pictures", first);
            Assert.Equal(CommandOutcome.DeclinedByUser, _r.H.Log.Last.Outcome);
            Assert.True(File.Exists(_r.Policy.SettingsFile));
            Assert.Equal(Path.Combine(_r.DataDirectory, "settings", "view-images.json"), _r.Policy.SettingsFile);
            Assert.False(JsonParser.Parse(File.ReadAllText(_r.Policy.SettingsFile))[ViewImagePolicy.AllowKey].AsBoolean);
            Assert.True(_r.Policy.IsTurnedOff);

            _r.Consent.Answer = ImageConsentAnswer.ThisTime;
            string again = _r.Fail();
            Assert.Contains("view-images.json", again);
            Assert.Equal(CommandOutcome.Refused, _r.H.Log.Last.Outcome);
            Assert.Single(_r.Consent.Asked);
            Assert.Empty(_r.H.Revit.Nc6Exports);

            // Phiên Revit mới (luật mới, cùng thư mục dữ liệu): công tắc vẫn tắt.
            var consent = new FakeImageConsent();
            var next = new ViewImagePolicy(consent, _r.DataDirectory);
            Assert.Equal(ImageDecision.TurnedOff, next.Decide(new ImageConsentRequest("Level 1", 1024)));
            Assert.Empty(consent.Asked);

            // Xoá file (bật lại): hỏi lại như cũ.
            next.TurnBackOn();
            Assert.False(File.Exists(_r.Policy.SettingsFile));
            Assert.Equal(ImageDecision.Allowed, next.Decide(new ImageConsentRequest("Level 1", 1024)));
            Assert.Single(consent.Asked);
        }

        [Fact]
        public void SwitchFile_EditedByHand_TakesEffect_AndACorruptFileStillAsks()
        {
            var consent = new FakeImageConsent();
            var policy = new ViewImagePolicy(consent, _r.DataDirectory);
            Directory.CreateDirectory(Path.GetDirectoryName(policy.SettingsFile)!);

            File.WriteAllText(policy.SettingsFile, "{\"allow_view_images\":false}");
            Assert.Equal(ImageDecision.TurnedOff, policy.Decide(new ImageConsentRequest("A", 512)));

            File.WriteAllText(policy.SettingsFile, "{\"allow_view_images\":true}");
            Assert.Equal(ImageDecision.Allowed, policy.Decide(new ImageConsentRequest("A", 512)));

            File.WriteAllText(policy.SettingsFile, "{không phải JSON");
            consent.Answer = ImageConsentAnswer.No;
            Assert.Equal(ImageDecision.Declined, policy.Decide(new ImageConsentRequest("A", 512)));
            Assert.Equal(2, consent.Asked.Count);
        }

        [Fact]
        public void AskThrowing_IsNo()
        {
            _r.Consent.Throw = true;
            Assert.Contains("chose not to", _r.Fail());
            Assert.Equal(CommandOutcome.DeclinedByUser, _r.H.Log.Last.Outcome);
            Assert.Empty(_r.H.Revit.Nc6Exports);
        }

        [Fact]
        public void NoWayToAsk_IsNo()
        {
            using (var r = new Nc6Rig(canAsk: false))
            {
                Assert.Contains("cannot ask the user", r.Fail());
                Assert.Equal(CommandOutcome.Refused, r.H.Log.Last.Outcome);
                Assert.Empty(r.H.Revit.Nc6Exports);
            }

            // ToolService không có luật ảnh (cách dựng cũ): cũng là Không.
            using (var h = new ToolHarness())
            {
                h.Revit.Nc3SeedTemplateViews();
                string text = h.Fail(ViewImageTools.GetViewImage, "{}");
                Assert.Contains("cannot ask the user", text);
                Assert.Empty(h.Revit.Nc6Exports);
                Assert.Empty(h.Revit.WrongThreadCalls);
            }
        }

        [Fact]
        public void AtMostFivePicturesPerTurn_ThenRefusedWithoutAsking_NewTurnResets()
        {
            _r.Consent.Answer = ImageConsentAnswer.UntilRevitCloses;
            for (int i = 0; i < ToolLimits.MaxImagesPerTurn; i++)
            {
                JsonValue json = JsonParser.Parse(_r.Ok().Text);
                Assert.Equal(ToolLimits.MaxImagesPerTurn - i - 1, json["pictures_left_this_turn"].AsDouble);
            }

            string text = _r.Fail();
            Assert.Contains("this turn has used them all", text);
            Assert.Equal(CommandOutcome.Refused, _r.H.Log.Last.Outcome);
            Assert.Equal(ToolLimits.MaxImagesPerTurn, _r.H.Revit.Nc6Exports.Count);

            _r.Policy.NewChatTurn();
            _r.Ok();
            Assert.Equal(ToolLimits.MaxImagesPerTurn + 1, _r.H.Revit.Nc6Exports.Count);
        }

        [Fact]
        public void TurnLimit_IsCheckedBeforeAsking_AndFailedCapturesDoNotCount()
        {
            _r.Consent.Answer = ImageConsentAnswer.ThisTime;
            _r.H.Revit.Nc6ExportWritesNothing = true;
            for (int i = 0; i < ToolLimits.MaxImagesPerTurn + 2; i++)
            {
                Assert.Contains("did not produce a picture", _r.Fail());
            }

            Assert.Equal(0, _r.Policy.ImagesThisTurn);
            _r.H.Revit.Nc6ExportWritesNothing = false;
            for (int i = 0; i < ToolLimits.MaxImagesPerTurn; i++)
            {
                _r.Ok();
            }

            int asked = _r.Consent.Asked.Count;
            _r.Fail();
            Assert.Equal(asked, _r.Consent.Asked.Count);
        }

        [Fact]
        public void ExportError_NotPng_TooLarge_NoFile_AllDeleteTheTempFolder_AndSendNothing()
        {
            _r.H.Revit.Nc6ExportError = "Revit could not export the view.";
            Assert.Contains("could not export", _r.Fail());

            _r.H.Revit.Nc6ExportError = null;
            _r.H.Revit.Nc6ExportBytes = System.Text.Encoding.ASCII.GetBytes("GIF89a không phải PNG nhưng đuôi .png");
            Assert.Contains("not a PNG", _r.Fail());

            byte[] big = new byte[ToolLimits.ViewImageMaxBytes + 1];
            Array.Copy(FakeRevit.Nc6Png(1024, 768), big, FakeRevit.Nc6Png(1024, 768).Length);
            _r.H.Revit.Nc6ExportBytes = big;
            string tooBig = _r.Fail();
            Assert.Contains("too large", tooBig);
            Assert.Contains("smaller max_size_px", tooBig);

            _r.H.Revit.Nc6ExportBytes = null;
            _r.H.Revit.Nc6ExportWritesNothing = true;
            Assert.Contains("did not produce a picture", _r.Fail());

            Assert.Equal(4, _r.H.Revit.Nc6Exports.Count);
            Assert.All(_r.H.Revit.Nc6Exports, e => Assert.False(Directory.Exists(e.Folder)));
            Assert.Empty(_r.TempLeft());
            Assert.All(_r.H.Log.Entries, e => Assert.Equal(CommandOutcome.Error, e.Outcome));
            Assert.Equal(0, _r.Policy.ImagesThisTurn);
        }

        [Fact]
        public void LeftoverCaptureFolders_AreDeleted_OtherFilesInTmpAreKept()
        {
            string tmp = _r.Policy.TempDirectory;
            string leftover = Path.Combine(tmp, ViewImageTools.CaptureFolderPrefix + "cu");
            Directory.CreateDirectory(leftover);
            File.WriteAllBytes(Path.Combine(leftover, "view - Floor Plan - Level 1.png"), FakeRevit.Nc6Png(10, 10));
            Directory.SetLastWriteTimeUtc(leftover, DateTime.UtcNow.AddMinutes(-ToolLimits.ViewImageLeftoverMinutes - 1)); // sót từ lần trước
            string fresh = Path.Combine(tmp, ViewImageTools.CaptureFolderPrefix + "dang-chup"); // lần chụp đang chạy của một Revit khác
            Directory.CreateDirectory(fresh);
            string other = Path.Combine(tmp, "khac.txt");
            File.WriteAllText(other, "không phải ảnh của N6");

            _r.Ok();

            Assert.False(Directory.Exists(leftover));
            Assert.True(File.Exists(other));
            Assert.Equal(new[] { fresh, other }.OrderBy(p => p, StringComparer.Ordinal), _r.TempLeft().OrderBy(p => p, StringComparer.Ordinal));
        }

        [Fact]
        public async System.Threading.Tasks.Task TheLog_HasOnlyTheImageSize_NeverTheImageData()
        {
            using (var temp = new TempDirectory())
            {
                var file = new CommandLogFile(temp.Path, AIchatREVIT.Agent.SensitiveText.Redact);
                var service = new ToolService(_r.H.Dispatcher, _r.H.Gate, log: new CommandLogFanOut(file, _r.H.Log), images: _r.Policy);
                McpToolResult result = await service.CallToolAsync(ViewImageTools.GetViewImage, JsonParser.Parse("{\"max_size_px\":512}"), CancellationToken.None);
                Assert.False(result.IsError, result.Text);

                CommandLogEntry entry = _r.H.Log.Last;
                Assert.Equal(CommandOutcome.Success, entry.Outcome);
                Assert.Equal("ảnh PNG 512×384, 1 KB", entry.Message);
                string base64 = result.Image!.Base64();
                Assert.DoesNotContain(base64.Substring(0, 20), entry.Arguments + entry.Message);

                string logText = File.ReadAllText(file.CurrentPath);
                Assert.Contains("ảnh PNG 512×384", logText);
                Assert.DoesNotContain("iVBORw0KGgo", logText);
                Assert.DoesNotContain(base64.Substring(0, 20), logText);
            }
        }

        [Fact]
        public void AttachImage_OnlyInsideToolService_AndAtMostOnePerCall()
        {
            var context = new ToolContext(_r.H.Revit, _r.H.Gate, ToolCatalog.CreateAll().Single(t => t.Name == ViewImageTools.GetViewImage));
            var image = new ToolImage(FakeRevit.Nc6Png(4, 3), "image/png", 4, 3);
            Assert.Throws<InvalidOperationException>(() => ToolCallExtras.AttachImage(context, image)); // chưa gắn với ToolService
            Assert.Null(ToolCallExtras.TakeImage(context));

            ToolCallExtras.Bind(context, _r.Policy);
            Assert.Same(_r.Policy, ToolCallExtras.Images(context));
            ToolCallExtras.AttachImage(context, image);
            Assert.Throws<InvalidOperationException>(() => ToolCallExtras.AttachImage(context, image));
            Assert.Same(image, ToolCallExtras.TakeImage(context));
            Assert.Null(ToolCallExtras.TakeImage(context));
            Assert.Equal("ảnh PNG 4×3, 1 KB", image.LogText);
        }

        [Fact]
        public void PngSizeReader_RejectsAnythingButAPngHeader()
        {
            Assert.True(ViewImageTools.TryReadPngSize(FakeRevit.Nc6Png(1568, 1176), out int w, out int h));
            Assert.Equal((1568, 1176), (w, h));
            Assert.False(ViewImageTools.TryReadPngSize(new byte[0], out _, out _));
            Assert.False(ViewImageTools.TryReadPngSize(new byte[30], out _, out _));
            byte[] jpeg = FakeRevit.Nc6Png(10, 10);
            jpeg[1] = (byte)'J';
            Assert.False(ViewImageTools.TryReadPngSize(jpeg, out _, out _));
            Assert.False(ViewImageTools.TryReadPngSize(FakeRevit.Nc6Png(0, 10), out _, out _));
        }

        [Fact]
        public void ConsentTexts_DefaultIsNo_AndTheyDoNotNameAnthropicOrClaudeCode()
        {
            Assert.Equal(SafetyTexts.DialogTitle, ImageConsentTexts.Title);
            Assert.Equal("Không", ImageConsentTexts.Decline);
            Assert.DoesNotContain("Anthropic", ImageConsentTexts.Content(1024));
            Assert.DoesNotContain("Claude", ImageConsentTexts.Content(1024));
            Assert.Contains("1024", ImageConsentTexts.Content(1024));
            Assert.Contains("“Không”", ImageConsentTexts.Content(1024));
            Assert.Contains("Level 1", ImageConsentTexts.Instruction("Level 1"));
            Assert.Equal(ImageConsentAnswer.No, default(ImageConsentAnswer));
        }
    }
}
