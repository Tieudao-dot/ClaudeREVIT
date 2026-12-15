# Bàn giao: đợt UX 2, đợt C (U12, U16; U8 dừng)

Nhánh `rvt/ux2-c`, tách từ `rvt/ux2-b` (`fdd62c5`), đã gộp `rvt/quy-tac-lam-viec` (không có gì mới). Soạn 15/12/2026. **Chưa chạy trên Revit thật, chưa thử Claude Code thật.**

## Chốt của chủ dự án 15/12/2026 về đợt B (nhận giữa đợt C)

- Mẫu câu có chỗ trống và "Câu của tôi" (U10): thêm nút **Mẫu câu** ở thanh trên để mở bất cứ lúc nào, kể cả giữa cuộc trò chuyện. Đã làm (mục "Đã làm").
- Bấm **Dừng**: vẫn hiện thẻ "Đã tạo" (U4) cho các lệnh đã xong trước khi dừng; lệnh dở bị hoàn tác thì không tính. Đã làm.
- Giữ nguyên: 6 test cũ của đợt B đổi nội dung (đồng ý); nút "Hoàn tác việc này" của thẻ "Đã tạo" giữ như đang làm.
- KHÔNG đụng cách xử lý tin chờ của U1 khi Dừng / lỗi / quá 10 phút (đang có yêu cầu mới, khảo sát riêng). Mã U1 giữ nguyên.

## Đã làm

- **U12 "Tiếp tục việc dở"** (`ChatViewModel.TiepTuc.cs`, `ChatFailureKind.UsageLimit`, `ClaudeErrorMapper`). Lượt lỗi vì hết hạn mức thì hiện thẻ với nút **Tiếp tục việc dở** (gửi đúng một câu cố định "Hãy tiếp tục việc vừa dang dở." như tin thường, qua `StartTurn`, nên vẫn qua cổng an toàn / xác nhận / xem trước) và **Để sau**. Thẻ mất khi gửi tin mới, cuộc trò chuyện mới, đổi file, bấm Để sau. Lỗi hết tín dụng (`credits_required`) và các lỗi khác không hiện thẻ. **Giờ hạn mức mở lại đã có sẵn từ trước** trong câu báo lỗi (`AgentTexts.UsageLimit`, đọc `rate_limit_info.resetsAt` của luồng JSON); không có giờ thì câu bỏ phần đó, đúng mô tả của U12.
  - Đối chiếu tài liệu (đọc 15/12/2026): `https://code.claude.com/docs/en/agent-sdk/typescript#sdkratelimitevent` (`type: "rate_limit_event"`, `rate_limit_info.status` là `allowed | allowed_warning | rejected`, `resetsAt?: number` (Unix giây), `utilization?`, `errorCode?: "credits_required"`) và `https://code.claude.com/docs/en/agent-sdk/python#ratelimitinfo` (cùng trường, `resets_at` là Unix timestamp; kiểu cửa sổ `five_hour`, `seven_day`, …); `https://code.claude.com/docs/en/headless` (lỗi trong lượt in ra như `result`; mã lỗi `rate_limit` trong `system/api_retry`; `--resume`). Khớp với bộ đọc đang dùng (`ClaudeStreamParser.ParseRateLimit`). Máy build có `claude 2.1.347`; chỉ chạy `--version`.
