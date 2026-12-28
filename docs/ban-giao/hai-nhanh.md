# Chặng 3: mô hình hai nhánh (26/12/2026)

**Kết luận:** nhánh `rvt/…` ra bản chưa nối máy chủ như trước; bản chính thức chỉ build từ `main`, link web app và khoá công khai lấy
từ GitHub Actions Secrets lúc build. Mã trong repo giữ ba ô trống. **Chưa có nhánh `main`**, chưa chạy trên GitHub thật.

## Đường đi của hai giá trị

1. `ci.yml`, bước "Build bản chính thức" (`if: full == 'true' && github.ref == 'refs/heads/main'`): **chỗ duy nhất** đặt env
   `AICHAT_WEBAPP_URL`, `AICHAT_PUBLIC_KEY` từ Secrets.
2. `build.ps1 -Official`: đọc rồi **xoá ngay khỏi môi trường** (git, dotnet, MSBuild, ISCC không thấy), ghi hai dòng ra file tạm
   ngoài repo, chỉ đưa đường dẫn (`AICHAT_SERVER_CONFIG_FILE`), xoá file sau khi build.
3. `AIchatREVIT.Device.csproj`: nhúng file thành tài nguyên `AIchatREVIT.Device.server-config`. File dấu `server-config.stamp` là đầu
   vào của bước biên dịch nên obj cũ không giữ giá trị cũ.
4. `DeviceServerConfig.Default` đọc tài nguyên; không có thì ba ô trống.
5. `build/check-server-config.ps1` (tiến trình riêng) nạp DLL đã build của từng đời: phải "đã nối", đúng hai giá trị của lần build;
   chỉ in dấu vân tay khoá.

Giá trị không đi qua dòng lệnh, thuộc tính MSBuild, log hay binlog.

## Khi nào build dừng

| Trường hợp | Kết quả |
| --- | --- |
| `-Official` thiếu một trong hai, giá trị nhiều dòng, sai dạng link, sai khoá, khoá thử | dừng; xoá `out/` để CI không tải DLL mang giá trị đó lên |
| `-Official` ngoài CI của `refs/heads/main`, hay kèm `-TrialInstaller` / `-TestOnly` | dừng |
| Không `-Official` mà một trong hai biến (hay `AICHAT_SERVER_CONFIG_FILE`) đã đặt | dừng |
| Không `-Official` mà DLL trong `out/` có tài nguyên nhúng (obj, out cũ) | dừng |
| `-TrialInstaller` trên `main` | dừng |

## CI

- Tự chạy thêm khi đẩy `main`; `ci-scope.ps1`: `main` (đúng chữ hoa thường) luôn chạy đủ; nhóm concurrency riêng nên không bị huỷ.
- Trên `main`: bỏ bước thử cài bản thử, không lưu artifact `SetupThu`; bước thử ký đóng gói lại bằng `-Official -PackageOnly`.
- Nhánh `rvt/…`: không bước nào bị bỏ hay đổi.
- `paths-ignore` vẫn áp cho `main`: lần đẩy chỉ sửa tài liệu không chạy CI. Tạo `main` trỏ vào commit đã có sẵn cũng có thể không
  chạy (đã gặp ngày 22/12): lần phát hành nên là một commit mới.

## Secrets đặt ở đâu

`Tieudao-dot/ClaudeREVIT`: mã gốc và nơi sẽ có `main`; các lần CI 25–26/12 (gồm lần chạy đủ của bản 26.12.9, `51732503519`) đều ở
repo này (đọc bằng `gh api`). `truongbk/AIchatREVIT-build` chỉ để build khi repo gốc bị chặn; nếu sau này dựng `main` ở đó thì phải
đặt Secrets ở đó. Hướng dẫn từng bước: `docs/quan-ly-thiet-bi/huong-dan-chu-du-an.md` mục 8.

## Bộ cài

Không đổi `.iss`. Bản chính thức là bộ cài đầy đủ đang có (trang "Tôi đồng ý", báo đã gỡ); khác ở chỗ add-in bên trong đã nối máy
chủ. Không thấy chỗ nào phải đổi hành vi khách thấy.

## Test đã đổi

Không bài nào bị tắt hay bỏ. Bài mới: `tests/AIchatREVIT.Tests/HaiNhanhTests.cs`.

