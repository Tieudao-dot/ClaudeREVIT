# LV1-SAU: bước sau duyệt cuối đợt 1 lệnh vẽ (11/12/2026)

Nhánh `rvt/lv1-sau`, tách từ `rvt/lv1-gop-test` (4ecd157), gộp `rvt/quy-tac-lam-viec` (c062dcb).

## Đã làm
- **Lời màn hình lần chạy đầu** (`src/AIchatREVIT.Chat.Core/Safety/FirstRunTexts.cs`): câu cuối "…Revit hiện hộp hỏi lại. Bạn chọn Không…" đổi thành "…khung chat hiện thẻ hỏi lại. Bạn chọn Không…" (thẻ xác nhận nay nằm trong khung chat). Mọi ý khác về quyền riêng tư giữ nguyên.
- **`PrivacyVersion` 2 → 3.** Dấu vân tay mới `63430E8A5EF2F885` (cũ `B35F8C95447E6C23`) trong `FirstRunTests.PrivacyWording_ChangesOnlyWithANewVersionNumber`.
- **Khách cài lại hoặc cập nhật sẽ thấy màn hình lần chạy đầu một lần nữa** và phải bấm đồng ý lại (người đã đồng ý bản 2 bị hỏi lại; lịch sử trò chuyện, skill, nhật ký không mất).
- Ghi ngày duyệt vào `docs/ban-giao/lv1-gop.md` (mục 5 và 7, điểm 8) và `docs/ban-giao/lv1-at.md`; sửa dòng nhắc trong `CLAUDE.md` (mục Build và test).
- Rà các chỗ cùng câu cũ trong `src/`, `docs/`, `installer/`, `README.md`: không còn chỗ nào khác nói "Revit hiện hộp hỏi lại"; `installer/HuongDan.txt` không có câu này.

## Đã duyệt 11/12/2026 (8 câu, chọn đề xuất)
Lan can cầu thang tự dựng mặc định BẬT; `run_steps` quá 8 phút huỷ và hoàn tác cả nhóm; hộp cắt hai góc ngược báo lỗi; thẻ thông báo giữ tới khi bấm Đóng; lời lần chạy đầu đổi như trên; mọi con số mục 5 của `lv1-gop.md` giữ số đề xuất; hai công tắc (Hoàn tác, nạp lệnh khi cần) vẫn TẮT.

## Còn nhắc
Các checklist cũ (`checklist-gd4.md`, `-gd5.md`, `-nc10.md`, `-m2.md`, `-nc6.md`) vẫn viết "Revit hiện hộp hỏi" cho bước xác nhận; phần lệnh vẽ mới (`checklist-lv1.md`) đã nói thẻ trong khung chat. Chưa sửa các checklist cũ (ngoài phạm vi, không phải lời nói với khách).

## Build, test, CI
Xem mục "Tiến độ" bên dưới.

## Tiến độ
- Mã và tài liệu xong. Build bốn đời: 0 lỗi, 0 cảnh báo. Test net10.0: 4009 đạt, 0 lỗi. Biên dịch ba nền (AllTestFrameworks): 0 lỗi. CI: ĐẠT local, chờ CI ở bước test (nhánh không khớp mẫu CI).
