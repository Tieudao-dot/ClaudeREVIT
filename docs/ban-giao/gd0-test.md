# Bàn giao test giai đoạn 0

Sub-thread test giai đoạn 0, nhánh `rvt/gd0-test` (tách từ `a1b538e` của `rvt/gd0-nen-mong`, đã gộp quy tắc mới nhất ở
`65c1e0b`). Ngày 08–09/12/2026. Agent mới, chưa viết phần nào của giai đoạn 0. **Chưa thử trên Revit thật.**

## Tiến độ

Đọc mục này trước nếu làm tiếp sau khi bị dừng.

- [x] Đọc `CLAUDE.md`, kế hoạch (mục 3, giai đoạn 0), `docs/ban-giao/gd0.md`.
- [x] Việc 1: build sạch từ đầu + test trước khi sửa.
- [x] Việc 2: đối chiếu việc và "Điều kiện xong" của giai đoạn 0.
- [x] Việc 3: soát lịch sử nhánh tìm file cấm, bí mật, email; soát `out/`.
- [x] Việc 4: rà mã add-in, cấu hình build, `.addin`, test; tra tài liệu Autodesk.
- [x] Việc 5: rà `build.ps1`, `run-as-standard-user.ps1`, `ci.yml` bằng mắt (máy không có PowerShell).
- [x] Việc 6: rà phép thử hai câu hỏi kỹ thuật và mức bằng chứng.
- [x] Việc 7: sửa lỗi, thêm 9 test (`tests/ClaudeREVIT.Tests/BuildLayoutTests.cs`).
- [x] Việc 8: rà và sửa `docs/checklist-gd0.md`; sửa `gd0.md`, `README.md`, `docs/tong-quan.md`.
- [x] Việc 9: build sạch + test lại sau lần sửa cuối: đạt.
- [x] Kiểm repo riêng tư (`404`), commit `df1b860` (mã + test + tài liệu), đã đẩy `rvt/gd0-test`: **đã đẩy, chờ chủ
  dự án xem CI** (lần chạy CI của commit `df1b860`). Các commit sau chỉ sửa tài liệu, không chạy CI.
- [ ] Chờ chủ dự án xem CI và thử tay trên Revit. **Chưa thử trên Revit thật.**

## Kết quả build và test thật

Máy Mac của chủ dự án, .NET SDK 10.0.403 (runtime .NET 10.0.14), `DOTNET_CLI_TELEMETRY_OPTOUT=1`. Mỗi lần đều xoá hết
`bin`, `obj`, `out` trong worktree trước khi build.

| Lệnh | Trước khi sửa (`65c1e0b`) | Sau lần sửa cuối |
| --- | --- | --- |
| `dotnet build src/ClaudeREVIT.Addin -c Release -p:RevitVersion=2024` (net48) | đạt, 0 cảnh báo | đạt, 0 cảnh báo |
| `… -p:RevitVersion=2025` (net8.0-windows) | đạt, 0 cảnh báo | đạt, 0 cảnh báo |
| `… -p:RevitVersion=2026` (net8.0-windows) | đạt, 0 cảnh báo | đạt, 0 cảnh báo |
| `… -p:RevitVersion=2027` (net10.0-windows) | đạt, 0 cảnh báo | đạt, 0 cảnh báo |
| `dotnet test tests/ClaudeREVIT.Tests -c Release` (net10.0) | **15/15 đạt** | **24/24 đạt** |
| `dotnet build tests/ClaudeREVIT.Tests -c Release -p:AllTestFrameworks=true` (net48, net8.0, net10.0) | biên dịch đạt, 0 cảnh báo | biên dịch đạt, 0 cảnh báo |
| `dotnet build tests/ClaudeREVIT.LoopbackProbe -c Release -p:AllTestFrameworks=true` | biên dịch đạt, 0 cảnh báo | biên dịch đạt, 0 cảnh báo |
| `dotnet run --project tests/ClaudeREVIT.LoopbackProbe -c Release -f net10.0` | — | TcpListener OK; HttpListener 127.0.0.1 OK; localhost LOI (giống `gd0.md`, lý do riêng của macOS) |

