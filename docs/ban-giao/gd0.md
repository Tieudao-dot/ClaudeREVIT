# Bàn giao giai đoạn 0: Nền móng

Thread triển khai giai đoạn 0, nhánh `rvt/gd0-nen-mong` (tách từ `rvt/quy-tac-lam-viec` tại `734dec0`). Ngày 08/12/2026.

> Bước test giai đoạn 0 (nhánh `rvt/gd0-test`) đã rà lại file này và sửa các chỗ sai so với thực tế (đánh dấu
> "[sửa ở bước test]"). Lỗi tìm thấy và cách sửa: `docs/ban-giao/gd0-test.md`.

## Tiến độ

Đọc mục này trước nếu làm tiếp sau khi bị dừng.

- [x] Đọc `CLAUDE.md`, `docs/ke-hoach-trien-khai.md`.
- [x] Dựng solution: `src/ClaudeREVIT.Addin`, `.Chat`, `.Agent`, `.Mcp`, `.Tools`, `tests/ClaudeREVIT.Tests`.
- [x] Cấu hình build ba nền, bốn đời Revit (`build/Revit.props`, `build/Revit.targets`).
- [x] Add-in rỗng: `App` (IExternalApplication), `ClaudeREVIT.addin`, tab + nút "Giới thiệu" mở cửa sổ WPF.
- [x] Test (15 test) và chương trình thăm dò cổng `127.0.0.1`.
- [x] Build và test trên Mac (kết quả ở dưới).
- [x] Workflow CI `.github/workflows/ci.yml`, `build.ps1`.
- [x] Commit `19efc5b` (mã + CI), đã đẩy, kích hoạt CI lần đầu. Kiểm repo riêng tư trước khi đẩy: `404`.
- [x] Tài liệu: `README.md`, `.gitignore`, `docs/tong-quan.md`, bàn giao này, `docs/checklist-gd0.md`; sửa mục
  "Build và test" và cấu trúc trong `CLAUDE.md`.
- [ ] Chờ chủ dự án xem CI (thread không xem được CI).
- [ ] Chờ chủ dự án thử tay trên Revit theo `docs/checklist-gd0.md`. **Chưa thử trên Revit thật.**

## Đã làm

**Solution** `ClaudeREVIT.sln` (định dạng `.sln` cổ điển, mở được bằng Visual Studio 2022):

| Project | Nền build | Tham chiếu |
| --- | --- | --- |
| `src/ClaudeREVIT.Addin` | theo đời Revit (xem dưới) | RevitAPI, RevitAPIUI, WPF; Chat, Agent, Mcp, Tools |
| `src/ClaudeREVIT.Chat` | `net48;net8.0-windows;net10.0-windows` | WPF; không Revit |
| `src/ClaudeREVIT.Agent` | `netstandard2.0` (một bản dùng chung ba nền) | không gì |
| `src/ClaudeREVIT.Mcp` | `netstandard2.0` (một bản dùng chung ba nền) | không gì |
| `src/ClaudeREVIT.Tools` | theo đời Revit | chỉ RevitAPI (không RevitAPIUI, không WPF) |
| `tests/ClaudeREVIT.Tests` | Windows: `net48;net8.0;net10.0`; Mac/Linux: `net10.0` | Agent, Mcp; xUnit |
| `tests/ClaudeREVIT.LoopbackProbe` | như trên | không gì (chương trình thăm dò, không vào bản add-in) |

**Build theo đời Revit** (`build/Revit.props`, chỗ duy nhất ghi bảng này):

| `-p:RevitVersion=` | Nền build | Gói `Nice3point.Revit.Api.RevitAPI` / `RevitAPIUI` |
| --- | --- | --- |
| `2024` | `net48` | `2024.0.0` |
| `2025` | `net8.0-windows` | `2025.0.2` |
| `2026` | `net8.0-windows` | `2026.0.4` |
| `2027` (mặc định) | `net10.0-windows` | `2027.0.0` |