- **U16 nhiều cuộc trò chuyện mỗi file** (`History/ChatHistoryController.Conversations.cs`, `ConversationListViewModel.cs`, `ChatHistoryRecord.Archived`, `Views/ConversationsPanel.xaml`, `WpfConversationExportDialog.cs`).
  - "Cuộc trò chuyện mới" **cất** cuộc đang mở vào danh sách của file (không xoá nữa); màn hình và phiên Claude vẫn về trống. Chỉ cất khi khách đã gõ ít nhất một câu.
  - Bảng "Các cuộc trò chuyện của file này" (menu Lịch sử): tên tự đặt từ dòng đầu câu đầu của khách (tối đa 60 ký tự), ngày, số tin; **tìm theo chữ** (không phân biệt hoa thường và dấu tiếng Việt, tìm trong tên và nội dung); **Mở lại** (hoán đổi với cuộc đang mở; Claude nhớ tiếp chỉ khi mã nối lại còn khớp và phiên chưa quá 30 ngày, không thì báo rõ); **Xuất** ra `.md` / `.txt` qua hộp lưu file của Windows (không có tên file dự án, đường dẫn hay tài khoản); **Xoá** từng cuộc (hỏi lại).
  - Giữ ràng buộc của lịch sử cũ: vẫn **một** file `history\<mã băm>.json` cho mỗi file dự án (khoá `archived` thêm vào cùng file, định dạng số 1 không đổi, file cũ đọc bình thường); không đường dẫn / tên file dự án; không đọc / ghi qua lối tắt; nối lại phiên chỉ qua `ClaudeSessionId` và `ResumeCode`; tin hệ thống đã che bằng `SensitiveText.Redact`; một cuộc cất hỏng bị bỏ riêng, không làm mất cuộc đang mở. "Xoá lịch sử của file này" và "Xoá toàn bộ lịch sử" xoá cả các cuộc cất (lời hỏi đổi cho đúng).
  - Con số (chủ dự án duyệt 15/12/2026): 20 cuộc mỗi file (cuộc đang mở + 19 cuộc cất), mỗi cuộc tối đa 200 tin như cũ, ở `HistoryLimits.MaxConversationsPerFile`. Cả file vẫn tối đa 2 MB (số cũ): quá thì bỏ cuộc cất cũ nhất trước, cuộc đang mở giữ tới cùng.
- **U10 nút "Mẫu câu"** (`ChatViewModel.MauCau.cs`, `IsPromptLibraryOpen`, toggle ở thanh trên của `ChatPane.xaml`): mở khối câu mẫu và "Câu của tôi" bất cứ lúc nào; tự đóng khi dùng một câu / điền mẫu / gửi tin; dòng giải thích khi trống.
- **U4 Dừng vẫn hiện thẻ "Đã tạo"** (`ChatViewModel.Stop` gọi `ShowCreatedCardAfterTurn`): phần tử lấy từ sổ bước hoàn tác (Transaction đã commit), nên lệnh bị rollback không tính.

## Chạy test

`dotnet test tests/AIchatREVIT.Tests -c Release -p:EnableWindowsTargeting=true` (net10.0): **4186/4186 đạt**. Biên dịch `-p:AllTestFrameworks=true` (net48, net8.0, net10.0) 0 lỗi; build add-in bốn đời (2024, 2025, 2026, 2027) 0 lỗi; `tests/AIchatREVIT.UiSnapshot` biên dịch 0 lỗi. Test mới: `Chat/History/Ux2CConversationsTests.cs` (cất, mở lại, nhớ / không nhớ phiên, mở lại Revit, tối đa 20, tìm, xoá, xuất, tên, định dạng file, cắt cỡ file, Esc, U12) và năm test trong `Chat/Ux2BTests.cs` (Dừng vẫn hiện thẻ, nút Mẫu câu). Không chờ CI.

## Test cũ phải đổi nội dung (để chủ dự án biết)

| Test | Vì sao đổi |
| --- | --- |
| `ChatHistoryControllerTests.NewConversation_DeletesTheHistoryOfThatFile` (nay `NewConversation_ClearsTheScreen_AndKeepsTheOldOneInTheFilesList`) | U16 đổi hành vi: "Cuộc trò chuyện mới" cất cuộc cũ thay vì xoá file lịch sử. Màn hình và phiên Claude vẫn về trống (giữ kiểm) |
| `LvTbStaticTests.ModalWindows_AreOnlyTheKnownOnes` | Thêm `WpfConversationExportDialog.cs` vào danh sách đóng các nơi gọi `ShowDialog` (hộp lưu file của Windows, thuộc ngoại lệ "hộp chọn / lưu file" chủ dự án đã chốt 11/12/2026) |

