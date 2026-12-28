# Bàn giao giai đoạn 4: An toàn và hoàn tác

Nhánh `rvt/gd4-an-toan`, tách từ `4d3d160` (= commit cuối test giai đoạn 3 `76ec088` + gộp quy tắc). Chạy song song với
giai đoạn 5 (`rvt/gd5-skill-ve`, cùng điểm xuất phát). 09/12/2026. **Chưa chạy trên Revit thật**, chưa chạy với Claude
Code thật.

## Tiến độ

Cập nhật sau mỗi mốc (bị ngắt thì agent sau đọc mục này rồi làm tiếp).

- [x] Đọc quy tắc, kế hoạch (giai đoạn 4), bàn giao `gd3.md`, `gd3-test.md`, `gd1-test.md`, `gd2-test.md`; rà mã cổng an toàn,
  hàng đợi, MCP server, khung chat.
- [x] Mốc 1 (mã lõi, commit `4fa85e5`): cổng `SafetyPolicyGate`, kiểm phần tử workshared, lỗi rõ khi Revit ở chế độ sửa,
  nhật ký lệnh, vòng nhận kết nối MCP tự dựng lại / báo dừng, hạn giờ ghi câu trả lời, màn hình lần chạy đầu, chặn gửi tin
  khi chưa đồng ý, thông báo an toàn trong khung chat. Build bốn đời 0 cảnh báo; test cũ 620/620.
- [x] Mốc 2 (test, commit `2bfd8aa`): 72 test mới; cả bộ 692/692 trên net10.0; `AllTestFrameworks=true` biên dịch đủ ba
  nền 0 cảnh báo. Đã đẩy; CI Windows lần chạy `48242307015` trên `2bfd8aa`: **xanh** (success).
- [x] Mốc 3: tài liệu (`docs/checklist-gd4.md`, README, `docs/tong-quan.md`, `CLAUDE.md`), `build.ps1` chép checklist mới.
- [x] Mốc 4: CI Windows trên commit mã cuối `15e2c58` (lần chạy `48243058500`): **xanh**, test 692/692 trên cả ba nền
  (net48, net8.0, net10.0). Không phải sửa theo CI lượt nào.

## Đã làm

### 1. Hộp xác nhận qua một cổng chung

- `src/AIchatREVIT.Tools.Core/SafetyPolicy.cs`: `SafetyPolicyGate` là cổng duy nhất. Xoá (`delete_elements`, lệnh duy nhất
  có cờ destructive) **luôn** hỏi, kể cả một phần tử. Lệnh ghi khác hỏi khi số phần tử **lớn hơn**
  `SafetyLimits.ConfirmAboveElementCount` (50); số âm (không rõ) cũng hỏi. Hộp thoại ném lỗi thì coi như "Không".
- Áp dụng ở `ToolContext.Write` (đường ghi duy nhất của 9 lệnh ghi), không sửa từng lệnh. `ConfirmDestructiveGate` (tên cũ
  của giai đoạn 3) giữ tên nhưng chỉ chuyển sang `SafetyPolicyGate`, để giai đoạn 5 gộp không vỡ; add-in dùng
  `SafetyPolicyGate` trực tiếp (`SafetyServices.Gate`).
- Hộp trong Revit (`src/AIchatREVIT.Addin/RevitConfirmation.cs`): lời văn từ `SafetyTexts.Confirmation`, nút mặc định
  **Không**, lỗi hiện hộp thì trả "Không".
- Cách đếm (ghi trong `WriteIntent.ElementCount`, mỗi lệnh tự đếm từ giai đoạn 3, giai đoạn 4 sửa hai chỗ):
  - lệnh tạo: số phần tử sẽ tạo (số tầng, số đường trục, số đoạn tường, số cột, số cửa, số family, sàn = 1);
  - `set_parameter`: số **phần tử khác nhau** bị sửa (không phải số thông số): 30 phần tử x 2 thông số = 30, không hỏi;
  - `delete_elements`: id yêu cầu + mọi phần tử Revit xoá kèm (`GetDependentElements`), như giai đoạn 3.
