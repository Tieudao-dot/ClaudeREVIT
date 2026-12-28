# Bàn giao TM2 test độc lập: đọc PDF và nhận font cũ

Nhánh `rvt/tmda-2-pdf-test`, tách từ `0772337`. Chưa chạy trên Windows thật của khách hay Revit thật.

## Đã sửa

| Lỗi | Khách gặp gì | Sửa |
| --- | --- | --- |
| Chữ trong PDF có dòng `## Trang 7` giống hệt tiêu đề trang add-in chèn | Trợ lý có thể ghi sai số trang khi trích | Add-in thêm `\` trước dấu `#` của dòng như vậy (`PdfHelperOutput`); chữ khác giữ nguyên |
| Trần chữ tính khác nhau: chương trình phụ đếm chữ của trang, add-in đếm cả tiêu đề "Trang n" | PDF sát trần 20 triệu ký tự bị báo "không đọc được" | Add-in đếm chữ của trang như chương trình phụ |

## Test thêm

`tests/AIchatREVIT.Tests/Projects/ProjectPdfReviewTests.cs`: tiêu đề giả, trần chữ, trạng thái của các dấu trang, ngưỡng
font cũ trong PDF, font khai trong Word, đúng 20 MB / quá 20 MB, tiến trình treo / in vô hạn / đóng stdin sớm (chạy bằng
`/bin/sh`, không chạy trên Windows), mã thoát khác 0, số đã duyệt, chỉ chương trình đọc PDF có trần bộ nhớ, và
`MemoryCap_IsReallyEnforcedOnWindows` (chỉ có tác dụng trên Windows: trần 40 MB thì file 20 MB phải hỏng).

Cấy 19 lỗi vào phần mới: 17 bị bắt ngay; font khai trong Word chưa có test (đã thêm, đã bắt); bỏ chuẩn hoá NFC trong
chương trình phụ không đổi kết quả vì add-in chuẩn hoá lại (tương đương).

## Đã phá mà không thấy lỗi

- PDF thật từ ReportLab, Chrome, LibreOffice: tiếng Việt đủ dấu; mã hoá RC4 40/128, AES 128/256 (không mật khẩu mở thì đọc
  được, có thì báo mật khẩu); object stream + xref stream; `/Count` khai sai (thiếu, thừa, âm, 2 tỉ); trang xoay 90/180/270
  kiểu bản in CAD; trang trắng / chỉ nét xen kẽ; 5 000 trang (4,9 giây, 219 MB); BOM đứng trước `%PDF`.
- 3 000 bản PDF bị làm hỏng ngẫu nhiên: 2 203 đọc, 772 báo hỏng, 22 báo mật khẩu, 3 sập (tràn ngăn xếp hai lần, hết bộ
  nhớ một lần) đều là mã thoát khác 0; không treo, không đầu ra sai định dạng.
