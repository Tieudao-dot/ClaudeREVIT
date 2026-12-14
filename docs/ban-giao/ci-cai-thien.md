# Bàn giao: cải thiện CI (14/12/2026)

Nhánh `rvt/ci-cai-thien`, tách từ `rvt/ci-may-rieng` tại `ee2d4de`. Lý do: CI chạy trên máy Windows riêng của chủ dự án (một
máy, repo build `truongbk/AIchatREVIT-build`); chủ dự án dặn làm cả sáu ý cải thiện. Hướng dẫn cho chủ dự án:
`docs/huong-dan-may-ci-rieng.md` (mục 10, 11 mới). **Chưa chạy trên máy Windows thật, chưa có lần chạy CI nào của nhánh này**:
đã kiểm bằng `actionlint` (không báo gì), `yaml.safe_load`, và test tĩnh. Test chạy được ở đây: net10.0 trên Linux; net48 và
net8.0 chỉ kiểm biên dịch (`-p:AllTestFrameworks=true`).

## Sáu ý

| Ý | Việc | Kết quả |
| --- | --- | --- |
| 1 | Huỷ lần chạy cũ khi đẩy mới | Đã có sẵn (`concurrency: group: ci-${{ github.ref }}`, `cancel-in-progress: true`); giữ nguyên, thêm test khoá (`CiScopeTests.NewerPush_CancelsTheOlderRunOfTheSameBranch`). Lưu ý: chạy tay cùng nhánh cũng bị huỷ nếu có lần đẩy mới sau nó (ghi trong hướng dẫn). |
| 2 | Test lúc đạt lúc hỏng | Lỗi **mã thật**, đã sửa mã (xem dưới). |
| 3 | Giữ cache NuGet / SDK | Đã đúng: không bước nào xoá. `git clean -ffdx` chỉ dọn thư mục làm việc của runner. Thêm test quét ci.yml, build.ps1, script bộ cài và script thử: cấm `nuget locals`, `--clear`, `dotnet clean`, `.nuget`, `NUGET_PACKAGES`... |
| 4 | Tách job song song | **Không tách**, xem "Quyết định tự chọn" 1. |
| 5 | Chia mức kiểm | Làm, xem bảng dưới. |
| 6 | Lọc đường dẫn | Làm trong cùng bước (`build/ci-scope.ps1`). |

## Ý 2: nguyên nhân test `TwoRevitSessions_ShareOneStateFile`

Lỗi nằm ở `src/AIchatREVIT.Device/DeviceStateStore.cs` (`DeviceStateFile`), không phải test. Hai chỗ làm mất dòng ghi khi hai phiên
ghi dồn dập:

1. **Khoá file không công bằng, bên đói bị bỏ lượt.** Bên ghi liên tục nhả khoá rồi mở lại ngay; bên kia chỉ thử lại sau mỗi 20 ms
   nên hầu như không lọt vào khe giữa hai lần, tới hết `StateLockWait` (3 giây) thì `AcquireLock` trả `null` và `Update` bỏ qua
   không ghi (đúng thiết kế cho phiên treo, nhưng ở đây là oan). Khớp số liệu: mất 3 dòng (37/40) và test mất 18 giây (nhiều lần chờ 3 giây).
   Trên Windows mỗi lần ghi chậm hơn (ghi file tạm, `File.Replace`, quét virus) nên lượt giữ khoá của bên kia dài hơn hạn chờ;
   ở Linux nhanh nên không thấy.
2. **Đọc lỗi tạm thời bị coi là "chưa có trạng thái".** `Update` đọc bằng `Read()` nuốt mọi ngoại lệ và trả trạng thái rỗng, rồi
   ghi đè: nếu file đang bị giữ một lúc (quét virus, đang đổi tên) thì mất hết dòng đã nhớ.

Cách sửa: trong cùng một tiến trình các lần cập nhật xếp hàng theo thứ tự đến (`FairGate`, hàng đợi có hạn chờ); giữa hai tiến trình
vẫn dùng khoá file; `UnauthorizedAccessException` khi mở khoá được thử lại vài lần thay vì bỏ ngay; đọc file trong `Update` thử lại
tới hạn chờ, vẫn không đọc được thì **không ghi** (không ghi đè bằng bản rỗng), còn file có nội dung hỏng thì vẫn coi như rỗng như
trước; `File.Replace` / `Move` thử lại 5 lần khi gặp lỗi tạm thời. Hành vi "không giành được khoá thì không ghi" giữ nguyên.

