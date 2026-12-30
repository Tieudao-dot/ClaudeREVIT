# Bàn giao: nhập key lúc cài đặt

Kế hoạch và điểm đã duyệt: `docs/key-cai-dat/ke-hoach.md`, `cho-duyet.md` (C1: ẩn nút "Nhập key" ở bản mới; C2: ô key nhận
cả mã ngoại tuyến). Nhánh `rvt/key-cai-dat`.

## Chặng 2: máy chủ 1.2.0 và tài liệu (28/12/2026)

Đã làm, chỉ trong `server/apps-script/` và `docs/`; không sửa `src/`, `installer/`, `build.ps1`, `.github/`.

- Hai việc mới `xinCaiDat`, `keyCaiDat` (định dạng: `giao-thuc.md` mục 2.5, 7.1). Không đổi việc cũ, không đổi `v`.
- Cột "Nhập key cài lúc" (cuối trang Thiết bị), ô Tổng quan "Mã máy cần gửi lại key cài đặt", menu "Gửi lại key cài đặt",
  nhật ký "Xin key cài đặt", "Nhập key cài đúng", "Key cài sai nhiều lần", "Gửi lại key cài đặt".
- Email xin kích hoạt đổi nhãn dòng key: `Key kích hoạt dự phòng (chỉ dùng cho add-in còn nút "Nhập key", tới bản
  26.12.10)`.
- Số mới ở `CauHinh.js`: `keyCaiDatToiDaMoiGio` 10, `tienToKeyCaiDat` `CD`, `duLieuKeyCaiDat` `cai-dat|`.
- Sinh lại `mot-file/MayChu.js`.

### Test

`node --test "server/apps-script/test/*.test.js"`: 206/206 (trước chặng này 183). Bài mới: `test/cai-dat.test.js` (23 bài).

Bài cũ phải sửa phần mong đợi (không bài nào bị bỏ hay nới):

| Bài | Vì sao |
| --- | --- |
| `sheet.test.js` "dungSheet: đủ bảy trang…" | thêm cột "Nhập key cài lúc" vào danh sách tiêu đề |
| `go-o-lien-he.test.js` "sau khi xóa, mọi giá trị cấu hình…" và "máy chủ không còn đọc hai nhãn cũ…" | `docTongQuan_` thêm khoá `maMayKeyCai` |
| `tinh-nang.test.js` "bản gộp một file…" | số bản máy chủ 1.1.0 → 1.2.0 |
| `web-app.test.js` "vòng đời: xin → email có key…" | nhãn dòng key trong email xin kích hoạt |

Không sinh lại `test/mau/phong-bi-mau.json` (định dạng phong bì không đổi; sinh lại là đổi khoá thử và các ví dụ số).

### Quyết định tự chọn

- `may` luôn `null` trong trả lời của hai việc mới, để phong bì của bộ cài không thành trạng thái của add-in được.
- Dòng đã có: bộ cài không ghi đè tên máy, phiên bản, đời Revit, không đụng tin nhắn, "Đã gỡ lúc"; chỉ điền Ngày xin nếu
  trống. Dòng mới ghi phiên bản bộ cài vào "Phiên bản add-in".
- Sheet thiếu cột mới: hai việc mới trả `CHUA_DUNG_SHEET` (không nhận key mà không ghi được).
- "Key cài sai nhiều lần" ghi khi quá 10 lần, chỉ cho máy đã có dòng (mã máy bịa không làm đầy Nhật ký).
- "Đã từng gửi" (`guiEmail: false`) đọc ở trang Nhật ký, vì bộ nhớ tạm của Google giữ tối đa 6 giờ.
- Menu gửi lại: từ chối máy Disabled; máy chưa có dòng vẫn gửi kèm lời nhắc kiểm mã; không tính vào 40 email một ngày.
- Email key cài đặt thêm câu "Tên máy và user do máy tự khai…" như email kích hoạt (kế hoạch mục 1.2 không có câu này).

### Cho chặng 3 (C#)

