# Bàn giao — bước test đợt N7: lịch sử trò chuyện theo từng file dự án

*09/12/2026. Nhánh `rvt/nc7-test`, tách từ `origin/rvt/nc-gop-3` (`493b2de`, cuối bước gộp G3); gộp `origin/rvt/quy-tac-lam-viec`
báo "Already up to date". Agent test khác agent đã viết N7. Làm theo `docs/nang-cap/ke-hoach.md` mục 3.3 bước 3, mục "N7", mục 5,
và ghi chú cho test N7 trong `docs/ban-giao/nc-gop-3.md`. **Chưa chạy trên Revit thật.***

## Tiến độ

| Bước | Commit | Kết quả |
| --- | --- | --- |
| Chạy lại test trước khi sửa | `493b2de` | .NET 1379/1379 (net10.0) |
| Sửa 5 lỗi, 22 test thử phá, checklist | `374c4c2` | .NET 1401/1401; build bốn đời 0 cảnh báo; CI `48413044217` xanh |
| 6 test cho các chỗ cấy lỗi chưa bị bắt | `0e318fb` | .NET 1407/1407; `AllTestFrameworks` 0 lỗi, 0 cảnh báo; Node 139/139 |
| Bàn giao này, kết quả CI | (commit cuối, chỉ sửa bàn giao) | CI xanh trên `374c4c2` và `0e318fb` |

## Đã kiểm

- **Rà mã** `src/AIchatREVIT.Chat.Core/History/*`, `ChatViewModel.LichSu.cs`, `ChatTexts.LichSu.cs`, `HistoryBar.xaml(.cs)`,
  `src/AIchatREVIT.Addin/HistoryHost.cs`, phần N7 trong `RevitUiCompat.cs`, `ClaudeCodeBackend.cs` (`ResumeCode`,
  `RestoreConversation`), `FirstRunTexts.cs`, đối chiếu "Điều kiện xong" của N7, quy ước chung mục 4 và `CLAUDE.md`:
  - chữ khách thấy tiếng Việt, gom ở `ChatTexts.LichSu.cs`; hai đoạn mới ở `FirstRunTexts`; `PrivacyVersion` = 2, dấu vân tay
    `B35F8C95447E6C23` (`FirstRunTests` xanh; cấy lỗi "không tăng bản" bị bắt);
  - `HistoryBar.xaml` chỉ dùng khoá theme `CR.…` (`UiHygieneTests`, `ThemeKeyCollisionTests` xanh); bảng là Popup có theme;
  - không có `.Result` / `.Wait()`; mọi việc của lịch sử chạy trên luồng giao diện, ghi file sau sự kiện qua `IUiDispatcher.Post`;
    chỗ chặn duy nhất là `Thread.Sleep` 50 ms khi thử ghi lại (tối đa 2 lần, khi file đang bị giữ);
  - lịch sử không gửi gì cho Claude: chỉ đặt mã phiên cho `--resume`; chưa đồng ý lần chạy đầu thì mọi đường gửi vẫn bị chặn (test
    G3 `ChuaDongYLoiVanBanMoi_…`); tin hệ thống (có thể là chữ từ máy chủ quản lý thiết bị hay lỗi đăng nhập) lưu qua
    `SensitiveText.Redact`, chỉ để hiện lại, không vào lời gửi Claude;
  - file ghi bằng file tạm rồi `File.Replace` / `File.Move`; không đọc / ghi / xoá qua symlink / junction (thư mục và từng file);
    file lịch sử không chứa đường dẫn hay tên file dự án; không ghi thông tin đăng nhập;
  - con số khách gặp ở một chỗ (`HistoryLimits.cs`, số 32–36 của kế hoạch).
