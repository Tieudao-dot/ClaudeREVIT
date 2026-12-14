# Hướng dẫn: chạy CI của AIchatREVIT trên máy Windows riêng

Dành cho chủ dự án. Mục đích: khi Actions của GitHub bị chặn (lỗi thanh toán), vẫn build và test được bằng chính máy
Windows của cậu. CI không đổi gì ngoài chỗ chọn máy: máy nào nhận việc do một biến của repo quyết định, bỏ biến thì
quay về máy GitHub. Từ 14/12/2026 CI còn chia mức kiểm (lần chạy thường nhẹ hơn, lần chốt chạy đủ): mục 10; một hay nhiều runner: mục 11.

Repo build: `truongbk/AIchatREVIT-build` (riêng tư, chỉ dùng để build). Luồng chính đẩy nhánh lên đó; cậu không cần đẩy tay.

> **Token đăng ký runner cậu tự dán vào PowerShell trên máy của cậu. Đừng gửi token vào chat, vào file hay vào commit.**
> Token hết hạn sau 1 giờ và chỉ dùng được một lần để đăng ký.

Nguồn đã đọc (ngày 14/12/2026, bản tài liệu trên kho `github/docs`, vì trang docs.github.com không mở được
từ máy làm việc của tớ): "Adding self-hosted runners" (`add-runners`), "Configuring the self-hosted runner application as a
service" (`configure-the-application`), "Removing self-hosted runners" (`remove-runners`), "Using self-hosted runners in a
workflow" (`use-in-a-workflow`), "Contexts" (`runs-on` được dùng biến `vars`). Dòng lệnh chính xác (địa chỉ tải, số phiên
bản, token) GitHub tự in ra ở trang **New self-hosted runner**; cậu chép đúng các dòng ở đó, không chép từ file này.
Chưa chạy thử trên máy Windows thật.

## 0. Nên chọn máy nào, và vì sao có chuyện "bước thử cài"

CI có hai nhóm việc:

| Nhóm | Việc | Rủi ro với máy của cậu |
| --- | --- | --- |
| A. Build và test | build bốn đời Revit, chạy test, đóng gói bộ cài, thử ký bằng chứng thư tự ký, chụp ảnh giao diện, thử tạo PDF | Thấp: chỉ ghi trong thư mục làm việc của runner và thư mục của tài khoản chạy runner |
| B. Thử cài thật | cài, cài đè, gỡ bộ cài vào thư mục add-in của Revit; tạo file Revit giả trong `C:\Program Files\Autodesk`; tạo rồi xoá tài khoản Windows tạm; thử mở cổng `127.0.0.1` bằng tài khoản thường | Cao: chạm vào thư mục Revit và tài khoản của máy |

Trên máy riêng, nhóm B **mặc định bị bỏ qua**. Log hiện cảnh báo vàng "Installer test SKIPPED"; đây không phải "đạt".
Muốn chạy nhóm B, cần cả ba điều kiện cùng lúc (thiếu một là CI từ chối, không làm gì):

1. máy là máy sạch dùng riêng cho CI hoặc máy ảo, **không có Autodesk Revit thật** (script tự dừng nếu thấy
   `C:\Program Files\Autodesk\Revit*`);
2. trên máy đặt biến môi trường hệ thống `AICHAT_CI_DISPOSABLE_MACHINE` bằng `yes` (mục 7);
3. biến repo `CI_ALLOW_INSTALL_TESTS` bằng `true` (mục 6), và runner chạy bằng tài khoản có quyền quản trị (script đòi quyền admin).

Máy cậu đang dùng thật với Revit: chỉ chạy nhóm A. Muốn cả nhóm B mà không có máy sạch: để bước đó chạy lại trên máy
GitHub khi lỗi thanh toán được gỡ (bỏ biến `CI_RUNNER`).

## 1. Cài phần mềm trên máy (một lần)

Cài cho **mọi người dùng của máy** (thư mục `Program Files`), để tài khoản CI cũng thấy. Cần quyền admin của máy khi cài.

| Phần mềm | Bản | Lấy ở đâu |
| --- | --- | --- |
| .NET SDK | **10.x** (`global.json` đòi 10.0.100 trở lên) và **8.x** (test chạy cả net8.0) | <https://dotnet.microsoft.com/download/dotnet> |
| Inno Setup | **6** (CI dùng 6.7.1), cài mặc định vào `C:\Program Files (x86)\Inno Setup 6` | <https://jrsoftware.org/isdl.php> |
| Git for Windows | bản mới nhất | <https://git-scm.com/download/win> |
| Node.js | **22 LTS** | <https://nodejs.org/en/download> |
| PowerShell 7 | bản mới nhất (CI dùng lệnh `pwsh`) | <https://learn.microsoft.com/powershell/scripting/install/installing-powershell-on-windows> |

