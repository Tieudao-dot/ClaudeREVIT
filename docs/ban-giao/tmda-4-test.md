# Test độc lập TM4: giao diện thư mục dự án

Nhánh `rvt/tmda-4-giao-dien-test`, tách từ `86df86c`. **Chưa chạy trên Windows, Revit hay Claude Code thật; XAML chưa dựng
lên lần nào.**

## Lỗi tìm được và đã sửa

Test ở `ProjectPanelHardeningTests.cs`; 14 bài đỏ trước khi sửa.

| # | Khách gặp gì | Sửa |
| --- | --- | --- |
| 1 | Ý từ tài liệu mang chữ vô hình ngoài mặt phẳng cơ bản (chữ "tag") lọt vào file quy tắc: khách không thấy, trợ lý đọc được | `ProjectIdeas.OneLine` bỏ cả cặp surrogate vô hình |
| 2 | Bản trong thư mục có chữ ẩn / đảo chiều: thẻ lệch và "Xem trước" không cho thấy | Hiện thành "�" (chỉ khi hiện; nội dung ghi không đổi) |
| 3 | Quy tắc đang chọn trên thẻ ý bị xoá: thẻ lặng lẽ chuyển sang quy tắc đầu tiên | Chuyển sang "Tạo quy tắc mới", chưa đặt tên thì chưa bấm được |
| 4 | Đổi tên dự án khi thẻ còn mở: thẻ vẫn ghi tên cũ | Thẻ ý, thẻ lệch, thẻ "Lưu thành" đổi tên theo |
| 5 | Bấm "Xem, sửa" rồi chọn dự án khác ngay: quy tắc dự án cũ mở ra dưới tên dự án mới | Bỏ kết quả đọc khi đã đổi dự án |
| 6 | Đang gõ dở mà bấm "Tạo quy tắc" hay "Xem, sửa" quy tắc khác: mất chữ | Chặn, báo lưu hoặc đóng trước |
| 7 | Gõ tiếp trong lúc đang lưu (ổ mạng chậm): ô sửa đóng, mất phần gõ thêm | Giữ ô sửa, lưu tiếp được |
| 8 | Bảng tự sang dự án khác (tạo trùng thư mục) mà danh sách nhập / câu hỏi xoá của dự án trước còn đó, bấm là ghi vào dự án trước | Bỏ cả hai khi dự án đang chọn đổi |
| 9 | File trong thư mục quá lớn hoặc không phải chữ: thẻ hiện ô trống, "Giữ bản trong AIchatREVIT" ghi đè file khách chưa được xem | Nói rõ không xem được; tắt "Lấy bản trong thư mục" |
| 10 | "Để sau" rồi đổi qua lại hai file Revit: thẻ hiện lại mỗi lần | Nhớ trong phiên đúng hai bản đó; mở bảng hay chọn dự án thì hiện lại, bản đổi thì hỏi lại |
| 11 | Chọn "Giữ bản trong AIchatREVIT": ô sửa bị khoá "Lưu" mà không nói vì sao | Chỉ khoá khi lấy bản thư mục, kèm câu giải thích |
| 12 | Kết quả kiểm cũ tới muộn dựng lại thẻ cũ, mất dòng "Quy tắc vừa đổi tiếp" | Bỏ kết quả cũ, giữ dòng báo cho lần kiểm sau |
| 13 | Nút "Gắn vào dự án" bấm lúc bảng đang bận: không có gì xảy ra | Nút mờ đi khi bận |
| 14 | Công tắc không lưu được khi bảng đóng: tự bật lại, không báo | Ghi lý do ở dòng kết quả |

## Sau ảnh CI của `86df86c` (ba cảnh 40, 41, 42, sáng và tối)

- Khung 240 px, cỡ 100 %: nút thư mục làm "Cuộc mới" bị cắt (cần 51 px, còn 31). Sửa: khoảng cách giữa các nút trên thanh
  6 → 2 px (`CR.ToolbarGap`, bốn nút) và đệm nút thư mục 6 → 4 px (`CR.ToolbarIconPadding`, nút rộng khoảng 24 px). Được
  thêm đúng khoảng 20 px theo tính toán, **sát ngưỡng: phải xem lại ảnh CI của bản này**.
