# Bàn giao giai đoạn 2: Kết nối Claude Code, đăng nhập và đăng xuất

Nhánh `rvt/gd2-claude-code`, tách từ `b225eb4` (commit cuối của bước test giai đoạn 1 đã gộp quy tắc mới nhất). Làm
09/12/2026 trên máy cloud Linux (.NET SDK 10.0.405, PowerShell 7.7.1, Claude Code 2.1.340 chỉ để xem `--version` và
`--help`). **Chưa chạy trên Revit thật, chưa chạy với Claude Code thật** (không được chạy `claude -p` hay `claude auth`
trên máy build): mọi phần chạy nền đã thử bằng chương trình giả `tests/AIchatREVIT.FakeClaude`.

## Tiến độ

- [x] Tìm `claude.exe` trên máy khách (biến ghi đè, bản cài native, PATH, npm, WinGet).
- [x] Chạy `claude -p` ẩn cho mỗi tin nhắn, câu hỏi qua stdin UTF-8, không cửa sổ, không rò handle; dòng lệnh khoá chặt
  (mục "Dòng lệnh add-in chạy").
- [x] Đọc luồng JSON (`stream-json`) chịu được dòng hỏng, dòng quá dài, trường lạ; JSON tự viết ở project
  `AIchatREVIT.Json` dùng chung cho giai đoạn 3 (Mcp không tham chiếu Agent).
- [x] Giữ cuộc trò chuyện bằng `--resume <session_id>`; "Cuộc trò chuyện mới" quên phiên; Dừng rồi Mới không lẫn chữ.
- [x] Dừng: tắt cả cây tiến trình (Windows Job Object, dự phòng `Process.Kill(true)` qua reflection trên .NET 8/10),
  không chặn luồng giao diện.
- [x] Đăng nhập / Đăng xuất / Kiểm lại trên khung chat, dùng lệnh `claude auth …` của chính Claude Code.
- [x] Báo lỗi tiếng Việt (chưa cài, bản cũ, chưa đăng nhập, hết hạn mức, mất mạng, máy chủ lỗi, quá giờ, dừng bất
  thường…), che thông tin nhạy cảm trong mọi chi tiết lỗi.
