# Bàn giao: bước test đợt cải thiện UX (bốn nhánh 1a, 1b, 2, 3 gộp lại)

Nhánh `rvt/ux-test`, tách từ `rvt/ux-tien-do` (`becc684`); `rvt/quy-tac-lam-viec` không có gì mới để gộp. Agent test chưa viết phần nào của đợt này. Soạn 10/12/2026.
**Chưa chạy trên Revit thật, chưa thử trên Windows thật** (cài ngầm, chữ ký số thật, hộp lưu file, Dừng lệnh thật). Kết quả CI: xem cuối file.

## Đã kiểm

Rà mã đối chiếu kế hoạch và `CLAUDE.md`, rồi thử phá bằng `tests/AIchatREVIT.Tests/Ux/UxAttackTests.cs` (78 trường hợp mới).

- **Model / mức suy nghĩ:** tên model chỉ nhận chữ cái ASCII, số, `- . _ [ ]`, bắt đầu bằng chữ hay số, dài tối đa `MaxModelNameLength`; thử khoảng trắng, dấu nháy, xuống dòng, `\0`, U+2028, chữ Cyrillic giống chữ Latin, ký tự vô hình, `--model`, `$()`, `;`, `|`, `&`, `%PATH%`, `a/b`, `a=b`: đều không vào được dòng lệnh (`--model` biến mất, `--effort` vẫn đúng). File `chat-preferences.json` bị sửa tay (model chứa cờ lạ, mức lạ, file 100 KB) thì về mặc định; trường lạ không bao giờ ghi lại. Không phát hiện lỗi.
- **Lời gửi Claude:** `ChatTurnRequest` chỉ có `Text` và `Preview` (test bằng reflection); không file nào trong `Agent`, `Mcp`, `Tools.Core`, `Skills` nhắc `DeviceContactInfo`, `GreetingViewModel`, chữ lời chào, thẻ hết hạn hay số phiên bản mới nhất. Không phát hiện lỗi.
- **Đăng nhập, cài ngầm, đăng xuất:** đọc `ClaudeInstaller.cs`, `ClaudeAccountService.cs`. Chữ lệnh cài cố định (`irm https://claude.ai/install.ps1 | iex`), không ghép dữ liệu ngoài; kiểm chữ ký qua biến môi trường `AICHAT_VERIFY_PATH` (đường dẫn có dấu nháy, `$`, dấu cách đã có test sẵn, đường dẫn có ký tự điều khiển bị từ chối); bản đăng nhập ẩn bị dọn khi xong / huỷ / quá hạn; cửa sổ lệnh của khách để yên; add-in không giữ token hay email. Tìm được **một lỗi** (xem dưới: luật chữ ký).
- **Gói báo lỗi:** bộ che đường dẫn / email / tên Windows / tên máy chạy hết các dạng thử (`c:\users\NGUYENVANA`, `C:/Users/…`, `C:\\Users\\…`, `file:///…`, UNC, tên máy chữ thường); 200 KB dữ liệu xấu (hàng nghìn đường dẫn dài, chữ dạng `a-b_a-b_…`, hàng chục nghìn `\\`) xử lý nhanh; gói đúng bốn file, tên không có dấu gạch chéo hay `..`. Tìm được **một điểm yếu** (xem dưới: cột tham số của nhật ký lệnh).
- **Thẻ chào / hết hạn / liên hệ:** liên hệ có xuống dòng, `\0`, ký tự đảo chiều U+202E, U+2028 / U+2029, 5000 ký tự đều được làm sạch và cắt; cả hai ô trống thì không có liên hệ. Lời chào không có chữ "Claude" hay "Revit" ngoài tên sản phẩm. Phần chặn lượt và "lượt đang chạy xong rồi mới khóa" giữ nguyên của bước quản lý thiết bị (test sẵn đạt). Tìm được **một lỗi** (xem dưới: số phiên bản).
- **Máy chủ:** `lienHe` (tối đa 60 ký tự mỗi ô, bỏ ký tự điều khiển và đảo chiều) và `phienBanMoiNhat` (chặt `x.y.z`, bỏ chữ `v` đầu) đạt; `AdminSkillTests.Limits_MatchTheServerConfigAndTheSkillLibrary` và mọi test ghim giới hạn đạt; Node 146 / 146.
- **Huỷ lệnh dài (nhóm D):** 17 lời gọi `Steps` và điểm `Begin/Checkpoint` của `create_views` đều nằm trong `context.Write`, nên huỷ = ném `ToolCancelledException` (là `ToolException`) bên trong Transaction và `RevitTransactions` rollback nguyên lệnh; lệnh có báo tiến độ chỉ ở `WriteScope.Normal` nên không treo `StairsEditScope` / `TransactionGroup`. Cờ huỷ nằm trong từng lời gọi (`CallProgress`), `RequestCancel` lúc không có lệnh trả false và không để dành; yêu cầu huỷ muộn tới lệnh đã xong không ảnh hưởng lệnh sau. Cổng an toàn, hộp xác nhận, xem trước, ngưỡng, "Revit đang bận", luồng chính: không đổi (`SafetyBypassTests`, `StaticRulesTests`, `PreviewGateTests` đạt). Không phát hiện lỗi. Ghi chú: lệnh đã bấm Dừng khi còn xếp hàng chờ Revit rảnh vẫn chạy khi tới lượt (đã nêu ở "Quyết định tự chọn" của bước 3, hành vi cũ).
- **Chung:** `ProjectNameTests`, `UiHygieneTests`, `ThemeKeyCollisionTests`, `BuildLayoutTests`, `SafetyBypassTests` đạt; không `#if` mới; không file cấm.