- `out/` sau build: 47 file; mỗi đời có `ClaudeREVIT.addin` + `ClaudeREVIT/` với 5 dll của dự án, `.pdb`, và
  `ClaudeREVIT.Addin.deps.json` (bản .NET 8/10, chỉ liệt kê dll của dự án). Không có `RevitAPI*.dll`, `AdWindows.dll`,
  `UIFramework*.dll` hay file nào của Autodesk. Gói `Nice3point.Revit.Api.*` trong bộ nhớ đệm NuGet chỉ có thư mục `ref/`.
- Đã kiểm trong dll: thuộc tính `ClaudeREVIT.RevitVersion` đúng từng đời (2024…2027); phiên bản có mã commit
  (`0.0.1+<commit>`), khớp dòng "Phiên bản add-in" trong checklist.
- Test mới đã thử "làm hỏng có chủ ý": chép bản script cũ vào và thêm một file có email giả thì 2 test trượt đúng như
  mong đợi; trả lại thì đạt.
- Bộ ghi `trx;LogFilePrefix=ClaudeREVIT.Tests` (dùng trong `build.ps1` sau khi sửa) đã chạy thử trên Mac: ra file
  `ClaudeREVIT.Tests_net10.0_<thời gian>.trx`.

## Lỗi tìm thấy

Tìm 9, sửa 7 (lỗi 6 và 7 sửa xong phần trong phạm vi bước test; phần trong `CLAUDE.md` chuyển luồng chính).

