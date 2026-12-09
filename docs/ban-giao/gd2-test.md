# Bàn giao bước test giai đoạn 2: Kết nối Claude Code, đăng nhập và đăng xuất

Nhánh `rvt/gd2-test`, tách từ `5586c37` (commit cuối giai đoạn 2 `46bb289`, commit mã `efde4aa`, cộng bảng tiến độ).
Làm 09/12/2026 trên máy cloud Linux, bởi một agent chưa viết phần nào của giai đoạn 2. **Chưa chạy trên Revit thật,
chưa chạy với Claude Code thật.**

## Tiến độ

- [x] Đọc kế hoạch, bàn giao giai đoạn 2, mã giai đoạn 2; tải tài liệu Claude Code hiện hành.
- [x] Chạy bộ test gốc 5 lần liên tiếp: 369/369 cả 5 lần.
- [x] Sửa: JSON (khoá trùng, số tràn, nửa cặp UTF-16, giới hạn độ dài), bỏ `--restricted`, che chữ nhạy cảm, file quy
  tắc, lượt treo khi ống còn mở, dòng tài khoản.
- [x] Cố ý làm hỏng mã 14 chỗ: test mới bắt cả 14.
- [x] Build sạch bốn đời 0 cảnh báo; build test đủ ba nền; `.ps1` qua bộ phân tích cú pháp; test chạy 5 lần đạt cả 5 (427/427, rồi 428/428 sau lượt sửa theo CI).
- [x] Viết đủ bàn giao, checklist, README, tổng quan.
- [x] Đẩy, chờ CI: hai lần đỏ, sửa hai lượt; lần chạy `48206909385` trên `2951fc3` xanh cả ba nền.
- [x] Build sạch lại bốn đời và chạy lại test trên mã cuối: 0 cảnh báo, 428/428.

## Đã kiểm gì

1. **Đầu vào JSON xấu (A1).** Đọc lại toàn bộ `AIchatREVIT.Json`; thử lồng sâu 200 000 tầng (trên luồng stack 256 KB),
   60 000 khoá trùng, số 2 triệu chữ số, số tràn (`1e400`), nửa cặp UTF-16 đứng một mình, 22 chuỗi hỏng, cắt cụt và
   đột biến ngẫu nhiên các mẫu sự kiện. Mọi đầu vào chỉ được ném `JsonParseException`, không có thời gian bình phương.
2. **Lộ thông tin đăng nhập (A2).** Rà mọi chỗ ghi nhật ký, ghi file hay hiện chữ lấy từ ngoài (stderr của claude,
   `auth status`, lỗi không mong muốn, lỗi thư mục làm việc). Thử thêm mẫu: tên kiểu JSON (`"api_key": "…"`), tên ghép
   (`ANTHROPIC_AUTH_TOKEN=…`, `x-api-key: …`), `Authorization: Basic …`, cookie, mật khẩu trong chuỗi kết nối. Add-in
   không ghi file nào chứa mã đăng nhập; file quy tắc chỉ có quy tắc vẽ; `auth status` chỉ đọc trường, không hiện
   nguyên văn.
3. **Cờ và biến môi trường (A3).** Đối chiếu độc lập từng cờ, từng biến với tài liệu Claude Code hiện hành
   (cli-reference, headless, settings, settings-reference, permissions, env-vars, authentication, hooks-guide,
   agent-sdk streaming-output, setup, troubleshoot-install; đọc 09/12/2026) và `claude --help` / `claude auth --help`
   bản 2.1.340. Bảng ở dưới.