- [x] Kiểm phiên bản Claude Code (tối thiểu, bản đã đối chiếu).
- [x] Thư mục làm việc trống riêng và file quy tắc `revit-rules.md` trong `%LocalAppData%\AIchatREVIT\`.
- [x] Cách ly khỏi cài đặt riêng của người dùng (`--restricted`, `--strict-mcp-config`, biến môi trường).
- [x] Giao diện: dòng tài khoản, hộp xác nhận Đăng xuất theo theme, sửa chữ Giới thiệu và mô tả nút Chat, gom chữ hiện
  dần.
- [x] Test: 369/369 trên net10.0 (Linux), biên dịch đủ ba nền test; 19 lần cố ý làm hỏng mã đều bị test bắt.
- [x] Build bốn đời Revit 0 cảnh báo 0 lỗi; `build.ps1` chép `docs/checklist-gd2.md` thành `out/HUONG-DAN-THU.md`.
- [x] Tài liệu: bàn giao này, `docs/checklist-gd2.md`, `README.md`, `docs/tong-quan.md`, `CLAUDE.md` (Cấu trúc, Build
  và test).
- [x] CI Windows trên commit mã cuối `efde4aa`: **xanh** (lần chạy `48200617670`), test 369/369 trên cả net48, net8.0,
  net10.0. Đã chạy lại test trên Linux sau commit đó: 369/369.
- [ ] Chủ dự án thử tay theo `docs/checklist-gd2.md`. **Chưa chạy trên Revit thật, chưa chạy với Claude Code thật.**
- [ ] Bước test giai đoạn 2 (agent khác).

## Đã làm

### Project mới

| Project | Nền | Việc |
| --- | --- | --- |
| `src/AIchatREVIT.Json` | netstandard2.0 | `JsonValue` (null, bool, số giữ nguyên chữ, chuỗi, mảng, object giữ thứ tự), `JsonParser` (giới hạn độ sâu 256, lỗi có vị trí, nhận UTF-16 cặp đôi, từ chối số và escape sai), `JsonWriter` (escape đủ, cả U+2028 / U+2029). Không thư viện ngoài. Agent dùng bây giờ, Mcp dùng ở giai đoạn 3 |
| `tests/AIchatREVIT.FakeClaude` | net48 / net8.0 / net10.0 (giống test) | `claude.exe` giả cho test: đọc kịch bản (dòng JSON in ra nguyên văn, `@echo-args`, `@echo-stdin`, `@echo-env`, `@echo-cwd`, `@sleep`, `@stderr`, `@exit`, `@spawn-child`, `@raw-hex`), giả `--version`, `auth status`, `auth logout`. Không đóng gói, không vào `out/` |

### Agent (`src/AIchatREVIT.Agent`)

- `Processes/`: `IProcessLauncher` / `IChildProcess` (test thay bằng tiến trình giả), `SystemProcessLauncher` (ẩn cửa
  sổ, `UseShellExecute=false`, chuyển hướng ba luồng không mã hoá ký tự để tự đọc UTF-8, biến môi trường thêm / gỡ,
  `KillTreeOnClose` gắn tiến trình vào Job Object "kill on close" ngay sau khi chạy), `WindowsJobObject` (P/Invoke
  `CreateJobObject`, `SetInformationJobObject`, `AssignProcessToJobObject`, `TerminateJobObject`), `WindowsCommandLine`
  (ghép tham số theo quy tắc trích dẫn của CRT, có `Split` để test vòng tròn), `Utf8LineReader` (đọc từng dòng UTF-8,
  bỏ BOM, bỏ `\r`, dòng dài quá 16 MB thì bỏ qua và đếm), `ProcessCapture` (chạy lệnh ngắn, giới hạn đầu ra, quá giờ
  thì tắt).
- `ClaudeCode/`:
  - `ClaudeLocator`: thứ tự tìm, cái đầu tiên có thật thì dùng: biến `AIchatREVIT_CLAUDE_PATH` → `%USERPROFILE%\.local\bin\claude.exe`
    (trình cài native) → từng thư mục trong PATH của tiến trình, người dùng, máy (bỏ `WindowsApps`; nhận `claude.exe`,
    hoặc `claude.cmd` của npm thì đi tới `node_modules\@anthropic-ai\claude-code\bin\claude.exe`) → `%APPDATA%\npm` →
    `%LOCALAPPDATA%\Microsoft\WinGet\Links`. Đọc PATH của người dùng / máy từ registry qua `Environment`, nên Claude Code
    cài sau khi Revit đã mở vẫn tìm thấy (bấm **Kiểm lại**). Trên Windows kiểm 2 byte đầu `MZ` để bỏ file hỏng.
  - `ClaudeVersion` / `ClaudeVersionPolicy`: đọc dòng đầu `x.y.z (Claude Code)`; dưới 2.1.248 → báo cập nhật; cùng số
    chính và số phụ với 2.1.340 → coi như đã đối chiếu; khác → nhắc một lần mỗi phiên Revit.
  - `ClaudeCommandLine`: dòng lệnh và biến môi trường (mục "Dòng lệnh add-in chạy").
  - `ClaudeStreamParser` / `ClaudeStreamEvents`: dịch từng dòng JSON thành sự kiện; dòng không phải JSON, kiểu lạ,
    trường lạ đều bỏ qua; sự kiện của agent con (`parent_tool_use_id` có giá trị) không lẫn vào chữ trả lời.
  - `ClaudeCodeBackend` (thay `EchoChatBackend` trong add-in; Echo giữ cho test): mỗi tin một tiến trình; ghi câu hỏi
    vào stdin ở luồng nền rồi đóng; đọc stdout ở luồng riêng; đồng hồ canh khởi động, im lặng, thoát sau kết quả; chữ
    hiện dần từ `text_delta`, không lặp khi có cả `assistant`; hai tin trả lời khác nhau cách một dòng trống; trạng
    thái "Claude đang dùng lệnh …" khi Claude gọi lệnh; báo thử lại khi mất mạng; số phiên giữ trong bộ nhớ, đổi
    "thế hệ" khi bấm Cuộc trò chuyện mới để lượt cũ đang dừng không ghi đè phiên mới.
  - `ClaudeErrorMapper`: từ kết quả, lỗi của tin trả lời, mã HTTP, sự kiện hạn mức, stderr, mã thoát → một câu tiếng
    Việt có cách sửa. `--resume` hỏng (phiên không còn) thì quên phiên và nói rõ.
  - `SensitiveText`: che `sk-ant-…`, `Bearer …`, `token=` / `password:`…, email, chuỗi dài giống mã; cắt chi tiết còn
    300 ký tự. Mọi chi tiết lỗi lấy từ Claude Code đi qua đây trước khi hiện.
  - `TextBatcher`: chữ đầu tiên hiện ngay, sau đó gom, đẩy lên giao diện nhiều nhất 10 lần mỗi giây.
  - `ClaudeInstallation`: tìm + đọc phiên bản, nhớ kết quả; **Kiểm lại** tìm lại từ đầu.
  - `ClaudeWorkspace`: `%LocalAppData%\AIchatREVIT\claude-work\` (thư mục làm việc trống) và
    `%LocalAppData%\AIchatREVIT\claude\revit-rules.md` (quy tắc, viết lại mỗi lượt bằng file tạm rồi thay).
  - `ClaudeAccountService`: `claude auth status` (ẩn) → trạng thái; Đăng nhập mở `claude auth login` trong cửa sổ lệnh
    thấy được, chờ cửa sổ đóng rồi kiểm lại; Đăng xuất chạy `claude auth logout` ẩn rồi kiểm lại. Không lưu, không in
    email, tổ chức hay mã nào; cách đăng nhập lạ chỉ hiện chữ "khác".
  - `ClaudeCodeServices.CreateDefault()`: ráp các phần trên cho add-in.
  - `AgentTexts`: mọi chữ tiếng Việt của phần này ở một chỗ.
- `IChatTurnSink` thêm `ReportCompleted(summary)` để dòng trạng thái hiện "Sẵn sàng · xong sau … giây · …".

### Khung chat

- `ChatViewModel`: nhận thêm `IAccountService` và `IChatPrompts` (đều tuỳ chọn, test cũ không đổi). Dòng tài khoản
  (chữ, chú thích khi rê chuột), lệnh Đăng nhập / Đăng xuất / Kiểm lại (mờ khi đang trả lời hoặc đang làm việc tài
  khoản), kiểm tài khoản lần đầu khi khung chat hiện (không lúc Revit khởi động), Đăng xuất hỏi xác nhận, gửi tin lỗi
  vì Claude Code thì lặng lẽ kiểm lại tài khoản.
- `ChatPane.xaml`: thêm hàng tài khoản dưới thanh công cụ; mọi màu, khoảng cách lấy từ theme.
- `ConfirmWindow` + `WpfChatPrompts`: hộp xác nhận theo theme Revit, nút Huỷ là mặc định (Enter / Esc).
- `AboutWindow`: chữ lấy từ `ChatTexts.AboutDescription` (không còn "trả lời giả"); `RibbonSetup`: mô tả dài của nút
  Chat viết lại.
- `ChatPaneHost`: dùng `ClaudeCodeServices.CreateDefault()` thay `EchoChatBackend`.

### Khác

- `AIchatREVIT.sln` thêm hai project mới; `build.ps1` chép `docs/checklist-gd2.md`.
- Test cũ cập nhật: `BuildLayoutTests` (Json là project dùng chung, chỉ được tham chiếu Json; Mcp không tham chiếu
  Agent; sln có hai project mới), `RepoHygieneTests`, `ProjectNameTests` (cho phép tên cũ ở bước 0 của checklist mới).

## Dòng lệnh add-in chạy

Mỗi tin nhắn (thư mục làm việc `%LocalAppData%\AIchatREVIT\claude-work`, câu hỏi ghi vào stdin rồi đóng):

```
claude.exe -p --output-format stream-json --verbose --include-partial-messages --tools "" --strict-mcp-config
  --allowedTools mcp__aichatrevit__* --permission-mode dontAsk --restricted --disable-slash-commands
  --append-system-prompt-file %LocalAppData%\AIchatREVIT\claude\revit-rules.md [--resume <session_id>]