- Project dính Revit (`Addin`, `Tools`) có `bin/Revit<đời>/` và `obj/Revit<đời>/` riêng: build lần lượt các đời không
  phải xoá `bin`/`obj`.
- Hằng số biên dịch `REVIT<đời>` (vd `REVIT2025`) và thuộc tính assembly `ClaudeREVIT.RevitVersion` ghi đời đã build.
- Gói Revit API tham chiếu với `ExcludeAssets="runtime"` và `PrivateAssets="all"`; gói chỉ có thư mục `ref/` (đã mở
  gói kiểm). Thêm target `ClaudeRevitCheckNoAutodeskFiles` chạy sau mỗi lần build: thấy `RevitAPI*.dll`,
  `AdWindows.dll`, `UIFramework*.dll` trong thư mục build thì báo lỗi.
- Sau mỗi lần build `Addin`, target `ClaudeRevitPackageAddin` xếp bản add-in vào `out/Revit<đời>/`:
  `ClaudeREVIT.addin` + `ClaudeREVIT/*.dll` (+ `.pdb`, `.deps.json`).
- `EnableWindowsTargeting` tự bật trên máy không phải Windows (`Directory.Build.props`).

**Add-in rỗng**

- `src/ClaudeREVIT.Addin/App.cs`: `ClaudeREVIT.Addin.App : IExternalApplication`. `OnStartup` tạo tab; lỗi thì hiện
  hộp thoại có nội dung lỗi, trả `Result.Failed`, không ném exception ra Revit.
- `RibbonSetup.cs`: tab `ClaudeREVIT`, nhóm `ClaudeREVIT`, nút `Giới thiệu`. Biểu tượng (vuông cam, chữ C) vẽ bằng mã
  WPF, không cần file ảnh; vẽ lỗi thì nút chỉ hiện chữ.
- `Commands/AboutCommand.cs` (`TransactionMode.ReadOnly`): mở `AboutWindow` (cửa sổ WPF trong project `Chat`) hiện
  phiên bản add-in, đời Revit đã build, đời Revit đang chạy, nền .NET, thư mục add-in; cảnh báo nếu chép nhầm đời.
  WPF lỗi thì hiện cùng nội dung bằng `TaskDialog` kèm lỗi. Nút "Chép thông tin" để chủ dự án dán gửi lại.
- `ClaudeREVIT.addin`: `Type="Application"`, `Assembly` là đường dẫn tương đối `ClaudeREVIT\ClaudeREVIT.Addin.dll`,
  `AddInId` `A0F15A4B-7FD3-47E8-B558-3B3B2B8569ED`, `FullClassName` `ClaudeREVIT.Addin.App`, `VendorId` `ClaudeREVIT`.
  Một file dùng chung cho cả bốn đời.

**Test** (`tests/ClaudeREVIT.Tests`, 15 test): MCP server chỉ nghe loopback, cổng 0, tên `clauderevit`; TcpListener trên
127.0.0.1 trả lời được một yêu cầu HTTP; ghi lại kết quả HttpListener; module Agent/Mcp nạp được; đủ 6 project; repo
không có file cấm (`RevitAPI*.dll`, `*.pfx`, `*.pem`, `*.snk`, `*.key`, `*.rvt`, `*.rfa`…); file `.addin` khớp lớp
`App`; gói Revit API chỉ tham chiếu; bảng đời → nền → gói đúng.

**CI** (`.github/workflows/ci.yml`): một job `windows-latest`, chạy khi đẩy `rvt/**` (bỏ qua lần đẩy chỉ sửa `docs/**`
hoặc `*.md`) và khi bấm chạy tay (nút này chỉ hiện khi `ci.yml` đã nằm trên nhánh mặc định của repo, hiện chưa có;
[sửa ở bước test]); lần đẩy mới huỷ lần chạy cũ cùng nhánh; giới hạn 30 phút. Các bước: cài .NET 8 + 10,
đệm gói NuGet, `./build.ps1` (kiểm `git ls-files` không có file cấm → build bốn đời → test ba nền, xuất `.trx` vào
`out/_kiem-tra/test` → kiểm `out/` không có file của Autodesk), chạy thăm dò cổng bằng tài khoản thường
(`continue-on-error`), lưu `out/` thành artifact `ClaudeREVIT-addin-<sha>` (14 ngày).