4. **Rà mã (B).** Chạy tiến trình (ghép dòng lệnh Windows theo quy tắc CRT, không bao giờ chạy `.cmd` / `.bat` nhờ kiểm
   `MZ`), stdin UTF-8 trên net48, Job Object "kill on close", luồng và "thế hệ" lượt, Dừng rồi Mới, quá giờ khởi động /
   im lặng / đã có kết quả mà không thoát / đã thoát mà ống còn mở, bộ tìm `claude.exe` (PATH, `%VAR%`, WindowsApps,
   shim npm, WinGet), đọc và so phiên bản, ánh xạ lỗi, đăng nhập / đăng xuất, khung chat (theme, độ rộng 240 px), ba
   nền, không thêm thư viện ngoài (thư mục add-in vẫn 7 dll `AIchatREVIT.*`), nội dung file quy tắc, test chập
   chờn (bộ gốc và bộ mới mỗi bộ chạy 5 lần trên Linux, không lần nào lệch; CI Windows net48 lộ một test chập chờn
   có từ giai đoạn 2, xem lỗi 14).
5. **Đối chiếu kế hoạch (C).** Điều kiện xong của giai đoạn 2 trong `docs/ke-hoach-trien-khai.md`, `docs/checklist-gd2.md`
   và bảng con số trong `gd2.md`: đủ hạng mục; không con số khách thấy nào bị đổi; lý do giữ bản tối thiểu 2.1.248 phải
   ghi lại (xem "Quyết định tự chọn").

## Bảng đối chiếu cờ và biến môi trường

Nguồn: tài liệu `code.claude.com/docs/en/<trang>.md` đọc 09/12/2026; `claude --help` bản 2.1.340. Không chạy
`claude -p` hay `claude auth`.

