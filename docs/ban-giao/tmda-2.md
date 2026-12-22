# Bàn giao TM2: chương trình đọc PDF, nhận font cũ, hai việc nối TM1

Nhánh `rvt/tmda-2-pdf`, tách từ `72014fc`. Chưa có lệnh cho trợ lý (TM3) hay giao diện (TM4): khách chưa bấm được gì để
đọc PDF. Bộ cài thêm chương trình phụ. Chưa chạy trên Windows hay Revit thật.

## Mã

| Chỗ | Việc |
| --- | --- |
| `src/AIchatREVIT.PdfReader/` | Exe net48 (đóng gói) và net10.0 (test); nơi duy nhất tham chiếu PdfPig `[0.1.16]`. stdin: byte PDF; stdout: định dạng ghi ở đầu `Program.cs`; không tham số |
| `Chat.Core/Projects/PdfHelperReader.cs` | `IPdfTextReader`: tìm `pdf\AIchatREVIT.PdfReader.exe` cạnh add-in, chạy qua `SystemProcessLauncher`, hạn 60 giây, huỷ được |
| `Chat.Core/Projects/PdfHelperOutput.cs` | Đọc đầu ra (không tin cậy) |
| `Chat.Core/Projects/LegacyFontDetector.cs`, `LegacyFontNames.cs` | Nhận TCVN3, VNI, chữ rác; dò tên font trong Word / Excel |
| `Agent/Processes/` | `ProcessStartSpec.MemoryLimitBytes`, Job Object có trần bộ nhớ |
| `Skills/Docx/DocxReader.cs` | Nhập skill từ Word cũng giới hạn 30 dấu |
| `ProjectRuleStore.cs` | `RuleSyncStatus.AddinHash`; `Resolve` nhận cả `seenAddinHash` |
| `installer/giay-phep/`, `AIchatREVIT.Addin.csproj` | Chép chương trình phụ và giấy phép vào `AIchatREVIT\pdf\` |

`build.ps1`, `installer/AIchatREVIT.iss`, CI: không đổi cách chạy (`build.ps1` chỉ thêm dòng chép checklist).

## Cách TM3, TM4 dùng

- `ProjectDocumentReader.ForAddin()` (PDF nếu có chương trình phụ, bộ nhận font luôn bật); `PdfAvailable` đưa vào
  `ProjectScanner.Scan`.
- `DocumentContent` của PDF: chữ chia theo trang với tiêu đề `## Trang n`; `PageCount`, `ImageOnlyPages`, `FailedPages`,
  `EmptyPages`, `LastPage`; ghi chú `CheckOriginal` (luôn có), `ImageOnlyPages`, `FailedPages`, `EmptyPages`, `CutShort`. PDF toàn ảnh:
  `Unreadable(NoText)` kèm `ImageOnlyPages`. Mật khẩu `Protected`, hỏng `Damaged`, sập / trả rác `ReaderFailed`, quá hạn
  `TimedOut`, thiếu `.exe` `PdfNotAvailable`.
- Trang không chữ, không ảnh (trang trắng, hoặc bản vẽ mà chữ đã thành nét) làm file thành "một phần": ghi chú `EmptyPages`,
  số trang ở `EmptyPages`, tách với `ImageOnlyPages` và `FailedPages`. PDF toàn trang như vậy: `Unreadable(NoText)`.
- Thẻ hai bản lệch: gọi `Resolve(..., card.FolderHash, card.AddinHash)`; `RuleChanged` thì `Check` lại và hiện thẻ mới.

## An toàn tiến trình

- Không cửa sổ (`CreateNoWindow`), `SetErrorMode` tắt hộp báo sập.
- Job Object "tắt khi đóng": Revit đóng hay sập thì tắt theo; trần 1 GB bộ nhớ. Không vào được Job thì chương trình phụ tự
  tắt sau 75 giây.
- Cài đè: bộ cài vốn đòi đóng Revit nên chương trình phụ đã tắt; trường hợp hiếm nó còn sót (tối đa 75 giây) thì Inno Setup
  báo file đang dùng, bấm thử lại.