Kiểm: mở PowerShell mới và chạy

```powershell
dotnet --list-sdks
dotnet --list-runtimes
node --version
git --version
pwsh --version
Test-Path "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
```

Phải thấy SDK 10.x, runtime Microsoft.NETCore.App 8.x, `v22.x`, và `True` ở dòng cuối. Thiếu gì thì bước đầu của CI trên
máy riêng ("Kiểm công cụ có sẵn trên máy riêng") dừng và nói rõ thiếu gì. CI không tự cài gì lên máy của cậu.

## 2. Tạo tài khoản Windows riêng cho CI (khuyên làm)

Runner chạy mã của repo. Để lỡ có sai sót cũng không chạm vào dữ liệu và bản Revit của cậu, cho runner chạy bằng một
tài khoản riêng, không phải tài khoản của cậu.

1. Mở PowerShell **bằng quyền quản trị** (chuột phải, Run as administrator).
2. Tạo tài khoản (nó hỏi mật khẩu, tự đặt và cất ở chỗ an toàn; đừng dán vào chat):

   ```powershell
   $pw = Read-Host -AsSecureString "Mat khau cho tai khoan aichat-ci"
   New-LocalUser -Name "aichat-ci" -Password $pw -PasswordNeverExpires -Description "Chay GitHub runner cho AIchatREVIT"
   ```

   Không thêm vào nhóm Administrators. Tài khoản thường là đủ cho nhóm A.
3. Tạo thư mục runner và cho tài khoản này quyền ghi:

   ```powershell
   New-Item -ItemType Directory -Path C:\actions-runner
   icacls C:\actions-runner /grant "aichat-ci:(OI)(CI)M"
   ```

   (Tài liệu GitHub khuyên dùng `C:\actions-runner` để tài khoản hệ thống truy cập được thư mục runner.)
4. Đăng nhập thử tài khoản đó một lần (Windows tạo hồ sơ cho nó), rồi đăng xuất. Nếu không muốn đăng nhập, bước chạy
   dịch vụ ở mục 3 vẫn tạo hồ sơ khi dịch vụ chạy lần đầu.

Không muốn tạo tài khoản riêng: bỏ qua mục này, ở mục 3 cho dịch vụ chạy bằng tài khoản mặc định của runner. Tiện hơn nhưng
kém an toàn (không nên khi máy có dữ liệu quan trọng).

## 3. Đăng ký runner cho repo `truongbk/AIchatREVIT-build`

Làm bằng tài khoản GitHub chủ repo `truongbk`.

1. Mở <https://github.com/truongbk/AIchatREVIT-build>, vào **Settings**, mục **Actions**, chọn **Runners**.
2. Bấm **New self-hosted runner**. Chọn **Windows** và **x64**.
3. Trang hiện các dòng lệnh **Download** và **Configure**. Mở PowerShell **bằng quyền quản trị** trên máy runner,
   `cd C:\actions-runner`, rồi chạy từng dòng đúng thứ tự trang đó hiện (tải, giải nén, `config.cmd`). Dòng
   `config.cmd` chứa token: dán thẳng ở máy, đừng gửi đi đâu.
4. `config.cmd` hỏi lần lượt (có thể khác chút theo bản runner; đọc câu hỏi trên màn hình):
   - tên nhóm runner: Enter (mặc định);
   - tên runner: ví dụ `aichat-ci-1`;
   - **nhãn thêm (labels): gõ `aichat-ci`** (nhãn riêng của dự án; runner còn tự có nhãn `self-hosted`, `windows`, `x64`);
   - thư mục làm việc: Enter (mặc định `_work`);
   - "chạy như dịch vụ Windows?": **Y**. Tài liệu GitHub nói chỗ này phải mở shell quyền quản trị;
   - tài khoản chạy dịch vụ: nhập `.\aichat-ci` (tài khoản ở mục 2) và mật khẩu của nó. Bỏ trống thì dùng tài khoản
     mặc định của runner.
