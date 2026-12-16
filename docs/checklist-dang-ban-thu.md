# Checklist thử tay: tự đăng bản dùng thử (nhánh `rvt/dang-ban-thu`, 16/12/2026)

Dành cho chủ dự án, làm trên web GitHub (điện thoại được). Bước đăng Release **chưa chạy thật lần nào**, **chưa đẩy gì lên repo build**, **chưa thử trên GitHub**:
mọi thứ dưới đây mới được kiểm bằng test tự động đọc file workflow. Thấy gì khác "Phải thấy" thì chụp màn hình gửi luồng chính. Hướng dẫn đầy đủ:
`docs/huong-dan-dang-ban-thu.md`.

## Phần A. Chuẩn bị (một lần)

1. Repo `truongbk/AIchatREVIT-build` > **Settings > Actions > General > Workflow permissions**: để **Read repository contents and packages permissions**.
   **Phải thấy:** đã chọn "Read" (không phải "Read and write").
2. Nếu CI chạy máy riêng: có biến `CI_ALLOW_INSTALL_TESTS` = `true` và máy đang bật. **Phải thấy:** biến có trong **Settings > Secrets and variables > Actions > Variables**.
   Nếu chưa bật: bước B vẫn chạy nhưng **không** có bản đăng, trang tóm tắt ghi "BỊ BỎ QUA" (đây cũng là một điều đáng thử, xem Phần D).
3. Luồng chính đã đẩy nhánh nguồn `rvt/dang-ban-thu-test` lên repo build. **Phải thấy:** nhánh có trong danh sách nhánh.

## Phần B. Tạo `ban-thu`, đăng 26.12.3

1. Tạo nhánh `ban-thu` từ `rvt/dang-ban-thu-test` (hướng dẫn mục "Tạo nhánh `ban-thu` lần đầu"). **Phải thấy:** tab **Actions** có lần chạy **CI** mới cho nhánh `ban-thu`.
2. Chờ lần chạy xong. **Phải thấy:** hai job: **Build và test (Windows)** xanh, rồi **Đăng bản thử (Pre-release)** xanh. Trang **Summary** có "Đăng bản thử: ĐỦ BƯỚC",
   bảng các bước đều "success" và mục "Đã đăng bản thử 26.12.3".
3. Mục **Releases** của repo. **Phải thấy:** một Release **AIchatREVIT 26.12.3 (bản thử)** có nhãn **Pre-release**, **không** có chữ Draft và **không** đứng làm "Latest";
   đúng một file `AIchatREVIT-Setup-26.12.3-thu.exe`; mô tả có link tải, dung lượng, SHA-256 và câu báo "chưa ký số ... nhà phát hành không xác định".
4. Bấm link tải trong mô tả. **Phải thấy:** trình duyệt tải file ngay (không phải trang xem).
5. Trên máy Windows: `Get-FileHash -Algorithm SHA256 <đường dẫn file>` so với dòng SHA-256 trong mô tả. **Phải thấy:** hai mã giống nhau.
6. Chạy file, đọc số phiên bản ở tiêu đề cửa sổ cài ("Cài đặt AIchatREVIT 26.12.3"). **Phải thấy:** Windows cảnh báo "nhà phát hành không xác định" như mô tả đã báo trước; chọn "Thông tin thêm > Vẫn chạy" chạy được.
7. Thẻ: vào **Tags**. **Phải thấy:** có thẻ `v26.12.3` trỏ đúng commit cuối của nhánh `ban-thu`.

## Phần C. Số đã đăng rồi thì không đăng lại

1. Chạy lại bằng một commit mới của `ban-thu` **không** đổi số phiên bản (cách đưa commit vào: theo cách đã chọn ở điểm (b)). Hoặc **Actions > CI > Run workflow** chọn nhánh `ban-thu`.
2. **Phải thấy:** lần chạy **xanh**, đầu trang kết quả (mục Annotations) và trang Summary có "SỐ NÀY ĐÃ ĐĂNG, KHÔNG ĐĂNG LẠI"; Release 26.12.3 giữ nguyên (cùng SHA-256, không thêm file).

## Phần D. Không đủ bước thì không đăng

1. Trên máy riêng (nếu dùng): tắt biến `CI_ALLOW_INSTALL_TESTS` rồi chạy `ban-thu` với số phiên bản mới. **Phải thấy:** lần chạy xanh, job **Đăng bản thử** **không** chạy (hiện "skipped"), Summary ghi
   "KHÔNG ĐĂNG" kèm "BỊ BỎ QUA" ở bước thử cài và lời nhắc bật `CI_ALLOW_INSTALL_TESTS=true`; **không** có Release mới.
2. Một test đỏ (nhờ luồng chính cài thử một test đỏ trên nhánh nguồn): **Phải thấy:** lần chạy đỏ, không có Release.

## Phần E. Gỡ khi đăng nhầm (chỉ thử trên bản đăng thử, đừng thử trên bản thật)

1. Xoá Release (thùng rác), rồi xoá thẻ ở trang thẻ. **Phải thấy:** hết Release và hết thẻ; chạy lại `ban-thu` đăng lại được số đó.
2. Ghi lại nút xoá thẻ nằm ở đâu trên điện thoại (hướng dẫn mục "Đăng nhầm" ghi "chưa thử" ở chỗ này) để luồng chính sửa hướng dẫn cho đúng.

## Phần F. Việc ngoài checklist (luồng chính cần biết)

- Lần đăng đầu là lần chạy thật đầu tiên của bước đăng: nếu báo "Resource not accessible by integration" (thiếu quyền) hay lỗi của `gh`, gửi nguyên văn lỗi cho luồng chính.
- Windows cảnh báo chưa ký số là chủ ý của bản thử; ký số là việc riêng (mua chứng thư) chưa làm.
