# Bàn giao bước đổi tên: ClaudeREVIT → AIchatREVIT

Agent con của bước đổi tên, nhánh `rvt/doi-ten`, thư mục `/home/user/ClaudeREVIT` (máy cloud Linux). Xuất phát từ
`6042c55` (= commit cuối giai đoạn 1 `c8d6296` + gộp quy tắc `4f2efdd` + file tiến độ của luồng điều phối). Ngày
09/12/2026. Chủ dự án dặn 09/12/2026: "Đổi tên dự án thành AIchatREVIT".

## Tiến độ

Đọc mục này trước nếu làm tiếp sau khi bị dừng.

- [x] Xoá `out/`, `bin/`, `obj/` build thử với tên cũ.
- [x] `git mv` thư mục, file project, solution, file `.addin` sang tên mới (giữ lịch sử file).
- [x] Đổi tên trong nội dung file (trừ các file được giữ, xem "Đã làm").
- [x] Tài liệu: `README.md`, `docs/tong-quan.md`, hai checklist, `CLAUDE.md` (khối Cấu trúc, mục Build và test).
- [x] Test chặn tên cũ `tests/AIchatREVIT.Tests/ProjectNameTests.cs`; thử cố ý cài lại tên cũ, thấy test trượt, đã
  khôi phục.
- [x] Build bốn đời, chạy toàn bộ test, biên dịch test ba nền, kiểm cú pháp `.ps1`.
- [x] Commit `a37afe1` (mã, test, tài liệu). Kiểm repo riêng tư (`private: true`), đẩy nhánh `rvt/doi-ten`.
- [x] Đọc CI: lần chạy `48187663408` trên `a37afe1`: đạt phần đổi tên (chi tiết ở "Đã kiểm thế nào"); không cần lượt
  sửa nào theo CI.
- [x] Cập nhật bàn giao này với kết quả CI (commit chỉ sửa tài liệu, không kích CI).

## Đã làm

### Đổi tên file và thư mục (`git mv`)

| Cũ | Mới |
| --- | --- |
| `ClaudeREVIT.sln` | `AIchatREVIT.sln` |
| `src/ClaudeREVIT.Addin/` (+ `ClaudeREVIT.Addin.csproj`, `ClaudeREVIT.addin`) | `src/AIchatREVIT.Addin/` (+ `AIchatREVIT.Addin.csproj`, `AIchatREVIT.addin`) |
| `src/ClaudeREVIT.Chat/`, `src/ClaudeREVIT.Chat.Core/`, `src/ClaudeREVIT.Agent/`, `src/ClaudeREVIT.Mcp/`, `src/ClaudeREVIT.Tools/` | `src/AIchatREVIT.*/` cùng tên file project mới |
| `tests/ClaudeREVIT.Tests/`, `tests/ClaudeREVIT.LoopbackProbe/` | `tests/AIchatREVIT.Tests/`, `tests/AIchatREVIT.LoopbackProbe/` |

### Đổi trong nội dung

- **Mã:** namespace, `RootNamespace`, `AssemblyName` của mọi project; `using`, `x:Class`, `clr-namespace` trong XAML;
  đường dẫn `ProjectReference`; tên trong solution.
- **Khách thấy:** tab và nhóm ribbon (`RibbonSetup.TabName`, `PanelName`), tooltip nút Chat, mã nút
  (`AIchatREVIT.Chat`, `AIchatREVIT.About`), tiêu đề khung chat (`ChatTexts.PaneTitle`), tiêu đề và tên trong cửa sổ
  Giới thiệu, tiêu đề các hộp thoại `TaskDialog` (lỗi khởi động, nút Chat, Giới thiệu).
- **File `.addin`:** `Name`, `Assembly` (`AIchatREVIT\AIchatREVIT.Addin.dll`), `FullClassName`
  (`AIchatREVIT.Addin.App`), `VendorId` và `VendorDescription` (trước là tên cũ, nay `AIchatREVIT`). **Giữ**
  `AddInId` `A0F15A4B-7FD3-47E8-B558-3B3B2B8569ED`.
