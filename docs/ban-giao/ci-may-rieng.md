# Bàn giao: CI chạy trên máy Windows riêng (14/12/2026)

Nhánh `rvt/ci-may-rieng`, tách từ `ff1cc5a`, đã gộp `origin/rvt/quy-tac-lam-viec`. Lý do: Actions của `Tieudao-dot` bị chặn vì
lỗi thanh toán; build chạy ở repo riêng tư `truongbk/AIchatREVIT-build` trên runner tự dựng. Hướng dẫn cho chủ dự án:
`docs/huong-dan-may-ci-rieng.md`. Chưa chạy trên máy Windows thật (chỉ kiểm cú pháp YAML và test tĩnh trên Linux).

## Đã đổi gì

- `.github/workflows/ci.yml`: `runs-on: ${{ vars.CI_RUNNER || 'windows-latest' }}` (cú pháp hợp lệ: bảng "Context availability"
  của tài liệu GitHub cho `jobs.<job_id>.runs-on` dùng `vars`). Trigger giữ nguyên, không thêm `pull_request`. Hạn 40 lên 60 phút.
- `tests/AIchatREVIT.InstallerTest/test-installer.ps1` và `tests/AIchatREVIT.LoopbackProbe/run-as-standard-user.ps1`: thêm cổng
  cho máy riêng (bảng dưới).
- Test mới `tests/AIchatREVIT.Tests/CiSelfHostedTests.cs` (khoá `runs-on`, điều kiện từng bước, cổng của hai script, có
  hướng dẫn). Test cũ không phải sửa. `dotnet test tests/AIchatREVIT.Tests -c Release` net10.0 trên Linux: 4029/4029.
- `README.md` thêm hai dòng trỏ tới hướng dẫn. Không sửa `src/`.

## Từng bước CI trên máy riêng

| Bước | Máy GitHub | Máy riêng |
| --- | --- | --- |
| Lấy mã | như cũ | như cũ; `actions/checkout` tự `git clean -ffdx` |
| Kiểm công cụ có sẵn (mới) | bỏ qua | dừng sớm, nêu thiếu gì: .NET SDK 10, runtime 8, Node 22, Inno Setup 6, Git |
| setup-dotnet, setup-node, cache NuGet | chạy | bỏ qua (không cài gì thay chủ máy; NuGet giữ trong `~/.nuget/packages` của tài khoản runner) |
| Test máy chủ Apps Script (Node) | chạy | chạy (cần `pwsh`, Node 22) |
| Kiểm Inno Setup | `choco install` nếu thiếu | không `choco`; thiếu thì báo lỗi |
| Chuẩn bị / xoá chứng thư ký số | chỉ khi có secret | như cũ (file ở `RUNNER_TEMP`, xoá cuối bước build) |
| Build bốn đời, test, đóng gói | chạy | chạy |
| **Thử mở cổng bằng tài khoản thường** (tạo user Windows tạm) | chạy | **bỏ qua** trừ khi `CI_ALLOW_INSTALL_TESTS=true` |
| **Thử cài / gỡ bộ cài** (chạm thư mục Revit, `Program Files`, tạo user tạm) | chạy | **bỏ qua** như trên |
| **Thử cài bản thử** | chạy | **bỏ qua** như trên |
| Ghi chú bỏ qua (mới) | không chạy | in `::warning` "Installer test SKIPPED", không phải "đạt" |
| Upload artifact, PDF, ảnh giao diện | chạy | chạy |
| Thử ký bằng chứng thư tự ký | chạy | chạy (chứng thư tạm trong kho `CurrentUser` của tài khoản runner, xoá trong `finally`) |
| Dọn thư mục làm việc (mới) | không chạy | `git clean -ffdx` cuối lần chạy, kể cả khi lỗi |

Hai script nguy hiểm đã tự chặn trước đây khi không phải máy GitHub; nay cho phép máy riêng chỉ khi đủ: `GITHUB_ACTIONS=true`,
`RUNNER_ENVIRONMENT=self-hosted`, biến máy `AICHAT_CI_DISPOSABLE_MACHINE=yes`, quyền admin, cờ của script, và **không có Revit thật**
(`Program Files\Autodesk\Revit*`). Biến repo `CI_ALLOW_INSTALL_TESTS=true` là lớp cổng thứ hai ở workflow.

## Quyết định tự chọn

1. Chọn máy bằng biến repo `CI_RUNNER`, nhãn đề xuất `aichat-ci`; bỏ biến thì về `windows-latest`. Đổi lại không cần sửa mã.
2. Bước thử cài thật mặc định **bỏ qua** trên máy riêng, kèm cảnh báo trong log; bật lại bằng hai biến (repo và máy) trên máy sạch.
   Lý do: bước cần quyền admin, ghi vào `Program Files`, tạo và xoá tài khoản Windows, và giả định "máy không có Revit".
   Không tắt test; chỉ đổi nơi chạy. Mặc định chưa bảo đảm bước này được kiểm trên máy riêng: ai muốn kiểm phải dùng máy sạch
   hoặc đợi máy GitHub chạy lại.
3. Runner chạy bằng tài khoản Windows riêng `aichat-ci`, không phải admin (hướng dẫn mục 2); đăng ký ở cấp repo.
4. CI không tự cài .NET, Node, Inno Setup trên máy riêng; kiểm và báo thiếu. Yêu cầu: .NET SDK 10 và runtime 8, Node 22,
   Inno Setup 6, Git, PowerShell 7 (`pwsh`).
5. Gói NuGet dùng thư mục của tài khoản runner thay cho `actions/cache`.
6. Hướng dẫn trích dòng lệnh `config.cmd` từ trang "New self-hosted runner" của GitHub thay vì ghi cứng số phiên bản.
7. Không truy cập được `docs.github.com` từ máy làm việc: đọc bản nguồn tài liệu ở `raw.githubusercontent.com/github/docs`
   (14/12/2026). Chi tiết dòng `config.cmd` (nhãn, tài khoản dịch vụ) trong hướng dẫn viết theo câu hỏi tương tác của runner
   và chưa đối chiếu với màn hình thật: chủ dự án đọc câu hỏi trên màn hình khi chạy.

## Chưa kiểm

- Chưa chạy trên máy Windows thật, chưa có runner thật; chưa thử cú pháp bằng `actionlint` (chỉ `yaml.safe_load`).
- Chưa kiểm dịch vụ chạy bằng tài khoản thường có đủ quyền cho build bốn đời, test net48 (junction `mklink /J`), chụp ảnh WPF và
  in PDF (dịch vụ Windows không có màn hình; ảnh WPF và "Microsoft Print to PDF" có thể lỗi ở phiên không tương tác. Hai
  bước này vốn `continue-on-error`, nên chỉ làm mất ảnh / PDF, không đỏ CI).
