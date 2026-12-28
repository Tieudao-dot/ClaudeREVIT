# Test độc lập: nhập key lúc cài đặt (chặng 4)

28/12/2026. Agent chưa viết phần nào của việc này. Xuất phát `rvt/key-cai-dat` @ `5189d2f`. Kết quả: **ĐẠT phần thử được
trên máy Linux**, sau khi sửa một lỗi hiển thị. Chưa có lần chạy CI, chưa thử trên Windows thật, máy chủ Google thật.

## Lỗi tìm được và đã sửa

Trang key không còn số liên hệ (khách không biết hỏi ai):

| Trạng thái | Trước | Sau (ghép câu đã duyệt, không viết câu mới) |
| --- | --- | --- |
| Chưa gửi được email, rồi nhập key sai | chỉ còn "Key không đúng." | câu "Chưa gửi được thông báo… Hãy liên hệ …" nằm ở chỗ hướng dẫn, còn nguyên |
| Mất mạng hay máy chủ chưa sẵn sàng, rồi dán mã ngoại tuyến sai | chỉ còn câu lỗi mã | câu có số của lần trước được chuyển lên chỗ hướng dẫn |
| Máy chủ bận (lần hỏi đầu) | chỉ có câu "đang bận" | thêm "Máy chủ quản lý chưa sẵn sàng. Liên hệ …" |
| Không đọc được mã máy, chưa nối máy chủ (lỗi đóng gói) | không có số | thêm "Không kiểm tra được key trên máy này…" / "Máy chủ quản lý chưa sẵn sàng…" |
| Đã gửi từ trước mà Nhật ký máy chủ không còn | chỉ có mã máy và ô key | coi là "Yêu cầu đã được gửi trước đó." kèm hướng dẫn (`SetupKey.cs`) |

Kèm một chỉnh hình thức: nút "Thử lại" đứng vào chỗ "Gửi lại yêu cầu" khi nút đó ẩn (trước đứng lơ lửng giữa trang).

## Bộ cài đã được biên dịch và chạy thử

Inno Setup 6.7.1 (đúng bản CI dùng; gói NuGet `Tools.InnoSetup`, chỉ để thử, không vào repo) chạy bằng wine:

- bản chính thức (`/DNeedKey`), bản thường và `-thu` đều biên dịch được;
- `build.ps1 -Official -SkipTests` (pwsh, link và khoá giả, đặt biến môi trường như CI trên `main`): build bốn đời, nhúng
  cấu hình đúng chỗ; chương trình phụ build lại không mang cấu hình; không đóng gói được trên Linux nên gọi ISCC riêng;
- chạy bộ cài thật trên wine với chương trình phụ giả viết bằng C: bấm qua từng trang, chụp ảnh các trạng thái đã gửi, đã
  gửi trước đó, không gửi được email, không mạng, bận, bị khoá, không đọc được mã máy, chương trình phụ hỏng; nút Chép mã
  máy, Gửi lại, Thử lại (được duyệt thì tự sang trang kế); trước khi tích đồng ý không có lời gọi nào;
- cài im lặng: thiếu key, sai key, chương trình phụ hỏng hay trả mã lạ → mã thoát 7, không ghi gì, thiếu key thì chỉ hỏi
  tại chỗ; đúng key → cài; cài đè không gọi chương trình phụ; bản thường không đụng chương trình phụ;
- chương trình phụ thật không chạy được (wine không có .NET) → `HELPER`, mã thoát 7, không cài gì;
- thư mục chương trình phụ giả chỉ có `.exe` (đúng như CI): bộ cài lấy DLL từ `out/Revit2024`, chạy được.

## Đối chiếu kế hoạch

Bảng 1.3 và bảng mục 3 của `ke-hoach.md`: khớp từng dòng ở mã, test và (phần bộ cài) lần chạy trên wine. Máy chủ: chạy
đúng mã 1.1.0 ở `afd5f9f`, hai việc mới trả `VIEC_LA` không kèm mã máy, nonce → "Máy chủ quản lý chưa sẵn sàng".
`mot-file/MayChu.js` sinh lại không đổi.

## Kiểm

| Việc | Kết quả |
| --- | --- |
| `dotnet test` net10.0 | 6502 / 6502 (trước khi sửa: 6500 / 6500) |
| Biên dịch test ba nền, add-in bốn đời, chương trình phụ thật và giả | 0 lỗi |
| `node --test` máy chủ | 206 / 206 |
| Cú pháp `build.ps1`, `read-contact.ps1`, `test-installer.ps1` | 0 lỗi, toàn ASCII |
| Cấy 18 lỗi (cổng, đồng ý, đóng gói, giấy chứng nhận, máy chủ) | test bắt cả 18 |

Hai bài canh đã nới được siết lại: `Setup_InstallsPerUser_WithoutAdminRights` đòi đúng nguyên lời gọi `Exec`, chỉ nằm
trong `RunKeyHelper` của khối `NeedKey`; `Files_CopyEachRevitFolderRecursively_WithoutFileNames` đòi đúng khối ba dòng đứng
đầu `[Files]`, phần còn lại canh như cũ.

## Còn lại (không sửa)

- Máy chỉ còn giấy chứng nhận cài (chưa mở add-in) mà sau đó bị Disabled: gỡ rồi cài lại không hỏi máy chủ, vẫn cài được;
  add-in vẫn khoá. Đúng thiết kế "có giấy thì không hỏi", ghi để chủ dự án biết.
- Cài bản `-thu` (cùng AppId) rồi cài bản chính thức: coi là cài đè, không hỏi key.
- `/KEYCAI=` nằm trong log bộ cài (đã ghi ở bàn giao chặng 3).
- Trang dữ liệu của bộ cài còn ghi "cửa sổ Giới thiệu" (câu có từ trước; add-in nay là mục Giới thiệu trong Cài đặt). Câu
  khách thấy nên không tự sửa.

## Chưa kiểm được

Windows thật (wine khác Windows: phóng to 125 / 150 %, phông, phần mềm diệt virus); chương trình phụ net48 chạy thật trên
.NET Framework; `test-installer.ps1` trên CI; bước `build.ps1` đóng gói bằng ISCC trên Windows PowerShell; máy chủ Google
thật; Revit thật.
