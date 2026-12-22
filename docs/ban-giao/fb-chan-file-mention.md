# Bàn giao: chặn `@đường-dẫn` trong lời gửi (`rvt/fb-chan-file-mention`)

Ngày 22/12/2026. Xuất phát: `rvt/ux3-test` @ `d7c5a45`, fast-forward tới `rvt/on-dinh-3-test` @ `ff8e986`.
**Chưa chạy trên Revit thật, chưa chạy Claude Code thật.** Mọi điều về Claude Code dưới đây lấy từ tài liệu.

## Vấn đề

Claude Code đưa nội dung file vào hội thoại khi lời gửi có `@đường-dẫn`, lúc dựng lời gửi, không gọi công cụ nào. `--tools ""`
và hook không chặn được. Bản tới 26.12.4 chưa chặn.

## Tài liệu đã đọc (22/12/2026, bản `.md` của từng trang)

| Trang | Điều rút ra |
| --- | --- |
| <https://code.claude.com/docs/en/common-workflows> | `@` + đường dẫn đính nội dung file (tối đa theo giới hạn của Read) hoặc danh sách thư mục; `CLAUDE_CODE_DISABLE_FILE_MENTIONS=1` tắt, cần 2.1.299+; `Read` deny cũng chặn |
| <https://code.claude.com/docs/en/env-vars> | `CLAUDE_CODE_DISABLE_FILE_MENTIONS`: khi bật, Claude chỉ nhận đường dẫn kèm lời nhắc đọc bằng công cụ file (add-in tắt hết công cụ đó); 2.1.299+; bỏ qua trong settings của dự án. `CLAUDE_CODE_DISABLE_ATTACHMENTS`: tắt mọi xử lý đính kèm, `@` đi nguyên chữ; không ghi phiên bản tối thiểu |
| <https://code.claude.com/docs/en/permissions> | Khi bật `permissions.blockReadsOutsideWorkingDirectories`, file được nhắc bằng `@`, ảnh dán, ngữ cảnh IDE ở ngoài thư mục làm việc bị bỏ |
| <https://code.claude.com/docs/en/settings-reference>, `/settings` | Khoá trên cần 2.1.257+, `true` từ bất kỳ nguồn nào đều có hiệu lực (kể cả `--settings`), chỉ thu hẹp quyền |
| <https://code.claude.com/docs/en/hooks> | Hook `PreToolUse` không chạy cho `@` |
| <https://code.claude.com/docs/en/agent-sdk/typescript> | `client_composed: true`: không mở `@path`, không chạy `/`; 2.1.248+ (mô tả cho Agent SDK) |
| <https://code.claude.com/docs/en/mcp> | Với `claude -p`, `@server:tài-nguyên` giữ nguyên chữ |
| <https://code.claude.com/docs/en/changelog> | 2.1.299 thêm biến; 2.1.257 thêm khoá chặn đọc; 2.1.290 sửa hai lỗ: đọc qua liên kết đổi giữa chừng dưới khoá chặn đọc, `Read` deny không áp cho ảnh dán |

Đối chiếu các điều được báo trước: cả bốn khớp tài liệu. Không trang nào nói ngược. `client_composed` cho JSON tự viết (không
qua SDK) vẫn chỉ là suy ra.

## Đã làm

1. **Biến môi trường** `CLAUDE_CODE_DISABLE_FILE_MENTIONS=1` trong `ClaudeCommandLine.ChildEnvironment()`, tức mọi lần chạy
   `claude` (chat, `--version`, `auth status / login / logout`, hỏi gói và model). Trình cài PowerShell (tự chạy `claude install`)
   nay cũng nhận `ChildEnvironment()`. Chỉ đặt cho tiến trình con, không đụng biến của máy. Nhánh này không có lệnh `purge`.
2. **Tách `@` trong lời gửi, mọi bản Claude Code** (`FileMentionGuard`, gọi một chỗ ở `ClaudeCodeBackend` ngay trước khi ghi
   stdin). Chèn một dấu cách sau `@`. Khung chat và lịch sử dùng chữ gốc, không đổi. Không cần câu khuyên cập nhật, không có chữ
   mới khách thấy.

Coi `＠` (U+FF20) và `﹫` (U+FE6B) như `@` (tài liệu không nói Claude Code có nhận hai dạng này không; tách cho chắc).

Giữ nguyên `@` khi: cuối chuỗi hoặc sau nó là dấu cách / tab / xuống dòng; hoặc đứng liền sau chữ / số ASCII hay `_` mà phía sau
không mở đầu như đường dẫn (`/ \ ~ . " ' $ %`, `C:`) và tới khoảng trắng không có `\`, `/..`, `//` (thư điện tử,
`git@host:...`).

### Giới hạn của lớp tách `@`

- Tài liệu không mô tả ngữ pháp `@`, không nói lần nhắc có phải đứng đầu từ hay không. Nếu Claude Code mở cả `@tên` đứng liền
  sau chữ / số ASCII thì dạng `abc@thư-mục/file` lọt qua lớp này, nhưng chỉ là đường dẫn tương đối đi xuống từ `claude-work\`
  (thư mục trống), vì `/..`, `\`, `//`, `~`, ổ đĩa, `$`, `%` đều bị tách.
- Lớp này dựa vào việc `@ đường-dẫn` (có dấu cách) không được mở. Chưa chạy thử. Trên bản dưới 2.1.299 đây là lớp **duy nhất**.
- Claude nhận chữ có thêm dấu cách ở những `@` không phải thư điện tử (vd `@Tầng 1` thành `@ Tầng 1`). Nếu khách dặn đặt tên có
  `@` như vậy, Claude có thể ghi tên có dấu cách vào mô hình. `A@1` không bị đổi.