| # | Mô tả | Mức | Trạng thái | Bằng chứng / cách sửa |
| --- | --- | --- | --- | --- |
| 1 | `run-as-standard-user.ps1` không chặn chạy ngoài CI. Chạy nhầm trên máy có sẵn tài khoản tên `crprobe`: `net user /add` hỏng nhưng khối `finally` vẫn **xoá tài khoản có sẵn đó**; script cũng xoá thẳng thư mục `C:\crprobe` nếu đã có. | Nặng | Đã sửa | Bản cũ dòng 48–49, 65–69, 112–113. Nay chỉ chạy khi `GITHUB_ACTIONS=true`, `RUNNER_ENVIRONMENT=github-hosted`, có cờ `-CreateTemporaryUser` và có quyền admin (theo tài liệu biến môi trường của GitHub Actions); ngoài ra từ chối, mã thoát 2, không tạo gì. Tên tài khoản, tác vụ lịch, thư mục đều ngẫu nhiên; chỉ xoá thứ chính nó tạo (`$userCreated`, `$taskCreated`). CI truyền thêm `-CreateTemporaryUser`. Test `StandardUserProbe_OnlyRunsWhenAskedOnGitHubHostedRunner`. |
| 2 | Đường lui bằng tác vụ lịch: lỗi xảy ra sau `schtasks /Create` thì tác vụ (có lưu mật khẩu tài khoản tạm) không bị xoá. | Vừa | Đã sửa | Bản cũ dòng 100–105 nằm ngoài `finally`. Nay xoá tác vụ trong `finally`; kiểm cả mã thoát của `schtasks /Run`. |
| 3 | Mật khẩu tài khoản tạm không được che trong log CI. Không tìm thấy chỗ nào in nó ra, nhưng lỗi của lệnh ngoài có thể lọt vào log. | Nhẹ | Đã sửa | Thêm `::add-mask::` (lệnh che chữ của GitHub Actions) ngay sau khi sinh mật khẩu; mọi lệnh `net`/`schtasks` chạy qua `Invoke-Quiet`, không in đầu ra. |
| 4 | `& net user … /delete 2>$null` trong `finally` với `$ErrorActionPreference='Stop'`: trên Windows PowerShell 5.1, chữ trên stderr có thể làm script dừng ngay trong `finally`. | Nhẹ | Đã sửa | Hàm `Invoke-Quiet` hạ `ErrorActionPreference` trong lúc gọi lệnh ngoài và trả mã thoát. |
| 5 | Commit đầu `ad5f646` (trước giai đoạn 0, có trên `rvt/quy-tac-lam-viec` và mọi nhánh sau) ghi tác giả bằng một địa chỉ email công việc, không phải email noreply của GitHub. Nội dung file không có email nào khác. | Vừa (quyền riêng tư; repo đang riêng tư) | Chưa sửa | `git log --format=%ae`. Không sửa vì quy tắc cấm viết lại lịch sử nhánh và commit đã có trên remote. Không ghi địa chỉ ra đây. Xem "Việc cần chủ dự án". Thêm test `TextFiles_HaveNoPersonalEmailAddress` chặn email trong nội dung file (không kiểm được metadata commit). |
| 6 | Tài liệu nói CI "bấm chạy tay trên tab Actions" được. Theo tài liệu GitHub, `workflow_dispatch` chỉ chạy khi file workflow nằm trên nhánh mặc định; nhánh mặc định hiện là `rvt/quy-tac-lam-viec`, chưa có `ci.yml`. Checklist còn bảo "nhờ luồng chính chạy lại CI" (luồng chính không có `gh`). | Nhẹ (tài liệu) | Đã sửa trong `README.md`, `gd0.md`, checklist | Checklist nay hướng dẫn bấm **Re-run jobs**. Dòng tương ứng trong `CLAUDE.md` (mục "Build và test") chuyển luồng chính. |
| 7 | Số giai đoạn cũ: bộ cài và ký số nay là giai đoạn 6 (giai đoạn 5 là Skill vẽ), nhưng `gd0.md`, checklist, `docs/tong-quan.md` (cả bảng tiến độ thiếu giai đoạn 7) còn ghi giai đoạn 5. Nguyên nhân: nhánh giai đoạn 0 tách trước khi kế hoạch thêm giai đoạn Skill vẽ. | Nhẹ (tài liệu) | Đã sửa trong các file đó | `CLAUDE.md` dòng 22 ("`installer/` thêm ở giai đoạn 5") và dòng 340 ("Giai đoạn 5 thêm bước gọi `ISCC.exe`") chuyển luồng chính. |
| 8 | Checklist trỏ chủ dự án tới CI của nhánh `rvt/gd0-nen-mong` (bản chưa sửa); không nói bước thăm dò cổng được phép hiện cảnh báo cam; chưa có gợi ý cho lỗi chép lệch thư mục. | Nhẹ (tài liệu) | Đã sửa | Trỏ tới `rvt/gd0-test`; thêm hai gợi ý. |
| 9 | Biểu tượng nút ribbon màu cam `#D97757` (màu thương hiệu của Claude). `CLAUDE.md` (mục "Giao diện theo kiểu Revit") cấm màu thương hiệu riêng. | Nhẹ | Để lại cho giai đoạn 1 | `RibbonSetup.cs` dòng 65. Giai đoạn 1 vốn phải làm lại biểu tượng cỡ lớn / nhỏ theo kiểu ribbon của Revit; sửa ở đây thì checklist đang mô tả biểu tượng cũng phải đổi theo, không đáng. |

## Đối chiếu việc và "Điều kiện xong" của giai đoạn 0