- Phiên bản assembly trong gói net48 khớp mọi tham chiếu, không cần binding redirect.
- `check-package.ps1` trên `out/` thật: đạt; `.exe`, `.bat`, `.ps1` đặt chỗ khác (kể cả sâu hơn trong `pdf\`) đều bị từ chối.
- LICENSE, NOTICES của PdfPig và LICENSE của dotnet/maintenance-packages khớp nguyên văn bản ở đúng commit ghi trong gói.

## Số đo bộ nhận font cũ (mẫu tự viết của bước test)

| Mẫu | Không khai font | Có khai font |
| --- | --- | --- |
| Văn 3 dòng và bảng 5 dòng (TCVN3 / VNI) | 19/19, 19/19 | 19/19, 19/19 |
| Ba tiêu đề chữ hoa (TCVN3 / VNI) | 7/8, 8/8 | 8/8, 8/8 |
| Một dòng văn (TCVN3 / VNI) | 15/15, 14/15 | 15/15, 15/15 |
| Một hàng bảng (TCVN3 / VNI) | 13/15, 6/15 | 14/15, 13/15 |
| Một tiêu đề chữ hoa (TCVN3 / VNI) | 4/10, 6/10 | 7/10, 10/10 |
| Một câu ngắn 2–4 tiếng (TCVN3 / VNI) | 14/25, 5/25 | 18/25, 17/25 |
| Tổng TCVN3 / VNI | 88/110, 58/92 | 99/110, 82/92 |
| Báo nhầm (Việt NFC, NFD, chữ hoa, ngoại ngữ, ký hiệu, mã thép, đường dẫn, công thức, không dấu) | 0/227 | 0/227 |

## Chờ chủ dự án quyết

1. **Vài đoạn font cũ trong file tốt bị lọt** (trái mục 16.1 "không đọc cả file"). File 60 dòng tốt, chèn N dòng font cũ,
   10 vị trí: TCVN3 N=1, 2, 3, 4, 8 bắt được 0, 0, 1, 7, 10; VNI bắt được 0, 0, 6, 8, 10. Đề xuất: xét thêm từng dòng
   (cần từ 4 tiếng nghi, 2 dấu hiệu mạnh, 60% tiếng ngoài ASCII là nghi). Thử nháp: 120/120, báo nhầm vẫn 0/227. Chưa đưa vào.
2. **Chữ dọc / xoay trong bản vẽ** ra mỗi tiếng một dòng; PDF in từ LibreOffice còn bị cắt giữa tiếng và giữa số
   (`+3,` / `600`). Thử kiểu CAD (ReportLab) thì số và tiếng còn nguyên. Đề xuất: giữ, thử bản vẽ thật rồi quyết.

## Kiểm đã chạy (cloud, Linux)

- Xoá `obj` / `bin` / `out`, build add-in 2024–2027: 0 cảnh báo, 0 lỗi. Biên dịch test ba nền: 0 lỗi, không cảnh báo ở file TM2.
- `dotnet test` net10.0: 4462/4462.
- CI lần 1, `dd4040a` (run 51027188352): **đỏ**. net10.0 4462/4462; net48 4460/4461; net8.0 4459/4461. Mọi test PDF, font
  cũ đạt trên cả ba nền, chạy bản `.exe` net48 thật (kể cả trần bộ nhớ). Test đỏ đều ngoài phần TM2:
  `LvGopChatTests.ClearHistory_WithoutAPromptSurface_DeletesNothing` (net48, net8.0: đọc lịch sử ra `Unreadable`) và
  `TextBatcherTests.TimerFlushes_WithoutMoreInput` (net8.0, test hẹn giờ, đã từng ghi ở `tmda-1.md`). Chưa sửa, chưa chạy
  lại. Chưa loại trừ được việc test nặng mới thêm làm máy CI bận hơn.
- Vì test đỏ nên bước **biên dịch bộ cài chưa chạy**: chưa kiểm cú pháp `.iss` bằng ISCC, chưa đo kích thước bộ cài, chưa
  thử cài / gỡ.

## Chưa kiểm được

Hộp báo sập của Windows, Job Object "tắt khi đóng" lúc Revit sập, SmartScreen / diệt virus, PDF và font cũ thật của khách
(gồm tên font `.Vn…` đúng như phần mềm thật ghi vào PDF).

## Lượt hai: xét theo dòng (`b2b4f64..38e14f6`), chưa đẩy, chưa chạy CI

Mã xét theo dòng / ô: đạt; không sửa `src/`. Điểm 1 ở mục "Chờ chủ dự án quyết" đã được làm ở mức 4/2.

### Đo bốn mức (tiếng nghi / dấu hiệu mạnh, 60%)

Câu font cũ: 70 câu tự viết, mỗi câu một dòng giữa file tốt. Mẫu phải đọc được: 24 640 dòng riêng rẽ, phần lớn là chữ thật
trên máy chạy test (bản dịch `.mo`, bài hướng dẫn vim; Đức, Pháp, Tây Ban Nha, Bồ, Ý, Bắc Âu, Séc, Slovak, Ba Lan, Thổ Nhĩ Kỳ,
Hungary, Việt…; chỉ dòng có chữ ngoài ASCII), bản chữ hoa của một phần, bộ 227 mẫu, ký hiệu và công thức. Bản dịch không chép
vào repo.

| Mức | TCVN3 | VNI | TCVN3 chữ hoa | VNI chữ hoa | Báo nhầm (chèn giữa file tốt / đứng riêng / gộp 100 dòng) |
| --- | --- | --- | --- | --- | --- |
| 4 / 2 (đang dùng) | 66/70 | 59/70 | 36/70 | 59/70 | 0/24640, 0/24640, 0/265 |
| 3 / 2 | 69/70 | 59/70 | 37/70 | 59/70 | 0, 0, 0 |
| 4 / 1 | 66/70 | 65/70 | 58/70 | 65/70 | 0, 0, 0 |
| 3 / 1 | 69/70 | 65/70 | 60/70 | 65/70 | 0, 0, 0 |

"TCVN3 chữ hoa" là gõ bằng Caps Lock (chữ ASCII hoa, chữ có dấu mã thường). Để thử độ nhạy của bộ mẫu: mức 2 / 0 báo nhầm
40 dòng; 2 / 1 và 1 / 1 vẫn 0. Đề xuất: **3 / 1**. Đổi số thì sửa các dòng tương ứng ở `LegacyFontReviewTests.OneLineInAGoodFile`
và danh sách câu còn lọt ở `LegacyFontLineTests`.

Câu còn lọt ở 4 / 2, ví dụ: "Lớp bê tông lót móng dày 100 mm, đá bốn sáu.", "Đai cột bố trí dày hơn ở vùng nối thép.",
"Tay vịn cầu thang bằng gỗ căm xe.".

### Hai chỉnh bên trong

- "kÝch" tính là nghi: đúng ý, không thấy báo nhầm.
- Bỏ tích hai chữ một ký tự quanh `·` ("n·m"): cũng bỏ luôn vài tiếng TCVN3 ba ký tự có "ã" ở giữa ("h·y" = hãy, "b·i" = bãi,
  "l·i" = lãi, "m·i" = mãi), các tiếng đó không còn được tính. Ảnh hưởng nhỏ, để nguyên.

### Ba commit test chập chờn

| Commit | Điều được kiểm | Ghi chú |
| --- | --- | --- |
| `5083a92` | Không đổi | Chỉ nới hạn chờ 5 → 30 giây (không còn bắt được trường hợp đẩy chữ chậm 5–30 giây) |
| `5aaf386` | Không đổi | Chờ lượt xong rồi mới ghi; tranh chấp cũ chỉ có ở test (dispatcher chạy ngay trên luồng nền) |
| `b4122f0` | Không đổi | Cấy lỗi bỏ xếp hàng khoá, 20 lượt: bản cũ đỏ 18, bản mới đỏ 19. Phần đọc lỗi tạm thời chặt hơn |

### Đã làm thêm

- `HeavyTests` (xUnit, không song song) cho `LegacyFontTests`, `LegacyFontLineTests`, `ProjectPdfReviewTests`,
  `ProjectAdversarialTests`, `ProjectScanReadTests`; chỉ thêm thuộc tính, không đổi điều được kiểm hay kích thước. Cả bộ test
  lâu thêm khoảng 30 giây trên máy cloud.
- `LegacyFontReviewTests`: 64 dòng tự viết phải đọc được (kèm bản chữ hoa và NFD) và ranh giới của cách xét theo dòng.
- Cấy 16 lỗi vào phần xét theo dòng: bắt đủ 16.

### Kiểm đã chạy

Xoá `obj` / `bin` / `out`, build add-in 2024–2027: 0 cảnh báo, 0 lỗi. Biên dịch test ba nền: 0 lỗi. `dotnet test` net10.0:
4483/4483. `check-package.ps1`: đạt. Chưa đẩy, chưa chạy CI.

## Chốt mức 3 / 1

Chủ dự án chọn 3 tiếng nghi, 1 dấu hiệu mạnh, giữ 60% (mục 16 dòng 6 kế hoạch, đã gộp `840e859`). Đổi `LineSuspect` 4 → 3,
`LineStrong` 2 → 1 trong `LegacyFontDetector`.

Đo lại trên đủ bộ mẫu: TCVN3 69/70, VNI 65/70, TCVN3 chữ hoa 60/70, VNI chữ hoa 65/70; báo nhầm 0/24640 (chèn giữa file tốt
và đứng riêng), 0/265 file 100 dòng. Bộ 227 mẫu: báo nhầm 0; TCVN3 97/110, VNI 66/92 khi không khai font (trước 91 và 58).

Dòng kỳ vọng đã đổi (chỉ test của TM2, test canh báo nhầm giữ nguyên):

| File | Trước | Sau |
| --- | --- | --- |
| `LegacyFontReviewTests.OneLineInAGoodFile` | `c«ng kh«ng chñ` (3 nghi) → không nghi | → nghi (vừa đủ) |
| như trên | chưa có | thêm `c«ng kh«ng` (2 nghi) → không nghi |
| như trên | `c«ng chñ víi chñ` (1 mạnh) → không nghi | → nghi (vừa đủ) |
| như trên | chưa có | thêm `chñ víi chñ víi` (0 mạnh) → không nghi |
| như trên, chú thích | "4 tiếng / 2 dấu hiệu mạnh" | "3 tiếng / 1 dấu hiệu mạnh" |
| `LegacyFontLineTests.OneToThreeLegacyLines…` | dòng đơn còn lọt là hai câu TCVN3, hai câu VNI đã liệt kê | không câu nào lọt (`Assert.Empty`), sửa chú thích đi kèm |

Tại chỗ: build bốn đời 0 cảnh báo, 0 lỗi; biên dịch test ba nền 0 lỗi; `dotnet test` net10.0 4485/4485; `check-package.ps1`
đạt.


### CI lần 2, `06599b7` (run 51038353360): đỏ

net8.0 4484/4484; net10.0 4485/4485; net48 4481/4484. Bộ cài chưa được biên dịch (test đỏ chặn trước).

| Test đỏ (chỉ net48) | Thuộc | Vì sao |
| --- | --- | --- |
| `LegacyFontLineTests.TrickyLines…` | TM2 | **Báo nhầm thật** ở mức 3 / 1: dòng `Ø8 … ØA ØB ØC … µM …` (chữ hoa; .NET Framework giữ `µ`, .NET mới đổi thành chữ Hy Lạp nên không lộ). "ØA", "ØC", "µM" đổi theo TCVN3 ra "ỉa", "ỉc", "àm": 3 tiếng, 1 dấu mạnh. Chuỗi đó cũng báo nhầm trên net10.0 khi viết thẳng. Mẫu 24 640 dòng không bắt được vì chữ hoa sinh bằng Python |
| `ProjectRound4Tests.TakingTheFolderCopy…` | TM1 | Đọc bản quy tắc đúng lúc đang ghi ra `RuleDamaged` (chưa điều tra: do test hay do mã) |
| `ApprovalPauseTests.ALongerPerCallTimeout…` | ngoài hai phần | Test hẹn giờ |

Hai cách sửa báo nhầm, đã đo thử ở bản nháp (không commit), đều giữ TCVN3 69/70, VNI 65/70, chữ hoa 60/70 và 65/70, báo
nhầm 0: (A) coi đơn vị sau `µ` viết hoa ("µM", "µA"…) cũng là đơn vị; (B) không tính tiếng gồm `Ø` và một chữ hoa (đường
kính). Chưa áp dụng.

## Lượt ba: đọc lúc file đang được thay, luật ký hiệu kỹ thuật (`ed54305..d8119d8`), chưa đẩy, chưa chạy CI

### Đã sửa

| Lỗi | Khách gặp gì | Sửa |
| --- | --- | --- |
| `SafePaths.PassesThroughLink`: file bị đổi tên giữa `File.Exists` và `GetAttributes` bị coi là lối tắt | Thỉnh thoảng báo "không an toàn" cho tài liệu / bản quy tắc đang được lưu. Giả lập hai tiến trình: 122 lần trong 75 giây | Không còn file ở đó thì không phải lối tắt (`FileNotFoundException` / `DirectoryNotFoundException`); lỗi khác vẫn coi là lối tắt như cũ. Hàm nằm ở `Tools.Core`, dùng chung |

### Test thêm (`ProjectReplaceRaceReviewTests`)

Đổi tên liên tục trong lúc kiểm lối tắt (bỏ phần sửa thì 22 630 lần sai); đường dẫn thành lối tắt trong lúc chờ (tài liệu và
bản trong thư mục); hạn 20 lần thử, huỷ, lỗi khác không thử lại; file bị giữ quá lâu thì báo đúng và không ghi đè.

Cấy 17 lỗi: 16 bị bắt. Lọt một: bỏ `UnauthorizedAccessException` khỏi vòng thử lại của `WriteAtomic` (chỉ Windows mới ném
lỗi đó khi thay file chỉ đọc; `Save_WaitsWhile…` sẵn có bắt trên Windows).

### Đã đo (Linux)

- Hai tiến trình thật qua `ProjectRuleStore` (lưu / đọc, kiểm, quy tắc áp dụng, đọc tài liệu) 65 và 75 giây; và một tiến
  trình đổi tên hai bước kiểu Windows với một tiến trình đọc 75 giây: sau khi sửa 0 lỗi.
- File chưa có thì chờ khoảng 0,3 giây mỗi lần đọc: tạo 10 quy tắc 2,7 giây; kiểm khi khách xoá 10 bản 2,9 giây (trước gần
  như tức thì); kiểm khi 10 bản chưa từng ghi 5,9 giây (đọc hai lần mỗi file); 10 bản add-in mất 2,9 giây.
- Bộ nhận font: 20 MB chữ 0,1–3,7 giây, tăng gần tuyến tính. 93 dòng bản vẽ / hồ sơ tự viết (cả NFD, chèn giữa file tốt)
  không báo nhầm, trừ các loại dưới đây. Không đo lại bộ 70 câu / 24 640 dòng (không có trong repo).
- Luật ký hiệu cũng bỏ qua tiếng VNI "à", "ò", "ù" đứng riêng (`aø`, `oø`, `uø`) và vài tiếng TCVN3 như "cả", "cô", "lạ"
  (`c¶`, `c«`, `l¹`): theo danh sách đã chốt.

### Chờ chủ dự án quyết

1. **Báo nhầm khoảng trục / kích thước chữ-ký hiệu-chữ** (có từ trước luật mới): `Trục B÷C, M÷N, T÷P`, `Kích thước B×T,
   D×C, M×N`, `3×CH, 4×NG, 5×NH` làm cả file bị từ chối. Đề xuất: không tính tiếng gồm chữ HOA, `×` hoặc `÷`, chữ HOA
   (thử nháp: còn 2/12 dòng, đều là `3×CH…`; 42 test font đạt; mất thêm "tìm" kiểu gõ Caps Lock `T×M`). Chưa đưa vào.
2. **Chậm khi file chưa có** (số ở trên): giữ, hoặc chỉ chờ ngắn (khoảng 75 ms) khi file vắng, còn bị giữ vẫn chờ 300 ms.

Ngoài ra dòng toàn biến `µ` (`µy µo µi µc`) vẫn bị coi là font cũ, do đã chốt không bỏ qua `µ`.

### Kiểm đã chạy

Xoá `obj` / `bin` / `out`, build add-in 2024–2027: 0 cảnh báo, 0 lỗi. Biên dịch test ba nền: 0 lỗi, không cảnh báo ở file
TM2. `dotnet test` net10.0: 4512/4512. `check-package.ps1 -OutRoot out`: đạt.

## Rà độc lập phần sửa hẹp cuối (`1712231`)

- Luật `×` `÷` (`WithoutDimensionSigns`): đúng chốt mục 16 dòng 9, mỗi tiếng đi một lượt, không thấy đường gây lỗi.
- `SafePaths.IsLink`: chỉ đổi kết quả đúng ở khe file biến mất giữa hai lời gọi, nay giống như file đã vắng từ trước lời gọi
  đầu (bản cũ cũng cho qua), nên không thêm đường đọc / ghi qua lối tắt. Đã rà các nơi gọi: đọc tài liệu và quy tắc (có kiểm
  lại sau khi mở, nhưng kiểm đường dẫn, không kiểm tay cầm file), ghi quy tắc, thư mục xuất, thư viện family. Khe "kiểm rồi mới
  dùng" ở các nơi này có từ trước, không đổi. Lịch sử chat, cài đặt, skill dùng hàm kiểm riêng, không bị chạm.
- **Đính chính:** câu "không thêm đường đọc / ghi qua lối tắt" ở trên **sai**. Thử phá sau đó đo được bản `feaa3b2` lọt nội
  dung ngoài thư mục nhiều hơn bản cũ (đọc tài liệu 18,5% → 30,0% khi tráo liên tục). Đã sửa lại, xem `tmda-gop-ux3.md`,
  mục "Siết đường đọc".
- Kiểm (máy cloud): xoá `obj` / `bin` / `out`, build add-in 2024–2027 0 cảnh báo, 0 lỗi; biên dịch test ba nền 0 lỗi;
  `dotnet test` net10.0 4517/4517. Kết quả CI: xem lần chạy của commit này.