Test: giữ nguyên `TwoRevitSessions_ShareOneStateFile` (không đổi, không bỏ). Thêm 3 test ở `DeviceServiceTests.cs`:
`SlowWriter_DoesNotStarveTheOtherSession_NoWriteIsLost` (bên ghi chậm giữ khoá lâu hơn hạn chờ của bên kia; **trên mã cũ hỏng thật:
mất 2 trong 20 dòng, trên Linux**), `UnreadableFileForAMoment_IsNotTreatedAsEmpty` (**mã cũ hỏng**), `ManyWriters_NoWriteIsLost`. Constructor
`DeviceStateFile(string, TimeSpan)` thêm để test đặt hạn chờ ngắn. Chạy 30 lần liên tiếp bốn test trên net10.0 (Linux): 30/30 đạt.
**Chưa chạy net48 và Windows**: không có ở đây; nên xem vài lần chạy CI Windows đầu tiên.

## Ý 4: số đo và quyết định

Số đo lần chạy 2 (đạt) của run `48778603591` (job `149967535373`, máy GitHub, cùng mã), từ `steps[].started_at` và dấu thời gian trong log:

| Phần | Giây |
| --- | --- |
| Chuẩn bị (lấy mã, .NET, Node, test Node, cache, Inno) | khoảng 53 |
| Build bốn đời Revit | 71 |
| Test ba nền (gồm dựng project test, khoảng 48 giây) | 362 |
| Đóng gói bộ cài và dọn | khoảng 15 |
| (cộng lại = bước build.ps1) | 448 |
| Thử mở cổng + thử cài + thử cài bản thử | 39 + 89 + 30 = 158 |
| Thử PDF + ảnh giao diện + thử ký | 17 + 19 + 14 = 50 |
| Tải artifact lên, bước Post | khoảng 25 |

Tổng lần chạy đầy đủ khoảng 750 giây (12,5 phút); lần chạy thường khoảng 530 giây (8,8 phút), nhẹ hơn khoảng 220 giây (29%).

Tách test thành ba job (net48, net8.0, net10.0, `fail-fast: false`): mỗi job phải lấy mã và dựng lại project test (khoảng 60 giây), nên
**với 1 runner tổng thời gian tăng khoảng 2 phút**; với 3 runner rảnh và đủ nhân CPU giảm khoảng 2,5 phút (362 giây còn khoảng 200). Máy riêng chỉ
một, test net48 và net8.0 vốn đã chạy song song trong một lần `dotnet test`. Không thấy lợi ròng, nên chọn cách an toàn hơn: giữ một job,
giảm việc bằng mức kiểm (ý 5, 6) và ghi cách đăng ký thêm runner ở hướng dẫn mục 11 để chủ dự án tự quyết.

## Ý 5 và 6: mức kiểm và lọc đường dẫn

Một bước đầu tiên `Chọn phạm vi chạy` (`build/ci-scope.ps1`, không dùng action bên thứ ba): với lần đẩy, `git diff --name-only <before> <sha>`
(nếu commit trước chưa có trên máy thì `git fetch --depth=1` đúng commit đó); xuất `dotnet`, `installer`, `ui`, `pdf` cho các bước sau
và ghi bảng ra log và trang Summary. Không so được (nhánh mới đẩy lần đầu `before` toàn số 0, đẩy ép, git lỗi, danh sách rỗng): **chạy hết**.

| Tình huống | Build + toàn bộ test + đóng gói | Thử cài thật, user tạm, loopback, thử ký | Ảnh giao diện | Thử PDF | Test Node |
| --- | --- | --- | --- | --- | --- |
| Chỉ sửa `docs/**`, `*.md` | không chạy CI (paths-ignore, như cũ) | | | | |
| Chỉ sửa `server/apps-script/**` (kèm docs) | bỏ | bỏ | bỏ | bỏ | chạy |
| Lần đẩy thường (nhánh `rvt/*-test`) | chạy | dời | dời | dời | chạy |
| Đổi `installer/**`, `tests/AIchatREVIT.InstallerTest/**`, `tests/AIchatREVIT.LoopbackProbe/**`, `build.ps1`, `Directory.Build.props`, `global.json`, manifest và skill mẫu của add-in | chạy | **chạy** | dời | dời | chạy |
| Đổi `src/AIchatREVIT.Chat/**`, `Chat.Core/**`, `tests/AIchatREVIT.UiSnapshot/**` | chạy | dời | **chạy** | dời | chạy |
| Đổi `tests/AIchatREVIT.PdfProbe/**`, file PDF / XPS của `src/AIchatREVIT.Skills/` | chạy | dời | dời | **chạy** | chạy |
| Đổi `.github/**` hoặc `build/**` | chạy | chạy | chạy | chạy | chạy |
| Lần chốt: chạy tay có `full = true`, hoặc nhánh `rvt/*-gop*` | chạy | chạy | chạy | chạy | chạy |
| Lần đẩy nhánh mới đầu tiên, đẩy ép, không so được | chạy | chạy | chạy | chạy | chạy |
| Chạy tay không tick `full` | chạy | dời | dời | dời | chạy |

