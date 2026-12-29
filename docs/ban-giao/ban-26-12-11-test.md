# Test độc lập: đường `main` của bản 26.12.11

29/12/2026. Agent chưa viết phần nào. Xuất phát `rvt/ban-26-12-11-gop-test` @ `4a02835` (chưa đẩy).

**Kết luận: ĐẠT phần dựng lại được trên máy cloud.** Không tìm ra lỗi mã; không sửa mã. Đường `main` thật vẫn chỉ kiểm được
trên CI Windows.

## Dựng lại đường `main`

Link và khoá công khai giả tự sinh; không đọc Secrets. `script.google.com` và `script.googleusercontent.com` trỏ về chính máy
(mount namespace riêng) trong lúc build và chạy thử.

1. `build.ps1 -Official -RequireInstaller -SkipTests` (pwsh, bản clone tạm, `GITHUB_REF=refs/heads/main`): bốn đời đạt, cả bốn
   in cùng dấu vân tay khoá giả, `out/setup-key/` đủ ba file, bộ cài có `/DNeedKey` biên dịch bằng ISCC 6.7.1.
2. `test-installer.ps1 -OfficialBuild:$true` chạy **thật** trong wine 9 (PowerShell 7.4.6, wine-mono 9.0, nên chương trình phụ
   đã nối chạy được): **RESULT: all checks passed**. Gồm 0, 0b, 1–7, 9, 10a–10d, 11.
   - 0b: mã 7, không ghi gì, nhật ký có `local = NEED_KEY`, dòng thiếu `/KEYCAI`, đúng một câu hỏi.
   - 11: chương trình phụ trong `out/setup-key` (không có file `.config`) trả `NEED_KEY`, cả khi còn file trạng thái rác của
     kịch bản 5.
   - File hosts được trả về đúng nội dung cũ, kể cả ở một lần chạy bị ném lỗi giữa chừng.
3. Sau đó `mark-unverified` rồi `-Restore`, `build.ps1 -PackageOnly -Official` (đường của bước thử ký): đạt.
4. Build lại dự án dùng `AIchatREVIT.Device` mà không có cấu hình (như ảnh giao diện, PDF sau bước build chính thức): DLL mới
   không còn cấu hình máy chủ.
5. `dotnet test` net10.0 với `GITHUB_ACTIONS=true`, `GITHUB_REF=refs/heads/main`: 6510 / 6510. `node --test`: 206 / 206.

Chỗ phải giả trong wine: `Get-CimInstance` (hàm rỗng), `dotnet` (chương trình phụ giả build sẵn trên Linux), chương trình chủ
PowerShell tự viết (console của `pwsh.exe` không chạy trong wine).

## Soi theo ràng buộc

- (a) Máy build không gọi máy chủ thật: bộ cài chính thức chỉ chạy ở 0b (câu `local`), chương trình phụ ở 11 cũng `local`;
  `CheckLocal` không gọi mạng. Test .NET, ảnh giao diện, PDF không dùng cấu hình đã nhúng. Quên `-OfficialBuild` thì không kịch
  bản nào truyền `/KEYCAI` cho file thật, nên vẫn không gọi mạng (suy từ mã, không chạy).
- (b) Mọi kịch bản vẫn chạy, trên cùng `PackageRoot` và số bản; mục 10 chạy.
- (c), (d): đạt như mục 2.

## Chỉ kiểm được trên `main` thật

Kịch bản 8 (tài khoản thường; wine không có `net user`); `Get-CimInstance`; file hosts chặn được trên Windows thật (wine không
đọc hosts của nó, ở đây chặn ở tầng Linux); .NET Framework thật thay wine-mono; PowerShell 7 của runner; hai Secrets thật và dấu
vân tay `8A13-B222-9250-20C9`; ký số (không có chứng thư).

## Ghi nhận, không sửa

- Trên máy riêng mà diệt virus cấm sửa file hosts thì bài thử cài đỏ (dừng an toàn, chưa cài gì).