- Thẻ ý: tên quy tắc mới điền sẵn; nút mờ thì có dòng nói còn thiếu gì.
- "Để sau", "Gỡ khỏi danh sách", "Xem hai bản" dùng đúng `CR.TextButton`, cùng kiểu nút "Đóng" của Trợ giúp: để nguyên.
- Gộp `origin/rvt/on-dinh-3-test` @ `e9ebd9b` (4 file test).

## Soi lại bản sửa các điểm nhỏ (`687a3ad`)

- Sửa 1 lỗi: Revit bận đúng lúc xin đọc tiếp bằng con trỏ, khi có file bị loại vì quá giới hạn: lần xin lại làm các file đó
  biến mất khỏi bảng cuối. Nay trả việc đọc về như trước khi hỏi (`ProjectBusyReviewTests`).
- Khung đóng, hết giờ, Dừng, "Không đọc", lỗi quá giờ từ chính thẻ: vẫn là từ chối, không thành "bận" (test).
- Để lại: bỏ gắn file giữa chuỗi "Lưu thành" rồi lưu thành tiếp thì vẫn hỏi theo dự án của file đầu (chỉ là câu hỏi, không
  tự gắn). Esc đóng ô chọn trước: chỉ đọc mã, chưa chạy WPF.

## Đã kiểm bằng test

- Lỗi 1–14 ở trên.
- Đổi view trong cùng file 100 lần: không có việc nền nào (đột biến thì đỏ).
- Lõi treo (`realPath` không trả lời): mở bảng, tạo dự án, đổi file, `Offer`, đóng khung chat đều trả về ngay (đột biến gọi
  đĩa trên luồng giao diện thì đỏ).
- Mọi `Binding` của `ProjectArea`, `ProjectPanelView`, `ProjectButton` trỏ tới thuộc tính có thật; TwoWay đều có setter
  (đột biến thì đỏ). Khoá theme: đã có `UiHygieneTests.EveryThemeKeyUsed_Exists` quét mọi XAML.

## Chỉ đọc mã (chưa có test)

- `ProjectHost.cs`, `HistoryHost.cs`: danh tính cũ lấy từ bộ nhớ trước khi đọc lại khi "Lưu thành"; chỉ đi tiếp khi
  `Status` thành công; phần quyết định nằm ở `OnSavedAs` (đã có test). Lưu thành huỷ, tách file (Detach), file chưa lưu:
  không hỏi. Save As Central: đổi loại danh tính nên sẽ hỏi. Thứ tự sự kiện thật của Revit chưa biết.
- Gỡ đăng ký sự kiện khi tắt: `HistoryHost.Stop`.
- Không đường nào để trợ lý ghi quy tắc, gắn, tick: `Offer` chỉ dựng thẻ; mọi lệnh ghi nằm sau `RelayCommand`.
- `WpfProjectFolderPicker`: CLSID, hai IID, thứ tự vtable `IFileDialog` (tới `GetResult`) và `IShellItem`, `FOS_PICKFOLDERS`
  0x20, `FOS_FORCEFILESYSTEM` 0x40, `SIGDN_FILESYSPATH` 0x80058000 đều khớp header `ShObjIdl.h` / `ShObjIdl_core.h` của
  Windows SDK 10.0.14393.0 (bản chép trên GitHub `tpn/winsdk-10`; learn.microsoft.com bị mạng của phiên chặn). COM được
  giải phóng; huỷ trả null. Chưa chạy.

## Sửa thêm sau test (người viết TM4)

Test ở `ProjectPanelLeftoverTests.cs` (8 bài, đỏ trước khi sửa; phần cần thuộc tính / kiểu mới chạy đỏ với bản khung rỗng).

