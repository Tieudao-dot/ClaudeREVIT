# Bàn giao — quản lý thiết bị phần D: skill `Admin` gán theo máy (bước 17b)

*09/12/2026. Nhánh `rvt/qltb-skill-admin`, tách từ `origin/rvt/qltb-test` (`bb8f407`), đã gộp `origin/rvt/quy-tac-lam-viec`
(`290e327`, commit gộp `3e4e872`). Làm theo `CLAUDE.md` mục "Quản lý thiết bị" (đoạn skill `Admin`), `spec.md` mục 7,
`ke-hoach.md` phần D. Chưa chạy trên Revit thật, chưa nối máy chủ Google thật.*

## Tiến độ

| Bước | Commit | Kết quả |
| --- | --- | --- |
| Mở bước, chép bảng tiến độ chuỗi | `c9555d2` | — |
| Máy chủ + giao thức (`giao-thuc.md` mục 2.4, 5.5) | `059c71e` | Node 136/136 |
| Add-in (Device, Skills, Chat.Core, Addin) + test | `c69ad3e` | .NET 1243/1243 (net10.0); build bốn đời Revit đạt; `AllTestFrameworks` biên dịch đạt |
| Tài liệu (hướng dẫn chủ dự án, checklist, README, tổng quan, CLAUDE.md, bàn giao này) | xem `git log` | — |
| Sửa hai test đo thời gian đỏ oan trên CI (lượt sửa 1, 2 theo CI) | `5cc6fea`, `9628777` | .NET 1243/1243 (net10.0) |
| Kết quả CI | `9628777` | xanh, lần chạy `48336113789` (xem mục "CI") |

## Đã làm

### Giao thức (viết trước, `docs/quan-ly-thiet-bi/giao-thuc.md`)

- **Mục 5.5 `may.skill`**: phong bì trạng thái (có chữ ký) chỉ mang **danh sách** `[{ten, sha256, byte, an}]`. `null` = không có
  thông tin (máy không Active): add-in không xoá gì, không nạp skill `Admin` nào. `[]` = không gán gì: xoá hết. Có các bước
  add-in bắt buộc (nạp, ghi, xoá, xem rồi mới bật).
- **Mục 2.4 `goiSkill`**: việc mới, có nonce, thân chỉ `{v, viec, maMay, nonce, ten:[…]}` (không tên máy, user, phiên bản).
  Trả lời là phong bì thường `loai:"goiSkill"`, `may:null` (không thay trạng thái đã lưu), thêm `goiSkill:[{ten, sha256,
  noiDung}]` và `conLai:[…]`. Máy chủ chỉ trả skill của chính máy đó, máy Active, không Ẩn, nội dung còn khớp `sha256`.
- Mã ngoại tuyến (mục 8) mang cả danh sách: máy offline giữ skill đã tải, xoá skill bị bỏ gán, không tải thêm.
- Không đổi số `v` (chỉ thêm trường và việc).

### Cách giải chuyện 400 KB

Phong bì chính đang giới hạn 64 KB (`DeviceLimits.MaxResponseChars`), lớp tải đọc tối đa 256 KB, file trạng thái tối đa
256 KB. Nhét 400 KB nội dung vào phong bì chính thì phải nới cả ba và file trạng thái phình to (mỗi lần mở Revit phải kiểm
chữ ký trên 530 KB base64). Cách chọn:

1. Phong bì chính chỉ mang danh sách (20 mục × khoảng 110 ký tự): giới hạn 64 KB và file trạng thái giữ nguyên.
2. Nội dung đi bằng `goiSkill` riêng, có chữ ký và nonce; máy chủ chia gói: mỗi trả lời chứa skill theo thứ tự xin cho tới
   160 KB JSON (luôn ít nhất một skill). Một skill tối đa 40.000 ký tự ≤ 120 KB UTF-8 ≤ 160 KB sau JSON, nên phong bì base64
   luôn dưới 256 KB = giới hạn lớp tải đang có (`MaxResponseChars × 4`). Add-in chỉ nới riêng cho `goiSkill`
   (`MaxSkillResponseChars` = 256 K ký tự); việc khác giữ 64 KB.