| Cờ / biến | Tài liệu nói gì | `--help` 2.1.340 | Kết luận |
| --- | --- | --- | --- |
| `-p` | Chạy không tương tác; câu hỏi đọc từ stdin được, stdin tối đa 10 MB | Có | Đúng |
| `--output-format stream-json` | Mỗi sự kiện một dòng JSON | Có | Đúng |
| `--verbose` | Bắt buộc với `stream-json` ở `-p` | Có | Đúng |
| `--include-partial-messages` | Có `stream_event` (chữ hiện dần); `parent_tool_use_id` luôn `null` | Có | Đúng |
| `--tools ""` | Danh sách rỗng tắt mọi công cụ có sẵn | Có | Đúng |
| `--strict-mcp-config` | Bỏ MCP server khai ở `.mcp.json`, `~/.claude.json` hay plugin; chỉ nạp `--mcp-config` | Có | Đúng |
| `--allowedTools mcp__aichatrevit__*` | Mẫu `mcp__<server>__*` hợp lệ | Có | Đúng (giai đoạn 3 thử thật) |
| `--permission-mode dontAsk` | Từ chối mọi thứ không được cho phép sẵn, không hỏi | Có | Đúng |
| `--restricted` | Từ 2.1.248. Bỏ WebFetch và công cụ chạy lệnh; **chỉ nạp managed settings và `--settings`**, tức bỏ qua mọi file cài đặt user / project / local; từ chối `bypassPermissions` | Có | **Bỏ.** Bỏ qua cài đặt user nghĩa là mất cách đăng nhập khai ở đó (`apiKeyHelper`; `env` cho Bedrock / Vertex / Foundry / gateway / proxy): khách đó chat báo "chưa đăng nhập" trong khi `auth status` (chạy không có `--restricted`) báo đã đăng nhập. Trái quyết định 5 của giai đoạn 2 ("không chặn cách đăng nhập nào"). Phần chặn công cụ đã có `--tools ""` lo |
| `--settings {"disableAllHooks":true}` (mới) | `--settings` nhận đường dẫn file hoặc chuỗi JSON; đứng trên mọi file cài đặt (chỉ dưới managed). Trang permissions dùng đúng `--settings '{"disableAllHooks": true}'` để tắt hook cho một lần chạy. `disableAllHooks` đặt ngoài managed tắt hook user / project / local / plugin, status line và lệnh gợi ý `@` riêng | Có | **Thêm**, thay phần "chặn hook" của `--restricted` |
| `--disable-slash-commands` | Tắt mọi skill và lệnh `/` trong phiên | Có | Đúng |
| `--append-system-prompt-file <file>` | Có trong bảng cờ CLI reference; "cả năm cờ lời dặn hệ thống chạy được ở chế độ tương tác và không tương tác"; nối vào sau lời dặn mặc định | Không có dòng riêng; chỉ được nhắc trong mô tả `--bare` (`--append-system-prompt[-file]`) | Giữ: tài liệu nói rõ. Chưa chạy thật; nếu bị từ chối khung chat báo "không nhận một tuỳ chọn" (checklist có bước) |
| `--resume <id>` | Nối phiên theo `session_id` | Có | Đúng |
| `--bare` | Bỏ đăng nhập OAuth / keychain, chỉ nhận API key. Tài liệu headless: **sẽ thành mặc định của `-p` ở bản sau**; chưa có cờ tắt | Có | Không dùng (đúng). Rủi ro khi Claude Code đổi mặc định: xem "Ghi chú cho giai đoạn 3" |
| `auth status` | Mặc định in JSON; mã thoát 0 = đã đăng nhập, 1 = chưa; `authMethod` ∈ none, claude.ai, oauth_token, api_key, api_key_helper, third_party; có `--json` / `--text` | Có | Đúng; mã chỉ đọc trường |
| `auth login`, `auth logout` | Có | Có | Đúng |
| `CLAUDE_CODE_SIMPLE` (gỡ) | Bằng `--bare`; không đọc OAuth / keychain | — | Gỡ là đúng |
| `CLAUDECODE` (gỡ) | Claude Code đặt cho tiến trình con nó chạy | — | Gỡ vô hại, đúng |
| `CLAUDE_CODE_DISABLE_CLAUDE_MDS=1` | Không nạp CLAUDE.md nào | — | Đúng tên |
| `CLAUDE_CODE_DISABLE_AUTO_MEMORY=1` | Tắt bộ nhớ tự động | — | Đúng tên |
| `CLAUDE_CODE_STARTUP_FAILURE_RESULTS=1` | Lỗi khởi động vẫn có `result` kèm `startup_failure_reason`; cần 2.1.274, bản cũ bỏ qua | — | Đúng tên; bản 2.1.248–2.1.273 chỉ mất câu báo rõ hơn |
| Sự kiện `system/init` | `session_id`, `mcp_servers[{name,status}]`, `apiKeySource`, `claude_code_version` | — | Mã đọc đúng trường |
| Sự kiện `system/api_retry` | `attempt`, `max_retries`, `retry_delay_ms`, `error_status`, `error` | — | Mã đọc đúng trường |
| Sự kiện `result` | `subtype`, `is_error`, `api_error_status`, `total_cost_usd`, `errors[]`, `startup_failure_reason` | — | Mã đọc đúng trường |
| Sự kiện `rate_limit_event` | `rate_limit_info.status`, `resetsAt` (số giây), `errorCode` (`credits_required`) | — | Mã đọc đúng trường |
| Nơi cài `claude.exe` | `%USERPROFILE%\.local\bin\claude.exe` (native); npm `bin/claude.exe` (là script giữ chỗ nếu postinstall chưa chạy); WinGet | — | Bộ tìm có đủ; file giữ chỗ bị loại nhờ kiểm `MZ` |

Dòng lệnh mỗi lượt chat **sau bước test** (một dòng; xuống dòng ở đây cho dễ đọc):

```
claude.exe -p --output-format stream-json --verbose --include-partial-messages --tools "" --strict-mcp-config
  [--mcp-config <file>] --allowedTools mcp__aichatrevit__* --permission-mode dontAsk
  --settings {"disableAllHooks":true} --disable-slash-commands
  --append-system-prompt-file %LocalAppData%\AIchatREVIT\claude\revit-rules-<mã nội dung>.md [--resume <session_id>]
```