```

(một dòng; xuống dòng ở đây cho dễ đọc. Giai đoạn 3 thêm `--mcp-config <file>` ngay sau `--strict-mcp-config`.)

| Cờ | Vì sao |
| --- | --- |
| `-p` | Chạy không tương tác, in kết quả rồi thoát. Câu hỏi đọc từ stdin khi không có tham số câu hỏi (tài liệu headless) |
| `--output-format stream-json` | Mỗi sự kiện một dòng JSON để hiện dần và biết lỗi |
| `--verbose` | Bắt buộc đi cùng `stream-json` ở chế độ `-p` |
| `--include-partial-messages` | Có `stream_event` / `text_delta` để chữ hiện dần thay vì cả đoạn một lúc |
| `--tools ""` | Tắt mọi công cụ có sẵn (Bash, Read, Write, WebFetch…). Quy tắc của dự án |
| `--strict-mcp-config` | Chỉ nạp MCP server trong `--mcp-config`; MCP server riêng của người dùng không nạp. Giai đoạn 2 chưa có file nên không có MCP server nào |
| `--allowedTools mcp__aichatrevit__*` | Chỉ lệnh của MCP server AIchatREVIT chạy không cần hỏi |
| `--permission-mode dontAsk` | Lệnh ngoài danh sách cho phép thì từ chối, không hỏi (không có người trả lời ở chế độ `-p`) |
| `--restricted` | Bỏ công cụ chạy mã và WebFetch, bỏ qua cài đặt user / project / local (hook, plugin, quyền riêng của người dùng), từ chối `bypassPermissions`. Có từ 2.1.248 nên đó là bản tối thiểu |
| `--disable-slash-commands` | Câu bắt đầu bằng `/` là chữ thường, không thành lệnh / skill của Claude Code |
| `--append-system-prompt-file <file>` | Thêm quy tắc vẽ của AIchatREVIT (tiếng Anh, trong `ClaudeWorkspace.RevitRules`) vào sau lời dặn hệ thống mặc định |
| `--resume <id>` | Từ tin thứ hai: nối đúng cuộc trò chuyện (id lấy từ `session_id` của sự kiện `system/init` hoặc `result`) |

Không dùng `--bare` (bỏ đăng nhập bằng gói Claude, chỉ nhận API key), không dùng `--dangerously-skip-permissions` hay
`bypassPermissions`.

Biến môi trường cho tiến trình con: gỡ `CLAUDE_CODE_SIMPLE` (bật chế độ giống `--bare`) và `CLAUDECODE` (để claude
không tưởng mình chạy lồng); đặt `CLAUDE_CODE_DISABLE_CLAUDE_MDS=1` (không nạp CLAUDE.md nào),
`CLAUDE_CODE_DISABLE_AUTO_MEMORY=1` (không đọc / ghi bộ nhớ tự động), `CLAUDE_CODE_STARTUP_FAILURE_RESULTS=1` (lỗi lúc
khởi động vẫn có dòng `result` kèm lý do). Không đặt `CLAUDE_CONFIG_DIR`, không đụng `ANTHROPIC_API_KEY`.

Lệnh khác: `claude --version` (ẩn), `claude auth status` (ẩn; bản 2.1.340 mặc định in JSON, không thêm `--json` để bản
cũ hơn vẫn chạy), `claude auth login` (cửa sổ lệnh thấy được, ngoài Job Object để người dùng tự đóng),
`claude auth logout` (ẩn). Mọi lần chạy đều qua `ClaudeCommandLine`; test kiểm từng cờ, thứ tự, và không có `--bare`.

## Đã kiểm thế nào

### Test tự động

`dotnet test tests/AIchatREVIT.Tests -c Release` trên Linux: **369/369 đạt** (net10.0; trước giai đoạn 2 là 134).
`dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true`: biên dịch đủ net48, net8.0, net10.0, 0
cảnh báo. Test mới chính:

| Nhóm | File | Kiểm gì |
| --- | --- | --- |
| JSON | `Agent/JsonTests.cs` | Đọc / ghi đủ kiểu, số giữ nguyên chữ, escape, cặp UTF-16, U+2028; đầu vào hỏng (thiếu ngoặc, dấu phẩy thừa, số sai, escape sai, quá sâu) báo lỗi có vị trí, không ném lỗi lạ |
| Đọc dòng, dòng lệnh | `Agent/LineReaderAndCommandLineTests.cs` | BOM, `\r\n`, dòng cuối không xuống dòng, chữ UTF-8 cắt giữa hai lần đọc, dòng quá dài bỏ qua mà dòng sau vẫn đọc; ghép tham số Windows vòng tròn (nháy, gạch chéo ngược, rỗng, khoảng trắng); dòng lệnh đủ cờ, đúng thứ tự, không `--bare`, có `--resume` khi có phiên; biến môi trường |
| Tìm claude.exe, phiên bản | `Agent/LocatorAndVersionTests.cs` | Thứ tự tìm trên hệ file giả, bỏ WindowsApps, shim npm, `%VAR%` trong PATH, file không phải exe; đọc và so phiên bản, bản cũ / mới / đã đối chiếu |
| Luồng JSON, lỗi | `Agent/StreamParserAndErrorTests.cs`, `Agent/StreamSamples.cs` | Mẫu sự kiện theo tài liệu; dòng hỏng, kiểu lạ, trường thiếu; agent con; ánh xạ từng loại lỗi ra câu tiếng Việt; che thông tin nhạy cảm |
| Bên trả lời | `Agent/ClaudeCodeBackendTests.cs` | Tiến trình giả: chữ hiện dần không lặp, gom chữ (2000 mảnh), dòng trống giữa hai tin, nhớ và quên phiên, Dừng (kể cả khi tắt chậm), Dừng rồi Mới, quá giờ khởi động, không tự thoát sau kết quả, thử lại, hết hạn mức, lỗi `--resume`, thoát bất thường có che dữ liệu, câu quá dài, chưa cài, không chạy được, nhắc phiên bản một lần, báo MCP, báo im lặng |
| Tài khoản, cài đặt | `Agent/AccountAndInstallationTests.cs` | Đọc `auth status` (đăng nhập, chưa, JSON hỏng, cách đăng nhập lạ không lộ chữ), Đăng nhập / Đăng xuất / quá giờ, nhớ kết quả tìm, thư mục làm việc và file quy tắc |
| Tiến trình thật | `Agent/RealProcessTests.cs` | Chạy `AIchatREVIT.FakeClaude` thật: tham số qua nguyên vẹn, stdin UTF-8 30 000 ký tự, biến môi trường bị gỡ / đặt, thư mục làm việc, **Dừng tắt cả tiến trình cháu** (kiểm `/proc` trên Linux, Job Object trên Windows CI), thoát bất thường, `--version` và `auth status` qua tiến trình thật |
| Khung chat | `Chat/ChatViewModelAccountTests.cs` | Dòng tài khoản, nút mờ đúng lúc, Đăng xuất hỏi rồi mới làm, Huỷ thì không làm, lỗi Claude Code thì kiểm lại tài khoản, dòng trạng thái "Sẵn sàng · …" |
| Bố cục | `BuildLayoutTests.cs`, `RepoHygieneTests.cs`, `ProjectNameTests.cs` | Json dùng chung, Mcp không tham chiếu Agent, sln đủ project, checklist mới có bước gỡ bản tên cũ, `build.ps1` chép checklist mới |

### Cố ý làm hỏng mã để xem test có bắt

Một script tạm (không commit) sửa từng chỗ trong mã, chạy test, rồi trả lại nguyên văn. 19/19 lần đều bị bắt: bỏ
`--strict-mcp-config`; thêm `--bare`; không lọc agent con; không bỏ WindowsApps; không kiểm `MZ`; bỏ "thế hệ" phiên;
tắt tiến trình đồng bộ trên luồng giao diện; chỉ tắt tiến trình cha; giữ `\r`; ánh xạ sai trạng thái đăng nhập; không
che email; không gom chữ; so phiên bản tối thiểu sai dấu; không ghi file quy tắc; đăng xuất không hỏi; lặp chữ; không
đóng stdin; lộ chữ cách đăng nhập lạ; escape JSON sai.

### Build

`dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=<đời>` cho 2024, 2025, 2026, 2027 (xoá `bin` / `obj`
trước mỗi đời): **0 cảnh báo, 0 lỗi** cả bốn. Thư mục add-in có 7 dll `AIchatREVIT.*` (thêm `AIchatREVIT.Json.dll`).
`build.ps1` và `tests/AIchatREVIT.LoopbackProbe/run-as-standard-user.ps1` qua bộ phân tích cú pháp PowerShell 7.7.1, 0
lỗi.

### CI

Lần chạy `48200617670` trên commit `efde4aa` (09/12/2026): **xanh** ngay lần đầu, không cần lượt sửa. `build.ps1` trên
Windows: build bốn đời 0 cảnh báo 0 lỗi, mỗi đời có `AIchatREVIT.Json.dll`; test **369/369 trên net48, 369/369 trên
net8.0, 369/369 trên net10.0** (gồm test tiến trình thật: Dừng tắt cả tiến trình cháu qua Job Object trên Windows);
thử cổng `127.0.0.1` bằng tài khoản thường đạt; `out/HUONG-DAN-THU.md` là checklist giai đoạn 2; artifact
`AIchatREVIT-addin-efde4aa…`.

## Con số chờ chủ dự án duyệt

Đều nằm ở `src/AIchatREVIT.Agent/ClaudeCode/ClaudeCodeLimits.cs`, đổi một chỗ.

| Số đề xuất | Dùng ở đâu | Khách thấy gì | Vì sao |
| --- | --- | --- | --- |
| 60 giây | Chờ Claude Code khởi động (tới dòng JSON đầu tiên) | Quá thì tin đỏ "Claude Code không phản hồi sau 60 giây…" | Lần đầu chạy trên máy chậm có thể mất 10–20 giây; 60 giây đủ rộng mà khách không chờ vô hạn |
| 120 giây | Đang chạy mà im lặng | Tin hệ thống "Claude Code vẫn đang làm… (đã 120 giây)"; không tắt | Câu trả lời dài hay suy nghĩ lâu là bình thường; chỉ nhắc để khách biết chưa treo |
| 100 ms | Gom chữ hiện dần | Chữ hiện 10 lần mỗi giây | Đủ mượt mắt, giao diện Revit không bị dồn hàng nghìn lần cập nhật |
| 100 000 ký tự | Độ dài tối đa một câu hỏi | Quá thì tin đỏ báo câu quá dài | Claude Code nhận tối đa 10 MB qua stdin; 100 000 ký tự đã gấp nhiều lần một yêu cầu vẽ |
| 20 giây | Chờ `claude --version`, `auth status`, `auth logout` | Quá thì báo "Claude Code không phản hồi" | Các lệnh này thường xong dưới 2 giây |
| 10 giây | Đã có kết quả mà Claude Code chưa tự thoát | Không thấy gì (tiến trình bị tắt ngầm) | Tránh tiến trình treo sau khi đã trả lời xong |
| 2.1.248 | Bản Claude Code tối thiểu | Bản cũ hơn: tin đỏ kèm cách cập nhật (`claude update`) | Bản đầu tiên có `--restricted` (tài liệu CLI reference) |
| 2.1.340 | Bản đã đối chiếu | Khác số chính / số phụ: nhắc một lần "có thể đã đổi cách chạy nền" | Bản có trên máy build lúc đối chiếu `--help` |

Số kỹ thuật (khách không thấy, không phải duyệt): đồng hồ canh 250 ms; dòng JSON tối đa 16 MB; chi tiết lỗi tối đa 300
ký tự; đầu ra lệnh ngắn tối đa 256 KB; giữ 8 KB cuối stderr của lượt chat, 4 KB của lệnh ngắn; chờ 5 giây cho tiến trình
thoát sau khi tắt; chờ 2 giây cho stderr.

## Quyết định tự chọn

1. **JSON tự viết** (`AIchatREVIT.Json`), không thêm thư viện ngoài: tránh xung đột phiên bản `System.Text.Json` /
   Newtonsoft với Revit và add-in khác. Mcp dùng lại ở giai đoạn 3.
2. **Câu hỏi qua stdin**, không trên dòng lệnh: không lo trích dẫn, giới hạn độ dài dòng lệnh Windows, hay cờ nhận
   nhiều giá trị nuốt mất câu hỏi.
3. **Thêm `--restricted` và `--disable-slash-commands`** ngoài các cờ quy tắc bắt buộc: chặn cài đặt riêng của người
   dùng (hook, plugin, quyền) và lệnh `/…`. Hệ quả: cần Claude Code từ 2.1.248.
4. **Dùng chung phiên đăng nhập với Claude Code trên máy** (không đặt `CLAUDE_CONFIG_DIR`): đây là điểm "Đăng xuất" còn
   chờ chủ dự án chốt. Chọn chung vì rẻ, đổi lại được (đổi sang riêng chỉ cần đặt một biến), và khách đã đăng nhập
   Claude Code thì dùng được ngay. Hệ quả: Đăng xuất trong Revit là đăng xuất cả máy; hộp xác nhận nói rõ điều này.
5. **Không chặn cách đăng nhập nào** (API key, Team, Enterprise, nhà cung cấp đám mây): điểm này còn chờ chốt; chặn
   sau dễ, gỡ chặn khó giải thích với khách. Dòng tài khoản nói rõ đang dùng cách nào.
6. **Quy tắc vẽ qua `--append-system-prompt-file`**, viết lại file mỗi lượt. Theo tài liệu, lời dặn hệ thống được ghi
   lại ở lần hỏi đầu và dùng lại khi `--resume` (mặc định `--system-prompt-snapshot on`): đổi quy tắc chỉ áp dụng cho
   cuộc trò chuyện mới. Giai đoạn 5 (skill) cân nhắc `--system-prompt-snapshot off` nếu cần đổi giữa chừng.
7. **Số phiên chỉ giữ trong bộ nhớ**: đóng Revit là bắt đầu cuộc trò chuyện mới. Không ghi gì của cuộc trò chuyện ra
   đĩa ngoài thứ Claude Code tự lưu.
8. **Kiểm tài khoản khi khung chat hiện lần đầu**, không lúc Revit khởi động: không làm chậm Revit, không chạy
   `claude` khi khách không dùng.
9. **Đăng nhập trong cửa sổ lệnh thấy được** (`claude auth login`), không gắn vào Job Object: khách thấy hướng dẫn của
   chính Claude Code, dán mã được nếu cần; Revit không chờ khoá, khách đóng cửa sổ thì kiểm lại.
10. **Đăng xuất hỏi xác nhận**, nút Huỷ là mặc định.
11. **`auth status` không thêm `--json`**: bản 2.1.340 mặc định in JSON; bản cũ hơn không có cờ này. Đọc được chữ
    thường thì vẫn suy ra trạng thái bằng mã thoát.
12. **Nhắc phiên bản chỉ khi khác số chính / số phụ** so với 2.1.340; bản 2.1.x mới hơn (Claude Code cập nhật gần như
    hằng ngày) không nhắc, nhưng nếu khi đó báo "chưa đăng nhập" thì thêm câu "có thể do Claude Code đổi cách chạy".
13. **Biến ghi đè `AIchatREVIT_CLAUDE_PATH`** cho máy cài Claude Code ở chỗ lạ (viết đúng kiểu chữ tên dự án để qua
    test tên).
14. **Dòng trạng thái khi xong** hiện thời gian và "Claude Code ước tính … USD theo giá API": số này Claude Code tự tính
    (`total_cost_usd`); với gói Pro / Max khách không bị trừ theo số này, nên ghi "theo giá API". Chủ dự án muốn bỏ thì
    sửa `AgentTexts.Completed`.
15. **Tắt cả cây tiến trình**: Job Object "kill on close" trên Windows (cả net48), thêm `Process.Kill(true)` qua
    reflection trên .NET 8 / 10 làm dự phòng; tắt ở luồng nền để nút Dừng phản hồi ngay.
16. **Dừng không quên phiên**: Dừng giữa chừng vẫn giữ `session_id` (đã nhận ở `system/init`), tin sau nối tiếp.

## Chưa kiểm được

**Chưa chạy trên Revit thật, chưa chạy với Claude Code thật.** Máy build không được chạy `claude -p` hay `claude auth`;
mọi phần chạy nền thử bằng chương trình giả theo định dạng trong tài liệu. Các mục dưới đều có bước trong
`docs/checklist-gd2.md`:

- Dòng lệnh thật có chạy không: `--append-system-prompt-file` **không hiện riêng trong `claude --help` bản 2.1.340**
  (chỉ được nhắc trong mô tả `--bare` là `--append-system-prompt[-file]`), có trong tài liệu CLI reference. Nếu bản
  của khách không nhận, khung chat báo "Claude Code không nhận một tuỳ chọn mà AIchatREVIT dùng"; cách sửa dự phòng là
  đổi sang `--append-system-prompt <chữ>`.
- Mẫu `--allowedTools mcp__aichatrevit__*` (giai đoạn 3 mới có MCP server để thử thật).
- Nguồn `session_id` và `--resume` nối đúng cuộc trò chuyện; lỗi khi phiên không còn.
- Cách ly: `--restricted` và các biến môi trường có chặn đủ CLAUDE.md, MCP server, hook, plugin riêng của người dùng
  không; `--restricted` có tác dụng phụ nào với đăng nhập hay `--resume` không.
- Cửa sổ đăng nhập (`claude auth login`) trên Windows: có mở trình duyệt, có cần dán mã, đóng ngang có sao không.
- Đăng xuất thật và thông báo "chưa đăng nhập" thật (chữ của Claude Code có khớp các mẫu nhận dạng).
- Mất mạng: sự kiện `system/api_retry` thật và câu báo cuối.
- Hết hạn mức gói: sự kiện `rate_limit_event` thật và giờ làm mới.
- Không có cửa sổ đen nháy lên; Dừng tắt hết `claude.exe` trên Windows thật (Job Object chỉ thử được trên CI Windows
  bằng chương trình giả).
- Tìm `claude.exe` trên máy thật (bản cài native, npm, WinGet), file shim npm.
- Giao diện dòng tài khoản, hộp xác nhận theo theme sáng / tối của Revit.
- Revit 2024 (net48) và Revit 2027 (net10): tiến trình và Job Object trên từng nền (CI chạy test cả ba nền).

## Nguồn tra cứu

Đọc 09/12/2026; đối chiếu với `claude --version` = `2.1.340 (Claude Code)`, `claude --help`, `claude auth --help`,
`claude auth status --help`, `claude auth login --help`, `claude auth logout --help` trên máy build.

- CLI reference: <https://code.claude.com/docs/en/cli-reference> (cờ `-p`, `--output-format`, `--verbose`,
  `--include-partial-messages`, `--tools`, `--strict-mcp-config`, `--mcp-config`, `--allowedTools`,
  `--permission-mode`, `--restricted` từ 2.1.248, `--disable-slash-commands`, `--append-system-prompt-file`,
  `--resume`, `--system-prompt-snapshot`, `--bare`; lệnh `claude auth login/logout/status`).
- Headless / chạy không tương tác: <https://code.claude.com/docs/en/headless> (stdin, `stream-json` cần `--verbose`,
  sự kiện `system/api_retry`, giới hạn 10 MB stdin).
- Cài đặt: <https://code.claude.com/docs/en/setup> (trình cài native `irm https://claude.ai/install.ps1 | iex`, đường
  dẫn `%USERPROFILE%\.local\bin\claude.exe`, npm, WinGet), <https://code.claude.com/docs/en/troubleshoot-install>.
