# Bàn giao: đợt cải thiện UX, bước 3 (nhóm B kiểm tra hệ thống và gói báo lỗi, nhóm C hạn mức, nhóm D tiến độ và Dừng)

Nhánh `rvt/ux-tien-do`, tách từ `rvt/ux-giao-dien` (`87cd740`); `rvt/quy-tac-lam-viec` không có gì mới để gộp. Soạn 10/12/2026.
**Chưa chạy trên Revit thật, chưa thử trên Windows thật** (hộp lưu file, nén .zip trên net48, chạy lệnh dài rồi bấm Dừng). Kết quả CI: xem cuối file.

## Đã làm

### Nhóm B: Kiểm tra hệ thống và gói báo lỗi
- Phần **Kiểm tra hệ thống** trong bảng Cài đặt (`Views/SettingsPanel.xaml`, view model `SettingsViewModel.KiemTra.cs`): hai nút **Kiểm tra hệ
  thống** và **Xuất gói báo lỗi**, danh sách sáu mục, mỗi mục "Đạt" / "Lỗi" kèm một hai câu và (khi lỗi) "Cách sửa" bằng lời thường:
  1. **Claude Code**: tìm thấy, bản nào, chạy được (`claude --version` qua bộ kiểm có sẵn), so với bản tối thiểu / bản đã đối chiếu
     (`ClaudeCodeLimits`); bản quá cũ là Lỗi, bản mới hơn bản đã đối chiếu vẫn Đạt kèm lời nhắc.
  2. **Tài khoản Claude**: đã đăng nhập và gói dùng được; chưa đăng nhập, gói Free, Claude Code chưa chạy được thì Lỗi. Không hiện email.
  3. **Kết nối chương trình trả lời với Revit (MCP)**: máy chủ nội bộ đang nghe, số lệnh (`McpHost.IsListening`, `ToolCount`).
  4. **Đời Revit và bản add-in**: đời đang chạy so với đời bản build; lệch đời là Lỗi.
  5. **Thư mục dữ liệu** `%LocalAppData%\AIchatREVIT\`: thử tạo rồi xoá một file nhỏ.
  6. **Máy chủ quản lý thiết bị**: chưa nối (Đạt, bình thường), nối được, hoặc lần hỏi gần nhất lỗi (không có mạng / máy chủ không trả lời / chưa
     sẵn sàng / dữ liệu sai). Chỉ đọc trạng thái đã có, không hỏi thêm.
  Lõi ở `Chat.Core/Diagnostics/SystemCheck.cs` (nguồn đưa vào qua `ISystemCheckSource`, mỗi mục tự bắt lỗi nên một mục hỏng không làm mất
  các mục sau); phần nối Revit / MCP / Claude ở `Addin/SystemCheckHost.cs`. Chữ ở `ChatTexts.KiemTra.cs`.
- **Xuất gói báo lỗi** (`Diagnostics/SupportBundle.cs`): hộp lưu file của Windows, mặc định Desktop (`Chat/WpfSupportBundleDialog.cs`, theo mẫu
  `WpfSkillDialogs`); tên `AIchatREVIT-bao-loi-yyyyMMdd-HHmmss.zip`. Bốn file trong gói: `doc-toi.txt`, `kiem-tra-he-thong.txt`,
  `phien-ban.txt` (add-in, Claude Code, Revit chạy và Revit bản build, nền .NET, hệ điều hành), `nhat-ky-lenh.txt` (256 KB cuối của
  `logs\commands.log`, bắt đầu ở đầu một dòng). Ghi qua file tạm rồi đổi tên. Dùng `System.IO.Compression`, không thêm thư viện.
  Che trước khi vào gói (`SupportBundleSanitizer`): email và mã đăng nhập (qua `SensitiveText`), thư mục người dùng thành `%USERPROFILE%` (kể cả
  dạng `\\` và `/`), tên tài khoản Windows và tên máy, tên file tài liệu (`.rvt`, `.rfa`, `.dwg`, `.pdf`…), mọi đường dẫn ổ đĩa / mạng còn sót;
  dưới `%USERPROFILE%` chỉ giữ thư mục của add-in và của Revit (`AppData\Local\AIchatREVIT`, `AppData\Roaming\Autodesk\Revit\Addins`). Đường dẫn
  có dấu cách không biết chỗ kết thúc nên che quá tay còn hơn lọt. **Không** có: nội dung chat, lịch sử chat, dữ liệu dự án, email, token.
  Add-in **không tự gửi** gói đi đâu; khung chat chỉ báo "Đã lưu gói báo lỗi: … Hãy gửi file này cho người hỗ trợ". Test tĩnh cấm
  `HttpClient`, `Socket`, `Process.Start`… trong thư mục `Diagnostics`.
- Lưu ý đã ghi cho khách ở đoạn giải thích: nhật ký lệnh chứa **tham số Claude đã dùng** (tên tầng, loại tường, giá trị thông số…), không chứa
  nội dung chat. Nếu chủ dự án muốn gói còn sạch hơn (bỏ hẳn tham số, chỉ giữ tên lệnh và kết quả), đổi ở `SupportBundleBuilder`.

### Nhóm C: hiển thị hạn mức
- `ChatViewModel.TurnSink` cài thêm `IUsageWarningSink` (bước 1b): khi Claude Code báo sắp hết hạn mức (`allowed_warning`), hiện đúng một dòng thông
  báo hệ thống mỗi lượt: "Gói của bạn sắp hết hạn mức sử dụng (đã dùng khoảng N%). Hạn mức làm mới lúc HH:mm dd/MM/yyyy." Phần trăm và giờ chỉ có
  khi Claude Code báo. Không tự đặt ngưỡng nào. Hết hạn mức giữ nguyên `AgentTexts.UsageLimit`. Chữ ở `ChatTexts.UsageWarning`; chữ có sẵn của
  bên trả lời (`UsageWarning.Message`) không dùng nữa trong khung chat (khung chat tự đặt chữ theo mẫu chủ dự án dặn), vẫn giữ trong mô hình dữ liệu.

### Nhóm D: tiến độ và nút Dừng cho lệnh dài
- Hạ tầng (`Tools.Core/ToolProgress.cs`): `IToolProgress` (`Begin(tổng)`, `Checkpoint(đã xong)`), `ToolProgressHub` (một cái cho cả phiên Revit, `AddinServices.ToolProgress`)
  và `ToolCancelledException : ToolException`. `ToolContext.Steps(danh sách, bước)` thay `Select(...).ToList()` trong `context.Write`: trước mỗi phần tử
  báo "xong N/M" rồi kiểm cờ huỷ. Bấm Dừng thì lệnh ném `ToolCancelledException` ở điểm an toàn kế tiếp; vì là `ToolException` nên `RevitTransactions`
  **rollback nguyên Transaction** của lệnh (mô hình về như trước lệnh, không còn phần tử nào), không treo `StairsEditScope` / `TransactionGroup` (lệnh có báo tiến độ chỉ ở
  `WriteScope.Normal`).
- Claude nhận lỗi tiếng Anh ngắn có chữ "người dùng đã huỷ": "The user cancelled <lệnh> (người dùng đã huỷ) after N of M elements. The whole command was rolled back:
  nothing was changed and nothing was saved. Do not retry unless the user asks." Nhật ký lệnh ghi `CommandOutcome.CancelledByUser` ("Người dùng huỷ giữa chừng (đã hoàn tác)"),
  thêm thông báo trong khung chat. **Không thêm tham số nào cho Claude**: huỷ đến từ người dùng.
- Khung chat: `ChatViewModel.AttachToolProgress(IToolProgressFeed)`; hiện "Đang làm 12/40" và nút **Dừng** cạnh ô trạng thái (`Views/ChatPane.xaml`) khi lệnh đủ lớn đang
  chạy; cập nhật gộp (không dội luồng giao diện). **Dừng** (nút này hay nút Gửi/Dừng chính) gọi `RequestCancel()` rồi dừng lượt như cũ; tin báo "Đã dừng… lệnh đang chạy trong
  Revit sẽ được hoàn tác nguyên lệnh". Yêu cầu huỷ chỉ áp cho lệnh đang chạy lúc bấm (không "để dành" cho lệnh sau). Nối ở `Addin/ToolProgressFeed.cs`, `McpHost` (`progress:`).
- Không đường nào lách an toàn: cổng `SafetyPolicyGate`, hộp xác nhận, ngưỡng, xem trước, từ chối ghi, Transaction `AIchatREVIT: <lệnh>` một bước hoàn tác, luồng chính, "Revit đang bận"
  đều giữ nguyên (`SafetyBypassTests`, `StaticRulesTests`, `PreviewGateTests`, `WriteToolSamples` đạt; `SafetyAndSkillsTests` chỉ thêm `progress:` vào dòng khởi tạo `ToolService`).

### Lệnh nào có báo tiến độ (17 lệnh) và lệnh nào chưa
Có (vòng lặp theo phần tử, qua `ToolContext.Steps` hoặc điểm kiểm trong vòng lặp): `create_grids`, `create_walls`, `place_columns`, `place_door_window`,
`place_family_instance`, `set_parameter`, `create_curtain_walls`, `create_dimensions`, `tag_elements`, `create_rooms`, `create_openings`, `create_sheets`,
`place_hosted_families`, `create_beams`, `renumber_elements`, `set_parameters_by_filter`, `create_views`.

Chưa, và vì sao:
- `move_elements`, `copy_elements`, `rotate_elements`, `mirror_elements`, `delete_elements`, `change_element_type` (đổi loại hàng loạt): **một lần gọi lớp Revit cho cả danh sách**, vòng lặp
  nằm trong `RevitWriter`; chèn điểm huỷ vào đó là sửa lớp Revit của từng lệnh (rủi ro, ngoài phạm vi "mức vừa phải"). Chạy rất nhanh, giới hạn bởi ngưỡng hỏi lại.
- Lệnh xuất (PDF, DWG, IFC, Excel, lịch): chạy **ngoài Transaction** (`WriteScope.Export`) hoặc Transaction tạm, file đã ghi dở không hoàn tác bằng rollback; cần thiết kế riêng (dọn file đã ghi, hỏi Revit
  huỷ `Document.Export`). Để bước sau nếu chủ dự án muốn.
- Lệnh một phần tử (sàn, mái, cầu thang, `create_levels`, khung nhìn…): xong tức thì, không có gì để báo.

## Test và build (máy cloud, SDK 10.0.405)
- `dotnet test tests/AIchatREVIT.Tests -c Release -p:EnableWindowsTargeting=true`: **3076 / 3076 đạt** (trước bước này 3039; thêm 37: `Chat/UxTienDoTests.cs` và `Tools/ToolProgressTests.cs`).
  Trong đó: kiểm hệ thống (đủ sáu mục, từng mục lỗi, một nguồn ném lỗi không làm mất mục khác, chỉ đọc), gói báo lỗi sạch (dữ liệu giả có email, thư mục người dùng, tên file .rvt,
  token, tên tài khoản và tên máy; chỉ bốn file; log cắt 256 KB; ghi qua file tạm), nút trong Cài đặt (kiểm, xuất, Huỷ hộp lưu, thư mục không ghi được), dòng nhắc hạn mức, tiến độ và Dừng
  ở khung chat, mọi lệnh có báo tiến độ huỷ được và rollback thật trên `FakeRevit`, huỷ giữa chừng `create_walls` / `set_parameter`, yêu cầu huỷ không để dành.
- Build `-p:AllTestFrameworks=true` (net48, net8.0, net10.0), add-in bốn đời (2024 đến 2027), `UiSnapshot` ba nền (net48, net8.0-windows, net10.0-windows): đạt, không cảnh báo. `ProjectNameTests`,
  `UiHygieneTests`, `ThemeKeyCollisionTests`, `BuildLayoutTests` (không email thật) trong bộ trên đều đạt. Node: không đụng `server/`.
- Ảnh giao diện mới (chỉ CI Windows chụp): `16-kiem-tra-he-thong` (Cài đặt có sáu mục, hai mục Lỗi), `17-tien-do-lenh-dai` (dòng nhắc hạn mức, "Đang làm 12/40" và nút Dừng).
- Test net48 và net8.0 chỉ kiểm biên dịch trên máy này (không có runtime); chạy thật ở CI.

## Bảng "Con số chờ chủ dự án duyệt"

| Số | Dùng ở | Khách thấy gì | Vì sao đề xuất |
| --- | --- | --- | --- |
| Ngưỡng hiện tiến độ và nút Dừng: lệnh từ 10 phần tử | `ToolLimits.ProgressMinElements` (`ToolLimits.Ux.cs`) | "Đang làm 12/40" chỉ với lệnh ≥ 10 phần tử | như kế hoạch mục 8 (ước); dưới 10 xong gần như tức thì |
| Phần cuối nhật ký lệnh trong gói báo lỗi: 256 KB | `SupportBundleLimits.LogTailBytes` | gói nhỏ (nén còn vài chục KB), đủ vài trăm lệnh gần nhất | gửi qua mail / Zalo được; log tối đa 1 MB mỗi file |
| Tên file gói: `AIchatREVIT-bao-loi-<ngày>-<giờ>.zip` | `SupportBundleLimits` | tên file ở Desktop | dễ nhận, không đè gói cũ |

## Lời văn chờ duyệt
Mọi chữ mới ở `ChatTexts.KiemTra.cs` (tên sáu mục, câu "Đạt / Lỗi", mọi "Cách sửa", đoạn giải thích gói báo lỗi, tin "Đã lưu gói báo lỗi…") và ở `ChatTexts.CaiDat.cs` (dòng "Gói của bạn sắp hết hạn
mức sử dụng…", "Đang làm N/M", tin "Đã dừng. Lệnh đang chạy trong Revit sẽ dừng ở điểm an toàn kế tiếp và được hoàn tác nguyên lệnh…"). Dòng nhắc hạn mức đúng mẫu chủ dự án dặn.

## Quyết định tự chọn
1. **Huỷ = rollback nguyên lệnh** (không giữ phần đã làm): đúng lời dặn ("không để mô hình dở dang"); Claude được báo số phần tử đã làm tới lúc huỷ và "nothing was saved".
2. **Báo tiến độ trước rồi mới kiểm cờ huỷ** (`Checkpoint`): người dùng thấy "12/40" rồi bấm Dừng thì lệnh dừng đúng ở 12.
3. **Cờ huỷ không để dành**: bấm Dừng khi không có lệnh nào đang chạy thì không ảnh hưởng lệnh sau (tránh huỷ oan lượt sau). Hệ quả: nếu lệnh còn đang xếp hàng chờ Revit rảnh mà khách bấm Dừng,
   lệnh vẫn chạy khi tới lượt (như trước đây; Claude Code đã bị tắt nên không ai chờ kết quả; khung chat báo "chưa rõ kết quả" như cũ).
4. **Lệnh nào báo tiến độ**: chỉ vòng lặp theo phần tử có sẵn ở lớp lệnh (xem danh sách trên); không viết lại lệnh, không đụng lớp Revit.
5. **Gói báo lỗi che quá tay** (đường dẫn có dấu cách, tên file có khoảng trắng): thà che dư còn hơn lọt tên khách hàng.
6. **Hộp lưu file** dùng hộp có sẵn của Windows như mục Skill vẽ; không có hộp (lỗi dựng hộp) thì không tự ghi, báo lỗi.
7. **Kiểm tra hệ thống chỉ đọc**: dùng lại `claude --version` và `claude auth status` mà khung chat đã chạy; không lệnh `claude` mới nào.
8. **Dòng nhắc hạn mức dùng chữ của khung chat** (đúng mẫu chủ dự án), không dùng chữ có sẵn trong `AgentTexts.UsageWarning`.

## Chưa kiểm được
- Giao diện thật: bố cục phần Kiểm tra hệ thống trong Popup (cuộn tới phần này, chữ có bị cắt ở 240 px), nút Dừng cạnh ô trạng thái, hộp lưu file của Windows, màu chữ đỏ của mục Lỗi ở giao diện tối:
  xem ảnh CI `16`, `17` và `docs/checklist-cai-dat.md` phần G, H, I.
- Tạo .zip trên .NET Framework 4.8 (Revit 2024) và mở file gói bằng Windows Explorer: chỉ kiểm biên dịch net48; chạy thật ở CI Windows (`UxTienDoTests` chạy trên net48 ở CI).
- Dừng giữa chừng một lệnh thật trên Revit (rollback `Transaction` thật, bước Ctrl+Z, thời gian dừng với lệnh lớn): chỉ thử trên Revit giả.
- Dòng nhắc hạn mức với Claude Code thật (cần dùng tới ngưỡng báo của tài khoản).

## CI

Lần chạy CI `48529630585` trên commit `a91f4ce` (nhánh `rvt/ux-tien-do`): lượt chạy đầu **đỏ** vì một test không liên quan tới bước này,
`KhepAExportTests.Excel_NotEnoughSpaceForTheWholeFile_FailsBeforeTheFileIsCreated` (so hai file .xlsx ghi cách nhau một khoảng ngắn; trường giờ trong file nén có độ chia
2 giây nên đôi khi lệch một đơn vị: test chập chờn, có từ trước, không đụng tới mã đã sửa). Bấm **Re-run failed jobs**: lượt chạy thứ hai **thành công** (job "Build và
test (Windows)", mọi bước xanh). Đọc bằng `gh api` 10/12/2026. Không phải sửa lượt nào theo CI. Nên sửa test chập chờn đó ở một bước riêng (so nội dung đã giải nén thay vì
so byte file nén); chưa làm ở đây vì ngoài phạm vi. Ảnh giao diện CI chụp (artifact `AIchatREVIT-ui-a91f4ce`, cảnh `16`, `17`) chưa ai xem.