- **Riêng N7:** danh tính bốn kiểu file (cloud, file trung tâm, file thường, chưa lưu) và `CreationGUID`; `--resume` đúng mã; các
  trường hợp không nối lại (add-in đổi bản / quy tắc đổi qua `ResumeCode`, phiên quá 30 ngày, mất phiên); giới hạn 200 tin, 2 MB,
  100 file, 30 ngày; xoá lịch sử file này / toàn bộ; công tắc lưu.
- **Thử phá** (`tests/AIchatREVIT.Tests/Chat/History/HistoryAttackTests.cs`, 28 test): mã phiên trong file giả làm cờ dòng lệnh;
  JSON lồng 200 000 tầng, chữ có ký tự điều khiển và nửa cặp surrogate; file do chương trình khác ghi lớn hơn 2 MB; file lịch sử là
  symlink tới file khác (Linux / Mac; Windows cần quyền riêng); file cài đặt `chat-history.json` 3 GB (file thưa) và sai kiểu;
  thư mục `settings\` không ghi được; đóng file khi đang trả lời; Revit cho tài liệu mới trùng mã `GetHashCode` của tài liệu vừa
  đóng; file đang chờ chuyển sang được lưu lần đầu trong lúc chờ; đổi qua lại nhiều file khi đang trả lời; 25 tin có bảng
  ~60 000 ký tự (giới hạn bảng của N8); đóng Revit giữa lượt; tin cực dài toàn emoji; mở file không chat (hạn 30 ngày); file tạm
  sót lại; nối sự kiện đóng file của Revit (test tĩnh).
- **Tin có bảng rất dài so với 2 MB** (ghi chú G3): 25 câu × ~60 000 ký tự thì file vẫn ≤ 2 MB, bỏ tin cũ nhất, câu mới nhất và
  câu trả lời của nó giữ nguyên từng ký tự, không tin nào bị cắt `[…]`; mở lại hiện đúng câu cuối. Chữ chỉ bị cắt `[…]` khi một
  tin duy nhất đã quá 2 MB (khoảng 2 triệu ký tự): khi đó "Làm lại câu trước" (N8) điền bản đã cắt, có dấu `[…]` cuối câu — xem
  "Quyết định tự chọn".
- **Dispatcher:** mọi test mới cho lịch sử báo lỗi / thêm tin dùng `QueuedUiDispatcher` (như WPF), theo ghi chú G3.

## Lỗi tìm được và đã sửa (5, đều trong file của N7)

1. **Mã phiên trong file lịch sử đưa nguyên vào dòng lệnh Claude Code.** File `history\<mã>.json` nằm trong hồ sơ người dùng,
   chương trình khác sửa được. Giá trị của `--resume` là tuỳ chọn, nên mã phiên như `--settings={"hooks":…}` hay
   `--dangerously-skip-permissions` sẽ bị Claude Code hiểu thành một cờ riêng (có thể bật lại hook chạy lệnh). Nay đọc file chỉ
   nhận mã phiên 1–128 ký tự chữ Latin, số, `-`, `_`, `.`, không bắt đầu bằng `-` / `.` (mã của Claude Code là UUID); mã lạ thì
   bỏ mã phiên, Claude bắt đầu phiên mới, tin cũ vẫn hiện (`ChatHistoryRecord.IsSessionId`).
2. **Bấm Cancel khi đóng file làm khung chat mất cuộc trò chuyện.** `HistoryHost` bỏ cuộc trò chuyện ngay ở `DocumentClosing`,
   mà sự kiện này huỷ được (hộp "lưu thay đổi?" bấm Cancel, add-in khác huỷ): file vẫn mở nhưng khung chat chuyển sang "Chưa mở
   file dự án nào", câu chat tiếp không vào lịch sử của file. Nay `DocumentClosing` chỉ ghi nhớ `DocumentId`, và chỉ khi
   `DocumentClosed` báo `Status = Succeeded` mới ghi lịch sử và bỏ khỏi bộ nhớ (RevitAPI.xml bốn đời: `DocumentClosed` "is raised
   even when document closing failed or was cancelled", hai sự kiện khớp nhau bằng `DocumentId`; có ở cả bốn đời, không `#if`).
