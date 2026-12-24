# Tổng quan AIchatREVIT

Cập nhật 08/12/2026 (giai đoạn 0), 09/12/2026 (giai đoạn 1, bước đổi tên dự án thành AIchatREVIT, bước test giai đoạn 1, giai đoạn 2, bước test giai đoạn 2, giai đoạn 3, bước test giai đoạn 3, giai đoạn 4, bước test giai đoạn 4, giai đoạn 5, bước test giai đoạn 5, bước gộp giai đoạn 4, 5, 6; đợt nâng cấp 1, lượt 1: N0, N1, N2, N3, bước gộp G1, bước test N1, N2, N3 và bước khép K1; lượt 2: N4, N5, N6, bước gộp G2, bước test N4, N5, N6 và bước khép K2; lượt 3: N7, N8, N9, bước gộp G3, ba bước test và bước khép K3), 10/12/2026 (N10: gộp hai làn, xem trước trước khi chạy; đợt nâng cấp 2: M0 chỗ cắm và đường lệnh xuất, bước test M0, lượt A: M1, M2, M3 và bước gộp GA; lượt B: M4, M5 và bước gộp GB). Luồng chính giữ bảng tiến độ ở cuối file này.

## AIchatREVIT là gì

Add-in cho Autodesk Revit 2024–2027. Người dùng gõ yêu cầu bằng lời trong khung chat ngay trong Revit (vd "vẽ lưới trục
5 x 4 bước 6 m"); add-in chạy Claude Code (`claude.exe`) đã cài và đăng nhập trên máy; Claude Code gọi các lệnh Revit
qua một MCP server nhúng trong Revit để vẽ, sửa mô hình. Chỉ Claude Code nói chuyện với Anthropic; add-in không giữ
tài khoản hay mật khẩu.

## Các phần

```
Revit
 └─ AIchatREVIT.Addin        điểm vào, ribbon, đăng ký khung chat, đọc theme sáng / tối của Revit
     ├─ AIchatREVIT.Chat     khung chat WPF (dockable pane), cửa sổ, kiểu nút / ô nhập
     │   └─ AIchatREVIT.Chat.Core   view model, markdown, file theme, chữ giao diện, lịch sử trò chuyện theo file (History/),
     │                              đọc bảng CSV / .xlsx cho tin nhắn (Tables/) (không WPF, test được)
     ├─ AIchatREVIT.Agent    chạy claude.exe -p ẩn mỗi tin nhắn, đọc luồng JSON, giữ phiên, Dừng, đăng nhập / đăng xuất
     ├─ AIchatREVIT.Json     đọc / ghi JSON tự viết, dùng chung cho Agent và Mcp
     ├─ AIchatREVIT.Mcp      MCP server HTTP trên 127.0.0.1, cổng ngẫu nhiên, mã Bearer mỗi phiên
     └─ AIchatREVIT.Tools    phần gọi Revit API của 57 lệnh (14 đọc, 43 ghi / xuất), chạy trên luồng chính của Revit
         └─ AIchatREVIT.Tools.Core  lõi 57 lệnh: schema, kiểm tham số, hình học, hàng đợi sang luồng chính; nhóm lệnh đợt nâng cấp ở Groups/;
                                    cổng an toàn và cổng "Xem trước" bọc ngoài (SafetyPreview.cs, N10) (không Revit, test được)
     └─ AIchatREVIT.Skills   Skill vẽ: ba nhãn Default / You / Admin, nhập / xuất, Markdown ↔ .docx, lệnh MCP list_skills / read_skill (không Revit, test được)
     └─ AIchatREVIT.PdfReader chương trình phụ (.exe riêng) đọc chữ PDF cho thư mục dự án, dùng PdfPig; add-in chạy nó, không tham chiếu mã
     └─ AIchatREVIT.CadReader chương trình phụ (.exe riêng) đọc DWG, DXF cho thư mục dự án, dùng ACadSharp; add-in chạy nó, không tham chiếu mã
     └─ Đọc .rvt, .rfa trong thư mục dự án (việc A4): add-in mở ngầm một bản tạm bằng chính Revit đang chạy, rút chuẩn trình bày, rồi đóng không lưu
     └─ AIchatREVIT.Device   quản lý thiết bị: mã máy, phong bì có chữ ký của máy chủ Sheet, hỏi máy chủ ở luồng nền, trạng thái (không Revit, test được)
```

## Ba nền build, bốn đời Revit, một bộ mã

| Đời Revit | Nền .NET của Revit | Nền build của add-in | Gói Revit API lúc build |
| --- | --- | --- | --- |
| 2024 | .NET Framework 4.8 | `net48` | `Nice3point.Revit.Api.*` 2024.0.0 |
| 2025 | .NET 8 | `net8.0-windows` | 2025.0.2 |
| 2026 | .NET 8 | `net8.0-windows` | 2026.0.4 |
| 2027 | .NET 10 | `net10.0-windows` | 2027.0.0 |

- Bảng trên nằm ở một chỗ duy nhất: `build/Revit.props`. Chọn đời bằng `-p:RevitVersion=<đời>`.
- `Agent`, `Json`, `Mcp`, `Tools.Core`, `Skills` và `Chat.Core` không dính Revit hay WPF: build một lần (`netstandard2.0`) dùng chung cho cả ba nền.
- `Chat` (WPF) build ba nền một lần, dùng chung cho các đời cùng nền.
- `Addin` và `Tools` tham chiếu Revit API nên build riêng cho từng đời.
- Mỗi đời một bản add-in trong `out/Revit<đời>/`; bộ cài (giai đoạn 6) chép đúng bản vào từng đời Revit trên máy.

## Bộ cài

Một file `AIchatREVIT-Setup-<phiên bản>.exe` (Inno Setup 6, script ở `installer/`), làm ở giai đoạn 6. Cài theo từng
người dùng, không cần quyền admin, không ghi HKLM hay Program Files. Dò Revit 2024–2027 trên máy, tích sẵn đời tìm
thấy (đời đã có AIchatREVIT luôn được cập nhật cùng), chép nguyên `out/Revit<đời>/` vào
`%AppData%\Autodesk\Revit\Addins\<đời>\`. Kiểm Claude Code và chỉ đường cài
bằng trình cài chính thức của Anthropic (không đóng gói, không tự tải). Gỡ cài đặt chỉ xoá file đã chép (giữ skill,
cài đặt, nhật ký, lịch sử trò chuyện của khách). Chưa ký số; chỗ ký đã chuẩn bị (`docs/nang-cap/ky-so.md`, đợt N9): có
chứng thư thì `build.ps1` ký DLL của dự án, file cài và trình gỡ cài đặt; chạy được bằng Windows PowerShell 5.1 và PowerShell
7 (mật khẩu có dấu `"` thì dùng PowerShell 7).
Chi tiết: `docs/ban-giao/gd6.md`; kết quả test giai đoạn 6: `docs/ban-giao/gd6-test.md`.

## Kiểm tra

1. Test tự động (`tests/AIchatREVIT.Tests`): phần không dính Revit; trên Windows chạy trên cả net48, net8.0, net10.0.
2. CI trên Windows (GitHub Actions): build bốn đời, chạy test, lưu bản build làm artifact. Chủ dự án xem kết quả trên
   tab Actions và báo lại.
3. Thử tay trên Revit thật: chủ dự án làm theo `docs/checklist-gd<N>.md`; lượt cuối cho cả bản là
   `docs/checklist-gd7.md`.
4. Nghiệm thu tự động (giai đoạn 7, `tests/AIchatREVIT.Tests/NghiemThu/`): 8 kịch bản của kế hoạch, sáu tình huống lỗi và
   Skill vẽ chạy qua đường thật, chỉ Revit và Claude là bản giả.
5. Ảnh giao diện (xem trước, chưa phải Revit thật): CI vẽ khung chat ra PNG, artifact `AIchatREVIT-ui-<commit>`
   (`tests/AIchatREVIT.UiSnapshot`, bàn giao `docs/ban-giao/anh-giao-dien.md`).
6. Máy chủ quản lý thiết bị (`server/apps-script/`): test Node `node --test "server/apps-script/test/*.test.js"` chạy mã máy chủ
   với bản giả của dịch vụ Google.

## Tài liệu

- Quy tắc làm việc: `CLAUDE.md`
- Kế hoạch triển khai: `docs/ke-hoach-trien-khai.md`
- Bàn giao từng giai đoạn: `docs/ban-giao/gd<N>.md`
- Checklist thử tay: `docs/checklist-gd<N>.md`; đợt nâng cấp: `docs/checklist-nc<N>.md`
- Quản lý thiết bị: `docs/quan-ly-thiet-bi/` (`spec.md`, `ke-hoach.md`, `giao-thuc.md`, `huong-dan-chu-du-an.md`)
- Đợt nâng cấp: kế hoạch `docs/nang-cap/ke-hoach.md`, cách thêm lệnh `docs/nang-cap/cho-cam.md`, bàn giao
  `docs/ban-giao/nc<N>.md`, `nc-gop-<k>.md`, `nc-khep-<k>.md`; ký số `docs/nang-cap/ky-so.md`; ghi chú MCP server của
  Autodesk `docs/nang-cap/mcp-autodesk.md`
- Đợt nâng cấp 2: kế hoạch `docs/nang-cap-2/ke-hoach.md`, chỗ cắm `docs/nang-cap-2/cho-cam-m.md`, bàn giao
  `docs/ban-giao/m<k>.md`, `m<k>-test.md`, `m-gop-a.md`, `m-khep-a.md`, `m-gop-b.md`; checklist `docs/checklist-m<k>.md`

## Tiến độ

| Giai đoạn | Nội dung | Trạng thái (09/12/2026) |
| --- | --- | --- |
| 0 | Nền móng: solution ba nền, add-in rỗng, CI | Đã làm (`rvt/gd0-nen-mong`), đã test và sửa (`rvt/gd0-test`, xem `docs/ban-giao/gd0-test.md`); chờ chủ dự án xem CI và thử tay |
| 1 | Khung add-in và khung chat | Đã làm (`rvt/gd1-khung-chat`, xem `docs/ban-giao/gd1.md`); đã test và sửa (`rvt/gd1-test`, xem `docs/ban-giao/gd1-test.md`; CI Windows xanh cả ba nền, lần chạy `48191117464`); chờ chủ dự án thử tay (`docs/checklist-gd1.md`) |
| — | Đổi tên dự án thành AIchatREVIT trong mã và tài liệu | Đã làm (`rvt/doi-ten`, xem `docs/ban-giao/doi-ten.md`); đã kiểm ở bước test giai đoạn 1 |
| 2 | Kết nối Claude Code, đăng nhập, đăng xuất | Đã làm (`rvt/gd2-claude-code`, xem `docs/ban-giao/gd2.md`); đã test và sửa (`rvt/gd2-test`, xem `docs/ban-giao/gd2-test.md`; CI Windows xanh cả ba nền, lần chạy `48206909385`; tìm 14 lỗi, sửa 11, bỏ `--restricted` thay bằng `--settings {"disableAllHooks":true}`); chưa chạy với Claude Code thật; chờ chủ dự án thử tay (`docs/checklist-gd2.md`) |
| 3 | MCP server nhúng và 13 lệnh | Đã làm (`rvt/gd3-mcp`, xem `docs/ban-giao/gd3.md`; 13 lệnh đủ; CI Windows xanh cả ba nền, 549/549 mỗi nền, lần chạy `48216333018`); đã test và sửa (`rvt/gd3-test`, xem `docs/ban-giao/gd3-test.md`; tìm 16 lỗi, sửa 9: xoá đếm cả phần tử Revit xoá kèm, không sửa thông số của loại, cao độ theo `ProjectElevation`, Claude Code chờ lâu hơn add-in, câu trả lời lỗi không bị mất trên Windows; CI Windows xanh cả ba nền, 620/620 mỗi nền, lần chạy `48237172548`); chưa chạy trên Revit thật và với Claude Code thật; chờ chủ dự án thử tay (`docs/checklist-gd3.md`, thêm bước 10–13) |
| 4 | An toàn và hoàn tác | Đã làm (`rvt/gd4-an-toan`, xem `docs/ban-giao/gd4.md`): hỏi lại khi xoá hoặc đổi hơn 50 phần tử, từ chối ghi có lý do (workshared, chỉ đọc, family editor, chế độ sửa), nhật ký lệnh, màn hình lần chạy đầu, MCP tự dựng lại; đã test và sửa (`rvt/gd4-test`, xem `docs/ban-giao/gd4-test.md`; tìm 10 lỗi, sửa 10: bộ che chữ nhạy cảm treo với tham số dài (cả mẫu email chỉ chậm trên net48), hai Revit ghi nhật ký mất dòng, xoay file xoá nhầm file mới, nhật ký lộ tên tài khoản Windows, file cài đặt sửa tay được coi là đã đồng ý, `create_level` không đếm mặt bằng, lệnh khai sai cờ lách được cổng; CI Windows xanh cả ba nền, 754/754 mỗi nền, lần chạy `48253614891`); chưa chạy trên Revit thật; chờ chủ dự án thử tay (`docs/checklist-gd4.md`, thêm bước 2.5, 9.5, 9.6, 10.4) |
| 5 | Skill vẽ | Đã làm (`rvt/gd5-skill-ve`, xem `docs/ban-giao/gd5.md`): mục Skill vẽ trong khung chat, ba nhãn, tạo / thêm / sửa / xuất, gợi ý `/`, mở bằng Markdown / Word / PDF, hai skill mẫu, lệnh MCP `list_skills` / `read_skill`; CI Windows xanh 749/749 mỗi nền, lần chạy `48246703547`; PDF tạo được, đủ dấu tiếng Việt trên máy CI cả ba nền; đã test và sửa (`rvt/gd5-test`, xem `docs/ban-giao/gd5-test.md`; tìm 16 lỗi, sửa 15: Notepad gọi bằng đường dẫn đầy đủ, không đi theo symlink / junction, xuất thư mục hỏi trước khi ghi đè, bảng mã, gói Admin dùng SHA-256; CI Windows xanh 843/843 (net48 841/841), lần chạy `48253318487`); chưa thử trên Revit thật và với Claude Code thật; chờ chủ dự án thử tay (`docs/checklist-gd5.md`, thêm bước 12) |
| 6 | Bộ cài một file | Đã làm (`rvt/gd6-bo-cai`, luồng bộ cài chạy song song, xem `docs/ban-giao/gd6.md`); test giai đoạn 6 xong (`rvt/gd6-test`, `docs/ban-giao/gd6-test.md`, CI xanh); chờ chủ dự án thử tay (`docs/checklist-gd6.md`) |
| — | Gộp giai đoạn 4, 5, 6 | Đã làm (`rvt/gop-gd4-gd5-gd6`, xem `docs/ban-giao/gop-gd4-gd5-gd6.md`): gộp ba nhánh, test chỗ giao nhau (skill không nới an toàn, màn hình lần chạy đầu chặn cả lời gửi từ skill, MCP dựng lại đủ 13 + 2 lệnh, skill mẫu trong bộ cài, cài đè / gỡ giữ dữ liệu), PDF của skill chạy nền có nút Huỷ (lỗi 16 của bước test giai đoạn 5); tìm 7 lỗi, sửa 7; CI Windows xanh tại `45d0043` (lần chạy `48266789627`: net48 1023/1023, net8.0 và net10.0 1025/1025, thử cài đạt, PDF đạt cả ba nền); chưa thử trên Revit thật |
| 7 | Kiểm thử nghiệm thu | Đã làm (`rvt/gd7-kiem-thu`, xem `docs/ban-giao/gd7.md`): test tự động qua đường thật (Claude giả → MCP HTTP → cổng an toàn → nhật ký → Revit giả) cho 8 kịch bản, sáu tình huống lỗi, Skill vẽ; checklist thử cả bản `docs/checklist-gd7.md`; tìm 8 lỗi, sửa 7; CI Windows xanh tại `ad97f94` (lần chạy `48273538502`: 1054/1054 mỗi nền, thử cài đạt, PDF đạt cả ba nền); chưa thử trên Revit thật và với Claude Code thật. Bước test giai đoạn 7 (`rvt/gd7-test`, `docs/ban-giao/gd7-test.md`): cấy 16 lỗi vào mã sản phẩm: cả bộ test bắt 15 (lỗi còn lại không đổi hành vi), riêng test nghiệm thu bắt 12, nay 13 (thêm "lệnh chạy muộn khi Revit rảnh"); tìm và sửa 8 lỗi (xem bàn giao) |
| — | Test tổng thể và sửa một lượt | Đã làm (`rvt/test-tong`, xem `docs/ban-giao/test-tong.md`): bảng Điều kiện xong giai đoạn 0–7; tìm 11 lỗi, sửa 11 (quá ngữ cảnh báo nhầm hết hạn mức, đổi cao độ tầng bỏ sót phần tử có đỉnh gắn tầng, file quy tắc bị giữ, chờ thừa sau khi tắt Claude Code, nút Mở bằng, gốc 4 test chập chờn…); thêm `list_elements`, `move_elements`, `copy_elements` (16 lệnh) và ngưỡng cộng dồn 50 phần tử mỗi lượt chat; đã gộp `rvt/anh-giao-dien`; CI Windows xanh tại `d5d8791` (lần chạy `48284364637`: 1112/1112 mỗi nền, thử cài đạt, PDF đạt cả ba nền, 32 ảnh giao diện); chưa thử trên Revit thật (bước 6b `checklist-gd7.md`) |
| — | Quản lý thiết bị phần A (máy chủ Apps Script, Sheet) và E (hướng dẫn chủ dự án), mức 1 | Đã làm (`rvt/qltb-may-chu`, xem `docs/ban-giao/qltb-may-chu.md`); đã test (`rvt/qltb-may-chu-test`, xem `docs/ban-giao/qltb-may-chu-test.md`); chưa chạy trên Google thật |
| — | Quản lý thiết bị phần B (add-in) và C (bộ cài), mức 1 | Đã làm (`rvt/qltb-muc-1`, xem `docs/ban-giao/qltb-muc-1.md`): project `AIchatREVIT.Device`, thẻ và khoá ô nhập trong khung chat, bước lần chạy đầu, trang dữ liệu và báo gỡ trong bộ cài, test máy chủ trong CI, bản Apps Script gộp một file và hướng dẫn chủ dự án mở rộng; link web app và khoá công khai chưa điền (việc của chủ dự án); chưa chạy trên Revit thật và Google thật; đã test ở bước 17 (`rvt/qltb-test`, xem `docs/ban-giao/qltb-test.md`): sửa 4 lỗi, cấy 39 lỗi đều bị test bắt |
| — | Quản lý thiết bị phần D: skill `Admin` gán theo máy | Đã làm (`rvt/qltb-skill-admin`, xem `docs/ban-giao/qltb-skill-admin.md`): trang Skill, Gán skill và việc `goiSkill` trên máy chủ; add-in nhận danh sách có chữ ký, tải và ghi `skills-admin\`, chỉ nạp file khớp SHA-256, thẻ "Admin vừa thêm skill", khách xem rồi mới bật; chưa chạy trên Revit thật và Google thật; chờ bước test `rvt/qltb-skill-admin-test` |
| — | Đợt nâng cấp 1, lượt 1 (N0 chỗ cắm, N1 xoay / lật / phòng / lỗ mở, N2 dầm / mái / cầu thang, N3 view / sheet / bảng thống kê) | N0 đã làm và test (`rvt/nc0-cho-cam`, `rvt/nc0-test`); N1, N2, N3 làm song song (`rvt/nc1-xoay-phong-lo-mo`, `rvt/nc2-dam-mai-cau-thang`, `rvt/nc3-view-sheet-schedule`, mỗi đợt CI xanh); gộp G1 (`rvt/nc-gop-1`, xem `docs/ban-giao/nc-gop-1.md`): 28 lệnh Revit (7 đọc, 21 ghi) + 2 lệnh skill, `tools/list` 51 916 / 80 000 ký tự; test N1, N2, N3 (`rvt/nc1-test`, `rvt/nc2-test`, `rvt/nc3-test`, mỗi bước CI xanh) và khép K1 (`rvt/nc-khep-1`, xem `docs/ban-giao/nc-khep-1.md`: dời / sao chép / xoá một cửa kiểm cả tường chủ, test chung chặn chỗ xoá mới); chưa thử trên Revit thật (`docs/checklist-nc1.md`, `-nc2.md`, `-nc3.md`) |
| — | Đợt nâng cấp 1, lượt 2 (N4 kích thước / tag, N5 kiểm lỗi mô hình, N6 ảnh view / đường nét CAD) | N4, N5, N6 làm song song từ cuối K1 (`rvt/nc4-kich-thuoc-tag`, `rvt/nc5-kiem-loi`, `rvt/nc6-anh-cad`, mỗi đợt CI xanh); gộp G2 (`rvt/nc-gop-2`, xem `docs/ban-giao/nc-gop-2.md`): 33 lệnh Revit (10 đọc, 23 ghi) + 2 lệnh skill, `tools/list` 60 584 / 80 000 ký tự; test chỗ giao nhau ở `tests/AIchatREVIT.Tests/Gop/NcGop2Tests.cs`; test N4, N5, N6 (`rvt/nc4-test`, `rvt/nc5-test`, `rvt/nc6-test`, mỗi bước CI xanh) và khép K2 (`rvt/nc-khep-2`, xem `docs/ban-giao/nc-khep-2.md`: kết quả lệnh luôn là JSON hợp lệ khi quá trần, hộp hỏi giữ tên trên một dòng, nhận số nguyên `100.0` / `1e2`); chưa thử trên Revit thật (`docs/checklist-nc4.md`, `-nc5.md`, `-nc6.md`) |
| — | Đợt nâng cấp 1, lượt 3, làn khung chat (N7 lịch sử trò chuyện theo từng file, N8 gợi ý câu lệnh / Làm lại câu trước / đính kèm bảng, N9 chuẩn bị ký số và ghi chú MCP Autodesk) | N7, N8, N9 làm song song từ cuối 17c (`rvt/nc7-lich-su`, `rvt/nc8-goi-y-lam-lai-bang`, `rvt/nc9-ky-so`, mỗi đợt CI xanh); gộp G3 (`rvt/nc-gop-3`, xem `docs/ban-giao/nc-gop-3.md`): test chỗ giao nhau `Gop/NcGop3Tests.cs`, lời văn lần chạy đầu bản 2 (chỉ N7 tăng), gỡ cài đặt giữ lịch sử; ba bước test (`rvt/nc7-test`, `rvt/nc8-test`, `rvt/nc9-test`) và khép K3 (`rvt/nc-khep-3`, `docs/ban-giao/nc-khep-3.md`: mã phiên `--resume` một quy tắc chung `ClaudeSessionId`, gợi ý câu lệnh nghe đóng file theo `DocumentClosed` như lịch sử); việc còn lại cho N10 ghi trong bàn giao K3; chưa thử trên Revit thật (`docs/checklist-nc7.md`, `-nc8.md`, `-nc9.md`) |
| — | Đợt nâng cấp 1, N10: gộp hai làn (K2 + K3) và "Xem trước" trước khi chạy | Đang làm (`rvt/nc10-xem-truoc`, xem `docs/ban-giao/nc10.md`): phần gộp (chỗ chồng ở `SafetyServices.Guard`, `build.ps1`, README…; Transaction bên trong của lệnh cầu thang không mang tiền tố để câu nhắc Ctrl+Z đếm một bước; test chỗ giao nhau `Gop/NcGop4Tests.cs`; 35 lệnh MCP) CI xanh; phần xem trước: nút "Xem trước" cạnh nút Gửi (mặc định tắt), cổng `PreviewGate` bọc ngoài cổng an toàn chặn mọi lệnh ghi và ghi lại ý định, thẻ "Sẽ làm" với Làm thật / Thôi; chưa thử trên Revit thật, chưa thử Claude Code thật (`docs/checklist-nc10.md`) |
| — | Đợt nâng cấp 1, test tổng thể (NT) | Đã làm (`rvt/nc-test-tong`, xem `docs/ban-giao/nc-test-tong.md`, báo cáo `docs/nang-cap/bao-cao.md`): 12 test chỗ giao nhau (`NghiemThu/NcTongTests.cs`), sửa 3 lỗi (thẻ "Sẽ làm" đóng khi đổi file, đếm đủ bước quá 1 000 lệnh ghi, lượt "Lưu cách vẽ vừa rồi" không hiện thẻ rỗng); 2146/2146; 35 lệnh MCP, `tools/list` 60 604 / 80 000; chưa chạy trên Revit thật |
| — | Đợt nâng cấp 2, M0: chỗ cắm và đường lệnh xuất | Đã làm (`rvt/m0-cho-cam`, xem `docs/ban-giao/m0.md`): năm chỗ giữ `// m1:` … `// m5:`, hai cách mở bước của lệnh xuất (`Export`, `ExportTemporaryTransaction`), thư mục xuất `Documents\AIchatREVIT\Xuat`, hỏi trước khi xuất lớn, `list_types` đọc tường kính / đố; đã test (`rvt/m0-test`, xem `docs/ban-giao/m0-test.md`, commit cuối là KM0); chưa thử trên Revit thật (`docs/checklist-m0.md`) |
| — | Đợt nâng cấp 2, lượt A (M1 sửa hàng loạt / đánh số, M2 xuất PDF / DWG / IFC / Excel, M3 cầu thang xoắn / theo nét) | M1, M2, M3 làm song song từ KM0 (`rvt/m1-sua-hang-loat`, `rvt/m2-xuat-ban`, `rvt/m3-cau-thang`, mỗi đợt CI xanh); gộp GA (`rvt/m-gop-a`, xem `docs/ban-giao/m-gop-a.md`): gộp thêm N10 của đợt 1, 42 lệnh Revit (11 đọc, 31 ghi / xuất) + 2 lệnh skill, `tools/list` 70 977 / 80 000 ký tự, nút "Thư mục xuất", test chỗ giao nhau `Gop/MGopATests.cs`; chờ test M1, M2, M3 và khép KA; chưa thử trên Revit thật (`docs/checklist-m1.md`, `-m2.md`, `-m3.md`) |
| — | Đợt nâng cấp 2, lượt B (M4 tường kính / mái đùn / đường phân phòng, M5 đặt family gắn chủ / tìm và nạp family từ thư viện) | M4, M5 làm song song từ KA (`rvt/m4-tuong-kinh-mai-phong`, `rvt/m5-dat-family`, mỗi đợt CI xanh); gộp GB (`rvt/m-gop-b`, xem `docs/ban-giao/m-gop-b.md`): 48 lệnh Revit (12 đọc, 36 ghi / xuất) + 2 lệnh skill, `tools/list` 77 776 / 80 000 ký tự, số lần nạp family đếm lại mỗi tin nhắn, test chỗ giao nhau `Gop/MGopBTests.cs`; chờ test M4, M5 và khép KB; chưa thử trên Revit thật (`docs/checklist-m4.md`, `-m5.md`) |
| — | Hai đợt nâng cấp gộp làm một (MG) | Đã làm (`rvt/m-gop-cuoi`, xem `docs/ban-giao/m-gop-cuoi.md`): gộp `rvt/nc-test-tong` với `rvt/m-khep-b`; 48 lệnh Revit (12 đọc, 36 ghi / xuất) + 2 lệnh skill, `tools/list` 77 776 / 80 000; một hàm làm sạch chữ (`OneLineText.Flatten`); nhật ký ghi số file và thư mục rút gọn của lệnh xuất; thử cài kiểm `Documents\AIchatREVIT\Xuat` còn nguyên; test chỗ giao nhau `Gop/Dot2Tests.cs`; chưa chạy trên Revit thật |
| — | Test cuối đợt nâng cấp 2 (MT) | Đã làm (`rvt/m-test-tong`, xem `docs/ban-giao/m-test-tong.md` và `docs/nang-cap-2/bao-cao.md`): thử phá chỗ giao nhau `Gop/MtTests.cs`; cấy 46 lỗi (41 bắt ngay, 2 lỗ hổng test đã vá); nhóm `family` bỏ tấm kính và đố; `tools/list` 77 776 / 80 000; chưa chạy trên Revit thật |
| — | Đợt cải thiện UX (nhóm A–E: Cài đặt, đăng nhập / cài ngầm / đăng xuất, model và mức suy nghĩ, kiểm tra hệ thống và gói báo lỗi, lời chào, thẻ hết hạn, nhắc hạn mức, tiến độ và nút Dừng) | Đã làm và test (`rvt/ux-may-chu`, `rvt/ux-agent`, `rvt/ux-giao-dien`, `rvt/ux-tien-do`, `rvt/ux-test`, khép `rvt/ux-khep`; xem `docs/ban-giao/ux-*.md` và báo cáo `docs/ban-giao/ux-bao-cao.md`); chưa thử trên Windows / Revit thật (`docs/checklist-cai-dat.md`) |
| — | Test toàn bộ cuối chuỗi (TTB) | Đã làm (`rvt/test-toan-bo`, xem `docs/ban-giao/test-toan-bo.md`): chạy lại cả chuỗi trên `rvt/ux-khep` (build bốn đời 0 cảnh báo, 3172 test mỗi nền, Node 146, `tools/list` 50 lệnh 77 776 / 80 000); cấy 43 lỗi (31 bị bắt ngay, 2 lỗ hổng test đã vá, 1 tương đương, 9 lỗi tài liệu / bí mật / mạng bị test mới bắt); sửa đoạn Trạng thái README; thêm `Gop/TtbTests.cs`; CI `48548016174` xanh lượt đầu, bộ cài `AIchatREVIT-Setup-0.0.1.exe` 2,7 MB (chưa ký); không còn lỗi nặng; chưa chạy trên Revit thật, chưa thử Claude Code thật |
| — | Đợt nâng cấp lệnh vẽ, đợt 1, luồng L1 "Z và loại" (LV1-L1) | Đã làm (`rvt/lv1-l1-z-loai`, xem `docs/ban-giao/lv1-l1.md`): lệnh mới `create_type` (nhân bản loại tường / sàn / mái / trần, đặt lớp và vật liệu, mẫu Tường 220 và 110) và `create_material`; bộ tham số Z (tầng chân / đỉnh, lệch chân / đỉnh, cao tự do) cho `create_walls` (kèm tường cong, vẽ theo mép), `create_floor` (kèm lỗ, dốc), `place_columns`, `create_beams` (dầm dốc), `create_stairs` (nhiều tầng, lan can, khoét sàn); `list_types`, `get_model_info`, `list_elements` / `find_elements` đọc được lớp cấu tạo, ngữ cảnh và hộp bao Z; sửa lỗi nhẹ của bước test LV1-0 (file cấu hình MCP thứ hai); 50 lệnh Revit (12 đọc, 38 ghi / xuất) + 2 lệnh skill; chưa chạy trên Revit thật (`docs/checklist-lv1.md`, phần L1) |
| — | Đợt nâng cấp lệnh vẽ, luồng L3 "Nhìn 3D" (LV1-L3) | Đã làm (`rvt/lv1-l3-nhin-3d`, xem `docs/ban-giao/lv1-l3.md`): `set_view_3d` (ghi view), `inspect_element` (đọc), `get_view_image` nhiều góc (`angles`), `create_views` 3D đặt sẵn (`angle`); 50 lệnh Revit (13 đọc, 37 ghi / xuất) + 2 lệnh skill, `tools/list` 84 083 ký tự khi nạp hết; chưa chạy trên Revit thật (`docs/checklist-lv1.md`, phần Luồng L3) |
| — | Đợt nâng cấp lệnh vẽ, luồng "Gộp bước" (LV1-RS) | Đã làm (`rvt/lv1-rs-run-steps`, xem `docs/ban-giao/lv1-rs.md`): lệnh `run_steps` (2 đến 40 bước, một `TransactionGroup`, cả nhà một Ctrl+Z, lỗi / Không / Dừng thì hoàn tác cả nhóm; một thẻ kế hoạch cho phần tạo mới, xoá và sửa vẫn hỏi; Xem trước hiện từng bước); thời gian khách đọc thẻ không tính vào hạn chờ lệnh; đối chiếu tạo thừa theo id; 53 lệnh Revit (13 đọc, 40 ghi / xuất) + 2 lệnh skill; chưa chạy trên Revit thật (`docs/checklist-lv1.md`, phần RS) |
| — | Đợt nâng cấp lệnh vẽ, luồng L2 "Thông minh" (LV1-L2) | Đã làm (`rvt/lv1-l2-thong-minh`, xem `docs/ban-giao/lv1-l2.md`): lệnh mới `create_room_layout` (tường, sàn, phòng từ danh sách phòng chữ nhật, gộp tường chung, thẻ kế hoạch), `place_openings_by_room`, `resolve_points`, `create_ceiling`; nâng cấp `place_door_window` (từ cuối tường, theo điểm, chiều mở), `list_rooms` (biên, phòng kề), `create_rooms` (tự động); số Z theo cao độ hình học thật của tầng; khoét sàn của cầu thang tính là sửa sàn có sẵn; hình học thuần ở `Tools.Core/Layout/` có test thuộc tính; chưa chạy trên Revit thật (`docs/checklist-lv1.md`, phần L2) |
| — | Đợt nâng cấp lệnh vẽ, đợt 1, bước gộp (LV1-GOP) | Đã làm (`rvt/lv1-gop`, xem `docs/ban-giao/lv1-gop.md`): gộp nền, AT, L1, L3, TB, L2, RS, HT; sửa các điểm nối (thẻ hỏi ảnh nêu số ảnh, tài liệu chỉ đọc báo lỗi trước khi hỏi, hộp cắt đảo góc bị từ chối, Esc / Enter trên thẻ, thẻ hỏi chen lên thẻ thông báo, bỏ cửa sổ Giới thiệu, cao độ hình học thay hiệu `Level.Elevation`, lời dặn `run_steps`, `run_steps` nhận ba lệnh L2, câu báo hoàn tác không mất); 57 lệnh Revit (14 đọc, 43 ghi / xuất) + 2 lệnh skill; chưa chạy trên Revit thật (`docs/checklist-lv1.md`) |
| — | Vẽ shop, việc A2: skill khung quy trình shop | Đã làm (`rvt/ve-shop-a2`, xem `docs/ban-giao/ve-shop-a2.md`): skill `ve-shop` tám bước ở `docs/ve-shop/skill/`, không ghi số liệu, lấy quy cách từ quy tắc dự án; người dùng tự thêm ở mục Skill vẽ (chưa vào bộ cài); không lệnh mới; chưa chạy trên Revit thật và Claude Code thật (`docs/checklist-ve-shop-a2.md`) |
| — | Vẽ shop, việc A1: danh mục loại phần tử mở | Đã làm (`rvt/ve-shop-a1`, xem `docs/ban-giao/ve-shop-a1.md`); chưa chạy trên Revit thật (`docs/checklist-ve-shop-a1.md`) |
| — | Vẽ shop, việc B2: chỗ cắm gói lệnh | Đã làm (`rvt/ve-shop-b2`, xem `docs/ban-giao/ve-shop-b2.md`, `docs/ve-shop/goi-lenh.md`); gói shop chưa có lệnh, hành vi như trước; chưa chạy trên Revit thật và Claude Code thật (`docs/checklist-ve-shop-b2.md`) |
| — | Vẽ shop, việc A8: bộ bản vẽ và lần sửa | Đã làm (`rvt/ve-shop-a8`, xem `docs/ban-giao/ve-shop-a8.md`): `create_revisions`, `list_revisions`, `export_shop_set` trong gói shop; chưa chạy trên Revit thật (`docs/checklist-ve-shop-a8.md`) |
| — | Vẽ shop, việc A7: dò va chạm | Đã làm (`rvt/ve-shop-a7`, xem `docs/ban-giao/ve-shop-a7.md`): lệnh chỉ đọc `check_3d` trong gói shop, kể cả file liên kết; chưa chạy trên Revit thật (`docs/checklist-ve-shop-a7.md`) |
| — | Vẽ shop, việc B2: chỗ cắm gói lệnh | Đã làm (`rvt/ve-shop-b2`, xem `docs/ban-giao/ve-shop-b2.md`, `docs/ve-shop/goi-lenh.md`); file ngoài dự án thì hành vi như trước; lệnh của gói do các việc sau thêm (A5 đã có); chưa chạy trên Revit thật và Claude Code thật (`docs/checklist-ve-shop-b2.md`) |
| — | Vẽ shop, việc A5: bản vẽ 2D | Đã làm (`rvt/ve-shop-a5`, xem `docs/ban-giao/ve-shop-a5.md`): bảy lệnh trong gói shop và nâng create_views, create_dimensions, tag_elements; chưa chạy trên Revit thật (`docs/checklist-ve-shop-a5.md`) |
| — | Vẽ shop, việc A6: đánh số và bảng vật tư | Đã làm (`rvt/ve-shop-a6`, xem `docs/ban-giao/ve-shop-a6.md`): bốn lệnh trong gói shop, `renumber_elements` và tag mở rộng; chưa chạy trên Revit thật (`docs/checklist-ve-shop-a6.md`) |
| — | Vẽ shop, việc B2: chỗ cắm gói lệnh | Đã làm (`rvt/ve-shop-b2`, xem `docs/ban-giao/ve-shop-b2.md`, `docs/ve-shop/goi-lenh.md`); gói shop chưa có lệnh, hành vi như trước; chưa chạy trên Revit thật và Claude Code thật (`docs/checklist-ve-shop-b2.md`) |
| — | Vẽ shop: chặn lệnh ghi khi đổi file | Đã làm (`rvt/ve-shop-doi-file`, xem `docs/ban-giao/ve-shop-doi-file.md`); chưa chạy trên Revit thật (`docs/checklist-ve-shop-doi-file.md`) |
| — | Vẽ shop, việc A9: đọc góp ý trên PDF | Đã làm (`rvt/ve-shop-a9`, xem `docs/ban-giao/ve-shop-a9.md`): `read_project_files` trả góp ý (ghi chú, đánh dấu) kèm trang, tờ, trạng thái; bản sao lưu Revit không vào danh sách; không lệnh mới; chưa thử với PDF của phần mềm thật (`docs/checklist-ve-shop-a9.md`) |
| — | Vẽ shop, việc B1: danh sách tờ, sổ trình duyệt, tự kiểm | Đã làm (`rvt/ve-shop-b1`, xem `docs/ban-giao/ve-shop-b1.md`): bốn lệnh trong gói shop, file dữ liệu riêng mỗi dự án; chưa chạy trên Revit thật (`docs/checklist-ve-shop-b1.md`) |
| — | Vẽ shop: sửa nhỏ và gom tài liệu | Đã làm (`rvt/ve-shop-sua-nho`, xem `docs/ban-giao/ve-shop-sua-nho.md`); chờ duyệt ở `docs/ve-shop/cho-duyet.md`, thử tay `docs/ve-shop/thu-tay.md`; chưa chạy trên Revit thật |
