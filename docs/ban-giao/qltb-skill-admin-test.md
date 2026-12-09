# Bàn giao — bước test phần D quản lý thiết bị: skill `Admin` gán theo máy (bước 17c)

*09/12/2026. Nhánh `rvt/qltb-skill-admin-test`, tách từ `origin/rvt/qltb-skill-admin` (`32d097a`); gộp
`origin/rvt/quy-tac-lam-viec` không đổi gì (đã có sẵn `290e327`). Agent test khác agent đã viết phần D. Chưa chạy trên Revit
thật, chưa nối máy chủ Google thật.*

## Tiến độ

| Bước | Kết quả |
| --- | --- |
| Rà mã phần D (máy chủ + add-in) theo `CLAUDE.md`, `spec.md` mục 7, `ke-hoach.md` phần D, `giao-thuc.md` mục 2.4, 5.5, 8 | xong, 2 lỗi (mục "Lỗi tìm được") |
| Thử phá (16 test mới), test lối tắt chạy cả ba nền | xong |
| Cấy lỗi: 24 chỗ ở máy chủ, 32 chỗ ở add-in | xong; 4 chỗ sống sót ở máy chủ → thêm 3 test; chỗ còn sống sót đều là lớp phòng thủ trùng (mục "Cấy lỗi") |
| Sửa lỗi, chạy lại đủ test, build bốn đời | xong |
| CI | xanh lần đầu, lần chạy `48345326272` trên `e3578c7` (mục "CI") |

## Đã kiểm gì

Đối chiếu từng yêu cầu:

| Yêu cầu | Kết quả | Test |
| --- | --- | --- |
| Chỉ nạp skill `Admin` khớp gói có chữ ký đúng mã máy (tên, SHA-256 các byte trên đĩa) | đạt | `AdminSkillTests` (sẵn có), `SavedList_EditedOnDisk_…` (file trạng thái bị sửa danh sách, giữ chữ ký cũ → không nạp gì) |
| File lạ / lối tắt trong `skills-admin\` bị bỏ qua, không ghi / xoá qua lối tắt | đạt | `AdminSkillFolder_DoesNotWriteOrDeleteThroughLinks` (nay cả ba nền), `SkillsAdminFolderItself_AsALink_…`, `DanglingLink_…` |
| Skill `Admin` chỉ tới Claude sau khi khách xem và bật | **lỗi nhỏ đã sửa** (lỗi 2) | `SkillRemovedWhileTheLibraryIsClosed_…`, `HiddenThenShownAgain_…` |
| Tin nhắn / thông báo từ máy chủ không vào lời gửi Claude | đạt (phần D không thêm đường nào; thẻ "Admin vừa thêm skill" chỉ hiện tên trên giao diện) | test phần B sẵn có, `AdminSkillText_NeverGoesIntoWhatTheAddinSends` |
| Sửa skill `Admin` rồi lưu tạo skill `You` mới, file `Admin` không đổi, không tải lại | đạt | `EditingAnAdminSkill_CreatesAYouSkill_…` |
| Giới hạn 20 skill / 40.000 ký tự / 400 KB, hai đầu khớp nhau | đạt | sẵn có + `TwentySkills_OneByOne_…` (đúng 20 lượt `goiSkill`, biên của `MaxSkillFetchRounds`) |
| Chữ ký không cho thêm quyền | đạt: skill `Admin` đi qua cùng `read_skill` và cổng an toàn như skill khác (test bước gộp giai đoạn 4, 5, 6) | — |
| Add-in chưa nối máy chủ không nạp skill nào | đạt | `NotConnected_LoadsNoAdminSkill_…`, `SavedList_…` (bản chưa nối đọc file trạng thái của bản đã nối) |
| Giới hạn riêng của `goiSkill` không lọt sang việc khác | đạt | `TheLargerGoiSkillLimit_AppliesOnlyToGoiSkillAnswers` (trạng thái / kích hoạt / key 135 KB bị bỏ; phong bì trạng thái giả làm goiSkill vấp loại việc; `ReadSaved` giữ 64 KB; goiSkill quá 256 KB bị bỏ) |
| `ReadSaved` không bao giờ nhận phong bì `goiSkill`; trả lời `goiSkill` không thay danh sách đã lưu | đạt | `ReadSaved_NeverAcceptsAGoiSkillEnvelope_…` (kể cả goiSkill có `may` khác chèn vào) |
| Phong bì cũ / sai nonce / sai mã máy / khoá khác | đạt | sẵn có (`SkillPackage_SignedByAnotherKey_…`, `ForgedSkillPackage_…`) |
| SHA-256 hay số byte lệch | đạt | `ByteCountOrHash_NotMatchingTheContent_WritesNothing` |
| Tên `..`, `../x`, ký tự lạ trong gói và `conLai` | đạt | `PackageItems_WithBadNames_…` |
| Hỏi nền và nút Kiểm tra lại cùng lúc | đạt: lượt sau nhận `Busy`, mỗi skill ghi một lần, không còn file tạm | `WhileSkillsDownload_AnotherCheck_IsBusy_…` |
| Máy chủ hứa "còn lại" mà không gửi | đạt: dừng ngay, không lặp | `TwentySkills_…` |
| Mã ngoại tuyến chỉ xoá, không tải | đạt | `OfflineCode_ListingANewSkill_DownloadsNothing_…` |
| File đang mở (Windows khoá file) | đạt: không ném lỗi, lần đồng bộ sau xoá được, không để file tạm | `FileHeldOpen_DoesNotThrow_…` (phần khoá file chỉ thật trên Windows / CI) |

Máy chủ (Node, bản giả dịch vụ Google): thêm 3 test vào `server/apps-script/test/skill.test.js` (danh sách skill chỉ cho máy
Active kể cả khi bị truyền nhầm; nửa cặp UTF-16 lẻ kiểu nửa sau / nửa đầu ở cuối; bảng gán 90–100 KB không vào bộ nhớ tạm).

Ghi nhận về máy chủ (không sửa, đúng thiết kế đã chốt): `goiSkill` không đòi gì ngoài mã máy và nonce, nên ai biết mã máy của
một máy Active đều tải được nội dung skill `Admin` của máy đó (giống `trangThai` cho biết trạng thái máy). Nội dung skill chỉ
là hướng dẫn vẽ; nếu chủ dự án coi đây là bí mật thì cần bàn thêm (vd ký yêu cầu bằng khoá riêng của máy) ở bản sau.

## Lỗi tìm được

| # | Lỗi | Mức | Sửa |
| --- | --- | --- | --- |
| 1 | Luật tên skill `Admin` và mã SHA-256 ở add-in dùng regex `…$`: trong .NET, `$` khớp cả trước dấu xuống dòng cuối chuỗi, nên tên `"nha-pho\n"` qua được `AdminSkillNames.IsValid`, trong khi kho Skill vẽ (`SkillNames.Check`) và máy chủ (`kiemTenSkill`, JavaScript) từ chối. Chỉ phong bì có chữ ký mới đưa tên tới đây và các bước sau vẫn chặn, nên không ghi được gì sai; nhưng hai luật lệch nhau. | thấp | `src/AIchatREVIT.Device/AdminSkills.cs`: `\z` thay `$` cho tên và SHA-256 |
| 2 | Skill `Admin` bị Xóa trên Sheet thì add-in xoá thư mục và báo kho Skill vẽ "quên đã xem / bật" **chỉ qua sự kiện** `Changed`. Nếu không ai nghe sự kiện lúc đó (kho Skill vẽ mở sau lần đồng bộ, vd MCP server không khởi động được nên kho chỉ mở khi mở khung chat), hoặc thư mục chỉ xoá được nửa chừng (xoá được `SKILL.md`, xoá thư mục lỗi: lần sau không còn báo tên đó), thì "đã xem / bật" còn nguyên trong `skills-settings.json`. Chủ dự án gán lại đúng nội dung cũ → skill tự bật và tới Claude mà khách không xem lại, trái quyết định 4 của phần D ("Xóa … gán lại thì phải xem lại"). | trung bình (hiếm gặp) | `SkillLibrary.ForgetAdminExcept` (mới): quên mọi skill `Admin` không có trong danh sách có chữ ký (kể cả skill Ẩn thì giữ); `AdminSkillBridge.Attach(library)` (mới) gọi nó khi kho mở và sau mỗi lần đồng bộ có đổi, rồi nạp lại kho; `SkillHost` dùng `Attach` thay cho đoạn nối tay. Không có danh sách (máy không Active, chưa nối) thì không quên gì. |

Ghi nhận ngoài phần D (không sửa, thuộc phần B): `DeviceReply.MessageId`, `MachineCode.Pattern`, `DeviceVersion.Pattern` cũng dùng
`$`; `DeviceVersion` dùng `\d` (khớp cả chữ số Ả Rập…). Dữ liệu đều từ phong bì có chữ ký hoặc máy tự tính nên không gây hại;
nên đổi `$` → `\z` và `\d` → `[0-9]` khi sửa phần B lần sau.

## Cấy lỗi

Mỗi lỗi sửa một chỗ trong mã, chạy test (máy chủ: toàn bộ test Node sau khi sinh lại `mot-file/MayChu.js`; add-in: nhóm
test `Device`, `Skills`, `Chat`), rồi trả mã như cũ. Script ở thư mục tạm của phiên, không commit.

**Máy chủ (`server/apps-script/src/`), 24 lỗi:** 20 bị bắt ngay. 4 sống sót → thêm test → 3 bị bắt:

| Lỗi | Trước | Sau |
| --- | --- | --- |
| S04 `dungPhanMay` gửi `may.skill` cho máy không Active khi được truyền danh sách | sống sót | bắt (test mới) |
| S19 nhớ tạm cả khi bảng quá 90.000 ký tự (dưới 100 KB của Google) | sống sót | bắt (test mới) |
| S24 nửa sau của cặp UTF-16 đứng lẻ lọt kiểm nội dung | sống sót | bắt (test mới) |
| S20 `tinhChoMay_` đọc trang Gán skill cả khi máy không Active | sống sót | sống sót: tương đương, `dungPhanMay` đã bỏ danh sách của máy không Active (S04 giờ có test); chỉ tốn thêm một lần đọc Sheet |

Bị bắt: gửi skill Ẩn, bỏ kiểm sha256 khi gửi, goiSkill cho máy không Active, dòng trên thắng, Xóa vẫn vào danh sách, 21
skill, quá 400 KB, tên thiết bị Windows, `name:` khác Tên, tên xin không kiểm, goiSkill không cần nonce, không chia gói, đếm
byte cặp thay thế sai, độ dài gấp đôi, ký tự điều khiển, sửa nội dung không tăng Phiên bản, ô Hành động trống không là Thêm,
gửi skill của máy khác, goiSkill ghi Nhật ký, description quá dài.

**Add-in, 32 lỗi:** 25 bị bắt (có 3 lỗi chỉ bị bắt nhờ test mới: D18 `ForgetAdminExcept` không quên gì, D21 / D31 regex
quay về `$`). 7 sống sót, đều là lớp phòng thủ trùng (bỏ một lớp thì lớp khác vẫn chặn, hành vi không đổi):

| Lỗi | Vì sao tương đương |
| --- | --- |
| D01 bỏ kiểm "Ẩn" khi ghi gói | skill Ẩn không bao giờ được xin, và chỉ ghi skill có trong danh sách tên đã xin |
| D03 bỏ kiểm "tên có được xin" | nội dung vẫn phải khớp SHA-256 và số byte của danh sách có chữ ký: ghi lại đúng nội dung đã có |
| D10 `AdminSkills` bỏ cờ "phong bì hỏng" | phong bì hỏng thì `_saved` đã là null |
| D11 `AdminSkills` bỏ kiểm `IsActive` | bản chưa nối không đọc file trạng thái (`Reload` dừng sớm) |
| D19 `ForgetAdmin` không quên gì | `Attach` gọi `ForgetAdminExcept` sau mỗi lần đồng bộ có đổi (sửa lỗi 2) |
| D28 đồng bộ cả khi trả lời `Ok` mà không có `may` | máy chủ luôn gửi `may` với trả lời `Ok` của trạng thái / kích hoạt / key |
| D32 mã ngoại tuyến không báo tên đã xoá | danh sách đổi nên cầu nối vẫn báo nạp lại, và `ForgetAdminExcept` quên skill đã xoá |

Hai test bảo đảm hành vi của D10, D11 vẫn được thêm (`SavedList_EditedOnDisk_OrReadByAnUnconnectedBuild_…`).

## Test lối tắt trên ba nền (việc 3)

`AdminSkillFolder_DoesNotWriteOrDeleteThroughLinks` trước nằm trong `#if NET` (net48 ít hơn 1 test) và trên Windows tự bỏ qua
nếu không tạo được symlink. Nay bỏ `#if`, chạy cả net48, net8.0, net10.0: trên Windows **bắt buộc** tạo junction bằng
`mklink /J` (`AdminSkillLinks.MakeDirectoryLink`, dùng lại `SkillHardeningTests.Mklink` của giai đoạn 7, nay `internal`);
trên Linux / Mac dùng symlink. Thêm hai trường hợp: cả thư mục `skills-admin\` là lối tắt, và lối tắt trỏ tới thư mục đã xoá.

## Kết quả build và test (máy cloud, sau lần sửa cuối)

| Lệnh | Kết quả |
| --- | --- |
| `node --test "server/apps-script/test/*.test.js"` | 139/139 (136 + 3 mới) |
| `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0) | 1259/1259 (1243 + 16 mới) |
| `dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024/2025/2026/2027 -p:EnableWindowsTargeting=true` | đạt cả bốn, 0 cảnh báo |
| `dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true -p:EnableWindowsTargeting=true` | đạt (net48, net8.0, net10.0), 0 cảnh báo |
| `dotnet build tests/AIchatREVIT.UiSnapshot -c Release -p:EnableWindowsTargeting=true` | đạt |

