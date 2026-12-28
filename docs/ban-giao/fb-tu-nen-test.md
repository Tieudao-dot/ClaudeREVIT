# Test độc lập: feedback F6, tự nén cuộc trò chuyện (nhánh `rvt/fb-tu-nen-test`, 22/12/2026)

Xuất phát: `rvt/fb-tu-nen` @ `d24eec3`, gộp `rvt/fb-cua-so-test` @ `423e8d7` (chỉ tài liệu).
**Chưa chạy trên Revit thật, chưa thử với Claude Code thật.**

## Đối chiếu tài liệu Claude Code (đọc 22/12/2026)

- `agent-sdk/typescript`: `SDKStatusMessage` (`status: "compacting" | null`, `compact_result`, `compact_error`) và
  `SDKCompactBoundaryMessage` đúng như mã đọc.
- `env-vars`: `DISABLE_AUTO_COMPACT`, `DISABLE_COMPACT` tắt tự nén, đúng.
- `errors`, mục "Prompt is too long": có dạng `Prompt is too long · automatic compaction failed: <lỗi gốc>`, phải gỡ lỗi gốc
  trước.

## Lỗi tìm được và đã sửa

Tự nén hỏng vì một lỗi khác (hết hạn mức, chưa đăng nhập, mất mạng, model, máy chủ quá tải) thì khách bị báo "cuộc trò
chuyện đã dài quá, bấm Cuộc mới". Mở cuộc mới không gỡ được lỗi đó, lại mất mạch chat. Nay `ClaudeErrorMapper` chọn câu theo
lỗi gốc (các câu sẵn có, không thêm chữ mới); có `rate_limit_event` bị từ chối thì báo hạn mức; không nhận ra lỗi gốc thì
giữ câu "quá dài" như cũ.

## Đã thử, không thấy lỗi

- Sự kiện thiếu trường, sai kiểu, lặp, không có mốc bắt đầu; nén giữa câu trả lời; nén hỏng.
- Đang nén rồi Dừng, claude thoát, hay lượt lỗi: dòng trạng thái không kẹt.
- Bản tóm tắt tin `user` (chuỗi hoặc khối chữ) không thành câu trả lời, nên cũng không vào lịch sử dưới dạng trả lời. Dòng
  tin "vừa tóm tắt phần cũ" lưu vào lịch sử như các dòng hệ thống khác.
- Cổng an toàn: diff không đụng `GuardedChatBackend`, `ApprovalBroker`, `SafetyServices`; nén nằm trong một lượt nên bộ đếm
  theo lượt không đổi.
- Dòng lệnh không đổi; hai biến chỉ bị gỡ khỏi môi trường của tiến trình `claude` con.

## Test

Thêm vào `CompactionTests.cs` (không sửa, không bỏ test cũ). Cấy lỗi vào đọc sự kiện, một dòng mỗi lượt, trả dòng trạng
thái, gỡ biến, chọn câu lỗi: test đỏ.

- `dotnet test tests/AIchatREVIT.Tests` (net10.0): 4572/4572 đạt (một lần chạy giữa chừng đỏ đúng test thiết bị chập chờn đã biết
  `UnreadableFileForAMoment_IsNotTreatedAsEmpty`, sửa ở nhánh `rvt/qltb-test-on-dinh`).
- Build add-in Revit 2024, 2025, 2026, 2027: 0 cảnh báo, 0 lỗi.

## Chưa kiểm được

- Dòng lệnh `-p --output-format stream-json` thật có in đúng các sự kiện như Agent SDK ghi không.
- Bản tóm tắt có bao giờ tới dưới dạng `text_delta` hay tin `assistant` không (tài liệu không ghi; mã coi là không).
- Chuỗi lỗi gốc thật đi sau "automatic compaction failed:".
- Máy tắt tự nén bằng `autoCompactEnabled` / khối `env` trong file cài đặt: còn chờ chủ dự án (xem bàn giao F6); không đổi
  `--settings`.
