# Khảo sát nút "Hoàn tác" trong khung chat

Khảo sát ngày 11/12/2026 (đợt LV1, bước LV1-HT-KS). Chỉ khảo sát và viết tài liệu, chưa viết mã. Mọi chữ ký API dưới đây đã đọc
thẳng từ gói tham chiếu `Nice3point.Revit.Api.RevitAPI` và `RevitAPIUI` của bốn đời (2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0, đúng
bản trong `build/Revit.props`) bằng một chương trình nháp đặt ngoài repo (đọc metadata, không chạy Revit, không commit file nào của
Autodesk). Chỗ nào chỉ là suy luận hay cần Revit thật thì ghi rõ "chưa xác minh".

---

## Phần 1. Tóm tắt một trang (cho chủ dự án)

**Cậu muốn gì.** Trong khung chat có nút "Hoàn tác" cho việc vừa làm xong. Bấm thì mô hình về lại như trước việc đó. Khung chat hiện
hỏi lại: "Đồng ý" (giữ trạng thái đã hoàn tác, nút Hoàn tác tắt) hoặc "Hủy hoàn tác" (trả lại kết quả của việc đó, nút Hoàn tác dùng
lại được).

**Khó ở đâu.** Revit không cho add-in một lệnh "hoàn tác" nào (đã kiểm cả bốn đời: `Document` không có hàm Undo). Cái add-in gọi
được duy nhất là "giả vờ bấm nút Undo / Redo của Revit" (`PostCommand` với `Undo` và `Redo`). Cả hai lệnh này có trong bốn đời.

**Điều quan trọng nhất tìm ra.** Ý "Hủy hoàn tác" của cậu chính là nút **Redo** của Revit: sau khi Undo, Revit giữ sẵn kết quả cũ để
Redo trả lại đúng như cũ (đúng cả mã phần tử). Cách "gói cả lượt chat trong một nhóm rồi huỷ nhóm" (`TransactionGroup.RollBack`) thì
tài liệu Revit nói thẳng: huỷ rồi **không làm lại được**. Cách "tự xoá những gì vừa tạo" thì không trả lại đúng được những gì bị xoá
hay sửa. Vì vậy chỉ cách dùng Undo / Redo thật của Revit làm được trọn yêu cầu của cậu.

**Đề xuất:** dùng Undo / Redo thật của Revit, kèm một "sổ ghi bước" để add-in biết chắc những bước nào của lượt chat đang nằm trên cùng
ngăn xếp hoàn tác. Add-in đã có sẵn một nửa (đếm bước theo sự kiện `DocumentChanged`, dùng cho câu nhắc Ctrl+Z hiện nay).

**Nó chỉ chắc chắn khi nào.** Nút Hoàn tác chỉ bật khi ngay sau việc đó cậu chưa tự sửa gì trong Revit, vẫn đang ở đúng file đó và chưa
bắt đầu việc mới. Nếu cậu đã sửa tay, nút tự tắt và báo lý do (vì Undo của Revit sẽ lấy mất việc của cậu). Nếu cậu sửa tay lúc thẻ xác
nhận đang mở thì nút "Hủy hoàn tác" cũng tắt (Revit xoá kết quả cũ khi có thay đổi mới), thẻ nói rõ.

**Việc nhiều bước.** Một việc của Claude có thể tạo nhiều bước Ctrl+Z (khoảng 30 với nhà nhiều tầng). Bấm Hoàn tác một lần, add-in tự
undo từng bước cho hết. Lệnh `run_steps` (đợt 1) gộp cả việc thành một bước nên nhanh và gọn hơn nhiều.

**Chưa chắc, phải thử trên Revit thật** (có checklist ngắn ở mục 8): Revit có nhận lệnh Undo/Redo giả lúc add-in đang chạy không; một lệnh
gộp (`run_steps`, cầu thang) thành mấy bước trên ngăn xếp; Redo còn đủ sau khi bấm Undo nhiều lần không.

**Công sức:** khoảng 6 việc nhỏ (mục 7), không thêm thư viện, không thêm lệnh cho Claude, không đụng cổng an toàn.

**Cần cậu chốt:** 5 điểm ở mục 9 (đáng kể nhất: nếu cậu đã tự sửa Revit sau việc đó thì tắt nút hay vẫn cho hoàn tác riêng phần của
Claude).

---