- Trả lời ok của hai việc có `may: null`; kiểm mã C# đọc phong bì hiện có chấp nhận.
- Máy chủ còn 1.1.0 trả `VIEC_LA` với `maMay`, `nonce` là `null`.
- Ô key: chữ bắt đầu `AICR1.` thì kiểm như mã ngoại tuyến, không gửi `keyCaiDat`.

### Chưa kiểm được

Máy chủ Google thật (chỉ chạy với bản giả); phía C#.

## Chặng 3: add-in và bộ cài (28/12/2026)

### Đã làm

| Phần | Ở đâu |
| --- | --- |
| Quyết định (hỏi key hay không, đọc trả lời, mã ngoại tuyến, giấy trên máy), giao diện dòng lệnh | `src/AIchatREVIT.Device/SetupKey.cs` |
| Vỏ `.exe` net48 (WinExe), đọc `MachineGuid` bằng file dùng chung | `src/AIchatREVIT.SetupKey/`, `src/AIchatREVIT.Addin/WindowsMachineGuid.cs` |
| Trang key, cổng ở `PrepareToInstall`, trang dữ liệu bản mới | `installer/AIchatREVIT.iss` (`#ifdef NeedKey`), `Vietnamese.isl` |
| Liên hệ đọc từ `AddinInfo.cs` | `installer/read-contact.ps1` |
| Đóng gói chỉ khi `-Official`; chương trình phụ build trong mọi lần build | `build.ps1` |
| Ẩn nút "Nhập key", câu thẻ chờ duyệt mới | `DeviceCardsViewModel.cs`, `DeviceTexts.cs` |
| Thử cài với chương trình phụ giả, chạy chương trình phụ thật một lần | `test-installer.ps1` mục 10, 11; `tests/AIchatREVIT.FakeSetupKey/` |
| Checklist thử tay | `docs/checklist-key-cai-dat.md` |