- **Giữ** GUID của dockable pane `6B0E6A8E-3C1F-4F55-9A43-2D6C3A1B7E21` (Revit nhớ vị trí bảng theo GUID).
- **Tên MCP server:** `McpServerDefaults.ServerName` = `aichatrevit` (lệnh hiện ra dạng `mcp__aichatrevit__*`);
  `LoopbackTests` kiểm giá trị mới.
- **Thư mục dữ liệu, tên `Transaction`:** mã chưa nhắc tới (giai đoạn 2 và 3 mới có), nên không có gì để đổi; các giai
  đoạn sau viết thẳng `%AppData%\AIchatREVIT`, `%LocalAppData%\AIchatREVIT`, `AIchatREVIT: <tên lệnh>`.
- **Build:** `Directory.Build.props` (`Product`, `Company`, `Copyright`, điều kiện `IsRevitProject`),
  `build/Revit.props` (chú thích), `build/Revit.targets` (`AssemblyMetadata` `AIchatREVIT.RevitVersion`, tên target
  `AIchatREVITCheckRevitVersion`, `AIchatREVITCheckNoAutodeskFiles`, item `_AIchatREVITForbidden`), target xếp bản
  add-in `AIchatREVITPackageAddin` trong csproj (xếp vào `out/Revit<đời>/AIchatREVIT.addin` + `AIchatREVIT/`).
- **Script và CI:** `build.ps1` (đường dẫn project, kiểm `out/`, tiền tố file `.trx`),
  `tests/AIchatREVIT.LoopbackProbe/run-as-standard-user.ps1` (đường dẫn, tên tác vụ tạm `AIchatREVIT-probe-…`),
  `.github/workflows/ci.yml` (đường dẫn script, artifact `AIchatREVIT-addin-<commit>`). Các file `.ps1` vẫn chỉ có
  ký tự ASCII.
- **Test có sẵn:** `RepoLayout` (tìm `AIchatREVIT.sln`), `RepoHygieneTests`, `BuildLayoutTests`, `UiHygieneTests`,
  `ModuleTests`, `LoopbackTests` và các test khung chat: sửa tên cho khớp; không bỏ, không tắt test nào.
- **Tài liệu:** `README.md` (tên, cấu trúc, lệnh, một đoạn báo đổi tên và chỗ gỡ bản cũ), `docs/tong-quan.md` (tên,
  thêm dòng bước đổi tên vào bảng tiến độ), `docs/checklist-gd0.md` (tên mới + ghi chú: bản build của nhánh giai đoạn 0
  còn tên cũ, nên thử theo checklist giai đoạn 1), `docs/checklist-gd1.md` (tên mới, **Bước 0. Gỡ bản tên cũ** đứng
  đầu, chọn bản build từ `rvt/doi-ten` trở đi), `CLAUDE.md` (chỉ khối Cấu trúc và mục Build và test; thêm một dòng về
  test chặn tên cũ). `build.ps1` vẫn chép `docs/checklist-gd1.md` thành `out/HUONG-DAN-THU.md`, nên bước gỡ bản cũ
  có luôn trong bản build.

### Giữ nguyên (đúng lời dặn)

- Chữ "Claude", "Claude Code" khi nói về sản phẩm của Anthropic ("chưa nối Claude", "chạy Claude Code"…).
- Tên repo và link remote `Tieudao-dot/ClaudeREVIT`, tên nhánh `rvt/…`, thư mục làm việc trên máy.
- `docs/ke-hoach-trien-khai.md`, `docs/ban-giao/chuoi-cloud.md`, các bản bàn giao đã viết (`gd0.md`, `gd0-test.md`,
  `gd1.md`) và các mục khác của `CLAUDE.md`.

### Test chặn tên cũ: `tests/AIchatREVIT.Tests/ProjectNameTests.cs` (7 test)

Quét mọi file git theo dõi và file mới chưa add (`git ls-files --cached --others --exclude-standard`; không có git
thì duyệt thư mục, bỏ `bin`, `obj`, `out`…). Tìm tên cũ ở mọi kiểu viết hoa thường, kể cả có dấu cách, gạch, chấm,
gạch dưới ở giữa (biểu thức `claude[-_. ]?revit`, không phân biệt hoa thường).