## Gộp thêm ở lượt hai

`origin/rvt/thu-muc-du-an` (`c175bd7`) và `origin/rvt/tmda-1-loi-test` (`ae385a9`, bảng dấu tổ hợp tự giữ;
chương trình phụ biên dịch kèm `CombiningMarkTable.cs`).

## Bộ nhận font cũ

Một tiếng là nghi khi không phải tiếng Việt hợp lệ nhưng đổi theo bảng TCVN3 / VNI thì hợp lệ. Cần đủ số tiếng, có dấu
hiệu mạnh, đủ tỉ lệ; xét theo khúc khoảng 600 ký tự và cả file; file trộn thì cả file bị báo. Ngưỡng ở đầu
`LegacyFontDetector.cs`. PDF còn dò tên font từng chữ trong chương trình phụ (đủ 3 chữ Latin-1 của font `.Vn…` / `VNI-…`
trên một trang).

Nguồn bảng mã (22/12/2026): TCVN5712-1 của glibc; `vietnamese-conversion` 2.0.0 (npm, MIT). 74 mã TCVN3 một byte khớp
nhau. Gói npm ghi VNI ỷ, ỹ không theo quy luật dấu nên thêm `yû`, `yõ`.

Đo trên mẫu tự viết (`LegacyFontTests`, 20 câu xây dựng tiếng Việt; không phải hồ sơ thật):

| Mẫu | Nhận đúng |
| --- | --- |
| TCVN3 đoạn 5 dòng | 16/16 |
| VNI đoạn 5 dòng (thường, chữ hoa) | 16/16, 16/16 |
| TCVN3 một dòng đơn (không / có khai font) | 18/20, 20/20 |
| VNI một dòng đơn (không / có khai font) | 18/20, 20/20 |
| Báo nhầm (Việt NFC / NFD / chữ hoa, Anh, Pháp, Đức, Tây Ban Nha, Bồ, Thuỵ Điển, Ý, ký hiệu, đơn vị) | 0/93 |

Giới hạn: đoạn rất ngắn có thể lọt; file trộn mà phần font cũ chỉ vài tiếng có thể lọt; bảng mã khác (VPS, VISCII, VIQR)
không nhận; mẫu do chính người viết bộ nhận tạo ra, cần thử hồ sơ thật.

## Lượt ba: xét từng dòng và từng ô (mục 16 dòng 6)

> Cập nhật sau bước test lượt hai: chủ dự án chốt mức **3 tiếng nghi, 1 dấu hiệu mạnh**, 60% (22/12/2026). Mã đang dùng mức
> này; các số 4 / 2 và bảng đo dưới đây là lúc viết lượt ba. Số đo mới ở `tmda-2-test.md`, mục "Chốt mức 3 / 1".

Thêm vào cách xét theo khúc: một dòng (đoạn Word, hàng Excel / CSV, dòng PDF) hoặc một ô bảng (`|`) có từ 4 tiếng nghi, từ 2
dấu hiệu mạnh và ít nhất 60% tiếng có dấu là nghi thì cả file là `SuspectFont`. Đếm dồn từng tiếng, đi một lượt.

Hai chỉnh bên trong, không đổi ba con số:

- tiếng có chữ hoa có dấu ngay sau chữ thường ("kÝch", "tÝnh") nay tính là nghi dù đổi hết sang chữ thường thì đọc được;
- tích hai ký hiệu một chữ cái quanh dấu chấm giữa ("n·m", "t·n") không tính, để công thức không bị báo nhầm.

Đo (`LegacyFontLineTests`, 20 câu tự viết từ 4 tiếng, chèn vào file 60 dòng tốt, 11 vị trí):

| Mẫu | Chèn 1 dòng | 2 dòng | 3 dòng |
| --- | --- | --- | --- |
| TCVN3 | 198/220 (18/20 câu) | 220/220 | 220/220 |
| VNI | 198/220 (18/20 câu) | 220/220 | 220/220 |

