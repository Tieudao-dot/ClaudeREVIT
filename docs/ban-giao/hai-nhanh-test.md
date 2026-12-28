# Test độc lập chặng 3: mô hình hai nhánh (26/12/2026)

**Kết luận:** ĐẠT phần kiểm trên máy cloud; CI của nhánh test ghi ở mục "CI". Không thấy đường rò link / khoá, không thấy đường
bản thường nhúng cấu hình hay `main` ra bản chưa nối mà vẫn xanh. Không sửa mã sản phẩm, `ci.yml`, `build.ps1`; chỉ thêm test.
Đường chạy của `main` chưa từng chạy trên GitHub thật.

Soát `325b290..a938157`; nhánh `rvt/hai-nhanh-test` tách từ `a938157`.

## Đã chạy (Linux, .NET SDK 10.0.405, PowerShell 7.7.1)

- `dotnet test` net10.0: 6424 / 6424 (trước khi thêm test: 6422); chạy thêm một lần với `GITHUB_ACTIONS=true`,
  `GITHUB_REF=refs/heads/main` như job test của `main`: 6422 / 6422.
- Biên dịch test đủ ba nền: 0 lỗi, số cảnh báo không đổi (150). Test Node: 183 / 183.
- `build.ps1 -Official` thật bốn đời với khoá RSA sinh tạm và link giả: bốn DLL "connected", cùng dấu vân tay; log không có link
  hay khoá; file tạm đã xoá. Sau đó `-Official -PackageOnly` đạt; `-PackageOnly` thường bị từ chối; build thường lại thì không
  còn file nào chứa link.
- MSBuild `-v:diag` và binlog (kể cả gói import bên trong): không có link.
- Cấy lỗi khoảng 20 chỗ, phục hồi sau mỗi lỗi.

## Tìm được: năm chỗ test không bắt (đã bổ sung trong `HaiNhanhTests.cs`)

| Lỗi cấy mà test cũ vẫn xanh | Test thêm |
| --- | --- |
| Bỏ bước quét DLL ở bản không chính thức (obj / out cũ mang cấu hình) | `BuiltAddin_…`: `-PackageOnly` trên DLL thật, cả hai chiều |
| `build.ps1` không đưa `-ExpectedFile` cho script kiểm | `BuildScript_Official_AsksTheCheckToCompare…` |
| Bỏ file dấu `server-config.stamp` | `BuiltAddin_…`: cùng đường dẫn, nội dung mới, ngày sửa cũ |
| Job `publish` trên `main` vẫn trả tên bản thử (main đỏ) | `TheMainRun_NeverExpectsTheTrialInstaller…` (chạy thật đoạn lệnh trong `ci.yml`) |
| Bước thử ký trên `main` không truyền `-Official` (main đỏ) | cùng bài trên (kiểm chữ) |

Không sửa, tắt hay nới bài test nào đang có; chỉ thêm đoạn vào `BuiltAddin_…`, thêm hai bài và một hàm trợ giúp.

## Còn lại (nhẹ, không sửa)

- Bản chính thức bị từ chối: `build.ps1` xoá `out/` và `obj` / `bin` của Device, nhưng bản chép `AIchatREVIT.Device.dll` trong
  `bin/` của project khác (Chat.Core, Chat, Addin) còn mang giá trị. CI không tải lên; máy riêng dọn bằng `git clean`. Lời chú
  thích "delete everything that was built with those values" nói quá.
- Bấm huỷ lần chạy `main` giữa lúc build: khối dọn có thể không chạy, bước lưu `always()` có thể tải lên `out/` chưa kiểm, file
  tạm còn trong `RUNNER_TEMP` (suy luận, chưa thử).
- So chuỗi `==` trong điều kiện của GitHub không phân biệt hoa thường (theo hiểu biết, chưa thử): nhánh tên `Main` chạy tay với
  `full` sẽ vào bước chính thức; `build.ps1` so đúng hoa thường nên dừng, không ra gì.
- Bản đủ của `rvt/…-gop` và của `main` cùng tên artifact `AIchatREVIT-Setup-<commit>`; nếu `main` trỏ đúng commit đã chạy ở
  `rvt/` thì hai file trùng tên, một bản chưa nối. Chỉ lấy từ lần chạy của `main` và đối chiếu dấu vân tay (mục 8.4).
- Test `BuiltAddin_…` gọi `dotnet build` lúc đang chạy bộ test: thêm tải CPU trên máy CI (nguy cơ, chưa thấy đỏ).
- Hướng dẫn mục 4.2 còn ghi "gửi tớ"; nay việc cần làm là đặt vào Secrets (mục 8.1). Không sai, chỉ cũ.

## Chưa kiểm được

- Windows PowerShell 5.1; bộ cài (ISCC), thử cài, thử ký, PDF, ảnh, job `publish`: chỉ lần chạy đủ trên Windows.
- **Riêng đường của `main`** (bước chính thức, Secrets bị che trong log, điều kiện bỏ bản thử, `publish` không có bản thử):
  lần chạy đủ trên nhánh `rvt/…` cũng không đi qua; chỉ lần đẩy `main` đầu tiên mới kiểm được.
- Revit thật, máy chủ thật.

## CI

Lần `51969320941` @ `65617ce` (đẩy đầu, mức thường) **xanh**: test Node; build Revit 2024; net48 6409 / 6409 và 3 / 3 bài
`Flaky`. 27 bài `HaiNhanhTests` đều chạy và đạt trên Windows (bài build thật project Device: 23 giây). Các bước của lần chạy đủ
và bước chính thức của `main` hiện "skipped" (đúng phạm vi, chưa kiểm).

Sau bài test này đã đổi tên artifact của `main` (xem `hai-nhanh.md`, mục cuối).
