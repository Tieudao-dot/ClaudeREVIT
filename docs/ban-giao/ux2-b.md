# Bàn giao: đợt UX 2, đợt B (U1, U2, U4, U9, U10, U11)

Nhánh `rvt/ux2-b`, tách từ `rvt/ux2-a` (`387af7f`), đã gộp `rvt/quy-tac-lam-viec` (`cf111fe`). Soạn 15/12/2026. **Chưa chạy trên Revit thật, chưa thử Claude Code thật.**

## Đã làm

- **U1 Xếp hàng tin nhắn** (`ChatViewModel.HangCho.cs`). Lúc Claude đang chạy, Gửi / Enter / nút mới **Gửi sau** xếp tin vào hàng chờ (tối đa 1 tin); nhãn "Sẽ gửi sau khi Claude xong: …" có nút **Bỏ**. Lượt xong bình thường thì tin tự gửi qua đúng đường của tin thường (`StartTurn`). Dừng, lượt lỗi, tin quá 10 phút: tin **không** tự gửi, chữ trả lại ô nhập kèm một dòng nhắc; cuộc trò chuyện mới thì bỏ. Còn thẻ xác nhận / đang hoàn tác / máy bị khoá lúc lượt xong thì không gửi, trả chữ lại. `/giup` mở được cả lúc đang chạy (không bị xếp hàng).
- **U2 Nhãn "Đang chọn N phần tử"** (`ChatViewModel.ChonPhanTu.cs`, `Selection/`, `Addin/SelectionHost.cs`). Mặc định KHÔNG gửi (chủ dự án chốt). Bấm nhãn thì chỉ tin sắp gửi kèm một câu bối cảnh do add-in viết (loại và tối đa 200 mã phần tử; quá thì chỉ số lượng); gửi xong nhãn tự về không gửi. Nhãn đổi theo phần chọn, ẩn khi bỏ chọn. Câu gợi ý đổi theo phần chọn. Bối cảnh của tin xếp hàng lấy lúc xếp hàng.
- **U4 Thẻ "Đã tạo"** (`ChatViewModel.DaTao.cs`, `CreatedCardViewModel.cs`, `Addin/CreatedElementsHost.cs`). Sau lượt có ghi mô hình: "Đã tạo: 12 tường, 1 sàn, 3 cửa" với **Chọn**, **Phóng tới**, **Hoàn tác việc này**, **Đóng**. Mã phần tử lấy từ sổ bước hoàn tác (phần tử các Transaction của lượt vừa thêm), không từ chữ Claude kể, không thêm lệnh MCP. Chọn / phóng tới tối đa 500 phần tử (cùng số với "Cho tôi xem"). "Hoàn tác việc này" là nút Hoàn tác có sẵn của khung chat.
- **U9 Thẻ "Bắt đầu" ba bước** (`ChatViewModel.BatDau.cs`, `Settings/GettingStartedStore.cs`). ① đồng ý dữ liệu (luôn ✓: chưa đồng ý thì khung chat bị che), ② cài và đăng nhập Claude (một nút: Cài giúp tôi / Đăng nhập / Mở Cài đặt, kèm câu "Gói Claude Free không dùng được; cần gói Pro, Max hoặc Ultra"), ③ **Thử câu này** gửi "Liệt kê các tầng của dự án." như tin thường. Thẻ chỉ hiện cho máy từng được thấy là cần cài / đăng nhập (trạng thái nhớ ở `settings\getting-started.json`), xong khi lượt đầu thành công hoặc khách bấm **Để sau**. Khi thẻ hiện, dòng nhắc đăng nhập cũ ẩn đi (cùng một việc).
- **U10 Câu mẫu có chỗ trống và "Câu của tôi"** (`ChatViewModel.MauCau.cs`, `PromptTemplates.cs`, `Settings/SavedPromptsStore.cs`). Ba câu mẫu (tường bao, sàn, tầng mới) có hộp 2–4 ô (số mét lớn hơn 0, tầng chọn từ danh sách tầng thật của dự án); **Điền** ghép thành câu vào ô nhập, chưa gửi. Dấu ☆ trên tin đã gửi lưu vào "Câu của tôi" (20 câu, 500 ký tự, `settings\saved-prompts.json`), hiện cạnh gợi ý.
- **U11 Việc đã làm** (`ChatMessageViewModel.cs`, Agent: `IToolStepSink`, `ToolResultEvent`). Mỗi lệnh của add-in Claude gọi là một dòng (tên tiếng Việt) "… đang làm / ✓ / ✗ lệnh báo lỗi / ■ đã dừng"; mở khi đang chạy, gập thành "N bước" khi xong; tối đa 50 dòng rồi "và N bước nữa". Dòng xong / lỗi đọc từ khối `tool_result` (`is_error`) của luồng JSON; lệnh nội bộ của Claude Code (vd ToolSearch) không phải một bước.
- **Ba điểm chủ dự án chốt thêm 15/12/2026** (về các điểm của đợt A): (1) chỉ còn dòng "Đã dùng skill: Tên (Nhãn)", bỏ tin "Đang dùng skill vẽ …" (xoá `SkillTexts.UsingSkill`); (3) nút **Cuộc trò chuyện mới** bằng chuột và Ctrl+Shift+N đều hỏi lại bằng thẻ khi đang chạy dở; (5) Esc khi Cài đặt hoặc Trợ giúp mở chỉ đóng bảng đó, không Dừng. Điểm 2 (cỡ chữ áp mọi cửa sổ) và 4 (handler phím tắt riêng) giữ nguyên.