## Hai câu hỏi kỹ thuật

### (a) Nghe HTTP trên `127.0.0.1` có cần quyền admin trên Windows không?

**Trạng thái: chờ kết quả CI.** Chưa có bằng chứng trên Windows; chỉ có bằng chứng trên Mac (không phải câu hỏi chính).

Phép thử đã dựng (`tests/ClaudeREVIT.LoopbackProbe`), chạy trên cả `net48`, `net8.0`, `net10.0`, thử ba cách:

1. `TcpListener` gắn `127.0.0.1`, cổng 0 (hệ điều hành chọn), tự trả lời HTTP. Đây là cách MCP server tự viết sẽ dùng
   (theo kế hoạch: tự viết server tối giản, một bộ mã ba nền).
2. `HttpListener` (http.sys trên Windows) với tiền tố `http://127.0.0.1:<port>/`.
3. `HttpListener` với tiền tố `http://localhost:<port>/`.

Vì máy CI của GitHub chạy bằng tài khoản admin, script `run-as-standard-user.ps1` tạo tạm một tài khoản Windows thường
(nhóm Users), chạy chương trình thăm dò bằng tài khoản đó (`Start-Process -Credential`, hỏng thì chuyển sang tác vụ
lịch một lần), rồi xoá tài khoản. Mỗi file kết quả ghi `elevatedAdmin=True/False` để biết lần chạy có quyền admin
thật hay không. Kết quả nằm trong artifact: `_kiem-tra/loopback/loopback-summary.txt` và từng file
`loopback-<nền>-current-user.txt` / `loopback-<nền>-standard-user.txt`. Test `TcpListener_OnLoopback_ServesHttpRequest`
cũng chạy trên ba nền trong CI (bằng tài khoản admin).

[sửa ở bước test] Script nay chỉ chạy trên máy CI của GitHub (`GITHUB_ACTIONS=true`, `RUNNER_ENVIRONMENT=github-hosted`),
khi có cờ `-CreateTemporaryUser` và quyền admin; tên tài khoản, tên tác vụ lịch, thư mục làm việc đều ngẫu nhiên; chỉ xoá
thứ chính nó tạo; mật khẩu được che trong log. Mức bằng chứng khi CI chạy xong: máy CI là Windows Server, không phải
Windows 10/11 của khách; nếu phải dùng đường lui bằng tác vụ lịch thì tài khoản tạm có thêm nhóm "Performance Log Users"
(không phải admin). Hai điểm này ghi kèm khi đọc kết quả.

Dự đoán (chưa kiểm, để thread sau đối chiếu): cách 1 không cần admin (gắn socket vào loopback là quyền của mọi tiến
trình); cách 2 có thể bị từ chối với tài khoản thường (lỗi 5, Access denied) vì http.sys đòi đăng ký URL; cách 3 thường
được phép. Nếu CI xác nhận, giai đoạn 3 nên dùng cách 1.

Bằng chứng đã có trên Mac (`.NET 10.0.14`, macOS, tài khoản thường):
`TcpListener 127.0.0.1:0: OK`; `HttpListener http://127.0.0.1:<port>/: OK`; `HttpListener http://localhost:<port>/: LOI`
(HttpListener của .NET trên macOS chỉ nghe `::1` cho `localhost`, phép thử nối tới `127.0.0.1` nên bị từ chối; không áp
dụng cho Windows).

### (b) Giao diện WPF có build được cho `net48` trên CI không?

