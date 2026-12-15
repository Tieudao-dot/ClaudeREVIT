# Test toàn việc "Tên trợ lý AIchatREVIT" (15/12/2026)

Nhánh `rvt/ten-tro-ly-test`, tách từ `rvt/ten-tro-ly` @ `db25c41`, đã gộp `rvt/ten-tro-ly-qltb-test` @ `007992f` và `rvt/quy-tac-lam-viec` @ `2abd40f` (không xung đột).
Agent test độc lập, chưa viết hay test phần nào của việc này. Theo lời dặn 15/12/2026 ("không được tự quyết cách xử lý"): mọi lỗi tìm được chỉ báo kèm phương án, KHÔNG sửa mã sản phẩm.
Chưa chạy trên Revit thật, chưa thử với Claude Code thật, chưa chạy bộ cài thật, chưa có CI Windows.

## Kết quả: ĐẠT (không lỗi chặn; một lỗi mức thấp cần chủ dự án chọn, hai nhận xét)

| Hạng mục | Kết quả |
| --- | --- |
| `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0) | 4232 đạt, 0 lỗi, 0 bỏ qua (4230 sẵn có + 2 test mới) |
| `-p:AllTestFrameworks=true` (biên dịch net48, net8.0, net10.0) | 0 lỗi; 132 cảnh báo dòng (xem dưới) |
| Build add-in 2024, 2025, 2026, 2027 (`--no-incremental`) | 0 lỗi, 0 cảnh báo cả bốn đời |
| `tests/AIchatREVIT.UiSnapshot` (net48, net8.0-windows, net10.0-windows) | biên dịch 0 lỗi, 0 cảnh báo |
| `node --test "server/apps-script/test/*.test.js"` | 164 đạt, 0 lỗi |
| `node server/apps-script/test/tao-mot-file.js` | `MayChu.js` sinh lại khớp `src` (`git status` sạch) |

## 1. Soát diff `75888bb..HEAD` (121 file, 58 file mã / bộ cài / máy chủ)

Đã kiểm, không thấy lỗi ở các điểm sau:

- **Chữ "Claude" khách thấy**: quét `*Texts*.cs`, `AgentTexts.cs`, XAML, `installer/*.isl`, `HuongDan.txt`, `RibbonSetup.cs`, mọi chuỗi tiếng Việt trong `src`. Chỗ còn lại đều thuộc nhóm tài khoản / phần mềm cài thêm:
  cài và cập nhật Claude Code, đăng nhập, đăng xuất, gói Pro / Max / Ultra / Free, hạn mức, mục "Claude Code" và "Tài khoản Claude" của Kiểm tra hệ thống, thẻ "Bắt đầu" ("Cài và đăng nhập Claude"),
  dòng báo số bản Claude Code và "gói Claude" ở bước dữ liệu thiết bị, "đăng xuất Claude được" (Đ16), trang Cài Claude Code của bộ cài, nhãn hiệu cuối `HuongDan.txt`. Danh sách theo file ở mục 4 của `ten-tro-ly-loi-van.md`.
  Một ngoại lệ cần chọn: lỗi L1 bên dưới. Thêm test tĩnh quét hằng chữ (mục 6).
- **Chữ máy chủ / `AddinInfo` không vào lời gửi Claude**: `ChatTurnRequest` chỉ nhận chữ khách gõ (`ChatViewModel.cs:714`); `AddinInfo`, `IntroLines`, `DeviceContactInfo` chỉ được dùng ở giao diện, lời chào, thẻ thiết bị; test `AddinInfoTests.IntroTexts_NeverSaySomethingAboutData_AndNeverReachClaude` có sẵn.
- **Bỏ chặn gửi khi chưa đồng ý**: chỉ đổi điều kiện của `GuardedChatBackend` thành `SafetyServices.CanSend` (bản không nối máy chủ: luôn được; bản nối: phải đồng ý bước dữ liệu thiết bị). Cổng an toàn (`SafetyPolicyGate`), thẻ xác nhận, Xem trước,
  ngưỡng cộng dồn nằm ở lớp lệnh nên không bị chạm; `SafetyBypassTests` và `Gop/NcGop3Tests` còn đạt. Màn hình giới thiệu vẫn che ô nhập (`FirstRunPanel`) cho tới khi bấm "Bắt đầu" (đúng checklist).
- **`first-run.json` cũ**: file có `"du-lieu-va-an-toan"` đọc bình thường, mục đó bị bỏ qua, màn hình giới thiệu hiện một lần (`OldSettingsFile_WithTheRemovedPrivacyStep_…`, `LvSauTestTests.CustomerWhoAcceptedTheOldPrivacyStep_…`).
- **Bản có quản lý thiết bị**: bước dữ liệu thiết bị vẫn trong danh sách, `CanSend` vẫn đòi `DeviceDataStepAccepted`; `FirstRunStepVersion` 1 → 2 (hỏi lại một lần); tự hỏi máy chủ vẫn chỉ sau khi đồng ý (`MaySendAutomatically`). Test `DeviceAttackTests`, `Gop/NcGop3Tests.ChuaDongYBuocDuLieuThietBi_…` đạt.
- **`RevitRules.Text`** (`ClaudeWorkspace.cs`): có dòng Identity và Vietnamese self-reference; **không có lời bảo chối** ("do not deny anything and do not state anything false"). Test `Rules_StateTheAssistantName_AndNeverTellItToDenyAnything` đạt.
- **Thẻ hỏi ảnh**: `ImageConsentTexts.Content` (dòng nhỏ) đã bỏ; còn câu hỏi, ô "Tắt hẳn", nút. Nhiều góc nêu số ảnh.
- **Máy chủ / Sheet**: bỏ `lienHe` khỏi phong bì; phía add-in cũ gặp phong bì mới không lỗi (đọc mã, agent test phần thiết bị đã kiểm: `ten-tro-ly-qltb-test.md`); mã xoá hẳn dòng hai ô cũ có 12 + 6 test; 164 test Node đạt. Đã đọc lại ba bàn giao lượt 1–3 của agent test thiết bị: không mâu thuẫn.
- **Bộ cài (đọc tĩnh; ISCC chỉ chạy trên Windows)**: `.iss` có `BuildDate` bắt buộc (`#error` nếu thiếu), `InstallerVersion` / `InstallerBuildDate` lấy từ `/D`, `InstalledVersion` đọc khoá
  `HKCU\...\Uninstall\{AppGuid}_is1` (`AppId={{GUID}` nên khoá đúng), `ShowVersionInfo` đặt tiêu đề, thêm dòng vào trang chào, bỏ dòng "Đang cài…" khi cài lại cùng bản; `Vietnamese.isl` thêm ba `CustomMessages` và `[name/ver]`;
  `build.ps1` truyền `/DBuildDate` và siết `<Version>` bằng `^\d{2}\.([1-9]|1[0-2])\.[1-9]\d*$` (khớp `26.12.3`); `test-installer.ps1` thêm `Test-LogVersion` và đổi bản cũ thành `0.0.1`. `InstallerTests.Installer_ReportsTheVersionAndBuildDate` đạt.
  `VersionInfoVersion=26.12.3` ba phần số < 65 535. Không còn chỗ gọi ISCC nào thiếu `/DBuildDate` (grep). **Chỉ CI Windows kiểm được:** ISCC biên dịch `.iss` và `.isl` mới, `FmtMessage` / `[name/ver]` hiển thị đúng, `Test-LogVersion` (regex đòi `installed before: ` rồi xuống dòng
  khi chưa có bản cũ; nếu Inno cắt khoảng trắng cuối dòng nhật ký thì bước [3] sẽ đỏ vì lý do định dạng), nâng cấp từ 0.0.1.

## 2. Cảnh báo biên dịch (`-p:AllTestFrameworks=true`)

Đếm dòng `Warning(s)` của `dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true --no-incremental`, `75888bb` (worktree tạm ngoài repo, đã xoá) so `HEAD`:

| | 75888bb | HEAD (trước test mới) | HEAD (sau test mới của tớ) |
| --- | --- | --- | --- |
| Cảnh báo (cộng ba nền) | 120 | 132 | 132 |
| Vị trí khác nhau | 16 | 20 | 20 |

Mới ở HEAD (+4 vị trí, mỗi cái hiện ở ba nền; không cái nào là lỗi): `Chat/AddinInfoTests.cs` xUnit2000 ×2 (`EmptyFields_AreHidden…`, tham số `expected` / `actual` đảo), `Chat/CachXungTests.cs` xUnit2000
(`AgentNotices_SayTheNameOnce_ThenMinh`, `AgentTexts.ResumeFailed`), `Chat/FirstRunTests.cs` xUnit1031 (chặn tác vụ trong test). Con số "129" trong tin giao việc lệch 3 so với 132 do cách đếm (tớ đếm ở dòng tổng cuối). Phương án: sửa thứ tự tham số
và dùng `await` trong 3 test đó (chỉ test; cần cho phép sửa test sẵn có). Test mới của tớ không thêm cảnh báo (hai cảnh báo xUnit2008 lúc đầu đã sửa trước khi commit).

## 3. Test bị sửa / đổi tên / xoá

Đối chiếu danh sách tên phương thức `[Fact]` / `[Theory]` và tiêu đề `test(...)` của Node ở `75888bb`, `aff7f53` và `HEAD` (script trong thư mục tạm, không commit); đọc diff các test mất ít `Assert` hơn trước
(`LvSauTestTests`, `DeviceContactTests`, `Nc6ViewImageTests`).

- **Bị xoá thật** (mọi test khác chỉ đổi tên / sửa):
  - `FirstRunTests.PrivacyWording_ChangesOnlyWithANewVersionNumber` và `Wording_CoversWhatThePlanRequires` (hai test lời văn đồng ý cũ, đã được chấp nhận ở `aff7f53`);
  - ba test liên hệ đã được duyệt: `AddinInfoTests.ContactFromTheSheet_…` và hai test Node trong `lien-he.test.js` ("chỉ điền một trong hai ô liên hệ", "chữ liên hệ được làm sạch").
  Đúng số lượng dặn. Không có `Skip`, không `[Fact(Skip` mới (grep).
- **Đổi tên và đổi nội dung theo hành vi mới** (ý kiểm còn): `LvSauTestTests` (bản 2 / 3 của bước đồng ý → bước giới thiệu hiện một lần, file cũ, file hỏng, file thiếu, bước khác độc lập; `TheOldPrivacyStepAndItsWording_AreGone` thay `PrivacyMeaning_…`),
  `DeviceContactTests` (đọc / nhớ / xoá liên hệ → đọc / nhớ / xoá `phienBanMoiNhat`, cộng thêm lệch phiên bản add-in mới + máy chủ cũ và ngược lại), `Contact_IsCleanedAndCapped…` chuyển sang `Chat/DeviceContactInfoTests.cs`,
  `GreetingAndExpiryTests` (liên hệ ghi sẵn thay liên hệ Sheet), `NcGop3Tests` (`ChuaDongYLoiVanBanMoi…` → `ChuaDongYBuocDuLieuThietBi…`), `LvGopTests` / `Nc6ViewImageTests` (câu thẻ ảnh mới), Node (`lien-he.test.js` → `phien-ban-moi-nhat.test.js`).
- **Ý kiểm bị mất / yếu đi** (không cái nào là lỗi, nêu để chủ dự án biết):
  1. Test cũ khoá lời văn bước đồng ý bằng dấu vân tay (đổi lời mà quên tăng số bản thì đỏ). Bước dữ liệu thiết bị **không có** dấu vân tay tương tự (trước đây cũng không có); `CachXungTests` chỉ kiểm `FirstRunStepVersion == 2`.
     Sửa lời bước thiết bị mà quên tăng số bản thì không test nào bắt. Phương án: thêm dấu vân tay cho bước đó (cần chốt lời văn bước đó trước, vì còn chờ quyết định hướng bản chính thức).
  2. `Nc6ViewImageTests.ConsentTexts_DefaultIsNo…` không còn kiểm câu thẻ ảnh có con số cạnh dài ảnh và chữ "Không" (câu nhỏ đã bỏ theo chốt): đúng chủ đích.
  3. Mã chủ dự án chọn "dòng có công thức vẫn xoá" thay cho "không xoá": test cũ về "không xoá" đã thay bằng test xoá (đúng chốt).

## 4 và 5. Bảng lời văn và checklist (đã tạo)

- `docs/ban-giao/ten-tro-ly-loi-van.md`: bảng cũ / mới đầy đủ dựng từ `git diff -U0 75888bb..HEAD -- src installer` (171 dòng, đã duyệt: 15, chờ duyệt: phần còn lại), kèm mục lời dặn tiếng Anh cho trợ lý và danh sách chữ "Claude" còn lại.
  Các bảng trong `ten-tro-ly.md` là bản trung gian (có câu đổi lại ở các lượt sau, ví dụ cách xưng "mình"); dùng bảng mới.
- `docs/checklist-ten-tro-ly.md` (5 phần: màn hình giới thiệu, cách xưng, thẻ hỏi ảnh, bộ cài báo phiên bản, gỡ liên hệ Sheet và dán lại mã Apps Script) và dòng chép vào `out/HUONG-DAN-THU-TEN-TRO-LY.md` trong `build.ps1`
  (test `TtbTests.BuildScript_CopiesEveryChecklist_…` đòi). Các checklist cũ (`checklist-gd4.md` v.v.) đã được agent làm cập nhật phần liên quan, không sửa thêm.

## 6. Test mới (xanh, đã commit)

`tests/AIchatREVIT.Tests/Chat/TenTroLyTestTests.cs` (2 test):
- `NoVisibleConstant_NamesTheAssistantAsBareClaude_OutsideTheAccountGroup`: quét mọi hằng chuỗi công khai của các lớp `*Texts` / `*Errors` ở bốn assembly (hơn 400 hằng), báo lỗi nếu chữ "Claude" đứng riêng (không phải "Claude Code") mà
  không có ngữ cảnh tài khoản (tài khoản, gói, đăng nhập, đăng xuất, hạn mức, Free…). Cấy thử: đổi `StatusWaiting` thành "Đang chờ Claude trả lời…" thì test **đỏ** và nêu đúng chỗ; hoàn nguyên, xanh.
- `TheScan_WouldCatchABareClaudeSentence`: bộ lọc bắt câu cũ "Claude đang làm việc." và cho qua câu tài khoản "Bạn chưa đăng nhập Claude."
Giới hạn: chỉ quét hằng chuỗi, không quét câu ghép từ hàm (đã có `CachXungTests` nguyên văn) và không quét XAML (chỉ có chú thích).

## Lỗi tìm được (chưa sửa, chờ chủ dự án chọn)

**L1 (thấp): câu mở đầu cuộc trò chuyện còn ghi cách cũ, lệch với câu đã chốt.** `AgentTexts.ModeDescription` (`src/AIchatREVIT.Agent/ClaudeCode/AgentTexts.cs:13`) vẫn là
"AIchatREVIT chạy Claude Code đã cài trên máy này; bạn tự đăng nhập bằng tài khoản Claude của mình". Câu này hiện cho khách làm tin hệ thống đầu cuộc trò chuyện (`ChatViewModel.cs:903`, `ModeText`, `WelcomeText` của lịch sử), trong khi cùng ý ở
nút ribbon, `HuongDan.txt` và trang bộ cài đã đổi thành "Để dùng AIchatREVIT, máy cần cài Claude Code và đăng nhập tài khoản Claude trả phí." (bảng ten-tro-ly.md ghi sửa ba chỗ J, C4 nhưng không nhắc chỗ này).
Tái hiện: mở khung chat với Claude Code thật, đọc tin hệ thống đầu tiên. Phương án: (a) đổi cùng câu chốt (kèm cập nhật test nếu có kiểm câu này); (b) giữ vì nói về phần mềm cài thêm (nhóm tài khoản); (c) bỏ hẳn câu, vì thẻ "Bắt đầu" đã nói việc cài / đăng nhập. Tớ đề xuất (a).

## Nhận xét (không phải lỗi)

1. Chú thích cũ còn sót, chỉ chú thích: `ChatViewModel.CaiDat.cs` (`AttachIntro`: "liên hệ từ Sheet"), `ChatPane.xaml` (thẻ "Bắt đầu" ba bước), `CLAUDE.md` còn nhắc `DeviceStatus.Contact` / `DeviceContact.cs`; `ten-tro-ly.md` dòng 405 "Không test nào bị xoá" đã cũ sau các lượt sau.
2. `FirstRunTexts.NotYetAcceptedFooter` và `MustAcceptFirst` giờ chỉ dùng cho bản có quản lý thiết bị (đúng chốt "tạm giữ"); bản thử không còn đường nào hiện chúng.

## Chưa kiểm được

CI Windows (ISCC biên dịch `.iss` / `.isl`, `test-installer.ps1` bước 3 và 9, ảnh giao diện, net48 / net8 chạy thật), bộ cài chạy thật, Revit thật, Claude Code thật (trả lời "Bạn có phải Claude không?" theo lời dặn), Google Sheet thật (xoá dòng, dán lại mã Apps Script),
chữ hiển thị đúng khung (cắt chữ, thanh cuộn) ở màn hình giới thiệu.

## Sửa cuối, 15/12/2026

- Gộp `origin/rvt/quy-tac-lam-viec` @ `d30ad3c`; trong `CLAUDE.md` chỉ sửa hai dòng còn nhắc `DeviceStatus.Contact` / `lienHe` / `DeviceContact.cs` (liên hệ chỉ ghi sẵn ở `AddinInfo`, máy chủ không còn gửi `lienHe`).
- Sửa cảnh báo: `AddinInfoTests` (xUnit2000 x2), `CachXungTests` (xUnit2000), `FirstRunTests` (xUnit1031, nay `async` + `await`). Ý kiểm giữ nguyên.
- Chú thích: `AttachIntro` (liên hệ ghi sẵn ở AddinInfo), `ChatPane.xaml` (thẻ "Bắt đầu" hai bước); `ten-tro-ly.md` dòng 405 ghi đúng năm test đã xoá và được chấp nhận.
- Test mới `Chat/DeviceStepFingerprintTests.cs`: dấu vân tay lời bước dữ liệu thiết bị + `FirstRunStepVersion`. Cấy thử: đổi "thường" thành "hay" trong `DeviceTexts` mà không tăng số bản thì đỏ; hoàn nguyên thì xanh.
- **L1 chưa làm**: bỏ câu thì `ModeDescription` rỗng (xem báo cáo, mục vấn đề cần quyết).

## Bỏ tin đầu (L1), 15/12/2026

Chủ dự án chốt phương án (a) "Bỏ luôn tin đầu".

- `AgentTexts.ModeDescription` là chuỗi rỗng. `ChatViewModel.WelcomeLine(backend)` trả rỗng khi mô tả rỗng; `AddWelcome` không thêm tin, `HistorySurface.WelcomeText` rỗng. Cuộc mới, "Cuộc trò chuyện mới" và cuộc mở lại từ lịch sử đều không có tin đầu (không còn tin chỉ có dấu chấm hay bong bóng rỗng).
- `ChatViewModel.ModeText` trả `null` khi mô tả rỗng; `ChatPane.xaml` giữ `ToolTip="{Binding ModeText}"`: WPF không hiện ô chữ cho ToolTip `null`.
- Chế độ thử (`EchoChatBackend`) giữ nguyên tin đầu và chữ rê chuột.
- **Lịch sử cũ:** tin đầu KHÔNG được lưu vào file lịch sử. `ChatHistoryController.Capture` bỏ tin hệ thống trùng `WelcomeText`, và khi mở lại tin đầu được dựng lại từ backend hiện tại (`AddWelcome` trong `ShowConversation`). Nên file cũ không chứa câu cũ, không có gì phải chọn. Test: `NoWelcomeTests.SavedHistoryFile_NeverContainsTheModeDescription_SoOldFilesNeedNoMigration`, `ChatHistoryControllerTests.WelcomeStreamingAndOwnNotices_AreNotSaved_SystemTextIsRedacted`.
- Test: `ClaudeCodeBackendTests.ModeDescription_DoesNotPresentClaudeCodeAsTheProduct` đổi sang kiểm rỗng; `ChatHistoryControllerTests` thêm `Assert.NotEmpty` để `Contains` không luôn đúng; mới `Chat/History/NoWelcomeTests.cs` (5 test). Không xoá test nào. `FakeSessionBackend.ModeDescription` thành thuộc tính đặt được. Ảnh mẫu `UiSnapshot/SampleData.cs` dùng `AgentTexts.ModeDescription` nên không còn bong bóng rỗng.
