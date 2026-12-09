# Bàn giao: bước khép K3 của đợt nâng cấp 1 (lượt 3, làn khung chat: N7, N8, N9)

Nhánh `rvt/nc-khep-3`, tách từ `493b2de` (cuối bước gộp G3, `rvt/nc-gop-3`). Agent làm bước này là agent mới, chưa viết hay
test N7, N8, N9. Máy làm việc: Linux trên cloud, .NET SDK 10.0.405 theo `global.json` (mục "Môi trường máy cloud" của
`docs/ban-giao/chuoi-cloud.md`), Node 22; không có Windows, không có Revit, không chạy Claude Code thật.

Việc: gộp ba nhánh test của lượt 3, sửa các lỗi ngoài phạm vi ba bước test chuyển cho K3 (file chung), chạy lại toàn bộ test,
build bốn đời, đọc CI. Làn lệnh Revit (N4, N5, N6 và các bước test của chúng) **chưa gộp ở đây**: hai làn gộp ở bước N10.

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Gộp `origin/rvt/quy-tac-lam-viec` (`a1f86d1`) | — | Đã có sẵn trên `493b2de`, không đổi gì |
| Gộp test N7 `origin/rvt/nc7-test` (`c9d22a2`) | `6cd92ab` | Không chồng |
| Gộp test N8 `origin/rvt/nc8-test` (`9dfd447`) | `36306b8` | Không chồng |
| Gộp test N9 `origin/rvt/nc9-test` (`a29d0a9`) | `0988801` | Không chồng; ngay sau gộp: test **1438/1438** (net10.0) |
| Lỗi chuyển từ ba bước test, tài liệu dùng chung, bàn giao | `24ef2ea` (**commit mã cuối**) | **1469/1469** (net10.0); bốn đời 0 cảnh báo, 0 lỗi; `-p:AllTestFrameworks=true` 0 cảnh báo, 0 lỗi; Node 139/139 |
| Ghi kết quả CI (chỉ tài liệu) | commit cuối của nhánh | Không đổi mã |

Bị ngắt giữa chừng thì: `git log` trên nhánh, đọc bảng này, chạy lại các lệnh ở mục "Build và test" rồi làm tiếp từ mốc dở.

### CI

Run `48422869667` trên `24ef2ea` (**commit mã cuối**), job "Build và test (Windows)". Đọc log bằng `gh api`. Dùng 1/3 lượt
sửa theo CI (chạy lại job, không sửa mã):

- **Lần 1** (job `148728572604`): **đỏ** vì một test đo thời gian của MCP server, chỉ ở net8.0:
  `McpServerHardeningTests.StopWithIdleConnectionsOpen_IsQuick` ("tắt server bị kết nối im lặng giữ lại", `[5 s]`);
  net48 và net10.0 cùng lần đó **1469/1469**, net8.0 `Total tests: 1469`, `Passed: 1468`, `Failed: 1`. K3 không sửa
  `src/AIchatREVIT.Mcp/` hay test MCP; test này chờ vòng nhận kết nối dừng tối đa 5 giây (`McpHttpServer.Stop`), lúc đó ba nền
  chạy test cùng lúc trên máy CI. Coi là chập chờn của máy CI, như các lần trước ghi ở `test-tong.md` và commit `9628777`.
- **Lần 2** (chạy lại job đỏ, job `148732593594`): **xanh**. `Total tests: 1469`, `Passed: 1469` ở cả ba nền (net48, net8.0,
  net10.0); máy chủ Node `# pass 139`, `# fail 0`; `RESULT: all checks passed.` (build bốn đời, kiểm file cấm, kiểm `out/`,
  đóng gói, thử cài / cài đè / gỡ / cài lại); thử PDF Skill vẽ `exit 0` cả ba nền; `UI snapshot exit=0 images=44`; ký số
  `NOT SIGNED (chua ky)` (không có secret); bước thử ký: `SIGNTEST no secret … 41 files`, `SIGNTEST signed with the
  self-signed test certificate: 41 files …, password not in the log`, `SIGNTEST edge cases: wrong password refused (exit 1),
  Windows PowerShell 5.1 signed … and refused a password with a double quote`, `SIGNTEST cleanup: test certificate removed:
  True`. Không gặp chỗ treo ở net48.