**Trạng thái: đã có bằng chứng trên Mac; chờ CI cho bằng chứng trên Windows.**

- Trên Mac, `dotnet build` với `EnableWindowsTargeting=true` build được `ClaudeREVIT.Chat` (có `AboutWindow.xaml`) cho
  cả `net48`, `net8.0-windows`, `net10.0-windows`, 0 cảnh báo. Đã kiểm trong file `ClaudeREVIT.Chat.dll` của cả bốn bản
  `out/Revit<đời>/` có tài nguyên `views/aboutwindow.baml` (XAML đã biên dịch) và hàm `InitializeComponent`.
- Trên CI (Windows), cùng project được build trong `build.ps1`; CI xanh là bằng chứng. Chưa xem được kết quả.
- WPF có chạy được trong Revit không: nút "Giới thiệu" mở chính cửa sổ WPF này; chủ dự án kiểm theo checklist.

## Đã kiểm thế nào, kết quả thật

Máy Mac của chủ dự án, .NET SDK 10.0.403 (Homebrew, chỉ có runtime .NET 10.0.14), 08/12/2026:

| Lệnh | Kết quả |
| --- | --- |
| `dotnet build src/ClaudeREVIT.Addin -c Release -p:RevitVersion=2024` (net48) | đạt, 0 cảnh báo, 0 lỗi |
| `… -p:RevitVersion=2025` (net8.0-windows) | đạt, 0 cảnh báo, 0 lỗi |
| `… -p:RevitVersion=2026` (net8.0-windows) | đạt, 0 cảnh báo, 0 lỗi |
| `… -p:RevitVersion=2027` (net10.0-windows) | đạt, 0 cảnh báo, 0 lỗi |
| `dotnet test tests/ClaudeREVIT.Tests -c Release` (net10.0) | **15/15 đạt**, 0 trượt |
| `dotnet build tests/ClaudeREVIT.Tests -c Release -p:AllTestFrameworks=true` (net48, net8.0, net10.0) | biên dịch đạt, 0 cảnh báo |
| `dotnet build tests/ClaudeREVIT.LoopbackProbe -c Release -p:AllTestFrameworks=true` | biên dịch đạt, 0 cảnh báo |
| `dotnet run --project tests/ClaudeREVIT.LoopbackProbe -f net10.0` | chạy được, kết quả ở mục (a) |

Build lại sạch từ đầu (xoá hết `bin`, `obj`, `out`) rồi chạy lại cả bốn đời và test: cùng kết quả. Thư mục `out/` sau
build: mỗi đời có `ClaudeREVIT.addin` và `ClaudeREVIT/` với 5 dll (`Addin`, `Chat`, `Agent`, `Mcp`, `Tools`), `.pdb`,
và `ClaudeREVIT.Addin.deps.json` (bản .NET 8/10); không có file của Autodesk, không có dll facade của netstandard trong
bản net48. Đã kiểm `ClaudeREVIT.Addin.dll` của từng đời tham chiếu `RevitAPI`/`RevitAPIUI` và đúng nền
(`.NETFramework,Version=v4.8`, `.NETCoreApp,Version=v8.0`, `v10.0`).

**Kết luận cho mục "Build và test" của `CLAUDE.md`:** máy Mac build được **cả bốn đời / ba nền** (kể cả net48 và WPF),
chạy test được trên **net10.0**; net48 và net8.0 chỉ kiểm biên dịch, không chạy được (không có runtime/Mono).

## Chưa kiểm được, vì sao

- **Chưa thử trên Revit thật** (máy này là Mac). Checklist: `docs/checklist-gd0.md`.
- **Kết quả CI:** đã đẩy `19efc5b` lên `rvt/gd0-nen-mong`, chờ chủ dự án xem CI. Thread không đăng nhập `gh` bằng
  `Tieudao-dot` nên không xem được.