Bước bị dời hiện `skipped` kèm dòng "MOVED TO A FINAL RUN (not a pass)" và cách bật trong log. Không bước nào bị xoá hay tắt; test
`CiScopeTests.NoStepIsRemoved_...` liệt kê 23 bước và đòi đủ. Cổng của máy riêng (`CI_ALLOW_INSTALL_TESTS`) giữ nguyên trên ba bước thử cài.
Đóng gói bộ cài và lưu file tải về chạy mỗi lần có build.

## Quyết định tự chọn

1. **Không tách job** (ý 4), lý do và số đo ở trên. Đổi lại được: ghi ở hướng dẫn mục 11.
2. **Nhánh "lần chốt" chỉ là `rvt/*-gop*`**, không gồm `rvt/**-test` như luồng chính đề xuất. Lý do: chủ dự án chốt 11/12/2026 chỉ cho CI
   tự chạy ở `rvt/**-test` và `rvt/lv1-gop*` (có test khoá, `BuildLayoutTests`), nên nếu cả hai đều là lần chốt thì mọi lần đẩy đều là lần chốt
   và ý 5 không có tác dụng. Hệ quả: nhánh `-test` nay không tự chạy bước nặng nếu file đổi không chạm vùng của nó; muốn chạy đủ thì bấm chạy tay
   với `full`. **Không mở rộng trigger sang `rvt/**`**: sẽ đảo lời chốt 11/12 của chủ dự án; nếu cậu muốn lần đẩy nhánh thường cũng chạy CI,
   thêm `'rvt/**'` vào `on.push.branches` và sửa hai test (`BuildLayoutTests`, `LvHtTestTests`) đang khoá danh sách nhánh.
3. Vùng của mỗi bước nặng (bảng trên) tự chọn theo nơi mã mà bước đó kiểm; chạm `.github/**` hoặc `build/**` thì chạy hết để kiểm chính file cấu hình CI.
4. `workflow_dispatch` có input `full` kiểu boolean, mặc định `false`.
5. Test của `ci-scope.ps1` chạy thật script bằng PowerShell (bỏ qua nếu máy không có `pwsh`); trường hợp "commit trước không lấy được từ
   máy chủ" cần mạng nên không thử trong test (script xử lý như các trường hợp không so được).
6. `DeviceStateFile`: không giành được khoá hoặc không đọc được file thì vẫn không ghi (như thiết kế cũ), nhưng giờ chỉ sau khi chờ và thử lại đúng cách.

## Con số chờ chủ dự án duyệt

Không có số nào khách hàng thấy. Số kỹ thuật bên trong (ghi để xem lại): thử lại đọc file trạng thái tới hạn chờ khoá (3 giây, số có sẵn
`DeviceLimits.StateLockWait`), thử lại `File.Replace` 5 lần, nghỉ 5 ms giữa các lần thử mở khoá.

## File đổi

- `.github/workflows/ci.yml`: bước `Chọn phạm vi chạy`, điều kiện từng bước, input `full`.
- `build/ci-scope.ps1` (mới).
- `src/AIchatREVIT.Device/DeviceStateStore.cs`: sửa lỗi mất dòng ghi.
- `tests/AIchatREVIT.Tests/Device/DeviceServiceTests.cs` (thêm 3 test), `CiScopeTests.cs` (mới), `CiSelfHostedTests.cs`, `UiSnapshotTests.cs` (cập nhật điều kiện `if`, không làm yếu).
- `docs/huong-dan-may-ci-rieng.md` (mục 10, 11), `docs/ban-giao/ci-cai-thien.md`.

## Kết quả test và việc còn lại

- `dotnet test tests/AIchatREVIT.Tests -c Release` net10.0 Linux: 4072/4072. Test Node (`node --test`): 146/146. Biên dịch net48 và net8.0 của dự án test: 0 lỗi.
- Chưa chạy trên Windows thật, chưa có runner thật: kiểm lần chạy CI đầu của nhánh (bước `Chọn phạm vi chạy`, lọc, bước bị dời).
- Việc cho chủ dự án: (a) quyết đăng ký thêm runner hay không (hướng dẫn mục 11; một runner là đủ); (b) trước khi tin bản cài: Actions, CI,
  Run workflow, tick `full`; (c) cân nhắc quyết định tự chọn 2.
