# Bàn giao — quản lý thiết bị mức 1, phần B (add-in) và C (bộ cài)

Bước 16 của chuỗi cloud. Agent con triển khai, mở 09/12/2026. Nhánh `rvt/qltb-muc-1`, tách từ `f1a38ac` (sau test tổng
thể, bảng tiến độ chuỗi mở bước 16), đã gộp `origin/rvt/qltb-may-chu-test` (phần A, E của luồng máy chủ) ở merge `82aaec3`.
Làm theo `CLAUDE.md` mục "Quản lý thiết bị", `docs/quan-ly-thiet-bi/spec.md`, `ke-hoach.md` (phần B, C mức 1) và
`giao-thuc.md` v1. Thêm việc chủ dự án dặn khoảng 11:10 UTC cùng ngày: chuẩn bị sẵn mọi thứ để chủ dự án dựng Apps Script
và viết hướng dẫn chi tiết cho người không biết code.

## Tiến độ

| Mốc | Trạng thái |
| --- | --- |
| Project `src/AIchatREVIT.Device/` (mã máy, phong bì, hỏi máy chủ, trạng thái, file trạng thái, báo gỡ) | Xong |
| Khung chat: thẻ, khoá ô nhập, bước lần chạy đầu, chặn lượt (`Chat.Core/Device/`, `Chat/Views/DeviceCardsView.xaml`) | Xong |
| Nối add-in (`Addin/DeviceHost.cs`, `SafetyServices`, `ChatPaneHost`, `App`, cửa sổ Giới thiệu) | Xong |
| Bộ cài: trang dữ liệu + "Tôi đồng ý", báo gỡ; `check-package.ps1` chặn khoá riêng / link Sheet; `build.ps1` ghi `latest.json` | Xong |
| CI: cài Node 22, chạy test máy chủ | Xong |
| Test C# `tests/AIchatREVIT.Tests/Device/` (67 test) và thêm ở `InstallerTests` | Xong |
| Chuẩn bị cho chủ dự án: bản Apps Script gộp một file, chỗ điền trong add-in, hướng dẫn mở rộng, test | Xong |
| Build bốn đời, `dotnet test`, `AllTestFrameworks`, test Node | Xong (xem "Đã kiểm thế nào") |
| Đẩy nhánh, CI Windows | Xong: xanh, run 48296861176 trên commit mã `adba357` (3 lượt, xem "Đã kiểm thế nào") |

Bị ngắt thì: đọc bảng trên, `git log` nhánh này, làm tiếp mốc dở.

## Đã làm

### Phần B, trong add-in