- Đăng nhập: <https://code.claude.com/docs/en/authentication> (thứ tự ưu tiên cách đăng nhập, gói Claude, API key).
- Biến môi trường: <https://code.claude.com/docs/en/env-vars> (`CLAUDE_CODE_SIMPLE`, `CLAUDE_CODE_DISABLE_CLAUDE_MDS`,
  `CLAUDE_CODE_DISABLE_AUTO_MEMORY`, `CLAUDE_CODE_STARTUP_FAILURE_RESULTS`, `CLAUDE_CONFIG_DIR`).
- Quyền: <https://code.claude.com/docs/en/permissions> (`dontAsk`, mẫu `mcp__<server>__*`).
- Kiểu sự kiện của luồng JSON: <https://code.claude.com/docs/en/agent-sdk/typescript> (`SDKSystemMessage`,
  `SDKPartialAssistantMessage`, `SDKAssistantMessage.error`, `SDKResultMessage`, `SDKRateLimitEvent`).
- Điều khoản: <https://code.claude.com/docs/en/legal-and-compliance>.
- Windows Job Object: tài liệu Microsoft `JOBOBJECT_EXTENDED_LIMIT_INFORMATION`, `JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE`;
  quy tắc trích dẫn tham số: "Parsing C++ command-line arguments" (Microsoft Learn).