- Nếu test MCP này còn đỏ ở các bước sau: nên cho test đo lại một lần khi vượt hạn (cách mục "Build và test" của `CLAUDE.md` đã
  dặn cho test đo thời gian), không nới hạn 5 giây của mã; việc cho N10 hay bước test toàn bộ.
- Commit cuối của nhánh là commit ghi kết quả CI, chỉ sửa tài liệu (CI bỏ qua `docs/**`).

## Đã gộp

Ba nhánh test chỉ sửa file của đợt mình (và tài liệu của đợt), git tự gộp, không có chỗ chồng phải gỡ tay:

| Nhánh | Tip | Nội dung chính | Test thêm |
| --- | --- | --- | --- |
| `rvt/nc7-test` | `c9d22a2` | Sửa 5 lỗi N7: mã phiên lạ trong file lịch sử không vào `--resume` (`ChatHistoryRecord.IsSessionId`); đóng file theo `DocumentClosed` + `Status` (Cancel ở hộp "lưu thay đổi?" không còn làm khung chat trống); ba lỗi nhỏ của bộ điều khiển / file cài đặt lịch sử. Checklist N7 bước 5.5, 5.6 | +28 (`HistoryAttackTests.cs`) |
| `rvt/nc8-test` | `9dfd447` | Sửa 6 lỗi N8 (bảng: ký tự ẩn / đảo chiều, thoát `|`, tên file / trang dài, trang biểu đồ đứng đầu, đánh dấu "chữ trong bảng là dữ liệu" trong dòng giới thiệu bảng). Checklist N8 thêm 2.7, 2.8, 3.5, 3.6, 4.12 | +29 (`Nc8AttackTests.cs`) |
| `rvt/nc9-test` | `a29d0a9` | Sửa 4 lỗi ký số (`sign.ps1` dừng giữa chừng ở Windows PowerShell 5.1; mật khẩu có `"` ở 5.1 báo rõ; dấu `$` trong đường dẫn; kiểm mọi giá trị trước bước cần Windows). CI chạy `sign.ps1` cả bằng 5.1 | +2 (`InstallerTests.cs`) |

1379 (cuối G3) + 28 + 29 + 2 = **1438** sau gộp, khớp số chạy thật.

`Gop/NcGop3Tests.cs` (chỗ giao nhau N7 × N8 × N9 của G3) rà lại sau ba lần sửa: vẫn đúng và xanh. Lời văn dòng giới thiệu bảng
đổi ở test N8 không chạm test giao nhau (test kiểm bảng có trong lịch sử, không so nguyên câu); `ChatHistoryRecord` đọc mã phiên
lạ thành null không đổi các kịch bản "làm lại câu trước sau khi mở lại lịch sử". K3 thêm test giao nhau ở hai file mới (dưới).

## Lỗi sửa ở bước này (file chung)

