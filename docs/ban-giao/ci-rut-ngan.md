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

Chỉ sửa `server/apps-script/**` thì chỉ chạy test Node; chỉ sửa `docs/**`, `*.md` thì CI không chạy (như trước). Bộ nhớ đệm
NuGet giữ nguyên.

## Tên file tải về

Lần chạy không đủ thêm hậu tố `-chi-2024-chua-du` vào tên artifact `AIchatREVIT-Setup-…`, `-SetupThu-…`, `-addin-…` và vào
từng file `.exe` (chỉ có khi đổi `installer/**`), đồng thời bỏ `latest.json`.

Lần chạy đủ lưu hai lượt (từ 24/12): job `build` lưu dưới hậu tố `-chua-qua-test` (tên artifact, file `.exe`, và
`latest-chua-qua-test.json`); job `publish` chỉ chạy khi job `build` và mọi job `test` xanh, lưu lại dưới tên không hậu tố.
**Bản không có hậu tố nghĩa là mọi test của lần chạy đó đã xanh. Thread Lưu trữ bộ cài chỉ lấy artifact tên đầy đủ (không
hậu tố), từ lần chạy xanh.**

## Lần nào bị lần đẩy sau huỷ

- Lần thường: lần đẩy mới cùng nhánh huỷ lần cũ.
- Lần đủ của nhánh `-gop` hoặc chạy tay với `full`: mỗi lần một nhóm riêng, không bị huỷ.
- **Lần đủ tự bật vì đổi `.github/**`, `build.ps1`, `build/**` ở nhánh khác: VẪN bị lần đẩy sau huỷ**, và lần đẩy sau chỉ so
  với lần ngay trước nên không tự chạy đủ lại. GitHub tính nhóm `concurrency` trước khi CI biết file nào đổi. Cách xử lý: bước
  chọn phạm vi in cảnh báo; đợi lần đó xong rồi mới đẩy tiếp, hoặc đẩy nhánh `-gop`. Bản giao luôn cần một lần chạy đủ xanh.
  Muốn bịt hẳn thì phải tách CI thành hai job (tốn thêm một lượt máy), chưa làm.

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
- Test canh được bịt thêm: chạy thật đoạn test của `build.ps1` với `dotnet` giả; khoá điều kiện từng bước; `continue-on-error`
  chỉ ở ba bước (thử mở cổng, PDF, ảnh).
- Cùng nhánh, commit riêng theo việc được giao thêm: nhóm `PoolGuard/` (cherry-pick từ `lam/pool`), nới chốt chờ của
  `PreviewViewModelTests`, `GuardUiThread.Post` bỏ qua sau khi đóng, sửa bài lời chào đua luồng
  (`GreetingAndExpiryTests`). `TestThreadPool.cs` giống từng byte bản `8c7d63b`. Mã add-in không đổi.

## Quyết định tự chọn

- Hậu tố bản chưa đủ là `-chi-2024-chua-du`, kể cả khi lần đó build bốn đời để thử cài (test vẫn chỉ net48). Áp cho cả
  artifact `addin` (chứa cả `out/`).
- Lần đủ suy được từ nhánh / ô `full` không bị huỷ (luồng chính chốt); hai lần đủ cùng nhánh có thể chạy song song, máy riêng
  một runner thì xếp hàng.
- Lần đủ do đổi đường ống vẫn huỷ được: chấp nhận, kèm cảnh báo (xem trên).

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

Xem cuối file (mục 24/12), thay cho bản đề xuất ngày 23/12.

## Thêm sau bản 26.12.6: chẩn đoán lượt chat quá hạn và artifact .trx

Chỉ đổi test và CI, không đổi `src/`, không nới hạn chờ nào.

- **Lượt chat nghiệm thu quá 90 giây** (`NghiemThuRig.RunTurnAsync`): câu lỗi giờ kèm khối "Chẩn đoán": khung chat, tin
  trong khung chat, kịch bản và tiến trình Claude giả (còn sống không, đoạn cuối stdin / stdout / stderr), yêu cầu MCP (cái
  nào chưa trả lời), hàng đợi luồng chính giả, Transaction của Revit giả, nhật ký lệnh, cổng xác nhận, ThreadPool
  (`PendingWorkItemCount` không có trên net48, ghi rõ). Gom trên luồng riêng, tối đa 5 giây, mục lỗi hay đứng không che lỗi
  gốc (`TurnDiagnostics.cs`, `TurnDiagnosticsTests`). Đã ép treo trong bản sao tạm (Claude giả không trả lời; hàng đợi
  không được chạy; luồng chính giả kẹt) và đọc câu lỗi. Chỉ thử trên net10.0 (Linux).