Máy cloud: .NET SDK 10.0.405, Node 22; net48 và net8.0 chỉ biên dịch được ở đây. Số test dự kiến trên CI: net48 1259 (trước
1242: +16 test mới, +1 test lối tắt nay chạy cả net48), net8.0 1259, net10.0 1259.

## CI

Đọc bằng `gh api` (không đăng nhập thêm). Một lần chạy, không phải sửa theo CI:

| Lần chạy | Commit | Kết quả | Ghi chú |
| --- | --- | --- | --- |
| `48345326272` | `e3578c7` | **xanh** | Node 139/139; .NET net48 1259/1259, net8.0 1259/1259, net10.0 1259/1259 (test lối tắt `skills-admin` chạy thật bằng junction ở cả ba nền); build bốn đời; bộ cài `AIchatREVIT-Setup-0.0.1.exe` đóng gói được, thử cài `RESULT: all checks passed.`; chụp ảnh giao diện `exit=0`, 32 ảnh |

Commit bàn giao này chỉ sửa tài liệu nên CI không chạy lại (`paths-ignore`); kết quả trên là của commit mã cuối `e3578c7`.

## Con số chờ chủ dự án duyệt

Bước này không thêm con số nào khách gặp. Các số của phần D giữ như bàn giao `qltb-skill-admin.md` (độ dài tên skill 64 vẫn
chờ duyệt). Số trong test (cỡ bảng thử 93.000 ký tự, chờ 10 giây) là số kỹ thuật.

