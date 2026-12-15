# Hướng dẫn đăng bản dùng thử (bản nháp)

Bản nháp, chưa chạy thật. Chỗ nào ghi **[chờ chốt]** là chỗ còn phụ thuộc điểm chủ dự án chưa quyết
(danh sách điểm ở `docs/ban-giao/dang-ban-thu.md`). Mọi bước dưới đây làm được trên web GitHub bằng điện thoại.

## Cách hoạt động (nói gọn)

- Bản dùng thử được đăng ở repo build `truongbk/AIchatREVIT-build`, mục **Releases**, đánh dấu **Pre-release**.
- Việc đăng chỉ xảy ra khi **cậu** bấm Merge vào nhánh riêng tên `ban-thu`. Không ai khác (kể cả Claude) gộp vào nhánh này.
- Sau khi cậu bấm Merge, máy tự: build bốn đời Revit, chạy toàn bộ test, đóng gói bản thử, tính mã kiểm tra (SHA-256).
  Test đỏ thì **không đăng**. Test xanh và số phiên bản chưa từng đăng thì đăng Pre-release tên
  "AIchatREVIT <số> (bản thử)", thẻ `v<số>`, kèm file cài.
- Số phiên bản đã đăng rồi thì máy bỏ qua bước đăng, ghi một dòng rõ trong nhật ký, **không ghi đè** bản cũ.
- File cài tên `AIchatREVIT-Setup-<số>-thu.exe`, là bản thử **không có quản lý thiết bị**.
- Link tải có dạng:
  `https://github.com/truongbk/AIchatREVIT-build/releases/download/v<số>/AIchatREVIT-Setup-<số>-thu.exe`
  (bấm vào là tải file luôn).

## Cài đặt một lần: Settings của repo build

Vào repo `truongbk/AIchatREVIT-build` > **Settings**:

1. **Actions > General > Workflow permissions**: chọn "Read repository contents and packages permissions"
   (mặc định chặt). Workflow đăng tự xin thêm quyền ghi cho đúng bước đăng. **[chờ chốt: điểm 1, 3]**
   Nếu repo đang để "Read and write permissions" thì vẫn chạy được, nhưng nên đổi về "Read" cho chặt.
2. **Actions > General > Actions permissions**: phải cho phép chạy workflow của chính repo (mặc định đã bật).
   Nếu chọn "Allow select actions", thêm các action workflow dùng. **[chờ chốt: điểm 3]**
3. **Branches**: nên thêm quy tắc bảo vệ nhánh `ban-thu` (Add branch ruleset > nhánh `ban-thu` > "Restrict pushes" /
   "Require a pull request before merging"), để chỉ cậu gộp được và không ai đẩy thẳng. **[chờ chốt: điểm 2]**
4. Nếu CI chạy trên máy riêng (biến `CI_RUNNER`): máy đó phải đang bật, có đủ công cụ như `docs/huong-dan-may-ci-rieng.md`.
   **[chờ chốt: điểm 4]**

## Tạo nhánh `ban-thu` lần đầu

**[chờ chốt: điểm 2]** Cách đề xuất (làm trên web):

1. Vào repo build, bấm ô chọn nhánh (hiện tên nhánh mặc định) > gõ `ban-thu` > "Create branch: ban-thu from ...".
   Chọn nhánh nguồn là nhánh có bản mã cần đăng (do luồng chính báo tên nhánh và commit).
2. Nhánh `ban-thu` mới tạo chỉ là điểm xuất phát. Chưa đăng gì cho tới khi cậu **gộp** một nhánh khác vào nó
   (xem mục tiếp).

## Mỗi bản mới: bấm gì để gộp

**[chờ chốt: điểm 2]** Cách đề xuất:

1. Luồng chính báo: nhánh nào chứa bản mới, số phiên bản (ví dụ 26.12.3), CI của nhánh đó xanh.
2. Trên web GitHub vào repo build > **Pull requests** > **New pull request**. Chọn base = `ban-thu`, compare = nhánh được báo.
3. Đọc tiêu đề, xem số phiên bản ghi trong mô tả khớp, rồi bấm **Create pull request** > **Merge pull request** > **Confirm merge**.
4. Vào tab **Actions**, mở lần chạy mới nhất của nhánh `ban-thu`, chờ xanh. Chạy xong khoảng vài chục phút.

## Xem link ở đâu

- Trang chủ repo build > cột phải > **Releases** > bản mới nhất có nhãn **Pre-release**. Mô tả ghi link tải, dung lượng
  và mã SHA-256.
- Nhật ký lần chạy (tab **Actions**) có dòng cuối của bước đăng: "đã đăng" hoặc "bỏ qua vì thẻ đã có".
- Link tải bộ cài và hướng dẫn tải chỉ để ở thread Lưu trữ bộ cài (quy tắc 15/12/2026); luồng chính chuyển link sang đó.

## Đăng nhầm thì gỡ thế nào

Chỉ chủ dự án làm, trên web:

1. **Releases** > bản đăng nhầm > **Delete** (biểu tượng thùng rác). Việc này xoá Release và file cài, nhưng **không xoá thẻ**.
2. Xoá luôn thẻ: trang chủ repo > **Tags** > bấm thùng rác cạnh `v<số>` (hoặc vào thẻ > Delete).
3. Chỉ khi cả Release **và** thẻ đã xoá, lần gộp sau mới đăng lại được số đó. Còn thẻ thì máy coi là "đã đăng" và bỏ qua.
4. Cách gọn hơn: nâng số phiên bản (thread chuẩn bị nhánh làm việc này) rồi gộp lại, không cần xoá gì.
5. Không "Re-run" lần chạy cũ để đăng lại: file tải về của lần đó có thể mất (bài học 15/12/2026). Muốn build lại thì gộp lần mới.

## Việc chưa làm / chưa chạy thật

- Workflow đăng chưa được viết (chờ chốt các điểm). Bước đăng Release **chưa chạy thật** lần nào.
- Phần logic (đọc số phiên bản, quyết định đăng hay bỏ qua, soạn tên / thẻ / mô tả) đã có và có test tự động
  (`build/dang-ban-thu.js`, `build/test/dang-ban-thu.test.js`), chưa nối vào workflow.