- Bị từ chối: Claude nhận câu tiếng Anh rõ (`ToolErrors.DeleteDeclined`, `ManyElementsDeclined`), câu sau có dặn
  "do not split the change into smaller calls to avoid the question".

### 2. Từ chối ghi có lý do

- Tài liệu chỉ đọc, family editor, không có tài liệu: đã có từ giai đoạn 3 (`DocumentProblem`); nay là
  `SafetyRefusalException`, nhật ký ghi "Từ chối ghi".
- Workshared: `WriteIntent` mang danh sách id phần tử đã có mà lệnh sửa / xoá (`set_parameter`: các phần tử; `delete`: cả
  phần tử phụ thuộc; `place_door_window`: các tường nhận cửa). `ToolContext.Write` gọi `IRevitBackend.ElementsProblem`
  **trước** khi hỏi người dùng: phần tử người khác đang giữ (nêu id, tên, tên người giữ) hoặc đã đổi / xoá trên file trung
  tâm (gợi ý Reload Latest) thì từ chối, không hiện hộp hỏi. Lớp Revit: `RevitCompat.OtherOwner` (`WorksharingUtils.GetCheckoutStatus`)
  và `RevitCompat.ChangedInCentral` (`GetModelUpdatesStatus`); tài liệu không workshared thì bỏ qua kiểm. Liệt kê tối đa
  20 phần tử, thừa thì "and N more".
- `Transaction.Start` ném lỗi (đang sửa sketch, nhóm, family tại chỗ…): `RevitTransactions` trả `ToolErrors.EditModeActive`.

### 3. "Revit đang bận" và MCP server

- Rà đủ đường: chờ Revit nhận lệnh quá `BusyTimeout` (60 s, giữ nguyên) → lỗi "Revit đang bận", lệnh bị huỷ hẳn; đã chạy
  mà quá `FinishTimeout` (4 phút) → `OutcomeUnknownException` ("chưa rõ kết quả, đọc lại mô hình"); chạy xong muộn thì
  nhật ký ghi thêm một dòng "Chạy xong muộn" và khung chat báo.
