# Bàn giao: rút ngắn CI (23/12/2026)

## Kết luận

Lần đẩy thường giờ chỉ chạy test Node, build Revit 2024 và test trên net48. Lần chạy đủ (bốn đời Revit, ba nền, bộ cài, thử
cài, PDF, ảnh giao diện, thử ký) chạy trên nhánh gộp, khi gọi tay với `full`, và khi lần đẩy đổi `.github/**`, `build.ps1`
hay `build/**`. **Bắt buộc một lần chạy đủ xanh trước khi giao
bản.** Chưa có lần chạy CI thật nào của nhánh này: thời gian tiết kiệm được và đường net48 chưa được kiểm trên máy Windows.

Nhánh `rvt/ci-rut-ngan`, tách từ `8c7d63b`, đã gộp `rvt/on-dinh-3-test` (`ea83eed`) và `rvt/quy-tac-lam-viec`.

## Mỗi lần chạy làm gì

| Việc | Lần đẩy thường | Đẩy thường, có đổi `installer/**` | Lần chạy đủ |
| --- | --- | --- | --- |
| Test Node của máy chủ | có | có | có |
| Build add-in | Revit 2024 | 2024 đến 2027 | 2024 đến 2027 |
| Test .NET | net48, trừ `HistoryRandomTests` | net48, trừ `HistoryRandomTests` | net48, net8.0, net10.0, tất cả |
| Đóng gói bộ cài, thử cài, thử mở cổng | không | có (không ký) | có |
| PDF, ảnh giao diện, thử ký, ký số | không | không | có |

Chỉ sửa `server/apps-script/**` thì chỉ chạy test Node; chỉ sửa `docs/**`, `*.md` thì CI không chạy (như trước). Huỷ lần
chạy cũ và bộ nhớ đệm NuGet giữ nguyên.

## Cách gọi lần chạy đủ

Tự chạy đủ khi lần đẩy đổi `.github/**`, `build.ps1` hay `build/**` (so với lần đẩy trước của cùng nhánh). Muốn gọi:

1. **Đẩy một nhánh có `-gop` trong tên** (vd `git push origin HEAD:rvt/ban-giao-gop-test`). Đây là cách chắc chắn dùng được.
   Nên đẩy khi nhánh có ít nhất một commit đổi file không phải tài liệu, vì lần đẩy chỉ sửa tài liệu bị bỏ qua.
2. **Actions > CI > Run workflow > tick `full`:** theo tài liệu GitHub, nút này chỉ dùng được khi `ci.yml` nằm trên nhánh mặc
   định; nhánh mặc định hiện chưa có file đó nên có thể chưa dùng được.

## Test chạy hai lượt

`build.ps1` chạy lượt `main` (`Category!=Flaky`, lần đẩy thường thêm điều kiện bỏ `HistoryRandomTests`) rồi lượt `flaky`
(`Category=Flaky`). Lượt `flaky` chạy cả khi lượt đầu đỏ; lượt nào đỏ thì CI đỏ. Kết quả ở `out/_kiem-tra/test/main` và
`.../flaky`, mỗi lượt đều có bộ phát hiện treo. `build/check-test-results.ps1` làm đỏ lượt không chạy bài nào trên một nền
đang chờ (vì `dotnet test --filter` không khớp bài nào vẫn thoát 0).

Ba bài `Category=Flaky` (thêm bài phải hỏi chủ dự án, `CiScopeTests.FlakyGroup_IsExactlyTheThreeTestsTheOwnerApproved` canh):
`RealProcessTests.Stop_KillsWholeProcessTree`,
`ClaudeCodeBackendTests.ToolSteps_AFailedResultIsMarkedFailed_AndNonAddinToolsAreNotSteps`,
`PreviewViewModelTests.RealGate_HostileIntents_CardStaysOneShortLinePerStep`.

## Test đã sửa

