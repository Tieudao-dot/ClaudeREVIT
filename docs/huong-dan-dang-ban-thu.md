# Hướng dẫn đăng bản dùng thử

Dành cho chủ dự án. Mọi bước dưới đây làm được trên web GitHub bằng điện thoại. Bước đăng Release **chưa chạy thật lần nào**: lần đầu cậu thử sẽ
là lần chạy thật đầu tiên, nên xem phần "Lần đầu thử" và checklist `docs/checklist-dang-ban-thu.md`.

## Cách hoạt động (nói gọn)

- Bản dùng thử được đăng ở repo build `truongbk/AIchatREVIT-build`, mục **Releases**, đánh dấu **Pre-release**.
- Việc đăng chỉ xảy ra khi nhánh tên **`ban-thu`** có commit mới. Chỉ **cậu** tạo nhánh này và đưa commit vào nó; Claude và các thread không đụng vào.
- Có commit mới ở `ban-thu` thì máy tự: build bốn đời Revit, chạy **toàn bộ** test, **thử cài thật** bộ cài, đóng gói bản thử, tính mã kiểm
  tra (SHA-256). Nhánh `ban-thu` lúc nào cũng chạy đủ mọi bước, không có đường tắt.
- **Thiếu hay bị bỏ qua một bước là không đăng.** Trang tóm tắt của lần chạy ghi rõ bước nào thiếu. Test đỏ cũng không đăng.
- Đủ bước và số phiên bản chưa từng đăng thì đăng Pre-release tên "AIchatREVIT <số> (bản thử)", thẻ `v<số>`, kèm file cài. Máy tạo bản **nháp**,
  đính file, kiểm tên và dung lượng, rồi mới công bố; lỗi giữa chừng thì xoá bản nháp, không công bố nửa chừng.
- Số phiên bản đã đăng rồi thì máy **không đăng lại, không ghi đè**; lần chạy vẫn xanh và đầu trang kết quả ghi nổi bật "SỐ NÀY ĐÃ ĐĂNG, KHÔNG ĐĂNG LẠI".
  Muốn bản mới thì nâng số phiên bản (do thread chuẩn bị nhánh làm) rồi đưa commit mới vào `ban-thu`.
- File cài tên `AIchatREVIT-Setup-<số>-thu.exe`, là bản thử **không có quản lý thiết bị**. Máy không đăng file nào khác.
- Link tải có dạng:
  `https://github.com/truongbk/AIchatREVIT-build/releases/download/v<số>/AIchatREVIT-Setup-<số>-thu.exe`
  (bấm vào là tải file luôn).
- Cảnh báo cho người tải: bộ cài **chưa ký số** nên Windows sẽ hiện cảnh báo "nhà phát hành không xác định" (Windows protected your PC / Unknown publisher).
  Đó là bình thường với bản thử: bấm "Thông tin thêm" (More info) rồi "Vẫn chạy" (Run anyway). Câu này đã nằm sẵn trong mô tả của mỗi Release.

## Cài đặt một lần: Settings của repo build

Vào repo `truongbk/AIchatREVIT-build` > **Settings**:

1. **Actions > General > Workflow permissions**: chọn **Read repository contents and packages permissions** (chỉ đọc). Đừng chọn "Read and write".
   Workflow tự xin quyền ghi chỉ cho đúng bước đăng; mọi bước khác chỉ có quyền đọc. Bước đăng chưa chạy thật: nếu lần đầu nó báo thiếu
   quyền (lỗi "Resource not accessible by integration"), chụp màn hình gửi luồng chính, đừng tự đổi sang "Read and write".
2. **Actions > General > Actions permissions**: cho phép chạy action của chính GitHub (mặc định đã bật). Bước đăng chỉ dùng hai action của
   GitHub là `actions/checkout` và `actions/download-artifact`, không dùng action của ai khác.
3. Nếu CI chạy trên máy riêng (biến repo `CI_RUNNER` có giá trị): bước đăng vẫn chạy trên máy của GitHub (`ubuntu-latest`), nhưng bước kiểm của máy riêng
   chỉ cho đăng khi cậu **bật thử cài thật**: **Settings > Secrets and variables > Actions > Variables** thêm `CI_ALLOW_INSTALL_TESTS` = `true`
   (chỉ làm trên máy sạch, không có Revit thật, xem `docs/huong-dan-may-ci-rieng.md`). Chưa bật thì máy riêng **không đăng**, trang tóm tắt ghi rõ lý do.
   Máy riêng đang tắt thì lần chạy nằm chờ, không đăng; không phải lỗi.

## Tạo nhánh `ban-thu` lần đầu (sẽ đăng luôn 26.12.3)

Nhánh nguồn là `rvt/dang-ban-thu-test` (luồng chính đẩy lên repo build). Trên web:

1. Vào repo build, bấm ô chọn nhánh (hiện tên nhánh mặc định) > chọn `rvt/dang-ban-thu-test`.
2. Bấm lại ô chọn nhánh, gõ `ban-thu`, bấm dòng **Create branch: ban-thu from 'rvt/dang-ban-thu-test'**.
3. Tạo nhánh là một lần "đẩy": máy tự chạy CI cho `ban-thu`. Vào tab **Actions**, mở lần chạy mới nhất của nhánh `ban-thu`, chờ (vài chục phút, vì chạy đủ mọi bước).
4. Xanh và đủ bước thì có thêm bước **Đăng bản thử (Pre-release)**; xong là có Release **AIchatREVIT 26.12.3 (bản thử)** ở mục **Releases**.
5. Nếu tạo nhánh mà **không** thấy lần chạy nào: vào **Actions > CI > Run workflow**, chọn nhánh `ban-thu` rồi bấm **Run workflow** (cách này chạy bản `ci.yml` nằm trên nhánh `ban-thu`).

## Mỗi bản mới: đưa commit mới vào `ban-thu`

**[chờ chốt: điểm (b)]** Cách đưa commit mới của nhánh nguồn vào `ban-thu` mà **không** dùng yêu cầu gộp (Pull request) vẫn chưa chọn:
trên web GitHub không có nút nào làm việc này, các cách khả thi và hệ quả đã gửi trong báo cáo (xem `docs/ban-giao/dang-ban-thu.md`, mục "Điểm (b)").
Chọn xong sẽ viết vào đây.

## Xem link ở đâu

- Trang chủ repo build > cột phải (hoặc dưới tên repo trên điện thoại) > **Releases** > bản mới nhất có nhãn **Pre-release**. Mô tả ghi link tải, dung lượng
  và mã SHA-256.
- Trang tóm tắt của lần chạy (tab **Actions** > mở lần chạy > kéo xuống **Summary**): bước đăng ghi "Đã đăng bản thử …" kèm link, hoặc "SỐ NÀY ĐÃ ĐĂNG", hoặc "KHÔNG ĐĂNG" kèm lý do.
- Link tải bộ cài và hướng dẫn tải chỉ để ở thread Lưu trữ bộ cài (quy tắc 15/12/2026); luồng chính chuyển link sang đó.

## Không đăng: xem lý do ở đâu

Mở lần chạy > **Summary**, mục **Đăng bản thử: KHÔNG ĐĂNG** liệt kê từng lý do, ví dụ:

- một bước test đỏ: sửa rồi đưa commit mới vào `ban-thu`;
- "BỊ BỎ QUA" ở bước thử cài: máy riêng chưa bật `CI_ALLOW_INSTALL_TESTS=true` (xem Cài đặt, mục 3);
- máy CI không có một công cụ cần thiết: xem `docs/huong-dan-may-ci-rieng.md`.

Lần chạy vẫn tính xanh nếu build xanh, chỉ là chưa có Release.

## Đăng nhầm thì gỡ thế nào

Chỉ chủ dự án làm, trên web (phần xoá thẻ **chưa thử**):

1. **Releases** > mở bản đăng nhầm > **Delete** (thùng rác) > xác nhận. Việc này xoá Release và file cài, nhưng **không xoá thẻ**.
2. Xoá luôn thẻ: mở lại trang của thẻ `https://github.com/truongbk/AIchatREVIT-build/releases/tag/v<số>` (hoặc **Tags** ở trang chủ repo, bấm vào thẻ) và bấm **Delete** lần nữa.
3. Chỉ khi cả Release **và** thẻ đã xoá, mới đăng lại được số đó. Còn thẻ thì máy coi là "đã đăng" và không đăng lại.
4. Cách gọn hơn: nâng số phiên bản (thread chuẩn bị nhánh làm việc này) rồi đưa commit mới vào `ban-thu`, không cần xoá gì.
5. Không bấm **Re-run** lần chạy cũ để đăng lại: file build của lần đó có thể đã hết hạn (14 ngày). Muốn đăng lại thì chạy lần mới.

## Lỗi giữa chừng

Máy làm theo thứ tự: tạo bản **nháp** > đính file > kiểm tên và dung lượng > công bố. Lỗi trước bước công bố thì máy tự xoá bản nháp và không công bố gì;
trang tóm tắt ghi "ĐĂNG LỖI". Nếu máy ghi "KHÔNG xoá được bản nháp": vào **Releases**, bản nháp hiện chữ **Draft**, bấm vào rồi **Delete**, sau đó chạy lại. Bản nháp còn sót
cũng được lần đăng sau tự dọn.

## Lần đầu thử

Bước đăng Release **chưa chạy thật**, nên trước khi đưa bản cho người khác, cậu làm theo checklist `docs/checklist-dang-ban-thu.md` (tải thử file, so SHA-256,
thử gỡ). Gặp gì khác "Phải thấy" thì chụp màn hình gửi luồng chính.