- **`src/AIchatREVIT.Device/`** (netstandard2.0, chỉ tham chiếu `AIchatREVIT.Json`, không thư viện ngoài):
  - `DeviceServerSettings.cs`: **chỗ duy nhất** điền link web app (`WebAppUrl`) và khoá công khai (`PublicKeyJson`, chuỗi ba
    dấu nháy để dán nguyên dòng JSON), cùng repo phát hành (`ReleaseRepository`). Giá trị thật để trống. Thiếu hay sai một
    phần thì coi như chưa nối; khoá thử của bộ mẫu bị từ chối.
  - `DeviceFormats.cs`: mã máy (`giao-thuc.md` mục 6), key, số phiên bản, link tải do add-in tự ghép
    (`https://github.com/<repo>/releases/download/v<bản>/AIchatREVIT-Setup-<bản>.exe`, chỉ khi có repo phát hành).
  - `MachineIdentity.cs`: `MachineGuid` của Windows (khung nhìn 64 bit, đọc trong `DeviceHost`), dự phòng một GUID ngẫu
    nhiên lưu ở thư mục dữ liệu khi không đọc được.
  - `EnvelopeReader.cs`, `DeviceReply.cs`, `DevicePublicKey.cs`: kiểm phong bì đúng thứ tự `giao-thuc.md` mục 4.1
    (JSON → v → base64 → chữ ký RSA SHA-256 PKCS#1 trên byte ASCII của `noiDung` → nội dung → mã máy → nonce, loại việc);
    phong bì đã lưu kiểm lại mỗi lần đọc (không nonce); mã ngoại tuyến `AICR1.` (mục 8) phải mới hơn trạng thái đang có.
    Tin nhắn chủ dự án bỏ ký tự điều khiển và ký tự đảo chiều, cắt ở 500 điểm mã.
  - `DeviceRequest.cs`: thân yêu cầu chỉ có các trường của giao thức; `userWindows` nguyên văn; Claude Code chỉ gửi số phiên
    bản đứng đầu (Đ6); bản "đã gửi gì" cho khách xem không có nonce, key.
  - `DeviceTransport.cs`: POST qua `HttpClient`, tự đi theo tối đa 2 chuyển hướng, chỉ tới `script.google.com` /
    `script.googleusercontent.com` qua https; chờ tối đa 15 giây; giới hạn cỡ trả lời.
  - `DeviceStateStore.cs`: `%LocalAppData%\AIchatREVIT\thiet-bi\trang-thai.json` có file khoá cho hai phiên Revit; ghi lỗi thì
    giữ trong bộ nhớ, không ném ra Revit. `bao-go.txt` (mã máy, link, phiên bản) cho bộ cài đọc khi gỡ.
  - `DeviceStatus.cs`: tình trạng tính lại theo đồng hồ mỗi lần hỏi (hết hạn khi không có mạng vẫn khoá đúng giờ; quá 7
    ngày không hỏi được thì khoá; đồng hồ lùi quá 10 phút so với mốc lớn nhất từng thấy thì khoá; giờ máy chủ có chữ ký
    đặt lại mốc); mỗi mốc báo trước hạn hiện một lần; tin nhắn đã đọc không hiện lại.
  - `DeviceService.cs`: hỏi máy chủ ở luồng nền (lần đầu ngẫu nhiên 5–60 giây sau khi mở Revit, rồi mỗi 60 phút; phiên Revit
    khác vừa hỏi trong 30 phút và máy đang Active thì bỏ lượt); `CheckBeforeTurn` lúc bấm Gửi quyết ngay theo trạng thái đã
    lưu, không chờ mạng, và hỏi lại ở nền nếu lần trước đã quá 15 phút; Kiểm tra lại và Gửi yêu cầu kích hoạt tối đa một
    lần mỗi phút; nhập key sai dạng thì không gửi.
- **Khung chat** (`src/AIchatREVIT.Chat.Core/Device/`, `src/AIchatREVIT.Chat/Views/DeviceCardsView.xaml`):
  - thẻ ở đầu khung chat: chưa kích hoạt / dữ liệu không hợp lệ (nút Gửi yêu cầu kích hoạt, Nhập key, Kiểm tra lại, Dán mã
    ngoại tuyến), bị khoá, hết hạn, đồng hồ chậm, chưa kết nối được máy chủ, sắp hết hạn (Đã hiểu), tin nhắn (Đã đọc),
    phiên bản mới / cần cập nhật (không có nút Tải về khi chưa có repo phát hành, Đ2; Để sau), chưa nối máy chủ (Đã hiểu);
  - máy chưa được dùng thì ô nhập khoá, dưới ô ghi lý do; Đăng xuất Claude không phụ thuộc trạng thái thiết bị (Đ16);
  - màu, cỡ, khoảng cách lấy khoá theme có sẵn (`CR.*`); thẻ cảnh báo dùng viền `CR.TextError`; chữ ở `DeviceTexts.cs`.
- **Chặn lượt** (Đ10): `DeviceGuardedChatBackend` bọc **bên trong** `SafetyServices.Guard` (thứ tự: cổng lần chạy đầu →
  `BeginTurn` của cổng an toàn → kiểm thiết bị → Claude). Lượt đang chạy không bị cắt khi máy bị khoá giữa chừng; lượt sau
  bị chặn bằng lời báo của add-in. Chỉ bọc khi bản add-in đã nối máy chủ.
- **Nối add-in** (`src/AIchatREVIT.Addin/DeviceHost.cs`): `App` khởi động dịch vụ trong `try` (lỗi không chặn Revit), dừng
  khi Revit đóng; `ChatPaneHost` gắn thẻ vào khung chat và đưa bản Claude Code đã đọc; màn hình lần chạy đầu thêm bước
  "Quản lý thiết bị" (tên máy, tài khoản Windows nguyên văn) **chỉ khi đã nối**; cửa sổ Giới thiệu có phần "Quản lý thiết
  bị" (tình trạng, mã máy, dấu vân tay khoá, lần hỏi gần nhất, dữ liệu đã gửi gần nhất).

### Phần C, bộ cài

- `installer/AIchatREVIT.iss`: trang "Dữ liệu add-in gửi cho chủ plugin" sau trang Claude Code, tên máy
  (`GetComputerNameString`) và tài khoản Windows (`GetUserNameString`) ghi nguyên văn, ô **Tôi đồng ý** (chưa tích thì nút
  Tiếp mờ; cài im lặng thì bỏ qua trang). Gỡ cài đặt: đọc `bao-go.txt`, kiểm từng giá trị (mã máy đúng dạng, link đúng tiền
  tố web app Apps Script, chỉ chữ số và `-_.`), gửi một GET `?viec=daGo&maMay=…&phienBan=…`, chờ tối đa
  `UninstallReportSeconds = 5` (bằng `DeviceLimits.UninstallReportTimeoutSeconds`, test kiểm), lỗi gì cũng bỏ qua và ghi
  nhật ký gỡ. Không dùng hàm bị cấm trong `[Code]`.
- `installer/Vietnamese.isl`: sáu chữ mới của trang dữ liệu.
- `installer/check-package.ps1`: thêm từ chặn `PRIVATE KEY` và `docs.google.com/spreadsheets` trong mọi file của gói (ASCII
  và UTF-16).
- `tests/AIchatREVIT.InstallerTest/test-installer.ps1`: dữ liệu khách thêm `thiet-bi\trang-thai.json`, `thiet-bi\bao-go.txt`
  (cài đè, gỡ, cài lại không đụng); bước 6 kiểm nhật ký gỡ ghi "Uninstall report skipped" (CI không gọi mạng).
- `build.ps1`: sau ISCC ghi `out/installer/latest.json` (`{"v":1,"phienBan","ngayPhatHanh","tenFile"}`, `giao-thuc.md` mục
  9); không đăng đi đâu. Chép `docs/checklist-qltb.md` thành `out/HUONG-DAN-THU-QLTB.md`.

### CI

`.github/workflows/ci.yml`: bước "Cài Node 22" (`actions/setup-node@v4`) và "Test máy chủ quản lý thiết bị (Apps Script,
Node)" chạy `node --test "server/apps-script/test/*.test.js"`, đặt trước bước cache NuGet; các bước cũ giữ nguyên.

### Chuẩn bị cho chủ dự án (việc thêm 11:10 UTC)

- **Apps Script dán sẵn:** `server/apps-script/mot-file/MayChu.js` gộp chín file `src/` (sinh bằng
  `node server/apps-script/test/tao-mot-file.js`; `test/mot-file.test.js` báo lỗi nếu cũ hơn `src/` và chạy bản gộp như bản
  nhiều file). Chín file riêng vẫn dùng được.
- **Hàm dựng Sheet:** `kiemTraMayChu` (dựng bốn trang, cột, danh sách chọn, tô màu, cài hẹn giờ, kiểm khoá; chạy lại không
  mất dữ liệu) và `dungSheet` riêng, đã có từ phần A; test ở `sheet.test.js` (dựng, chạy lại, trang lạ, Kiểm tra máy
  chủ) và nay thêm trên bản gộp.
- **Tạo khoá, cất khoá riêng, lấy khoá công khai:** lệnh `openssl` trên Mac ở mục 4, 5 của hướng dẫn (đã có từ phần A).
  `DeviceOwnerSetupTests` chạy đúng các lệnh mục 4.1, 4.2 với khoá thử sinh lúc chạy trong thư mục tạm, kiểm dòng JSON in
  ra được add-in nhận và dấu vân tay in ra trùng dấu vân tay add-in tính; xoá thư mục ngay.
- **Chỗ điền trong add-in:** `src/AIchatREVIT.Device/DeviceServerSettings.cs` (hai dòng, có ví dụ giả trong chú thích);
  build lại là bắt buộc. Cách ít bước nhất cho chủ dự án: gửi luồng chính ba giá trị (không bí mật), một agent điền, CI build
  bộ cài (mục 8.1); cách tự điền trên GitHub ở mục 8.2. Test `FillingTheSettingsAsTheGuideSays_GivesAConnectedConfig` làm
  đúng thao tác dán của mục 8.2 với khoá thử và kiểm cấu hình "đã nối".
- **Hướng dẫn:** mở rộng `docs/quan-ly-thiet-bi/huong-dan-chu-du-an.md` (không tạo file mới): mục 3.1 dán một file (mở trình
  sửa, nút Copy raw file, phải thấy gì), mục 6 hàm dựng Sheet và quyền Google nên chọn, mục 8 điền vào add-in (8.1, 8.2,
  8.3 kiểm dấu vân tay ở cửa sổ Giới thiệu), mục 9.4 thử nhanh từ khung chat (9 bước: link web app → kích hoạt từ khung chat
  → dòng trên Sheet → cấp quyền bằng Sheet / key → hạn → tin nhắn → khoá giữa lượt → mở lại → mất mạng), mục 13.5 triển khai
  lại (đã có), mục 15 chỗ dễ sai, mục 16 việc không bao giờ làm; sao lưu ngoại tuyến khoá riêng ở mục 5 (đã có).

## Đã kiểm thế nào

- Build `src/AIchatREVIT.Addin` Release đủ bốn đời 2024, 2025, 2026, 2027 (Linux, `EnableWindowsTargeting`): 0 lỗi, 0 cảnh báo.
- `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0 trên Linux): **1180/1180** đạt (trước bước này 1113; thêm 67 test
  thiết bị và test bộ cài); bộ test thiết bị chạy lại 4 lần liền, đều đạt.
- `dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true`: 0 lỗi, 0 cảnh báo (net48, net8.0, net10.0).
- `dotnet build tests/AIchatREVIT.UiSnapshot -c Release`: 0 lỗi.
- `node --test "server/apps-script/test/*.test.js"`: **122/122** đạt (118 của phần A + 4 test bản gộp).
- `pwsh installer/check-package.ps1 -OutRoot out`: OK, 95 file, 4 đời, 2 skill mẫu mỗi đời.
- Test thiết bị (`tests/AIchatREVIT.Tests/Device/`), theo yêu cầu bước 16:
  - chữ ký đúng / sai / giả: `DeviceEnvelopeTests` (mẫu của máy chủ, khoá thử sinh lúc chạy, phong bì ký bằng khoá khác,
    nội dung sửa sau khi ký, phát lại nonce cũ, máy khác, việc khác, lỗi không ký, mã ngoại tuyến);
    `ForgedOrReplayedAnswers_ChangeNothing`, `SavedStateTamperedOnDisk_IsNotTrusted`;
  - mã máy ổn định: `MachineCode_IsStable_AcrossSpellingsOfTheSameGuid`, khớp mẫu của máy chủ, dự phòng ổn định;
  - không chặn khởi động: `Start_ReturnsAtOnce_AndTheFirstCheckWaitsARandomDelay`,
    `Start_WhileTheServerHangs_DoesNotBlock_AndTheChatKeepsItsSavedState`;
  - khoá giữa lượt (Đ10): `LockArrivingMidTurn_LetsTheRunningTurnFinish_AndBlocksTheNextOne`;
  - chưa nối: `NotConnected_NeverCallsTheServer_AndNeverLocks`, `HalfFilledSettings_AreTreatedAsNotConnected`,
    `NotConnected_ShowsADismissibleNote_AndNeverLocks`;
  - chữ máy chủ không tới Claude: `OwnerMessage_IsShownOnACard_AndNeverSentToClaude`, `ServerText_HasNoPathIntoClaudeRequests`;
  - link tải tự ghép: `DownloadLink_IsBuiltByTheAddin_FromVersionNumberOnly`, `UpdateCard_HasNoDownloadButton_UntilThereIsAReleaseRepo`;
  - dữ liệu gửi đi: `RequestBody_HoldsOnlyTheAgreedFields`, `ClaudeVersion_IsSentAsANumberOnly`;
  - còn lại: luồng kích hoạt, khoá / hạn theo Sheet, báo trước hạn một lần, 7 ngày không có máy chủ, đồng hồ lùi, hai phiên
    Revit chung file, mã ngoại tuyến, file báo gỡ, Đ16 (Đăng xuất), bước lần chạy đầu, chỗ điền và lệnh tạo khoá của hướng
    dẫn; `InstallerTests.DevicePages_DataNoticeNeedsConsent_AndUninstallReportIsBounded`, `check-package` từ chối khoá riêng
    và link Sheet.
- Test cũ giữ nguyên, không tắt test nào. Sửa ba test cũ cho đúng cấu trúc mới (danh sách project tham chiếu của
  `Chat.Core`, danh sách project của solution).
- CI Windows (đọc bằng `gh api`, 3 lượt):
  - run 48293922328 (commit `b513d7b`): đỏ, 26 test thiết bị chỉ hỏng trên net48: khoá thử `RSA.Create()` +
    `KeySize = 2048` của .NET Framework vẫn ra khoá 1024 bit, add-in từ chối đúng. Sửa ở `d63fae8`: test dùng
    `new RSACryptoServiceProvider(2048)` trên net48 và kiểm cỡ khoá.
  - run 48295037974 (commit `d63fae8`): test xanh cả ba nền (1180 mỗi nền), bước "Thử cài, cài đè, gỡ, cài lại" đỏ: cài im
    lặng thoát mã 1 vì trang dữ liệu khoá nút Tiếp (Inno không tự bấm qua được trang có nút Tiếp mờ). Sửa ở `adba357`: bỏ qua
    trang khi `WizardSilent`, chỉ khoá nút khi có người xem; chữ của trang đi qua RTF (`ToRtf`); thêm kiểm tĩnh trong
    `InstallerTests`.
  - **run 48296861176 (commit `adba357`): xanh mọi bước** — Node 122/122; build bốn đời; test 1180/1180 trên net48, net8.0,
    net10.0; thử cài / cài đè / gỡ / cài lại / tài khoản thường đạt; PDF và ảnh giao diện (32 ảnh) đạt.

## Con số chờ chủ dự án duyệt

Mọi số khách gặp lấy cột "Đề xuất" của `ke-hoach.md` mục 6 (chủ dự án chọn "Làm theo đề xuất" 09/12/2026), để ở một chỗ:
`src/AIchatREVIT.Device/DeviceLimits.cs` (và `UninstallReportSeconds` trong `installer/AIchatREVIT.iss`, test buộc bằng nhau).

| Con số | Giá trị | Ở đâu | Khách thấy gì | Nguồn |
| --- | --- | --- | --- | --- |
| Trễ lần hỏi đầu sau khi mở Revit | ngẫu nhiên 5–60 giây | `FirstCheckDelayMin/Max` | máy vừa được duyệt mở khoá sau tối đa 1 phút khi mở Revit | #4 |
| Chu kỳ hỏi khi Revit mở | 60 phút | `PollInterval` | độ trễ khoá / mở khoá khi không bấm gì | #5 |
| Hỏi lại khi bấm Gửi nếu lần trước quá | 15 phút | `RecheckOnSendAfter` | Disabled có hiệu lực trong khoảng 15 phút khi đang dùng | #6 |
| Kiểm tra lại, Gửi yêu cầu kích hoạt | 1 lần / phút mỗi nút | `ManualCheckMinInterval` | bấm lại sớm thì báo "vừa hỏi" | #7 (dùng cả cho Gửi yêu cầu: tự chọn) |
| Dùng được khi không hỏi được máy chủ | 7 ngày | `OfflineGrace` | sau 7 ngày mất mạng thì khoá | #8 |
| Đồng hồ lùi coi là chỉnh | 10 phút | `ClockRollbackTolerance` | lùi quá thì khoá tới khi hỏi được máy chủ | #9 |
| Chờ máy chủ | 15 giây | `ServerTimeout` | chờ tối đa khi bấm Kiểm tra lại | #10 |
| Chờ báo gỡ cài đặt | 5 giây | `UninstallReportTimeoutSeconds`, `.iss` | gỡ chậm thêm tối đa 5 giây | #11 |
| Độ dài tin nhắn | 500 điểm mã | `MessageMaxCodePoints` | tin dài hơn bị cắt | #16 |
| Bỏ lượt hỏi nền khi phiên Revit khác vừa hỏi | 30 phút | `SharedCheckFreshness` | không thấy (chỉ khi Active; vẫn hỏi khi bấm Gửi sau 15 phút) | mới, tự chọn theo #12 |

Hạn mã ngoại tuyến (#24) do máy chủ ký; add-in chỉ đọc `hieuLucDen`. Số kỹ thuật khách không thấy: nonce 16 byte, tối đa 2
chuyển hướng, trả lời tối đa 64 KB, file trạng thái tối đa 256 KB, mã ngoại tuyến tối đa 16 KB, ô key tối đa 64 ký tự,
chờ khoá file 3 giây, nhớ 50 tin / mốc đã hiện, mốc giờ lớn nhất ghi lại khi lệch quá 1 phút.

## Quyết định tự chọn

1. **Link và khoá build sẵn trong mã** (`DeviceServerSettings.cs`), không đọc file cấu hình: file cạnh add-in thì khách tự
   thay khoá công khai và tự ký "Active". Đổi giá trị phải build lại (CI làm). `PublicKeyJson` là chuỗi ba dấu nháy để dán
   nguyên dòng JSON, không phải thêm `\`.
2. **Chặn lượt bọc bên trong `SafetyServices.Guard`** (`DeviceHost.Guard`), không sửa dòng `GuardedChatBackend` có sẵn, để test
   tĩnh của cổng an toàn (`Static_OnlyTheChatPanelStartsATurn`) và thứ tự dựng khung chat (test gộp) giữ nguyên. Hàm của dịch vụ
   đặt tên `CheckBeforeTurn` (không dùng chữ `BeginTurn`).
3. **Khoá chỉ xét lúc bắt đầu lượt** (Đ10); thẻ khoá hiện ngay khi biết, ô nhập khoá cho lượt sau.
4. **Đ16:** kiểm tài khoản Claude vẫn chạy khi máy bị khoá để Đăng xuất dùng được; khác `spec.md` 13.2 ("không gọi claude
   khi chưa kích hoạt") ở chỗ lệnh `claude auth status` vẫn chạy. Lượt chat thì không gọi `claude`.
5. **Bước lần chạy đầu "Quản lý thiết bị" chỉ có khi bản add-in đã nối máy chủ** (bản chưa nối không gửi gì).
6. **Không có nút Tải về** ở bản này: chưa có repo phát hành (Đ2), và add-in chưa có chỗ mở trình duyệt được phép
   (`Process.Start` chỉ ở file đã duyệt của Skill vẽ). Link vẫn được ghép và test; thẻ ghi "Liên hệ chủ plugin để nhận file
   cài.". Không thử link bằng HEAD.
7. **Không có menu Trợ giúp** trong khung chat: thông tin thiết bị và "dữ liệu đã gửi gần nhất" nằm ở cửa sổ Giới thiệu; không
   ghi file nhật ký riêng cho thiết bị (lỗi gần nhất hiện ở Giới thiệu).
8. **Chưa nối máy chủ:** thẻ thông tin, ẩn được, chat bình thường.
9. **Thẻ phiên bản** lọc thêm theo bản đang chạy (máy chủ đã lọc; add-in bỏ "Có bản X" khi đang chạy X hay mới hơn).
10. **Thẻ cảnh báo dùng màu viền `CR.TextError`** có sẵn; không thêm màu mới (test màu thương hiệu).
11. **Cài im lặng bỏ qua trang dữ liệu** (`ShouldSkipPage` trả `WizardSilent`; CI, `/VERYSILENT`); khách cài thường luôn
    thấy trang và chỉ khi đó nút Tiếp bị khoá tới lúc tích "Tôi đồng ý". Chữ của trang đi qua RTF với mã `\uN` (hàm `ToRtf`),
    vì ô chữ của trang nhận `AnsiString` và chữ tiếng Việt sẽ thành dấu "?".
12. **Báo gỡ** bằng `WinHttp.WinHttpRequest.5.1` GET bất đồng bộ, chờ 5 giây; file báo gỡ sai dạng thì bỏ qua; CI không gọi
    mạng.
13. **`latest.json`** chỉ được `build.ps1` ghi ra `out/installer/`; không đăng đi đâu.
14. **Bỏ lượt hỏi nền** chỉ khi máy Active và phiên Revit khác vừa hỏi dưới 30 phút.
15. **Số phiên bản Claude Code:** chỉ lấy số đứng đầu (vd `2.1.340` trong "2.1.340 (Claude Code)"); phần chữ sau không gửi.
16. **Apps Script một file:** thêm bản gộp sinh tự động (ít bước dán nhất, đổi lại được: chín file riêng vẫn dùng được).
17. **Cách điền đề xuất cho chủ dự án:** gửi luồng chính ba giá trị không bí mật (một bước); tự sửa trên GitHub là cách phụ.
18. **Lệnh tạo khoá của hướng dẫn** được chạy thật trong test trên Linux / Mac; trên Windows (CI) test đó bỏ qua phần chạy
    lệnh vì không chắc có `openssl`, `perl`, `shasum` trong PATH.

## Chưa kiểm được

- **Chưa chạy trên Revit thật** (cả bốn đời): thẻ WPF, sáng / tối, khoá ô nhập, bước lần chạy đầu, cửa sổ Giới thiệu, đọc
  `MachineGuid` thật. Checklist: `docs/checklist-qltb.md`.
- **Chưa nối máy chủ Google thật** (chỉ chủ dự án tạo được): chuyển hướng `script.googleusercontent.com` thật, thời gian
  trả lời, email, Sheet; đường mạng chỉ thử với máy chủ giả trong bộ nhớ.
- Trang dữ liệu của bộ cài chỉ kiểm bằng đọc mã và test tĩnh (CI cài im lặng nên không hiện trang): chữ có dấu qua RTF,
  ô "Tôi đồng ý", nút Tiếp bị khoá phải được chủ dự án nhìn bằng mắt khi cài thường (checklist phần A). Báo gỡ có gọi mạng
  thật chưa thử (CI chỉ thử nhánh "file không hợp lệ").
- Hai phiên Revit thật cùng lúc trên một máy (test dùng hai đối tượng file trong một tiến trình).
- Test chạy lệnh tạo khoá của hướng dẫn chưa chạy trên macOS (chỉ Linux); `perl`, `shasum`, `base64` của Mac có thể in khác.
- `claude --version` thật chưa chạy ở bước này (dùng lại `ClaudeInstallation` của giai đoạn 2).

## Việc chỉ chủ dự án làm được

- Tài khoản Google, bật xác minh 2 bước, tạo Sheet, dán mã Apps Script, chạy Kiểm tra máy chủ, cấp quyền Google.
- Tạo cặp khoá và chuỗi bí mật, dán vào Thuộc tính tập lệnh, cất bản sao ngoại tuyến (không gửi ai).
- Triển khai web app; gửi luồng chính link web app, dòng khoá công khai, dấu vân tay (không bí mật) để điền vào add-in.
- Thử tay theo `docs/checklist-qltb.md` và mục 9.4 của hướng dẫn trên Windows có Revit.
- Repo phát hành công khai, token GitHub cho phát hành, link `latest.json` (Đ2, Đ15).
- Hỏi Anthropic về bán theo thời hạn (Đ14); hỏi người hiểu luật về dữ liệu cá nhân (Đ7).
- Duyệt bảng "Con số chờ chủ dự án duyệt" ở trên.

## Ghi chú cho bước test 17

- **Rà lại độc lập ba việc thêm của bước test tổng thể** (chưa có agent nào ngoài agent viết rà lại): lệnh đọc
  `list_elements`, ngưỡng hỏi lại **cộng dồn mỗi lượt chat** (`SafetyLimits.ConfirmAboveTurnElementCount`,
  `GuardedChatBackend` → `SafetyPolicyGate.BeginTurn`), và hai lệnh ghi `move_elements` / `copy_elements` (mã ở
  `src/AIchatREVIT.Tools.Core/ElementTools.cs`, `src/AIchatREVIT.Tools/RevitElementQuery.cs`, `RevitWriter.cs`). Bước 16 không
  sửa các file này.
- Thứ tự bọc bên trả lời: `GuardedChatBackend` (cổng lần chạy đầu, `BeginTurn`) → `DeviceGuardedChatBackend` → Claude. Lượt
  bị thiết bị chặn vẫn đã gọi `BeginTurn` của cổng an toàn (mở lượt rỗng, không lệnh nào chạy): xem có ảnh hưởng ngưỡng cộng
  dồn không.
- Thử lách: sửa `trang-thai.json` (đổi trạng thái, chép từ máy khác, xoá chữ ký), đổi giờ Windows, chặn mạng, trả HTML /
  lỗi không ký, phong bì của khoá khác, mã ngoại tuyến cũ, key nhập dài / ký tự lạ, tin nhắn có ký tự đảo chiều.
- Kiểm `DeviceServerSettings.cs` vẫn trống và test `SettingsInTheRepo_AreEmptyOrComplete_AndHoldNoSecret` vẫn đúng ý
  (khi chủ dự án điền thật, test vẫn đạt).
- Bản gộp `server/apps-script/mot-file/MayChu.js` phải sinh lại nếu sửa `src/` (test Node đỏ nếu quên).
- Chạy lại toàn bộ test, build bốn đời, đọc CI (cả bước Node và thử cài).

## Thời gian

Khoảng 4 giờ (không xem được số token chính xác). Tốn nhất: viết `AIchatREVIT.Device` và giữ các test tĩnh cũ (cổng an toàn,
thứ tự dựng khung chat, màu thương hiệu, bộ cài) xanh; sau đó là test thiết bị và hướng dẫn.