- `PathNames_DoNotContainOldName_AndSpellNewNameCorrectly`: tên file, tên thư mục.
- `FileContents_DoNotContainOldName_OutsideAllowList`: nội dung file chữ (bỏ qua file nhị phân).
- `FileContents_SpellNewNameCorrectly`: mọi cách viết tên mới (kể cả có dấu cách / gạch ở giữa) phải đúng
  `AIchatREVIT`, riêng tên MCP server viết thường `aichatrevit`. Áp cho mọi file, không có ngoại lệ.
- `ClaudeMd_StructureAndBuildSections_UseNewName`: `CLAUDE.md` được nhắc tên cũ ở phần lịch sử, nhưng khối Cấu trúc
  và mục Build và test phải theo tên mới.
- `ChecklistStillTellsToRemoveOldInstall`: `docs/checklist-gd1.md` còn bước gỡ bản tên cũ và bước đó đứng đầu.
- `AllowList_HasNoStaleEntries`: mục cho phép nào trỏ tới file không còn, hay cụm chữ không còn trong file, thì báo để
  xoá khỏi danh sách.
- `Scanner_FindsOldName_InEveryCasing`: tự kiểm bộ quét (bắt đủ các kiểu viết; không bắt "Claude Code trong Revit").

Danh sách cho phép (nằm trong file test, mỗi mục có lý do):

| Chỗ | Lý do |
| --- | --- |
| chuỗi `Tieudao-dot/ClaudeREVIT` ở mọi file | tên repo và link remote; đổi tên repo là việc của chủ dự án |
| `CLAUDE.md` (cả file, trừ khối Cấu trúc và mục Build và test) | lịch sử điểm chốt, tên repo |
| `docs/ke-hoach-trien-khai.md` | kế hoạch ghi việc đổi tên (mục 2.6) |
| `docs/ban-giao/chuoi-cloud.md` | bảng tiến độ của luồng điều phối |
| `docs/ban-giao/gd0.md`, `gd0-test.md`, `gd1.md` | bàn giao viết trước khi đổi tên; không sửa |
| `docs/ban-giao/doi-ten.md` | bàn giao này, phải nêu tên cũ |
| `docs/checklist-gd1.md`: đúng hai cụm `` `ClaudeREVIT.addin` `` và `` `ClaudeREVIT` `` | Bước 0 gỡ bản thử tên cũ |

Chính file test không chứa tên cũ liền một khối (ghép chuỗi), nên `git grep -i clauderevit` không ra file test.

## Đã kiểm thế nào

Máy cloud Linux (Ubuntu 24.04), .NET SDK 10.0.405, PowerShell 7.7.1, 09/12/2026, sau lần sửa cuối, trên nội dung của
commit `a37afe1`:

| Kiểm | Kết quả |
| --- | --- |
| `dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024` | đạt, 0 cảnh báo, 0 lỗi |
| … `RevitVersion=2025` | đạt, 0 cảnh báo, 0 lỗi |
| … `RevitVersion=2026` | đạt, 0 cảnh báo, 0 lỗi |
| … `RevitVersion=2027` | đạt, 0 cảnh báo, 0 lỗi |
| `out/Revit<đời>/` | mỗi đời có `AIchatREVIT.addin` và thư mục `AIchatREVIT/` với 6 dll `AIchatREVIT.*` (Addin, Agent, Chat, Chat.Core, Mcp, Tools); không còn file nào mang tên cũ |
| `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0) | 141 đạt / 141 (134 cũ + 7 mới), 0 bỏ qua |
| `dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true` | biên dịch đạt net48, net8.0, net10.0; 0 cảnh báo |
| `dotnet build tests/AIchatREVIT.LoopbackProbe -c Release` | đạt, 0 cảnh báo |
| `dotnet sln AIchatREVIT.sln list` | 8 project, đường dẫn đều có thật |
| Parser của PowerShell (`[Parser]::ParseFile`) cho `build.ps1`, `run-as-standard-user.ps1` | không lỗi cú pháp; cả hai chỉ có ký tự ASCII |
| `git grep -i clauderevit` | chỉ còn ở `CLAUDE.md` (4 dòng: lịch sử, tên repo, remote), `docs/ke-hoach-trien-khai.md`, ba bàn giao cũ, `docs/ban-giao/chuoi-cloud.md`, `docs/checklist-gd0.md` và `docs/checklist-gd1.md` (tên repo; Bước 0), cùng bàn giao này |

CI trên Windows, lần chạy `48187663408`, commit `a37afe1`, nhánh `rvt/doi-ten` (kết luận chung của lần chạy:
**failure**, chỉ vì 3 test đã biết):

| Bước CI | Kết quả |
| --- | --- |
| Build bốn đời trong `build.ps1` | 2024, 2025, 2026, 2027 đạt, 0 cảnh báo, 0 lỗi; xếp vào `out\Revit<đời>\` |
| Test net8.0 | 141 / 141 đạt |
| Test net10.0 | 141 / 141 đạt |
| Test net48 | 138 / 141: trượt **đúng 3 test đã biết** của `ChatViewModelTests` (`NewConversation_ClearsMessages_StopsRunningTurn_AndResetsBackend`, `Stop_BeforeAnyText_RemovesEmptyAnswer_AndIsReadyAgain`, `Dispose_CancelsRunningTurn_AndDisablesCommands`), giống hệt lần chạy `48185934715` trước khi đổi tên |
| `ProjectNameTests` (7 test) | đạt trên cả ba nền (đọc được `git ls-files` trên máy Windows) |
| Thử cổng 127.0.0.1 bằng tài khoản thường | bị bỏ qua (chỉ chạy khi bước trước đạt) |
| Lưu bản build | có artifact `AIchatREVIT-addin-a37afe1…` (khoảng 0,5 MB) |

Không có lỗi CI nào do đổi tên; không có lượt sửa theo CI.

Thử cố ý làm hỏng (rồi khôi phục, chạy lại đạt 7/7):

- đặt lại tên tab cũ (kiểu chữ `ClaudeRevit`) vào `RibbonSetup.cs`: `FileContents_DoNotContainOldName_OutsideAllowList`
  trượt, chỉ đúng dòng 18;
- viết sai kiểu chữ tên mới trong `ChatTexts.cs` (chữ C hoa): `FileContents_SpellNewNameCorrectly` trượt;
- tạo file mới chưa add có tên cũ viết thường trong tên file: `PathNames_…` trượt;
- đưa tên cũ vào lệnh test trong mục Build và test của `CLAUDE.md`: `ClaudeMd_StructureAndBuildSections_UseNewName`
  trượt;
- đổi tiêu đề Bước 0 trong checklist: `ChecklistStillTellsToRemoveOldInstall` trượt.

## Con số chờ chủ dự án duyệt

Không có.

## Quyết định tự chọn

1. **Giữ tiền tố khoá theme `CR.*`** (vd `CR.Text`, `CR.FontSize`): khách không thấy, test chặn tên cũ không coi là
   tên cũ. Đổi sẽ chạm hầu hết XAML, C# và test giao diện mà không đổi gì khách thấy; muốn đổi sau thì thay đồng bộ
   một lượt (`ThemeKeys.cs`, XAML, `UiHygieneTests`).
2. **`VendorId` và `VendorDescription` của file `.addin` đổi thành `AIchatREVIT`** (trước là tên cũ). Revit hiện
   `VendorDescription` trong hộp "Security - Unsigned Add-In"; `VendorId` không phải mã nhận diện add-in (mã đó là
   `AddInId`, giữ nguyên).
3. **Tên target, item, metadata nội bộ của MSBuild viết đúng kiểu chữ `AIchatREVIT`** (vd `AIchatREVITPackageAddin`),
   kể cả chỗ trước viết `ClaudeRevit…`, để test kiểu chữ áp cho mọi file không ngoại lệ. Khách không thấy.
4. **Test kiểu chữ tên mới áp cho mọi file** (không chỉ chữ khách thấy): rộng hơn lời dặn, rẻ và tránh lẫn kiểu chữ ở
   tài liệu. Tên viết thường `aichatrevit` được phép ở mọi file (tên MCP server sẽ xuất hiện ở mã giai đoạn 2, 3 và tài
   liệu).
5. **Bộ quét bắt cả tên cũ có dấu cách / gạch ở giữa** (vd "Claude Revit"). Không bắt chữ "Claude" đứng riêng.
6. **Danh sách cho phép theo cụm chữ ở `docs/checklist-gd1.md`** thay vì cho phép cả file: chỉ hai cụm của Bước 0.
   `README.md` và `docs/tong-quan.md` báo việc đổi tên mà không nhắc tên cũ, trỏ sang Bước 0 của checklist.
7. **`docs/checklist-gd0.md` đổi theo tên mới** (như lời dặn) và thêm ghi chú: bản build của nhánh giai đoạn 0 còn tên
   cũ, nay nên thử theo checklist giai đoạn 1.
8. **Checklist giai đoạn 1 chỉ dùng bản build từ `rvt/doi-ten` trở đi**; bản của `rvt/gd1-khung-chat` còn tên cũ.

## Chưa kiểm được

- **Chưa chạy trên Revit thật** (máy cloud Linux không có Revit, không chạy được WPF). Chưa ai thấy tab, bảng, cửa sổ
  Giới thiệu với tên mới; chưa thử Revit có nhận file `AIchatREVIT.addin` mới cạnh việc gỡ bản cũ như Bước 0 mô tả.
- Revit nhớ vị trí bảng theo GUID (giữ nguyên) nên bảng tên mới có thể hiện ở chỗ cũ: chưa thử.
- Test chỉ chạy thật trên net10.0; net48 và net8.0 chỉ kiểm biên dịch trên máy cloud, chạy thật trên CI Windows.
- Trên CI, `build.ps1` dừng ở bước test vì 3 test net48 đã biết, nên **chưa chạy tới**: bước 4 của `build.ps1` (kiểm
  `out\` không có file Autodesk), bước chép `docs/checklist-gd1.md` thành `out/HUONG-DAN-THU.md`, và bước CI thử cổng
  127.0.0.1 bằng tài khoản thường (`run-as-standard-user.ps1`, chỉ kiểm cú pháp trên máy cloud). Artifact vẫn được lưu
  nhưng thiếu `HUONG-DAN-THU.md`. Các bước này chạy lại khi bước test giai đoạn 1 sửa xong 3 test.
- File `.pdb` trong bản build chứa đường dẫn thư mục làm việc lúc build (máy cloud `/home/user/ClaudeREVIT/…`, trên CI
  là thư mục theo tên repo). Đó là tên thư mục làm việc / tên repo, được giữ; không phải chữ khách thấy.

## Ghi chú cho bước sau

- **Bước test giai đoạn 1:** kiểm luôn việc đổi tên (`ProjectNameTests` đã chạy trong bộ test). 3 test
  `ChatViewModelTests` trượt trên net48 (lỗi có từ giai đoạn 1, ghi ở `docs/ban-giao/chuoi-cloud.md`) chưa sửa ở bước
  này. Không thấy lỗi nào khác của giai đoạn 1 trong lúc đổi tên.
- **Giai đoạn 2, 3:** dùng thẳng `%AppData%\AIchatREVIT`, `%LocalAppData%\AIchatREVIT`, tên MCP server
  `McpServerDefaults.ServerName` (`aichatrevit`, quyền `mcp__aichatrevit__*`), tên `Transaction`
  `AIchatREVIT: <tên lệnh>`.
- **Giai đoạn 6 (bộ cài):** máy chủ dự án (và máy thử) có thể còn `ClaudeREVIT.addin` + thư mục `ClaudeREVIT\` của
  bản thử giai đoạn 0 / 1 trong `%AppData%\Autodesk\Revit\Addins\<đời>\`; hai file `.addin` cùng `AddInId` làm Revit
  báo trùng. Bộ cài nên xoá hai thứ đó khi cài (và có thể khi gỡ). Script bộ cài sẽ phải nhắc tên cũ: thêm một mục hẹp
  vào `PhraseAllowList` trong `ProjectNameTests.cs` kèm lý do (vd chỉ cụm tên file / thư mục cũ trong file `.iss`).
- Đổi tên repo trên GitHub (việc của chủ dự án): khi đổi xong, sửa link remote, mục cho phép `Tieudao-dot/…` trong
  `ProjectNameTests.cs` và các chỗ nhắc tên repo.

## Thời gian

Khoảng 45 phút trên máy cloud (gồm chờ CI khoảng 10 phút), ngày 09/12/2026 (giờ UTC tối 08/12). Tốn nhất: viết và tự kiểm test chặn tên cũ,
build bốn đời. Không xem được số token chính xác.