## Ghi chú cho giai đoạn 3

- Truyền đường dẫn file cấu hình MCP vào `ClaudeCodeOptions.McpConfigPath` (trong `ClaudeCodeServices.CreateDefault`);
  dòng lệnh tự thêm `--mcp-config <file>`. Tên server phải là `aichatrevit` (khớp `McpServerName` và mẫu
  `--allowedTools`). Khi có `McpConfigPath`, bên trả lời kiểm sự kiện `system/init`: server thiếu hoặc chưa `connected`
  thì báo tin hệ thống một lần.
- File cấu hình MCP chứa mã Bearer: ghi ở thư mục dữ liệu của add-in, quyền chỉ người dùng, xoá khi Revit đóng; không
  ghi mã vào nhật ký (dùng `SensitiveText.Redact` cho mọi chuỗi lấy từ bên ngoài).
- Dùng `AIchatREVIT.Json` cho JSON-RPC; Mcp chỉ được tham chiếu Json (test `BuildLayoutTests` kiểm).
- Trạng thái "Claude đang dùng lệnh …" lấy tên lệnh từ `content_block_start` kiểu `tool_use`, bỏ tiền tố
  `mcp__aichatrevit__`. Đặt tên lệnh dễ đọc.
- Quy tắc vẽ cho Claude ở `ClaudeWorkspace.RevitRules` (tiếng Anh): cập nhật khi có lệnh thật (tên lệnh đọc tầng, loại
  tường…).
- Lệnh chạy lâu: bên trả lời nhắc "vẫn đang làm" sau 120 giây im lặng nhưng không tắt; giới hạn "Revit đang bận" là
  việc của MCP server.

## Thời gian

Theo đồng hồ máy cloud: bắt đầu khoảng 00:03 UTC 09/12/2026, viết bàn giao lúc 00:55 UTC (cộng thời gian ở phần trước
khi phiên bị nén ngữ cảnh, không đo được chính xác). Tốn nhất: bên trả lời và các test Dừng / tiến trình thật, rồi
lượt cố ý làm hỏng mã (mỗi lượt chạy lại toàn bộ test). Không xem được số token chính xác.
