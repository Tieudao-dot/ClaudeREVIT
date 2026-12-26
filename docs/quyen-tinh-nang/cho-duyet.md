# Quyền tính năng theo máy: điểm chờ chủ dự án duyệt

Mã đã viết (chặng 2, `docs/ban-giao/quyen-tinh-nang.md`). Đã chốt: mục 0 và 1. Câu chữ mục 2 đã duyệt 26/12/2026.

## 0. Đã chốt (26/12/2026, nút bấm, luồng chính chuyển lại)

| # | Điểm | Chốt |
| --- | --- | --- |
| C1 (a) | Máy mới, máy chưa tick (bản có quản lý thiết bị) | **Mặc định tắt**; bản thử dùng được như nay |
| C2 (b) | Máy không có quyền thì khách thấy gì | **Ẩn hẳn nút thư mục**; dự án, quy tắc không bị xoá, cấp lại là dùng tiếp |
| C3 | Vẽ shop | **Khoá theo** |
| C4 | Máy bị khoá mở file thuộc dự án có quy tắc | **Không áp dụng, không báo gì** |
| C5 | Bản chưa nối máy chủ (gồm "-thu") | **Dùng được như nay** |
| C6 | Phạm vi khoá; đính kèm file | Khoá theo bảng mục 1 của `ke-hoach.md`; **không** khoá đính kèm |
| Tên | Trang / cột Sheet; dòng ở mục Giới thiệu | **"Tính năng" / "Thư mục dự án"**; "Thư mục dự án: đã cấp" chỉ khi được cấp |

## 1. C7: hai nhánh (đã chốt 26/12/2026, làm ở chặng 3)

Bản thử build từ nhánh thử, không nối máy chủ; bản chính thức chỉ build từ `main`, nối Apps Script; chỉ gộp `main` khi nói
"phát hành" từng bản; báo bản mới bằng cách đang có. Bốn câu ở mục 5 của `nhanh-thu-nhanh-chinh.md`: cất link và khoá
bằng GitHub Secrets do chủ dự án tự đặt; bản đầu dùng kiểu kích hoạt đang có; công khai / riêng tư quyết sau; chưa làm
nút "Tải về" (luồng chính tự chọn).

## 2. Câu chữ (nguyên văn trong mã), đã duyệt 26/12/2026

Ba câu khách thấy (dòng "đã cấp", hai câu "Tự động" bản rút): chủ dự án duyệt. Câu tiếng Anh cho trợ lý, chữ nhật ký trên
Sheet, dòng báo "Kiểm tra máy chủ": luồng chính đồng ý.

| Chỗ | Câu |
| --- | --- |
| Mục Giới thiệu khi được cấp | "Thư mục dự án: đã cấp" |
| Dòng nhắc khi bật "Tự động", máy không được cấp | "Đang bật Tự động: add-in tự đồng ý thay bạn, kể cả xoá, xuất và gửi ảnh. Sai thì chỉ còn Ctrl+Z." |
| Thẻ cảnh báo bật "Tự động", máy không được cấp | "Khi bật, trợ lý làm hết việc mà không hỏi lại. Add-in tự đồng ý thay bạn, kể cả khi xoá phần tử, sửa nhiều phần tử, xuất bản vẽ và gửi ảnh view. Nếu trợ lý hiểu nhầm thì chỉ còn Ctrl+Z để lấy lại; file đã xuất thì Ctrl+Z không lùi được." |
| Bảng Trợ giúp, máy không được cấp | Bỏ cả dòng "Dự án: …" |
| Lời dặn kèm mỗi lời gửi (trợ lý đọc) | "[Added by the add-in, not typed by the user] Project folder features and shop-drawing commands are not available on this computer. Do not tell the user to press the \"Dự án\" button and do not invent a way to turn them on." |
| Câu từ chối lệnh (trợ lý đọc) | "This command is not available on this computer. Nothing was read or changed. Do not retry and do not tell the user how to turn it on." |
| Nhật ký trên Sheet | "Đổi quyền tính năng"; chi tiết "Thư mục dự án: bật" / "Thư mục dự án: tắt" / "Sửa nhiều ô hoặc Mã máy: <vùng>" |
| Dòng báo ở "Kiểm tra máy chủ" | "Trang Tính năng: thêm cột …"; "Trang Tính năng: thêm N dòng cho máy đã có (chưa tick thì máy không được dùng)" |

Thẻ cảnh báo "Tự động" bản không được cấp khác kế hoạch một chỗ: ngoài cụm "đọc file trong thư mục dự án" còn bỏ "lần sửa
đã phát hành và sổ trình duyệt đã ghi", vì hai việc đó chỉ có ở vẽ shop.