Trên dòng lệnh Windows đối số JSON được ghép thành `"{\"disableAllHooks\":true}"` (test ghép rồi tách lại theo quy tắc
CRT). `<mã nội dung>` là 16 chữ số hex tính từ nội dung quy tắc (lỗi 7). Biến môi trường và các lệnh khác (`--version`, `auth status`, `auth login`, `auth logout`) giữ nguyên.

## Lỗi tìm được

| # | Mức | Lỗi | Sửa | Test bắt lại |
| --- | --- | --- | --- | --- |
| 1 | Vừa / nặng | `--restricted` bỏ qua cài đặt user nên mất cách đăng nhập khai ở đó (`apiKeyHelper`, `env` cho Bedrock / Vertex / Foundry / gateway / proxy); chat báo chưa đăng nhập trong khi dòng tài khoản báo đã đăng nhập | Thay bằng `--settings {"disableAllHooks":true}` (hằng `ClaudeCommandLine.SessionSettings`) | `ClaudeCommandLineTests`: không còn `--restricted`, đúng một `--settings`; JSON chỉ có khoá `disableAllHooks` = true và qua được ghép / tách Windows |
| 2 | Vừa | Khoá trùng trong object tốn thời gian bình phương (mỗi lần trùng dò lại danh sách); 60 000 khoá trùng làm treo luồng đọc | `JsonValue.Put` dùng từ điển vị trí; trùng thì giữ vị trí đầu, lấy giá trị sau | `JsonHardeningTests.ManyDuplicateKeys_ParseInLinearTime`, `…_ViaAdd_AreLinearToo` (dưới 10 giây), `DuplicateKeys_KeepFirstPosition_LastValue` |
| 3 | Vừa | Số tràn (`1e400`) khác nhau giữa nền: net48 `double.TryParse` trả sai nên coi là JSON hỏng, net8 / net10 nhận là vô cực; một dòng sự kiện hợp lệ bị bỏ trên Revit 2024 | Bộ đọc không đổi số sang `double` nữa (giữ nguyên chữ); `AsDouble` trả `null` cho vô cực / NaN | `HugeOrTinyNumbers_AreAccepted_TheSameOnEveryRuntime`, `OverflowingNumbers_GiveNull_NotInfinity`, `HugeNumberText_IsLinear` |
| 4 | Nhẹ | Bộ ghi JSON để nguyên nửa cặp UTF-16 trần, ra UTF-8 không hợp lệ (giai đoạn 3 gửi cho MCP) | Ghi dạng `\uXXXX`; cặp đủ giữ nguyên | `LoneSurrogateEscapes_AreRead_AndWrittenBackAsEscapes` |
| 5 | Vừa | Che chữ nhạy cảm còn sót: tên kiểu JSON (`"api_key": "…"`), tên ghép (`ANTHROPIC_AUTH_TOKEN=`, `x-api-key:`), `Authorization: Basic …`, `cookie`, `credentials` | Viết lại mẫu `KeyValue`; thêm mẫu `Basic` chỉ sau chữ "authorization"; chữ thường như `output_tokens: 512` vẫn giữ | 14 dòng mới trong `SensitiveTextTests` |
| 6 | Nhẹ | Claude Code thoát mà chưa có `result` trong khi tiến trình cháu còn giữ ống ra: lượt treo mãi "Đang trả lời…" | Đồng hồ `_sinceExit`: đã thoát quá `ExitAfterResultGrace` (10 giây) thì tắt cả cây, kết thúc lượt bằng lỗi thoát bất thường | `ExitWithoutResult_WhilePipeHeldOpen_DoesNotHang` |
| 7 | Nhẹ | File quy tắc dùng chung một tên `revit-rules.md` và được ghi lại bằng xoá rồi chuyển: hai cửa sổ Revit chạy hai bản add-in khác quy tắc ghi đè lẫn nhau; claude.exe khởi động đúng lúc đó thấy file vắng mặt (lượt lỗi) hoặc quy tắc của bản kia | **Tên file đi theo nội dung**: `revit-rules-<16 chữ số hex FNV-1a>.md`. Bình thường chỉ tạo mới (ghi file tạm rồi đổi tên, không đè); chỉ ghi đè khi file cùng tên bị sửa tay. Hai lần thử trước đều hỏng trên CI Windows: `File.Replace` vẫn có khoảng file vắng mặt (lần chạy `48204849003`), `MoveFileEx` đè thì báo "Access is denied" khi có người đang đọc (lần chạy `48205827165`) | `Prepare_TwoAddinVersions_NeverOverwriteEachOthersRules` (hai bản ghi song song, luồng đọc kiểm file luôn có, đúng nội dung), `Prepare_ManyWindowsStartingTogether_AllSucceed` (8 cửa sổ cùng lúc) |
| 8 | Nhẹ | Lỗi không mong muốn (lượt chat, tài khoản) hiện nguyên `Exception.Message`, có thể chứa đường dẫn kèm mã; lỗi thư mục làm việc cũng vậy | `DescribeUnexpected` che rồi cắt ngắn; `WorkspaceFailed` che chi tiết | `UnexpectedError_Details_AreRedacted_AndShortened`, `AccountFailure_Details_AreRedacted` |
| 9 | Nhẹ / vừa | Dòng tài khoản ở độ rộng 240 px: ba nút (~230 px) chiếm gần hết hàng, chữ trạng thái gần như không còn chỗ | Chữ trạng thái một hàng, ba nút hàng dưới (`WrapPanel`, canh phải, tự xuống hàng) | `UiHygieneTests.AccountRow_KeepsStatusTextOnItsOwnLine` |
| 10 | Nhẹ | Bộ đọc JSON không giới hạn độ dài chữ đầu vào (giai đoạn 3 đọc JSON-RPC từ HTTP) | `JsonParser.DefaultMaxLength` 16 triệu ký tự; hàm nhận giới hạn riêng | `LengthLimit_IsEnforced` |
| 11 | Nhẹ (tài liệu) | `gd2.md` ghi giới hạn độ sâu 256; mã là 128 | Ghi tại đây (không sửa bàn giao cũ theo quy định bước test) | — |
| 12 | Nhẹ, **để mở** | Trên net48, nếu Windows bật "Beta: Use Unicode UTF-8" thì có thể có BOM ở đầu stdin (câu hỏi bắt đầu bằng ký tự vô hình) | Chưa sửa: chỉ thử được trên Windows bật cài đặt đó; tác động nhỏ. Ghi vào checklist | — |
| 13 | Nhẹ, **để mở** | Tiến trình chạy rồi mới gắn Job Object: tiến trình cháu sinh trong khoảng rất ngắn đó nằm ngoài Job | Chưa sửa: sửa triệt để phải tự gọi `CreateProcess` với `CREATE_SUSPENDED`, quá phạm vi bước test. `Process.Kill(true)` trên .NET 8 / 10 vẫn là lớp dự phòng | — |
| 14 | Nhẹ (test) | `ChatViewModelAccountTests.Login_ExplainsWindow_ThenReportsResult` chập chờn (có từ giai đoạn 2): duyệt danh sách tin trong khi việc đăng nhập trên luồng nền thêm tin, CI net48 báo "Collection was modified". Chỉ là lỗi của test: trong Revit, tin được thêm qua luồng giao diện | Đọc danh sách sau khi việc đăng nhập xong, kiểm thứ tự "đang mở cửa sổ" trước "xong" | Chính test đó |

