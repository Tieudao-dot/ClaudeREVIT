using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Tests.Tools;
using AIchatREVIT.Tests.Tools.M2;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.NghiemThu
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M2 (xuất bản): các kịch bản nghiệm thu của kế hoạch, nối tiếp trên một mô hình, qua đủ đường khung chat
    /// → Claude giả (tiến trình thật) → MCP HTTP → hàng đợi → cổng an toàn thật → Revit giả. Lệnh xuất không đổi mô hình, không thêm
    /// bước hoàn tác; file nằm trong thư mục Documents giả của Revit giả (xoá khi xong).
    /// </summary>
    public sealed class M2Tests
    {
        [Fact]
        public async Task InPdf_XuatDwg_XuatIfc_XuatExcel_NoiTiepTrenMotMoHinh()
        {
            using (var temp = new Tools.M0.M0TempFolder())
            using (var rig = new NghiemThuRig())
            {
                rig.Revit.ExportBaseFolder = temp.Sub("Documents");
                Directory.CreateDirectory(rig.Revit.ExportBaseFolder);
                rig.OnMain(r =>
                {
                    M2TestModel.Sheets(r, 5);
                    r.AddElement("Doors", "0915 x 2134mm");
                    r.AddElement("Doors", "0915 x 2134mm");
                    r.AddElement("Rooms", "Phòng khách");
                    r.Nc3AddSchedule("Door Schedule", Nc3ScheduleCategory.Doors);
                    r.Nc3AddSchedule("Room Schedule", Nc3ScheduleCategory.Rooms);
                    return 0;
                });
                string model = rig.OnMain(r => r.Fingerprint());
                int undo = rig.OnMain(r => r.UndoSteps);

                // 1. "In tất cả sheet ra PDF": một file PDF gộp, không hỏi (5 sheet, dưới ngưỡng hỏi).
                Turn pdf = await rig.SayAsync(
                    "In tất cả sheet ra PDF",
                    NghiemThuRig.Call(ViewTools.ListViews, "{\"kind\":\"sheet\"}"),
                    NghiemThuRig.Call(ExportSheetTools.ExportSheets, "{\"format\":\"pdf\",\"all_sheets\":true}"),
                    "@say Đã in 5 sheet ra một file PDF.");
                Assert.Empty(pdf.Asked);
                Assert.Equal(new[] { "AIchatREVIT: export_sheets" }, pdf.Committed);
                JsonValue pdfResult = pdf.Tool(ExportSheetTools.ExportSheets).Json;
                Assert.Equal(new[] { "Project1.pdf" }, M2TestModel.FileNames(pdfResult));
                Assert.True(File.Exists(Path.Combine(M2TestModel.FullFolder(rig.Revit, pdfResult), "Project1.pdf")));
                Assert.Contains(pdf.Log, e => e.Tool == ExportSheetTools.ExportSheets);

                // 2. "Xuất DWG sheet A101 đến A105": năm file DWG, mỗi sheet một file.
                Turn dwg = await rig.SayAsync(
                    "Xuất DWG sheet A101 đến A105",
                    NghiemThuRig.Call(ExportSheetTools.ExportSheets, "{\"format\":\"dwg\",\"sheets\":[\"A101\",\"A102\",\"A103\",\"A104\",\"A105\"]}"),
                    "@say Đã xuất 5 file DWG.");
                Assert.Empty(dwg.Asked);
                JsonValue dwgResult = dwg.Tool(ExportSheetTools.ExportSheets).Json;
                Assert.Equal(5, dwgResult["files"].Items.Count);
                Assert.Equal("A101 - Mat bang tang 1.dwg", M2TestModel.FileNames(dwgResult)[0]);
                Assert.NotEqual(pdfResult["folder"].AsString, dwgResult["folder"].AsString);

                // 3. "Xuất IFC cả mô hình": luôn hỏi; Có thì một file IFC, Transaction tạm được huỷ.
                Turn ifc = await rig.SayAsync(
                    "Xuất IFC cả mô hình",
                    NghiemThuRig.Call(ExportIfcTools.ExportIfc, "{}"),
                    "@say Đã xuất file IFC.");
                WriteIntent asked = Assert.Single(ifc.Asked);
                Assert.Equal(WriteScope.ExportTemporaryTransaction, asked.Scope);
                Assert.Equal("Xuất mô hình ra IFC (IFC2x3 Coordination View 2.0).", asked.Summary);
                Assert.Equal(new[] { "Project1.ifc" }, M2TestModel.FileNames(ifc.Tool(ExportIfcTools.ExportIfc).Json));
                Assert.Empty(ifc.RolledBack);

                // 4. "Xuất bảng thống kê cửa và phòng ra Excel": một file, hai trang.
                Turn excel = await rig.SayAsync(
                    "Xuất bảng thống kê cửa và phòng ra Excel",
                    NghiemThuRig.Call(ViewTools.ListViews, "{\"kind\":\"schedule\"}"),
                    NghiemThuRig.Call(ExportScheduleTools.ExportSchedules, "{\"schedules\":[\"Door Schedule\",\"Room Schedule\"],\"name\":\"Thong ke cua va phong\"}"),
                    "@say Đã xuất file Excel.");
                Assert.Empty(excel.Asked);
                JsonValue excelResult = excel.Tool(ExportScheduleTools.ExportSchedules).Json;
                Assert.Equal(new[] { "Thong ke cua va phong.xlsx" }, M2TestModel.FileNames(excelResult));
                M2XlsxReader book = M2XlsxReader.Open(Path.Combine(M2TestModel.FullFolder(rig.Revit, excelResult), "Thong ke cua va phong.xlsx"));
                Assert.Equal(new[] { "Door Schedule", "Room Schedule" }, book.SheetNames);
                Assert.Equal(2, book.Cells(0).Count(c => c.Text == "0915 x 2134mm"));
                Assert.Contains(book.Cells(1), c => c.Text == "Phòng khách");

                // Không lệnh xuất nào đổi mô hình hay thêm bước hoàn tác.
                Assert.Equal(model, rig.OnMain(r => r.Fingerprint()));
                Assert.Equal(undo, rig.OnMain(r => r.UndoSteps));
                Assert.Null(rig.Undo());
            }
        }

        [Fact]
        public async Task In25Sheet_HoiTruoc_BamKhong_KhongXuatGi()
        {
            using (var temp = new Tools.M0.M0TempFolder())
            using (var rig = new NghiemThuRig())
            {
                rig.Revit.ExportBaseFolder = temp.Sub("Documents");
                Directory.CreateDirectory(rig.Revit.ExportBaseFolder);
                rig.OnMain(r =>
                {
                    M2TestModel.Sheets(r, 25);
                    return 0;
                });
                rig.Confirmation.Answer = false;

                Turn turn = await rig.SayAsync(
                    "In 25 sheet ra PDF",
                    NghiemThuRig.Call(ExportSheetTools.ExportSheets, "{\"format\":\"pdf\",\"all_sheets\":true}"),
                    "@say-last");
                WriteIntent asked = Assert.Single(turn.Asked);
                Assert.Equal(25, asked.ExportItems);
                Assert.Equal("Xuất 25 sheet ra PDF.", asked.Summary);
                Assert.True(turn.Tool(ExportSheetTools.ExportSheets).IsError);
                Assert.Contains(ExportErrors.ExportDeclined, turn.Tool(ExportSheetTools.ExportSheets).Text, StringComparison.Ordinal);
                Assert.Empty(turn.Committed);
                Assert.Empty(M2TestModel.AllFiles(rig.Revit));
                Assert.False(Directory.Exists(Path.Combine(rig.Revit.ExportBaseFolder, "AIchatREVIT")));
            }
        }
    }
}