## Chạy test

`dotnet test tests/AIchatREVIT.Tests -c Release -p:EnableWindowsTargeting=true` (net10.0): **4159/4159 đạt**. Biên dịch `-p:AllTestFrameworks=true` 0 lỗi; build add-in cả bốn đời (2024, 2025, 2026, 2027) 0 lỗi; `tests/AIchatREVIT.UiSnapshot` biên dịch 0 lỗi. Test mới: `tests/AIchatREVIT.Tests/Chat/Ux2BTests.cs` (51 test: hàng chờ, nhãn chọn, thẻ Đã tạo, thẻ Bắt đầu, mẫu câu, Câu của tôi, việc đã làm, ba điểm chốt thêm, và kiểm XAML / add-in nối đúng) và hai test ở `Agent/ClaudeCodeBackendTests.cs` (bước chỉ báo một lần, lỗi, lệnh nội bộ). Không chờ CI.

## Test cũ phải đổi (để chủ dự án biết)

| Test | Vì sao đổi |
| --- | --- |
| `ChatViewModelTests.WhileRunning_PrimaryButtonBecomesStop_AndSendIsBlocked` | Hành vi cũ "Enter lúc đang chạy không làm gì" chính là điều U1 thay: nay Enter xếp hàng (vẫn không gửi ngay, không có lượt chạy chồng) |
| `ChatViewModelTests.NewConversation_ClearsMessages_StopsRunningTurn_AndResetsBackend` | Điểm chốt thêm số 3: nút chuột hỏi lại khi đang chạy; test cho khách chọn đồng ý |
| `SkillsPanelViewModelTests.SkillUsed_ShowsNoticeOncePerTurn_BeforeTheAnswer`, `SkillVeTests` | Điểm chốt thêm số 1: bỏ tin "Đang dùng skill vẽ" (sửa nội dung kiểm: còn đúng một dòng "Đã dùng skill", không còn tin hệ thống) |
| `ClaudeStreamParserTests.KeepAliveEvents_AreActivity` | Tin `user` có khối `tool_result` nay là `ToolResultEvent` (U11); tin `user` không có khối đó vẫn là `ActivityEvent` |
| `StaticRulesTests.RevitApi_OnlyInRevitProjects` | Danh sách nơi được gọi `ExternalEvent.Create` thêm `CreatedElementsHost.cs` (nút Chọn / Phóng tới ngoài ngữ cảnh lệnh của Revit; chỉ đọc và đổi phần chọn) |
| `tests/AIchatREVIT.UiSnapshot/SampleData.cs` | Bỏ lời gọi `SkillTexts.UsingSkill` đã xoá |

Không test nào bị bỏ, tắt hay Skip.

## Việc kỹ thuật tự làm (khách không thấy)

- Nhãn chọn đọc phần chọn bằng sự kiện **Idling** của Revit (có ở cả bốn đời), so chữ ký rẻ (số lượng, tổng mã) nên chỉ tính lại khi phần chọn đổi; không dùng sự kiện `SelectionChanged` vì không kiểm được nó có ở Revit 2024 (gói build chỉ kiểm tra tại chỗ cho các đời đã build, không có tài liệu từng đời). Đọc loại tối đa 2 000 phần tử.
- Tên loại tiếng Việt theo `BuiltInCategory` ở `Selection/SelectionSnapshot.cs` (`CategoryNames`); loại lạ dùng tên Revit trả (chữ thường, cắt 30 ký tự). Phần tử không có loại hoặc là loại (type) không tính vào thẻ "Đã tạo".
- Thẻ "Đã tạo" chỉ dựng sau `FinishTurn` (lượt xong hoặc lỗi), không dựng khi khách bấm Dừng.
- ExternalEvent riêng cho thẻ "Đã tạo" (như `UndoHost`), kiểm lại tài liệu đang xem trước khi chọn.
- Tin chờ hết hạn bằng bộ hẹn giờ posting về luồng giao diện; bối cảnh phần chọn của tin chờ lấy lúc xếp hàng; Dừng / lỗi / hết hạn trả chữ về ô nhập (ô đang có chữ thì chữ chờ đứng trước).
- Backend: `ToolUseEvent.ToolUseId`, `AssistantMessageEvent.ToolIds`, `ToolResultEvent` (cờ `is_error`); mỗi lệnh thành một bước đúng một lần dù tới cả từ luồng từng phần lẫn tin hoàn chỉnh (khớp mã lời gọi, lệnh không có mã thì mã tự sinh).
- `PromptModelSnapshot.LevelNames` (tối đa 20 tầng, thêm tham số tuỳ chọn); `PromptHost` đọc 20 tầng thay vì 2.
- Con số ở một chỗ: `ViewModels/Ux2BLimits.cs`; `ShowElementsMax` (500) dùng lại cho thẻ "Đã tạo".