Tổng: **tìm 14, sửa 11** (1–10 và 14); 11 chỉ ghi lại; 12, 13 để mở có lý do. Các phần còn lại của B (ghép dòng lệnh, `.cmd`,
luồng, quá giờ, bộ tìm, phiên bản, ánh xạ lỗi, đăng nhập / đăng xuất, theme, ba nền, thư viện, file quy tắc) rà
không thấy lỗi.

## Đã kiểm thế nào

### Test tự động

- `dotnet test tests/AIchatREVIT.Tests -c Release` trên Linux: **428/428 đạt** (net10.0; trước bước test 369, thêm 59).
  Chạy 5 lần liên tiếp trên mã cuối: đạt cả 5.
- `dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true`: biên dịch đủ net48, net8.0, net10.0, 0
  cảnh báo.
- File test mới `Agent/JsonHardeningTests.cs`; thêm test trong `LineReaderAndCommandLineTests.cs`,
  `StreamParserAndErrorTests.cs`, `ClaudeCodeBackendTests.cs` (kèm `FakeProcesses.ExitKeepingOutputOpen`),
  `AccountAndInstallationTests.cs`, `Chat/ChatViewModelTests.cs`, `Chat/ChatViewModelAccountTests.cs`,
  `UiHygieneTests.cs`.

