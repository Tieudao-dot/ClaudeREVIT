using System;
using System.IO;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tests.Tools.Nc6;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Lv1
{
    /// <summary>Đợt LV1, luồng L3: <c>get_view_image</c> với <c>angles</c> (nhiều góc 3D một lệnh) và <c>create_views</c> 3D đặt sẵn.</summary>
    public sealed class Lv1L3ImageAndViewsTests : IDisposable
    {
        private const double K = FakeUnits.Length;
        private readonly Nc6Rig _r = new Nc6Rig();

        public Lv1L3ImageAndViewsTests()
        {
            _r.H.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"polyline\":{\"closed\":true,\"points\":[[0,0],[24000,0],[24000,18000],[0,18000]]}}");
            _r.H.Revit.Committed.Clear();
            _r.H.Revit.CommittedScopes.Clear();
            _undoBase = _r.H.Revit.UndoSteps;
        }

        private readonly int _undoBase;

        public void Dispose() => _r.Dispose();

        private static McpToolImage[] Images(McpToolResult r) => r.Images.ToArray();

        // ---------------------------------------------------------------- get_view_image angles

        [Fact]
        public void FourAngles_ReturnFourPictures_AskOnce_CountFour_AndLeaveNoViewBehind()
        {
            string before = _r.H.Revit.Fingerprint();
            int viewsBefore = _r.H.Revit.Nc3Views().Count;
            McpToolResult result = _r.Ok("{\"angles\":[\"iso_ne\",\"iso_se\",\"iso_sw\",\"iso_nw\"],\"max_size_px\":512}");

            Assert.Equal(4, result.Images.Count);
            Assert.All(result.Images, i => Assert.Equal("image/png", i.MimeType));
            JsonValue json = JsonParser.Parse(result.Text);
            Assert.Equal(new[] { "iso_ne", "iso_se", "iso_sw", "iso_nw" }, json["pictures"].Items.Select(p => p["angle"].AsString));
            Assert.All(json["pictures"].Items, p => Assert.Equal(512, p["width"].AsDouble));
            Assert.Equal(ToolLimits.MaxImagesPerTurn - 4, json["pictures_left_this_turn"].AsDouble);

            Assert.Single(_r.Consent.Asked); // hỏi một lần cho cả lệnh
            Assert.Equal("3D: iso_ne, iso_se, iso_sw, iso_nw", _r.Consent.Asked[0].ViewName);
            Assert.Equal(4, _r.Policy.ImagesThisTurn);

            // Mô hình và danh sách view không đổi; việc chụp đi qua Transaction tạm luôn huỷ (không có bước Ctrl+Z).
            Assert.Equal(before, _r.H.Revit.Fingerprint());
            Assert.Equal(viewsBefore, _r.H.Revit.Nc3Views().Count);
            Assert.Equal(new[] { "AIchatREVIT: get_view_image", "AIchatREVIT: get_view_image", "AIchatREVIT: get_view_image", "AIchatREVIT: get_view_image" }, _r.H.Revit.Committed);
            Assert.All(_r.H.Revit.CommittedScopes, s => Assert.Equal(WriteScope.ExportTemporaryTransaction, s));
            Assert.Equal(_undoBase, _r.H.Revit.UndoSteps);
            Assert.Empty(_r.TempLeft());

            Assert.Equal(new[] { "iso_ne", "iso_se", "iso_sw", "iso_nw" }, _r.H.Revit.Lv1L3Shots.Select(s => s.Shot.AngleName));
            Assert.All(_r.H.Revit.Lv1L3Shots, s => Assert.Equal(512, s.PixelSize));
        }

        [Fact]
        public void EachAngle_AimsAtTheModelFromItsSide_AndTheLogHasNoPictureData()
        {
            _r.Ok("{\"angles\":[\"iso_ne\",\"top\"]}");
            Lv1L3AngleShot ne = _r.H.Revit.Lv1L3Shots[0].Shot;
            Lv1L3AngleShot top = _r.H.Revit.Lv1L3Shots[1].Shot;
            Assert.True(ne.Orientation.Eye.X > 12000 * K && ne.Orientation.Eye.Y > 9000 * K);
            Assert.Equal(-1, top.Orientation.Forward.Z, 9);
            Assert.Null(ne.SectionBox);

            CommandLogEntry entry = _r.H.Log.Last;
            Assert.Equal(CommandOutcome.Success, entry.Outcome);
            Assert.Contains("ảnh PNG", entry.Message);
            Assert.Contains("; ", entry.Message);
            Assert.DoesNotContain("iVBOR", entry.Message);
        }

        [Fact]
        public void LevelAndHide_GoToEveryShot_ToLookInsideAStorey()
        {
            JsonValue json = JsonParser.Parse(_r.Ok("{\"angles\":[\"iso_ne\",\"iso_sw\"],\"level\":\"Level 1\",\"hide\":[\"roofs\",\"ceilings\"]}").Text);
            Assert.Equal("Level 1", json["level"].AsString);
            Assert.Equal(new[] { "roofs", "ceilings" }, json["hidden"].Items.Select(v => v.AsString));
            foreach ((Lv1L3AngleShot shot, int _, string _) in _r.H.Revit.Lv1L3Shots)
            {
                Assert.NotNull(shot.SectionBox);
                Assert.Equal(0, shot.SectionBox!.Min.Z, 9);
                Assert.Equal(4000 * K, shot.SectionBox.Max.Z, 9);
                Assert.Equal(new[] { Lv1L3Category.Roofs, Lv1L3Category.Ceilings }, shot.Hide);
            }
        }

        [Fact]
        public void TooManyAnglesForTheRestOfTheTurn_IsRefusedBeforeAsking_ThenFitsLater()
        {
            _r.Ok("{\"angles\":[\"iso_ne\",\"iso_se\",\"iso_sw\",\"iso_nw\"]}");
            _r.Consent.Asked.Clear();

            string text = _r.Fail("{\"angles\":[\"top\",\"front\"]}");
            Assert.Contains("only 1 picture(s) are left", text);
            Assert.Empty(_r.Consent.Asked);
            Assert.Equal(4, _r.Policy.ImagesThisTurn);

            _r.Ok("{\"angles\":[\"top\"]}");
            Assert.Equal(ToolLimits.MaxImagesPerTurn, _r.Policy.ImagesThisTurn);

            // Hết ảnh trong lượt: câu từ chối chuẩn của luật ảnh, không hỏi nữa; lượt chat mới thì chụp lại được.
            string none = _r.Fail("{\"angles\":[\"back\"]}");
            Assert.Contains("per chat turn", none);
            _r.Policy.NewChatTurn();
            _r.Ok("{\"angles\":[\"back\"]}");
        }

        [Fact]
        public void Declined_TakesNoPicture_OpensNoTransaction()
        {
            _r.Consent.Answer = ImageConsentAnswer.No;
            string text = _r.Fail("{\"angles\":[\"iso_ne\",\"top\"]}");
            Assert.Contains("chose not to let you see", text);
            Assert.Empty(_r.H.Revit.Lv1L3Shots);
            Assert.Empty(_r.H.Revit.Committed);
            Assert.Equal(0, _r.Policy.ImagesThisTurn);
        }

        [Fact]
        public void CannotAsk_AndTurnedOff_StillMeanNo()
        {
            using (var noAsk = new Nc6Rig(canAsk: false))
            {
                noAsk.H.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"segments\":[{\"start\":[0,0],\"end\":[5000,0]}]}");
                Assert.Contains("cannot ask", noAsk.Fail("{\"angles\":[\"top\"]}"));
                Assert.Empty(noAsk.H.Revit.Lv1L3Shots);
            }

            _r.Consent.Answer = ImageConsentAnswer.TurnOff;
            Assert.Contains("turned off", _r.Fail("{\"angles\":[\"top\"]}"));
            Assert.Contains("turned off", _r.Fail("{\"angles\":[\"top\"]}"));
            Assert.Single(_r.Consent.Asked);
            Assert.Empty(_r.H.Revit.Lv1L3Shots);
        }

        [Fact]
        public void AMissingModel_IsReportedBeforeTheQuestion()
        {
            using (var empty = new Nc6Rig())
            {
                string text = empty.Fail("{\"angles\":[\"iso_ne\"]}");
                Assert.Contains("nothing to aim the view at", text);
                Assert.Empty(empty.Consent.Asked);
            }
        }

        [Fact]
        public void AFailureAfterSomePictures_KeepsThem_AndSaysWhereItStopped()
        {
            _r.H.Revit.Lv1L3FailAtShot = 3;
            McpToolResult result = _r.Ok("{\"angles\":[\"iso_ne\",\"iso_se\",\"iso_sw\",\"iso_nw\"]}");
            Assert.Equal(2, result.Images.Count);
            JsonValue json = JsonParser.Parse(result.Text);
            Assert.Contains("Stopped at angle iso_sw", json["stopped"].AsString);
            Assert.Equal(2, _r.Policy.ImagesThisTurn);
            Assert.Equal(ToolLimits.MaxImagesPerTurn - 2, json["pictures_left_this_turn"].AsDouble);
            Assert.Empty(_r.TempLeft());
        }

        [Fact]
        public void AFailureOnTheFirstPicture_IsAnErrorWithNoPictureCounted()
        {
            _r.H.Revit.Lv1L3FailAtShot = 1;
            string text = _r.Fail("{\"angles\":[\"iso_ne\",\"iso_se\"]}");
            Assert.Contains("iso_ne", text);
            Assert.Equal(0, _r.Policy.ImagesThisTurn);
        }

        [Fact]
        public void AnglesRules_AreChecked()
        {
            Assert.Contains("cannot be combined with angles", _r.Fail("{\"angles\":[\"top\"],\"view\":\"Level 1\"}"));
            Assert.Contains("cannot be combined with angles", _r.Fail("{\"angles\":[\"top\"],\"view_id\":1}"));
            Assert.Contains("only used together with angles", _r.Fail("{\"level\":\"Level 1\"}"));
            Assert.Contains("only used together with angles", _r.Fail("{\"hide\":[\"roofs\"]}"));
            Assert.Contains("Invalid arguments", _r.Fail("{\"angles\":[\"top\",\"front\",\"back\",\"left\",\"right\"]}")); // quá 4 góc
            Assert.Contains("Invalid arguments", _r.Fail("{\"angles\":[]}"));
            Assert.Contains("Invalid arguments", _r.Fail("{\"angles\":[\"sideways\"]}"));
            Assert.Contains("Level 9", _r.Fail("{\"angles\":[\"top\"],\"level\":\"Level 9\"}"));
            Assert.Empty(_r.Consent.Asked);

            // Trùng góc chỉ chụp một lần.
            Assert.Single(_r.Ok("{\"angles\":[\"top\",\"top\"]}").Images);
        }

        [Fact]
        public void TheSingleViewPath_IsUnchanged_OnePictureWithTheOldShape()
        {
            McpToolResult result = _r.Ok("{}");
            Assert.Single(result.Images);
            Assert.NotNull(result.Image);
            JsonValue json = JsonParser.Parse(result.Text);
            Assert.Equal("png", json["image"]["format"].AsString);
            Assert.False(json["pictures"].HasValue);
        }

        // ---------------------------------------------------------------- nhiều ảnh qua MCP

        [Fact]
        public void McpResult_WithSeveralImages_PutsOneImageBlockEach_AfterTheText()
        {
            McpToolResult result = _r.Ok("{\"angles\":[\"iso_ne\",\"top\",\"front\"]}");
            JsonValue content = result.ToJson()["content"];
            Assert.Equal(4, content.Count);
            Assert.Equal("text", content[0]["type"].AsString);
            for (int i = 1; i <= 3; i++)
            {
                Assert.Equal("image", content[i]["type"].AsString);
                Assert.Equal("image/png", content[i]["mimeType"].AsString);
                Assert.True(Convert.FromBase64String(content[i]["data"].AsString!).Length > 8);
            }

            Assert.Same(result.Images[0], result.Image);
            Assert.Empty(McpToolResult.Success("x").Images);
            Assert.Null(McpToolResult.Error("x").Image);
        }

        [Fact]
        public void AttachImages_OnlyInsideToolService_OnceAndWithinTheLimit()
        {
            var context = new ToolContext(_r.H.Revit, _r.H.Gate, null);
            var image = new ToolImage(new byte[] { 1 }, "image/png", 1, 1);
            Assert.Throws<InvalidOperationException>(() => ToolCallExtras.AttachImages(context, new[] { image }));
            Assert.Empty(ToolCallExtras.TakeImages(context));
            Assert.Throws<ArgumentException>(() => ToolCallExtras.AttachImages(context, new ToolImage[0]));
            Assert.Throws<ArgumentException>(() => ToolCallExtras.AttachImages(context, Enumerable.Repeat(image, ToolLimits.MaxAnglesPerImageCall + 1).ToList()));

            ToolCallExtras.Bind(context, null);
            ToolCallExtras.AttachImages(context, new[] { image, image });
            Assert.Throws<InvalidOperationException>(() => ToolCallExtras.AttachImages(context, new[] { image }));
            Assert.Equal(2, ToolCallExtras.TakeImages(context).Count);
            Assert.Empty(ToolCallExtras.TakeImages(context));
        }

        // ---------------------------------------------------------------- create_views 3D đặt sẵn

        [Fact]
        public void CreateViews_ThreeD_WithAnAngle_SetsTheCamera_InTheSameUndoStep()
        {
            JsonValue result = _r.H.Ok(ViewTools.CreateViews,
                "{\"views\":[{\"kind\":\"3d\",\"name\":\"Mat dung\",\"angle\":\"front\"},{\"kind\":\"3d\",\"name\":\"Tu tren\",\"angle\":\"top\",\"level\":\"Level 1\"},{\"kind\":\"3d\",\"name\":\"Mac dinh\"}]}");
            Assert.Equal(3, result["created"].AsInt64);
            Assert.Equal("front", result["views"][0]["angle"].AsString);
            Assert.Equal("top", result["views"][1]["angle"].AsString);
            Assert.False(result["views"][2]["angle"].HasValue);
            Assert.Equal(new[] { "AIchatREVIT: create_views" }, _r.H.Revit.Committed);
            Assert.Equal(_undoBase + 1, _r.H.Revit.UndoSteps);

            FakeElement front = _r.H.Revit.Nc3Views().Single(v => v.Name == "Mat dung");
            Assert.Equal(1, _r.H.Revit.Lv1L3Forward(front)!.Value.Y, 9);
            FakeElement top = _r.H.Revit.Nc3Views().Single(v => v.Name == "Tu tren");
            Assert.Equal(-1, _r.H.Revit.Lv1L3Forward(top)!.Value.Z, 9);
            Assert.NotNull(top.Extra["nc3.box.min"]); // hộp cắt theo tầng của N3 vẫn có
            Assert.Null(_r.H.Revit.Lv1L3Forward(_r.H.Revit.Nc3Views().Single(v => v.Name == "Mac dinh")));
        }

        [Fact]
        public void CreateViews_Angle_IsOnlyFor3d_AndNeedsAModel()
        {
            string before = _r.H.Revit.Fingerprint();
            Assert.Contains("angle", _r.H.Fail(ViewTools.CreateViews, "{\"views\":[{\"kind\":\"floor_plan\",\"level\":\"Level 1\",\"angle\":\"top\"}]}"));
            Assert.Contains("angle", _r.H.Fail(ViewTools.CreateViews, "{\"views\":[{\"kind\":\"section\",\"start\":[0,0],\"end\":[5000,0],\"angle\":\"top\"}]}"));
            Assert.Contains("Invalid arguments", _r.H.Fail(ViewTools.CreateViews, "{\"views\":[{\"kind\":\"3d\",\"angle\":\"under\"}]}"));
            Assert.Equal(before, _r.H.Revit.Fingerprint());

            using (var empty = new ToolHarness())
            {
                Assert.Contains("nothing to aim the view at", empty.Fail(ViewTools.CreateViews, "{\"views\":[{\"kind\":\"3d\",\"angle\":\"top\"}]}"));
                empty.Ok(ViewTools.CreateViews, "{\"views\":[{\"kind\":\"3d\"}]}"); // không có góc: như trước, mô hình trống vẫn được
            }
        }

        // ---------------------------------------------------------------- inspect_element

        [Fact]
        public void Inspect_AWall_GivesHeightsVolumeFacesJoinsAndMaterials_InMmAndMetres()
        {
            FakeRevit revit = _r.H.Revit;
            FakeElement south = revit.Elements.First(e => e.Category == "Walls"); // dọc trục X, dài 24 000, cao 4 000 (tới Level 2), dày 200
            FakeElement east = revit.Elements.Where(e => e.Category == "Walls").ElementAt(1);
            revit.Lv1L3Join(south, east, firstCutsSecond: true);
            south.Extra["lv1l3.materials"] = "Brick|Plaster";

            JsonValue json = _r.H.Ok(InspectTools.InspectElement, "{\"element_id\":" + south.Id + "}");
            Assert.Equal("Walls", json["category"].AsString);
            Assert.Equal("Level 1", json["level"].AsString);
            Assert.Equal("Level 2", json["top_level"].AsString);
            Assert.Equal(new[] { 0.0, 0.0, 0.0 }, json["bbox"]["min_mm"].Items.Select(v => v.AsDouble!.Value));
            Assert.Equal(new[] { 24000.0, 0.0, 4000.0 }, json["bbox"]["max_mm"].Items.Select(v => v.AsDouble!.Value));
            Assert.Equal(4000, json["bbox"]["size_mm"][2].AsDouble);
            Assert.Equal(24 * 0.2 * 4, json["volume_m3"].AsDouble!.Value, 3); // 24 m × 0,2 m × 4 m
            Assert.Equal(6, json["faces"]["count"].AsInt64);
            Assert.Equal(24 * 4, json["faces"]["largest_m2"].AsDouble!.Value, 3);
            Assert.Equal(new[] { "Brick", "Plaster" }, json["materials"].Items.Select(v => v.AsString));

            JsonValue joined = json["joined_with"][0];
            Assert.Equal(east.Id, joined["id"].AsInt64);
            Assert.Equal("cuts", joined["role"].AsString);
            Assert.Equal(new[] { east.Id }, json["cuts"].Items.Select(v => v.AsInt64!.Value));
            Assert.Empty(json["cut_by"].Items);

            JsonValue other = _r.H.Ok(InspectTools.InspectElement, "{\"element_id\":" + east.Id + "}");
            Assert.Equal("cut_by", other["joined_with"][0]["role"].AsString);
            Assert.Equal(new[] { south.Id }, other["cut_by"].Items.Select(v => v.AsInt64!.Value));
        }

        [Fact]
        public void Inspect_IsReadOnly_AndRefusesNonModelElements()
        {
            FakeRevit revit = _r.H.Revit;
            string before = revit.Fingerprint();
            Assert.False(ToolCatalog.CreateAll().Single(t => t.Name == InspectTools.InspectElement).Writes);
            long wall = revit.Elements.First(e => e.Category == "Walls").Id;
            _r.H.Ok(InspectTools.InspectElement, "{\"element_id\":" + wall + "}");
            Assert.Contains("not a model element", _r.H.Fail(InspectTools.InspectElement, "{\"element_id\":" + revit.Nc3Views().First().Id + "}"));
            Assert.Contains("does not exist", _r.H.Fail(InspectTools.InspectElement, "{\"element_id\":999999}"));
            Assert.Contains("Invalid arguments", _r.H.Fail(InspectTools.InspectElement, "{}"));
            Assert.Contains("Invalid arguments", _r.H.Fail(InspectTools.InspectElement, "{\"element_id\":0}"));
            Assert.Equal(before, revit.Fingerprint());
            Assert.Empty(revit.Committed);
            Assert.Empty(_r.H.Confirmation.Asked);
        }

        [Fact]
        public void Inspect_ManyJoinsWithLongNames_IsCutWithATotal_AndStaysValidJsonUnderTheLimit()
        {
            FakeRevit revit = _r.H.Revit;
            FakeElement wall = revit.Elements.First(e => e.Category == "Walls");
            string longName = new string('x', 190);
            var others = Enumerable.Range(0, ToolLimits.MaxInspectJoined + 15)
                .Select(i => revit.AddElement("Furniture", longName + i, 1, new XY(i, 0))).ToList();
            revit.Lv1L3JoinMany(wall, others);
            wall.Extra["lv1l3.materials"] = string.Join("|", Enumerable.Range(0, 30).Select(i => "Material " + i));

            McpToolResult result = _r.H.Call(InspectTools.InspectElement, "{\"element_id\":" + wall.Id + "}");
            Assert.False(result.IsError, result.Text);
            Assert.True(result.Text.Length < ToolLimits.MaxResultChars);
            JsonValue json = JsonParser.Parse(result.Text);
            Assert.Equal(ToolLimits.MaxInspectJoined, json["joined_with"].Count);
            Assert.Equal(ToolLimits.MaxInspectJoined + 15, json["joined_total"].AsInt64);
            Assert.Equal(ToolLimits.MaxInspectMaterials, json["materials"].Count);
        }

        // ---------------------------------------------------------------- nghiệm thu: dựng nhà → 4 góc → nhìn nhiều góc → soi một phần tử, qua HTTP thật

        [Fact]
        public async System.Threading.Tasks.Task Scenario_BuildAHouse_SetFourViews_LookFromSeveralAngles_InspectAWall_OverRealHttp()
        {
            using (var server = new McpHttpServer(_r.Service, McpToken.FromValue(AIchatREVIT.Tests.Mcp.RawHttp.Token)))
            {
                server.Start();
                int port = server.Port;

                async System.Threading.Tasks.Task<JsonValue> Rpc(string tool, string args) =>
                    (await AIchatREVIT.Tests.Mcp.RawHttp.RpcAsync(port, "tools/call", JsonValue.NewObject().Add("name", tool).Add("arguments", JsonParser.Parse(args)))).Json["result"];

                JsonValue floor = await Rpc(ToolNames.CreateFloor, "{\"level\":\"Level 1\",\"boundary\":[[0,0],[24000,0],[24000,18000],[0,18000]]}");
                Assert.Equal(false, floor["isError"].AsBoolean);

                foreach (string corner in new[] { "iso_ne", "iso_se", "iso_sw", "iso_nw" })
                {
                    JsonValue set = await Rpc(View3DTools.SetView3D, "{\"create\":true,\"name\":\"Nhin " + corner + "\",\"preset\":\"" + corner + "\",\"hide\":[\"roofs\"],\"style\":\"shaded\"}");
                    Assert.Equal(false, set["isError"].AsBoolean);
                    Assert.Equal(corner, JsonParser.Parse(set["content"][0]["text"].AsString!)["preset"].AsString);
                }

                JsonValue look = await Rpc(ViewImageTools.GetViewImage, "{\"angles\":[\"iso_ne\",\"iso_sw\",\"top\"],\"level\":\"Level 1\",\"hide\":[\"roofs\"],\"max_size_px\":400}");
                Assert.Equal(false, look["isError"].AsBoolean);
                Assert.Equal(4, look["content"].Count); // chữ + ba ảnh
                Assert.Equal("image", look["content"][3]["type"].AsString);

                long wall = _r.H.Revit.Elements.First(e => e.Category == "Walls").Id;
                JsonValue inspect = await Rpc(InspectTools.InspectElement, "{\"element_id\":" + wall + "}");
                JsonValue shape = JsonParser.Parse(inspect["content"][0]["text"].AsString!);
                Assert.Equal(4000, shape["bbox"]["size_mm"][2].AsDouble);

                // Bốn view đã tạo nằm lại; ba lần chụp góc không để lại view nào; ba góc đếm ba ảnh trong lượt.
                Assert.Equal(4, _r.H.Revit.Nc3Views().Count(v => v.Name.StartsWith("Nhin ", StringComparison.Ordinal)));
                Assert.Equal(3, _r.Policy.ImagesThisTurn);
                Assert.Equal(4, _r.H.Revit.Elements.Count(e => e.Category == "Walls"));
                Assert.Equal(1, _r.H.Revit.Elements.Count(e => e.Category == "Floors"));
            }
        }
    }
}