3. **Lịch sử của file mới có thể bị ghi đè bằng cuộc trò chuyện của file vừa đóng.** Theo RevitAPI.xml, `Document.GetHashCode`
   sinh lúc mở file, không hứa không trùng với tài liệu đã đóng. Đóng file A khi Claude đang trả lời rồi mở file C có cùng mã:
   lịch sử coi C là "A vừa đổi danh tính", ghi tin của A vào file lịch sử của C. Nay cuộc trò chuyện của file đã đóng không nhận
   danh tính mới; file mới chờ lượt xong rồi mở lịch sử riêng của nó.
4. **File mới lưu lần đầu trong lúc chờ chuyển không được ghi lịch sử.** Chuyển sang file chưa lưu khi Claude đang trả lời rồi lưu
   file đó trước khi lượt xong: khung chat chuyển sang với danh tính "chưa lưu" cũ, nên cuộc trò chuyện không bao giờ được ghi
   (Revit không báo lại `ViewActivated`). Nay lần lưu cập nhật cả file đang chờ.
5. **File cài đặt `settings\chat-history.json` rất lớn bị đọc cả vào bộ nhớ** (3 GB thì `OutOfMemoryException` lọt ra khỏi khung
   chat). Nay đo cỡ file trước (tối đa 16 KB), lớn hơn thì theo mặc định.

Kèm theo: khi chuyển file lúc cuộc trò chuyện của file đã đóng còn chờ dọn, bản đó được bỏ khỏi bộ nhớ ngay (`ForgetClosed`).

## Cấy lỗi

38 lỗi cấy vào mã N7 (bản sao riêng, mỗi lỗi chạy nhóm test lịch sử / N7 / nối lại phiên / lần chạy đầu / G3). Lượt đầu 31 bị
bắt; 7 không bị bắt, đã thêm test cho 5 (`0e318fb`), chạy lại cả 5 đều bị bắt. Còn 2 không bắt được bằng test, có lý do:

| # | Lỗi cấy | Kết quả |
| --- | --- | --- |
| M01 | bỏ cắt theo dung lượng | bắt |
| M01b | bỏ vòng "lưới an toàn" cuối `Fit` | không bắt: ước lượng cỡ từng tin đã đúng, lưới an toàn không bao giờ chạy (lỗi cấy tương đương) |
| M02 | bỏ kiểm lối tắt | bắt |
| M03 / M04 | luôn nối lại khi add-in đổi bản / phiên quá 30 ngày | bắt |
| M05 | bỏ kiểm `CreationGUID` | bắt |
| M06 / M22 / M23 | lưu cả tin riêng của lịch sử / lời chào / câu trả lời đang viết dở | bắt (M23 nhờ test mới) |
| M07 / M17 | đổi file ngay khi đang trả lời / sau lượt không đổi file đang chờ | bắt |
| M08 / M18 | đường dẫn phân biệt hoa thường / workshared theo bản local | bắt |
| M09 / M19 / M20 / M21 | ghi khi đã tắt / bật lại không ghi / ghi file chưa lưu / lưu lần đầu không ghi | bắt |
| M10 | "Xoá lịch sử của file này" không xoá đĩa | bắt nhờ test mới (khi đang tắt lưu) |
| M11 / M14 / M15 / M36 | bỏ giới hạn số file / hạn 30 ngày / 200 tin / cắt tin quá to | bắt |
| M12 | `RestoreConversation` không tăng số thế hệ | bắt |
| M13 | bỏ che chữ nhạy cảm | bắt |
| M16 / M32 / M33 | đóng file khi đang chạy bỏ ngay / file đã đóng nhận danh tính file mới / file chờ được lưu không cập nhật | bắt |
| M24 / M25 | không tăng `PrivacyVersion` / mặc định tắt | bắt |
| M26 | "Xoá toàn bộ" xoá cả file lạ | bắt |
| M27 | cắt chữ giữa cặp surrogate | bắt nhờ test mới |
| M28 | báo "không lưu được" nhiều lần | bắt |
| M29 / M34 | mã phiên bắt đầu bằng `-` được nhận / file cài đặt đọc cả file lớn | bắt |
| M30 | mở file không ghi lại lần mở | bắt nhờ test mới |
| M31 | đổi file không đặt lại mã phiên Claude | bắt |
| M35 | ghi thẳng vào file đích trước khi ghi file tạm | không bắt: chỉ lộ ra khi máy tắt giữa lúc ghi; không có cách gây ra trong test |
| M37 | bỏ hạn dọn file tạm sót lại 1 ngày | bắt nhờ test mới |