### Cố ý làm hỏng mã để xem test có bắt

Script tạm (không commit) sửa từng chỗ, chạy nhóm test liên quan, trả lại bằng `git checkout`. **14/14 lần bị bắt:**
khoá trùng dò lại danh sách; `AsDouble` nhận vô cực; ghi nửa cặp UTF-16 trần; bỏ giới hạn độ dài; nới giới hạn độ sâu;
thêm lại `--restricted`; cài đặt phiên có thêm khoá ảnh hưởng đăng nhập; mẫu che chữ cũ; bỏ che `Basic`; lỗi không
mong muốn không che; file quy tắc xoá rồi chuyển; bỏ canh "đã thoát mà ống còn mở"; dòng tài khoản trở lại một hàng; file quy tắc trở lại một tên chung `revit-rules.md`.
Riêng việc đưa lại `double.TryParse` lúc đọc số chỉ lộ trên net48 (CI chạy test net48 nên có test bắt).

### Build

`dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=<đời>` cho 2024, 2025, 2026, 2027, xoá `bin` / `obj` /
`out` trước mỗi đời: **0 cảnh báo, 0 lỗi** cả bốn; thư mục add-in vẫn 7 dll `AIchatREVIT.*`, không thư viện mới.
`build.ps1` và `tests/AIchatREVIT.LoopbackProbe/run-as-standard-user.ps1` qua bộ phân tích cú pháp PowerShell: 0 lỗi.

### CI

Lần chạy `48206909385` trên commit mã cuối `2951fc3`: **xanh**, 428/428 trên cả ba nền. Hai lần đỏ trước đó và cách
sửa ở mục "CI" cuối file.

## Con số chờ chủ dự án duyệt

Bước test **không đổi con số nào khách thấy**; bảng của giai đoạn 2 (`gd2.md`) vẫn nguyên. Riêng 2.1.248 (bản Claude
Code tối thiểu) đổi lý do, xem "Quyết định tự chọn" mục 2.

Số kỹ thuật mới (khách không thấy, không phải duyệt): `JsonParser.DefaultMaxLength` = 16 777 216 ký tự (bằng giới hạn
một dòng JSON đã có); giới hạn độ sâu vẫn 128; đồng hồ "đã thoát mà ống còn mở" dùng lại 10 giây `ExitAfterResultGrace`
và chờ đọc nốt 5 giây sau khi tắt. Trong test: 60 000 khoá trùng phải xong dưới 10 giây; lồng 200 000 tầng; luồng thử
stack 256 KB.

## Quyết định tự chọn