## Quyết định tự chọn

1. **Quên "đã xem / bật" theo danh sách có chữ ký** (lỗi 2): kho Skill vẽ quên mọi skill `Admin` không còn trong danh sách
   (skill Ẩn vẫn trong danh sách nên giữ: Ẩn rồi Thêm lại không phải xem lại, như quyết định 4 của phần D). Không có danh sách
   (máy không Active, chưa nối, file trạng thái hỏng) thì không quên gì: mở lại Active thì dùng tiếp như quyết định 6.
   Rẻ, an toàn (chỉ làm khách xem lại nhiều hơn chứ không ít hơn), đổi lại được (bỏ lời gọi trong `AdminSkillBridge.Attach`).
2. **Không sửa các regex `$` của phần B** (ghi nhận ở trên), để không đụng phần đã test xong ngoài phạm vi bước này.
3. **Không đổi thiết kế `goiSkill` chỉ cần mã máy** (ghi nhận ở trên): thiết kế đã chốt ở bước 17b; đổi là việc của chủ dự án.

## Chưa kiểm được

- Chưa chạy trên Revit thật (cả bốn đời), chưa xem thẻ "Admin vừa thêm skill" bằng mắt.
- Chưa nối máy chủ Google thật (Sheet, `CacheService`, bộ kích hoạt sửa ô, thời gian trả lời `goiSkill` lớn).
- Phần khoá file khi file đang mở và junction chỉ kiểm thật trên CI Windows.

## Việc chỉ chủ dự án làm được

- Thử tay phần D của `docs/checklist-qltb.md` (không đổi ở bước này; lỗi 2 không tái hiện được bằng tay theo cách thường, đã có
  test tự động).
- Duyệt độ dài tên skill 64 (từ bước 17b).

## Thời gian

Khoảng 2,5 giờ (ước lượng, không xem được số token chính xác). Tốn nhất: hai lượt cấy lỗi (mỗi lỗi ở add-in phải build lại,
khoảng 1–1,5 phút một lỗi, 32 lỗi).
