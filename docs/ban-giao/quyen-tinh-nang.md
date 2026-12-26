# Bàn giao: quyền "Thư mục dự án" theo máy (chặng 2)

Kế hoạch: `docs/quyen-tinh-nang/ke-hoach.md`; chốt và câu chữ chờ duyệt: `docs/quyen-tinh-nang/cho-duyet.md`; thử tay:
`docs/checklist-quyen-tinh-nang.md`. Nhánh `rvt/quyen-tinh-nang`.

## Đã làm

- **Giao thức:** `may.tinhNang` (`giao-thuc.md` mục 5.6). Không đổi số `v`.
- **Máy chủ (bản 1.1.0):** trang "Tính năng" (`server/apps-script/src/TinhNang.js`), ô tick chỉ chèn vào dòng được thêm,
  nhật ký "Đổi quyền tính năng"; bản gộp đã sinh lại.
- **Add-in:**
  - nguồn quyền duy nhất `DeviceStatus.ProjectFolderAllowed` (chưa nối máy chủ: được; đã nối: chỉ máy Active và phong bì
    có chữ ký ghi đúng `true`);
  - `ProjectSession.Allowed` chốt theo lượt chat; `ActiveProject()` trả null khi không được, nên bốn lệnh dự án, quy tắc,
    gói vẽ shop, kho dữ liệu shop và mọi thông báo tắt theo;
  - `ProjectPanelViewModel.IsAvailable` ẩn nút, dòng, bảng, thẻ và chặn mọi việc ghi; Trợ giúp và cảnh báo "Tự động" đổi
    chữ theo;
  - lời dặn kèm lời gửi và câu từ chối lệnh (tiếng Anh) không chỉ cách mở;
  - mục Giới thiệu > Quản lý thiết bị có dòng "Thư mục dự án: đã cấp" khi được cấp.
- Không đổi định dạng `projects.json`, dữ liệu dự án, mô tả lệnh hay schema; không thêm thư viện.

## Test

- `tests/AIchatREVIT.Tests/Device/ProjectPermissionTests.cs`; `server/apps-script/test/tinh-nang.test.js`.
- Trên máy cloud (Linux): `dotnet test` net10.0 6390 / 6390; build add-in 2024, 2025, 2026, 2027; biên dịch test ba nền;
  Node 179 / 179. Test net48 và net8.0 **chưa chạy** (không có runtime), chờ CI.
- Test cũ đã sửa (chỉ thêm khoá / trang mới vào danh sách mong đợi, không nới điều được kiểm):
  `phien-ban-moi-nhat.test.js` "…các khóa của may đúng danh sách giao thức", `thu-vien.test.js` "dungPhanMay: …" (thêm
  `tinhNang`), `sheet.test.js` "dungSheet: …" (sáu trang thành bảy). `gia-lap.js` thêm `insertCheckboxes`.

## Lưu ý cho người làm tiếp

- `build.ps1` thêm một mục chép checklist, nên lần đẩy có commit này lên nhánh `-test` sẽ **chạy CI đủ** (quy tắc: đổi
  `build.ps1` thì chạy đủ).
- Cập nhật máy chủ **trước** khi phát add-in đã nối máy chủ (hướng dẫn mục 13.6).
- `DeviceHost.ProjectFolderAllowed` không dựng `DeviceService` trước `DeviceHost.Start`, vì MCP server liệt kê lệnh trước đó
  và dịch vụ cần đời Revit.

## Giới hạn, chưa kiểm được

- Chưa chạy trên Revit thật (ẩn nút bằng binding WPF chỉ kiểm biên dịch và đọc XAML) và chưa chạy trên Google thật
  (`insertCheckboxes`, bộ kích hoạt khi sửa ô tick).
- Quyền chỉ đổi theo thời gian (quá 7 ngày, hết hạn) mà không có lần hỏi nào thì nút thư mục còn hiện tới lần hỏi hay lượt
  chat kế; mọi thao tác trong bảng đã bị chặn ngay.
- Skill `ve-shop` khách tự thêm vào (chưa nằm trong bộ cài) vẫn hiện ở mục Skill vẽ vì là nội dung của khách.
- Khoá quyền trong add-in, không phải chống sao chép (xem mục 4 của kế hoạch).
- Điểm nhẹ, chưa sửa: máy được cấp lại quyền rồi chat tiếp trong cuộc trò chuyện cũ thì trợ lý vẫn đọc được lời dặn
  "máy không có chức năng này" và có thể trả lời theo đó; mở cuộc trò chuyện mới thì hết (chưa thử thật).
- Điểm nhẹ, chưa sửa: phiên Revit khác trên cùng máy nhận quyền mới thì nút thư mục ở phiên này cập nhật chậm, tới lượt
  chat hay lần hỏi kế; thao tác trong bảng đã bị chặn ngay.
