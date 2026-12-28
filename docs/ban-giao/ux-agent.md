# Bàn giao: đợt cải thiện UX, bước 1b (phần Agent, nhóm A và phần Agent của nhóm C)

Nhánh `rvt/ux-agent`, tách từ `rvt/m-test-tong` (`eea8532`), đã gộp `rvt/quy-tac-lam-viec` (đã có sẵn, không có gì mới).
Soạn 10/12/2026. Phạm vi: chỉ `src/AIchatREVIT.Agent/`, `tests/AIchatREVIT.FakeClaude/` và test. Không sửa Chat, Chat.Core,
Addin, Device (bước sau nối giao diện). **Chưa thử trên Revit thật, chưa thử đăng nhập / cài / đăng xuất trên Windows thật.**
Chưa xem CI (chờ chủ dự án).

## Đã làm

1. **Model và mức suy nghĩ.** `ClaudeRunPreferences` (bất biến, đã kiểm: `ClaudeEffort` Default / Low / Medium / High; tên model
   chỉ chữ cái ASCII, chữ số, `-` `.` `_` `[` `]`, bắt đầu bằng chữ hoặc số, dài tối đa 64). `ClaudeCommandLine.ForTurn(..., preferences)`
   thêm `--model <tên>` / `--effort <low|medium|high>` chỉ khi khách chọn; giữ nguyên `--tools ""`, `--strict-mcp-config`,
   `--permission-mode dontAsk`, không `--bare` (test so dòng lệnh có và không có hai cờ thêm). `ChildEnvironment(preferences)` gỡ
   `CLAUDE_CODE_EFFORT_LEVEL` khi khách chọn mức, gỡ `ANTHROPIC_MODEL` khi khách chọn model. Lựa chọn nằm ở
   `ClaudeCodeOptions.RunPreferences` (thay nguyên đối tượng, mỗi lượt đọc một lần); `ClaudeCodeServices.Options` để khung chat với tới.
   `ClaudeRunPreferences.FromSaved` dùng khi đọc file cài đặt (tên lạ thì bỏ phần model). `ClaudeErrorMapper`: câu "There's an issue
   with the selected model", `model_not_found`, mã 404 → `AgentTexts.ModelUnavailableChosen` (khi lượt chạy với model khách chọn: gợi ý
   đổi về "Theo Claude Code" trong Cài đặt) hoặc `ModelUnavailable`. `ChatBackendException.Kind` (`ChatFailureKind`:
   `Other`, `PlanNotUsable`, `ModelUnavailable`) để khung chat mở đúng phần Cài đặt.
2. **Gói tài khoản và danh sách model.** `AccountStatus.Plan` (`AccountPlan`: Unknown, Free, Pro, Max, Ultra, Team, Enterprise,
   Console, Other), `AccountStatus.PlanNotUsable` (gói Free), `AccountStatus.AuthMethod`. Nguồn: `IAccountInfoSource`; bản thật
   `ControlProtocolAccountInfoSource` mở `claude -p --input-format stream-json …` (cùng cờ an toàn như lượt chat, không gửi tin
   nhắn nào), gửi một dòng `control_request` với `request.subtype = "initialize"`, đọc `control_response`, rồi đóng stdin và tắt.
   Lấy `account.subscriptionType` và `models[]`; **không giữ** email, tổ chức hay trường nào khác (có test). Mọi lỗi, quá hạn
   15 giây, câu trả lời lạ → "chưa biết", không ném lỗi. Hỏi một lần cho mỗi phiên đăng nhập (nhớ trong bộ nhớ, xoá khi
   đăng nhập, đăng xuất, "Kiểm lại"). API key → `Console`, nhà cung cấp đám mây → `Other`, không hỏi. Dự phòng: `ClaudeModelCatalog.Fallback`
   (opus, sonnet, haiku, fable; câu giải thích tiếng Việt cố định) và `IAccountSetupService.NotePlanNotUsable()` (khung chat gọi khi
   lượt chat báo `ChatFailureKind.PlanNotUsable`; `ClaudeErrorMapper` nhận chữ "does not include Claude Code", "free claude.ai plan",
   "requires a Pro, Max").
3. **Đăng nhập ẩn.** `IAccountSetupService.LoginAsync(IProgress<AccountPhase>, ct)` (giao diện mới, `IAccountService` giữ nguyên để
   các bên cài đặt cũ không hỏng; `ClaudeAccountService` cài cả hai). Chạy `claude auth login` không có cửa sổ, `KillTreeOnClose =
   false`, đầu ra đọc bỏ (không giữ, vì có thể chứa địa chỉ đăng nhập); hỏi `auth status` mỗi 3 giây, tối đa 5 phút; sau 60 giây
   (hoặc bản ẩn thoát sớm mà chưa đăng nhập) tắt bản ẩn và mở cửa sổ lệnh như bản trước (`AccountPhase.NeedsCodePaste`). Xong thì tắt
   tiến trình đăng nhập còn chạy. Hủy: bản ẩn bị tắt, cửa sổ lệnh của khách để yên. Gói Free sau đăng nhập → `Succeeded = false`,
   `AgentTexts.LoginPlanNotUsable` (đã đăng nhập, `PlanNotUsable`, `CanLogout`). Quá 5 phút → `LoginTimedOut`.
