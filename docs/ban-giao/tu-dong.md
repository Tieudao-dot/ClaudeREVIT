# Bàn giao: chế độ "Tự động" (nhánh `rvt/tu-dong`)

Kế hoạch `docs/tu-dong/ke-hoach.md`, câu chữ và số `docs/tu-dong/cho-duyet.md`, thử tay `docs/checklist-tu-dong.md`.
Chủ dự án chốt 25/12/2026 "Tự đồng ý hết" (ghi ở `CLAUDE.md` của `rvt/quy-tac-lam-viec` @ `9e9d3f9`).

Chủ dự án duyệt 25/12/2026: giữ tự đồng ý hết (kể cả phát hành lần sửa, ghi sổ), đóng khung chat vẫn làm tiếp, ô tick luôn
tắt khi mở Revit, câu chữ và ba con số (`cho-duyet.md`). Test độc lập và CI: `tu-dong-test.md`. Chưa ra bản thử, chưa gộp
vào nhánh khác.

## Đã làm

- Ô tick "Tự động" (mặc định tắt, chỉ nhớ trong phiên), thẻ xác nhận lần đầu, dòng nhắc khi bật.
- `AutoTurn` + `AutoChatBackend`: công tắc theo lượt. `ApprovalBroker.Ask` tự đồng ý thẻ được đánh dấu; mã nhật ký riêng.
- `ask_user` trả ngay; thẻ đổi file thành từ chối; báo cáo cuối; một lượt nối khi câu trả lời hỏi lại
  (`ContinuesTurn`: không đặt lại bộ đếm cổng, số ảnh, nạp family, đọc file).

## Bài test canh đã sửa (hẹp) và lý do

| Bài | Sửa | Lý do |
| --- | --- | --- |
| `FileAtSendReviewTests.EveryTurnStart_CarriesTheFileAtSend` | 5 → 6 chỗ bắt đầu lượt | thêm lượt tự làm tiếp (vẫn mang file) |
| `UxAttackTests.TheLanguageOfClaudesRequest_…` | thêm `Auto`, `ContinuesTurn`, đòi là `bool` | hai cờ mới, không chở chữ |
| `NghiemThuRig` | tham số tuỳ chọn `auto` | ráp như add-in; mặc định như cũ |

`SafetyBypassTests`, `Gd4AttackTests`, các bài cổng khác: không sửa, vẫn xanh.

Bài mới: `Tools/TuDong/AutoApprovalTests`, `Chat/TuDongViewModelTests`, `NghiemThu/TuDongTests`.

## Quyết định tự chọn

- Checklist lúc đầu để ở `docs/tu-dong/` để không sửa `build.ps1`; từ bản thử 26.12.9 chuyển thành
  `docs/checklist-tu-dong.md` và `build.ps1` chép thành `out/HUONG-DAN-THU-TU-DONG.md` (luồng chính cho phép).
- Không đổi `RevitRules.Text` và mô tả lệnh: lời dặn của lượt tự động đè lên; không tick thì lời gửi và lời dặn hệ thống
  giữ nguyên từng ký tự.
- Lượt tự gửi hiện là dòng hệ thống, không phải tin của khách.
- Đổi file và câu trả lời hỏi lại: xem `cho-duyet.md` (luồng chính quyết).

## Giới hạn đã biết

- Nút Hoàn tác trong khung chat coi lượt tự làm tiếp là một lượt riêng: bấm một lần chỉ lùi lượt đó.
- Lệnh của một lượt đã Dừng mà tới muộn thì hỏi thẻ như thường (công tắc đã tắt); đang ở lượt tự động mới thì bị từ chối
  (sửa ở bước test, `tu-dong-test.md`).
- Mở lại Revit và nối phiên cũ: không gửi câu "đã tắt tự động".
- Chưa chạy trên Revit thật, chưa thử với Claude Code thật (không biết trợ lý theo lời dặn tới đâu).