- **Artifact `AIchatREVIT-trx-<commit>-lan<lần chạy>`**: các file `.trx` của hai lượt, lưu ở mọi lần chạy có test, kể cả đỏ
  (giữ 14 ngày). Trong đó có: tên bài (kèm tham số Theory), giờ bắt đầu / kết thúc, thời gian, kết quả, tên máy và đường
  dẫn trên máy chạy, chữ bài test in ra, câu lỗi và stack trace. Đã đọc một file `.trx` của cả bộ net10.0: không có danh
  sách biến môi trường; chuỗi giống token / khoá trong đó là dữ liệu giả làm tham số test. GitHub **không** che secret
  trong artifact (chỉ che trong log), nên test không được in biến môi trường (lần đủ có mật khẩu ký số trong môi trường
  của bước build). Các file này trước đó đã nằm trong artifact `addin` (chứa cả `out/`).

## Các lần đỏ ngày 23/12/2026

"Đã chứng minh" là tái hiện được hoặc cố ý; "suy đoán" là chưa tái hiện ở đúng lần đó. Dấu "?" ở cột nền là chưa chắc.

| Lần chạy | Bài | Nền | Thời gian bài | Nguyên nhân | Mức chắc |
| --- | --- | --- | --- | --- | --- |
| 51225759145 | `PinWindows` ShortNames | net48? | 30 ms | Lỗi thật với tên 8.3, đã sửa ở `aa8653d` | suy đoán |
| 51230049063 | `PreviewViewModel` HostileIntents | chưa rõ | chưa rõ | Máy chậm | suy đoán |
| 51232504340 | `McpServer` Stop_ClosesThePort | net48? | 31 ms | Lỗi thật: tiến trình con kế thừa cổng, đã sửa ở `06df061` | lỗi thật; áp cho lần chạy này là suy đoán |
| 51239148265 | `McpPortInheritance` (2 bài) | net48 | — | Đỏ cố ý | đã chứng minh |
| 51247735955 | `ApprovalBroker` TheTurnNeverComes | — | 30 giây | Test tự đua luồng | đã chứng minh (tái hiện) |
| 51255137888 | M4 RoomSeparation_200Lines | — | 26–30 giây | Máy chậm; đã nới hạn riêng cho bài này | suy đoán |
| 51261354659 | M4 RoomSeparation_200Lines | — | 26–30 giây | Như trên | suy đoán |
| 51276147924 | SkillVe | net8.0 | 124 giây | Nghi máy đứng | chưa chứng minh |

Lúc viết bảng này chưa chạy ba nền lần lượt; việc đó làm sau (mục dưới), rồi ngày 24/12 đổi tiếp thành mỗi nền một máy.

## 23/12: lần đủ chạy từng nền một

Nhánh `rvt/ci-tung-nen`, tách từ `14c2dc4`.

**Lý do.** Lần đủ gọi một lệnh `dotnet test` cho cả net48, net8.0, net10.0, ba nền chạy cùng lúc trên một máy. Lần chạy
`51288214890`: bài không liên quan mất 30–82 giây, Claude Code giả không kịp khởi động trong `StartupTimeout` 60 giây nên
`Nc10Tests.XemTruoc_Ve4TuongBao_RoiLamThat` đỏ. Phần test của lần đỏ đó mất khoảng 13 phút.

**Quyết định của luồng chính.** Sửa một chỗ trong `build.ps1`, không đổi `ci.yml`: mỗi nền một lệnh `dotnet test -f`, lần
lượt theo `$expected` (net48, net8.0, net10.0; máy không phải Windows chỉ net10.0), cả khi không truyền `-TestFrameworks`, nên
người chạy `./build.ps1` bằng tay cũng chạy như vậy. Nền trước đỏ thì các nền sau và lượt `flaky` vẫn chạy, cuối cùng vẫn đỏ;
hàng rào "mỗi lượt đủ ba nền" giữ nguyên; file `.trx` có tên nền nên không đè nhau. Không đổi hạn chờ, bài test cũ hay
`timeout-minutes` (60). Lần đẩy thường giữ nguyên. `dotnet test` gọi thẳng (không qua `build.ps1`) vẫn chạy ba nền cùng lúc.

**Canh.** `CiScopeTests.BuildScript_NeverTestsAllFrameworksInOneCall_AndRunsNet48First` và
`…BuildScript_FullRun_RunsEveryFrameworkInOrder_EvenAfterARedOne` (chạy thật `build.ps1` với `dotnet` giả).