| Việc trong kế hoạch | Có thật trong repo | Ghi chú |
| --- | --- | --- |
| Solution `Addin`, `Chat`, `Agent`, `Mcp`, `Tools`, `Tests` | có | Thêm `tests/ClaudeREVIT.LoopbackProbe`; đúng mục "Cấu trúc" của `CLAUDE.md`. |
| Build ba nền; phần không dính Revit build một lần | có | `Agent`, `Mcp`: `netstandard2.0`; `Chat`: ba nền một lần. Test mới kiểm `Agent`/`Mcp` không tham chiếu Revit, WPF hay gói nào; `Tools` không tham chiếu RevitAPIUI/WPF. |
| Gói `Nice3point.Revit.Api.*` chỉ lúc build | có | `ExcludeAssets="runtime"`, `PrivateAssets="all"`, target chặn file Autodesk trong thư mục build; `out/` sạch. |
| CI Windows: build ba nền, test, lưu bản build, không chế độ phát hành | có (chưa ai xem kết quả) | Test mới kiểm `ci.yml` gọi đúng script có thật, không có trigger `release`/`tags`, không dùng `secrets`. |
| Add-in rỗng: `.addin` + nút ribbon | có | Chưa thử trên Revit thật. |
| Hai câu hỏi kỹ thuật, ghi bàn giao | có phép thử; chưa có kết quả Windows | Xem mục dưới. |
| `README.md`, `.gitignore`, `docs/tong-quan.md` | có | Đã sửa chỗ sai (lỗi 6, 7). |

