# Bước test gộp UX 2 (15/12/2026)

Nhánh `rvt/ux2-gop-test`, tách từ `rvt/ux2-c` (89665e5). Agent test độc lập, chưa viết phần nào của đợt A, B, C. Quy tắc chủ dự án 15/12/2026: có vấn đề thì báo, không tự quyết cách xử lý.

## Việc 1: đổi tên khi lịch sử tắt / file chưa lưu (chủ dự án chốt 15/12/2026)

- Nút **Đổi tên** TẮT (mờ), rê chuột thấy "Lưu file Revit hoặc bật lịch sử để đổi tên" (`ChatTexts.ConversationRenameDisabledToolTip`, thêm vào bảng "Lời văn mới chờ chủ dự án duyệt" của `ux2-c.md`).
- Không đổi tên trong bộ nhớ nữa: `ChatHistoryController.RenameConversation` từ chối khi `!IsEnabled || !Identity.IsSaved` (view model chặn, không chỉ giao diện); nút đổi theo lịch sử bật / tắt (`RefreshState` dựng lại danh sách).
- Ba điểm khác giữ nguyên: tên trùng cho phép; xuống dòng / ký tự lạ gộp một dòng; tên trống / chỉ dấu cách giữ tên cũ, không báo.
- Test: `Ux2CConversationsTests.Rename_IsDisabled_WhenHistoryIsOff_*`, `Rename_IsDisabled_ForAnUnsavedRevitFile_*`, `Rename_OtherRules_*`. Ghi chốt vào `ux2-c.md`; thêm mục 5 vào phần P của `docs/checklist-ux2.md`.

## Việc 2: soát diff từ 1129b8a

Đã đọc: hàng chờ (U1), phần chọn (U2), thẻ "Cho tôi xem" (U3), thẻ "Đã tạo" (U4), thẻ "Bắt đầu" (U9), "Tiếp tục việc dở" (U12), lịch sử nhiều cuộc (U16), `ApprovalBroker`, `ClaudeCodeBackend` (bước việc U11), `SelectionHost`, `CreatedElementsHost`, `RevitElementViewer`. Không có lệnh MCP mới (diff chỉ chạm `ApprovalBroker`, `ElementViewer`, `ToolLimits.Ux2` ở Tools.Core, không chạm Mcp / Tools / Skills / Device).

Kết quả soát, thấy đúng: tin chờ đi qua `StartTurn` (cùng đường tin thường, thẻ / hoàn tác / khoá thiết bị áp dụng); chỉ một tin chờ; Dừng, lỗi, quá hạn, cuộc trò chuyện mới, đóng khung chat đều không để tin chờ tự gửi; phần chọn mặc định không gửi, chỉ tin sắp gửi mới kèm, tự về không gửi; "Cho tôi xem" không Transaction, không trả lời thẻ, đi qua `ApprovalHost.CurrentApplication` trên luồng chính, thẻ "Đã tạo" kiểm lại khoá tài liệu; file lịch sử vẫn theo mã băm, mã phiên chỉ qua `ClaudeSessionId`.

### Lỗi tìm và sửa

1. **Tên loại do người dùng đặt đi vào câu bối cảnh gửi Claude** (U2). `RevitElementKinds.KindOf` dùng `category.Name` làm tên hiện khi loại không có trong bảng; với loại do người dùng tạo (loại phụ, kiểu đường, lớp CAD, mã dương) đó là chữ tự do, có thể có xuống dòng hay lời dặn. Sửa: chỉ dùng tên Revit trả cho loại có sẵn (mã âm); loại do người dùng tạo thành "phần tử khác"; `CategoryNames.Vietnamese` gộp tên về một dòng, bỏ ký tự điều khiển và ký tự định dạng (kể cả U+202E) trước khi cắt 30 ký tự. Test: `Ux2GopTests.CategoryNames_*`.
2. **Tên cuộc trò chuyện trong file lịch sử do chương trình khác ghi không được làm sạch** (U16). Đọc file: tên cuộc cất và tên cuộc đang mở lấy nguyên văn (có thể rất dài hoặc nhiều dòng) rồi hiện trong danh sách và file xuất. Sửa: `ChatHistoryRecord.FromJson` gọn thành một dòng, tối đa `TitleMaxChars` + 1 ký tự (dấu "…" của tên tự đặt); tên rỗng sau khi gọn thì "Cuộc trò chuyện". Test: `Ux2CConversationsTests.FileFromAnotherProgram_HostileTitles_*`.
3. **Thẻ "Bắt đầu", nút thử một câu, làm mất chữ khách đang gõ dở** (U9). `StartTry` ghi đè ô nhập. Sửa: nhớ chữ cũ và trả lại ô nhập sau khi gửi (hoặc khi bị chặn không gửi được). Test: `Ux2GopTests.StartTry_KeepsTheDraftTheCustomerWasTyping`.

