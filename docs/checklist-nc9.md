# Checklist thử tay đợt nâng cấp N9: ký số bộ cài

**Chưa chạy trên Revit thật, chưa ký bằng chứng thư thật.** Thread làm trên máy cloud Linux: kiểm được bằng test và CI
(Windows), không mở được Revit, không có chứng thư. Hướng dẫn mua và đưa chứng thư vào: `docs/nang-cap/ky-so.md`.

## Phần A — làm ngay, chưa cần chứng thư

1. Trang Actions của repo → lần chạy CI của nhánh có N9 → bước **Build bốn đời Revit, chạy test, đóng gói bộ cài**.
   **Phải thấy** dòng `NOT SIGNED (chua ky): no certificate configured …` ở mục `== 4b. Code signing (optional)` và dòng
   `NOT SIGNED (chua ky): the installer has no digital signature.` ở mục `== 5. Installer`.
2. Bước **Chuẩn bị chứng thư ký số (chỉ khi có secret)**: **phải thấy** `No signing secret … NOT SIGNED (chua ky).`
3. Bước cuối **Thử bước ký bằng chứng thư tự ký**: **phải thấy** bốn dòng `== SIGNTEST no secret: …`,
   `== SIGNTEST signed with the self-signed test certificate: …`, `== SIGNTEST edge cases: wrong password refused …`
   (thêm ở bước test N9: sai mật khẩu, Windows PowerShell 5.1, thư mục tên lạ) và
   `== SIGNTEST cleanup: test certificate removed: True`. Không được thấy mật khẩu nào trong log (GitHub che bằng `***`).
4. Tải artifact `AIchatREVIT-Setup-<commit>`, chuột phải file cài → **Properties**: **không có** thẻ Digital
   Signatures (chưa ký). Cài như các lần trước (SmartScreen vẫn cảnh báo, Revit vẫn hỏi "Unsigned Add-In"): mọi thứ khác
   phải y như trước N9.

## Phần B — khi đã có chứng thư (sau khi mua)

Làm theo cách A (USB token, máy Windows của cậu) hoặc cách B (secret trong repo) ở mục 5 của `docs/nang-cap/ky-so.md`.
Cách A chạy bằng `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -PackageOnly -RequireInstaller` (gõ
thẳng `./build.ps1` thì Windows thường chặn). Cách A với Windows PowerShell 5.1 chỉ thử được trên CI bằng chứng thư tự ký
`.pfx`; ký bằng USB token qua dấu vân tay (`AICHAT_SIGN_CERT_SHA1`) **chưa thử**, ghi lại token có hỏi PIN mấy lần.

1. Log của `build.ps1` có dòng `signed: AIchatREVIT.Addin.dll (status Valid)` (cùng các DLL khác) cho mỗi đời, và dòng
   `SIGNED: …AIchatREVIT-Setup-<phiên bản>.exe (status Valid, signer CN=<tên của cậu> …)`.
2. Chuột phải file cài → **Properties** → **Digital Signatures**: có một chữ ký, "Name of signer" là tên trên chứng thư,
   "Timestamp" có ngày giờ (không để trống). Chọn chữ ký → **Details**: "This digital signature is OK."
3. Chạy file cài: SmartScreen hiện **tên của cậu** ở dòng người phát hành, không còn "Unknown publisher" (có thể vẫn hỏi
   "Run anyway" một thời gian với chứng thư mới, xem mục 1 của `ky-so.md`). Cài cho một đời Revit.
4. Trình gỡ cài đặt `%LocalAppData%\Programs\AIchatREVIT\unins000.exe`: Properties → Digital Signatures có chữ ký như
   bước 2.
5. `%AppData%\Autodesk\Revit\Addins\<đời>\AIchatREVIT\AIchatREVIT.Addin.dll` (và các `AIchatREVIT.*.dll` khác): có chữ
   ký như bước 2.
6. Mở Revit đời vừa cài: hộp **Security - Unsigned Add-In** không còn. Nếu Revit hỏi có tin người phát hành không: ghi lại
   đúng chữ trên hộp và nút đã bấm, rồi mở lại Revit lần nữa xem có hỏi lại không. Khung chat mở và trả lời như thường.
7. Gỡ cài đặt từ **Settings → Apps**: không có cảnh báo lạ; skill `You` / `Admin`, nhật ký, cài đặt vẫn còn (như cũ).

Báo lại tớ: kết quả từng bước, đời Revit đã thử, chữ trên hộp của Revit ở bước 6 (nếu có).