## Lỗi tìm được và đã sửa

1. **Luật chữ ký "Anthropic, PBC" có thể bị lừa (mức vừa).** `ClaudeSignaturePolicy` dò bằng một biểu thức chính quy trên cả chuỗi chủ thể, nên chủ thể như `CN="Evil, O=Anthropic, PBC"` hay `CN=Evil\, O=Anthropic, PBC` (tên nằm lọt trong giá trị của thuộc tính khác) bị coi là Anthropic. Muốn khai thác phải có chứng thư ký số hợp lệ do một CA cấp, nên khó, nhưng đây là chốt chặn duy nhất trước khi add-in chạy `claude.exe` vừa cài. Sửa: tách chủ thể thành từng cặp `kiểu=giá trị` (tôn trọng ngoặc kép, `""`, gạch chéo ngược; đoạn không có `kiểu=` được nối vào giá trị trước vì chủ thể không đặt ngoặc có dạng `CN=Anthropic, PBC`), chỉ nhận khi giá trị của `CN` hoặc `O` đúng bằng `Anthropic, PBC`. Các dạng thật (có hay không ngoặc kép) vẫn nhận. Test: `Policy_Refuses…`, `Policy_StillAcceptsTheRealShapes`, `Policy_HugeSubject_IsFast`.
2. **Gói báo lỗi còn chữ của khách (mức vừa).** Nhật ký lệnh có cột "tham số" (tối đa 2000 ký tự) và "chi tiết" (tối đa 500 ký tự): tên tầng, loại tường, tên view, giá trị thông số, thông báo lỗi của Revit nêu tên phần tử. Bộ che chỉ bắt email, mã, đường dẫn, tên file; không bắt được tên dự án hay tên khách hàng viết giữa chữ thường. Sửa (quyết định an toàn, xem dưới): `SupportBundleLogFilter` chỉ giữ sáu cột đầu (giờ, tiến trình, tên lệnh, kết quả, số phần tử, thời gian chạy); dòng không đúng dạng bị bỏ. Bộ che đường dẫn vẫn chạy sau đó như lưới an toàn. Sửa chữ ở `doc-toi.txt`, đầu `nhat-ky-lenh.txt`, đoạn giải thích trong Cài đặt (`BundleIntro`) và `docs/checklist-cai-dat.md`.
3. **Số phiên bản từ máy chủ nhận cả xuống dòng cuối và chữ số không phải ASCII (mức thấp).** Các biểu thức `^\d…$` ở Device: `VersionComparison.IsValidLatest`, `DeviceVersion.IsValid`, `MachineCode`, mã tin nhắn, kiểm Base64 của phong bì: trên .NET `$` khớp trước dấu xuống dòng cuối và `\d` khớp chữ số của mọi hệ chữ (vd `١.٢.٣`), trái quy tắc "dùng `\z`" của `CLAUDE.md`. Dữ liệu đã có chữ ký của chủ dự án nên khó bị khai thác, nhưng số kiểu đó có thể làm so phiên bản ném lỗi hay hiện chữ lạ ở lời chào. Sửa: `[0-9]` và `\z`. Test: `LatestVersion_OnlyExactlyThreeAsciiNumbers`, `InstalledVersion_WithJunk…`, `OtherDeviceFormats_RejectATrailingNewLine`.
4. **Test chập chờn `KhepAExportTests.Excel_NotEnoughSpaceForTheWholeFile_FailsBeforeTheFileIsCreated`.** Gốc: `XlsxWriter` để giờ ghi của từng mục trong .xlsx theo đồng hồ máy (chia 2 giây), nên hai file cùng nội dung ghi cách nhau vài giây khác byte. Sửa ở gốc, không động vào test: đặt giờ ghi cố định `2026-01-01` như `DocxWriter` đã làm; file .xlsx giờ giống nhau từng byte cho cùng bảng và không lộ giờ máy. Test giữ nguyên.