1. **Bỏ `--restricted`, thêm `--settings {"disableAllHooks":true}`** (JSON viết thẳng trên dòng lệnh, không file): giữ
   mọi cách đăng nhập (quyết định 5 của giai đoạn 2) mà vẫn tắt hook, status line, lệnh gợi ý riêng của người dùng. Viết
   thẳng thay vì file: không phải ghi, dọn hay lo quyền file; tài liệu cho phép cả hai. Phần cách ly khác vẫn nguyên,
   mỗi thứ một cờ / biến riêng: công cụ (`--tools ""`), MCP (`--strict-mcp-config`), quyền (`dontAsk` + `--allowedTools`),
   skill / lệnh `/` (`--disable-slash-commands`), CLAUDE.md và bộ nhớ (hai biến môi trường). Cái mất so với
   `--restricted`: cài đặt khác của user (vd `model`, `env` không liên quan đăng nhập) giờ có tác dụng; chấp nhận được vì
   đó là lựa chọn của chính người dùng và không nới được công cụ nào. Đổi lại được bằng một cờ.
2. **Giữ bản tối thiểu 2.1.248.** Lý do cũ ("bản đầu tiên có `--restricted`") không còn. Hạ số là đổi điều khách thấy và
   cần lý do mới, mà tài liệu không ghi bản đầu tiên của `--disable-slash-commands`, `--settings` dạng JSON hay
   `--append-system-prompt-file`. Giữ là an toàn (mọi cờ đã đối chiếu ở 2.1.340); chủ dự án duyệt số này cùng bảng giai
   đoạn 2.
3. **Dòng tài khoản hai hàng** (chữ trạng thái trên, ba nút dưới, canh phải): chỉ sửa đủ để không vỡ ở 240 px; không
   đổi màu, phông, nút.
4. **Bộ đọc JSON giữ số dạng chữ**, chỉ đổi khi gọi `AsDouble` / `AsInt64`: hai nhóm nền cho cùng kết quả, giai đoạn 3
   đọc được số lớn chính xác.
5. **Khoá trùng: vị trí đầu, giá trị sau** (giống `JSON.parse` của trình duyệt và giống cách làm cũ, chỉ nhanh hơn).
6. **File quy tắc đặt tên theo nội dung** (`revit-rules-<mã>.md`, mã FNV-1a 64 bit, không dùng SHA vì .NET Framework
   bật FIPS từ chối `SHA256Managed`). Không tự xoá file quy tắc cũ: xoá có thể trúng file mà cửa sổ Revit khác đang
   dùng; mỗi bản add-in chỉ để lại một file vài KB. Bản thử trước bước test có thể để lại `revit-rules.md`, vô hại.

## Chưa kiểm được

**Chưa chạy trên Revit thật, chưa chạy với Claude Code thật.** Theo giới hạn của bước test chỉ chạy `claude --version`
và `claude --help` / `claude auth --help`. Cần thử thật (đã đưa vào `docs/checklist-gd2.md`):

- Claude Code thật nhận `--settings {"disableAllHooks":true}` khi ghép kiểu Windows (test tiến trình thật đã kiểm đối số
  tới nguyên vẹn, nhưng không có `claude.exe` thật).
- `--append-system-prompt-file` được nhận (không có dòng riêng trong `--help`; tài liệu ghi rõ).
- Đăng nhập kiểu khác gói Claude (API key qua `apiKeyHelper` hay `env` trong cài đặt user, Bedrock / Vertex): chat chạy
  được (lý do bỏ `--restricted`).
- Hook riêng của người dùng thật sự bị tắt.
- BOM ở đầu stdin trên Revit 2024 khi Windows bật UTF-8 hệ thống (lỗi 12).
- Mọi mục "Chưa kiểm được" của `gd2.md` vẫn còn: `--resume`, đăng nhập / đăng xuất thật, mất mạng, hết hạn mức, Job
  Object trên Windows thật, giao diện sáng / tối.

## Ghi chú cho giai đoạn 3

- **`--bare` sẽ thành mặc định của `-p`** (tài liệu headless, 09/12/2026), chưa có cờ tắt. Khi Claude Code đổi, khung
  chat sẽ báo "chưa đăng nhập" với khách dùng gói Claude. Lớp phòng hiện có: nhắc phiên bản khi khác số chính / phụ, và
  câu "có thể do Claude Code đổi cách chạy" khi báo chưa đăng nhập. Mỗi giai đoạn sau nên đọc lại trang headless.