- Chỉ áp cho chữ add-in gửi qua stdin. Phiên cũ nối lại bằng `--resume` vẫn giữ nội dung đã đính từ trước.

### Để sau, cần thử trên Claude Code thật: `permissions.blockReadsOutsideWorkingDirectories`

Bản đầu của việc này thêm khoá đó vào `--settings` (lớp chặn thứ hai, Claude Code 2.1.257 trở lên). Bước test đã bỏ (quyết
định của luồng chính, 22/12/2026) vì không thử được với Claude Code thật và có thể làm hỏng khung chat. Tài liệu nói file được
`@` nhắc ở ngoài thư mục làm việc bị bỏ; tài liệu **không** nói khoá này có ảnh hưởng tới `--append-system-prompt-file`,
`--mcp-config` (cả hai nằm ngoài `claude-work\`), lệnh MCP, ảnh trả về, hay bản 2.1.248 – 2.1.256 xử lý khoá lạ thế nào.

Cách thử (máy có Claude Code thật, trước khi thêm lại): đặt `SessionSettings` thành
`{"disableAllHooks":true,"permissions":{"blockReadsOutsideWorkingDirectories":true}}`, rồi trên lần lượt 2.1.299+, một bản
2.1.257 – 2.1.298 và một bản 2.1.248 – 2.1.256: chat chạy được; trợ lý vẫn xưng "mình" (quy tắc được đọc); vẽ tường (MCP
nạp được); xem ảnh view; hỏi gói / model; rồi đặt `CLAUDE_CODE_DISABLE_FILE_MENTIONS=0`, tạm bỏ lớp tách `@` và chạy câu
chim mồi để thấy riêng khoá này có chặn không.

### Không làm

- `client_composed`: lượt chat gửi chữ thường qua stdin, không phải stream-json. Đổi cách gửi là thay đổi lớn và phải suy ra từ
  tài liệu SDK. Để làm phương án sau, khi thử được với Claude Code thật (nó phủ từ 2.1.248, đúng bản tối thiểu của add-in).
- `CLAUDE_CODE_DISABLE_ATTACHMENTS`: tắt mọi đính kèm, có thể vướng tính năng đính ảnh sau này và chưa rõ ảnh hưởng khác.

### Lớp nào phủ bản nào (theo tài liệu)

| Claude Code | Biến môi trường | Tách `@` |
| --- | --- | --- |
| 2.1.248 – 2.1.298 | không | có |
| 2.1.299 trở lên | có | có |

## Test đã đổi

- `LineReaderAndCommandLineTests` (gồm `ForTurn_SessionSettings_OnlyDisableHooks`) giống hệt bản gốc: `--settings` chỉ có
  `disableAllHooks`.
- Thêm `FileMentionBlockTests`, `FileMentionGuardTests`; `FakeClaude` thêm `@env-log` (ghi biến nhận được ở mọi lần chạy).
- Đã cấy lỗi: bỏ biến, bỏ `Environment` ở một chỗ gọi, bỏ lớp tách `@`; test đỏ cả ba, đã khôi phục.

## Rà đường khác đưa nội dung file vào mà không qua công cụ (chỉ ghi, chưa sửa)

- Chữ mở đầu `/`: đã có `--disable-slash-commands` ("Disable all skills and commands"). Chưa thử thật.
- Chữ mở đầu `!`, `#`: tài liệu chỉ mô tả cho cửa sổ tương tác; `-p` không nói. Không có công cụ Bash, `CLAUDE.md` và bộ nhớ tự
  động đã tắt.
- Ảnh: ô nhập chỉ dán được chữ. Tài liệu nói ảnh theo đường dẫn được đính khi dán / kéo vào cửa sổ terminal; với `-p` nhận đường
  dẫn ảnh trong chữ hay không thì chưa rõ.
- Khối `env` trong cài đặt người dùng hoặc quản trị có thể ghi đè biến môi trường của tiến trình; lớp tách `@` không bị ảnh
  hưởng bởi điều này.
- IDE: add-in không truyền `--ide`; `CLAUDE_CODE_AUTO_CONNECT_IDE` hay `autoConnectIde` trên máy có đính ngữ cảnh IDE ở `-p` hay
  không thì chưa rõ.
- Hook và cài đặt do quản trị máy đặt vẫn chạy dù có `disableAllHooks`.
- Lượt hỏi gói / model và các lệnh tài khoản không đặt thư mục làm việc (kế thừa của Revit); không gửi lời nào của khách.
- MCP server của add-in không khai tài nguyên (`resources`); `--strict-mcp-config` chỉ nạp server đó.

## Chưa kiểm được

Claude Code thật, Revit thật, Windows (CI không tự chạy cho nhánh không kết thúc bằng `-test`). Đặc biệt: ngữ pháp
`@` thật của Claude Code.

## Chạy test

```
dotnet test tests/AIchatREVIT.Tests -c Release   # 4499 bài, net10.0; net48 và net8.0 chỉ biên dịch bằng -p:AllTestFrameworks=true
dotnet test tests/AIchatREVIT.Tests -c Release --filter FullyQualifiedName~FileMention
dotnet build src/AIchatREVIT.Addin/AIchatREVIT.Addin.csproj -c Release -p:RevitVersion=2024 -p:EnableWindowsTargeting=true   # 2025, 2026, 2027
```