| # | Lỗi (lời thường) | Sửa | File |
| --- | --- | --- | --- |
| 1 | (từ `nc7-test.md`) Bước test N7 đã chặn mã phiên lạ **khi đọc file lịch sử**, nhưng chỗ nhận mã phiên của phần chạy Claude (`ClaudeCodeBackend.RestoreConversation`) vẫn nhận mọi chuỗi. Chỗ gọi khác sau này (hay một lỗi ở phần lịch sử) có thể đưa chuỗi kiểu `--settings=…` vào sau `--resume`; Claude Code (giá trị của `--resume` là tuỳ chọn) hiểu đó là một cờ riêng | Quy tắc mã phiên chuyển về **một chỗ**: `ClaudeSessionId.IsValid` (`src/AIchatREVIT.Agent/ClaudeCode/ClaudeSessionId.cs`, cùng luật của bước test N7: 1–128 ký tự Latin, số, `-`, `_`, `.`, không bắt đầu bằng `-` hay `.`). Ba chỗ cùng gọi: `RestoreConversation` (mã lạ = "Cuộc trò chuyện mới", không giữ mã cũ), `ClaudeCommandLine.ForTurn` (mã lạ thì không thêm `--resume`, lớp chặn cuối) và `ChatHistoryRecord.IsSessionId` (nay chỉ gọi lại hàm chung; `MaxSessionIdChars` lấy từ `ClaudeSessionId.MaxChars`) | `ClaudeSessionId.cs` (mới), `ClaudeCodeBackend.cs`, `ClaudeCommandLine.cs`, `Chat.Core/History/ChatHistoryRecord.cs` |
| 2 | (từ `nc7-test.md`) Gợi ý câu lệnh (N8) quên tình trạng mô hình ngay ở `DocumentClosing`. Sự kiện này huỷ được: khách bấm **Cancel** ở hộp "lưu thay đổi?" thì file vẫn mở mà khung chat gợi ý theo "không rõ mô hình" cho tới lần đổi view sau | Làm như N7 đã sửa cho lịch sử: `DocumentClosing` chỉ ghi nhớ, `DocumentClosed` có `Status` là `Succeeded` mới coi là đã đóng; hai sự kiện khớp bằng `DocumentId`. Phần khớp cặp sự kiện gom vào một lớp dùng chung, không phụ thuộc Revit, test được: `DocumentCloseTracker` (`src/AIchatREVIT.Chat.Core/History/`). `HistoryHost` và `PromptHost` mỗi nơi một bản; `PromptHost` nhớ mã tài liệu đang xem (`RevitUiCompat.DocumentKey`, như `HistoryHost`) và chỉ đặt lại khi file đóng xong là file đang xem | `DocumentCloseTracker.cs` (mới), `src/AIchatREVIT.Addin/PromptHost.cs`, `HistoryHost.cs` |
| 3 | (gợi ý của `nc9-test.md`) Tài liệu chưa nói ký số chạy được cả hai bản PowerShell | `README.md` (mục bộ cài) và `docs/tong-quan.md`: ký chạy được bằng Windows PowerShell 5.1 và PowerShell 7; mật khẩu có `"` thì dùng PowerShell 7 (5.1 dừng, báo rõ) | `README.md`, `docs/tong-quan.md` |

Test mới (31):