Test thử phá thêm (đều đạt, không cần sửa mã): bấm đúp Gửi khi rảnh và khi đang chạy (một lượt, một tin chờ, tin thứ ba ở lại ô nhập); đóng khung chat khi có tin chờ (không gửi, bộ hẹn giờ muộn không ném lỗi); "Cuộc trò chuyện mới" lúc đang chạy với tin chờ (không gửi tin chờ vào cuộc mới); phần chọn không kèm khi chưa bấm nhãn. Các thử phá khác của đợt A, B, C (thẻ xác nhận + tin chờ, file lịch sử lớn, mã phiên sai) đã có test sẵn ở `Ux2BTests`, `Ux2CConversationsTests`, `HistoryAttackTests`.

## VẤN ĐỀ CẦN QUYẾT (tớ không tự chọn)

1. **Tin chờ gửi ngay sau lượt "Xem trước" làm mất thẻ "Sẽ làm"** (U1 và N10). Lượt xong thì `OnPreviewTurnFinished` hiện thẻ "Sẽ làm / Làm thật", rồi `SendQueuedAfterTurn` gọi `StartTurn`, mà `StartTurn` đóng thẻ "Sẽ làm" của lượt trước. Khách xếp tin chờ lúc đang xem trước thì chưa kịp thấy thẻ (bấm "Làm thật" không được), kế hoạch của lượt xem trước mất. Không lách cổng an toàn (lượt kế vẫn là xem trước nếu chế độ còn bật). Cách: (a) giữ nguyên, ghi vào checklist; (b) lượt vừa xong là lượt xem trước thì không tự gửi tin chờ, trả chữ về ô nhập kèm dòng báo (đề xuất, cùng kiểu với lượt lỗi / khoá thiết bị); (c) tin chờ không xếp được khi đang xem trước.
2. **Test chập chờn `RestartedServer_…`**: xem mục dưới, cần chọn cách.

## Test chập chờn `McpServerHardeningTests.RestartedServer_HasNewPortAndToken_OldTokenIsUseless`

- Chạy riêng test đó 30 lần (mỗi lần một tiến trình `dotnet test --no-build`): 30 đạt, 0 đỏ. Chạy cả lớp `McpServerHardeningTests` 12 lần: 12 đạt, 0 đỏ. Lần chạy đầy đủ cuối (4200 test): đạt, không đỏ.
- So với 1129b8a: diff UX 2 không chạm `src/AIchatREVIT.Mcp` hay `tests/.../Mcp`; không liên quan diff UX 2.
- Nguyên nhân khả dĩ (suy từ mã, chưa tái hiện được): sau khi tắt server cũ, test kiểm "kết nối tới cổng cũ phải bị từ chối". Test khác chạy song song trong cùng tiến trình cũng mở server cổng ngẫu nhiên, hệ điều hành có thể cấp đúng cổng vừa trả; khi đó kết nối thành công và `ThrowsAnyAsync<SocketException>` đỏ. Chỉ xảy ra khi chạy cả bộ test song song, xác suất thấp, mã thật không sai (cổng và mã Bearer đổi đúng).
- Phương án: (a) giữ nguyên, chấp nhận chập chờn hiếm, bấm chạy lại; (b) sửa test: bỏ kiểm cổng cũ khi cổng mới trùng cổng cũ hoặc xác nhận cổng cũ bị từ chối bằng 401 thay vì lỗi kết nối; (c) đưa lớp test MCP vào nhóm không chạy song song. Đề xuất (b); chưa sửa vì quy tắc "không sửa test đó".

## Chưa chạy trên Revit thật / Claude Code thật

Như `ux2-a.md`, `ux2-b.md`, `ux2-c.md` và `docs/checklist-ux2.md`; thêm: nút Đổi tên mờ và gợi ý khi rê chuột (WPF `ToolTipService.ShowOnDisabled`), tên loại phụ do người dùng tạo hiện là "phần tử khác" trên nhãn "Đang chọn".

## Tiến độ

Xong.

## Kết quả kiểm cuối

- Build add-in Release `RevitVersion=2024, 2025, 2026, 2027`: cả bốn đạt, 0 lỗi.
- `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0): 4200 / 4200 đạt, không bỏ test nào.
- `-p:AllTestFrameworks=true` (kiểm biên dịch net48, net8.0, net10.0): đạt. `tests/AIchatREVIT.UiSnapshot` biên dịch đạt.
- Test mới: `Ux2GopTests` (6), `Ux2CConversationsTests` (+4: hai test đổi tên bị tắt, một test các luật khác, một test tên độc từ file ngoài). Không test cũ nào đổi nội dung. Chưa chờ CI (chủ dự án xem).
