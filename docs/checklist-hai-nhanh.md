# Thử tay mô hình hai nhánh (Revit 2024 trước)

Chưa ai chạy trên GitHub thật với Secrets thật, chưa cài bản chính thức lên Revit thật. Mục A làm được ngay; mục B, C chỉ làm được
khi đã có máy chủ và cậu nói "phát hành".

## A. Bản thử (nhánh `rvt/…`)

1. Cài bộ cài thử như mọi lần, mở khung chat.
2. Mở Giới thiệu (Cài đặt > Kiểm tra hệ thống): phần quản lý thiết bị ghi "Cấu hình máy chủ: Empty"; không có thẻ đòi kích hoạt.

## B. Trước lần phát hành đầu

1. Máy chủ đã dựng, đã triển khai "Phiên bản mới" (`quan-ly-thiet-bi/huong-dan-chu-du-an.md` mục 1–7).
2. Đặt hai Secrets theo mục 8.1 của hướng dẫn đó.

## C. Sau khi phát hành (CI của `main` xanh)

1. Bước "Build bản chính thức": có bốn dòng `public key fingerprint`, số trùng dấu vân tay khoá của cậu. Tìm trong nhật ký: **không**
   thấy link web app (chỗ biến hiện ở đầu bước là `***`).
2. Trang tóm tắt của lần chạy: artifact `AIchatREVIT-ChinhThuc-<commit>` (không phải `AIchatREVIT-Setup-<commit>`), không có artifact `SetupThu` bản đủ.
3. Cài bản đó: trang "Dữ liệu add-in gửi cho chủ plugin" có ô "Tôi đồng ý".
4. Mở Revit: thẻ "Máy này chưa được kích hoạt"; Giới thiệu ghi đúng dấu vân tay khoá.
5. Gửi yêu cầu, duyệt trên Sheet, bấm "Kiểm tra lại": chat được. Nút thư mục chỉ hiện sau khi tick ở trang Tính năng.
6. Gỡ cài đặt: trang Nhật ký trên Sheet có dòng "đã gỡ".