- Test canh CI theo quy tắc mới: `CiScopeTests`, `LvHtTestTests.TheWorkflowGlobs_…` (thêm mẫu nhánh `rvt/**-gop*`).
- Thêm ba dòng `[Trait]`.
- Cùng nhánh, commit riêng theo việc được giao thêm: nhóm `PoolGuard/` (cherry-pick từ `lam/pool`), nới chốt chờ của
  `PreviewViewModelTests`, `GuardUiThread.Post` bỏ qua sau khi đóng, sửa bài lời chào đua luồng
  (`GreetingAndExpiryTests`). `TestThreadPool.cs` giống từng byte bản `8c7d63b`. Mã add-in không đổi.

## Quyết định tự chọn

- `installer/**` đổi vẫn tự bật thử cài (build bốn đời, đóng gói; test vẫn net48; không ký).
- Đổi `.github/**`, `build.ps1` hay `build/**` (chính máy CI và cách build) thì tự bật **lần chạy đủ** (luồng chính quyết
  23/12).
- Trước đây còn các đường dẫn khác tự bật bước nặng (`global.json`, `Directory.Build.props`,
  `tests/AIchatREVIT.InstallerTest/**`, `LoopbackProbe`, skill mẫu, giao diện khung chat, PDF). Giờ không còn; lỗi ở đó chỉ
  lộ ở lần chạy đủ.
- Lần đẩy đầu của một nhánh mới (hay đẩy ép) không biết file nào đổi: chạy mức thường, log có cảnh báo là thay đổi trong
  `installer/` không được dò ra; đổi `.github/**`, `build.ps1`, `build/**` ở lần đẩy đầu cũng không tự bật lần đủ (đã được
  chấp nhận). Trước đây trường hợp này chạy hết; giữ vậy thì hầu như nhánh `-test` mới nào cũng chạy đủ.
- Thử ký và chứng thư ký số chỉ ở lần chạy đủ.
- Thêm mẫu nhánh tự chạy `rvt/**-gop*`, vì trước đó nhánh gộp không kết thúc bằng `-test` và không phải `lv1-gop` thì CI
  không chạy.
- Gộp `rvt/on-dinh-3-test` vào nhánh này.
- `HistoryRandomTests` chuyển sang lần chạy đủ. Đếm được **7** bài (chủ dự án được báo là 8).

## Chưa kiểm được

- Chưa chạy trên Windows / GitHub Actions: `ci.yml`, `dotnet test -f net48`, thời gian mỗi mức.
- Nhóm `PoolGuard` trên net48 chỉ kiểm biên dịch (chúng hạ trần thread pool của tiến trình test, `SetMaxThreads` trên
  .NET Framework cần CI xác nhận).

## Đề xuất thay đoạn CI trong CLAUDE.md

Thay đoạn "- CI: `.github/workflows/ci.yml`, …" ở mục "Build và test" bằng:

> - CI: `.github/workflows/ci.yml` (rút ngắn 23/12/2026, `docs/ban-giao/ci-rut-ngan.md`), tự chạy khi đẩy nhánh `rvt/**-test`
>   và nhánh gộp (`rvt/**-gop*`), bỏ qua lần đẩy chỉ sửa `docs/**`, `*.md`. **Lần đẩy thường:** test Node, build Revit 2024,
>   test net48 (trừ `HistoryRandomTests`); `installer/**` đổi thì thêm build bốn đời, đóng gói, thử cài. **Lần chạy đủ** (nhánh
>   gộp, `workflow_dispatch` với `full`, hoặc đổi `.github/**`, `build.ps1`, `build/**`; lần đẩy đầu của nhánh mới vẫn mức thường): bốn đời, ba nền, toàn bộ test, bộ cài, thử cài, PDF, ảnh giao diện, thử ký. Bắt
>   buộc một lần chạy đủ xanh trước khi giao bản. Test `Category=Flaky` (đúng ba bài, thêm phải hỏi chủ dự án) chạy lượt
>   riêng, vẫn làm đỏ CI; lượt test không chạy bài nào là lỗi. Nút chạy tay chỉ dùng được khi `ci.yml` nằm trên nhánh mặc định.
>   Không có chế độ phát hành. Kết quả do chủ dự án xem trên trang Actions và báo lại.