| Điểm | Sửa |
| --- | --- |
| Hộp chọn thư mục không mở được | Một câu ở bảng; bấm Huỷ vẫn im lặng. Thêm `FOS_NOCHANGEDIR`; giải phóng item cả khi lỗi (hai việc này là WPF / COM thuần, **không có test**) |
| "Lưu thành" hai lần liền | Hỏi cho cả file sau cùng (thẻ xếp lần lượt), theo dự án của file đầu; đã bấm "Không gắn" cho file giữa thì không hỏi theo chuỗi đó nữa |
| Xoá quy tắc / gỡ dự án khi đang sửa dở | Câu hỏi thêm dòng nói chữ chưa lưu sẽ mất, kể cả gõ sau khi câu hỏi đã hiện |
| Ký tự ẩn trong ô sửa | Một dòng đếm số ký tự ẩn (cùng bộ nhận với thẻ lệch), không tự xoá |
| Sửa thẻ ý lúc đang ghi | Khoá thẻ (view model bỏ qua thay đổi; XAML làm mờ phần nhập) |
| Esc khi ô chọn của thẻ ý đang xổ | **Không sửa:** đọc mã thấy `OnPanePreviewKeyDown` → `TryCloseMenus` → `OpenComboBox` đã đóng ô chọn trước và đánh dấu đã xử lý, nên không Dừng, không đóng bảng. Chưa chạy trên Windows |
| TM3: Revit bận quá 5 giây lúc xin đọc | Trợ lý nhận câu "chưa hiện được thẻ, Revit đang bận", xin lại được trong lượt; không đọc gì. `ProjectHost.PaneShown` ném lại `TimeoutException` (phần này **chỉ đọc mã**) |

## Để lại, chưa sửa

- **Khung 240 px, cỡ chữ lớn:** xem mục "Sau ảnh CI". Ở 115 % trở lên "Cuộc mới" vẫn bị cắt (trước TM4 cũng bị cắt ở
  cỡ lớn).
- Xin đọc tiếp bằng con trỏ mà Revit bận: lần xin lại không còn ghi các file đã bị bỏ vì quá giới hạn một tin.

## CI `2817a66` đỏ một bài ngoài phần này

CI 51173449368: hai nền đạt 4922/4922, net10.0 4922/4923, đỏ `ClaudeCodeBackendTests.ToolSteps_AFailedResultIsMarkedFailed_…` (Claude
Code giả không khởi động được sau 10 giây). Đo trên 2 nhân, mỗi lượt chạy cả bộ, cộng phần chậm quá 0,4 giây của các bài ngoài phần
dự án:

| Lượt | Tổng chậm (giây) |
| --- | --- |
| Đủ bài, ba lượt | 17,4; 10,9; 15,1 |
| Bỏ hết bài của phần dự án, hai lượt | 16,7; 15,6 |
| Đủ bài, mở sẵn 40 luồng nền, ba lượt | 7,7; 9,1; 8,4 |

Kết luận: không do bài của phần dự án mà do tổng tải. Thêm `tests/AIchatREVIT.Tests/TestThreadPool.cs` (chỉ test, không đụng `src`).
Chưa tái hiện được đúng bài đỏ trên máy cloud, nên đây là cách sửa hợp lý nhất chứ chưa phải nguyên nhân đã chứng minh.

## Quyết định tự chọn (chờ chủ dự án xem)

- Mở sẵn 40 luồng nền cho bộ test. Rủi ro: có thể che lỗi nghẽn luồng nền thật của add-in. Bỏ thì xoá một file.

0. Thu khoảng cách thanh nút cho mọi nút trên thanh (đổi ở `RevitTheme.cs`).
1. Lỗi 10: "Để sau" chỉ nhớ trong phiên, hiện lại khi mở bảng hay chọn dự án.
2. Lỗi 9: vẫn cho "Giữ bản trong AIchatREVIT" (tên nút đã nói ghi đè), chỉ thêm câu báo.
3. Lỗi 2: dùng "�" để đánh dấu chữ ẩn.

## Câu chữ chờ duyệt