## Phần 2. Kỹ thuật

### 2.1 Nền đã xác minh (chữ ký API, bốn đời giống nhau)

| Điều | Kết quả | Nguồn |
| --- | --- | --- |
| `Document` có hàm hoàn tác / làm lại | **Không**. Quét mọi thành viên: không có Undo, Redo, UndoStack, timestamp; chỉ có `IsModifiable`, `IsModified`, `IsReadOnly`, `Save*`, `Close*` | metadata bốn đời |
| `PostableCommand.Undo`, `PostableCommand.Redo` | **Có** (cả hai, cả bốn đời), cùng `RevitCommandId.LookupPostableCommandId`, `UIApplication.PostCommand`, `UIApplication.CanPostCommand` | metadata + XML doc (`since 2014`) |
| `PostCommand` | Hàng đợi tin nhắn của Revit, chạy "khi quyền điều khiển trả về từ ngữ cảnh API hiện tại"; ném `InvalidOperationException` nếu đã có lệnh đang chờ; chỉ nhận `PostableCommand` hoặc lệnh ngoài | XML doc |
| `TransactionGroup` | `Start`, `Commit`, `Assimilate`, `RollBack`, `GetStatus`, `HasStarted`, `HasEnded`, `IsFailureHandlingForcedModal`. Tài liệu: `RollBack` "huỷ mọi transaction đã commit trong nhóm... **một khi nhóm bị rollback, các bước đã huỷ không làm lại được**"; `Assimilate` gộp thành một mục hoàn tác mang tên nhóm; chỉ `Start` được khi không có Transaction nào đang mở; `Assimilate`/`Commit`/`RollBack` chỉ gọi được khi mọi transaction con đã kết thúc | XML doc |
| `Document.Close` | Ném lỗi "nếu có transaction, sub-transaction hay **transaction group do mã API mở mà chưa đóng**" | XML doc (gián tiếp cho thấy nhóm bỏ ngỏ là trạng thái hợp lệ, nhưng chặn đóng file) |
| Sự kiện `ControlledApplication.DocumentChanged` | Chỉ đọc; bắn khi transaction được **commit, undo hoặc redo**. `DocumentChangedEventArgs`: `Operation` (enum `UndoOperation`: `TransactionCommitted`, `TransactionRolledBack`, `TransactionGroupRolledBack`, `TransactionUndone`, `TransactionRedone`), `GetTransactionNames()`, `GetAddedElementIds()`, `GetDeletedElementIds()`, `GetModifiedElementIds()`, `GetDocument()` | metadata + XML doc |
| Sự kiện khác dùng được | `DocumentClosing/Closed`, `DocumentSynchronizedWithCentral`, `DocumentReloadedLatest`, `UIApplication.ViewActivated`, `Idling`, `DialogBoxShowing` | metadata |
| `ExternalEvent.Raise` | Chạy khi không có lệnh hay chế độ sửa nào đang hoạt động (cùng luật gọi lệnh ngoài) | XML doc |
| Khác biệt giữa bốn đời cho mọi thứ trên | **Không có** về chữ ký: `TransactionGroup`, `Transaction`, `SubTransaction`, `UndoOperation`, `TransactionStatus`, `DocumentChangedEventArgs`, `Document`, `ControlledApplication` giống từng ký tự ở bốn đời; `UIApplication` chỉ khác 2027 có thêm `MacroUpdated`, `RegisterContextMenu` (không liên quan); enum `PostableCommand` thêm lệnh mới theo đời nhưng `Undo` và `Redo` có đủ cả bốn | so metadata |

**Chưa xác minh được ở đây (không có Revit):** hành vi thật. Cụ thể: (a) `PostCommand(Undo)` gọi từ trong `ExternalEvent` có chạy đúng một
bước không; (b) số mục trên ngăn xếp hoàn tác sau `Assimilate` và sau `StairsEditScope`; (c) có bắn thêm sự kiện nào khi `Assimilate`;
(d) ngăn xếp có bị xoá khi đồng bộ trung tâm / tải lại bản mới nhất không; (e) ngăn xếp có chung giữa các file đang mở không.

### 2.2 Add-in hiện có sẵn gì (đã đọc mã)