## Test và build (máy cloud, SDK 10.0.405)
- Trước khi sửa: `dotnet test tests/AIchatREVIT.Tests -c Release -p:EnableWindowsTargeting=true`: 3076 / 3076 đạt. Sau lần sửa cuối: **3154 / 3154 đạt** (thêm 78 test ở `Ux/UxAttackTests.cs`).
- `-p:AllTestFrameworks=true` (biên dịch net48, net8.0, net10.0): đạt, không cảnh báo mới (chạy thật chỉ có net10.0; net48 và net8.0 chạy ở CI).
- Add-in bốn đời (2024 đến 2027): 0 cảnh báo, 0 lỗi. `UiSnapshot` ba nền (net48, net8.0-windows, net10.0-windows): 0 cảnh báo, 0 lỗi.
- Node: `node --test "server/apps-script/test/*.test.js"` 146 / 146 đạt; `tao-mot-file.js` chạy lại, bản gộp `mot-file/MayChu.js` không đổi.

## Quyết định tự chọn
1. **Gói báo lỗi bỏ hẳn tham số và chi tiết lệnh** (không chỉ che): tham số là chữ tự do của Claude và của Revit, không có bộ che nào bắt được tên khách hàng. Người hỗ trợ vẫn có thời điểm, tên lệnh, kết quả, số phần tử, thời gian chạy. Cần thêm thì khách tự gửi nhật ký đầy đủ ở `%LocalAppData%\AIchatREVIT\logs\`. Đổi lại ở `SupportBundleLogFilter` (`KeptColumns`).
2. **Phân tích chủ thể chứng thư tự viết** (không thêm thư viện): chỉ cần so tên nhà phát hành; giữ nguyên cách lấy chủ thể từ PowerShell.
3. **Giờ ghi cố định trong .xlsx** thay vì sửa test, vì cùng nội dung cho cùng byte là tính chất tốt của file xuất và bỏ được chỗ lộ giờ máy.

## Lỗi còn lại và chưa kiểm được
- Không còn lỗi mức cao. Lỗi mức thấp / ghi chú: lệnh bị bấm Dừng khi còn xếp hàng vẫn chạy khi tới lượt (hành vi cũ, đã báo ở bước 3).
- Chữ ký thật của `claude.exe` ("Anthropic, PBC" trong chủ thể do `Get-AuthenticodeSignature` trả): chỉ thử bằng dữ liệu giả; cần thử một lần trên Windows thật có Claude Code chính chủ (mục B của `docs/checklist-cai-dat.md`). Nếu chủ thể thật có dạng khác hai dạng đã biết thì luật mới cũng từ chối, giống luật cũ.
- Cài ngầm bằng PowerShell, đăng nhập ẩn rồi hiện cửa sổ lệnh sau 60 giây, hộp lưu file, tạo .zip trên net48, bấm Dừng lệnh thật trên Revit: chưa thử (không có Windows / Revit).

## CI
Lần chạy CI `48534355392` trên commit `88219e1` (nhánh `rvt/ux-test`): lượt đầu **đỏ** vì hai test MCP qua HTTP thật trên Windows, không liên quan tới phần đã sửa
(`McpServerTests.InvalidUtf8Body_Is400` nhận 0 thay vì 400, `McpServerHardeningTests.IdleConnections_AreCut_AndTheServerRecovers` nhận 200 thay vì 503: test dựa vào thời gian
và kết nối cục bộ trên máy CI; các test này đạt ở lượt đo trước của đợt UX và đạt trên máy cloud). Bấm **Re-run failed jobs**: lượt thứ hai **thành công** (job "Build và test (Windows)", mọi bước
xanh). Đọc bằng `gh api` 10/12/2026. Không phải sửa lượt nào theo CI. Hai test chập chờn này còn lại, nên xem riêng ở một bước khác (đo thời gian trên CI Windows).
