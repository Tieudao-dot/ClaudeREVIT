using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Tables;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Json;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tests.Tools;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.NghiemThu
{
    /// <summary>
    /// Nghiệm thu đợt N8 qua đường thật (khung chat, Claude Code giả, MCP HTTP 127.0.0.1 có Bearer, cổng an toàn, Revit giả):
    /// khung chat trống có gợi ý → bấm gợi ý "đặt cột theo bảng" → đính kèm file CSV toạ độ 12 cột → xem trước → chèn → gửi;
    /// Claude nhận bảng trong tin nhắn và gọi <c>place_columns</c> đúng toạ độ; "Làm lại câu trước" điền lại đúng câu, không
    /// gửi, nhắc Ctrl+Z đúng số bước. Lệnh dùng là lệnh có sẵn ở nhánh này (chưa có lệnh của N0–N3).
    /// </summary>
    public sealed class Nc8Tests
    {
        private static readonly (double X, double Y)[] Points =
        {
            (0, 0), (6000, 0), (12000, 0), (18000, 0),
            (0, 6000), (6000, 6000), (12000, 6000), (18000, 6000),
            (0, 12000.5), (6000, 12000.5), (12000, 12000.5), (18000, 12000.5),
        };

        [Fact]
        public async Task GoiY_DinhKemCsv12Cot_ClaudeDatCotDungToaDo_LamLaiNhacCtrlZ()
        {
            using (var rig = new NghiemThuRig())
            using (var temp = new TempDirectory())
            {
                // Add-in thật: PromptHost đưa tình trạng mô hình (dự án trống, hai tầng) và hộp chọn file vào khung chat.
                var tracker = new PromptModelTracker(ToolNames.TransactionPrefix);
                tracker.SetSnapshot(PromptModelSnapshot.FromCounts(0, 0, new[] { "Level 1", "Level 2" }));
                var picker = new PathPicker();
                rig.Chat.AttachPromptTools(tracker, picker);

                // 1. Khung chat trống: có gợi ý; bấm câu "đặt cột theo bảng" thì chỉ điền vào ô nhập.
                Assert.True(rig.Chat.ShowPromptSuggestions);
                PromptSuggestion fromTable = rig.Chat.PromptSuggestions.Single(s => s.Text.Contains("theo bảng toạ độ"));
                fromTable.UseCommand.Execute(null);
                Assert.Equal("Đặt cột ở Level 1 theo bảng toạ độ (mm) đính kèm bên dưới:", rig.Chat.InputText);
                Assert.Empty(rig.Revit.Committed);

                // 2. Đính kèm CSV kiểu Việt Nam (chấm phẩy, dấu phẩy thập phân, có BOM): xem trước rồi mới chèn.
                var csv = new StringBuilder("Tên;X (mm);Y (mm)\r\n");
                for (int i = 0; i < Points.Length; i++)
                {
                    csv.Append("C").Append(i + 1).Append(';').Append(Vn(Points[i].X)).Append(';').Append(Vn(Points[i].Y)).Append("\r\n");
                }

                picker.Path = Path.Combine(temp.Path, "toa-do-cot.csv");
                File.WriteAllText(picker.Path, csv.ToString(), new UTF8Encoding(true));
                rig.Chat.AttachTableCommand.Execute(null);
                await rig.Chat.CurrentTableRead;
                Assert.True(rig.Chat.HasPendingTable);
                Assert.Equal(ChatTexts.TablePreviewTitle("toa-do-cot.csv", 12, 3), rig.Chat.PendingTableTitle);
                rig.Chat.InsertTableCommand.Execute(null);
                string sent = rig.Chat.InputText;
                Assert.StartsWith("Đặt cột ở Level 1 theo bảng toạ độ (mm) đính kèm bên dưới:\n\n" + ChatTexts.TableIntro("toa-do-cot.csv", 12, 3), sent);
                Assert.Contains("| C9 | 0 | 12000.5 |", sent);
                Assert.Contains(ChatTexts.TableNotePrefix + ChatTexts.TableNoteDecimalComma, sent);

                // 3. Gửi. Claude giả nhắc lại tin nhắn nhận được (để kiểm bảng đi trong tin nhắn), đọc loại cột, đặt 12 cột theo bảng.
                JsonValue points = JsonValue.NewArray();
                foreach ((double x, double y) in Points)
                {
                    points.Append(JsonValue.NewObject().Add("x_mm", JsonValue.From(x)).Add("y_mm", JsonValue.From(y)));
                }

                Turn turn = await rig.SayAsync(
                    sent,
                    "@echo-stdin",
                    NghiemThuRig.Call(ToolNames.ListTypes, "{\"kind\":\"column\"}"),
                    NghiemThuRig.Call(ToolNames.PlaceColumns, JsonValue.NewObject()
                        .Add("level", "Level 1").Add("top_level", "Level 2").Add("column_type", "M_Rectangular Column: 457 x 457mm").Add("points", points)),
                    "@say Đã đặt 12 cột theo bảng.");

                Assert.Contains("| C1 | 0 | 0 |", turn.Answer.Text);
                Assert.Contains("| C12 | 18000 | 12000.5 |", turn.Answer.Text);
                Assert.Equal(new[] { "AIchatREVIT: place_columns" }, turn.Committed);
                Assert.Empty(turn.Asked); // 12 phần tử: dưới ngưỡng hỏi lại
                List<FakeElement> columns = rig.OnMain(r => r.Elements.Where(e => e.Category == "Columns").Select(e => e.Clone()).ToList());
                Assert.Equal(12, columns.Count);
                var expected = new HashSet<string>(Points.Select(p => Key(p.X, p.Y)));
                Assert.Equal(expected, new HashSet<string>(columns.Select(c => Key(rig.ToMm(c.Start.X), rig.ToMm(c.Start.Y)))));

                // Bảng nằm trong tin nhắn, không vào nhật ký lệnh.
                Assert.DoesNotContain(turn.Log, e => e.Arguments.Contains("C12"));
                Assert.False(rig.Chat.ShowPromptSuggestions);

                // Revit báo Transaction vừa ghi (như sự kiện DocumentChanged mà PromptHost nghe).
                tracker.OnTransactions(ModelChangeKind.Committed, turn.Committed);

                // 4. Làm lại câu trước: điền lại đúng câu đã gửi, không gửi, nhắc Ctrl+Z 1 lần.
                Assert.Equal(string.Empty, rig.Chat.InputText);
                rig.Chat.RedoLastCommand.Execute(null);
                Assert.Equal(sent, rig.Chat.InputText);
                Assert.False(rig.Chat.IsRunning);
                Assert.Equal(ChatTexts.RedoUndoHint(1), rig.Chat.PromptNotice);
                Assert.Single(rig.Revit.Committed); // không có lượt mới, không hoàn tác gì

                // Khách tự Ctrl+Z trong Revit: hết bước cần bỏ, bấm làm lại thì không còn câu nhắc.
                Assert.Equal("AIchatREVIT: place_columns", rig.Undo());
                tracker.OnTransactions(ModelChangeKind.Undone, new[] { "AIchatREVIT: place_columns" });
                rig.Chat.RedoLastCommand.Execute(null);
                Assert.False(rig.Chat.HasPromptNotice);
                Assert.Equal(0, rig.OnMain(r => r.Elements.Count(e => e.Category == "Columns")));
            }
        }

        [Fact]
        public async Task DanBangTuExcel_ThanhBangMarkdown_ClaudeNhanDung()
        {
            using (var rig = new NghiemThuRig())
            {
                Assert.True(rig.Chat.TryConvertPastedTable("X\tY\r\n0\t0\r\n6000\t0\r\n", out string markdown));
                Turn turn = await rig.SayAsync("Đặt cột theo bảng:\n\n" + markdown, "@echo-stdin");
                Assert.Contains("| X | Y |", turn.Answer.Text);
                Assert.Contains("| 6000 | 0 |", turn.Answer.Text);
                Assert.Empty(turn.Committed);
            }
        }

        private static string Vn(double value) => value.ToString(CultureInfo.InvariantCulture).Replace('.', ',');

        private static string Key(double x, double y) =>
            Math.Round(x, 1).ToString(CultureInfo.InvariantCulture) + "," + Math.Round(y, 1).ToString(CultureInfo.InvariantCulture);

        private sealed class PathPicker : ITablePicker
        {
            public string? Path { get; set; }

            public string? PickTableFile() => Path;
        }
    }
}