| Bài | Cũ → mới |
| --- | --- |
| `LvHtTestTests.TheWorkflowGlobs_…` | đúng ba mẫu nhánh, `main` không chạy → đúng bốn mẫu, `main` chạy; `Main`, `main2`, `rvt/main`, `ban-thu` không |
| `InstallerTests.Ci_SignsOnlyWithTheRepoSecret_…` | 3 dòng `secrets.` → 6 dòng (thêm hai Secrets và mật khẩu ký của bước chính thức) |
| `BuildLayoutTests.CiWorkflow_CallsExistingScripts_…` | secret được phép đọc: 2 tên ký số → 4 tên (thêm hai Secrets) |
| `CiScopeTests.BuildSteps_…` | bước build đủ: `full` → `full && ref != main`; thêm bước chính thức; 5 → 6 lời gọi `build.ps1` |
| `CiScopeTests.NoStepIsRemoved_…`, `EachHeavyStep_…` | thêm bước chính thức vào danh sách |
| `CiScopeTests.EveryStepCondition_…` | thêm bước chính thức; thêm `ref != main` cho bước build đủ, thử cài bản thử, lưu / tải / lưu lại bản thử |
| `CiScopeTests.FullNames_…` | job `publish` chỉ bước dọn có điều kiện → thêm đúng hai bước bản thử với đúng điều kiện `ref != main` |
| `CiScopeTests.NewerPush_…`, `Triggers_…` | chuỗi concurrency thêm `main`; đòi mẫu `main` |
| `DeviceOwnerSetupTests.FillingTheSettings…` → `SettingTheSecretsAsTheGuideSays_…` | điền vào hai hằng trong mã ra "đã nối" → hai dòng như build nhúng ra "đã nối"; hướng dẫn phải nêu tên Secrets, repo, và **không** còn bảo sửa mã |

## Giới hạn, chưa kiểm được

- Chưa chạy `ci.yml` trên GitHub cho `main`; chưa thử việc GitHub che Secrets trong log; chưa thử bản chính thức trên Revit thật.
- Chưa chạy trên Windows PowerShell 5.1 (CI dùng `pwsh`); bộ cài (ISCC) không chạy được trên Linux.
- Secrets cấp repo: ai đẩy được lên repo đều viết được workflow đọc chúng. Chặt hơn: đặt trong GitHub Environment chỉ cho `main`
  (cần thêm `environment:` cho job build). Chưa làm, chờ chủ dự án.
- Repo công khai: artifact CI người đăng nhập GitHub tải được (theo hiểu biết, chưa kiểm).
- `main` chưa bảo vệ nhánh; nút "Run workflow" có thể không hiện vì nhánh mặc định không có `ci.yml` (chưa kiểm).
- `CLAUDE.md` còn câu cũ "link web app và khoá công khai chỉ ở `DeviceServerSettings.cs` … đổi thì build lại": luồng chính sửa.

## Sau bước test độc lập

- Đã đưa commit test (`65617ce`, `0d9c043`, xem `hai-nhanh-test.md`) vào `rvt/hai-nhanh` và gộp `rvt/quy-tac-lam-viec`.
- `CLAUDE.md`, mục "Build và test", đoạn quản lý thiết bị phần B, C: sửa tay một câu cũ (link và khoá "chỉ ở
  `DeviceServerSettings.cs`, đổi thì build lại") cho khớp mô hình hai nhánh, theo lời dặn của luồng chính. Chỉ sửa đúng câu đó.

## Tên artifact của bản chính thức (26/12/2026, luồng chính tự chọn)

Để không đưa nhầm bản chưa nối cho khách: trên `main`, job `publish` lưu `AIchatREVIT-ChinhThuc-<commit>` (file cài) và
`AIchatREVIT-addin-ChinhThuc-<commit>`. Nhánh `rvt/…` giữ `AIchatREVIT-Setup-<commit>` và `AIchatREVIT-addin-<commit>`.
Tên file `.exe` bên trong không đổi. Artifact `-chua-qua-test` giữ nguyên tên (không phải file để giao).

Test đã sửa: `InstallerTests.cs`, hai dòng canh tên artifact file cài trong `ci.yml` (đổi sang tên có điều kiện theo
nhánh); `CiScopeTests.FullNames_AppearOnlyAfterEveryOtherJobOfTheRunIsGreen`, tên đầy đủ mong đợi của file cài và bản
build (vẫn đòi mỗi tên đúng một lần, chỉ ở job `publish`); thêm `HaiNhanhTests.OfficialArtifacts_OnMain_HaveTheirOwnNames`. Không bài nào bị tắt hay nới.


## Lần chạy đủ (26/12/2026)

Run `51972274707` @ `29b8677`, lần 1, 5 job xanh. net48 6419 + 3, net8.0 6421 + 3, net10.0 6422 + 3, test Node 183/183; phủ cả phần
khoá "Thư mục dự án" (chặng 2). Đây là lần chạy của nhánh `rvt/…`, nên đường riêng của `main` chưa chạy. Chưa chạy trên Revit
thật và Google thật.
