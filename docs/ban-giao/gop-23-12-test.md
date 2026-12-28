# Test độc lập bước gộp 23/12 (`rvt/tmda-gop-23-12-test`)

Tách từ `38573e3`. Không đẩy, không tag, không đổi số phiên bản, không đụng `main`. **Chưa chạy trên Windows, Revit hay Claude
Code thật.**

## Lỗi tìm được và đã sửa

| Khách gặp gì | Sửa | Test (đỏ trước khi sửa) |
| --- | --- | --- |
| Câu hỏi `ask_user` đang mở, lệnh xoá / đọc file xin xác nhận: thẻ xác nhận nằm sau câu hỏi nhưng hạn 210 giây đã chạy; khách trả lời muộn hay không trả lời thì thẻ chỉ hiện một thoáng rồi tự là "Không" | Thẻ vẫn xếp hàng như cũ; `ApprovalBroker` chỉ tính hạn trả lời từ khi các câu hỏi đứng trước nó đã xong. Chỉ kéo dài lúc chờ: Dừng, đóng khung chat, huỷ vẫn là "Không" | `GopDocLapTheTests.AConfirmationBehindAQuestion_IsNotOnTheClockUntilTheQuestionIsAnswered` (cổng ghi, đọc file; hạn thẻ 3 giây trong test) |

Đã sửa `ApprovalBroker.cs` (thêm `IApprovalQuestions`, `ApprovalRequest.IsQuestion`), `ApprovalCardViewModel.cs` (cho biết câu
hỏi nào còn chờ), `QuestionBroker.cs` (đánh dấu câu hỏi). Không đổi ai được trả lời thẻ, không đổi điều kiện "Có".

Tổng chờ tối đa một thẻ: 210 (lượt) + 210 (câu hỏi) + 210 (trả lời), bằng `ApprovalPauseBudget`, vẫn trong `ClaudeToolTimeout`.

## Test thêm

- `Gop/GopDocLapTheTests.cs`: ba nguồn thẻ, mọi thứ tự hai và ba thẻ; bấm đồng ý, nút thẻ cũ, bấm đúp, Dừng, đóng khung chat,
  bấm X, cửa sổ thẻ lỗi, Esc, huỷ.
- `Gop/GopDocLapTests.cs`: chuỗi lệnh MCP với bộ lệnh thật ở hai chế độ nạp (mọi lệnh ghi bị giữ cả khi xem trước); byte gửi ra
  stdin và tham số (có / không ảnh, lượt đầu / nối lại); lịch sử ↔ dự án nối như `HistoryHost` (đổi view, lưu, đóng bị huỷ,
  cuộc mới, đổi file, mở lại); file Word ác ý qua ba đường đọc trên luồng ngăn xếp 384 KB.
- Cấy lỗi (đổi file luôn quên quy tắc; bỏ chặn `@`; bỏ kiểm Dừng khi xếp hàng; cho nút thẻ cũ trả lời): test đỏ.

Không test cũ nào bị sửa. `build.ps1` thêm checklist mới (test `TtbTests` đòi). Đối chiếu file test với `28ca98d`, `4614402`, `3e596a4`: không mất hay nới điều kiểm nào so với nguồn.

## Ba chỗ F2 đã nới test canh (chờ chủ dự án duyệt, giữ nguyên)

| File | Trước | Sau (`3e596a4`) |
| --- | --- | --- |
| `Ux/UxAttackTests.cs` (~355) | `ChatTurnRequest` chỉ có `Preview`, `Text` | thêm `Attachments`; kèm điều kiểm mới: `TurnAttachment` kín, đúng sáu thuộc tính |
| `Tools/Lv1Tb/LvTbStaticTests.cs` (~53, ~62) | ba file được gọi `ShowDialog` | thêm `Chat/WpfAttachments.cs`; kèm điều kiểm: đúng một hộp mở file, không hộp hỏi |
| `Tools/Nc6/Nc6KiemLaiTests.cs` (~377) | chỉ `McpToken.cs` được gọi `ToBase64String` | thêm đúng một biểu thức `Convert.ToBase64String(image.ImageBytes!)` trong `AttachmentPrompt.cs` |

## Hiện trạng ghi lại, chưa sửa (cần chủ dự án quyết nếu muốn đổi)

- **`ask_user` giả được thẻ xác nhận.** Thẻ không hiện tiêu đề; trợ lý đặt được đúng câu "… Bạn đồng ý?" và nút "Đồng ý" /
  "Không" hay "Đọc" / "Không đọc". Khác biệt còn lại: thêm nút "Đóng", không có phần giải thích / danh sách. Cùng dòng nhắc
  dưới nút. Bấm vào đó chỉ gửi chữ cho trợ lý, không cấp quyền gì.
- Câu hỏi nằm sau thẻ xác nhận vẫn bị tính giờ lúc chờ (hết giờ thì "không trả lời", không phải đồng ý).
- Cửa sổ thẻ không mở được lúc hỏi đọc file: không đọc gì, nhưng trợ lý được báo "khách không đồng ý" cho cả lượt.
- `ask_user` / `record_choice` / bốn lệnh dự án không có trong lời dặn liệt kê tên của chế độ "nạp lệnh theo nhu cầu" (vẫn có
  trong `tools/list`; trợ lý phải tự tìm bằng ToolSearch). Chưa thử với Claude Code thật.
