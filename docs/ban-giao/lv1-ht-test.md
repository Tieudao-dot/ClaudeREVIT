# Bàn giao: bước test LV1-HT (nút Hoàn tác)

Nhánh `rvt/lv1-ht-hoan-tac-test`, tách từ `1905242` (tip `rvt/lv1-ht-hoan-tac`, mã `af7fc72`). Agent test chưa viết phần nào của LV1-HT. Soạn 11/12/2026.
**Kết luận: ĐẠT phần local, chờ CI** (CI GitHub đang ngừng nhận job vì thanh toán; xem mục CI).
**Chưa chạy trên Revit thật, chưa thử Claude Code thật.**

## Đã kiểm gì
Rà mã `UndoController`, `UndoLedger`, `UndoHost`, `ChatViewModel.HoanTac`, `ChatPreferences`, `ToolLimits.Lv1Ht`, `ci.yml`, phần gộp nhánh TB-test, rồi thử phá bằng test và cấy lỗi.
1. **Công tắc**: mặc định TẮT (`ChatPreferences.Default`); file hỏng, rỗng, sai kiểu (`1`, `"true"`, `null`, `[1,2]`, ký tự NUL) đều ra TẮT. Tắt thì `RequestUndo` chỉ hiện hướng dẫn Ctrl+Z N lần, không gọi `PostAsync` (test đếm `PostAttempts` = 0). Có một chỗ **khác mô tả đề bài**: `UndoHost.Register` luôn đăng ký `DocumentChanged` kể cả khi công tắc tắt (chỉ đọc tên Transaction để đếm N cho dòng hướng dẫn và để bật công tắc có hiệu lực ngay). Không gửi lệnh nào, không đổi gì trong Revit; coi là thiết kế hợp lý, ghi để chủ dự án biết (xem "Điểm cần quyết").
2. **Hàng rào**: mỗi bước Undo phải khớp `Seq` và loại (add-in / khách); sai thì Redo ngay và dừng; hai tài liệu trong một lượt thì không có kế hoạch; đổi file giữa chừng thì dừng. Chỉ lượt cuối bị lùi; phần khách tự sửa dưới hay giữa các bước không bị đụng khi không tích ô.
3. **Ô tích**: mặc định không tích (kể cả bộ điều khiển mới chưa có lượt nào), tự bỏ tích ở mỗi lượt mới và khi "Cuộc trò chuyện mới"; không tích thì kế hoạch = null và không gửi gì.
4. **Đồng ý / Hủy hoàn tác**: Redo đúng số bước đã Undo (đếm đúng cả khi dừng giữa chừng); khách sửa lúc thẻ mở thì chỉ còn "Đồng ý". Đóng thẻ không chọn = Hủy hoàn tác (Redo). Điều **chỉ Revit thật biết**: ngăn Redo có thật sự còn khi đóng thẻ sau một lúc (đồng bộ trung tâm, tải lại bản mới) hay không. Mã đã bắt các sự kiện đó (`OnDocumentReset`, `Committed`) để chỉ còn "Đồng ý", nhưng không kiểm được Revit có phát đủ sự kiện không.
5. **Câu báo Claude**: hằng chữ, không có chỗ ghép; test so bằng đúng `UndoNoteForClaude + "\n\n" + câu khách gõ`, một lần; tin gõ lúc thẻ mở không vào `ChatTurnRequest` và ô nhập giữ nguyên.
6. **20 giây / 60 bước**: chỉ ở `ToolLimits.Lv1Ht.cs`; test tĩnh cấm `FromSeconds` và số 20 / 60 rời trong thư mục `Undo`; đúng 60 bước dùng được, 61 thì tắt.
7. **Nhật ký** `user_undo` / `user_redo`: tham số `{}`, không tên phần tử; `PostCommand` chỉ ở `UndoHost.cs` (hai dòng được phép, `SafetyBypassTests`).
8. **ci.yml**: so với `27584e3` chỉ đổi danh sách nhánh (không bỏ bước); test mới mô phỏng glob GitHub: `rvt/lv1-ht-hoan-tac-test`, `rvt/x/y-test`, `rvt/lv1-gop-1` khớp; `rvt/lv1-ht-hoan-tac`, `...-test2`, `main` không khớp. `BuildLayoutTests` không yếu đi (thêm kiểm `workflow_dispatch`, `paths-ignore`, không còn `'rvt/**'`).
9. **Phần gộp TB-test**: `ConfirmWindow`, `WpfChatPrompts` đã xoá, không còn tham chiếu (build đạt). Ba file test TB (`CardPromptsTests` 14, `LvTbStaticTests` 5, `LvTbTestTests` 19 test) **giống từng byte** bản `243c6e2`. Số test Lv1At / Lv1Rs cùng tên không đổi so với `27584e3`. Test cũ bị sửa: chỉ thêm tham số `TimeSpan.Zero` vào hàm dựng thẻ (tắt chờ chống bấm đúp để test không phải chờ), thêm một dòng kiểm 500 ms, và danh sách cho phép (`StaticRulesTests`, `DocumentCloseTrackerTests`, `SafetyBypassTests`) thêm đúng `UndoHost` kèm lý do: không yếu đi.
10. **Giao diện**: `UiHygieneTests` đạt (không màu / cỡ chữ cứng trong `UndoBar.xaml`).
- `tools/list`: không đổi (không file lệnh / schema nào bị sửa trong `Tools.Core` ngoài `ToolLimits`, `ApprovalBroker.Hint`; ba trần chữ của `Lv10NenTests` đạt). Không đổi con số nào.

