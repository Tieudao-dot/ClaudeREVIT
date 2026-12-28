# LV1-SAU test (11/12/2026)

Nhánh `rvt/lv1-sau-test`, tách từ `rvt/lv1-sau` (5b2e756). Agent test, chưa viết phần này. Chưa chạy trên Revit thật.

## Đã kiểm
1. **Lời mới:** diff mã chỉ đổi hai dòng: `PrivacyVersion` 2 → 3 và "Revit hiện hộp hỏi lại" → "khung chat hiện thẻ hỏi lại". Mọi câu khác về dữ liệu gửi đi, lịch sử, ảnh view, hoàn tác giữ nguyên chữ. Đúng chốt 11/12/2026 (xác nhận nằm trong khung chat).
2. **Hỏi lại đúng một lần:** `FirstRunState.IsAccepted` so bằng `==`. File bản 2 → hiện lại; đồng ý ghi bản 3; lần sau không hiện; file bản 3 không hỏi; file hỏng, rỗng, thiếu → hiện; bước khác (vd quản lý thiết bị) giữ nguyên. Test mới `tests/AIchatREVIT.Tests/Chat/LvSauTestTests.cs` (file thật trong thư mục tạm).
3. **Chữ cũ:** `src/`, `installer/` (HuongDan.txt, .isl) và chữ giao diện không còn câu cũ. Còn "Revit hiện hộp hỏi" trong checklist cũ `checklist-gd4.md`, `-m2.md`, `-nc6.md` (và nhắc "hộp hỏi" ở `-gd7.md`, `-cai-dat.md`): tài liệu thử tay, đã ghi ở `lv1-sau.md`, chỉ ghi nhận.
4. **Dấu vân tay:** đổi một chữ mà không tăng bản thì `PrivacyWording_ChangesOnlyWithANewVersionNumber` đỏ.
5. **Build, test:** bốn đời Revit 0 lỗi, 0 cảnh báo; test net10.0 4020 đạt, 0 lỗi (gồm 11 test mới); `-p:AllTestFrameworks=true` biên dịch 0 lỗi.
6. **Cấy lỗi 7/7 bắt được** (bản sao hoàn nguyên sau mỗi lỗi): không tăng bản; đổi lời không đổi dấu; so bản `>`; so bản `<=`; lưu sai bản; quên lưu; lời cũ vẫn ở bản 3.

## Lỗi
Không tìm thấy lỗi; không sửa mã.

## CI
Đẩy 03e79ed, kiểm một lần: 0 lần chạy (Actions đang ngừng vì thanh toán). Kết luận: ĐẠT local, chờ CI.

## Chưa kiểm được
Máy đã cài bản cũ trên Revit thật: màn hình lần đầu hiện lại một lần (mục G.12 trong `docs/checklist-lv1.md`).

## Tiến độ
Xong local.
