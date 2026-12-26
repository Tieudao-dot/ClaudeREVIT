# Bàn giao: test độc lập quyền "Thư mục dự án" theo máy

Nhánh `rvt/quyen-tinh-nang-test`, tách từ `rvt/quyen-tinh-nang` @ `3558fe0`. Diff đã soát: `15fe7f0..3558fe0`.
Agent test chưa viết phần nào của tính năng.

## Đã kiểm

- Rà mã: nguồn quyền (`DeviceStatus`, `DeviceReply`), chốt theo lượt (`ProjectSession`), bốn lệnh dự án, gói vẽ shop và
  `run_steps`, bảng Dự án và mọi đường ghi của nó, chữ Trợ giúp / "Tự động", binding XAML, luồng gọi `DeviceStatus`,
  trang "Tính năng" của máy chủ, hướng dẫn mục 10.5 và 13.6.
- Thử phá (test mới): cả chuỗi lệnh MCP ghép như trong add-in khi khoá, kèm lượt "Tự động"; thẻ đang hiện (Lưu thành,
  ý rút ra, hai bản lệch, ô sửa quy tắc, câu hỏi xoá) bấm sau khi bị khoá mà chưa có sự kiện; bảng theo lượt chứ không
  theo phong bì mới; quyền đổi liên tục từ luồng khác; ô tick cũ còn sót, mã máy gõ tay ở trang Tính năng.
- Cấy 15 lỗi (bỏ từng chốt chặn), mã phục hồi sau mỗi lỗi. 14 lỗi có test đỏ ngay; lỗi "bỏ chốt ở nút Thêm vào quy tắc"
  lọt vì test lúc đầu bấm vào nút đang mờ, sửa test rồi thì đỏ.

## Lỗi tìm được và đã sửa

1. **Máy chủ: máy mới thừa hưởng ô tick cũ.** Dòng ở trang Tính năng đã xoá Mã máy (hay tick nhầm dòng trống) nhưng ô
   còn tick: máy kế tiếp được ghi vào dòng đó và **được cấp quyền** dù chủ dự án chưa tick cho máy ấy. Sửa:
   `datOTick_` luôn ghi giá trị theo mặc định (`TinhNang.js`, đã sinh lại `MayChu.js`). Thấy trên Google giả lập; chưa
   thử Google thật (ghi giá trị tường minh thì đúng ở cả hai cách `insertCheckboxes` xử lý ô đã tick).
2. **Khung chat nêu tên tính năng khi máy bị khoá.** Trợ lý vẫn gọi lệnh đã ẩn (vd nhớ từ lượt trước của cùng cuộc trò
   chuyện) thì dòng trạng thái và danh sách bước hiện "Đọc file…" / tên lệnh vẽ shop, dù lệnh bị từ chối. Sửa:
   `ClaudeCodeOptions.ToolHidden` + `ProjectHost.IsToolHidden`: lệnh dự án và lệnh của gói không hiện gì trên máy không
   được cấp. Không thêm câu chữ nào.

Không sửa test cũ nào theo nghĩa nới điều được kiểm; `ProjectPermissionTests.TheAddin_TakesTheGrantOnlyFromTheDeviceStatus`
chỉ thêm hai dòng kiểm cho chỗ nối mới.

## Còn lại (không sửa)

- Phiên Revit khác hỏi máy chủ và lưu phong bì mới chỉ đổi quyền tính năng thì phiên này đọc lại file nhưng không phát
  sự kiện: nút thư mục còn hiện tới lượt chat hay lần hỏi kế. Mọi thao tác trong bảng đã bị chặn ngay.
- Cuộc trò chuyện đã có lời dặn "máy này không có chức năng dự án" (lúc bị khoá) rồi được cấp lại mà chat tiếp: trợ lý
  vẫn đọc thấy lời dặn cũ, có thể trả lời là không có chức năng dù lệnh đã hiện. Mở cuộc mới thì hết. Chưa thử với
  Claude Code thật.
- Bảng Dự án không dựng được (lỗi hiếm lúc mở khung chat) trên máy bị khoá: dòng Trợ giúp và cảnh báo "Tự động" giữ chữ
  đầy đủ.

## Chạy

- Trên máy cloud (Linux): `dotnet test` net10.0 6396 / 6396; build add-in 2024, 2025, 2026, 2027; biên dịch test ba nền;
  Node 183 / 183.
- CI mức thường `51961146879` @ `5cbb1f3`: xanh ngay lượt đầu (Node 183; Revit 2024; net48 6381 + 3 bài). Chưa gọi lần
  chạy đủ.

## Chưa kiểm được

Revit thật (ẩn nút bằng binding WPF chỉ kiểm biên dịch và đọc XAML); Google thật; Claude Code thật; net48 và net8.0 chỉ
chạy trên CI (net8.0 chỉ ở lần chạy đủ).