4. **Cài ngầm.** `IClaudeInstaller`; bản thật `PowerShellClaudeInstaller` chạy `powershell.exe -NoProfile -NonInteractive -Command
   "irm https://claude.ai/install.ps1 | iex"` ẩn (chữ lệnh cố định, đường dẫn powershell lấy theo `SystemRoot`, không theo PATH; không
   cần admin; hạn 10 phút; không gộp Job Object vì bản cài có thể để lại tiến trình nền), rồi tìm lại bằng `ClaudeLocator`, kiểm chữ
   ký số bằng `IClaudeSignatureVerifier` (bản thật `PowerShellSignatureVerifier` chạy `Get-AuthenticodeSignature`; đường dẫn file đi
   qua biến môi trường `AICHAT_VERIFY_PATH`, không ghép vào chữ lệnh; **không P/Invoke**, không đổi danh sách cho phép của test tĩnh).
   `ClaudeSignaturePolicy`: trạng thái `Valid` và CN hoặc O đúng "Anthropic, PBC". Lỗi (không chạy được PowerShell, mã thoát khác 0,
   quá hạn, không thấy file, chữ ký sai, không phải Windows) → `ClaudeInstallResult.Failure` kèm câu rõ; `AccountActionResult.CopyableCommand`
   = `AgentTexts.InstallCommand` cho nút "Chép lệnh". `LoginAsync` khi máy chưa có Claude Code: báo `AccountPhase.Preparing`, cài, kiểm
   lại vị trí claude rồi vào đăng nhập. Máy chưa cài mà có trình cài thì `AccountStatus.CanLogin` = true (chữ "bấm Đăng nhập để
   AIchatREVIT cài giúp"); không có trình cài thì như cũ.
5. **Đăng xuất.** `LogoutAsync` chạy `claude auth logout` ẩn; thành công thì `IBrowserOpener` mở https://claude.ai và câu báo thêm
   "bấm Đăng xuất ở trang vừa mở để đổi tài khoản" (mở không được thì câu "Mở https://claude.ai, bấm Đăng xuất ở đó"). Bản thật
   `SystemBrowserOpener` dùng `rundll32.exe url.dll,FileProtocolHandler <địa chỉ>` qua `IProcessLauncher`: **không thêm chỗ nào gọi
   `Process.Start`**; chỉ nhận https của claude.ai (từ chối http, host lạ, địa chỉ có `user@`).
6. **Hạn mức (phần Agent của nhóm C).** `RateLimitEvent` có thêm `Utilization` / `UsedPercent`; trạng thái `allowed_warning` thành
   `UsageWarning` (phần trăm nếu có, giờ làm mới nếu có, câu tiếng Việt sẵn). Gửi cho sink nào cài `IUsageWarningSink` (giao diện
   riêng, không đụng `IChatTurnSink`), mỗi lượt một lần. Không đặt ngưỡng số nào.
7. `FakeClaude`: đọc đúng một dòng stdin khi có `--input-format` (như SDK giữ stdin mở), thêm `@control-response <json>`.

## Cờ và giao thức đã đối chiếu (10/12/2026)

| Điều | Nguồn đọc | Kết quả |
| --- | --- | --- |
| `--model`, `--effort` (low, medium, high, xhigh, max) | `claude --help` bản 2.1.341 trên máy cloud | có; add-in chỉ dùng low, medium, high |
| `CLAUDE_CODE_EFFORT_LEVEL` ưu tiên hơn `--effort`; câu lỗi model | trang model-config của Claude Code (theo bản kế hoạch, đọc 10/12/2026) | gỡ biến khi khách chọn mức |
| `rate_limit_event.rate_limit_info`: `status` (allowed, allowed_warning, rejected), `resetsAt`, `utilization` (number) | https://code.claude.com/docs/en/agent-sdk/typescript, `SDKRateLimitEvent` | đọc `allowed_warning` và `utilization` |
| `AccountInfo.subscriptionType`; `SDKControlInitializeResponse` có `account`, `models` (`ModelInfo.value`, `displayName`) | cùng trang | nguồn gói và model |
| Khung `control_request` `{type, request_id, request}` | cùng trang (mô tả cho yêu cầu cấp quyền) | **khung của yêu cầu `initialize` không có trong tài liệu**; dùng cách SDK làm, chưa kiểm |
| `install.ps1`, không cần admin | https://code.claude.com/docs/en/setup | `irm https://claude.ai/install.ps1 \| iex` |
| Link đăng xuất trực tiếp | trang authentication và setup: chỉ có `/logout` và `claude auth logout`, không có link web | mở trang chủ https://claude.ai |

## Bảng "Con số chờ chủ dự án duyệt"

Mọi số ở `src/AIchatREVIT.Agent/ClaudeCode/ClaudeCodeLimits.cs` (và `ClaudeCodeOptions` để test đổi).

| Số | Đề xuất | Khách thấy gì |
| --- | --- | --- |
| `LoginTimeout` | 5 phút | quá thì báo chưa xong, bấm lại được |
| `LoginPollInterval` | 3 giây | đăng nhập xong thì khung chat sáng trong vài giây |
| `LoginWindowRevealAfter` | 60 giây | hiện cửa sổ lệnh có chỗ dán mã |
| `InstallTimeout` | 10 phút | quá thì báo lỗi kèm lệnh tự cài |
| Model và mức suy nghĩ mặc định | Theo Claude Code | không thêm cờ nào |
| Ba mức suy nghĩ | Thấp / Vừa / Cao = low / medium / high | không có xhigh, max |
| Ngưỡng nhắc sắp hết hạn mức | do Claude Code báo, không đặt số | dòng nhắc sớm |

Số kỹ thuật bên trong (khách không thấy): `AccountInfoTimeout` 15 giây, `MaxModelNameLength` 64, `MaxModelChoices` 24,
`MaxSignatureOutputBytes` 8 KB.

## Quyết định tự chọn

1. **Thêm giao diện mới thay vì đổi `IAccountService`:** `IAccountSetupService` (đăng nhập báo giai đoạn, danh sách model,
   `NotePlanNotUsable`) và `IUsageWarningSink`, để các lớp giả trong test Chat và `UiSnapshot` không hỏng. Bước giao diện nên dùng
   giao diện mới (ép kiểu hoặc truyền trực tiếp `ClaudeAccountService`).
2. **Kiểm chữ ký bằng `Get-AuthenticodeSignature` thay vì P/Invoke `WinVerifyTrust`:** không đổi danh sách DllImport; đổi lại phải
   chạy thêm PowerShell (đã cần cho trình cài). Máy chặn PowerShell thì cài ngầm đã thất bại từ trước.
3. **Kiểm chữ ký chỉ làm sau cài ngầm**, không làm với bản Claude Code khách tự cài (đúng yêu cầu).
4. **Thang đo `utilization`:** tài liệu chỉ ghi `number`; coi 0 đến 1 là tỉ lệ, lớn hơn 1 là phần trăm. Nếu Claude Code thật dùng
   thang khác thì số % hiện sai; dòng nhắc vẫn đúng ý (sắp hết). Bước giao diện có thể bỏ hẳn con số.
5. **Đầu ra của `claude auth login` ẩn đọc bỏ**, không giữ, không ghi nhật ký (có thể chứa địa chỉ đăng nhập).
6. **Sau đăng nhập xong, add-in tắt tiến trình đăng nhập còn chạy** (kể cả cửa sổ lệnh): trạng thái đã `LoggedIn` nên thông tin
   đã ghi xong.
7. **Danh sách model dự phòng:** opus, sonnet, haiku, fable (không có `best`, `opusplan` vì không hợp cách chạy nền). Câu giải thích
   tiếng Việt do tớ soạn, ngắn, chưa nói số cụ thể; chủ dự án sửa lời được ở `ClaudeModelCatalog.Describe`.

## Kiểm gì, chưa kiểm gì

- `dotnet test tests/AIchatREVIT.Tests -c Release -p:EnableWindowsTargeting=true`: 2971 đạt, 0 lỗi (SDK 10.0.405, chỉ chạy net10.0 trên
  Linux); `-p:AllTestFrameworks=true` build đủ net48, net8.0, net10.0 không lỗi. Build add-in bốn đời (2024, 2025, 2026, 2027) đạt.
  Test mới: `Agent/UxAgentTests.cs`, `Agent/UxAccountTests.cs`, một test chạy tiến trình thật (FakeClaude) trong `RealProcessTests.cs`.
  Mọi test đăng nhập / cài / chữ ký dùng bộ chạy giả, bộ cài giả, bộ kiểm chữ ký giả, đồng hồ giả (không chờ thật, không tải gì).
- **Chưa kiểm:** `claude auth login` có chạy được khi không có cửa sổ và có tự mở trình duyệt không; khung `control_request`
  `initialize` có đúng với Claude Code thật và trả `subscriptionType` thế nào cho từng gói; `install.ps1` chạy ẩn, kiểm chữ ký
  claude.exe thật; thang `utilization`; mở trang Claude bằng `rundll32`. Toàn bộ chỉ thử được trên Windows thật (cần cậu thử:
  máy chưa có Claude Code, tài khoản Free, tài khoản Pro hoặc Max, đăng xuất rồi đổi tài khoản).
- Máy cloud không cài Windows, Revit; không chạy `claude -p`, `claude auth`, không đọc `~/.claude/`.
