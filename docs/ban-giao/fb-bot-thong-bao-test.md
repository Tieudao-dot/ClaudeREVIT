# Bàn giao test: feedback F4, bớt thông báo lúc mới vào dùng (nhánh `rvt/fb-bot-thong-bao-test`)

Test `rvt/fb-bot-thong-bao` @ `72fb215`, đã gộp `rvt/fb-cua-so-test` @ `29feaa8` (không xung đột). Người test không viết
phần được test. **Chưa chạy trên Revit thật, chưa thử với Claude Code thật.**

## Lỗi tìm được và đã sửa

| Mức | Lỗi | Sửa |
| --- | --- | --- |
| Vừa | Skill `Admin` đã nhắc (hoặc đã xem), bị gỡ rồi gán lại đúng nội dung cũ: phải xem lại nhưng thẻ không hiện nữa, vì tên còn nằm trong `admin-skill-card.json` | Skill rời danh sách chờ thì bỏ khỏi file (`SyncAdminCard`) |
| Vừa | Skill `Admin` tải về lúc khung chat đang ẩn vẫn bị tính là đã nhắc; đóng Revit là không bao giờ thấy thẻ (lời chào cũng vậy) | Khung chat báo ẩn / hiện (`NotePaneVisibility`); đang ẩn thì không ghi nhớ |
| Nhẹ | Skill tới lúc mục Skill vẽ đang mở: đóng mục thì thẻ hiện nhưng không được ghi nhớ | Ghi nhớ khi đóng mục |
| Thiếu test | Bỏ tin lỗi Claude Code (vd bản quá cũ) lúc mở khung chat thì không test nào đỏ | Thêm `ClaudeCodeProblemAtStartup_StillSaysWhyInTheChat` |

## Đã kiểm

- Khách không dùng được vẫn thấy lý do và đường đi tiếp: chưa cài, chưa đăng nhập, gói không dùng được có dòng nhắc kèm
  nút; bản Claude Code lỗi / quá cũ có tin lỗi; đăng nhập hỏng có tin lỗi và dòng nhắc trở lại; phiên hết hạn giữa chừng
  thì tin lỗi và kiểm lại tài khoản (dòng nhắc hiện). Trợ giúp không nhắc tới thẻ "Bắt đầu".
- Lời chào: file không ghi được hay hỏng thì chỉ chào thêm, không lỗi; nhiều dự án đúng.
- Không dòng lỗi hay dòng về dữ liệu khách nào bị bỏ; thẻ quản lý thiết bị không đổi.
- Bài test người viết đổi: khớp hành vi đã duyệt, không nới điều được kiểm.
- Cấy lỗi 11 chỗ: 10 chỗ đỏ ngay, 1 chỗ (tin lỗi lúc mở) chỉ đỏ sau khi thêm test.
- `dotnet test` 4548/4548 (net10.0); build bốn đời và UiSnapshot 0 cảnh báo.

## Còn lại (không sửa)

- Skill được gỡ rồi gán lại hoàn toàn trong lúc khung chat chưa mở lần nào (Revit đóng khung suốt khoảng đó) thì thẻ
  không nhắc lại; skill vẫn tắt và chờ xem trong mục Skill vẽ.
- Thẻ kể số skill đang chờ, gồm cả skill đã nhắc từ trước ("Admin thêm 2 skill" khi chỉ một cái mới).
- Nút "Đăng nhập" trên dòng nhắc mở Cài đặt, khách bấm "Đăng nhập" lần nữa ở đó (cách sẵn có từ trước). Thẻ "Bắt đầu"
  trước đây đăng nhập ngay một lần bấm.
- Mã thẻ "Bắt đầu" còn nằm trong dự án nhưng không gắn (người viết giữ để đưa về được).
- Dựa vào việc Revit làm `IsVisible` của khung chat đổi khi đóng / mở bảng: chỉ kiểm được trên Revit thật.
- Một lần chạy lặp toàn bộ test (lúc cấy lỗi) vượt 30 phút rồi bị cắt, không có nhật ký; chạy lại có hạn treo thì không
  gặp. Chưa rõ nguyên nhân.

## Câu chữ khách thấy chờ duyệt

Bước test không thêm câu nào. Câu của F4: `Admin thêm skill "<tên>", bạn xem trước khi bật.`; `Admin thêm <n> skill, bạn
xem trước khi bật.`; `Ẩn lời chào này. Xem lại thông tin trong Cài đặt, mục Giới thiệu.`
