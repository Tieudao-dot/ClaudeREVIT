# Sửa lỗi trang "Dữ liệu add-in gửi cho chủ plugin" của bộ cài và bản cài thử

Nhánh `rvt/bc-fix-trang-du-lieu`, tách từ `rvt/test-toan-bo`. Ngày 10/12/2026. Chưa thử trên Windows thật ở 125 / 150 / 200%;
CI Windows chỉ cài im lặng (không hiện trang).

## 1. Lỗi và nguyên nhân

Chủ dự án thử trên Windows thật: khung chữ của trang cao gần hết cửa sổ, ô "Tôi đồng ý" nằm ngoài vùng hiện, nút Tiếp mờ
nên không cài được (Tab + Space cũng không tích được vì ô nằm ngoài cửa sổ).

Nguyên nhân (đọc `installer/AIchatREVIT.iss`, `CreateDataPage`): trang tạo bằng `CreateOutputMsgMemoPage`. Inno Setup đặt
ô chữ (`RichEditViewer`) bắt đầu DƯỚI dòng giới thiệu `DataPageSubCaption` (dòng dài, xuống nhiều dòng; càng nhiều khi tỷ
lệ Windows / cỡ chữ lớn). Mã cũ gán `RichEditViewer.Height := SurfaceHeight - ScaleY(32)`, tức bỏ qua `Top` của ô chữ, nên
đáy ô chữ = `Top + SurfaceHeight - 32` vượt đáy vùng nội dung khi `Top` > 32 đơn vị; ô tích đặt dưới đáy ô chữ nên rơi ra
ngoài cửa sổ. Giả thuyết "tỷ lệ > 100% làm thành phần chiếm nhiều chỗ" đúng một phần: tỷ lệ lớn làm dòng giới thiệu cao hơn
nên `Top` lớn hơn; nhưng gốc là công thức chiều cao, nên lỗi có thể xảy ra cả ở 100% với phông lớn.

## 2. Đã sửa

- `CreateDataPage`: ô tích đặt SÁT ĐÁY vùng nội dung (`Top := SurfaceHeight - Height`, neo `akBottom`); ô chữ kết thúc phía
  trên ô tích, tính từ `Top` thật của nó (`Height := ô tích.Top - ScaleY(8) - ô chữ.Top`); ô chữ có thanh cuộn nên chữ dài
  vẫn đọc được. Lời văn và hành vi giữ nguyên (Tiếp mờ tới khi tích; cài im lặng bỏ qua trang).
- Rà các trang tuỳ biến khác: trang Claude Code (`CreateClaudePage`) xếp các control nối tiếp từ dưới câu giải thích và
  đều dùng `ScaleX` / `ScaleY`; không cùng lỗi. Rủi ro còn lại: ở tỷ lệ rất lớn, câu giải thích dài có thể đẩy dòng trạng thái
  xuống sát đáy (không ảnh hưởng nút Tiếp). Trang chọn đời Revit dùng chiều cao do Inno tính, có thanh cuộn.

## 3. Test mới (`tests/AIchatREVIT.Tests/InstallerTests.cs`, chạy được trên Linux / CI)

- `CustomPages_UseNoHardPixelSizes_ThatBreakAtLargeWindowsScaling`: mọi dòng gán `Top / Left / Width / Height` trong `[Code]`
  không được có số pixel cứng ngoài `ScaleX` / `ScaleY` (số 0 thì được).
- `DataPage_AgreeCheckBoxIsPinnedToThePageBottom_AndTheTextBoxEndsAboveIt`: ô tích sát đáy, ô chữ kết thúc phía trên ô tích
  tính từ `Top`, cấm quay về công thức cũ.
- Hai test của bản thử (mục 4).

Chưa làm được: bước đo vị trí control thật trong `test-installer.ps1` (cần hiện cửa sổ cài và UI Automation ở nhiều tỷ lệ,
trên máy CI không ổn định); thay bằng test tĩnh ở trên. Ba tỷ lệ 125 / 150 / 200% cần chủ dự án thử tay (mục 6).

## 4. Bản cài THỬ không có quản lý thiết bị (chủ dự án dặn thêm 10/12/2026)

Chỉ để thử, không phát hành. Chọn cách rẻ, đổi lại được: một cờ Inno `NoDevice`, mặc định TẮT.