**Điều kiện xong** ("CI xanh trên cả ba nền; chủ dự án chép bản build vào một đời Revit của mỗi nhóm, mở Revit thấy nút,
không báo lỗi"): **chưa đạt được để xác nhận** — cả hai phần đều chờ chủ dự án (xem CI, thử tay). Phần làm được trên Mac
đã đạt.

**Dòng "Sub-thread test kiểm"**: build sạch từ đầu trên CI — chờ CI (trên Mac: đạt); không có file của Autodesk hay bí
mật bị commit — đạt, trừ lỗi 5 (email trong metadata commit cũ); cấu trúc đúng quy tắc — đạt; kết quả hai câu hỏi có
bằng chứng — mới có bằng chứng trên Mac, chờ CI.

## Hai câu hỏi kỹ thuật: phép thử có trả lời được không

**(a) Nghe HTTP trên `127.0.0.1` có cần admin không.** Phép thử đúng hướng: chạy bằng tài khoản admin của máy CI và bằng
một tài khoản thường tạo tạm, mỗi file kết quả ghi `elevatedAdmin=` để biết lần chạy có quyền admin thật không; thử cả
`TcpListener` (cách giai đoạn 3 định dùng) lẫn `HttpListener` hai kiểu tiền tố. Giới hạn cần ghi khi đọc kết quả:

- máy CI là Windows Server, không phải Windows 10/11 của khách; cấu hình http.sys mặc định có thể khác;
- nếu `Start-Process -Credential` không chạy và phải dùng tác vụ lịch, tài khoản tạm có thêm nhóm "Performance Log
  Users" (không phải admin, không liên quan quyền nghe cổng);
- sau khi sửa lỗi 1, script còn dựa vào biến `RUNNER_ENVIRONMENT` của GitHub. Nếu file kết quả ghi "Refused: …" thì
  chặn đã từ chối nhầm trên CI: gửi lại dòng đó để sửa.

`gd0.md` ghi "chờ kết quả CI", không khẳng định quá mức bằng chứng: đúng. Đã thêm vào `gd0.md` hai giới hạn trên.

**(b) WPF build được cho `net48` không.** Trên Mac: đạt (đã build lại sạch, `ClaudeREVIT.Chat` ba nền, 0 cảnh báo).
Trên Windows: `build.ps1` build bản Revit 2024 nên kéo theo `Chat` net48; CI xanh là bằng chứng. `gd0.md` ghi đúng mức.

## Tra cứu hành vi của Revit

- **Đường dẫn tương đối trong thẻ `Assembly` của `.addin`:** trang "Add-in Registration" của Revit API Developer's Guide
  (help.autodesk.com, bản 2024) chỉ ghi "The full path to the add-in assembly file", ví dụ đều là đường dẫn tuyệt đối,
  không nói tới đường dẫn tương đối. Blog The Building Coder của Autodesk (bài "Addin File, Learning Python and IFC.js",
  blog.autodesk.io) nói dùng đường dẫn tương đối trong manifest được, tính từ thư mục chứa file `.addin`; biến như
  `%appdata%` thì không. Kết luận: **chưa kiểm trên Revit thật**; checklist đã có gợi ý nếu Revit báo không tìm thấy dll.
  Đề xuất cho bộ cài (giai đoạn 6): ghi đường dẫn tuyệt đối vào `.addin` lúc cài, cho chắc.
- **Thư mục add-in theo người dùng:** cùng trang Autodesk ghi Revit đọc mọi file `.addin` trong thư mục chung
  `C:\ProgramData\Autodesk\Revit\Addins\<đời>\` và thư mục riêng `C:\Users\<người dùng>\AppData\Roaming\Autodesk\Revit\Addins\<đời>\`
  (tức `%AppData%\Autodesk\Revit\Addins\<đời>\`); trùng tên thì bỏ bản chung. Khớp checklist.
- **Hộp "Unsigned Add-In":** trang trên không nói; tên nút trong checklist lấy theo hiểu biết chung, **chưa kiểm**.
- **Revit 2026 trở lên tách thư viện từng add-in:** chưa kiểm có bật mặc định không và có ảnh hưởng tới việc WPF tìm
  tài nguyên XAML của `ClaudeREVIT.Chat` không. Nếu cửa sổ Giới thiệu hỏng mà hộp thoại dự phòng hiện ra, nghi điểm này.

## Rà script PowerShell và CI (chỉ bằng mắt)

Máy Mac không có PowerShell. Không cài: cách cài thường dùng (gói `.pkg` qua Homebrew cask) cần tải và chạy bộ cài bên
ngoài với quyền admin; thread triển khai đã bị chặn khi thử, tớ không thử lách. Hai script **chưa chạy lần nào**; lần
chạy CI tới là lần đầu.

- `build.ps1`: không thấy lỗi cú pháp, đường dẫn hay tham số. Truyền mảng tham số cho `Invoke-Dotnet` đúng cách;
  `Set-StrictMode` không vướng biến chưa gán; regex file cấm đúng. Chỉ đổi tên file `.trx` có kèm tên nền.
- `run-as-standard-user.ps1`: lỗi 1–4 ở trên, đã sửa. Bước này `continue-on-error`, hỏng không làm đỏ CI.
- `ci.yml`: không thấy bước nào sai. `actions/*@v4` chạy trên Node 20; GitHub đang chuyển sang Node 24, có thể hiện
  cảnh báo — **chưa kiểm**, không đổi để tránh trỏ tới một bản không có.

## Phần chưa kiểm được và vì sao

- **Chưa thử trên Revit thật** (máy Mac). Checklist: `docs/checklist-gd0.md`.
- **CI**: không xem được (chưa đăng nhập `gh` bằng `Tieudao-dot`, không dùng tài khoản khác). Đã đẩy, chờ chủ dự án xem.
- **Hai script PowerShell**: chỉ rà bằng mắt (lý do ở trên).
- **Test net48, net8.0**: chỉ kiểm biên dịch trên Mac; chạy thật trên CI.
- Đường dẫn tương đối trong `.addin`, tên nút hộp "Unsigned Add-In", tách thư viện add-in ở Revit 2026+: chưa kiểm.

## Quyết định tự chọn

Của bước test:

1. Script tài khoản tạm chỉ chạy trên máy CI do GitHub cấp, có cờ rõ ràng và quyền admin; từ chối thì thoát mã 2 (bước CI
   hiện cảnh báo cam, không đỏ). Muốn chạy ở máy khác thì phải sửa script, cố ý.
2. Không sửa `CLAUDE.md` (luồng chính giữ trên `rvt/quy-tac-lam-viec`; sửa ở đây dễ đụng nhau khi gộp): các dòng sai
   chuyển luồng chính.
3. Không viết lại lịch sử để xoá email ở commit `ad5f646` (quy tắc cấm, và commit đã ở trên remote).
4. Để biểu tượng màu cam cho giai đoạn 1 làm lại (lỗi 9).
5. Giữ `actions/*@v4` và giữ đường dẫn tương đối trong `.addin` (xem trên).
6. Đặt tên file `.trx` có tên nền (`LogFilePrefix`) để chủ dự án / thread sau biết file nào của nền nào.

Ý kiến về quyết định tự chọn của thread triển khai (`gd0.md`):

- 1, 2, 4, 5, 6, 9, 10, 11, 13: ổn.
- 3 (`Agent`/`Mcp` build `netstandard2.0`): ổn cho giai đoạn 0, nhưng giai đoạn 2 cần đọc JSON. `System.Text.Json` không
  có sẵn trong netstandard2.0; thêm gói NuGet đó vào add-in dễ đụng bản Revit hay add-in khác đã nạp. Giai đoạn 2 nên
  quyết sớm: tự viết bộ đọc JSON tối giản, hoặc đổi sang build `net48;net8.0;net10.0` (net8/10 có sẵn `System.Text.Json`).
- 7 (ribbon tạm): ổn, trừ màu thương hiệu (lỗi 9).
- 8 (đường dẫn tương đối): ổn cho thử tay; bộ cài nên ghi đường dẫn tuyệt đối (xem trên).
- 12 (`global.json` cho dùng SDK mới hơn, `latestMajor`): chấp nhận được; nếu SDK đời sau đổi hành vi build thì khoá lại.
- 14 (tài khoản Windows tạm): ý tưởng đúng nhưng bản cũ không an toàn (lỗi 1–4), đã sửa.
- 15 (`.sln` để Visual Studio bản cũ mở được): lý do yếu vì dự án cần .NET SDK 10 và nền `net10.0-windows`, theo tớ nhớ
  cần Visual Studio 2026 (chưa kiểm); không hại gì, giữ nguyên.

## Việc cần chủ dự án

1. Mở tab Actions, xem lần chạy CI của nhánh `rvt/gd0-test`, báo lại xanh hay đỏ; tải artifact, gửi nội dung
   `_kiem-tra/loopback/loopback-summary.txt` (câu hỏi a).
2. Thử tay theo `docs/checklist-gd0.md` trên mỗi nhóm Revit có trên máy.
3. (Qua luồng chính) Commit đầu tiên của repo ghi tác giả bằng email công việc, không phải email ẩn danh của GitHub.
   Repo đang riêng tư nên chưa lộ ra ngoài. Trước khi đổi repo sang công khai cần quyết: để nguyên, hay xoá / làm lại
   các nhánh làm việc cũ (khi gộp vào `main` bằng một commit gọn thì `main` không mang commit này).

Việc cho luồng chính: sửa `CLAUDE.md` dòng 22 và 340 (bộ cài là giai đoạn 6) và mục CI "chạy tay" (lỗi 6, 7).

## Ghi chú cho giai đoạn 1

- Làm lại biểu tượng ribbon theo kiểu Revit, bỏ màu cam thương hiệu (lỗi 9); sửa checklist theo.
- Cửa sổ `AboutWindow` đang viết cứng cỡ chữ, phông: chuyển về file theme khi dựng theme.
- Thử cửa sổ WPF trên Revit 2026/2027 (tách thư viện add-in) càng sớm càng tốt.
- Test cấu hình mới ở `tests/ClaudeREVIT.Tests/BuildLayoutTests.cs`: thêm project hay script mới thì cập nhật theo.

## Con số chờ chủ dự án duyệt

Không có. Số kỹ thuật bên trong: tên tài khoản tạm 11 ký tự, mật khẩu 14 ký tự (giới hạn để `net user` không hỏi lại),
mã thoát 2 khi từ chối.

## Thời gian

Không đo được chính xác thời gian và số token. Tốn nhất: hai lần build sạch bốn đời Revit và đọc toàn bộ mã.