- Mọi lệnh ghi là một `Transaction` tên `AIchatREVIT: <lệnh>` qua `RevitTransactions.cs` (cầu thang: `StairsEditScope`, transaction trong
  mang tên không tiền tố). `ToolContext.Write` cho phép đúng một lần ghi mỗi lệnh (một lệnh = một bước Ctrl+Z).
- Lệnh MCP chạy qua `MainThreadDispatcher` và một `ExternalEvent` (`McpHost.DispatcherEventHandler`); mỗi lệnh là một lần `Execute`.
- `PromptHost.OnDocumentChanged` đã nghe `DocumentChanged`, đọc `Operation` và `GetTransactionNames()`, và `PromptModelTracker` cộng /
  trừ số bước có tiền tố `AIchatREVIT: ` (`AddinUndoSteps`). Khung chat nhớ số này lúc bắt đầu lượt (`_turnStartSteps`) và dùng cho câu
  nhắc "bấm Ctrl+Z N lần" của nút "Làm lại câu cuối" (`LastTurnUndoSteps`). Phần này **chưa chạy trên Revit thật** (`docs/ban-giao/nc8.md`).
- Cổng an toàn nhận lượt mới qua `gate.BeginTurn()` ở `SafetyServices.Guard`; chế độ Xem trước chặn mọi lệnh ghi.

### 2.3 Bốn cách

#### Cách 1. Bọc cả lượt chat trong một `TransactionGroup` giữ mở qua nhiều lệnh MCP

Mở nhóm ở lệnh ghi đầu tiên của lượt, giữ qua các `ExternalEvent` sau, đóng khi hết lượt: `Assimilate` (cả lượt một bước Ctrl+Z) hoặc
`RollBack` (hoàn tác).
- **Chắc hay không:** chưa xác minh là giữ nhóm mở qua nhiều `ExternalEvent` được (tài liệu không nói; chỉ có dấu hiệu gián tiếp ở
  `Document.Close`). Nếu Revit tự rollback nhóm khi trả quyền, cả lượt mất.
- **Hỏng yêu cầu của cậu:** `RollBack` không làm lại được, nên không có "Hủy hoàn tác" thật. Muốn có thì phải `Assimilate` rồi dùng Undo / Redo
  (tức là cách 3 cộng thêm phức tạp).
- **Rủi ro làm hỏng mô hình:** cao. Trong lúc nhóm mở, mọi thao tác tay của cậu (kể cả transaction của add-in khác) rơi vào nhóm, `RollBack` sẽ
  xoá luôn việc của cậu; cậu không đóng được file (`Document.Close` ném lỗi); Dừng giữa chừng, Revit đóng, lỗi xảy ra đều phải dọn nhóm trên
  luồng chính đúng lúc; hai lượt chồng nhau; `TransactionGroup` không bắt được lỗi giữa chừng của người dùng đang ở chế độ sửa khác.
- **Tương tác an toàn:** cổng và ngưỡng 50 phần tử vẫn chạy được, nhưng hộp hỏi lại hiện giữa lúc nhóm đang mở (mô hình đã đổi một phần nhưng
  chưa chốt); chế độ Xem trước không ảnh hưởng. Nhật ký lệnh giữ nguyên.
- **Công sức:** 5 đến 7 việc (vòng đời nhóm, dọn khi Dừng / đóng / lỗi, test giả).
- **Kết luận:** không dùng. (Dùng một `TransactionGroup` **trong một lệnh** như `run_steps` thì tốt và nằm sẵn trong kế hoạch lệnh vẽ; đó là cách khác.)

#### Cách 2. Đảo ngược bằng thao tác bù (ghi lại phần tử tạo mới rồi xoá, sao lưu giá trị cũ khi sửa)

Ghi lại mọi thay đổi của lượt: id tạo mới (`GetAddedElementIds`), id bị xoá, giá trị cũ của phần tử bị sửa. Hoàn tác = một Transaction mới xoá phần tử tạo mới và
khôi phục giá trị cũ.
- **Chắc hay không:** tạo mới thì xoá bù được (`Document.Delete`, đã có trong mã). Còn lại **không chắc và có giới hạn cứng**:
  - phần tử bị xoá: dựng lại sẽ **khác mã** và mất tham chiếu (cửa trên tường, kích thước, tag, view, sheet); phần tử gắn chủ (host) thì phải dựng lại chủ trước;
  - phần tử bị sửa: chỉ khôi phục được tham số mà add-in đã sao lưu; hình học, mối nối góc, tham số tính toán thì không;
  - phần tử Revit tự sinh (mối nối, kích thước phụ, phòng bị cắt lại) không nằm trong sổ;
  - xoá phần tử vừa tạo có thể kéo theo xoá phần tử khác (xoá tường xoá luôn cửa mà cậu đã thêm tay).