- Khung chat: `SafetyTexts.ChatNotice` báo bằng tiếng Việt cho Busy, Unknown, FinishedLateSuccess (lời văn ở mục "Lời văn
  chờ duyệt"). Đi qua `ChatNoticeHub` (`src/AIchatREVIT.Chat.Core/Safety/GuardedChatBackend.cs`): bọc `IChatBackend`,
  không sửa `ChatViewModel`.
- Vòng nhận kết nối MCP (`McpHttpServer.AcceptLoopAsync`): trước đây lỗi lạ làm vòng dừng im lặng. Nay: lỗi socket lẻ
  (tối đa 10 lần liền) thì nhận tiếp; cổng nghe hỏng thì dựng lại **cùng số cổng** (3 lần thử, cách 1 s, tối đa 20 lần
  dựng lại mỗi phiên); không được thì `Faulted` báo đúng một lần, khung chat hiện "Kết nối giữa Claude và Revit đã dừng…"
  ở đầu mọi lượt sau.
- Hạn giờ ghi câu trả lời (`McpLimits.SendTimeout` 30 s) cho câu 503 và câu trả lời cuối: máy khách không đọc thì đóng,
  không giữ chỗ kết nối mãi.

### 4. Nhật ký lệnh

- `src/AIchatREVIT.Tools.Core/CommandLog.cs`, file `%LocalAppData%\AIchatREVIT\logs\commands.log`. Một dòng mỗi lệnh,
  cột nối bằng " | ": thời điểm (giờ máy, có múi giờ), số tiến trình Revit, tên lệnh, kết quả tiếng Việt, số phần tử
  (hoặc "-"), thời gian chạy, `tham số: …`, chi tiết (câu lỗi). Dòng đầu file là tiêu đề cột.
- Không ghi nội dung chat, câu trả lời của Claude, thông tin đăng nhập, mã Bearer (nhật ký chỉ nhận tên lệnh + tham số
  từ `ToolService`). Tham số và chi tiết qua `SensitiveText.Redact` (mã dài, API key, email, `password=`…) **trước** khi
  cắt, để mã vắt qua chỗ cắt không lộ nửa; rồi cắt ở 2000 / 500 ký tự kèm "… [cắt, dài N ký tự]".
- File quá 1 MiB thì đổi tên thành `commands-yyyyMMdd-HHmmss.log`, giữ tối đa 10 file. Nhiều Revit ghi cùng file
  (`FileShare.ReadWrite|Delete`, có khoá). Mọi lỗi ghi nuốt vào `LastError`, không làm hỏng lệnh.

### 5. Màn hình lần chạy đầu

- `src/AIchatREVIT.Chat.Core/Safety/` (`FirstRunTexts`, `FirstRunState`, `FirstRunViewModel`) và
  `src/AIchatREVIT.Chat/Views/FirstRunPanel.xaml` (chỉ dùng khoá `CR.*` của `RevitTheme`, đổi theo sáng / tối như khung chat).
- Màn hình che cả khung chat (ô nhập và nút Gửi bị tắt). Đồng ý rồi mới gửi được tin: thêm một lớp chặn ở
  `GuardedChatBackend` (gửi khi chưa đồng ý thì báo `FirstRunTexts.MustAcceptFirst`), phòng khi giao diện bị lách.
- Lưu ở `%LocalAppData%\AIchatREVIT\settings\first-run.json` (theo người dùng Windows), dạng
  `{"accepted":{"du-lieu-va-an-toan":{"version":1,"at":"…"}}}`; ghi file tạm rồi thay; file hỏng thì coi như chưa đồng ý.
  Không lưu được thì vẫn dùng được trong phiên, báo `SaveFailed`, lần sau hỏi lại.
- Có số phiên bản lời văn (`FirstRunTexts.PrivacyVersion` = 1): tăng số này thì mọi người được hỏi lại.
- Dạng danh sách bước (`FirstRunStep`, không sealed): `SafetyServices.FirstRun` dựng danh sách; phần quản lý thiết bị thêm
  bước kích hoạt vào đó. Có dòng "Bước i/n" khi nhiều hơn một bước.

### 6. Hoàn tác

- Không đổi cách mở Transaction: mỗi lệnh ghi vẫn đúng một `Transaction` tên `AIchatREVIT: <lệnh>` (chỉ
  `RevitTransactions.cs`). Bị từ chối ở bước kiểm phần tử hay ở cổng thì ném trước khi mở Transaction: không có bước hoàn
  tác rỗng.
- Revit giả có ngăn xếp hoàn tác (`FakeRevit.Undo`, `UndoSteps`, `Fingerprint`) để test Ctrl+Z.

### 7. Không nới được bằng lời

- `tests/AIchatREVIT.Tests/Tools/SafetyBypassTests.cs`: tập lệnh ghi trong `ToolCatalog` phải trùng tập mẫu
  `WriteToolSamples` (lệnh ghi thêm sau này thiếu mẫu thì đỏ); cổng luôn từ chối thì mọi lệnh ghi đều bị chặn, mô hình
  không đổi; mỗi lệnh ghi hỏi cổng đúng một lần rồi mới có đúng một Transaction; lệnh đọc không chạm cổng; chỉ
  `delete_elements` destructive, chỉ nó gọi `writer.Delete`, chỉ `RevitWriter` gọi `Document.Delete`; không schema nào có
  tham số kiểu confirm / force / skip / bypass…, mọi schema `additionalProperties: false` (gửi thêm `"confirmed": true` thì
  lỗi tham số); chữ thuyết phục trong tham số không bỏ được câu hỏi; `SafetyPolicyGate` không có thuộc tính / trường đặt
  được, chỉ một hàm tạo nhận `IUserConfirmation`, chỉ một hàm `Review`; thứ tự `ElementsProblem` → `Gate.Review` →
  `RunWrite`; chỉ `SafetyServices` dựng cổng, `McpHost` truyền đúng cổng đó; `WorksharingUtils` chỉ ở `RevitCompat`.

## Đã kiểm thế nào

Máy Linux (cloud), .NET SDK theo `global.json`. 09/12/2026.

| Kiểm | Kết quả |
| --- | --- |
| `dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024 / 2025 / 2026 / 2027` | Đạt cả bốn, 0 lỗi, 0 cảnh báo |
| `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0) | 692/692 (620 cũ + 72 mới) |
| `dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true` | Biên dịch đủ net48, net8.0, net10.0, 0 cảnh báo |
| `StaticRulesTests`, `UiHygieneTests`, `ProjectNameTests`, `BuildLayoutTests` | Xanh (trong cả bộ) |
| `build.ps1` qua bộ phân tích cú pháp PowerShell (`pwsh`, `Parser.ParseFile`) | 0 lỗi |
| CI Windows | `48242307015` trên `2bfd8aa`: xanh; `48243058500` trên `15e2c58` (commit mã cuối): xanh, 692/692 mỗi nền |

Test mới:

- `Tools/SafetyPolicyTests.cs` (26): ngưỡng 50 (49, 50, 51), xoá luôn hỏi, hộp thoại ném lỗi = Không, tên cổng cũ; xoá hết
  tường → Không thì mô hình không đổi, không Transaction; → Có thì một bước, Ctrl+Z khôi phục; Ctrl+Z sau từng lệnh vẽ;
  vẽ quá ngưỡng hỏi / Có / Không; `set_parameter` đếm phần tử khác nhau; workshared: người khác giữ (nêu tên), phụ thuộc
  bị giữ, tường nhận cửa bị giữ, đổi trên file trung tâm, danh sách dài bị cắt, lệnh chỉ tạo không kiểm; mọi lệnh ghi bị
  từ chối có lý do khi tài liệu chỉ đọc / family editor / không có tài liệu; lời văn hộp xác nhận.
- `Tools/CommandLogTests.cs` (11): định dạng dòng, nhãn kết quả, che chữ nhạy cảm trước khi cắt, xoay file theo cỡ và
  số file, nhiều luồng ghi cùng lúc không lẫn dòng, ghi lỗi không làm hỏng lệnh, kết quả bận / chưa rõ / chạy xong muộn.
- `Chat/FirstRunTests.cs` (19): chưa đồng ý thì không gửi được, đồng ý được nhớ, phiên bản mới hỏi lại, file hỏng, không
  lưu được, nhiều bước, thông báo trong khung chat, lời văn có đường dẫn nhật ký và ngưỡng.
- `Mcp/McpServerRecoveryTests.cs` (4): cổng nghe hỏng → dựng lại cùng cổng, yêu cầu vẫn qua; không dựng lại được →
  `Faulted` đúng một lần, bên nghe ném lỗi không làm hỏng; dừng bình thường không báo lỗi; máy khách không đọc câu trả lời
  lớn thì mất kết nối sau hạn giờ ghi, chỗ kết nối được nhả.
- `Tools/SafetyBypassTests.cs` (12): mục 7 ở trên.
- Sửa test cũ: `AdversarialToolTests` và `DispatcherTests` nay đòi đúng `OutcomeUnknownException` (chặt hơn);
  `BuildLayoutTests.BuildScript_CopiesCurrentChecklist` so với checklist số lớn nhất trong `docs/` thay vì viết cứng `gd3`.

Test chập chờn: `EarlyRefusal_IsStillReadable…` (MCP, có từ giai đoạn 3) trượt một lần khi chạy cả bộ lúc máy đang build
song song với giai đoạn 5; chạy riêng 3 lần đều qua; các lượt chạy cả bộ sau đều qua. Không nới hạn giờ.

## Con số chờ chủ dự án duyệt

Tất cả ở khối `SafetyLimits` cuối `src/AIchatREVIT.Tools.Core/ToolLimits.cs` (trừ dòng có ghi chỗ khác).

| Số | Giá trị đề xuất | Khách thấy gì | Vì sao |
| --- | --- | --- | --- |
| Ngưỡng hỏi lại (`ConfirmAboveElementCount`) | 50 phần tử (hỏi khi **hơn** 50) | Hộp "Claude muốn thay đổi N phần tử cùng lúc…" | Số của kế hoạch; một lưới 5 x 4 trục, một tầng tường thường dưới 50 nên không bị hỏi vặt |
| Chờ "Revit đang bận" (`ToolLimits.BusyTimeout`) | 60 giây (giữ từ giai đoạn 3) | Thông báo "Revit đang bận…" trong khung chat | Số của kế hoạch |
| Cỡ một file nhật ký (`LogMaxFileBytes`) | 1 MiB | Thư mục `logs` | Khoảng 3.000–5.000 lệnh; mở bằng Notepad vẫn nhanh |
| Số file nhật ký giữ lại (`LogMaxFiles`) | 10 | Thư mục `logs` tối đa khoảng 10 MB | Đủ vài tháng dùng, không đầy ổ |
| Độ dài tham số trong một dòng nhật ký (`LogMaxArgumentChars`) | 2000 ký tự | Dòng dài bị cắt kèm "[cắt, dài N ký tự]" | Đủ cho một lệnh vẽ vài chục phần tử |
| Độ dài chi tiết / câu lỗi (`LogMaxMessageChars`) | 500 ký tự | Như trên | Câu lỗi dài nhất của lệnh thường dưới 500 |

Số kỹ thuật (khách không thấy, không phải duyệt): `McpLimits.SendTimeout` 30 s; dựng lại cổng nghe 3 lần thử, cách 1 s,
tối đa 20 lần mỗi phiên; 10 lỗi socket liền mới coi là hỏng; `ChatNoticeHub.MaxPending` 5 thông báo chờ lượt sau; hộp xác
nhận tối đa 12 dòng chi tiết; danh sách phần tử bị giữ tối đa 20 dòng trong câu gửi Claude.

## Quyết định tự chọn

1. **Đếm `set_parameter` theo phần tử khác nhau**, không theo số thông số: người dùng nghĩ theo phần tử ("sửa 30 cửa").
2. **Xoá đếm cả phần tử phụ thuộc** (giữ từ giai đoạn 3) và kiểm quyền workshared cả phần tử phụ thuộc.
3. **Ngưỡng tính theo từng lần gọi lệnh.** Claude về kỹ thuật vẫn chia nhỏ được (2 lần x 30); không chặn bằng mã vì khó
   phân biệt với yêu cầu thật nhiều bước. Câu từ chối gửi Claude dặn không chia nhỏ; checklist bước 5 nhờ chủ dự án xem
   Claude có làm vậy không. Đổi lại được: thêm đếm cộng dồn trong một lượt chat nếu cần.
4. **Kiểm workshared trước khi hỏi**: không hỏi người dùng một việc chắc chắn không làm được.
5. **`ConfirmDestructiveGate` giữ tên** (giai đoạn 5 có thể đang dùng) nhưng áp đủ chính sách mới.
6. **Màn hình lần chạy đầu che cả khung chat**, có thêm lớp chặn ở backend; không có nút "Không đồng ý" (đóng khung chat là
   đủ, lần sau hỏi lại).
7. **File cài đặt ở `%LocalAppData%\AIchatREVIT\settings\first-run.json`**, cạnh thư mục làm việc của Claude Code đã có,
   theo người dùng Windows, không cần quyền admin.
8. **Không có nút mở thư mục nhật ký** trong khung chat ở giai đoạn này (tránh sửa `ChatTexts.cs` / giao diện chung khi
   giai đoạn 5 đang chạy); đường dẫn hiện ở màn hình lần chạy đầu và trong checklist.
9. **Nhật ký dùng giờ máy kèm múi giờ** và một file chung cho mọi Revit đang mở (cột số tiến trình để phân biệt).
10. **Thông báo trong khung chat chỉ cho Busy, Unknown, chạy xong muộn thành công và MCP dừng**; từ chối / lỗi khác Claude
    tự kể lại trong câu trả lời, không báo trùng.
11. **Cổng nghe MCP dựng lại cùng số cổng** để file cấu hình MCP Claude Code đang giữ vẫn đúng; không được thì báo, không
    đổi cổng.

## Lời văn chờ duyệt

Lời văn ở `src/AIchatREVIT.Chat.Core/Safety/FirstRunTexts.cs` và `src/AIchatREVIT.Tools.Core/SafetyTexts.cs`. Đổi lời
màn hình lần chạy đầu thì tăng `PrivacyVersion`.

**Màn hình lần chạy đầu** (bản 1):

- Tiêu đề: "Chào mừng bạn đến với AIchatREVIT"
- Dòng phụ: "Trước khi bắt đầu, xin đọc mấy điều sau"
- Đoạn 1: "AIchatREVIT dùng Claude Code đã cài và đăng nhập trên máy này để trả lời bạn và thao tác mô hình Revit theo lời
  bạn gõ."
- Đoạn 2: "Nội dung bạn gõ trong khung chat, và thông tin mô hình mà Claude đọc được qua các lệnh của AIchatREVIT (tên
  tầng, loại tường, phần tử đang chọn, kích thước…), được gửi tới Anthropic (công ty làm ra Claude) qua Claude Code để
  xử lý. Đừng gõ mật khẩu hay thông tin bí mật vào khung chat."
- Đoạn 3: "AIchatREVIT không giữ tài khoản, mật khẩu hay mã đăng nhập Claude của bạn: đăng nhập và đăng xuất đều do chính
  Claude Code làm."
- Đoạn 4: "Mỗi lệnh Claude chạy trong Revit được ghi vào nhật ký trên máy này, trong thư mục: `<đường dẫn logs>` Nhật ký
  ghi thời điểm, tên lệnh, tham số và kết quả; không ghi nội dung chat hay thông tin đăng nhập."
- Đoạn 5: "Mỗi lần Claude thay đổi mô hình là đúng một bước hoàn tác: bấm Ctrl+Z là mô hình quay lại như trước lệnh đó."
- Đoạn 6: "Trước khi xoá, và trước khi một lệnh thay đổi nhiều hơn 50 phần tử cùng lúc, Revit hiện hộp hỏi lại. Bạn chọn
  Không thì mô hình không đổi."
- Nút: "Tôi đã hiểu và đồng ý" (gợi ý khi rê chuột: "Đồng ý để bắt đầu dùng khung chat. Lựa chọn được nhớ cho tài khoản
  Windows này.")
- Dòng cuối: "Chưa đồng ý thì chưa gửi được tin nhắn. Bạn có thể ẩn khung chat và quay lại lúc khác."
- Gửi khi chưa đồng ý: "Bạn cần đọc và bấm "Tôi đã hiểu và đồng ý" ở màn hình chào mừng trước khi gửi tin nhắn đầu tiên."
- Không lưu được: "Không lưu được lựa chọn của bạn vào máy (thư mục cài đặt của AIchatREVIT không ghi được). Lần mở Revit
  sau sẽ hỏi lại."

**Hộp xác nhận xoá** (tiêu đề "AIchatREVIT"): dòng lớn "Claude muốn xoá N phần tử khỏi mô hình." (hoặc "Claude muốn xoá N
phần tử; Revit sẽ xoá theo M phần tử phụ thuộc (tổng T)."); danh sách theo loại; "Các phần tử phụ thuộc (vd cửa nằm trên
tường bị xoá) cũng bị xoá theo. Xoá xong vẫn hoàn tác được bằng Ctrl+Z." / "Bạn có đồng ý xoá không?". Nút mặc định Không.

**Hộp xác nhận quá ngưỡng**: dòng lớn "Claude muốn thay đổi N phần tử cùng lúc (lệnh "<tên tiếng Việt>")."; tóm tắt của
lệnh; "Lệnh này thay đổi nhiều hơn 50 phần tử nên AIchatREVIT hỏi lại trước khi làm. Cả lệnh là một bước hoàn tác: làm
xong vẫn quay lại được bằng Ctrl+Z." / "Bạn có đồng ý cho Claude làm không?". Chi tiết quá 12 dòng thì "… và N dòng nữa".

**Thông báo trong khung chat**:

- Bận: "Revit đang bận nên chưa làm lệnh "<tên>": có thể đang mở một hộp thoại, đang ở giữa một lệnh khác hoặc hộp xác
  nhận của AIchatREVIT đang chờ. Mô hình không đổi. Hãy đóng hộp thoại hoặc bấm Esc để thoát lệnh đang làm, rồi nhờ Claude
  thử lại."
- Chưa rõ kết quả: "Lệnh "<tên>" chạy quá lâu (có thể hộp xác nhận trong Revit vẫn đang chờ bạn), nên chưa rõ kết quả.
  Claude sẽ đọc lại mô hình trước khi làm tiếp. Nếu hộp xác nhận còn mở, bạn vẫn chọn Có / Không như bình thường."
- Chạy xong muộn: "Lệnh "<tên>" vừa chạy xong trong Revit (sau khi Claude đã thôi chờ). Nếu không muốn giữ thay đổi, bấm
  Ctrl+Z."
- MCP dừng: "Kết nối giữa Claude và Revit đã dừng, nên Claude chưa thao tác được mô hình. Hãy lưu bài, đóng và mở lại
  Revit. Nếu vẫn bị, gửi thư mục nhật ký cho người hỗ trợ."

**Nhãn kết quả trong nhật ký**: Thành công; Lỗi; Người dùng từ chối; Từ chối ghi; Revit đang bận; Đã huỷ trước khi chạy;
Chưa rõ kết quả; Chạy xong muộn (thành công); Chạy xong muộn (lỗi, không đổi gì).

## Chưa kiểm được

- **Chưa chạy trên Revit thật** (máy cloud Linux): hộp `TaskDialog` thật, nút mặc định Không, `WorksharingUtils` trên mô
  hình workshared thật, `Transaction.Start` ở chế độ sửa, màn hình lần chạy đầu trong dockable pane (sáng / tối), đường
  dẫn `%LocalAppData%` thật. Checklist: `docs/checklist-gd4.md`.
- Chưa chạy với Claude Code thật: Claude có tôn trọng câu "không chia nhỏ để né câu hỏi" không.
- Giao diện WPF chỉ kiểm biên dịch (Linux không chạy WPF); view model chạy test thật.
- Đường cổng nghe hỏng thật trên Windows (test dùng móc `BreakListenerForTest`).

## File dùng chung đã chạm

Giai đoạn 5 chạy song song; khi gộp, xem các file này:

- `src/AIchatREVIT.Addin/McpHost.cs`: 2 dòng (tạo `ToolService` với `SafetyServices.Gate` và `log:`, gắn `Faulted`).
- `src/AIchatREVIT.Addin/ChatPaneHost.cs`: 3 chỗ (`SafetyServices.Guard(...)`, `FirstRunPanel.Attach`, Dispose, `using`).
- `src/AIchatREVIT.Tools.Core/`: `ToolService.cs` (hàm tạo thêm `log`, phân loại kết quả, nhật ký), `Safety.cs`
  (`WriteIntent.ElementIds`, `SafetyDecision.Declined`, `ConfirmDestructiveGate` chuyển sang chính sách mới),
  `ToolContext.cs` (`Write`, `LastIntent`), `Backend.cs` (`ElementsProblem`), `ToolErrors.cs` (thêm câu, thêm
  `OutcomeUnknownException`), `MainThreadDispatcher.cs` (2 chỗ ném `OutcomeUnknownException`), `EditTools.cs`,
  `PlaceTools.cs` (truyền `elementIds`), `ToolLimits.cs` (khối `SafetyLimits` ở cuối).
- `src/AIchatREVIT.Tools/`: `RevitBackend.cs`, `RevitCompat.cs`, `RevitTransactions.cs`.
- `src/AIchatREVIT.Mcp/`: `McpHttpServer.cs`, `McpLimits.cs`.
- Test: `ToolHarness.cs` (thêm `Log`), `FakeRevit.cs` (workshared, hoàn tác, `Fingerprint`), `AdversarialToolTests.cs`,
  `DispatcherTests.cs` (1 dòng mỗi file), `BuildLayoutTests.cs` (checklist mới nhất).
- `build.ps1` (chép `checklist-gd4.md`), `README.md`, `docs/tong-quan.md` (dòng giai đoạn 4), `CLAUDE.md` (một gạch đầu
  dòng trong "Build và test", một dòng cuối khối "Cấu trúc").
- Không chạm: `ToolNames.cs`, `ChatTexts.cs`, `RevitTheme.cs`, `ChatViewModel`, `.github/workflows/`.

Gộp với giai đoạn 5: lệnh ghi mới (nếu có) phải thêm mẫu vào `WriteToolSamples` và truyền `elementIds` khi sửa phần tử
đã có; `StaticRulesTests.RevitTransactions_RunOnlyFromBackendRunWrite…` đếm 9 lần gọi `context.Write(`, cập nhật số nếu
thêm lệnh ghi.

## Ghi chú cho bước test

- Nên thử phá: gửi `set_parameter` 51 phần tử khác nhau; xoá một tầng có nhiều phụ thuộc; workshared với tên người giữ
  rỗng; nhật ký khi thư mục `logs` là file, khi hai tiến trình xoay file cùng lúc; `first-run.json` hỏng / phiên bản lớn
  hơn bản hiện tại / không có quyền ghi; MCP: cổng nghe hỏng liên tục quá 20 lần.
- Kiểm `SafetyServices` (add-in) chỉ biên dịch được trên Linux: rà bằng mắt việc khởi tạo lười có khoá và việc không ném
  lỗi ra Revit khi `%LocalAppData%` không ghi được.
- Test MCP mới không đo thời gian; nếu CI Windows chập chờn ở `ClientThatNeverReadsTheReply…` (24 MB, bộ đệm socket
  Windows khác Linux) thì xem lại cỡ câu trả lời, không nới hạn giờ.

## Ghi chú cho quản lý thiết bị

- Bước kích hoạt: thêm một `FirstRunStep` (có Id, Version riêng) vào danh sách trong `SafetyServices.FirstRun`; lớp
  `FirstRunStep` không sealed nên bước kích hoạt có thể là lớp con mang trạng thái riêng. `FirstRunState` tự hiện "Bước i/n".
- Máy bị khóa giữa lượt (Đ10): `GuardedChatBackend` là chỗ chặn gửi tin; thêm điều kiện "đã kích hoạt" cạnh điều kiện "đã
  đồng ý", và dùng `ChatNoticeHub.SetCondition` để báo trạng thái ở đầu mỗi lượt.
- Nhật ký lệnh không ghi gì về tài khoản Claude; dữ liệu gửi máy chủ quản lý không lấy từ nhật ký này.
- Lời văn bước dữ liệu và an toàn hiện chưa nói về máy chủ quản lý thiết bị: khi thêm phần đó thì sửa lời và tăng
  `PrivacyVersion`.

## Thời gian

Bắt đầu khoảng 05:51 UTC 09/12/2026 (theo nhật ký phiên). Phần tốn nhất: viết test (cổng, nhật ký, màn hình lần chạy đầu)
và các lượt chạy cả bộ test / build bốn đời. Kết thúc 06:25 UTC (`date -u`), gồm hai lần chờ CI (mỗi lần khoảng 5–8 phút).
Không xem được số token chính xác.