## Lời văn mới chờ chủ dự án duyệt

Toàn bộ ở `src/AIchatREVIT.Chat.Core/ChatTexts.Ux2B.cs` (U1, U2, U4, U9, U10, U11) và `ChatTexts.TroGiup.cs` (hỏi lại khi bấm nút chuột dùng lại câu của phím tắt; không có câu mới).

| Ý | Câu chính (xem file để đọc đủ) |
| --- | --- |
| U1 | "Gửi sau", "Sẽ gửi sau khi Claude xong: …", "Bỏ", "Đã có một tin đang chờ gửi…", "Tin đang chờ đã quá 10 phút nên chưa gửi…", các câu trả chữ lại ô nhập khi Dừng / lỗi / không gửi được |
| U2 | "Đang chọn N phần tử: … (bấm để gửi kèm)", "Sẽ gửi kèm: … (bấm để bỏ)", chú thích nhãn; hai câu gợi ý "Đổi chiều cao các tường đang chọn thành 3,3 m." và "Cho tôi biết các phần tử đang chọn là gì, kèm kích thước."; **câu bối cảnh gửi Claude** ("[Bối cảnh do add-in thêm, không phải người dùng gõ] Người dùng đang chọn trong Revit …") |
| U4 | "Đã tạo: …", Chọn, Phóng tới, Hoàn tác việc này, Đóng, "Revit không chọn được lúc này…", "Chọn được N trong M phần tử…" |
| U9 | "Bắt đầu với AIchatREVIT", "① Đồng ý dữ liệu", "② Cài và đăng nhập Claude", "③ Thử một câu", "Gói Claude Free không dùng được; cần gói Pro, Max hoặc Ultra.", Cài giúp tôi, Đăng nhập, Mở Cài đặt, Thử câu này, "Liệt kê các tầng của dự án.", Để sau |
| U10 | "Câu có chỗ trống…", nhãn ô (Dài / Rộng / Cao / Tầng), Điền, Huỷ, "Điền số lớn hơn 0…", "Câu của tôi", ☆, các câu báo lưu / trùng / quá dài / đủ 20 / không lưu được; ba mẫu câu ở `PromptTemplates.cs` |
| U11 | "Việc đã làm (N bước)", "N bước", "và N bước nữa", "(đang làm)", "(lệnh báo lỗi)", "(đã dừng)", dấu ✓ ✗ ■ … |

## Chưa chạy trên Revit thật / Claude Code thật

Chọn và phóng tới của thẻ "Đã tạo"; đọc phần chọn bằng Idling (độ trễ, tải khi chọn nhiều); số lượng và loại của thẻ "Đã tạo" (phần tử phụ như tấm kính, đố, thẻ ghi chú có lọt vào không); định dạng `tool_use.id` / `tool_result.is_error` trong luồng JSON của Claude Code thật (theo định dạng tin nhắn chuẩn, chưa thấy tận mắt); cài ngầm và đăng nhập trong thẻ "Bắt đầu" trên máy trắng; DPI và cỡ chữ lớn với các thẻ mới. Checklist: `docs/checklist-ux2.md` phần F đến L.

## Ý nào dừng

Không ý nào phải dừng. Các điểm cần chủ dự án quyết nằm ở "Vấn đề cần quyết" trong báo cáo cuối của agent (gửi về luồng chính), nhắc lại ở đây:

1. Nút "Hoàn tác việc này" của thẻ "Đã tạo" dùng nút Hoàn tác có sẵn; công tắc Hoàn tác tự động đang TẮT nên nút chỉ hiện hướng dẫn bấm Ctrl+Z N lần (không tự lùi).
2. "Câu của tôi" và câu mẫu có chỗ trống chỉ hiện khi khung chat trống (cạnh gợi ý), đúng "cạnh gợi ý" của mô tả; muốn dùng giữa cuộc trò chuyện thì cần quyết thêm.
3. Bấm Dừng thì không hiện thẻ "Đã tạo" dù đã tạo được vài phần tử trước khi dừng.

## Tiến độ

Đợt B xong, đã đẩy `rvt/ux2-b`.

## Ghi chú 15/12/2026 (chủ dự án chốt, làm ở đợt C, xem `ux2-c.md`)

Điểm 2 và 3 của "Ý nào dừng" ở trên đã chốt: câu mẫu / "Câu của tôi" có thêm nút **Mẫu câu** ở thanh trên (mở bất cứ lúc nào), và bấm Dừng vẫn hiện thẻ "Đã tạo". Điểm 1 giữ nguyên (nút "Hoàn tác việc này" như đang làm). Sáu test cũ đợt B đổi nội dung: chủ dự án đồng ý. Cách xử lý tin chờ U1 khi Dừng / lỗi / quá 10 phút giữ nguyên, đang có khảo sát riêng.