## Kết quả build và test (máy cloud Linux, .NET SDK 10.0.405)

- Build bốn đời Revit (`-p:RevitVersion=2024`…`2027`, `-p:EnableWindowsTargeting=true`): đạt, 0 cảnh báo.
- `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0): **1407/1407** (trước bước test 1379; thêm 28 test).
- `-p:AllTestFrameworks=true`: biên dịch net48, net8.0, net10.0 đạt, 0 cảnh báo.
- Máy chủ: `node --test "server/apps-script/test/*.test.js"` **139/139**.

## CI

Không phải sửa theo CI (0/3 lượt). Đọc bằng `gh api`:

- Lần chạy `48413044217` trên commit mã `374c4c2`: **xanh**.
- Lần chạy `48414717785` trên commit mã `0e318fb` (job `148699514618`): **xanh**. `Total tests: 1407`, `Passed: 1407` ở cả ba
  nền (net48, net8.0, net10.0), gồm 28 test `HistoryAttackTests` (trên Windows hai test chỉ chạy được trên Linux / Mac kết thúc
  ngay, xem "Quyết định tự chọn" số 6); máy chủ Node `# pass 139`, `# fail 0`; `RESULT: all checks passed.`;
  `UI snapshot exit=0 images=44`; ký số `NOT SIGNED (chua ky)` (không có secret, như G3). Không gặp chỗ treo ở net48.

## Con số chờ chủ dự án duyệt

Không có số mới khách gặp. Số 32–36 (`HistoryLimits.cs`) giữ như bàn giao `nc7.md`. Số kỹ thuật mới (khách không thấy): mã phiên
đọc từ file tối đa 128 ký tự (`ChatHistoryRecord.MaxSessionIdChars`); file cài đặt lịch sử lớn hơn 16 KB (4 × 4096) thì không đọc.

## Quyết định tự chọn

| # | Quyết định | Lý do | Đổi lại |
| --- | --- | --- | --- |
| 1 | Kiểm mã phiên ở chỗ đọc file lịch sử (`Chat.Core/History`), không sửa `ClaudeCodeBackend.RestoreConversation` | Bước test chỉ sửa file của N7; mã phiên từ luồng JSON của Claude Code không đi qua file. Đề xuất K3 kiểm thêm ở `ClaudeCodeBackend` | Bỏ `IsSessionId` |
| 2 | Mã phiên lạ: bỏ mã phiên, vẫn hiện tin, không báo thêm dòng nào | Khách không làm gì sai; Claude bắt đầu phiên mới như khi mất phiên | Thêm một dòng báo trong `ChatTexts.LichSu.cs` |
| 3 | Tin duy nhất quá 2 MB bị cắt `[…]`; "Làm lại câu trước" điền bản đã cắt, không báo riêng | Chỉ xảy ra với tin khoảng 2 triệu ký tự (bảng của N8 tối đa 60 000); dấu `[…]` cuối câu đã cho khách thấy | Báo một dòng khi điền câu có `[…]` (việc của N8) |
| 4 | Đóng file theo `DocumentClosed` (`Status = Succeeded`) thay cho `DocumentClosing` | Revit cho huỷ `DocumentClosing`; tài liệu API nói `DocumentClosed` luôn được gọi, kể cả khi huỷ | Đổi lại hai hàm trong `HistoryHost.cs` |
| 5 | File trong family editor cũng có lịch sử riêng (theo đường dẫn `.rfa`) | Kế hoạch không loại trừ; khung chat theo view đang mở | Bỏ qua tài liệu `IsFamilyDocument` trong `HistoryHost` |
| 6 | Test symlink tới file và file cài đặt 3 GB (file thưa) chỉ chạy trên Linux / Mac | Windows cần quyền riêng để tạo symlink tới file; NTFS không tạo file thưa mặc định (tốn đĩa máy CI). Phần thư mục là junction đã kiểm trên Windows | — |