5. Tài liệu GitHub nói dịch vụ có thể quản lý ở ứng dụng **Services** của Windows hoặc bằng PowerShell:

   ```powershell
   Get-Service "actions.runner.*"      # xem trạng thái
   Start-Service "actions.runner.*"    # chạy
   Stop-Service "actions.runner.*"     # dừng
   ```

   Nếu `config.cmd` đã tự chạy dịch vụ thì dòng `Start-Service` không cần.

## 4. Kiểm runner đã sẵn sàng

Trên trang **Settings, Actions, Runners** của repo, runner `aichat-ci-1` phải hiện **Idle** (chấm xanh). Nếu hiện
**Offline**: dịch vụ chưa chạy (`Get-Service "actions.runner.*"`), máy ngủ hoặc không có mạng.

## 5. Chống máy ngủ khi đang build

Máy ngủ giữa lúc build là hỏng lần chạy. Trong PowerShell quyền quản trị:

```powershell
powercfg /change standby-timeout-ac 0     # không ngủ khi cắm điện
powercfg /change hibernate-timeout-ac 0   # không ngủ đông khi cắm điện
```

Laptop: để cắm điện, và vào Control Panel, Power Options, chọn "Do nothing" cho việc gập màn hình. Máy tắt thì CI đứng
chờ; bật lại là runner tự nhận việc (dịch vụ tự chạy khi máy khởi động).

## 6. Bật CI trên máy riêng: đặt biến `CI_RUNNER`

1. Repo `truongbk/AIchatREVIT-build`, **Settings**, **Secrets and variables**, **Actions**, tab **Variables**.
2. **New repository variable**: tên `CI_RUNNER`, giá trị `aichat-ci` (nhãn ở mục 3; hoặc `self-hosted` nếu không đặt nhãn riêng).
3. Từ lần đẩy nhánh kế tiếp, CI chạy trên runner. Xem ở tab **Actions** của repo.

Biến thứ hai, **chỉ đặt khi máy thỏa cả ba điều kiện ở mục 0** (máy sạch, không có Revit thật): tên `CI_ALLOW_INSTALL_TESTS`,
giá trị `true`. Không đặt thì bước thử cài thật bị bỏ qua và log ghi rõ.

Không cần đổi mã khi bật hay tắt: chỉ đổi biến.

## 7. (Chỉ cho máy sạch / máy ảo) cho phép bước thử cài thật

Chỉ làm khi hiểu rõ mục 0. Trong PowerShell quyền quản trị, trên máy sạch:

```powershell
[Environment]::SetEnvironmentVariable("AICHAT_CI_DISPOSABLE_MACHINE", "yes", "Machine")
Restart-Service "actions.runner.*"
```

Runner phải chạy bằng tài khoản quản trị (script thử cài đòi quyền admin để ghi vào `Program Files`), nên trên máy sạch
cho dịch vụ chạy bằng tài khoản quản trị của máy sạch đó, không phải tài khoản ở mục 2. Xoá biến máy khi không cần nữa:
`[Environment]::SetEnvironmentVariable("AICHAT_CI_DISPOSABLE_MACHINE", $null, "Machine")`.

## 8. Quay về máy GitHub, hoặc gỡ runner

- **Quay về máy GitHub** (khi lỗi thanh toán đã gỡ): xoá biến `CI_RUNNER` (mục 6, nút Delete). CI lại chạy trên
  `windows-latest` như cũ, runner riêng nằm im.
- **Tạm dừng runner**: `Stop-Service "actions.runner.*"`.
- **Gỡ hẳn runner** (theo tài liệu "Removing self-hosted runners"): dừng dịch vụ; ở **Settings, Actions, Runners** bấm vào
  runner, chọn **Remove**; GitHub hiện lệnh `config.cmd remove --token ...`: chạy lệnh đó trong `C:\actions-runner` bằng
  PowerShell quyền quản trị (token dán ở máy, không gửi đi). Tài liệu cũng ghi: runner mất kết nối với GitHub quá 14
  ngày thì tự bị gỡ khỏi danh sách. Sau đó xoá thư mục `C:\actions-runner` và, nếu muốn, tài khoản:
  `Remove-LocalUser aichat-ci`.

## 9. Bảo mật (ngắn)

- Repo `AIchatREVIT-build` **riêng tư**, chỉ cậu (và luồng chính qua tài khoản của cậu) đẩy được. Runner riêng chạy mã của
  những gì đẩy lên đó, nên đừng mời ai khác vào repo và đừng đổi repo sang công khai.