- **Hai script PowerShell** (`build.ps1`, `tests/ClaudeREVIT.LoopbackProbe/run-as-standard-user.ps1`) chưa chạy lần nào:
  máy Mac không có PowerShell, cài tạm PowerShell bị chặn (không lách). Đã chạy tay đúng các lệnh `dotnet` mà
  `build.ps1` gọi (bốn lần build, `dotnet test` với `--logger trx --results-directory out/_kiem-tra/test`): đạt. Lần
  chạy CI đầu tiên là lần đầu hai script chạy; nếu CI đỏ ở bước "Build bốn đời Revit và chạy test" mà log không có lỗi
  `dotnet`, nghi script trước.
- **Test trên net48, net8.0** chỉ chạy trên CI Windows.
- **Câu hỏi (a)** trên Windows: chờ artifact CI (`_kiem-tra/loopback/loopback-summary.txt`). `Start-Process -Credential`
  trên máy CI có thể không chạy; đã có đường lui bằng tác vụ lịch, nhưng cả hai chưa thử.
- Add-in chưa ký số: Revit sẽ hỏi "Unsigned Add-In" khi mở (giai đoạn 6, bộ cài, xử lý ký số; [sửa ở bước test]).
- Revit 2026 có cơ chế tách thư viện của add-in (khai báo trong `.addin`); chưa dùng, chưa kiểm cần hay không.

## Quyết định tự chọn

Chọn theo hướng rẻ, an toàn, đổi lại được. Chủ dự án xem lại khi tiện.

1. **Chọn đời Revit bằng `-p:RevitVersion=<đời>` thay vì `-f <nền>`**: Revit 2025 và 2026 cùng nền `net8.0-windows`
   nhưng phải dùng gói Revit API khác nhau, nên `-f` không đủ phân biệt. Không ghi thì mặc định 2027. Đổi mặc định ở
   `build/Revit.props`.
2. **Phiên bản gói Revit API: bản ổn định đầu tiên của mỗi đời** (`2024.0.0`, `2025.0.2`, `2026.0.4`, `2027.0.0`), để mã
   không vô tình dùng API chỉ có ở bản cập nhật sau và add-in chạy trên mọi bản cập nhật của đời đó. Đổi một dòng trong
   `build/Revit.props` nếu cần API mới hơn.
3. **`Agent` và `Mcp` build `netstandard2.0`** (một bản dùng chung ba nền) thay vì build ba lần. Hệ quả: chỉ dùng được
   API có trong netstandard2.0 (gần như net48). Cần API mới hơn thì đổi sang `net48;net8.0;net10.0`.
4. **`Chat` build ba nền một lần**, không dính Revit. `Tools` dính RevitAPI nên build theo đời; phần lõi muốn test không
   cần Revit thì giai đoạn 3 có thể tách ra project riêng không tham chiếu Revit.
5. **Test chạy ba nền trên Windows, chỉ net10.0 trên Mac**; thêm cờ `-p:AllTestFrameworks=true` để kiểm biên dịch đủ ba
   nền trên Mac.
6. **Thư viện test**: xUnit 2.9.3, xunit.runner.visualstudio 3.1.5, Microsoft.NET.Test.Sdk 17.14.1 (chỉ trong project
   test, không vào bản add-in). Add-in không dùng thư viện ngoài nào.
7. **Ribbon tạm**: tab và nhóm tên `ClaudeREVIT`, nút `Giới thiệu` mở cửa sổ WPF (thay cho hộp thoại thường, để thử luôn
   WPF trong Revit). Giai đoạn 1 thêm nút "Chat".