- **Rủi ro:** trung bình đến cao: dễ để lại mô hình "gần giống" nhưng không phải trạng thái cũ, mà người dùng tưởng là đúng.
- **"Hủy hoàn tác":** làm lại phần đã xoá thì mã mới, nên kết quả khác bản đầu. Trừ khi dùng thêm Undo, tức quay về cách 3.
- **Tương tác:** hoàn tác là một ghi mới, phải qua `ToolContext.Write` / cổng / nhật ký (hay một đường riêng cần cổng riêng); cộng vào ngưỡng; hiện Xem trước thì phải chặn.
- **Công sức:** 8 đến 12 việc (sổ thay đổi cho từng nhóm lệnh, khôi phục cho từng kiểu, test lớn). Khác biệt giữa bốn đời: gần như không, nhưng hành vi xoá / dựng lại khác nhau theo loại phần tử.
- **Kết luận:** chỉ dùng như **dự phòng hẹp** (mục 4), không làm cách chính.

#### Cách 3. `PostCommand(Undo / Redo)` kèm sổ bước từ `DocumentChanged` (đề xuất)

- **Hoàn tác:** add-in gửi Undo từng bước (mỗi lần một lệnh, chờ sự kiện `TransactionUndone` rồi mới gửi tiếp). Số bước = số mục của lượt chat trên ngăn
  xếp hoàn tác.
- **Hủy hoàn tác:** gửi Redo đúng số lần đã Undo. Redo trả lại đúng như cũ, kể cả mã phần tử, vì đó là cơ chế của chính Revit (**chưa xác minh trên Revit thật**
  nhưng là hành vi chuẩn của Redo; và Redo bị xoá khi có thay đổi mới, xem 2.5).
- **Biết bước nào là của add-in:** `PostCommand` không phân biệt người dùng với add-in (đúng như ghi chú trong kế hoạch lệnh vẽ, mục 4.2). Cách giải:
  **sổ ngăn xếp** (`UndoLedger`) phản ánh ngăn xếp hoàn tác của Revit từ chuỗi sự kiện `DocumentChanged`:
  - `TransactionCommitted`: thêm một mục (tên Transaction, thuộc lượt chat nào nếu tên có tiền tố `AIchatREVIT: ` và đang có lượt chạy);
  - `TransactionUndone`: bỏ mục trên cùng, đẩy sang ngăn Redo; `TransactionRedone`: ngược lại; `Committed` mới thì xoá ngăn Redo;
  - xoá sổ khi: đóng file, đổi file đang hoạt động, đồng bộ trung tâm, tải lại bản mới nhất, hoặc sổ không khớp (xem dưới).
  Chỉ khi **toàn bộ các mục trên cùng của sổ, từ mục mới nhất, thuộc lượt chat cuối** thì nút Hoàn tác mới bật.
- **Hàng rào an toàn khi sổ sai:** sau mỗi Undo, đọc tên các transaction được báo trong sự kiện `TransactionUndone`. Nếu tên **không** có tiền tố của add-in
  (nghĩa là sổ sai, ta vừa hoàn tác việc của người dùng) thì **gửi Redo ngay một lần** để trả lại, dừng, báo "không hoàn tác được tự động, mời cậu bấm Ctrl+Z N lần".
  Một bước undo thừa luôn đảo lại được bằng Redo (chưa xác minh trên Revit thật, nhưng là hành vi chuẩn).
- **Kiểm chéo độc lập với sổ:** trong lượt, gom `GetAddedElementIds()` của các sự kiện Committed của add-in; sau Undo kiểm `Document.GetElement(id)`
  không còn (trả null) cho các id đó. Sau Redo kiểm ngược lại. Hai điều này dùng đúng API đã xác minh.