- Trần 20 triệu ký tự: không đổi việc nhập skill hợp lệ (skill dài vậy trước cũng bị từ chối), chỉ câu báo lỗi khác.

## Chỉ đọc mã, không chạy

- `HistoryHost.cs`, `ProjectHost.cs`, `McpHost.cs`, `CardWindows.cs`, XAML (phần Addin / WPF không chạy được ở đây). Binding XAML
  chỉ đối chiếu tên thuộc tính bằng script.
- Thứ tự Esc: khung chat đang có thẻ thì Esc là "Không" của thẻ (kể cả khi bảng Dự án đang mở).
- Lịch sử và dữ liệu dự án ở hai thư mục khác nhau nên xoá bên này không đụng bên kia; xuất cuộc trò chuyện và gói hỗ trợ chỉ
  lấy tin nhắn và nhật ký.

## Chưa kiểm được

Windows, net48 / net8.0 (chỉ biên dịch), WPF `DispatcherFrame` thật, Revit, Claude Code thật, bố cục ở khung 240 px.
Thử tay: `docs/checklist-gop-23-12.md`.

## Rà riêng bản sửa cổng hỏi

Phạm vi: `git diff 38573e3..e7341f1 -- src` và test của nó. Không tìm thấy lỗi trong mã; **không đổi `src/`**. Chưa chạy trên
Windows, WPF `DispatcherFrame` thật, Revit hay Claude Code thật.

### Trần thời gian chờ (hằng số hiện tại)

- Một thẻ tệ nhất: chờ lượt 210 + chờ câu hỏi đứng trước 210 + chờ khách 210 = **630 giây**, bằng `ApprovalPauseBudget`.
- Lệnh tệ nhất: `BusyTimeout` 60 + `run_steps` 480 + 630 = 1170 giây, dưới `ClaudeToolTimeout` 1200 giây.
- Nhiều câu hỏi xếp trước dùng chung một đoạn chờ; câu hỏi đến sau không tính.
- Khoá bằng `Gop/GopRaCongHoiTests.WorstCaseOfOneCard_…`: cách chờ giả ghi lại hạn cổng xin, so bằng hằng số thật.

### Cấy lỗi (mỗi lỗi có test đỏ; mã đã trả về nguyên)

Bỏ đoạn chờ câu hỏi; bỏ trần của đoạn chờ; tính cả câu hỏi đến sau; đọc câu hỏi sau khi đưa thẻ lên; bỏ kiểm huỷ; chỉ chờ
câu hỏi (huỷ không kết thúc ngay); bỏ tạm dừng đồng hồ lệnh.

### Bài đỏ ở CI `51195893014` (`NoWayOfGettingRidOfACard…("RQG")`, "cửa sổ thẻ mở lỗi"): lỗi của bài test

- Thẻ kế tiếp được đưa lên từ luồng của lời hỏi vừa tới lượt. `IsOpen` bật trước khi `CardDeskViewModel` biết, nên
  `WindowFailed` / bấm X lúc đó không làm gì; vòng lặp quay hết 50 lần trong khi luồng kia chưa chạy xong.
- Tái hiện chắc chắn: chèn 30 ms vào lúc `IsOpen` bật ở luồng khác thì bài cũ đỏ ở nhiều thứ tự.
- Sửa bài: chờ cửa sổ thẻ theo kịp (`NextCard(chat)`) rồi mới gạt; giữ trần 50 và điều kiểm "không bao giờ Có", thêm "không
  còn thẻ nào". Với độ trễ chèn vào, bài đã sửa đạt.
- Add-in thật chỉ có một luồng giao diện. Thẻ đến sau khi cửa sổ lỗi vẫn gạt được:
  `ACardThatArrivesAfterTheWindowFailed_CanStillBeGottenRidOf`.

### Hiện trạng còn lại (đọc mã, chưa sửa; đều nghiêng về "Không")

- Thẻ thứ hai chỉ chờ lượt 210 giây, trong khi thẻ đầu (đứng sau câu hỏi) giữ lượt được tới 420 giây. Ví dụ câu hỏi, rồi thẻ
  đọc file, rồi thẻ xoá: thẻ xoá có thể tự là "Không" khi chưa kịp hiện. Trước bản sửa trường hợp này thường vẫn kịp hiện.
  Muốn đổi thì phải nới thời gian chờ, cần chủ dự án quyết.
- Luồng chính có thể đợi một thẻ tới 630 giây (trước 420), vẫn bơm tin nhắn.
- Câu hỏi đến đúng giữa lúc đọc danh sách câu hỏi và lúc đưa thẻ lên thì không được tính: thẻ sau nó vẫn bị tính giờ.

### Kiểm sau cùng

- Chạy lặp 200 vòng các bài thẻ (`GopDocLapTheTests` các bài xếp hàng, toàn bộ `GopRaCongHoiTests`) trên 1 nhân, 2 nhân và 4
  nhân (`taskset`): đạt cả ba. Vòng lặp là file tạm, không commit.
- `dotnet test` net10.0: 5340/5340. Biên dịch test ba nền: 0 lỗi (net48, net8.0 chưa chạy trên máy này).
- `src/` không đổi nên không build lại bốn đời add-in.