Báo nhầm: 0/93 (bộ cũ) và 0/48 (dòng dễ nhầm: tên Âu, địa danh, hãng vật liệu, ký hiệu, công thức; cả chữ hoa, đứng riêng,
trong file tốt, lặp 30 lần). Bộ 227 mẫu của bước test không nằm trong repo nên chưa chạy lại được.

Câu còn lọt khi đứng một mình: "Độc lập - Tự do - Hạnh phúc" (TCVN3), "Bản vẽ kiến trúc phần móng và kết cấu." (VNI), "Lan
can ban công cao 1100, chấn song thép hộp." (cả hai). Thử đổi số trên cùng mẫu (chưa áp dụng):

| Tiếng nghi / dấu hiệu mạnh | Câu còn lọt TCVN3 / VNI | Báo nhầm |
| --- | --- | --- |
| 4 / 2 (đang dùng) | 2 / 2 | 0 |
| 3 / 2 | 0 / 2 | 0 |
| 4 / 1 | 2 / 0 | 0 |
| 3 / 1 | 0 / 0 | 0 |

Câu "Dòng đơn" ở bảng đo phía trên nay là TCVN3 20/20, VNI 18/20 (không khai font).

## Test nặng: thời gian và bộ nhớ (lượt ba, máy cloud, net10.0)

Cả bộ 4468 test: khoảng 1 phút 40 giây; bộ nhớ đỉnh của tiến trình test khoảng 1,7 GB (chạy riêng một test nhỏ đã là 240
MB), chương trình đọc PDF đỉnh 193 MB.

| Test | Thời gian | Đỉnh tiến trình test khi chạy riêng |
| --- | --- | --- |
| `LegacyFontLineTests.TwentyMillionCharacters…` | 13,7 giây | 477 MB |
| `ProjectPdfTests.DeeplyNestedForms…` | 3,6 giây | chưa đo |
| `RealMisbehavingProcess…` (5 trường hợp, mỗi cái 20 MB) | tới 3 giây mỗi cái | 374 MB |
| `LegacyFontTests.Cancelled_Stops…` (20 triệu ký tự) | 2,3 giây | 362 MB |
| `CharacterBudget_CountsPageTextOnly…` | 2,0 giây | 585 MB |
| `WholeTwentyMegabytes…` (20 MB và 40 MB) | dưới 2 giây | 267 MB, đọc PDF 122 MB |

Đề xuất giảm tải, chưa sửa: (1) xếp các test nặng vào một nhóm xUnit không chạy song song, không đổi điều được kiểm, đỡ
đỉnh bộ nhớ và đỡ làm test hẹn giờ khác chập chờn (đổi lại cả bộ lâu thêm khoảng 20 giây, ước); (2) `RealMisbehavingProcess`
dùng 2 MB thay 20 MB (ống chỉ 64 KB nên vẫn đầy); (3) test một dòng 20 triệu ký tự của `LegacyFontLineTests` bớt lượt
"nhiều dòng", vì `LegacyFontTests` đã đo 20 triệu ký tự nhiều dòng.

## Dung lượng

