# Bàn giao: đợt cải thiện UX, bước 1a (nhóm E, máy chủ và phần Device)

Nhánh `rvt/ux-may-chu`, tách từ `origin/rvt/m-test-tong` (`eea8532`), đã gộp `origin/rvt/quy-tac-lam-viec` (không có gì mới để gộp). Người làm: agent triển khai bước 1a. Ngày 10/12/2026.

## Đã làm gì

**Máy chủ (`server/apps-script/`)**
- Phong bì có chữ ký, phần `may`, thêm hai trường, có ở **mọi** trạng thái (máy chờ duyệt, bị khóa, hết hạn cũng cần liên hệ):
  - `lienHe`: `{ "ten", "so" }` hoặc `null` (cả hai ô trống). Một dòng, bỏ ký tự điều khiển và ký tự đảo chiều, tối đa 60 điểm mã mỗi chuỗi (`CAU_HINH.lienHe`).
  - `phienBanMoiNhat`: chuỗi `x.y.z` (bỏ chữ `v` đầu) hoặc `null`; dạng khác (`0.2`, `1.2.3.4`, `0.2.0-thu1`, chữ) thì `null`.
- Trang Tổng quan có thêm hai ô **Tên liên hệ** và **Zalo / số điện thoại** (dựng bằng "Kiểm tra máy chủ", ô cũ giữ nguyên). Phiên bản mới nhất dùng ô **Bản mới nhất** sẵn có (xem "Quyết định tự chọn").
- `docs/quan-ly-thiet-bi/giao-thuc.md` (mục 5, 5.1, 8): bảng trường mới, quy tắc "chữ để hiện" (không vào lời gửi Claude, không link, không markdown), cách add-in nhớ khi mất mạng.
- `docs/quan-ly-thiet-bi/huong-dan-chu-du-an.md` (mục 10.2): ba ô, dặn dán mã mới, chạy Kiểm tra máy chủ, triển khai **Phiên bản mới** (không "Triển khai mới").
- `server/apps-script/mot-file/MayChu.js` sinh lại bằng `tao-mot-file.js`.
- Test mới `server/apps-script/test/lien-he.test.js` (6 ca); sửa `thu-vien.test.js`, `sheet.test.js` cho khóa mới. Giá trị trong test đều là giá trị giả; không có số điện thoại hay tên thật trong mã.

**Add-in (`src/AIchatREVIT.Device/`, chỉ project này)**
- `DeviceContact.cs` (mới): `DeviceContactInfo` (Name, Phone, đã làm sạch), `VersionComparison` + `VersionState` (`Unknown` / `Latest` / `NewerAvailable`; bản mới nhất phải đúng `x.y.z`, bản đang cài so bằng `DeviceVersion.Compare`).
- `DeviceReply.cs`: `MachineRecord.Contact`, `ContactReported`, `LatestVersion`, `LatestVersionReported`; trường sai kiểu thì bỏ, không làm hỏng phong bì.
- `DeviceStateStore.cs`: `DeviceState` nhớ `LastContactName`, `LastContactPhone`, `LastLatestVersion` (ghi khi nhận phong bì hoặc mã ngoại tuyến **có trường**, kể cả `null`; không có trường thì giữ). Khi đọc lại file, chữ đi qua cùng bộ làm sạch và giới hạn.
- `DeviceStatus.cs`: `DeviceStatus.Contact`, `DeviceStatus.Version` (luôn có), `DeviceStatus.ExpiredAtUtc` (khi `Kind == Expired`). `DeviceEvaluator.Evaluate` có thêm tham số tùy chọn `installedVersion`; `DeviceService.Status` truyền `Machine.AddinVersion` (số phiên bản của assembly). Hành vi chặn lượt, Đăng xuất giữ nguyên (không sửa).
- `DeviceLimits.cs`: `ContactNameMaxCodePoints = 60`, `ContactPhoneMaxCodePoints = 60`.
- Test mới `tests/AIchatREVIT.Tests/Device/DeviceContactTests.cs` (khoảng 27 ca gồm theory): mọi trạng thái, hết hạn, mất mạng, máy chủ cũ, xóa ô, mở lại Revit, làm sạch, so phiên bản, trường sai kiểu.