| Chỗ hiện | Câu |
| --- | --- |
| Nút thư mục: tên cho trình đọc màn hình | Dự án |
| Nút thư mục: rê chuột | Thư mục dự án và quy tắc dự án |
| Bảng: tiêu đề | Dự án |
| Bảng và dòng kết quả: nút đóng | Đóng |
| Bảng: chưa có dự án | Chưa có dự án nào. Tạo dự án mới ở bên dưới. |
| Bảng: mục tạo | Tạo dự án mới |
| Bảng: ô tên | Tên |
| Bảng: nút | Chọn thư mục |
| Bảng: dưới ô tên | Chưa chọn thư mục |
| Bảng: nút | Tạo |
| Bảng: đang tạo | Đang kiểm tra thư mục… (có thể mất tới một phút) |
| Bảng: đang chạy việc khác | Đang làm… |
| Dòng dự án: trạng thái thư mục | Đang kiểm tra |
| Dòng dự án: trạng thái thư mục | Mở được |
| Dự án đang chọn: nút | Gắn file Revit đang mở vào dự án này |
| Dự án đang chọn: nút | Bỏ gắn file Revit đang mở |
| Dự án đang chọn: file chưa lưu | Lưu file Revit trước rồi mới gắn được. |
| Dự án đang chọn: không có file | Chưa có file Revit nào đang mở. |
| Dự án đang chọn: nút | Đổi tên |
| Dự án đang chọn: nút | Gỡ khỏi danh sách |
| Câu hỏi lại: nút | Đồng ý |
| Câu hỏi lại: nút | Thôi |
| Bảng: nút khi danh sách hỏng | Lấy lại danh sách bản liền trước |
| Câu hỏi lại: lấy bản liền trước | Lấy lại danh sách dự án của lần lưu liền trước? Bản hỏng được để riêng, mình không xoá. |
| Bảng: mục quy tắc | Quy tắc dự án |
| Bảng: chưa có quy tắc | Dự án này chưa có quy tắc. |
| Quy tắc: nút | Tạo quy tắc |
| Quy tắc: nút | Tìm file quy tắc trong thư mục |
| Quy tắc: nút | Xem, sửa |
| Quy tắc: nút | Xoá |
| Quy tắc: ô tick | Bật |
| Quy tắc: nút khi thư mục mất file | Ghi lại vào thư mục |
| Ô sửa và thẻ ý: nhãn tên | Tên quy tắc |
| Ô sửa: nhãn | Nội dung |
| Ô sửa: nút | Lưu |
| Ô sửa: nút | Đóng, không lưu |
| Ô sửa: nút | Mở lại bản mới |
| Bảng: quy tắc đã đổi khi đang sửa | Quy tắc vừa đổi từ lúc bạn mở. Bản bạn đang gõ chưa được lưu: chép chữ cần giữ, rồi mở lại bản mới. |
| Bảng: đang gõ dở mà bấm việc khác (đổi lời ở bản test) | Bạn lưu hoặc đóng quy tắc đang sửa trước rồi làm tiếp. |
| Nhập file: tiêu đề | Thư mục đã có file quy tắc. Bạn muốn nhập file nào? |
| Nhập file: nút | Nhập file đã chọn |
| Nhập file: nút | Không nhập |
| Nhập file: nút | Xem trước |
| Bảng: không có file để nhập | Không thấy file quy tắc nào chưa nhập trong thư mục. |
| Dòng "Dự án": công tắc | Áp dụng quy tắc dự án |
| Thẻ ý: hướng dẫn | Tick ý bạn muốn đưa vào quy tắc. Sửa được chữ trước khi thêm. |
| Thẻ ý: nhãn ô chọn | Thêm vào |
| Thẻ ý: mục chọn | Tạo quy tắc mới |
| Thẻ ý: tên điền sẵn của quy tắc mới (MỚI ở bản test) | Quy tắc dự án |
| Thẻ ý: dưới nút đang mờ (MỚI) | Tick ít nhất một ý để thêm. |
| Thẻ ý: dưới nút đang mờ (MỚI) | Đặt tên cho quy tắc mới để thêm. |
| Thẻ ý: quy tắc đang chọn bị xoá (MỚI) | Quy tắc bạn chọn không còn. Bạn chọn lại nơi thêm. |
| Thẻ ý: nút | Thêm vào quy tắc |
| Thẻ ý: nút | Bỏ qua |
| Thẻ lệch: tiêu đề | Quy tắc trong thư mục đã đổi |
| Thẻ lệch: nút | Xem hai bản |
| Thẻ lệch: nhãn | Bản trong AIchatREVIT (đang dùng) |
| Thẻ lệch: nhãn | Bản trong thư mục dự án |
| Thẻ lệch: nút | Giữ bản trong AIchatREVIT (ghi đè file trong thư mục) |
| Thẻ lệch: nút | Lấy bản trong thư mục |
| Thẻ lệch: nút | Để sau |
| Thẻ lệch: bản đổi tiếp | Quy tắc vừa đổi tiếp. Bạn xem lại bản mới rồi chọn. |
| Thẻ lệch và dòng quy tắc: bản add-in hỏng | Bản trong AIchatREVIT bị mất hoặc hỏng. |
| Thẻ lệch: không xem được bản thư mục (MỚI ở bản test) | (Mình không xem được bản trong thư mục: file quá lớn hoặc không phải chữ. Bạn mở file đó ra xem trước khi chọn.) |
| Thẻ "Lưu thành": nút | Gắn vào dự án |
| Thẻ "Lưu thành": nút | Không gắn |
| Dòng dự án trong danh sách | N file Revit đã gắn |
| Dự án đang chọn: file thuộc dự án khác | File đang mở thuộc dự án «tên». |
| Dòng trên khung chat | Dự án: tên |
| Bảng: tạo xong | Đã tạo dự án «tên». |
| Câu hỏi lại: gỡ | Gỡ dự án «tên» khỏi danh sách? Mình không xoá gì trong thư mục dự án. |
| Câu hỏi lại: xoá quy tắc | Xoá quy tắc «tên»? Mình xoá bản trong AIchatREVIT, còn file trong thư mục dự án vẫn giữ nguyên. |
| Ô sửa: đếm chữ | N / 40.000 ký tự |
| Bảng: lưu xong | Đã lưu quy tắc «tên». |
| Dòng kết quả | Mình đã cập nhật bản trong thư mục dự án của quy tắc «tên». |
| Thẻ ý: tiêu đề | Các ý rút ra (dự án «tên») |
| Dòng kết quả | Đã thêm N ý vào quy tắc «tên». |
| Thẻ lệch: dòng tên | Quy tắc «quy tắc», dự án «dự án». |
| Thẻ "Lưu thành": câu hỏi | Bạn vừa lưu thành file «file». Gắn file mới này vào dự án «tên» luôn không? |
| Dòng kết quả | Đã gắn «file» vào dự án «tên». |
| Thẻ ý: nguồn (câu của TM3) | Nguồn: tên-file, trang; kiểm lại số liệu với bản gốc |
| Lỗi: StoreDamaged | Danh sách dự án bị hỏng, hoặc do bản AIchatREVIT mới hơn ghi. Mình không ghi đè. Lấy lại bản liền trước nếu có nút, hoặc cài bản mới nhất. |
| Lỗi: StoreUnavailable | Mình không đọc, ghi được dữ liệu dự án của AIchatREVIT. Bạn đóng chương trình đang giữ file, kiểm ổ đĩa rồi thử lại. |
| Lỗi: StoreBusy | Một phiên Revit khác đang ghi dữ liệu dự án. Bạn chờ một chút rồi thử lại. |
| Lỗi: NameEmpty | Chưa có tên. Bạn gõ tên rồi thử lại. |
| Lỗi: NameInvalid | Tên này không đặt làm tên file được. Bạn bỏ các ký tự < > : " / \ \| ? * và dấu chấm ở cuối. |
| Lỗi: NameTaken | Đã có quy tắc trùng tên. Bạn chọn tên khác. |
| Lỗi: FolderInvalid | Đường dẫn thư mục này không dùng được. Bạn chọn lại bằng nút Chọn thư mục. |
| Lỗi: FolderUnavailable | Mình không mở được thư mục (đã bị chuyển, xoá, hoặc ổ mạng không trả lời). Bạn kiểm kết nối rồi thử lại, hoặc chọn thư mục khác. |
| Lỗi: FolderIsLink | Thư mục này là lối tắt. Bạn chọn thẳng thư mục thật. |
| Lỗi: FolderIsCloudSynced | Thư mục nằm trong OneDrive hoặc ổ đồng bộ đám mây, mình chưa hỗ trợ. Bạn chép hồ sơ ra một thư mục thường rồi chọn thư mục đó. |
| Lỗi: FolderIsDriveRoot | Không chọn cả ổ đĩa hay cả ổ chung được. Bạn chọn một thư mục cụ thể bên trong. |
| Lỗi: FolderUnresolved | Windows không cho biết vị trí thật của thư mục này, nên mình không nhận. Bạn chọn thư mục ở ổ khác. |
| Lỗi: FolderInUse | Thư mục này đã thuộc một dự án khác. Mình đã mở dự án đó trong danh sách. |
| Lỗi: NothingToRestore | Không có bản liền trước để lấy lại. |
| Lỗi: TooManyProjects | Đã đủ 50 dự án. Bạn gỡ bớt dự án cũ rồi tạo lại. |
| Lỗi: ProjectNotFound | Dự án này không còn trong danh sách. |
| Lỗi: FileNotSaved | Lưu file Revit trước rồi mới gắn được. |
| Lỗi: FileAlreadyBound | File này đã thuộc dự án khác. Bạn mở dự án đó và bỏ gắn trước. |
| Lỗi: TooManyRules | Mỗi dự án tối đa 10 file quy tắc. Bạn gộp bớt rồi thử lại. |
| Lỗi: RuleNotFound | Quy tắc này không còn. |
| Lỗi: RuleTooLong | Quy tắc dài quá 40.000 ký tự. Bạn rút gọn hoặc tách thành file khác. |
| Lỗi: RuleDamaged | Bản quy tắc bị mất hoặc hỏng. Bạn lấy lại từ thư mục dự án hoặc tạo lại. |
| Lỗi: RuleChanged | Quy tắc vừa đổi từ lúc bạn xem. Bạn xem lại bản mới rồi làm lại. |
| Lỗi: mã chưa có câu riêng | Mình chưa làm được việc này (mã N). Bạn thử lại. |
| Tình trạng quy tắc: Missing | Trong thư mục không còn file này. |
| Tình trạng quy tắc: Stale | Bản trong thư mục đang cũ. |
| Tình trạng quy tắc: Changed | Bản trong thư mục đã đổi. |
| Tình trạng quy tắc: Unavailable | Chưa vào được thư mục dự án; mình vẫn dùng bản trong AIchatREVIT. |
| Tình trạng quy tắc: Unsafe | Thư mục con AIchatREVIT có lối tắt, mình không ghi vào đó. |
| Tình trạng quy tắc: CloudSynced | Thư mục con nằm trong ổ đồng bộ đám mây, mình không ghi vào đó. |
| Tình trạng quy tắc: khác | Chưa rõ tình trạng file trong thư mục. |
| Trợ giúp | Dự án: gắn file Revit với thư mục hồ sơ, đọc tài liệu rồi giữ quy tắc chung cho cả dự án (bấm nút hình thư mục). |
| Bảng: hộp chọn thư mục không mở được (MỚI) | Mình không mở được hộp chọn thư mục của Windows. Bạn bấm lại; nếu vẫn không được thì đóng hộp thoại đang mở hoặc khởi động lại Revit. |
| Câu hỏi lại: thêm dòng khi đang sửa dở (MỚI) | Chữ bạn đang sửa mà chưa lưu sẽ mất. |
| Ô sửa: có ký tự ẩn (MỚI) | Quy tắc này có N ký tự ẩn (không thấy trên màn hình, trợ lý vẫn đọc được). Mình không tự xoá; bạn gõ lại đoạn nghi ngờ nếu không chắc. |