`pdf\` khoảng 6,1 MB mỗi đời, chép cho bốn đời (24 MB trên đĩa nếu cài đủ). `AIchatREVIT.iss` đặt `LZMADictionarySize=65536`
(kèm `LZMAUseSeparateProcess=yes`), với `SolidCompression=yes` sẵn có, để bốn bản trùng được nén chung. Ước bộ cài thêm
khoảng 1,1 MB (8 MB mặc định thì khoảng 6,9 MB). **Chỉ ước bằng nén LZMA2 trên `out/`, chưa đo bằng ISCC**: chờ CI. Lúc
cài cần thêm khoảng 64 MB bộ nhớ; lúc đóng gói cần khoảng 750 MB.

Nguồn (tra 22/12/2026): tài liệu Inno Setup `topic_setup_lzmadictionarysize`, `topic_setup_compression`,
`topic_setup_lzmauseseparateprocess`, `topic_setup_solidcompression` trên jrsoftware.org/ishelp.

## Đã chốt (mục 16 kế hoạch)

Cả file font cũ lẫn một phần thì không đọc; trang không chữ không ảnh báo "một phần"; từ điển nén 64 MB; trần 1 GB; tiêu đề
"Trang n"; giấy phép để cạnh chương trình phụ. Khi làm ký số phải ký thêm `pdf\AIchatREVIT.PdfReader.exe` (nay `build.ps1`
chỉ ký `AIchatREVIT*.dll`).

## Test cũ đã sửa

Lượt một và hai không sửa test nào. `check-package.ps1` thêm danh sách `$allowedExecutables` một mục, chỉ bỏ qua luật "executable or script"
cho đúng đường `AIchatREVIT/pdf/AIchatREVIT.PdfReader.exe`; danh sách `ProcessStartInfo` không đổi (dùng lại bộ chạy sẵn
có).

Lượt ba lấy ba bản sửa test chập chờn từ UX 3 theo lời luồng chính (hai bản đầu chủ dự án đã duyệt), chỉ file test, không
lấy `src`:

| Bản | File | Đổi gì | Điều được kiểm |
| --- | --- | --- | --- |
| `d01440f` (cherry-pick) | `Agent/AccountAndInstallationTests.cs` | hạn chờ 5 → 30 giây | giữ nguyên |
| phần test của `63614d1` (chép khác biệt) | `Chat/LvGopChatTests.cs` | `async Task`, `await chat.CurrentTurn` trước `Flush` | giữ nguyên |
| `016fe26` (cherry-pick) | `Device/DeviceServiceTests.cs` | chờ sự kiện thay đồng hồ; hạn khoá 700 ms → 3 giây thật; bên kia ghi 5 → 3 dòng; kiểm đọc thẳng file | giữ nguyên |

Kiểm riêng `016fe26`: bỏ cơ chế xếp hàng khoá trong `DeviceStateStore` (cấy lỗi rồi trả lại) thì test
`SlowWriter_DoesNotStarve…` bản cũ đỏ 19/20 lượt, bản mới đỏ 17/20 lượt (Linux).


## Kiểm đã chạy (cloud, Linux)

- Xoá `obj` / `bin`, build add-in 2024 đến 2027: 0 cảnh báo, 0 lỗi.
- Biên dịch test net48 / net8.0 / net10.0: 0 lỗi; cảnh báo đều ở file cũ.
- `dotnet test` net10.0 (có PowerShell cài tạm): xem số ở báo cáo.
- `check-package.ps1` trên `out/` thật: đạt; thêm `.exe` hay script ở chỗ khác thì từ chối.
- So nhập skill từ Word với `69168e8` trên 20 000 tài liệu sinh ngẫu nhiên: giống hệt.

## Chưa kiểm được

Bản net48 chưa chạy lần nào (chỉ biên dịch; phiên bản DLL tham chiếu có test đối chiếu). Job Object, trần bộ nhớ,
`SetErrorMode`, tràn ngăn xếp trên .NET Framework (hộp Windows Error Reporting), bộ cài thật, gỡ cài đặt, SmartScreen /
diệt virus với `.exe` chưa ký, PDF thật của khách, font cũ thật.

## Lời văn

Tiêu đề `Trang n` đã duyệt 22/12/2026. Không còn chữ chờ duyệt.

## Kiểm lượt ba (sau lần sửa mã cuối)

Xoá `obj` / `bin` / `out`, build add-in 2024–2027: 0 cảnh báo, 0 lỗi. Biên dịch test net48 / net8.0 / net10.0: 0 lỗi.
`dotnet test` net10.0: 4468/4468. `check-package.ps1` trên `out/`: đạt. Chưa chạy CI.


## Sửa sau CI run 51038353360 (mục 16 dòng 7)

- Báo nhầm ở mức 3 / 1: đơn vị sau `µ` viết hoa (`µM`, `µA`, `µF`…) cũng là đơn vị; tiếng gồm `Ø` và một chữ hoa (`ØA`,
  `ØN100`, `ØD20`) không tính là nghi. Số bắt được không đổi (đoạn, dòng).
- Luật chung (mục 16 dòng 8, chủ dự án chọn phương án bỏ `µ` và `§`), thay luật riêng cho `Ø`: tiếng gồm ký hiệu
  `Ø ø × ÷ ± ° ½ ¼ ¾ ² ³ ¹ ® © ¶ ª º « » ·` và đúng một chữ cái ASCII thì không tính là nghi. Áp theo từng tiếng sau
  khi tách số và dấu. Đo lại (chèn giữa file tốt / đứng riêng): TCVN3 69/70, 70/70; chữ hoa 60/70, 63/70; VNI 65/70,
  68/70; chữ hoa 65/70, 68/70; báo nhầm 0/24640, 0/265 file 100 dòng. Bằng số trước khi có luật.
- Mất theo luật này: tiếng TCVN3 chỉ gồm một ký hiệu và một chữ ("g×", "v×", "®i") không còn được tính; dòng chỉ toàn
  tiếng như vậy lọt. `µ` sau đơn vị vẫn theo luật đơn vị.
- Kiểm tại chỗ: build 2024–2027 0 cảnh báo, biên dịch test ba nền 0 lỗi, `dotnet test` net10.0 4503/4503,
  `check-package.ps1` đạt. Chưa chạy CI.
- File đang được thay (Word lưu, phiên Revit khác): tài liệu dự án vắng hay bị giữ thì thử lại khoảng 300 ms
  (`FolderAccess.ReadSteadily`) trước khi báo không thấy / không mở được.

## Luật `×`, `÷` (mục 16 dòng 9) và chốt dừng chỉnh bộ nhận font

`×`, `÷` không là căn cứ khi dấu đứng đầu tiếng (`×CH`, `÷a`) hoặc tiếng đúng dạng chữ, dấu, chữ HOA (`B÷C`, `M×N`), áp cho
cả dòng, ô, khúc và cả file. Tiếng còn ký tự font cũ khác thì xét theo ký tự đó (`WithoutDimensionSigns`).

Đo (chèn giữa file tốt / đứng riêng, 70 câu), bằng trước khi có luật: TCVN3 69, 70; chữ hoa 60, 63; VNI 65, 68; chữ hoa
65, 68. 24 640 dòng phải đọc được (và bản chữ hoa kiểu net48): báo nhầm 0. Bộ đo cũ của người viết: không đổi. Các dòng
khoảng trục, kích thước, bu lông đã báo: không còn bị từ chối, kể cả file chỉ toàn dòng đó.

Phương án đúng nguyên lời lúc đầu (bỏ mọi `×`, `÷`, chỉ khi xét dòng) làm mất "Khe lún giữa hai khối nhà rộng 50." nên
không dùng.

## Biết trước, chưa sửa

Chủ dự án chốt dừng chỉnh bộ nhận font ở đây (22/12/2026); chỉnh tiếp khi đã thử hồ sơ thật.

| Kiểu | Đã đo (net10.0) |
| --- | --- |
| Kích thước viết thường `b×t, d×c, m×n` | Một dòng "Kích thước b×t, d×c, m×n" làm cả file bị từ chối; riêng `b×t` thì từ khi lặp nhiều dòng |
| Hai chữ một bên `TH×NG, TH×NH` | Một vài dòng trong file tốt thì đọc được; 30 dòng liền thì bị từ chối |
| Dòng toàn biến `µ` (`µy µo µi µc`) | Bị từ chối |
| `VỮA` và chữ có "ữ" gõ Caps Lock (TCVN3 `V÷A`) | Tiếng đó không còn là căn cứ: "V÷A M¸C 75" đứng một mình lọt |
| Chữ rất ngắn, file trộn chỉ vài tiếng font cũ | Có thể lọt |

Kiểm sau lần sửa này (máy cloud): xoá `obj` / `bin` / `out`, build add-in 2024–2027 0 cảnh báo, 0 lỗi; biên dịch test ba nền
(`-p:AllTestFrameworks=true`) 0 lỗi; `dotnet test` net10.0 4517/4517; `check-package.ps1` đạt. Chưa chạy CI.