8. **Bố trí add-in**: `ClaudeREVIT.addin` + thư mục con `ClaudeREVIT\` chứa dll, đường dẫn tương đối; cài theo người
   dùng ở `%AppData%\Autodesk\Revit\Addins\<đời>\` (không cần admin). `AddInId` cố định (ở trên), đổi thì Revit coi là
   add-in khác.
9. **Phiên bản add-in** `0.0.1` (`Directory.Build.props`); dòng phiên bản đầy đủ có thêm mã commit (SDK tự thêm).
10. **Bản build có kèm `.pdb`** để lỗi có số dòng; bộ cài giai đoạn 6 quyết có đóng gói hay không.
11. **Tắt cảnh báo nền hết hạn hỗ trợ** (`CheckEolTargetFramework=false`): theo lịch của Microsoft mà tớ nhớ, .NET 8 hết
    hỗ trợ tháng 11/2026 (chưa kiểm lại hôm nay), nhưng Revit 2025, 2026 bắt buộc dùng .NET 8.
12. **`global.json`**: SDK tối thiểu 10.0.100, cho dùng bản mới hơn (`latestMajor`).
13. **CI tiết kiệm phút**: một job; không chạy khi chỉ sửa tài liệu; huỷ lần chạy cũ khi có lần đẩy mới; giới hạn 30
    phút; đệm gói NuGet; artifact giữ 14 ngày. Số phút miễn phí cho repo riêng tư chưa kiểm.
14. **Trả lời câu hỏi (a) bằng tài khoản Windows tạm** tạo trên máy CI (mật khẩu ngẫu nhiên, xoá ngay sau khi chạy).
    Bước này `continue-on-error`, hỏng không làm CI đỏ.
15. **Solution dạng `.sln`** (không phải `.slnx`) để Visual Studio bản cũ mở được.

## Con số chờ chủ dự án duyệt

Không có. Giai đoạn 0 không có con số nào khách nhìn thấy hay làm đổi kết quả của khách.

Số kỹ thuật bên trong (không phải hỏi, ghi để biết): thời gian chờ trong phép thử cổng 10 giây; CI giới hạn 30 phút;
artifact giữ 14 ngày; chờ tác vụ lịch tối đa 120 giây.

## Cách build và chạy test

```bash
export DOTNET_CLI_TELEMETRY_OPTOUT=1
dotnet build src/ClaudeREVIT.Addin -c Release -p:RevitVersion=2024   # rồi 2025, 2026, 2027
dotnet test tests/ClaudeREVIT.Tests -c Release
```

- Bản add-in xếp sẵn trong `out/Revit<đời>/`.
- Trên Windows: `./build.ps1` (tham số `-RevitVersions 2025` để build một đời, `-SkipTests` bỏ test).
- Kiểm biên dịch test đủ ba nền trên Mac: thêm `-p:AllTestFrameworks=true`.
- Thăm dò cổng bằng tài khoản thường: chỉ chạy trong CI (`run-as-standard-user.ps1 -CreateTemporaryUser`); ở máy khác
  script từ chối, không tạo gì [sửa ở bước test]. Muốn thử nhanh bằng tài khoản đang dùng thì chạy
  `dotnet run --project tests/ClaudeREVIT.LoopbackProbe -f net10.0`.

## Ghi chú cho giai đoạn sau

- Giai đoạn 1: view model của khung chat muốn test trên Mac thì không nên nằm trong project WPF; hoặc tách project view
  model (`netstandard2.0`), hoặc chỉ test trên CI Windows.
- Giai đoạn 3: chọn cách nghe HTTP theo kết quả câu hỏi (a). Chỗ Revit API khác nhau giữa các đời gom vào một file trong
  `Tools`, dùng hằng số `REVIT2024`…`REVIT2027` đã có.
- Giai đoạn 6 (bộ cài; trước khi thêm giai đoạn Skill vẽ là giai đoạn 5): `build.ps1` đã build bốn đời vào `out/`;
  thêm bước gọi `ISCC.exe`.

## Thời gian

Khoảng 30 phút làm việc thực tế (16:24 → khoảng 16:55 UTC, 08/12/2026). Tốn nhất: tải gói Revit API lần đầu (mỗi gói
khoảng 45 MB, 8 gói) và build lại bốn đời. Không xem được số token chính xác.