- Runner chỉ gắn với **repo này** (đăng ký ở cấp repo, không ở cấp tổ chức). Đừng dùng cho repo khác.
- CI không có kích hoạt `pull_request` (nhận mã từ nhánh của người ngoài); đừng thêm.
- Tài khoản `aichat-ci` không phải admin, không dùng chung với tài khoản làm việc của cậu; để dữ liệu thật và bản Revit thật
  ở tài khoản khác.
- Chứng thư ký số thật (nếu sau này có) chỉ đặt làm secret của repo; CI chỉ ghi nó ra thư mục tạm của runner và xoá ngay
  sau khi build. Không để file chứng thư trên đĩa của máy runner.
- Máy runner nên cập nhật Windows bình thường và giữ runner ở bản mới (runner tự cập nhật khi GitHub phát hành bản mới).

## 10. Mức kiểm: lần chạy thường và lần chốt (từ 14/12/2026)

Mỗi lần CI chạy, bước đầu **"Chọn phạm vi chạy"** xem file nào vừa đổi rồi quyết định chạy gì. Kết quả hiện ở đầu log bước đó
và ở trang tóm tắt của lần chạy (Summary): bảng "RUN" hoặc "MOVED TO A FINAL RUN (not a pass)" cho từng nhóm.

| Việc | Lần chạy thường | Khi nào chạy |
| --- | --- | --- |
| Test máy chủ Apps Script (Node) | luôn chạy (vài giây) | mọi lần |
| Build bốn đời Revit, toàn bộ test (net48, net8.0, net10.0), đóng gói bộ cài, lưu file tải về | chạy | mọi lần, trừ khi chỉ sửa `server/apps-script/**` và / hoặc tài liệu |
| Thử cài / gỡ bộ cài thật, tài khoản Windows tạm, thử mở cổng bằng tài khoản thường, thử ký | **dời** | file đổi chạm `installer/**`, `tests/AIchatREVIT.InstallerTest/**`, `tests/AIchatREVIT.LoopbackProbe/**`, `build.ps1`, `Directory.Build.props`, `global.json`, `build/**`, manifest hoặc skill mẫu của add-in, `.github/**`; hoặc lần chốt |
| Chụp ảnh giao diện | **dời** | file đổi chạm `src/AIchatREVIT.Chat/**`, `src/AIchatREVIT.Chat.Core/**`, `tests/AIchatREVIT.UiSnapshot/**`, `build/**`, `.github/**`; hoặc lần chốt |
| Thử tạo PDF của Skill vẽ | **dời** | file đổi chạm `tests/AIchatREVIT.PdfProbe/**`, file PDF / XPS trong `src/AIchatREVIT.Skills/`, `build/**`, `.github/**`; hoặc lần chốt |

Không bước nào bị xoá hay tắt: bước bị dời chỉ hiện "skipped" trong lần chạy thường. Đó **không phải là đạt**. Rủi ro đã được
chấp nhận: lỗi bộ cài, ảnh giao diện hay PDF có thể chỉ lộ ở lần chốt, không lộ ngay ở lần đẩy thường. Vì vậy nhớ chạy lần
chốt trước khi tin bản cài.

**Lần chốt** là một trong hai:

- **Chạy tay:** repo `truongbk/AIchatREVIT-build`, tab **Actions**, chọn **CI** ở cột trái, nút **Run workflow**, chọn nhánh,
  **tick ô "Lần chốt: chạy cả các bước nặng"** (input `full`), bấm **Run workflow**. Không tick thì chạy mức thường.
- **Đẩy nhánh gộp:** tên khớp `rvt/*-gop*` (vd `rvt/lv1-gop-1`): luôn chạy đủ.

Nhánh `rvt/*-test` chạy mức thường cộng các bước nặng mà file đổi yêu cầu. Lần đẩy nhánh mới đầu tiên, đẩy ép (force) hay mọi
trường hợp không so được với commit trước: chạy đủ, vì không biết gì đã đổi. Bước nặng thử cài thật vẫn cần thêm biến
`CI_ALLOW_INSTALL_TESTS` ở mục 6 và 7 mới chạy trên máy riêng, như trước.

**Lọc theo đường dẫn:**

- Chỉ sửa `docs/**` hoặc file `*.md`: CI không chạy (như trước).
- Chỉ sửa `server/apps-script/**` (kèm tài liệu cũng vậy): chỉ chạy test Node, bỏ build .NET.
- Sửa lẫn: chạy đủ mức thường.