3. Add-in ghi nguyên byte UTF-8 máy chủ gửi vào `SKILL.md`, nên kiểm lại bằng SHA-256 các byte trên đĩa so với danh sách
   trong phong bì đã lưu (kiểm lại chữ ký mỗi lần đọc). Không cần lưu nội dung trong file trạng thái.

### Máy chủ (`server/apps-script/`)

- `src/Skill.js` (mới): dựng trang **Skill** (Tên, Phiên bản, Nội dung SKILL.md, Ghi chú) và **Gán skill** (Mã máy, Tên
  skill, Hành động, Ghi chú) với danh sách chọn; đọc hai trang (nhớ tạm 60 giây, quá 90.000 ký tự thì không nhớ); sửa ô
  Nội dung thì Phiên bản tăng và Nhật ký ghi "Sửa nội dung skill"; ô Ghi chú ghi `OK (… KB)` / `LỖI: …` / `Không gửi: …`;
  `goiSkill_` không ghi gì lên Sheet; menu **Kiểm tra trang Skill** (`kiemTraSkill` trong `ChayTay.js`); Kiểm tra máy chủ
  kiểm thêm trang Skill.
- `src/ThuVien.js`: hàm thuần `kiemTenSkill` (khớp `SkillNames.Check` của add-in), `kiemNoiDungSkill` (phần đầu `---`,
  `name:` trùng Tên, `description:` 1–1.024 ký tự, có thân, ≤ 40.000 ký tự, không ký tự điều khiển, không nửa cặp lẻ),
  `ganSkillChoMay` (dòng dưới thắng, Xóa và dòng sai không vào), `dungDanhSachSkill` (20 skill / 400 KB, skill gán trước
  được giữ), `chiaGoiSkill`, `doDaiUtf8`; `dungPhanMay` thêm `skill`; `kiemYeuCau` nhận `goiSkill`.
- `src/CauHinh.js`: khối `skill` (số khách gặp + số kỹ thuật), tên hai trang, chữ Hành động, cột.
- `mot-file/MayChu.js` sinh lại (mười file).
- Test `test/skill.test.js` (14 test): luật tên, độ dài UTF-8, nội dung, gán theo máy, giới hạn, chia gói, đường thật
  doPost → phong bì (mở bằng `node:crypto` như add-in) → `goiSkill`, máy chưa Active / Disabled / máy khác không lấy được nội
  dung, Ghi chú lỗi, gói 400 KB lấy đủ bằng nhiều lần xin và mỗi trả lời dưới 256 KB, nhớ tạm.

### Add-in

- `src/AIchatREVIT.Device/AdminSkills.cs` (mới): `AdminSkillInfo`, `AdminSkillContent`, `IAdminSkillStore`,
  `AdminSkillNames` (luật tên giống `SkillNames`), `AdminSkillFormat` (đọc `may.skill`: mục sai bỏ, trùng giữ mục đầu, dừng ở
  20 mục / 400 KB; đọc `goiSkill`, `conLai`), `AdminSkillSync` (xoá skill bỏ gán → tìm skill thiếu / file khác SHA-256 →
  `goiSkill` tối đa 20 lượt; chỉ ghi khi tên có trong danh sách, không Ẩn, `sha256` trùng, số byte trùng, SHA-256 tính lại
  trùng).