- `installer/AIchatREVIT.iss`: biên dịch với `/DNoDevice=1` thì (a) không tạo trang "Dữ liệu add-in gửi cho chủ plugin"
  (không có ô "Tôi đồng ý"), (b) không báo "đã gỡ" cho máy chủ quản lý khi gỡ cài đặt, (c) tên file thêm hậu tố `-thu`. Mọi
  thứ khác giữ nguyên (nhiều đời Revit, skill mẫu, cài từng người dùng, trang Claude Code, hướng dẫn). Không có cờ thì bộ cài
  đầy đủ như cũ.
- Add-in: không đổi mã. Bản build hiện để trống `WebAppUrl` / `PublicKeyJson` trong
  `src/AIchatREVIT.Device/DeviceServerSettings.cs`, nên add-in đã "chưa nối máy chủ": không hỏi máy chủ, không kiểm khoá
  hay hạn dùng, không có bước kích hoạt, không gửi gì lên Sheet (đường có sẵn, không viết lại phần bảo mật). Màn hình đồng ý
  riêng tư lần chạy đầu của add-in giữ nguyên.
- `build.ps1 -TrialInstaller` (tuỳ chọn, sau bản chính thức, sau `check-package.ps1`): biên dịch thêm
  `out/installer-thu/AIchatREVIT-Setup-<ver>-thu.exe`; thư mục riêng để các bước tìm `out/installer/AIchatREVIT-Setup-*.exe`
  vẫn chỉ thấy bản chính thức. Báo lỗi và dừng nếu `DeviceServerSettings.cs` đã điền link hay khoá (bản thử phải là bản chưa
  nối). Không ghi `latest.json` cho bản thử.
- `.github/workflows/ci.yml` (chỉ ba chỗ): bước build thêm `-TrialInstaller`; thêm bước "Thử cài bản cài thử" (cài im lặng,
  cài đè, gỡ, cài lại, như bản đầy đủ nhưng không có tài khoản thường; `test-installer.ps1 -NoDevice` đòi trình gỡ KHÔNG có bước báo "đã gỡ" thay cho đòi nó bỏ qua file lỗi như bản đầy đủ); thêm artifact riêng `AIchatREVIT-SetupThu-<commit>`
  (`out/installer-thu/*.exe`) bên cạnh `AIchatREVIT-Setup-<commit>`. Các bước và test của bản chính thức giữ nguyên.
- Tắt / bật: bỏ `-TrialInstaller` (và hai bước CI trên) là không còn bản thử; bản chính thức không bị ảnh hưởng. Muốn quay về
  bản đầy đủ khi thử xong: cài lại bằng `AIchatREVIT-Setup-<ver>.exe` (cùng mã ứng dụng nên cài đè được, không mất skill `You`).
- Kiểm tự động bản thử: `TrialInstaller_NoDeviceFlag_IsOffByDefault_AndOnlyRemovesTheDevicePieces`,
  `TrialInstaller_BuildAndCi_KeepTheOfficialInstallerAndChecksIntact`; `check-package.ps1` (file cấm) chạy trước khi dựng
  cả hai bản; bước thử cài của CI chạy trên bản thử.

## 5. Build và test

Xem mục "Kết quả" cuối file (điền sau khi CI xong).

## 6. Chủ dự án thử tay

1. Bản đầy đủ (artifact `AIchatREVIT-Setup-<commit>`): chạy bộ cài, đi tới trang "Dữ liệu add-in gửi cho chủ plugin". Phải
   thấy khung chữ có thanh cuộn và ô "Tôi đồng ý" ngay dưới khung, trong cửa sổ; Tiếp mờ tới khi tích. Lặp ở Windows 100%,
   125%, 150%, 200% (Settings > Display > Scale; đăng xuất / đăng nhập lại) và với cỡ chữ lớn (Accessibility > Text size).
2. Bản thử (artifact `AIchatREVIT-SetupThu-<commit>`): chạy bộ cài; không có trang dữ liệu, Tiếp bấm được; cài xong mở Revit,
   khung chat báo "chưa nối máy chủ quản lý" (không cần kích hoạt), vẫn chat / vẽ bình thường; gỡ cài đặt không treo.
