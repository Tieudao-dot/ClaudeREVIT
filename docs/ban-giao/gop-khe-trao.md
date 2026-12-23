# Đóng khe "kiểm đường dẫn rồi mới mở": thư viện family và xuất file

Nhánh `rvt/tmda-gop-khe-trao`, xuất phát `8c7d63b`. **Vào bản 26.12.6** (chủ dự án đổi lại 23/12, trước đó là "tách khe tráo
file ra, không vào 26.12.5"); chủ dự án thử trên Revit 2024 trước khi đưa khách. Kết quả CI Windows: `gop-khe-trao-test.md`.
Chưa chạy trên Revit thật.

## Cách làm

- Toàn bộ việc "giữ" ở **một file**: `src/AIchatREVIT.Tools.Core/Files/PathPin.cs`.
  **Gỡ ở bản kế (nếu Revit không chịu): đổi đúng dòng `private static readonly bool Holding = true;` thành `false`.**
  Khi đó chỉ thôi khoá; các bước kiểm (lối tắt, vị trí thật, kiểm lại sau khi Revit làm, tạo Excel) vẫn chạy. Lời "keeps
  the file open for reading only" / "keeps the export folder locked" (`LibraryErrors.WhileHeld`, `ExportErrors.WhileHeld`)
  khi đó sai, nên sửa theo; vài test khoá (chỉ Windows) sẽ đỏ, đúng ý chúng. Không có công tắc cho khách hay trợ lý.
- Windows: tay cầm xin quyền đọc dữ liệu, không chia sẻ quyền xoá. File chỉ chia sẻ đọc; thư mục chia sẻ đọc và ghi.
  Giữ từng chặng từ thư mục gốc; hỏi `GetFinalPathNameByHandle` và kiểm không lối tắt **sau** khi giữ. Không được thì
  thử lại cả vòng trong 300 ms rồi từ chối, không quay về đường cũ.
- Nạp family: sau khi khách đồng ý, trong Transaction: giữ `.rfa` (và `.txt` danh mục nếu nạp theo loại), kiểm lại cỡ /
  đời, gọi Revit, kiểm lại mọi chặng; sai thì rollback.
- Xuất: tạo thư mục từng chặng khi chặng trên đang giữ; giữ cả chuỗi trong lúc ghi; thêm một file rỗng `~xxxxxxxx.tmp`
  (tự mất khi đóng) để thư mục không rỗng, vì thư mục rỗng đổi thành junction tại chỗ được mà chế độ chia sẻ không cản.
  Trước mỗi lần ghi: không có lối tắt đặt sẵn trong thư mục. Sau khi ghi: mỗi file mới nằm trong thư mục đang giữ,
  không phải lối tắt, chỉ có một tên (hardlink).
- Excel add-in tự ghi: `CREATE_NEW` + `OPEN_REPARSE_POINT` (không tạo xuyên lối tắt), kiểm vị trí thật của tay cầm
  trước khi ghi byte nào.
- Liệt kê thư viện và đọc đời file lúc tìm cũng giữ (một lần, không thử lại).
- `RealPaths` chuyển xuống `Tools.Core` (`DiskPaths`); `Chat.Core/Projects/RealPaths` chỉ chuyển tiếp, không đổi hành vi.
  `SafePaths` không sửa.
- Revit nhận đường dẫn như trước. Chỉ khi phía trên thư mục gốc có lối tắt, hay là ổ `subst`, thì nhận vị trí thật.

## Ổ mạng, thư mục không khoá được

| Trường hợp | Trước | Nay |
| --- | --- | --- |
| Thư viện trên `\\máy\…` hoặc ổ mạng gán chữ | Chặn | Chặn (không đổi) |
| Documents là `\\máy\…` | Chặn | Chặn (không đổi) |
| Documents trên ổ mạng gán chữ (H:) | Cho | Cho nếu giữ được và Windows trả vị trí thật; **không thì TỪ CHỐI** (mới). Máy chủ Windows thường được; NAS, WebDAV, ổ ảo chưa biết |
| Ổ ảo / RAM disk không trả được vị trí thật | Cho | **Từ chối** (mới) |
| `.rfa` đang bị chương trình khác mở để **ghi** (đồng bộ OneDrive, trình sửa) | Cho | **Từ chối** (mới), kèm lý do |
| Thư mục đang bị chương trình khác mở để đổi tên / xoá | Cho | **Từ chối** sau 300 ms (mới) |
| OneDrive trên máy (không đang ghi) | Cho | Cho (chưa thử) |

## Số đo (Linux, Revit giả chậm 0–2 ms trước khi mở file; 2 lượt, "trước" = `8c7d63b`)

| Bài (300 lần gọi, tìm: 900) | Lọt trước | Lọt sau | Số lần tráo |
| --- | --- | --- | --- |
| Nạp family, tráo file | 33, 30 | 17, 12 | 3.000–5.800 |
| Nạp family, tráo thư mục | 32, 50 | 31, 23 | 6.400–15.000 |
| Tìm family, tráo thư mục | 0, 0 | 0, 0 | 380–550 |
| Xuất PDF, tráo thư mục | 0, 0 | 0, 0 | 1.500–2.400 |
| Xuất Excel, tráo thư mục | 0, 0 | 0, 0 | 1.300–2.700 |

Đọc đúng số: **trên Linux đường nạp family vẫn lọt** (không có khoá, Revit mở theo đường dẫn). Ba dòng 0 → 0 nghĩa là
phép đo ngẫu nhiên này không chạm được khe đó ở cả bản cũ, không phải bằng chứng đã đóng. Khi không chậm, bản cũ lọt
15 (file) và 24 (thư mục) / 300, khớp số đo trước đây. Bảo đảm chỉ có trên Windows và **chưa được chạy**: CI phải xanh
ở `PinRaceTests` (đòi 0 lọt) và `PathPinTests` (đòi đổi tên / xoá / thay đều thất bại).

Bài tất định (tráo đúng lúc Revit đang làm): nạp family bản cũ báo thành công với nội dung bên ngoài; bản mới rollback và
báo lỗi (Linux). Xuất PDF cả hai bản đều báo lỗi, nhưng trên Linux file vẫn đã ghi ra ngoài.

## Còn hở (kể cả trên Windows)

- Trong lúc `Document.Export` đang chạy, chương trình cùng người dùng có thể đặt lối tắt / hardlink đúng tên file Revit
  sắp ghi: add-in chỉ phát hiện sau (báo lỗi), không ngăn. Chỉ ngăn được nếu giữ sẵn file đích, mà chưa biết trình xuất
  của Revit có chịu ghi đè file đang bị giữ không.
- Không dùng thư mục tạm tên ngẫu nhiên: không cản được kẻ đang theo dõi thư mục, lại làm đường dẫn dài thêm và đổi cách
  xuất.
- Tạo lối tắt ngay tại chỗ trên chính file đang giữ cần quyền tạo symlink và mã riêng; không cản.
- Nút "Thư mục xuất": Explorer đọc thư mục sau khi add-in đã nhả.
- Đổi ổ mạng gán chữ sang máy khác giữa lúc xuất.
- Linux: không có khoá nào; trường hợp Excel bị từ chối có thể để lại file rỗng 0 byte ngoài thư mục (Windows không tới
  được đây).
- Đĩa đầy / Revit lỗi giữa chừng: file dở trong thư mục xuất vẫn như trước (add-in không xoá).

## Chỗ khác cùng kiểu kiểm-rồi-mở (rà nhanh, KHÔNG sửa)

| Chỗ | Gốc cho phép | Ai tráo được | Hậu quả | Mức |
| --- | --- | --- | --- | --- |
| `ViewImageTools.Capture`: kiểm lối tắt rồi `ReadAllBytes` ảnh PNG | thư mục chụp ngẫu nhiên trong `%LocalAppData%\AIchatREVIT\tmp` | chương trình cùng người dùng đang theo dõi | một file PNG khác (≤ giới hạn cỡ) được gửi cho trợ lý | Thấp–vừa |
| `ViewImageTools.DeleteFolder` / dọn thư mục cũ | `tmp\` | như trên | xoá file ngoài thư mục nếu tráo đúng lúc dọn | Thấp–vừa |
| `IImageConsent`: kiểm lối tắt rồi ghi / đọc file công tắc | `%AppData%` của add-in | như trên | ghi file nhỏ sai chỗ; đọc sai công tắc | Thấp |
| `SkillFileStore`: `PassesThroughLink` rồi đọc / ghi / xoá skill | thư mục skill `You`, `Admin` | chương trình cùng người dùng; đồng bộ | đọc file ngoài làm skill (`Admin` còn chữ ký chặn), xoá nhầm | Thấp–vừa |
| `AttachmentLoader`, `TableFileReader`, `SkillImporter` | file khách tự chọn, không có gốc | — | đọc đúng file khách trỏ, kể cả qua lối tắt | Không phải khe |
| Xuất cuộc trò chuyện, `SupportBundle` (`.tmp` rồi `Move`) | nơi khách chọn trong hộp lưu | chương trình cùng người dùng | ghi đè / ghi sai chỗ file khách đang lưu | Thấp |
| `ClaudeLocalDataCleaner`: kiểm lối tắt rồi gọi lệnh dọn | thư mục làm việc trong `%LocalAppData%` | chương trình cùng người dùng | lệnh dọn chạy trên đường dẫn đã đổi hướng | Thấp |
| `CommandLog`, các kho cài đặt / lịch sử / thiết bị | thư mục của add-in | chương trình cùng người dùng | ghi sai chỗ dữ liệu của add-in | Thấp |

## Giới hạn đã biết của 26.12.6

Mọi chỗ trong bảng trên, trừ dòng "Không phải khe", vẫn kiểm đường dẫn rồi mới mở. Chủ dự án chốt 23/12 "Để đợt sau
(Recommended)". Các chỗ này nằm trong thư mục riêng của người dùng Windows hoặc nơi khách tự chọn lưu; muốn tráo phải là chương trình
chạy bằng chính tài khoản của khách, vốn đã đọc / xoá được các file đó. Đánh giá bằng đọc mã, chưa thử phá.

## Việc đợt sau

1. `ViewImageTools`: giữ thư mục chụp và đọc ảnh qua tay cầm đã kiểm; khi dọn cũng giữ rồi mới xoá (làm trước, vì ảnh được gửi đi).
2. `SkillFileStore`: đọc, ghi, xoá skill qua tay cầm đã kiểm.

Cả hai dùng lại `PathPin.cs`. Các dòng mức Thấp: chưa có kế hoạch sửa.

## Quyết định tự chọn

- Trên mạng giữ đường dẫn theo chữ ổ khi đưa Revit (không đổi sang `\\máy\…`), để không làm hỏng trình xuất.
- Lúc tìm family không thử lại khi không giữ được (tránh Revit đứng), file đó hiện "không đọc được đời".
- Cả `.txt` danh mục loại cũng giữ; danh mục là lối tắt thì nay từ chối.

## Chưa kiểm được

Mọi hành vi Windows: khoá thật, Revit `LoadFamily` / `Export` khi đang giữ, `.rfa` Revit mở với chế độ chia sẻ nào, ổ
mạng, OneDrive, đường dẫn dài trên net48, nút "Thư mục xuất". Test net48 / net8.0 chỉ biên dịch trên máy cloud.