- `DeviceService`: `AdminSkills` (danh sách của phong bì đã lưu, kiểm lại chữ ký), `DeviceServiceOptions.AdminSkillStore`;
  đồng bộ sau mỗi lần hỏi trạng thái có `may` (lỗi đồng bộ không đổi kết quả lần hỏi, chỉ ghi `LastProblem`), và khi dán mã
  ngoại tuyến (chỉ xoá, không gọi mạng). `EnvelopeReader.ReadResponse` dùng giới hạn riêng cho `goiSkill`; `DeviceReply`,
  `DeviceRequest.BuildSkillPackage`, `DeviceLimits` (#17–19 và số kỹ thuật).
- `src/AIchatREVIT.Skills/AdminSkillSource.cs`: `AdminSkillFolder` (mới) ghi `skills-admin\<tên>\SKILL.md` (kiểm tên, cỡ,
  SHA-256, nội dung đọc được thành skill hợp lệ, không qua lối tắt, thay nguyên file), xoá skill bỏ gán (chỉ `SKILL.md` và
  file tạm của add-in, xoá thư mục nếu trống; thư mục tên sai, lối tắt, file lạ để yên). Lệnh ghi đĩa nằm ở hai hàm
  `internal` mới của `SkillFileStore` (giữ luật "chỉ `SkillFileStore.cs` ghi đĩa"). `VerifiedAdminSkillFolder` nay so SHA-256
  **các byte trên đĩa** (trước so bản chuẩn hoá `ContentSha256`): sửa một byte, thêm BOM, đổi xuống dòng là không nạp.
  `SkillLibrary.ForgetAdmin`: skill bị Xóa thì quên "đã xem", "bật".
- `src/AIchatREVIT.Chat.Core/Device/AdminSkillBridge.cs` (mới): nối hai bên; báo kho Skill vẽ nạp lại chỉ khi file đổi hay
  danh sách đổi.
- `src/AIchatREVIT.Addin/DeviceHost.cs`, `SkillHost.cs`: bản đã nối máy chủ dùng `VerifiedAdminSkillFolder` với danh sách có
  chữ ký; bản chưa nối giữ `NoAdminSkills` (không nạp skill Admin nào).
- Khung chat: thẻ **"Admin vừa thêm skill"** ở đầu khung chat (`ChatPane.xaml`, `ChatViewModel.ShowAdminSkillCard`,
  `OpenAdminSkillsCommand`): chỉ tên skill; nút **Xem** mở mục Skill vẽ và hộp xem skill; mục Skill vẽ đang mở thì thẻ có sẵn
  trong mục đó thay chỗ. Skill mới / vừa đổi: tắt, chưa tới Claude cho tới khi khách xem và bật (giai đoạn 5 đã làm phần
  này trong `SkillLibrary`).
- Test `tests/AIchatREVIT.Tests/Device/AdminSkillTests.cs` (33 test) và một test thẻ trong
  `Skills/SkillsPanelViewModelTests.cs`; sửa `SkillHardeningTests.Production_SkillHost_…` theo cách nối mới. Máy chủ giả
  (`DeviceTestKit.cs`) trả `goiSkill` như máy chủ thật.

Danh sách test của `ke-hoach.md` phần D đều có: tên sai (12 dạng, kể cả `../`, `..\`, `C:\`, tên thiết bị Windows), thoát
đường dẫn, file khác `SKILL.md` / thư mục lạ bị bỏ qua, quá giới hạn (20 / 400 KB / 40.000 / file quá cỡ), chữ ký sai (khoá
khác ký cả phong bì trạng thái lẫn riêng `goiSkill`), máy khác, phát lại nonce, sai loại; không ghi ngoài `skills-admin\`;
skill `Admin` chưa bật không có trong `list_skills`. Thêm: lối tắt (symlink, chạy trên .NET 8 / 10), file sửa tay trên đĩa,
Ẩn / Xóa / gán lại, mã ngoại tuyến, lỗi đồng bộ không đổi kết quả hỏi trạng thái, số giới hạn hai đầu khớp nhau.

### Tài liệu

`docs/quan-ly-thiet-bi/huong-dan-chu-du-an.md` (mục 10.4 hai trang mới, 11.7 giới hạn, 11.8 gán skill, chỗ dễ sai, không bao
giờ làm; mười file), `docs/checklist-qltb.md` (phần D, 15 bước), `server/apps-script/README.md`, `README.md`,
`docs/tong-quan.md`, `CLAUDE.md` (mục "Build và test").

## Đã kiểm thế nào

| Lệnh | Kết quả |
| --- | --- |
| `node --test "server/apps-script/test/*.test.js"` | 136/136 (122 cũ + 14 mới) |
| `dotnet test tests/AIchatREVIT.Tests -c Release` (Linux, net10.0) | 1243/1243 (1209 cũ + 34 mới) |
| `dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024/2025/2026/2027 -p:EnableWindowsTargeting=true` | đạt cả bốn, 0 cảnh báo |
| `dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true -p:EnableWindowsTargeting=true` | đạt (net48, net8.0, net10.0) |
| `dotnet build tests/AIchatREVIT.UiSnapshot -c Release -p:EnableWindowsTargeting=true` | đạt |

Máy cloud: .NET SDK 10.0.405, Node 22; test net48 và net8.0 chỉ biên dịch được ở đây (CI Windows chạy thật).

## CI

Đọc bằng `gh api` (không đăng nhập thêm). Ba lần chạy, hai lượt sửa theo CI (giới hạn 3):

| Lần chạy | Commit | Kết quả | Ghi chú |
| --- | --- | --- | --- |
| `48332797356` | `c69ad3e` | đỏ | net8.0: 1242/1243, `ClaudeCodeBackendTests.LongSilence_ShowsStillWaitingNotice` (thông báo "vẫn đang chờ" chưa kịp hiện trong 600 ms cố định khi máy CI bận). Không liên quan phần D. Sửa ở `5cc6fea`: Claude giả im lặng tới khi thông báo hiện (tối đa 10 giây), không hiện thì test vẫn đỏ |
| `48334627400` | `5cc6fea` | đỏ | net8.0: 1242/1243, `McpServerHardeningTests.IdleConnections_AreCut_AndTheServerRecovers` (server chưa nhận xong hai kết nối im lặng sau 200 ms nên trả 200 thay vì 503). Không liên quan phần D. Sửa ở `9628777`: dò bằng `ping` (không chạy lệnh) tới khi thấy 503, hạn nhận trong test nới 1 → 3 giây |
| `48336113789` | `9628777` | **xanh** | Node 136/136; .NET net48 1242/1242, net8.0 1243/1243, net10.0 1243/1243; build bốn đời; bộ cài `AIchatREVIT-Setup-0.0.1.exe` đóng gói được; thử cài / cài đè / gỡ / cài lại đạt; thử cổng 127.0.0.1, thử PDF, chụp ảnh giao diện đều đạt |

Hai test đỏ oan đã có từ trước bước này (chờ một khoảng thời gian cố định); sửa chỉ trong `tests/`, không đổi mã add-in.
Commit bàn giao này chỉ sửa tài liệu nên CI không chạy lại (`paths-ignore`); kết quả trên là của commit mã cuối `9628777`.

## Con số chờ chủ dự án duyệt

Ba số khách gặp là cột "Đề xuất" của `ke-hoach.md` mục 6 mà chủ dự án đã duyệt 09/12/2026 ("Làm theo đề xuất"); ghi lại để
dễ đổi. Một số do bước này chọn, cần duyệt:

| Con số | Giá trị | Ở đâu | Khách / chủ dự án thấy gì | Nguồn |
| --- | --- | --- | --- | --- |
| Số skill `Admin` mỗi máy (kể cả Ẩn) | 20 | `CAU_HINH.skill.soSkillMoiMay`, `DeviceLimits.MaxAdminSkills`, `SkillLimits.MaxAdminSkills` | skill thứ 21 ghi "Không gửi" | #17, đã duyệt |
| Độ dài một skill | 40.000 ký tự | `CAU_HINH.skill.doDaiSkill`, `DeviceLimits.MaxAdminSkillChars` | Ghi chú `LỖI` khi dài hơn | #18, đã duyệt |
| Tổng cỡ skill của một máy | 400 KB (byte UTF-8) | `CAU_HINH.skill.tongGoiSkillKB`, `DeviceLimits.MaxAdminSkillTotalBytes` | skill gán sau ghi "Không gửi: … quá 400 KB" | #19, đã duyệt |
| Độ dài tên skill | 64 ký tự | `CAU_HINH.skill.doDaiTenSkill`, `DeviceLimits.AdminSkillNameMaxLength` | Ghi chú `LỖI` khi dài hơn | **mới, cần duyệt** (spec ghi 58; xem Quyết định tự chọn) |
| Độ dài dòng description | 1.024 ký tự | `CAU_HINH.skill.doDaiMoTa` (= `SkillLimits.MaxDescriptionChars` của giai đoạn 5) | Ghi chú `LỖI` khi dài hơn | theo giai đoạn 5 (số của giai đoạn 5 vẫn đang chờ duyệt) |

Số kỹ thuật (khách không thấy): mỗi trả lời `goiSkill` tối đa 160 KB JSON skill (`goiMotLanKB`); add-in đọc trả lời
`goiSkill` tới 256 K ký tự (`MaxSkillResponseChars`), tối đa 20 lượt `goiSkill` mỗi lần đồng bộ, một mục danh sách tối đa
120.000 byte; máy chủ nhớ tạm hai trang 60 giây (`nhoGiay`), không nhớ khi quá 90.000 ký tự.

## Quyết định tự chọn

1. **Danh sách trong phong bì, nội dung qua `goiSkill`** (mục "Cách giải chuyện 400 KB"). Rẻ, giữ nguyên giới hạn phong bì
   và file trạng thái; đổi lại được (thêm trường, không đổi `v`).
2. **Skill `Admin` đổi nội dung thì khách phải xem lại trước khi bật lại** (giữ cách giai đoạn 5 đã làm). `ke-hoach.md` Đ9
   có ý "đã bật thì bản sửa áp dụng ngay"; tớ chọn chặt hơn vì `CLAUDE.md` ghi nội dung skill `Admin` chỉ tới Claude "sau khi
   khách đã xem và bật". Đổi lại: bỏ `NeedsReview` khi chỉ đổi nội dung trong `SkillLibrary.Rebuild`.
3. **Tên skill tối đa 64 ký tự** (spec ghi 58): khớp `SkillLimits.MaxNameLength` của giai đoạn 5, để tên nào máy chủ nhận thì
   add-in cũng nhận và ngược lại. Đổi lại: sửa cả ba chỗ (test `Limits_Match…` buộc khớp).
4. **Ẩn** = vẫn trong danh sách với `an:true`: file giữ trên máy, không nạp, không tải; chọn lại Thêm là hiện lại ngay.
   **Xóa** (hoặc xoá dòng gán, xoá skill, skill lỗi) = không còn trong danh sách: add-in xoá thư mục và quên "đã xem / bật",
   gán lại thì phải xem lại. Ô Hành động trống = Thêm. Nhiều dòng cùng máy và skill: dòng dưới thắng.
5. **Skill Ẩn vẫn tính vào 20 skill / 400 KB** (file vẫn nằm trên máy).
6. **Máy không Active (`may.skill` null): không nạp skill `Admin` nào, không xoá file** (mở lại Active thì dùng lại, không
   tải lại). Bản add-in chưa nối máy chủ: không nạp skill `Admin` nào (như giai đoạn 5).
7. **Mã ngoại tuyến mang danh sách** (thêm khoảng 150 ký tự mỗi skill): máy offline xoá được skill bị bỏ gán; không tải được
   skill mới (không mạng).
8. **Nội dung sai chuẩn thì add-in không ghi** (phần đầu hỏng, description quá dài…), dù chữ ký đúng: lần hỏi sau thử lại.
   Máy chủ kiểm cùng luật nên bình thường không xảy ra.
9. **Thẻ "Admin vừa thêm skill" ở đầu khung chat chỉ có nút Xem** (mở mục Skill vẽ và hộp xem); nút Bật nằm trong thẻ của mục
   Skill vẽ như giai đoạn 5. Thẻ ẩn khi mục Skill vẽ đang mở để không hiện hai thẻ giống nhau.
10. **Đồng bộ chạy trong cùng lượt hỏi trạng thái** (trong khoá "đang hỏi"): bấm Kiểm tra lại có thể lâu hơn khi đang tải
    skill (tối đa 20 lượt × 15 giây trong trường hợp xấu nhất mạng chậm; bình thường 1 lượt).
11. **Thư mục `skills-admin\` ở `%AppData%` (roaming)** theo giai đoạn 5, còn danh sách nằm trong file trạng thái ở
    `%LocalAppData%`: máy dùng hồ sơ roaming thì máy khác thấy file nhưng không nạp (danh sách của máy đó khác) và lần đồng bộ
    của máy đó sẽ xoá / ghi theo danh sách của mình. Chấp nhận (cùng một máy là một máy tính, Đ5).
12. Đọc / ghi file `skills-admin\` không chạy trên luồng giao diện: đồng bộ ở luồng nền của lần hỏi; kho Skill vẽ nạp lại khi
    có thay đổi.

## Chưa kiểm được

- Chưa chạy trên Revit thật (cả bốn đời), chưa xem thẻ bằng mắt (sáng / tối, 150%).
- Chưa nối máy chủ Google thật: Sheet thật (danh sách chọn, định dạng chữ của ô, ô dài 40.000 ký tự), `CacheService` thật
  (giới hạn 100 KB mỗi giá trị theo tài liệu Google, mã đã chừa: không nhớ khi quá 90.000 ký tự), bộ kích hoạt sửa ô
  trên hai trang mới, thời gian trả lời `goiSkill` lớn.
- Thư mục lối tắt kiểu junction của Windows với `AdminSkillFolder`: test symlink chạy trên Linux; trên Windows test bỏ qua
  nếu không tạo được symlink (cần Developer Mode). Kiểm lối tắt dùng chung `SkillFileStore.PassesThroughLink` đã có test
  junction ở giai đoạn 5.
- Ảnh giao diện của thẻ mới chưa có (chương trình `UiSnapshot` chưa dựng dữ liệu mẫu cho thẻ này).

## Việc chỉ chủ dự án làm được

- Sau khi đã dựng máy chủ: dán đè `MayChu.js` mới (hướng dẫn mục 13.5), chạy **Kiểm tra máy chủ** một lần để có hai trang mới.
- Thử tay phần D của `docs/checklist-qltb.md` (cần bản add-in đã điền link web app và khoá công khai).
- Duyệt độ dài tên skill 64 (bảng trên) và quyết định 2 (xem lại khi skill đổi).

## Ghi chú cho bước test 17c

- Chỗ nên thử phá: `AdminSkillSync.FetchAsync` (đối chiếu danh sách), `AdminSkillFolder.Write` / `RemoveExcept` (lối tắt,
  thư mục tạm, file đang mở trên Windows), `EnvelopeReader.ReadResponse` với `goiSkill` (giới hạn riêng không được lọt sang
  việc khác), `ReadSaved` không bao giờ nhận phong bì `goiSkill` (`may:null`).
- `DeviceService` đồng bộ trong khoá `_busy`: lần hỏi nền và nút Kiểm tra lại chạy cùng lúc thì một bên nhận `Busy`.
- `AdminSkillBridge.VerifiedSkills` gọi `DeviceService.AdminSkills` → đọc lại file trạng thái mỗi lần kho Skill vẽ nạp lại.
- Máy chủ: `skill.test.js` dùng `may.tt.boNho` của bản giả; `gia-lap.js` nay ném lỗi khi giá trị nhớ tạm quá 100 KB như Google.
- Chưa chạy cấy lỗi cho phần D.

## Thời gian

Khoảng 3 giờ làm việc thực (ước lượng, không xem được số token chính xác). Tốn nhất: đọc lại mã giai đoạn 5 và phần B để
nối đúng chỗ, và viết test đường thật hai đầu.