Không test nào bị bỏ, tắt hay Skip.

## Việc kỹ thuật tự làm (khách không thấy)

- Khoá `archived` nằm trong cùng file lịch sử; mỗi cuộc có mã 32 chữ số hex ngẫu nhiên, mã phiên và mã nối lại riêng; `FromJson` kiểm mã, ngày, tin, mã phiên (`ClaudeSessionId`), bỏ cuộc hỏng, cắt quá số lượng.
- `ChatHistoryStore.Fit` bỏ cuộc cất cũ nhất trước khi cắt tin của cuộc đang mở; `Save` giữ file khi chỉ còn cuộc cất.
- Việc "xoá hẳn" (Xoá lịch sử) đi qua `RunWithoutArchive` để không vô tình cất cuộc đang xoá.
- Khi lịch sử tắt hoặc file chưa lưu, các cuộc cất chỉ nằm trong bộ nhớ (không ghi đĩa).
- `AgentTexts.UsageLimitPrefix` để `ClaudeErrorMapper` nhận loại lỗi (cùng cách đang nhận gói Free và model).
- Test so chuỗi có ký tự điều khiển dùng `IndexOf(char)` (so chuỗi theo văn hoá của xUnit bỏ qua ký tự điều khiển).

## Lời văn mới chờ chủ dự án duyệt

Toàn bộ ở `src/AIchatREVIT.Chat.Core/ChatTexts.Ux2C.cs`; thêm hai câu sửa ở `ChatTexts.LichSu.cs` (lời hỏi và chú thích của "Xoá lịch sử của file này").

| Ý | Câu chính |
| --- | --- |
| U12 | "Claude dừng giữa chừng vì hết hạn mức. Khi hạn mức làm mới, bấm nút này để Claude làm tiếp việc đang dở.", "Tiếp tục việc dở", "Để sau", câu gửi "Hãy tiếp tục việc vừa dang dở." |
| U16 | "Các cuộc trò chuyện của file này…", ô "Tìm theo chữ", dòng "tên — ngày — N tin (đang mở)", Mở lại, Xuất, Xoá, hỏi xoá, "Claude không còn nhớ cuộc trò chuyện này: …", "Mỗi file giữ tối đa 20 cuộc trò chuyện: …", các câu báo xuất file, tiêu đề file xuất ("Cuộc trò chuyện với Claude (AIchatREVIT)", Bạn / Claude / Thông báo), "Chưa có cuộc trò chuyện nào được lưu cho file này." |
| U10 | Nút "Mẫu câu" và chú thích, "Chưa có câu mẫu nào cho file này, và chưa có câu nào được lưu. …" |
| Sửa | "Xoá lịch sử của file này": nay nói rõ xoá cả các cuộc cũ |

## Chưa chạy trên Revit thật / Claude Code thật

Mọi giao diện mới (bảng cuộc trò chuyện, nút Mẫu câu, thẻ Tiếp tục), hộp lưu file, ô tìm trong khung dockable; thẻ "Đã tạo" ngay sau Dừng (lệnh Revit làm nốt sau lúc Dừng không vào thẻ); nối lại phiên Claude của cuộc cũ bằng `--resume`; lỗi hết hạn mức thật. Checklist: `docs/checklist-ux2.md` phần M, N, O.

## Ý nào dừng

**U8 (Revit "Sẵn sàng / Đang bận" trước khi gửi): DỪNG, chưa viết mã.** Lý do: khảo sát cho thấy Revit API **không có** cách đọc trực tiếp "đang trong lệnh / đang có hộp thoại"; không chắc làm được an toàn. Chi tiết và các cách ở mục "Vấn đề cần quyết" của báo cáo cuối.

## Tiến độ

U12, U16, hai điểm chốt thêm xong; U8 dừng chờ quyết. Đã đẩy `rvt/ux2-c`.