**Lưu ý khi đẩy liên tiếp:** phạm vi của mỗi lần chạy chỉ tính từ lần đẩy ngay trước (so với commit trước đó). Nếu lần đẩy thứ nhất
đổi file bộ cài và bị lần đẩy thứ hai huỷ giữa chừng, lần đẩy thứ hai (chỉ đổi file khác) sẽ không tự chạy bước thử cài. Vì thế
trước khi tin bản cài, luôn chạy lần chốt (bấm chạy tay với `full`, hoặc đẩy nhánh gộp).

Một lần đẩy mới trên cùng nhánh **huỷ lần chạy cũ đang chạy** của nhánh đó (cấu hình `concurrency`), để không tốn máy cho
bản đã cũ. Chạy tay tính chung với lần đẩy của cùng nhánh nên cũng bị huỷ nếu có lần đẩy mới sau nó: muốn chạy tay chốt
thì đừng đẩy thêm lên nhánh đó trong lúc chờ.

## 11. Một runner hay nhiều runner trên cùng máy

CI hiện là **một job**: build, test ba nền, đóng gói và các bước nặng chạy nối tiếp trong một lần. Chưa tách thành nhiều job
song song, vì chỉ có một máy:

- Số đo lần chạy thật trên máy GitHub (cùng mã): bước build + test + đóng gói mất 448 giây, trong đó build bốn đời 71 giây,
  test ba nền khoảng 362 giây (gồm cả dựng project test), đóng gói bộ cài vài chục giây. Các bước nặng cộng thêm khoảng 208 giây.
- Tách test theo nền (net48, net8.0, net10.0) thành ba job chỉ có lợi khi có **ít nhất 3 runner rảnh cùng lúc và đủ nhân CPU**:
  mỗi job phải lấy mã và dựng lại project test (khoảng một phút), nên với 3 runner tổng thời gian giảm cỡ 2 phút rưỡi, còn
  với **1 runner** các job chạy lần lượt và tổng thời gian **tăng** khoảng 2 phút. Test net48 và net8.0 vốn đã chạy song song
  trong một lần `dotnet test`, nên máy một mình đã dùng phần lớn nhân CPU.

Vì vậy một runner là đủ và nhanh nhất. Thêm runner trên cùng máy chỉ giúp **hai lần chạy của hai nhánh khác nhau** chạy cùng lúc
(khi cậu và luồng chính đẩy hai nhánh gần nhau) thay vì xếp hàng. Nếu muốn:

1. Lặp lại mục 3 cho runner thứ hai, nhưng ở **thư mục khác** (vd `C:\actions-runner-2`, không dùng lại thư mục runner thứ nhất),
   tên runner khác (`aichat-ci-2`), **cùng nhãn `aichat-ci`**, cùng tài khoản dịch vụ `aichat-ci`. Mỗi runner có thư mục làm việc
   `_work` riêng nên mã không đè nhau; gói NuGet dùng chung `%USERPROFILE%\.nuget\packages` (NuGet tự khoá file).
2. Lặp lại cho runner thứ ba nếu cần. Mỗi runner thêm khoảng 1 đến 2 GB đĩa cho mã và build.
3. Đừng bật `CI_ALLOW_INSTALL_TESTS` khi có nhiều runner trên máy đó: bước thử cài thật ghi vào `Program Files` và tạo tài khoản
   Windows tạm, hai lần chạy cùng lúc sẽ đè nhau. Muốn thử cài thật thì để đúng một runner trên máy sạch.
4. Máy cần đủ RAM và nhân: mỗi lần chạy build bốn đời và test dùng nhiều CPU; hai lần chạy cùng lúc trên máy ít nhân sẽ chậm
   hơn chạy lần lượt.

Chưa thử với nhiều runner trên máy Windows thật.

## Phần mềm và thư mục mà CI dùng trên máy riêng

- Mỗi lần chạy: lấy mã vào `C:\actions-runner\_work\...`, dọn sạch (`git clean -ffdx`) ở đầu (bước lấy mã) và cuối lần chạy.
- Gói NuGet: nằm ở `%USERPROFILE%\.nuget\packages` của tài khoản chạy runner, giữ giữa các lần chạy (không dùng cache của
  GitHub trên máy riêng). Dung lượng cỡ vài GB; xoá thư mục đó nếu cần chỗ, lần sau tải lại.
- Artifact (bộ cài, bản build, ảnh giao diện) vẫn tải lên GitHub như trước, giữ 14 ngày.