**Giới hạn.** Chạy lần lượt an toàn nhưng **CHƯA chứng minh hết kẹt máy**. Ước thêm khoảng 1–4 phút cho lần đủ.

**Số phút đo được (run 51294530112 @ `1122204`, 23/12/2026, xanh):** bước build + test + đóng gói: 20 phút 41 giây; riêng test
ba nền (hai lượt): 19 phút 22 giây (net48 7 phút 33, net8.0 5 phút 53, net10.0 5 phút 27, lượt chập chờn dưới nửa phút);
cả job: 25 phút. Dài hơn lần ba nền cùng lúc khoảng 6 phút, hơn ước tính. Bài `Nc10Tests.XemTruoc_Ve4TuongBao_RoiLamThat` từ
76 giây còn dưới 1 giây, bài SkillVe từ 124 giây còn khoảng 1 giây: khớp với giả thuyết kẹt máy, mới đo một lần.

## 24/12: lần đủ chạy mỗi nền .NET trên một máy riêng

Chủ dự án chốt 24/12/2026 (bấm nút): "Tách ba máy CI" và "Giữ cả hai". Nhánh `rvt/ci-ba-may`, tách từ `415b03d`, đã gộp
`rvt/ban-26-12-6-gop-test` @ `85fb5bf` (lấy `56357a3` chạy từng nền một và các bản sửa test của 26.12.6; chỉ vướng một chỗ
ở file này, giữ cả hai đoạn).

### Mỗi job làm gì

| Job | Chạy khi nào | Làm gì |
| --- | --- | --- |
| `build` | mọi lần | Lần đẩy thường: y như trước (một máy, Revit 2024, test net48). Lần đủ: test Node, build bốn đời, đóng gói, thử mở cổng, thử cài, PDF, ảnh giao diện, thử ký, artifact. **Không chạy test .NET.** |
| `test` (net48) | chỉ lần đủ | `./build.ps1 -TestOnly -TestFrameworks net48`: hai lượt (`main`, `flaky`), mọi bài; lưu `AIchatREVIT-trx-<commit>-net48-lan<n>` |
| `test` (net8.0) | chỉ lần đủ | như trên, net8.0 |
| `test` (net10.0) | chỉ lần đủ | như trên, net10.0 |

| `publish` | chỉ lần đủ, khi `build` và cả ba `test` xanh | tải ba artifact `-chua-qua-test`, bỏ hậu tố (`build/mark-unverified.ps1 -Restore`), lưu lại dưới tên đầy đủ |

Ba job `test` chạy cùng lúc, sau khi job `build` xong (kể cả khi job đó đỏ). Lần đủ chỉ xanh khi mọi job xanh, kể cả
`publish`. Lần đẩy thường job `test` và `publish` bị bỏ qua, không tốn máy.

Luật phạm vi giữ nguyên (nhánh `-gop`, `full`, đổi `.github/**`, `build.ps1`, `build/**` thì chạy đủ; `installer/**` thì thử
cài).

### Quyết định tự chọn

- **Matrix, mỗi máy tự build lại dự án test** (không chuyển artifact giữa các job): đơn giản nhất, bỏ được bằng cách xoá job
  `test` và bỏ `-SkipTests`.
- **`test` chờ `build`** (`needs: build`) thay vì thêm một job chọn phạm vi riêng: lần đẩy thường vẫn đúng một job, luật phạm
  vi vẫn ở một chỗ (`build/ci-scope.ps1`). Đổi lại lần đủ dài hơn khoảng 5 phút so với để bốn job chạy cùng lúc.
- `build.ps1 -TestOnly` chỉ nhận đúng một tên nền, xoá `.trx` cũ trước khi chạy.
- `fail-fast: false`: một nền đỏ không huỷ hai nền kia.
- **Tên đầy đủ chỉ sau khi mọi test xanh** (24/12): job `build` lưu dưới hậu tố `-chua-qua-test`, job `publish`
  (`needs: [build, test]`, điều kiện không có `always()` / `!cancelled()`) tải về và lưu lại dưới tên đầy đủ. Không bước nào
  bị bỏ, không thêm `continue-on-error`. `CiScopeTests` canh: `publish` cần mọi job khác, tên đầy đủ chỉ có ở `publish`, job
  `build` luôn có hậu tố.
  - Bản `-chua-qua-test` **giữ lại**, không xoá (xoá artifact cần thêm quyền ghi cho workflow); tự hết hạn sau 14 ngày, bản
    đầy đủ cũng 14 ngày. Muốn xem bản của lần đỏ thì vẫn có, tên nói rõ là chưa qua test.
  - Trong `out/` tên gốc được trả lại sau khi lưu, để bước thử ký đóng gói lại như cũ.
  - Ba lần tải lên của `publish` nối tiếp nhau: lần tải thứ hai hay ba lỗi thì lần chạy đỏ, nhưng tên đầy đủ đã lưu trước đó
    vẫn còn (test đã xanh). Chỉ lấy file từ lần chạy xanh.
  - `publish` đặt `overwrite: true` để chạy lại job trong cùng lần chạy không vướng tên. Chạy lại cả lần sau một lượt đã xanh:
    bản tên đầy đủ của lượt xanh (cùng commit) vẫn còn đó dù lượt sau đỏ.