- **JSON-RPC:** gọi `JsonParser.Parse(text, maxLength)` với giới hạn hợp với HTTP body (mặc định 16 triệu ký tự). Số giữ
  dạng chữ: đọc tham số bằng `AsDouble` / `AsInt64` và báo lỗi khi `null` (số tràn hay không phải số). Khoá trùng lấy
  giá trị sau. `JsonWriter` ghi nửa cặp UTF-16 dạng `\uXXXX`, chuỗi gửi đi luôn là UTF-8 hợp lệ.
- **Mọi chuỗi lấy từ ngoài** đưa vào nhật ký hay khung chat: dùng `SensitiveText.Redact` (đã nhận tên kiểu JSON và
  `Basic`). File cấu hình MCP có mã Bearer: khoá `Authorization` lỡ lọt vào lỗi cũng được che.
- **Cách ly:** không đưa lại `--restricted`. Cần tắt thêm cài đặt nào thì thêm khoá vào
  `ClaudeCommandLine.SessionSettings`, không thêm khoá liên quan đăng nhập; test `ForTurn_SessionSettings_OnlyDisableHooks`
  phải sửa theo (chủ ý).
- **File quy tắc** giờ là `ClaudeWorkspace.RulesFile` = `claude\revit-rules-<mã>.md`, mã đổi theo nội dung. Giai đoạn 5
  (skill vẽ) nếu đưa danh sách skill vào quy tắc thì mỗi tổ hợp skill sinh một file: khi đó cần dọn file cũ (vd xoá
  file không dùng quá vài ngày, sau khi chạm `LastWriteTime` lúc dùng). Constructor `ClaudeWorkspace(dir, rulesText)`
  nhận nội dung riêng.
- Lỗi 13 (khoảng hở trước khi gắn Job Object): nếu sau này có lý do khác để tự gọi `CreateProcess`, làm luôn
  `CREATE_SUSPENDED`.

## Thời gian

Theo đồng hồ máy cloud: bắt đầu khoảng 01:04 UTC 09/12/2026, xong khoảng 01:50 UTC (khoảng 45 phút, gồm ba lần chờ
CI); phiên bị nén ngữ cảnh một lần nên số đo gần đúng. Tốn nhất: đọc tài liệu Claude Code để đối chiếu cờ; chạy lại bộ
test nhiều lần (5 lần gốc, 5 lần cuối, 14 lượt làm hỏng mã); hai lượt sửa theo CI Windows cho file quy tắc. Không xem
được số token chính xác.

## CI

Tối đa 3 lượt sửa theo CI.

| Lần chạy | Commit | Kết quả | Việc làm tiếp |
| --- | --- | --- | --- |
| `48204849003` | `5b8da35` | Đỏ: `Prepare_RewritingRules_NeverLeavesTheFileMissing` cả ba nền (`File.Replace` trên Windows có khoảng file vắng mặt); `Login_ExplainsWindow_ThenReportsResult` một lần trên net48 (test chập chờn, lỗi 14) | Lượt sửa 1: `MoveFileEx`; sửa test đăng nhập |
| `48205827165` | `a167958` | Đỏ: cùng test file quy tắc, cả ba nền, `MoveFileEx` báo "Access is denied" khi có người đang đọc. Test đăng nhập đạt | Lượt sửa 2: tên file theo nội dung, không ghi đè |
| `48206909385` | `2951fc3` | **Xanh.** `build.ps1` trên Windows: bốn đời 0 cảnh báo 0 lỗi; test **428/428 trên net48, 428/428 trên net8.0, 428/428 trên net10.0**; artifact `AIchatREVIT-addin-2951fc3…` | Xong (dùng 2 trong 3 lượt sửa) |