## Build và test (máy cloud, Linux)
- Build add-in `-p:RevitVersion=2024|2025|2026|2027`: 0 lỗi, 0 cảnh báo cả bốn.
- `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0 chạy thật): **3828 đạt, 0 lỗi** (3815 của nhánh trước + 13 test mới ở `tests/AIchatREVIT.Tests/Chat/Undo/LvHtTestTests.cs`). `dotnet build tests/AIchatREVIT.Tests -p:AllTestFrameworks=true`: 0 lỗi (net48, net8.0 chỉ kiểm biên dịch trên Linux).

## CI
Chủ dự án chốt 11/12/2026: CI GitHub tạm ngừng vì thanh toán. Nhánh này khớp mẫu `rvt/**-test` nên CI sẽ tự chạy khi đẩy. Trạng thái: xem mục "Trạng thái CI" cuối file (ghi sau lần kiểm một lần). Không bấm re-run, không lách.

## Lỗi tìm được
Không tìm thấy lỗi nặng hay vừa. Lỗi nhẹ (không sửa, ngoài phạm vi, ghi để chủ dự án biết):
- (nhẹ) Câu báo Claude được lấy ra ngay đầu `StartTurn`. Nếu sau đó lượt bị chặn ở lớp quản lý thiết bị (hết hạn dùng, `DeviceGuardedChatBackend`) thì Claude không nhận câu báo ở lượt đó và cũng không ở lượt sau. Hiếm (mô hình đang ở trạng thái đã lùi, khách đang bị khoá); hậu quả chỉ là Claude có thể dùng mã phần tử cũ.
- (nhẹ) Mục do add-in khác đặt tên bắt đầu bằng đúng `AIchatREVIT: ` sẽ bị coi là của add-in này. Rất khó xảy ra; hàng rào vẫn kiểm `Seq` nên không lùi sai thứ tự.
- (nhẹ) Hủy hoàn tác vẫn chạy Redo khi công tắc bị tắt lúc thẻ đang mở (đúng ý: trả lại trạng thái cũ).

## Cấy lỗi: 18 / 18 bị bắt (sau khi thêm test); 15 / 18 bị bắt bởi test cũ
Làm trong bản sao ngoài cây chính, mỗi lỗi chạy `dotnet test --filter` (Chat.Undo, SafetyBypass, BuildLayout, StaticRules, UiHygiene), phục hồi sau mỗi lần.
| # | Lỗi cấy | Kết quả |
| --- | --- | --- |
| 1 | công tắc mặc định BẬT | bắt |
| 2 | công tắc TẮT vẫn gửi Undo | bắt |
| 3 | ô tích mặc định tích | **không bắt** (lượt đầu luôn tự bỏ tích) → thêm `TheTickIsOffFromTheStart…`, bắt |
| 4 | Undo sai mục không Redo lại | bắt |
| 5 | bỏ so loại / `Seq` (lùi lan sang bước khách) | bắt |
| 6 | Redo thiếu một bước | bắt |
| 7 | tin gõ khi thẻ mở vẫn gửi | bắt |
| 8 | câu báo Claude chèn lặp chữ khách | **không bắt** (chỉ kiểm đầu / cuối) → thêm so bằng đúng câu, bắt |
| 9 | 60 → 61 bước | bắt |
| 10 | `PostCommand` ngoài `UndoHost` | bắt |
| 11 | bỏ chống bấm đúp ở máy trạng thái | **không bắt** (có lớp chắn khác che) → thêm test giao diện trễ + Revit chậm, bắt |
| 12 | ci.yml sai glob (`rvt/**`) | bắt |
| 13 | đóng thẻ không chọn = Đồng ý | bắt |
| 14 | hạn 20 giây → 2 giây | bắt |
| 15 | file cài đặt hỏng thành BẬT | bắt |
| 16 | kế hoạch bỏ qua ô tích | bắt |
| 17 | lùi tới đáy ngăn xếp | bắt |
| 18 | nhật ký ghi tham số | bắt |

## Chưa kiểm được
Chưa chạy trên Revit thật, chưa thử Claude Code thật: `PostCommand` Undo / Redo thật từ add-in, sự kiện `DocumentChanged` thật, Revit gộp bước, ngăn Redo bị bỏ sau đồng bộ, giao diện thật (sáng / tối, 150%). Phần bổ sung ở `docs/checklist-lv1.md` mục HT.7 (5 mục mới để chủ dự án tự thử).

## Điểm cần quyết
Công tắc nên giữ TẮT cho tới khi HT.7 đạt. Có muốn công tắc TẮT cũng không đăng ký `DocumentChanged` không (khi đó dòng hướng dẫn mất con số N)? Đề xuất: giữ như hiện tại.

## Trạng thái CI
Đã đẩy `4fb0e04` rồi commit bàn giao; CI tự chạy một lần (lần 48748049645): job **không khởi động** vì thanh toán ("recent account payments have failed or your spending limit needs to be increased"), không phải lỗi mã. Không re-run, không lách. Chờ chủ dự án xử lý Billing rồi bấm Re-run jobs.