## Lệnh chạy lại

```
export DOTNET_ROOT=/opt/dotnet-ms/usr/share/dotnet DOTNET_CLI_TELEMETRY_OPTOUT=1
node server/apps-script/test/tao-mot-file.js
node --test "server/apps-script/test/*.test.js"
dotnet test tests/AIchatREVIT.Tests -c Release -p:EnableWindowsTargeting=true
dotnet build tests/AIchatREVIT.Tests -c Release -p:EnableWindowsTargeting=true -p:AllTestFrameworks=true
dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024 -p:EnableWindowsTargeting=true   # rồi 2025, 2026, 2027
```

## Kết quả

- Node: 146 / 146 đạt. `dotnet test` net10.0: 2.831 / 2.831 đạt (gồm `ProjectNameTests`).
- Biên dịch đủ ba nền của project test (net48, net8.0, net10.0) và Addin bốn đời Revit: đạt.
- Máy cloud: cài .NET SDK 10.0.405 từ gói `.deb` chính thức của `packages.microsoft.com` vào `/opt/dotnet-ms` (như ghi ở `chuoi-cloud.md`).

## Con số chờ chủ dự án duyệt

| Số | Dùng ở | Khách thấy gì | Vì sao đề xuất |
| --- | --- | --- | --- |
| Tên liên hệ tối đa 60 điểm mã | `CAU_HINH.lienHe.doDaiTen`, `DeviceLimits.ContactNameMaxCodePoints` | tên ở lời chào và thẻ hết thời hạn | đủ cho tên và chức danh, không làm thẻ tràn dòng |
| Zalo / số điện thoại tối đa 60 điểm mã | `CAU_HINH.lienHe.doDaiSo`, `DeviceLimits.ContactPhoneMaxCodePoints` | dòng liên hệ | đủ cho số kèm ghi chú ngắn (vd "Zalo 09…") |

Hai chỗ (máy chủ, add-in) phải bằng nhau; test `lien-he.test.js` (cắt ở 60) và `DeviceContactTests` kiểm từng bên.

## Quyết định tự chọn

1. **Dùng lại ô "Bản mới nhất"** của trang Tổng quan cho `phienBanMoiNhat` thay vì thêm ô thứ ba trùng nghĩa (ô này đã tự điền từ latest.json và đang quyết định thẻ "Có phiên bản X"; hai ô lệch nhau sẽ gây rối). Ô có thêm ghi chú "dạng x.y.z". Chủ dự án vẫn chỉ phải điền thêm hai ô.
2. **`lienHe` / `phienBanMoiNhat` nằm trong `may`**, không ở tầng ngoài phong bì: đã nằm trong phần ký, và quy tắc lưu "chỉ khi `may` khác null" giữ nguyên.
3. **Nhớ liên hệ riêng ngoài phong bì đã lưu** (thay vì chỉ dựa vào phong bì cuối): để mã ngoại tuyến cũ hay máy chủ cũ không làm mất liên hệ. Chữ này không ký nhưng chỉ để hiện và được làm sạch lại khi đọc; sửa file không mở khóa được gì.
4. Chữ sai kiểu coi như "máy chủ không báo" (giữ bản nhớ) chứ không coi là xóa.
5. Lý do hết hạn: dùng `DeviceStatusKind.Expired` có sẵn, thêm `ExpiredAtUtc` để thẻ ghi ngày; không đổi hành vi chặn.

## Chưa kiểm được

- Chưa chạy trên Apps Script thật, chưa thử Sheet thật (test dùng bản giả của dịch vụ Google); chủ dự án cần dán mã mới, chạy Kiểm tra máy chủ, điền hai ô, triển khai **Phiên bản mới**.
- Chưa có giao diện dùng các thứ này (bước sau: thẻ chào, thẻ hết hạn); chưa thử trên Revit thật.
- Test net48 / net8.0 chỉ kiểm biên dịch trên máy cloud (không có runtime), chạy thật trên CI.
- Không sinh lại `server/apps-script/test/mau/phong-bi-mau.json` (khóa thử đổi mỗi lần sinh, test C# ghim dấu vân tay khóa cũ); mẫu chưa có hai trường mới, test mới tự dựng phong bì.
- CI: chờ chủ dự án xem.
