# Bàn giao: KB — khép lượt B (đợt nâng cấp 2)

Nhánh `rvt/m-khep-b`, tách từ GB (`ba98169`, `rvt/m-gop-b`). Máy cloud Linux, .NET SDK 10.0.405; không có Revit, không có Windows,
không chạy Claude Code thật. Không sửa mã: chỉ gộp hai nhánh test.

## Nhánh đã gộp

| Bước | Nhánh (tip) | Commit gộp | Chỗ chồng |
| --- | --- | --- | --- |
| 1 | `rvt/m4-test` (`8d94034`) | `82841b9` | không |
| 2 | `rvt/m5-test` (`5598abf`) | `6174b92` | không |
| 3 | `rvt/quy-tac-lam-viec` | không đổi gì ("Already up to date": cả hai nhánh test đã gộp `8ca39f6`) | không |

Cả hai nhánh test cùng tách từ GB và sửa file khác nhau (M4: `M4HardeningTests.cs`, `checklist-m4.md`; M5: `M5TestAttackTests.cs`,
`MGopBTests.cs`, `FakeRevit.M5.cs`, `checklist-m5.md`, mã M5), nên git gộp sạch, không phải gỡ chồng tay. Giữ đủ test của cả hai; không bỏ
test nào. Không có việc sửa nào thêm (cả hai bước test báo "không có lỗi ngoài phạm vi cho KB").

## `tools/list` trên commit cuối

Đo bằng `MGopBTests.ToolsList_DuLenhHaiDot_50Lenh_DungTenDungThuTu_DuoiTran` (MCP HTTP thật, net10.0): **50 lệnh** (48 lệnh Revit:
12 đọc, 36 ghi / xuất; + 2 skill), **77 776 / 80 000**, còn **2 224** (M4: 3 503, M5: 3 227). Bằng số của GB: hai bước test không đổi
mô tả lệnh nào.

## Kết quả build / test (máy cloud, trước CI)

- Build `src/AIchatREVIT.Addin` Release, `-p:RevitVersion=2024`, `2025`, `2026`, `2027`, `-p:EnableWindowsTargeting=true`: 0 cảnh báo, 0 lỗi.
- `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0): **2730 / 2730 qua**.
- `-p:AllTestFrameworks=true` (kiểm biên dịch net48, net8.0, net10.0): 0 cảnh báo, 0 lỗi.
- Node (`node --test "server/apps-script/test/*.test.js"`): **139 / 139 qua**.
- CI: xem mục "Kết quả CI" cuối file.

## Quyết định tự chọn

Không có quyết định mới. Giữ nguyên các quyết định của `m4-test.md` và `m5-test.md` (vd tường kính / xếp chồng bị M5 từ chối trước khi
ghi; ổ mạng ánh xạ bị bỏ qua).

## Con số chờ chủ dự án duyệt

Không có số mới.

## Việc cho MG / MT

Chép từ `m-gop-b.md`:

- `tests/AIchatREVIT.InstallerTest/test-installer.ps1`: kiểm gỡ cài đặt không xoá `Documents\AIchatREVIT\Xuat` (M2).
- Gom `OneLineText.Flatten` (K2) với phần làm sạch chữ trong `WriteIntent.ForExport` (M0) và `BulkText` (M1) về một hàm.
- Đọc lại `.xlsx` của M2 bằng bộ đọc bảng của N8: test chỗ giao nhau `TT/Gop/Dot2*.cs`.
- Nhật ký lệnh ghi thêm số file và thư mục rút gọn của lệnh xuất (M2, Quyết định tự chọn 10): sửa `CommandLog` / `ToolService`.
- Lịch sử trò chuyện (N7) không lưu nội dung file xuất: kiểm bằng test.
- Từ KA: `sheets` kèm `all_sheets: false` bị từ chối "not both" (quyết định tự chọn 5 của test M2; không phải lỗi).
- **MT:** nhóm `family` của `find_elements` (M1) và `list_elements` (đợt 1) gồm cả tấm kính, đố kính. Lượt B đã có tường kính (M4) nên
  số "family" trên mô hình có mặt tiền kính sẽ lớn; xem có tách khỏi `family` ở cả hai lệnh cùng lúc không. Cầu thang theo nét không
  nhắc khi đường đi quá dài (cần con số mới).
- **MT (điểm chủ dự án):** ngưỡng bậc sâu M3 là điểm chủ dự án chốt.
- Từ test M5, thử tay trên Revit thật (đã có trong `docs/checklist-m5.md`): tường có Location Line khác Centerline, tường kính và
  tường xếp chồng, ổ mạng ánh xạ, `GetSideFaces` tường nhiều lớp / mặt cong.

## Ghi chú cho MG

- Ngân sách `tools/list` còn **2 224** ký tự; MG gộp thêm NT: nếu NT thêm lệnh hoặc kéo dài mô tả thì phải đo lại, không còn chỗ cho
  lệnh mới nếu không rút mô tả. Không nâng trần 80 000.
- `FakeRevit` giữ `Types` trong ảnh chụp hoàn tác; `FakeRevit.NextElementId` dùng được khi cần nhắc phần tử sẽ tạo trong cùng lượt.

## Chưa kiểm được

- Chưa chạy trên Revit thật, chưa chạy test trên Windows (net48, net8.0 chỉ CI chạy; trên cloud chỉ kiểm biên dịch).
- Chưa thử Claude Code thật với 50 lệnh (77 776 ký tự mỗi lượt).

## Kết quả CI

CI xanh, run `48501953473` (job "Build và test (Windows)": success), commit mã cuối `eb61f38` (trước commit này chỉ sửa bàn giao).
Đọc từ log: `Total tests: 2730` ba lần (net48, net8.0, net10.0), Node `# pass 139`, `RESULT: all checks passed.`,
`UI snapshot exit=0 images=48`, bốn dòng `SIGNTEST` đều đạt. Không có lượt sửa theo CI, không chạy lại, không gặp treo net48 hay lỗi đo
thời gian đã biết.