### Đổi hành vi cần biết

- Trước đây test đỏ thì `build.ps1` dừng trước bước đóng gói nên lần đỏ không có file cài. Giờ lần đủ có test đỏ vẫn đóng
  gói, thử cài, PDF, thử ký, và vẫn lưu file cài **dưới tên `-chua-qua-test`**; tên đầy đủ không xuất hiện.
- Artifact `addin` của lần đủ không còn chứa `.trx`.
- **Tốn thêm phút máy:** ước khoảng 35 phút máy mỗi lần đủ, trước là 25; job `publish` (tải về, lưu lại) thêm ước 2–3 phút,
  chưa đo.

### Máy riêng (`CI_RUNNER`)

Một runner: bốn job xếp hàng, mỗi job lấy mã sạch (`actions/checkout` dọn thư mục) và dọn lại khi xong; chậm hơn trước vài
phút vì build dự án test ba lần. Nhóm `concurrency` tính cho cả lần chạy nên không đổi: huỷ lần cũ là huỷ cả bốn job.
**Nhiều runner trên cùng một máy** thì các job `test` chạy cùng lúc trên máy đó, đúng kiểu từng làm máy đứng: chỉ để một
runner mỗi máy (`docs/huong-dan-may-ci-rieng.md` mục 11).

### Thời gian (ƯỚC TÍNH, chưa chạy CI)

Số đo một lần (run 51294530112): cả job 25 phút, trong đó test ba nền 19 phút 22 (net48 7:33, net8.0 5:53, net10.0 5:27).
Job `build` lần đủ còn khoảng 5–6 phút; job `test` lâu nhất (net48) khoảng 9–11 phút kể cả lấy mã, cài .NET, build dự án
test. **Cả lần chạy khoảng 15–17 phút**, cộng job `publish`
ước 2–3 phút, chưa kể chờ máy. Đo lại ở lần chạy đủ đầu tiên.

### Chưa kiểm được

- Chưa chạy trên GitHub Actions / Windows: matrix, `needs.build.outputs.full`, tên artifact, `-TestOnly` với net48 và net8.0,
  job `publish` (tải / lưu lại artifact, bố cục thư mục bên trong).
- Job `build` đỏ giữa chừng mà ba job `test` vẫn nhận được `outputs.full`: theo hiểu biết về GitHub Actions, chưa thử. Nếu
  không nhận được thì ba job bị bỏ qua, lần chạy vẫn đỏ.

### Đề xuất thay đoạn CI trong CLAUDE.md

Ở bản `rvt/quy-tac-lam-viec`, mục "Build và test", đoạn "- CI: …", thay câu "**Lần chạy đủ** (…): bốn đời, ba nền chạy lần
lượt …; 25 phút (đo một lần)." bằng:

> **Lần chạy đủ** (nhánh gộp, `workflow_dispatch` với `full`, hoặc đổi `.github/**`, `build.ps1`, `build/**`; lần đẩy đầu của
> nhánh mới vẫn mức thường): job `build` (bốn đời, bộ cài, thử cài, PDF, ảnh giao diện, thử ký, không chạy test .NET), rồi
> job `test` matrix net48 / net8.0 / net10.0, mỗi nền một máy riêng, cùng lúc (`build.ps1 -TestOnly -TestFrameworks <nền>`),
> toàn bộ test; không bao giờ chạy hai nền cùng lúc trên một máy (`CiScopeTests` canh). Job `build` lưu file dưới hậu tố
> `-chua-qua-test`; job `publish` chỉ khi mọi job trên xanh mới lưu lại dưới tên đầy đủ. Chỉ giao artifact tên đầy đủ (thread
> Lưu trữ bộ cài cũng vậy). Ước 17–20 phút, chưa đo.

Ở điểm "24/12/2026, bảy quy tắc CI", mục 7: "(chưa làm…)" đổi thành "(đã làm 24/12, nhánh `rvt/ci-ba-may`; chờ lần chạy đủ
để đo thời gian)".