File trên máy khách (`%LocalAppData%\AIchatREVIT\thiet-bi\`): `chung-nhan-cai.json` (phong bì ký của lần nhập key đúng),
`da-xin-key.txt` (đã gửi email cho mã máy này); mã ngoại tuyến đạt thì lưu vào `trang-thai.json` như add-in. Gỡ cài đặt
không xoá các file này.

Số (bảng (c)): dạng key ở `InstallKey` (`DeviceFormats.cs`), chờ máy chủ `DeviceLimits.ServerTimeout`; hạn mức email và số
lần thử nằm ở máy chủ. Thêm một số kỹ thuật `DeviceLimits.SetupKeyWatchdog` = 60 giây (chương trình phụ tự thoát nếu kẹt).

### Quyết định tự chọn và lệch so với kế hoạch

- Liên hệ đi qua file `#include` (`/DKeyContactFile=`) thay vì `/DContactPhone=` trên dòng lệnh, để số 0 đầu số điện thoại
  chắc chắn được giữ.
- Bản `/DNeedKey` mà chương trình phụ báo "chưa nối": **chặn**.
- Máy có trạng thái đã ký **Disabled** trên đĩa: giấy chứng nhận cũ không được dùng, phải hỏi máy chủ.
- `trang-thai.json` `active` hay giấy chứng nhận: không gọi máy chủ.
- Mã ngoại tuyến chỉ nhận khi trạng thái trong mã là Active (Disabled: báo khoá; Chờ duyệt: báo mã không hợp lệ).
- Email chỉ được đánh dấu "đã gửi" khi máy chủ báo `daGui` / `daGuiTruocDo`; `chuaGui` thì lần sau gửi lại.
- Trang key chỉ hiện câu hướng dẫn "Bộ cài đã gửi yêu cầu…" khi máy chủ xác nhận đã gửi (nếu không câu đó sai).
- Nút "Thử lại" mang đúng chữ trong câu đã duyệt ("bấm Thử lại"). `{liên hệ}` ghép như `ChatTexts.ContactPhrase`.
- Ô nhập key trong khung chat chỉ ẩn nút mở; đường `nhapKey` trong mã còn nguyên.

### Câu không có trong bảng duyệt (dùng lại câu đang có)

- Máy chủ bận (`BAN`, và giới hạn máy mới của `xinCaiDat`): câu "Máy chủ quản lý đang bận hoặc đã nhận quá nhiều yêu cầu.
  Thử lại sau ít phút."
- Mã ngoại tuyến sai / hết hạn / cũ / của máy khác, không đọc được mã máy, chưa nối máy chủ: câu của khung chat.
- Trả lời không hợp lệ (sai chữ ký, sai máy, phát lại): dùng "Máy chủ quản lý chưa sẵn sàng. Liên hệ {liên hệ}." (câu
  đang có của khung chat nói "add-in bỏ qua", không hợp ở bộ cài).

### Test cũ đã sửa

| Bài | Trước → sau | Vì sao |
| --- | --- | --- |
| `InstallerTests.Setup_InstallsPerUser_WithoutAdminRights` | cấm `SaveString*` và `Exec` → đúng một `SaveStringsToUTF8File` vào `{tmp}` (kèm `DeleteFile`) và đúng một `Exec` chương trình phụ | bộ cài phải chạy chương trình phụ và đưa key qua file |
| `InstallerTests.Files_CopyEachRevitFolderRecursively_WithoutFileNames` | chỉ cho thêm dòng `HuongDan.txt` → cho thêm dòng `{#KeyHelperDir}\*` `dontcopy` và `#ifdef NeedKey` / `#endif` | đóng gói chương trình phụ |
| `DeviceChatTests.PendingMachine_ShowsTheLockCard_AndTheKeyUnlocksTheChat` | thẻ có nút "Nhập key", bấm nút rồi gõ → không có nút; gõ thẳng vào đường còn trong mã | C1 |

### Log của bộ cài

`SetupLogging=yes` ghi dòng lệnh của bộ cài, nên key truyền bằng `/KEYCAI=` nằm trong log ở `%TEMP%`. Không tránh được nếu
không tắt log. Key chỉ cho cài đúng một máy. Key gõ trong trang key và key đưa cho chương trình phụ không vào log.

### Chưa kiểm được

Inno Setup chưa biên dịch và phần Pascal chưa chạy (máy Linux); `test-installer.ps1`, `build.ps1 -Official` chưa chạy;
chương trình phụ net48 chỉ biên dịch, chưa chạy trên Windows; trang key bằng mắt (tỷ lệ phóng to); `SendMessage` WM_COPY
chép mã máy; phần mềm diệt virus; máy chủ Google thật; Revit thật.

Chặng 4 (test độc lập) đã biên dịch và chạy bộ cài trên wine, sửa một lỗi hiển thị: xem `key-cai-dat-test.md`.

## CI đủ (28/12/2026)

Lần chạy `52305188515` trên `rvt/key-cai-dat-test` @ `fb3b921`, lượt 1, cả 5 job đạt: Node 206; net48 6496 + 3; net8.0 6498 + 3;
net10.0 6499 + 3; thử cài thật đạt, gồm mục 10 (bộ cài có bước key với chương trình phụ giả) và mục 11 (chương trình phụ thật,
bản chưa nối, trả `NOT_CONNECTED`). Chưa ký số. File cài của lần này **chưa nối máy chủ, không có bước key, không đưa khách**.
Chưa kiểm: `build.ps1 -Official` trên GitHub, chương trình phụ nối máy chủ thật, các trang bộ cài trên Windows bằng mắt,
phần mềm diệt virus, Revit thật.

## Câu trang dữ liệu (29/12/2026)

Chủ dự án chọn đổi "cửa sổ Giới thiệu" thành "mục Giới thiệu trong Cài đặt" ở trang dữ liệu của bộ cài (cả bản thường và bản có bước key). Thêm bài canh `InstallerTests.DataPage_PointsToTheAboutSectionOfSettings`.
