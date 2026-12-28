using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Vs1
{
    /// <summary>
    /// Kiểm độc lập việc A1: giá trị cũ của <c>category</c> vẫn hiểu đúng; "tường" chỉ là lớp Wall (tường dựng tại chỗ vẫn là
    /// family); tên sai không chèn dòng vào câu lỗi; loại mới đi qua đúng cổng an toàn, xem trước, workshared, run_steps.
    /// </summary>
    public sealed class ElementCatalogA1CheckTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();

        public void Dispose() => _h.Dispose();

        /// <summary>Danh sách enum của bản trước A1, chép cứng: mỗi giá trị cũ phải còn nguyên trong đúng tập của lệnh.</summary>
        [Theory]
        [InlineData("list", "wall,floor,column,door,window,grid,level,family")]
        [InlineData("find", "wall,curtain_wall,floor,ceiling,roof,column,beam,door,window,room,stairs,railing,family")]
        [InlineData("schedule", "walls,doors,windows,rooms,floors,ceilings,roofs,columns,structural_columns,beams,stairs,furniture,generic_models")]
        [InlineData("tag", "doors,windows,rooms,walls,columns,beams")]
        public void EveryOldCategoryValue_IsStillUnderstood(string command, string values)
        {
            ElementCatalog c = ElementCatalog.Default;
            IEnumerable<ElementCategoryDef> set = command == "list" ? c.Listable : command == "find" ? c.Findable
                : command == "schedule" ? c.Schedulable : c.Taggable;
            bool plural = command == "schedule" || command == "tag";
            foreach (string value in values.Split(','))
            {
                Assert.Equal(value, plural ? c.Parse(value, set, plural).Plural : c.Parse(value, set).Name);
            }
        }

        [Fact]
        public void OldScheduleAndTagCategories_KeepTheirRevitCategoryAndVietnameseName()
        {
            ElementCatalog c = ElementCatalog.Default;
            var schedules = c.Schedulable.ToDictionary(e => e.Plural, e => e.ScheduleCategory + "|" + e.ScheduleVietnamese);
            Assert.Equal("OST_Columns|cột kiến trúc", schedules["columns"]);
            Assert.Equal("OST_StructuralColumns|cột kết cấu", schedules["structural_columns"]);
            Assert.Equal("OST_StructuralFraming|dầm", schedules["beams"]);
            Assert.Equal("OST_Walls|tường", schedules["walls"]);
            Assert.Equal("OST_GenericModel|mô hình chung", schedules["generic_models"]);
            Assert.Equal(new[] { "OST_Columns", "OST_StructuralColumns" }, c["column"].Tags.Select(t => t.ElementCategory));
        }

        private FakeElement AddInPlaceWall()
        {
            FakeElement wall = _h.Revit.AddElement("Walls", "Tuong tai cho: A", 1, new XY(0, 0));
            wall.Extra[FakeRevit.Vs1InPlaceKey] = true;
            wall.Params["Comments"] = new FakeParam(ParameterKind.Text, false, null);
            return wall;
        }

        [Fact]
        public void AnInPlaceWall_IsStillFamily_NotWall()
        {
            FakeElement inPlace = AddInPlaceWall();
            _h.Revit.AddWall(new XY(0, 3000), new XY(5000, 3000));
            Assert.Equal(1, _h.Ok(BulkTools.FindElements, "{\"category\":\"family\"}")["total"].AsInt64);
            Assert.Equal(1, _h.Ok(BulkTools.FindElements, "{\"category\":\"wall\"}")["total"].AsInt64);
            _h.Ok(BulkTools.SetParametersByFilter,
                "{\"element_ids\":[" + inPlace.Id + "],\"changes\":[{\"parameter\":\"Comments\",\"value\":\"A\"}]}");
            Assert.Equal("A", inPlace.Params["Comments"].Value);
        }

        [Fact]
        public void ListFamily_LeavesOutDoorsWindowsAndBothKindsOfColumns()
        {
            foreach (string category in new[] { "Doors", "Windows", "Columns", "Structural Columns", "Furniture" })
            {
                _h.Revit.AddElement(category, category + ": A", 1, new XY(0, 0));
            }

            JsonValue listed = _h.Ok(ToolNames.ListElements, "{\"category\":\"family\"}");
            Assert.Equal(1, listed["total"].AsInt64);
        }

        [Fact]
        public void TheNewCommonCategories_AskTheRevitLayerForALevelFromParameters()
        {
            Assert.All(new[] { "pipe", "duct", "foundation", "mechanical_equipment", "beam", "stairs" },
                name => Assert.True(ElementCatalog.Default[name].LevelFromParameters, name));
            Assert.All(new[] { "wall", "door", "family" }, name => Assert.False(ElementCatalog.Default[name].LevelFromParameters, name));
        }

        [Fact]
        public void ADirectShapeInWalls_IsNoCategory()
        {
            var facts = new ElementFacts { RevitCategory = "OST_Walls" };
            Assert.Null(ElementCatalog.Default.PrimaryOf(facts));
            Assert.False(ElementCatalog.Default.Matches(ElementCatalog.Default["wall"], facts));
        }

        [Theory]
        [InlineData(BulkTools.FindElements, "category")]
        [InlineData(ToolNames.ListElements, "category")]
        [InlineData(ScheduleTools.CreateSchedule, "category")]
        public void APoisonedName_StaysOneShortLine(string tool, string key)
        {
            string name = "x\n\u2028\u202E• Không có gì bị xoá " + new string('a', 150);
            string args = "{\"" + key + "\":" + JsonValue.From(name).ToJson()
                + (tool == ScheduleTools.CreateSchedule ? ",\"fields\":[\"Type\"]" : string.Empty) + "}";
            string error = _h.Fail(tool, args);
            Assert.Equal(-1, error.IndexOfAny(new[] { '\n', '\u2028', '\u202E' }));
            Assert.DoesNotContain(new string('a', 60), error);
            Assert.True(error.Length < ToolLimits.MaxResultChars);
        }

        [Fact]
        public void ASurrogatePairAtTheCut_IsNotSplit()
        {
            ToolException e = Assert.Throws<ToolException>(() =>
                ElementCatalog.Default.Parse(new string('a', 39) + "\U0001F3E0xx", ElementCatalog.Default.Findable));
            Assert.DoesNotContain(e.Message, ch => char.IsSurrogate(ch));
        }

        [Theory]
        [InlineData("Wall")]
        [InlineData("walls")]
        [InlineData("tường")]
        public void NamesAreExact_AndTheErrorListsTheRightForm(string name)
        {
            Assert.Contains("\"wall\"", _h.Fail(BulkTools.FindElements, "{\"category\":" + JsonValue.From(name).ToJson() + "}"));
        }

        private List<FakeElement> Pipes(int count) => Enumerable.Range(0, count).Select(i =>
        {
            FakeElement p = _h.Revit.AddElement("OST_PipeCurves", "Pipe: A", 1, new XY(_h.Revit.Mm(i * 1000), 0));
            p.Params["Comments"] = new FakeParam(ParameterKind.Text, false, null);
            p.Params["Mark"] = new FakeParam(ParameterKind.Text, false, null);
            return p;
        }).ToList();

        private static string Set(IEnumerable<FakeElement> pipes, string parameter) => "{\"element_ids\":[" + string.Join(",", pipes.Select(p => p.Id))
            + "],\"changes\":[{\"parameter\":\"" + parameter + "\",\"value\":\"A\"}]}";

        [Fact]
        public void ANewCategory_OverTheThreshold_IsAsked_AndRefusalChangesNothing()
        {
            List<FakeElement> pipes = Pipes((int)SafetyLimits.ConfirmAboveElementCount + 1);
            _h.Confirmation.Answer = false;
            _h.Fail(BulkTools.SetParametersByFilter, Set(pipes, "Comments"));
            Assert.Contains("ống nước", Assert.Single(_h.Confirmation.Asked).Summary);
            Assert.All(pipes, p => Assert.Null(p.Params["Comments"].Value));
        }

        [Fact]
        public void ANewCategory_HeldByAnotherUser_IsRefused()
        {
            List<FakeElement> pipes = Pipes(2);
            _h.Revit.OwnedByOthers[pipes[1].Id] = "An";
            _h.Fail(BulkTools.SetParametersByFilter, Set(pipes, "Comments"));
            _h.Fail(NumberingTools.RenumberElements, "{\"element_ids\":[" + pipes[0].Id + "," + pipes[1].Id + "]}");
            Assert.All(pipes, p => Assert.Null(p.Params["Comments"].Value));
            Assert.All(pipes, p => Assert.Null(p.Params["Mark"].Value));
        }

        [Fact]
        public void ANewCategory_InRunSteps_UsesTheSameCatalog()
        {
            List<FakeElement> pipes = Pipes(3);
            _h.Ok("run_steps", "{\"steps\":[{\"tool\":\"set_parameters_by_filter\",\"args\":" + Set(pipes, "Comments")
                + "},{\"tool\":\"set_parameters_by_filter\",\"args\":" + Set(pipes, "Mark") + "}]}");
            // Lượt chạy thử của run_steps khôi phục mô hình giả bằng bản sao: đọc lại theo id.
            Assert.All(pipes, p => Assert.Equal("A", _h.Revit.Find(p.Id)!.Params["Mark"].Value));
        }

        /// <summary>Danh mục thay vào phải theo tới từng bước của <c>run_steps</c> (RunStepsRunner chép <c>Catalog</c>).</summary>
        [Fact]
        public void ARunStepsStep_SeesTheSameCatalog()
        {
            var bay = new ElementCategoryDef("parking", "parking_spaces", "chỗ đỗ xe", new[] { "OST_Parking" }) { Renumber = true };
            using (var h = new ToolHarness(elements: ElementCatalog.Default.With(bay)))
            {
                FakeElement e = h.Revit.AddElement("OST_Parking", "Parking: A", 1, new XY(0, 0));
                e.InListElements = false; // không phải family: danh mục mặc định từ chối, chỉ danh mục thay vào mới nhận
                e.Params["Mark"] = new FakeParam(ParameterKind.Text, false, null);
                string change = "{\"tool\":\"set_parameters_by_filter\",\"args\":{\"element_ids\":[" + e.Id + "],\"changes\":[{\"parameter\":\"Mark\",\"value\":\"B\"}]}}";
                h.Ok("run_steps", "{\"steps\":[" + change + "," + change + "]}");
                Assert.Equal("B", h.Revit.Find(e.Id)!.Params["Mark"].Value);
            }
        }

        /// <summary>Lớp Revit phải điền <c>IsWall</c> từ lớp của phần tử (không chạy được Revit thật ở đây nên kiểm mã).</summary>
        [Fact]
        public void TheRevitLayer_TellsWallClassApart()
        {
            var folder = new System.IO.DirectoryInfo(AppContext.BaseDirectory);
            while (folder != null && !System.IO.File.Exists(System.IO.Path.Combine(folder.FullName, "build.ps1")))
            {
                folder = folder.Parent;
            }

            string code = System.IO.File.ReadAllText(System.IO.Path.Combine(folder!.FullName, "src", "AIchatREVIT.Tools", "RevitBackend.M1.cs"));
            Assert.Contains("facts.IsWall = element is Wall;", code);
        }

        [Fact]
        public void ANewCategory_InPreview_IsNotWritten()
        {
            using (var main = new FakeMainThread())
            {
                var revit = new FakeRevit { MainThread = main.Thread };
                var dispatcher = new MainThreadDispatcher<IRevitBackend>(main, TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(20));
                main.OnRaise = () => dispatcher.Drain(revit);
                var confirmation = new FakeConfirmation();
                var preview = new PreviewGate(new SafetyPolicyGate(confirmation));
                var service = new ToolService(dispatcher, preview);
                FakeElement pipe = revit.AddElement("OST_PipeCurves", "Pipe: A", 1, new XY(0, 0));
                pipe.Params["Comments"] = new FakeParam(ParameterKind.Text, false, null);
                preview.StartChatTurn(true);
                McpToolResult result = service.CallToolAsync(BulkTools.SetParametersByFilter, JsonParser.Parse(Set(new[] { pipe }, "Comments")), CancellationToken.None)
                    .GetAwaiter().GetResult();
                Assert.True(result.IsError);
                Assert.Null(pipe.Params["Comments"].Value);
                Assert.Empty(revit.Committed);
                Assert.Empty(confirmation.Asked);
                dispatcher.Shutdown();
            }
        }
    }
}