- **Chắc hay không:** các **chữ ký** đã xác minh. Chưa xác minh bằng Revit thật: (a) Undo/Redo giả hoạt động từ trong `ExternalEvent`; (b) số mục ngăn xếp sau lệnh gộp
  (`Assimilate`, `StairsEditScope`): nếu `Assimilate` bắn thêm sự kiện hoặc `GetTransactionNames` của mục gộp không như dự đoán thì sổ đếm sai, nhưng hàng rào
  "tên không có tiền tố thì Redo lại" bắt được trường hợp đếm thừa, còn đếm thiếu thì nút Hoàn tác chỉ hoàn tác chưa hết (vẫn kiểm chéo bằng id và báo "còn N bước,
  bấm lại").
- **Giới hạn:**
  - chỉ hoàn tác được **lượt cuối** và chỉ khi chưa có thay đổi nào khác chen vào (cậu yêu cầu đúng như vậy);
  - Undo / Redo của Revit tác động lên file **đang hoạt động**: phải chặn khi file đang hoạt động khác file của lượt (có sẵn `RevitUiCompat.DocumentKey`);
  - `CanPostCommand` phải đúng (không ở chế độ sửa, không có hộp thoại); sai thì báo "Revit đang bận, thử lại";
  - sau Undo, mọi mã phần tử mà Claude nhớ trong cuộc chat (ví dụ "tường id 12345") hết hiệu lực; nên một dòng báo trong khung chat và (đề xuất, mục 9) báo Claude ở lượt kế tiếp.
- **Rủi ro làm hỏng mô hình:** thấp nhờ hàng rào; xấu nhất là hoàn tác nhầm một bước của người dùng, đảo lại được bằng Redo hoặc Ctrl+Z / Ctrl+Y của chính cậu.
- **Tương tác:**
  - cổng an toàn: hoàn tác **không phải lệnh của Claude** nên không qua `ToolContext.Write`, không có tham số cho Claude, không công cụ MCP mới; không cộng vào ngưỡng hỏi lại
    (giảm phần tử chứ không thêm); `SafetyBypassTests` cần khai báo chỗ gọi `PostCommand` (chỉ ở một file mới trong Addin, trong danh sách cho phép, kèm lý do);
  - nhật ký lệnh: một dòng riêng "người dùng hoàn tác / hủy hoàn tác N bước" (kiểu `CommandOutcome` mới ở cuối enum), không ghi dữ liệu mô hình;
  - lịch sử trò chuyện: lưu một tin hệ thống "Đã hoàn tác việc vừa rồi" để mở lại file thấy đúng; không lưu trạng thái nút (mở lại file thì ngăn xếp hoàn tác của Revit đã mất, nút tắt);
  - Dừng: lượt bị Dừng giữa chừng vẫn có các bước đã commit trước đó (lệnh đang chạy được rollback sẵn); nút Hoàn tác tính các bước đã commit, hiện sau khi lượt kết thúc;
  - Xem trước: lượt xem trước không ghi gì nên không có nút (sổ trống);
  - `run_steps` và lệnh gộp làm số bước giảm xuống 1 đến vài bước, rất hợp.
- **Công sức:** khoảng 6 việc (mục 7).
- **Khác biệt bốn đời:** chữ ký giống hệt (mục 2.1). Hành vi thật cần thử ít nhất 2024 (net48) và một trong 2025 / 2026 và 2027 (.NET 8 / 10, chạy Revit khác).

#### Cách 4. Cách khác

| Hướng | Đánh giá |
| --- | --- |
| Nhật ký thay đổi bằng `DocumentChanged` (`GetAdded/Deleted/ModifiedElementIds`) | **Chỉ dùng để kiểm chéo** (cách 3), không đủ để khôi phục: sự kiện cho id, không cho giá trị cũ |
| `IUpdater` (khung cập nhật) | Chạy sau khi phần tử đổi, không cho giá trị trước; thêm phức tạp; bỏ |
| Lưu bản sao file trước việc (`SaveAs` / chép file) | `Save` / `SaveAs` đổi đường dẫn hay trạng thái file của người dùng, chép file trên đĩa thì mất phần chưa lưu, nạp lại thì mất khung nhìn đang mở: **không dùng** |
| `SubTransaction`, `EditScope` | Chỉ sống trong một Transaction đang mở, không giữ qua lệnh: không giúp |
| Workset / design option | Không phải công cụ hoàn tác: bỏ |
| Hướng dẫn "Ctrl+Z N lần" (có sẵn ở N8, nút "Làm lại câu cuối") | Không rủi ro, không tự làm: giữ làm **lối thoát** khi nút Hoàn tác bị tắt |

### 2.4 So sánh

| | Cách 1 nhóm giữ mở | Cách 2 thao tác bù | **Cách 3 Undo/Redo + sổ** | Ctrl+Z hướng dẫn (đang có) |
| --- | --- | --- | --- | --- |
| Hoàn tác đúng như trước, kể cả xoá và sửa | có, nhưng không redo | không (xoá, sửa) | **có** | có (người dùng tự bấm) |
| "Hủy hoàn tác" thật | **không** | không đúng mã | **có (Redo)** | có (Ctrl+Y tay) |
| Chắc về API | chưa xác minh | có nhưng cạn | chữ ký có; hành vi cần Revit thật | có |
| Rủi ro mất việc người dùng | cao | trung bình | thấp (hàng rào) | không |
| Số việc | 5-7 | 8-12 | **6** | 0 |

### 2.5 Đề xuất: cách 3, cách dự phòng, màn hình

**Cách chính:** Cách 3.

**Dự phòng 1** (nếu thử tay cho thấy `PostCommand(Undo)` không chạy được từ add-in hoặc sổ không đáng tin): giữ nút nhưng chỉ ở dạng **hướng dẫn** (hiện "Bấm Ctrl+Z N lần", N lấy từ
sổ; nút "Đã xong" tắt thẻ). Không cần Redo vì cậu tự Ctrl+Y.
**Dự phòng 2** (chỉ nếu cậu muốn chắc ăn riêng cho lượt chỉ tạo mới): hoàn tác bằng xoá bù các phần tử vừa tạo (cách 2 thu hẹp), điều kiện: lượt chỉ có lệnh `create_*` và `GetDeletedElementIds`,
`GetModifiedElementIds` rỗng. Không làm ở bước đầu.

**Máy trạng thái của nút và thẻ xác nhận**

```
        lượt xong, sổ sạch
Sẵn sàng ────────────────► [Hoàn tác] bật
   ▲  bấm Hoàn tác
   │      │  undo từng bước, thanh "Đang hoàn tác N/M"
   │      ▼
   │   Đã hoàn tác ─► thẻ: "Đã đưa mô hình về trước việc này. [Đồng ý] [Hủy hoàn tác]"
   │      │ Hủy hoàn tác          │ Đồng ý
   │      │ redo đủ số bước       ▼
   └──────┘                   Đã chốt: nút Hoàn tác TẮT (hiện "Đã hoàn tác")
```

- **Hộp xác nhận** (thẻ trong khung chat, cùng kiểu thẻ "Xem trước", chữ tiếng Việt trong `ChatTexts`): "Đã hoàn tác việc vừa rồi (N bước). Mô hình đang như trước khi làm việc đó." Hai nút: **Đồng ý** (giữ), **Hủy hoàn tác** (trả lại kết quả).
- **Khi nào nút Hoàn tác bị tắt** (kèm dòng giải thích khi di chuột):
  - lượt đang chạy; lượt chưa ghi gì (hỏi đáp, Xem trước); lượt không có mục nào trên cùng sổ;
  - cậu đã sửa mô hình sau lượt đó (có mục không thuộc add-in trên cùng sổ): "Cậu đã sửa mô hình sau việc này, hoàn tác tự động sẽ lấy mất việc của cậu. Dùng Ctrl+Z trong Revit.";
  - đổi sang file khác, đóng / mở lại file, đồng bộ trung tâm, tải lại bản mới nhất (sổ mất);
  - Revit đang bận hay đang ở chế độ sửa (`CanPostCommand` sai): tắt tạm, tự bật lại khi rảnh;
  - đã bấm Đồng ý cho lượt đó.
- **Cậu tự sửa mô hình giữa lúc thẻ xác nhận đang mở:** Revit xoá ngăn Redo khi có thay đổi mới, nên nút **Hủy hoàn tác** tắt, thẻ đổi thành "Cậu vừa sửa mô hình nên không trả lại kết quả cũ được. Bấm Đồng ý." Chỉ còn Đồng ý.
- **Có lượt chat mới trong lúc thẻ mở:** gửi tin mới sẽ commit transaction mới ⇒ xoá Redo. Đề xuất: **khoá ô nhập** cho tới khi cậu chọn một trong hai nút (đơn giản, không mất dữ liệu); xem câu hỏi 3 ở mục 9.
- **Bấm Hủy hoàn tác:** Redo đủ số bước đã Undo, kiểm chéo bằng id (phần tử về lại), nút Hoàn tác bật lại như cũ (cho phép hoàn tác tiếp). Nếu một bước Redo không thành: báo "Chỉ trả lại được k/N bước", mô hình đang ở giữa, hướng dẫn Ctrl+Y.
- **Dừng giữa lúc đang hoàn tác:** dừng ở giữa là trạng thái dở dang; đề xuất **không cho Dừng**: hoàn tác phải chạy hết (tối đa ~30 bước, vài giây); nếu bước nào kẹt quá hạn thì bỏ, báo rõ.
- **Số bước, thời gian:** tối đa số bước cho một lần hoàn tác tự động và thời gian chờ mỗi bước là **con số khách thấy**, xem mục 9.

### 2.6 Công sức (cách 3, khoảng 6 việc)

1. `UndoLedger` thuần C# trong `Chat.Core` (không dính Revit): sổ ngăn xếp, ngăn Redo, quy tắc bật / tắt, test bằng chuỗi sự kiện giả (kể cả chen việc của người dùng, đóng file, redo).
2. `UndoHost` trong Addin: cấp tin cho sổ từ `DocumentChanged` (thay phần đếm của `PromptHost` hay dùng chung), đặt lại sổ khi đóng / đồng bộ / tải lại / đổi view; gửi `PostCommand(Undo/Redo)` qua cùng hàng đợi `ExternalEvent`, chờ sự kiện, hàng rào "tên không có tiền tố thì Redo lại", kiểm chéo id; chỉ nơi này gọi `PostCommand`.
3. Máy trạng thái trong `ChatViewModel` (file riêng `ChatViewModel.HoanTac.cs`) và thẻ xác nhận `Views/UndoCard.xaml` (+ ảnh chụp giao diện), chữ ở `ChatTexts.HoanTac.cs`.
4. Nối với lượt chat: đánh dấu mốc lượt (cùng chỗ `BeginTurn`), khoá ô nhập khi thẻ mở, ghi nhật ký lệnh + tin lịch sử.
5. Test tĩnh / an toàn: `PostCommand` chỉ ở file cho phép; không đường nào cho Claude gọi hoàn tác; nút không có ở lượt Xem trước. Revit giả (`FakeRevit`) thêm ngăn xếp Undo / Redo để test đường thật qua khung chat.
6. Checklist thử tay `docs/checklist-lv1-hoan-tac.md` (mục 8), cập nhật `build.ps1`, `README.md`, `CLAUDE.md`.

Kế hoạch lệnh vẽ ghi "UX-4 nút Hoàn tác cả lượt chỉ hướng dẫn Ctrl+Z N lần, không tự hoàn tác". Yêu cầu mới của cậu thay chỗ đó; `run_steps` (đợt 1) vẫn làm cho
số bước ít đi.

---

## 8. Đề cương thử tay trên Revit thật (ngắn, cho chủ dự án; làm 2024 và một trong 2025, 2026, 2027)

Chuẩn bị: file mới từ mẫu mặc định, có hai tầng. Làm bằng bản thử có nút Hoàn tác (sau khi làm).

1. Gõ "vẽ 4 tường quanh một phòng 5x4m". Nhìn trong Revit: nút Undo của Revit hiện tên "AIchatREVIT: ..." mấy mục? Ghi lại số này (kiểm sổ).
2. Bấm **Hoàn tác** trong khung chat. Phải thấy: tường biến mất, hiện thẻ có hai nút. Nút Undo của Revit giờ không còn mục "AIchatREVIT".
3. Bấm **Hủy hoàn tác**. Phải thấy: 4 tường quay lại đúng chỗ, đúng tên mã khi chọn (bấm vào tường, xem Element ID cùng số với lúc đầu). Nút Hoàn tác bật lại.
4. Bấm Hoàn tác, rồi **Đồng ý**: tường vẫn mất, nút Hoàn tác tắt, không bấm lại được.
5. Việc nhiều bước: gõ việc khiến Claude gọi vài lệnh (tường, sàn, cửa). Số mục AIchatREVIT trên Undo của Revit là N. Bấm Hoàn tác: mọi thứ biến mất hết, đúng N bước (thanh tiến độ).
6. Tự sửa tay một tường (kéo một đầu) sau việc của Claude. Nút Hoàn tác phải **tắt** kèm lý do. Ctrl+Z của Revit vẫn hoàn tác đúng việc của cậu.
7. Mở thẻ xác nhận (sau Hoàn tác), rồi tự vẽ một tường tay. Nút Hủy hoàn tác phải tắt, chỉ còn Đồng ý.
8. Việc có cầu thang (`create_stairs`) và việc gộp (`run_steps` khi có): bấm Hoàn tác, mọi thứ biến mất, ghi số mục Undo của Revit mỗi việc.
9. Đổi sang file khác (mở hai file) giữa lúc có nút Hoàn tác: nút phải tắt. Quay lại file cũ: vẫn tắt hoặc đúng lý do (không được undo nhầm file kia).
10. Bấm Dừng giữa việc dài, rồi Hoàn tác: các phần đã làm biến mất, phần đang làm dở không để lại gì.
11. Đóng và mở lại file: nút không còn (ngăn xếp Revit đã mất).
12. (Nếu có file làm việc nhóm) đồng bộ trung tâm rồi nhìn nút Hoàn tác: ghi nhận tắt hay còn; Ctrl+Z của Revit còn hay mất mục.

Ghi lại cho mỗi bước: đời Revit, "đạt / không", số mục Undo thấy được ở bước 1, 5, 8.

---

## 9. Điểm cần chủ dự án chốt (đề xuất kèm lý do)

1. **Việc có nhiều bước:** bấm Hoàn tác một lần thì tự hoàn tác hết các bước của việc đó (đề xuất, đúng ý "việc vừa làm xong"). Phương án khác là từng bước. Chọn: một lần, hết.
2. **Cậu đã tự sửa Revit sau việc của Claude:** đề xuất **tắt nút** và hướng dẫn Ctrl+Z (an toàn nhất, không mất việc của cậu). Phương án khác (hoàn tác riêng phần của Claude trong khi cậu đã chen việc) không làm được bằng Undo của Revit.
3. **Gõ tin mới khi thẻ "Đồng ý / Hủy hoàn tác" đang mở:** đề xuất **khoá ô nhập** tới khi cậu chọn. Phương án khác: gửi tin coi như "Đồng ý" ngầm.
4. **Báo cho Claude biết đã hoàn tác:** đề xuất ở lượt kế tiếp, khung chat thêm một câu mở đầu vào lời gửi Claude ("Người dùng vừa hoàn tác việc trước; các mã phần tử cũ không còn đúng"), vì Claude có thể còn nhớ mã cũ. Câu này do add-in tự viết, không lấy từ máy chủ. Hay chỉ hiện trong khung chat? Đề xuất: có gửi.
5. **Hai con số khách thấy** (cần cậu duyệt theo quy tắc "Con số"): thời gian chờ Revit hoàn tác mỗi bước **20 giây** (quá thì báo "Revit đang bận", dừng, hướng dẫn Ctrl+Z); số bước tối đa mỗi lần hoàn tác tự động **60** (lớn hơn thì không bật nút, chỉ hướng dẫn; cao hơn trần 40 bước của `run_steps`, vì lượt chat có nhiều lệnh).

Quyết định tự chọn của bước khảo sát (đổi lại được): không đề xuất xoá bù làm cách chính; chưa làm "hoàn tác nhiều lượt cũ" (chỉ lượt cuối, đúng lời cậu).

---

## 10. Cách đã kiểm chữ ký (để lặp lại)

Chương trình nháp dùng `System.Reflection.MetadataLoadContext` đọc `RevitAPI.dll` và `RevitAPIUI.dll` trong `~/.nuget/packages/nice3point.revit.api.revitapi*/<phiên bản>/ref/…` (chỉ đọc metadata, không nạp Revit),
đặt trong thư mục tạm, không đưa vào repo. Đã kiểm: `TransactionGroup` (14 thành viên), `UndoOperation` (5 giá trị), `DocumentChangedEventArgs`, `Document` (không có Undo / Redo / timestamp), `ControlledApplication` và `Application` (sự kiện),
`UIApplication.PostCommand` / `CanPostCommand`, `RevitCommandId.LookupPostableCommandId`, `PostableCommand.Undo` / `Redo`, `ExternalEvent`, `Transaction`, `SubTransaction`. Bốn đời cho cùng kết quả cho các thành viên liên quan.