## Lỗi ngoài phạm vi (cho K3)

- `src/AIchatREVIT.Agent/ClaudeCode/ClaudeCodeBackend.cs` (file chung): `RestoreConversation` nhận mọi chuỗi. Đề xuất kiểm thêm như
  `ChatHistoryRecord.IsSessionId` (hoặc truyền dạng `--resume=<mã>`), để chỗ gọi khác sau này cũng an toàn.
- `src/AIchatREVIT.Addin/PromptHost.cs` (N8): cũng đặt lại tình trạng mô hình ở `DocumentClosing` (huỷ được). Hậu quả nhẹ (gợi ý
  câu mẫu theo tình trạng "không rõ" cho tới lần đổi view sau); nên làm như N7 (`DocumentClosed` + `Status`).
- Brief giao việc nhắc `docs/nang-cap/cho-cam.md`; file này không có trên nhánh `rvt/nc-gop-3` (chỉ có `ke-hoach.md`, `ky-so.md`,
  `mcp-autodesk.md`).
- `docs/ban-giao/nc7.md` (bản ghi của bước viết) vẫn tả `HistoryHost` nghe `DocumentClosing`; giữ nguyên như lịch sử, bản này ghi
  thay đổi. Nếu `README.md` / `docs/tong-quan.md` cần nói chi tiết sự kiện thì K3 cập nhật (hiện không nhắc).

## Phần chưa kiểm được

- **Chưa chạy trên Revit thật:** thứ tự thật của `DocumentClosing` / hộp "lưu thay đổi?" / `DocumentClosed`, `ViewActivated` khi
  đóng file, trùng mã `GetHashCode`, file workshared và cloud, thanh "Lịch sử" trên WPF thật. Checklist `docs/checklist-nc7.md` thêm
  bước 5.5 (Cancel khi đóng file) và 5.6 (đóng file khi Claude đang trả lời rồi mở file khác).
- Chưa thử `--resume` với Claude Code thật.
- Test chạy thật trên net10.0; net48 và net8.0 chỉ kiểm biên dịch trên máy này (CI Windows chạy đủ ba nền).

## File đã sửa

| File | Thay đổi |
| --- | --- |
| `src/AIchatREVIT.Chat.Core/History/ChatHistoryRecord.cs` | `IsSessionId`, `MaxSessionIdChars`; mã phiên lạ đọc thành null (lỗi 1) |
| `src/AIchatREVIT.Chat.Core/History/ChatHistoryController.cs` | lỗi 3, 4; `ForgetClosed`; chú thích `CloseDocument` |
| `src/AIchatREVIT.Chat.Core/History/ChatHistorySettings.cs` | lỗi 5 |
| `src/AIchatREVIT.Addin/HistoryHost.cs` | lỗi 2 (`DocumentClosed`, bảng `Closing` theo `DocumentId`) |
| `tests/AIchatREVIT.Tests/Chat/History/HistoryAttackTests.cs` | mới, 28 test |
| `docs/checklist-nc7.md` | bước 5.5, 5.6 |
| `docs/ban-giao/nc7-test.md` | bàn giao này |