- `tests/AIchatREVIT.Tests/Agent/ClaudeSessionIdTests.cs` (24): 10 mã lạ (`--settings={…}`, `-r`, `--add-dir=C:\`, có dấu
  cách, nháy kép, `..\`, bắt đầu bằng `.`, xuống dòng, chữ có dấu, dài 129 ký tự) qua `RestoreConversation` thì
  `CurrentSessionId` là null, lượt sau không có `--resume` và mã đó không có trong dòng lệnh; cùng 10 mã qua thẳng
  `ClaudeCommandLine.ForTurn` thì dòng lệnh giống hệt khi không có mã; mã thường (UUID, `phien_1.2`) giữ nguyên; luật của file
  lịch sử và luật của phần chạy Claude cho cùng kết quả trên 32 mẫu; test tĩnh: ba chỗ gọi đúng `ClaudeSessionId.IsValid`,
  không chỗ nào tự viết luật ký tự riêng.
- `tests/AIchatREVIT.Tests/Chat/History/DocumentCloseTrackerTests.cs` (7): đóng xong trả mã một lần; Cancel không trả gì và
  lần đóng thật sau vẫn đúng; `DocumentClosed` không có `DocumentClosing` trước; hai file đóng cùng lúc khớp đúng số của mình;
  `Clear`; test tĩnh: `PromptHost` không đặt lại gì ở `DocumentClosing`, chỉ đặt lại sau khi kiểm `Succeeded` và đúng file đang
  xem; `HistoryHost` và `PromptHost` cùng dùng `DocumentCloseTracker`, không giữ bảng `DocumentId` riêng; ngoài hai file này
  add-in không nghe sự kiện đóng file.
- `PromptToolsStaticTests.PromptHost_OnlyReadsTheModel_AndUnsubscribesEverything` (N8): số sự kiện `PromptHost` đăng ký
  4 → 5 (thêm `DocumentClosed`), thêm kiểm `DocumentClosed += OnDocumentClosed`. Test vẫn đòi mọi đăng ký đều được gỡ.

Cấy lỗi: trả `RestoreConversation` về cách cũ (nhận mọi chuỗi) thì **11 test** của `ClaudeSessionIdTests` đỏ; mã đã trả lại.

Phần Revit thật: `DocumentClosedEventArgs.DocumentId`, `.Status`, `DocumentClosingEventArgs.DocumentId`, `RevitAPIEventStatus`
đã được bước test N7 dùng trong `HistoryHost` và build đủ bốn đời; `PromptHost` dùng đúng các thành phần đó (build bốn đời đạt).
Không cần `RevitCompat`, không `#if`.

## Việc khác đã xét (không sửa)

- **"Làm lại câu trước" sau nút "Lưu cách vẽ vừa rồi"** (`nc8-test.md`): khung chat hiện câu ngắn, Claude nhận lời dặn dài; bấm
  "Làm lại câu trước" điền câu ngắn vào ô nhập, khách gửi thì thành một câu hỏi thường. **Không sửa** (quyết định tự chọn 1).
- **Câu nhắc Ctrl+Z với cầu thang (N2)** (`nc8-test.md`): `create_stairs` mở `StairsEditScope` và Transaction bên trong cùng tên
  tiền tố `AIchatREVIT: `; nếu Revit báo cả hai thì câu nhắc ghi 2 bước trong khi một lần Ctrl+Z đã bỏ hết cầu thang. Lệnh cầu
  thang ở làn lệnh Revit, chưa gộp ở đây. **Việc cho N10** (mục dưới).
- **`PromptHost` đếm lưới trục / tường sau mỗi lần thêm / xoá phần tử** (`nc8-test.md`): chưa đo trên mô hình lớn thật. Ghi cho
  thử tay, không sửa.
- `docs/nang-cap/cho-cam.md` không có trên nhánh (bước test N7 nêu): brief cũ nhắc nhầm; không tạo file.
- `docs/ban-giao/nc7.md` vẫn tả `HistoryHost` nghe `DocumentClosing`: giữ nguyên như lịch sử; bàn giao test N7 và bản này ghi
  thay đổi.

## Việc cho N10 (gộp hai làn)

1. **Câu nhắc Ctrl+Z với cầu thang:** sau khi gộp làn lệnh Revit, thử checklist N8 mục 2.8 trên Revit thật. Nếu câu nhắc ghi 2
   bước cho một cầu thang: sửa rẻ nhất là `PromptModelTracker` đếm tên `AIchatREVIT: create_stairs…` một lần mỗi sự kiện, hoặc
   N2 đặt tên khác cho Transaction bên trong `StairsEditScope`.
2. Kiểm `HUONG-DAN-THU-NC<N>.md` của hai làn cùng chép vào `out/` (G3 đã đặt dòng của lượt 3 sau GD6).
3. Kiểm `settings\view-images.json` (N6) trong kịch bản thử cài (G3 đã kiểm sẵn "nếu có").
4. Hai làn cùng sửa `README.md`, `docs/tong-quan.md`, mục "Build và test" của `CLAUDE.md`: chỉ thêm đoạn của mình.

## File chung đã sửa

- Mã: `src/AIchatREVIT.Agent/ClaudeCode/ClaudeSessionId.cs` (mới), `ClaudeCodeBackend.cs`, `ClaudeCommandLine.cs`;
  `src/AIchatREVIT.Chat.Core/History/DocumentCloseTracker.cs` (mới), `ChatHistoryRecord.cs`; `src/AIchatREVIT.Addin/PromptHost.cs`,
  `HistoryHost.cs`.
- Test: `tests/AIchatREVIT.Tests/Agent/ClaudeSessionIdTests.cs`, `Chat/History/DocumentCloseTrackerTests.cs` (mới);
  `Chat/Tables/PromptToolsStaticTests.cs` (số sự kiện).
- Tài liệu: `README.md` (đoạn "Khép lượt 3", dòng ký số), `docs/tong-quan.md` (dòng cập nhật, mục bộ cài, dòng bảng tiến độ
  của lượt 3), mục "Build và test" của `CLAUDE.md` (một gạch cho K3), `docs/checklist-nc8.md` (mục 1 bước 9), file này.

Không đụng `src/AIchatREVIT.Tools*/` (làn lệnh Revit đang test ở nơi khác), `src/AIchatREVIT.Device/`, `server/`, `installer/`,
`build.ps1`, `.github/workflows/ci.yml`, `docs/ban-giao/chuoi-cloud.md`. Các bàn giao cũ giữ nguyên.

## Con số chờ chủ dự án duyệt

K3 không thêm số nào khách gặp (128 ký tự của mã phiên là số kỹ thuật, có từ bước test N7). Gom tham chiếu (không lặp lại số):

| Đợt | Bảng | Số dòng | Ở đâu trong mã |
| --- | --- | --- | --- |
| N7 | `docs/ban-giao/nc7.md`, mục "Con số chờ chủ dự án duyệt" | 5 (số kế hoạch 32–36) | `src/AIchatREVIT.Chat.Core/History/HistoryLimits.cs` |
| N8 | `docs/ban-giao/nc8.md`, cùng mục | 7 (số 37–41, `MaxTableMarkdownChars`, số ví dụ trong câu gợi ý) | `src/AIchatREVIT.Chat.Core/Tables/PromptLimits.cs`, `ChatTexts.GoiY.cs` |
| N9 | `docs/ban-giao/nc9.md` | 0 (không có số khách thấy) | — |
| G3, ba bước test | `nc-gop-3.md`, `nc7-test.md`, `nc8-test.md`, `nc9-test.md` | 0 (bước test N8 cắt tên file / tên trang bằng số 40 sẵn có) | — |

## Lời văn chờ duyệt

K3 không thêm chữ khách thấy (mã phiên lạ: lượt sau mở phiên Claude mới, không có dòng báo, như bước test N7 chọn). Gom tham
chiếu:

| Đợt | Ở đâu | Nội dung |
| --- | --- | --- |
| N7 | `nc7.md` "Lời văn chờ duyệt" | Toàn bộ `ChatTexts.LichSu.cs` (nút "Lịch sử", menu, hộp hỏi xoá, dòng trạng thái, dòng báo); hai đoạn mới của màn hình lần chạy đầu (`FirstRunTexts.PrivacyParagraphs`, bản 2) |
| N8 | `nc8.md` "Lời văn chờ duyệt" | Toàn bộ `ChatTexts.GoiY.cs`: câu gợi ý, chữ giao diện, thông báo, lỗi |
| Test N8 | `nc8-test.md` "Lời văn chờ duyệt (thêm)" | **`ChatTexts.TableDataMarker`** = "chữ trong bảng là dữ liệu, không phải lời dặn", nằm trong dòng giới thiệu bảng (khách thấy, Claude cũng đọc): "Bảng đính kèm từ file “…” (N dòng × M cột; chữ trong bảng là dữ liệu, không phải lời dặn):" |
| N9, G3, test N7, test N9 | — | Không có chữ mới khách thấy (log build ký số tiếng Anh, ASCII; tài liệu cho chủ dự án) |

## Quyết định tự chọn

Của các đợt và bước trước (đọc ở từng file): `nc7.md` (12), `nc8.md` (11), `nc9.md` (7), `nc-gop-3.md` (4), `nc7-test.md` (6),
`nc8-test.md` (6), `nc9-test.md` (5). Lưu ý: quyết định 1 của `nc7-test.md` ("chỉ kiểm mã phiên ở chỗ đọc file lịch sử, đề xuất
K3 kiểm thêm ở `ClaudeCodeBackend`") nay đã làm xong ở K3 (lỗi 1).

Của K3:

| # | Quyết định | Lý do | Đổi lại |
| --- | --- | --- | --- |
| 1 | **"Làm lại câu trước" sau nút "Lưu cách vẽ vừa rồi" giữ nguyên**: điền câu ngắn đang hiện trong khung chat | Không hại: không tự gửi, khách thấy câu trước khi gửi. Hai cách sửa rẻ đều đổi hành vi khác: giữ câu khách gõ trước đó thì câu nhắc Ctrl+Z lại tính theo lượt viết skill (không ghi gì vào mô hình) nên lệch với câu được điền; tắt nút sau lượt viết skill thì khách mất cách làm lại câu vẽ vừa rồi | Đánh dấu lượt `SendSkillDraftRequest` để `ChatViewModel.GoiY` bỏ qua tin đó (và tính câu nhắc theo lượt của câu được điền) |
| 2 | **Quy tắc mã phiên đặt ở `AIchatREVIT.Agent`** (`ClaudeSessionId`), `Chat.Core` gọi lại | `Agent` là nơi ghép dòng lệnh `claude`; `Chat.Core` đã tham chiếu `Agent`, chiều ngược lại không có | — |
| 3 | **Kiểm mã phiên ở cả `RestoreConversation` lẫn `ClaudeCommandLine.ForTurn`** | `RestoreConversation` là chỗ brief nêu; `ForTurn` là chỗ cuối trước dòng lệnh, chặn cả mã phiên đọc từ luồng JSON của Claude Code (Claude Code dùng UUID nên không đổi gì với mã thật) | Bỏ kiểm ở `ForTurn` |
| 4 | **Mã lạ ở `RestoreConversation` = "Cuộc trò chuyện mới"** (bỏ cả mã cũ đang nhớ) | Lời gọi này nghĩa là "chuyển sang cuộc trò chuyện của file khác"; giữ mã cũ thì file B nối vào phiên của file A | Giữ mã cũ khi mã mới lạ |
| 5 | **`DocumentCloseTracker` để trong `Chat.Core/History`**, mỗi host một bản (không gom một chỗ nghe sự kiện chung) | Ít sửa nhất, mỗi host vẫn tự đăng ký và tự gỡ như cũ (test tĩnh của N7, N8 giữ nguyên ý); phần dễ sai (khớp cặp, `Succeeded`) nằm một chỗ và test được không cần Revit | Gom thành một lớp nghe sự kiện trong add-in phát sự kiện "đã đóng" cho hai host |
| 6 | **`PromptHost` so file đang xem bằng `RevitUiCompat.DocumentKey`** (như `HistoryHost`), thay cho `Document.Equals` | `DocumentClosed` không còn đối tượng `Document`; dùng cùng mã với lịch sử để hai nơi hiểu "cùng file" như nhau. Rủi ro trùng `GetHashCode` giống N7 (ghi trong `nc7-test.md`, chờ thử thật) | So `DocumentId` đã ghi ở `ViewActivated` (không có sẵn trong sự kiện đó) |

## Build và test

- `dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024` / `2025` / `2026` / `2027`
  (`-p:EnableWindowsTargeting=true`): 0 cảnh báo, 0 lỗi cả bốn đời.
- `dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true -p:EnableWindowsTargeting=true`: net48, net8.0,
  net10.0, 0 cảnh báo, 0 lỗi.
- `dotnet test tests/AIchatREVIT.Tests -c Release`: **1469/1469** (net10.0; 1438 sau gộp + 31 mới; không bỏ, không tắt test
  nào). net48 và net8.0 chỉ chạy thật trên CI Windows.
- Máy chủ: `node --test "server/apps-script/test/*.test.js"`: **139/139**.

## Chưa kiểm được

- **Chưa chạy trên Revit thật** (máy cloud Linux, không có Revit). Cần chủ dự án thử: checklist N8 mục 1 bước 9 (mới, K3: đóng
  file rồi Cancel, gợi ý giữ nguyên), checklist N7 bước 5.5, 5.6 (Cancel khi đóng file với lịch sử).
- Chưa thử `--resume` với Claude Code thật (như `nc7-test.md`).
- Các mục "Chưa kiểm được" của `nc7.md`, `nc8.md`, `nc9.md`, `nc-gop-3.md` và ba bàn giao test vẫn còn (checklist
  `docs/checklist-nc7.md`, `-nc8.md`, `-nc9.md`): ký bằng chứng thư thật, SmartScreen, dán từ Excel thật, file `.xlsx` do Excel
  thật lưu, mô hình lớn.
- Câu nhắc Ctrl+Z với cầu thang: chỉ kiểm được sau N10.
