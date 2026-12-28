using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using AIchatREVIT.Tests.Tools.Nc0;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Lv1Gop
{
    /// <summary>
    /// Bước test bước gộp LV1 (LV1-GOP-TEST, 11/12/2026), agent test chưa viết phần nào của đợt 1: các chỗ giao nhau mà bước gộp tạo ra.
    /// </summary>
    public sealed class LvGopTestTests
    {
        /// <summary>
        /// Rủi ro đã ghi ở bàn giao gộp: lượt chạy thử đo 0 phần tử thì kế hoạch rỗng và bước cuối không đối chiếu "tạo thừa". Đường thật chỉ có
        /// nếu một lệnh tạo mới khai 0 phần tử. Test này ép mọi lệnh tạo mới trong danh sách của run_steps tạo ra kế hoạch có ít nhất một phần tử
        /// khi chạy MỘT mình làm một bước (mẫu của <see cref="WriteToolSamples"/>).
        /// </summary>
        [Fact]
        public void EveryCreateStep_OfRunSteps_PlansAtLeastOneElement_SoTheOvershootCheckAlwaysRuns()
        {
            string[] creates = RunStepsCatalog.AllowedTools
                .Where(t => RunStepsCatalog.TryGet(t, out StepRule rule) && rule.Kind == StepKind.Create)
                .ToArray();
            Assert.True(creates.Length >= 20, "danh sách lệnh tạo mới ngắn bất thường: " + creates.Length);

            var empty = new List<string>();
            foreach (string tool in creates)
            {
                using (var h = new ToolHarness())
                {
                    Dictionary<string, string> samples = WriteToolSamples.Create(h.Revit);
                    Assert.True(samples.ContainsKey(tool), "thiếu mẫu cho " + tool);
                    long anchor = h.Revit.AddWall(new XY(900000, 900000), new XY(900500, 900000)).Id; // phần tử có sẵn cho bước sửa (bước sửa không vào kế hoạch)
                    string edit = "{\"tool\":\"set_parameter\",\"args\":{\"changes\":[{\"element_id\":" + anchor + ",\"parameter\":\"Comments\",\"value\":\"x\"}]}}";
                    string run = "{\"steps\":[{\"tool\":\"" + tool + "\",\"args\":" + samples[tool] + "}," + edit + "]}";
                    AIchatREVIT.Mcp.McpToolResult result = h.Call(RunStepsTools.RunSteps, run);
                    if (result.IsError)
                    {
                        empty.Add(tool + " (lỗi: " + Trim(result.Text) + ")");
                        continue;
                    }

                    JsonValue json = JsonParser.Parse(result.Text);
                    long planned = json["new_elements_planned"].AsInt64.GetValueOrDefault();
                    if (planned < 1)
                    {
                        empty.Add(tool + " (kế hoạch " + planned + ")");
                    }
                }
            }

            Assert.True(empty.Count == 0, "lệnh tạo mới có thể cho kế hoạch rỗng khi làm bước của run_steps:\n" + string.Join("\n", empty));
        }

        /// <summary>
        /// Câu lỗi "tầng trên không cao hơn tầng dưới" của cầu thang / lỗ mở phải nêu số ĐÚNG hệ đã dùng để so sánh (cao độ hình học), không phải
        /// <c>Level.Elevation</c> (số Revit hiển thị): nếu không câu lỗi tự mâu thuẫn ("3000 không cao hơn 1000") và Claude không sửa được.
        /// </summary>
        [Fact]
        public void LevelOrderErrors_QuoteTheGeometricElevations_TheSameOnesTheyCompare()
        {
            using (var h = new ToolHarness())
            {
                // B: Elevation 1000, hình học 9000. C: Elevation 3000, hình học 5000. Đỉnh C thấp hơn chân B thật.
                h.Revit.Levels.Clear();
                h.Revit.Levels.Add(new LevelInfo(1, "A", 0));
                h.Revit.Levels.Add(new LevelInfo(2, "B", h.Revit.Mm(1000)) { ProjectElevation = h.Revit.Mm(9000) });
                h.Revit.Levels.Add(new LevelInfo(3, "C", h.Revit.Mm(3000)) { ProjectElevation = h.Revit.Mm(5000) });

                string stairs = h.Fail(StairsTools.CreateStairs, "{\"base_level\":\"B\",\"top_level\":\"C\",\"start\":{\"x_mm\":0,\"y_mm\":0},\"direction_deg\":90}");
                Assert.Contains("\"C\" (5000 mm)", stairs);
                Assert.Contains("\"B\" (9000 mm)", stairs);
                Assert.DoesNotContain("(3000 mm)", stairs);
                Assert.DoesNotContain("(1000 mm)", stairs);

                string shaft = h.Fail("create_openings", "{\"openings\":[{\"kind\":\"shaft\",\"base_level\":\"B\",\"top_level\":\"C\",\"boundary\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":1000,\"y_mm\":0},{\"x_mm\":1000,\"y_mm\":1000},{\"x_mm\":0,\"y_mm\":1000}]}]}");
                Assert.Contains("\"C\" (5000 mm)", shaft);
                Assert.Contains("\"B\" (9000 mm)", shaft);
                Assert.DoesNotContain("(3000 mm)", shaft);
            }
        }

        /// <summary>
        /// Ba trần ký tự của <c>tools/list</c> và trần mô tả (chủ dự án chốt 11/12/2026; không nâng): nâng một hằng số trong
        /// <see cref="ToolListBudget"/> làm test đo vẫn xanh, nên phải ghim số ở đây. Nâng trần là việc phải hỏi chủ dự án, kèm sửa số này.
        /// </summary>
        [Fact]
        public void TheThreeToolListBudgets_ArePinned_RaisingOneNeedsTheOwnersApproval()
        {
            Assert.Equal(110000, ToolListBudget.EagerAllMax);
            Assert.Equal(24000, ToolListBudget.OnDemandEagerMax);
            Assert.Equal(180000, ToolListBudget.AllToolsMax);
            Assert.Equal(4096, ToolListBudget.DescriptionMax);
        }

        /// <summary>
        /// Phím Enter trên khung chat khi có thẻ hỏi: nuốt Enter ở mọi nút khác "Không" (Enter không bao giờ là Đồng ý). WPF không chạy được trên
        /// Linux, nên ghim đúng dạng câu lệnh: điều kiện không được bị vô hiệu hoá hay bỏ bớt một vế.
        /// </summary>
        [Fact]
        public void ThePaneSwallowsEnterOnEveryButtonThatIsNotDecline_AndEscapeDismissesTheCard()
        {
            string pane = System.IO.File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "ChatPane.xaml.cs"));
            Assert.Matches(new System.Text.RegularExpressions.Regex(
                @"if\s*\(e\.Key == Key\.Enter\s*&&\s*e\.OriginalSource is FrameworkElement source\s*&&\s*source\.DataContext is [\w.]*ApprovalChoiceViewModel choice\s*&&\s*!choice\.IsDecline\)\s*\{\s*e\.Handled = true;"), pane);
            Assert.Matches(new System.Text.RegularExpressions.Regex(
                @"if\s*\(e\.Key == Key\.Escape && !SkillSuggestionPopup\.IsOpen\)\s*\{\s*if \(ViewModel\.Approval\?\.Dismiss\(\) == true\)\s*\{\s*e\.Handled = true;"), pane);
            Assert.Matches(new System.Text.RegularExpressions.Regex(@"if \(!ViewModel\.IsApprovalPending\)\s*\{\s*return;"), pane);
        }

        private static string Trim(string text) => text.Length > 200 ? text.Substring(0, 200) : text;
    }
}
