# Quyền tính năng theo máy: "Thư mục dự án" (kế hoạch, chặng 1)

Chủ dự án yêu cầu 26/12/2026: "Phần tính năng liên quan đến thư mục dự án tạo page riêng có thể bật tắt để cấp quyền
sử dụng tính năng đó cho từng thiết bị". Kế hoạch viết trước khi có mã (đã làm ở chặng 2, `../ban-giao/quyen-tinh-nang.md`). Mã nền: `rvt/tu-dong` @ `a6fecef` (bản 26.12.9).
Các điểm chờ duyệt ở `cho-duyet.md`.

**Chủ dự án chốt 26/12/2026** (nút bấm, luồng chính chuyển lại): (a) "Mặc định tắt" cho máy mới / chưa tick, chỉ áp dụng
bản có quản lý thiết bị, bản thử dùng được như nay; (b) "Ẩn hẳn nút thư mục"; dự án và quy tắc đã tạo không bị xoá,
cấp lại là dùng tiếp.

## 0. Ba điều cần biết trước

1. **Khoá chỉ có tác dụng ở bản add-in đã nối máy chủ quản lý.** Trong repo, `DeviceServerSettings.cs` còn trống (chưa
   nối), và mọi bộ cài thử đã gửi (26.12.3 đến 26.12.9) không nối. Các bản đó dùng được Thư mục dự án, không hỏi ai.
2. **Vướng có sẵn, sẽ gặp ngay khi điền link và khoá công khai:** bộ cài thử "-thu" và bộ cài đầy đủ dùng chung một
   file add-in. `build.ps1` (khoảng dòng 373) dừng với lỗi nếu cấu hình máy chủ đã điền mà còn `-TrialInstaller`, và
   `ci.yml` luôn truyền cờ đó. Điền xong thì CI đỏ và không còn bản "-thu". Sửa chỗ này là đụng bộ cài và CI, không nằm
   trong việc này; cần chủ dự án chọn (`cho-duyet.md`, C7).
3. **Vẽ shop đi theo khoá** (đề xuất), vì 19 lệnh vẽ shop chỉ bật khi file đang mở thuộc một dự án (`cho-duyet.md`, C3).

## 1. Phạm vi khoá (đề xuất)

| # | Phần trong mã | Khoá? | Vì sao |
| --- | --- | --- | --- |
| 1 | Nút thư mục và bảng "Dự án" (tạo, gắn, gỡ, đổi tên, khôi phục danh sách) | Có | Cửa vào của tính năng |
| 2 | Dòng "Dự án: …", công tắc "Áp dụng quy tắc dự án" | Có | Thuộc tính năng |
| 3 | Quy tắc dự án: xem, sửa, tắt, nhập từ thư mục, thẻ "Quy tắc trong thư mục đã đổi" | Có | Thuộc tính năng; khoá thì không ghi gì vào thư mục của khách |
| 4 | Áp quy tắc vào lượt chat (dòng mục lục kèm lời gửi; chặn lệnh vẽ tới khi trợ lý đọc quy tắc) | Có (đề xuất, C4) | Hệ quả: file thuộc dự án vẽ **không theo quy tắc** |
| 5 | Bốn lệnh `list_project_files`, `read_project_files`, `propose_project_ideas`, `read_project_rules` | Có | Lõi của tính năng |
| 6 | Đọc Word, Excel, CSV, TXT, PDF, góp ý PDF, CAD, file Revit khác (chương trình phụ, mở ngầm) | Có, tự theo số 5 | Chỉ đi qua `read_project_files` |
| 7 | Thẻ "Các ý rút ra", thẻ hỏi "Lưu thành" gắn file mới | Có | Thuộc tính năng |
| 8 | Gói vẽ shop: 19 lệnh và bước `run_steps` của gói, gồm danh sách tờ, sổ trình duyệt (`projects\shop\`) | **Có (đề xuất)** | Điều kiện bật gói là "file thuộc dự án"; số liệu nằm theo dự án |
| 9 | Nâng cấp của vẽ shop vào lệnh lõi (`create_views`, `create_dimensions`, `tag_elements`) | Không | Là lệnh lõi, không cần dự án |
| 10 | Nút đính kèm file ở ô nhập (ảnh, Word) | Không | Đường đọc riêng, khách tự chọn từng file, không dùng thư mục dự án |
| 11 | Skill vẽ, lịch sử chat, thư mục xuất file, thư viện family | Không | Không liên quan thư mục dự án |
| 12 | Dòng "Dự án: …" trong bảng Trợ giúp (`ChatTexts.HelpCanDoLines`) | Ẩn | Lộ tính năng và nút đã ẩn |
| 13 | Cụm "đọc file trong thư mục dự án" trong câu cảnh báo bật "Tự động" | Bỏ cụm đó khi khoá | Lộ tính năng; câu đã duyệt 25/12 nên bản rút cần duyệt (mục 2 của `cho-duyet.md`) |

## 2. Máy chủ (Google Sheet, Apps Script)

### 2.1. Trang "Tính năng" (tên chờ duyệt)

| Mã máy | Tên máy | Thư mục dự án | Ghi chú |
| --- | --- | --- | --- |
| máy chủ điền | máy chủ điền | **ô tick, chủ dự án bấm** | chủ dự án gõ |

- Cấu hình ở `CauHinh.js`: tên trang, cột, và danh sách `tinhNang: [{ khoa: 'thuMucDuAn', tieuDe: 'Thư mục dự án',
  macDinh: false }]`. `macDinh` là **chỗ duy nhất** quyết điểm (a). Thêm tính năng sau này là thêm một mục và một cột.
- Cột tìm theo chữ tiêu đề như trang Thiết bị: chủ dự án sắp xếp, chèn cột riêng được.
- Dòng được thêm khi máy được thêm vào trang Thiết bị (xin kích hoạt, nhập key, mã ngoại tuyến), với ô tick theo
  `macDinh`. `dungSheet` / "Kiểm tra máy chủ" dựng trang và bổ sung dòng cho máy đã có; dòng đã có không bị sửa ô tick
  hay Ghi chú. Chạy lại nhiều lần không mất gì.
- **Ô tick chỉ chèn vào đúng dòng được thêm**, không chèn cả cột: chèn cả cột làm mọi dòng trống thành `FALSE`, trang
  "đầy" và dòng mới rơi xuống cuối.
- Chỉ ô tick thật (`true`) mới là được cấp. Chữ gõ tay khác là không. Nhiều dòng cùng mã máy: một dòng chưa tick là
  không cấp (cùng chiều với "một dòng Disabled là khoá"). Không có dòng: theo `macDinh`.
- Tên máy cập nhật khi máy chủ ghi tên mới vào trang Thiết bị.
- `khiSuaO`: sửa trang này thì ghi Nhật ký "Đổi quyền tính năng".
- `banMayChu` lên `1.1.0`; sinh lại `mot-file/MayChu.js`.

### 2.2. Giao thức (viết vào `giao-thuc.md` trước khi viết mã)

`may` của phong bì thêm một trường:

```json
"tinhNang": { "thuMucDuAn": true }
```

- Máy `active`: đối tượng; máy khác: `null`. Đi cả trong mã ngoại tuyến (dài thêm khoảng 60 ký tự).
- Không đổi số `v`. **Add-in cũ bỏ qua trường lạ:** đã kiểm bằng đọc mã (`DeviceReply.ParseMachine` đọc theo tên khoá;
  `giao-thuc.md` mục 4.1 bước 6); chặng 2 thêm test.
- **Add-in mới gặp máy chủ cũ (không có trường):** coi là **chưa được cấp**. Đề xuất chặt vì chưa khách nào dùng bản
  đã nối máy chủ, nên không ai mất quyền; chủ dự án cập nhật máy chủ trước khi phát bản add-in mới. Trường sai kiểu:
  cũng là chưa cấp, không làm hỏng phong bì.

## 3. Add-in

### 3.1. Nguồn quyền (một chỗ)

- `AIchatREVIT.Device`: `MachineRecord` đọc trường mới; `DeviceStatus.ProjectFolderAllowed`, tính trong
  `DeviceEvaluator`:

  | Tình trạng | Được dùng |
  | --- | --- |
  | Chưa nối máy chủ (bản trong repo, bản "-thu") | Có (như hiện nay) |
  | Active | Theo phong bì |
  | Mọi tình trạng khác (chờ duyệt, khoá, hết hạn, quá 7 ngày không hỏi được, đồng hồ lùi, dữ liệu sai) | Không |

- Chỉ phong bì đã kiểm chữ ký và đúng mã máy (đường đang có). Không file cấu hình, skill, tham số lệnh hay lời trợ lý
  nào đổi được. File `thiet-bi` chỉ lưu phong bì có chữ ký, sửa tay là hỏng chữ ký.

### 3.2. Chốt chặn trong mã

`ProjectSession` nhận thêm một hàm "được dùng không" (mặc định luôn được, để test cũ không đổi).
`ProjectSession.ActiveProject()` trả null khi không được: một chỗ này tắt bốn lệnh dự án (biến khỏi `tools/list`, gọi
thẳng cũng bị từ chối), dòng mục lục quy tắc, chặn "đọc quy tắc trước", gói vẽ shop và kho dữ liệu shop.

Các chỗ phải chặn riêng vì không đi qua hàm đó:

1. Giao diện: nút thư mục (`ProjectButton`) và cả vùng `ProjectArea` (dòng "Dự án:", công tắc "Áp dụng quy tắc dự
   án", bảng, thẻ ý, thẻ lệch quy tắc, thẻ "Lưu thành", dòng kết quả) ẩn hẳn. `ProjectPanelViewModel` dùng thẳng
   `ProjectStore` nên cũng chặn: không tạo / gắn / sửa, không kiểm thư mục nền, không ghi gì. Bảng đang mở lúc bị tắt
   thì đóng.
2. Bảng Trợ giúp và câu cảnh báo "Tự động" (mục 1, số 12 và 13).
3. Câu từ chối lệnh dự án và lệnh vẽ shop (tiếng Anh, trợ lý đọc): nói chức năng không có trên máy này, dặn không nhắc
   nút "Dự án".
4. Lời dặn server của gói (`PackInstructions.HowToEnable`, dựng một lần lúc mở Revit) luôn bảo "bấm nút Dự án". Khi máy
   bị khoá, `ProjectChatBackend` kèm một dòng "[Added by the add-in]" vào lời gửi: không gợi ý thư mục dự án, nút "Dự
   án" hay lệnh vẽ shop; khách hỏi (ví dụ gõ "kiểm tra thư mục dự án") thì trả lời là máy này không có chức năng đó.
   Đây là lời dặn, không phải chốt: trợ lý vẫn có thể nói sai, nhưng không lệnh nào chạy được. Không đổi mô tả lệnh,
   không đụng ngân sách 110.000 ký tự. Đoạn "Project folder" trong `RevitRules.Text` chỉ áp dụng khi có lệnh, giữ nguyên.
5. Ô "Tự động": lệnh bị chặn trước khi tới thẻ hỏi; chặng 2 có test.

### 3.3. Đổi quyền giữa chừng

- **Giữa lượt chat (như Đ10):** quyền chốt lúc lượt bắt đầu, giữ tới hết lượt, kể cả bật hay tắt. Lượt tự "làm tiếp"
  của cùng tin giữ theo lượt đầu. Ngoài lượt thì theo phong bì mới nhất; giao diện nghe `DeviceService.Changed`.
- **Bao lâu có hiệu lực** (đọc từ `DeviceService`): khi Revit đang mở, máy hỏi mỗi 60 phút; gửi tin mà lần hỏi trước đã
  quá 15 phút thì hỏi nền, áp cho lượt sau. Mở lại Revit **không** hỏi ngay nếu máy đang Active và vừa hỏi dưới 30 phút,
  nên không gửi tin thì chậm nhất khoảng 90 phút. Ẩn hẳn nên không có nút "Kiểm tra lại" cho riêng tính năng này.
- **Mất mạng:** theo phong bì đã lưu, tối đa 7 ngày. Tắt quyền một máy đang offline thì máy đó còn dùng được tới khi
  hỏi lại được hoặc hết 7 ngày. Mã ngoại tuyến đã phát giữ quyền lúc tạo, tối đa 30 ngày.

### 3.4. Tắt quyền không xoá gì

Danh sách dự án (`projects.json`), quy tắc, dữ liệu shop, thư mục con `AIchatREVIT` của khách giữ nguyên; bật lại là
dùng tiếp. Không đổi định dạng file nào; bản cũ mở như cũ. Một hạn chế: khách "Lưu thành" file mới lúc đang khoá thì
không được hỏi gắn file; bật lại phải gắn tay.

### 3.5. Kiểu hiện khi bị khoá (chốt: ẩn hẳn)

Quyết định ẩn nằm ở một chỗ: một thuộc tính "tính năng đang được dùng" của `ProjectPanelViewModel`, mọi phần giao diện
của tính năng buộc vào đó. Đổi ý sang "hiện kèm giải thích" thì sửa ở đấy. Mục Giới thiệu > Quản lý thiết bị chỉ thêm
dòng "Thư mục dự án: đã cấp" khi được cấp; chưa cấp thì không hiện gì.

## 4. Giới hạn đã biết

- Đây là khoá quyền trong add-in, không phải chống sao chép: cài bản cũ hơn chưa biết trường này, hay bản "-thu", là
  dùng được. "Phiên bản tối thiểu" trên Sheet chỉ nhắc, không chặn.
- Ẩn hẳn và "thiếu trường là chưa cấp" đi cùng nhau thì lỗi cấu hình không có dấu hiệu gì trên máy khách: phát bản
  add-in mới trước khi cập nhật máy chủ thì nút thư mục biến mất, kể cả máy chủ dự án. Phòng bằng thứ tự trong hướng
  dẫn (máy chủ trước) và một mục trong checklist thử tay.
- Chép đè file trạng thái cũ có chữ ký của chính máy mình giữ được quyền cũ tối đa phần còn lại của 7 ngày (giới hạn đã
  có của quản lý thiết bị).
- Chưa chạy trên Revit thật. Chưa chạy trên Google thật (ô tick, `insertCheckboxes`, trigger khi sửa ô).

## 5. Chặng 2 (chỉ làm khi luồng chính nhắn "làm")

1. `giao-thuc.md` mục 5.1 và mục 5.6 mới.
2. Máy chủ: `CauHinh.js`, `Sheet.js` (hoặc file mới `TinhNang.js` và thêm vào bảng ở README, hướng dẫn),
   `WebApp.js`, `ChayTay.js`, `NhatKy.js`, `ThuVien.js`; `mot-file/MayChu.js`.
   Test: file mới `test/tinh-nang.test.js`; `gia-lap.js` thêm ô tick.
3. Add-in: `AIchatREVIT.Device` (đọc, tính), `Chat.Core/Projects`, `ViewModels` và chữ Trợ giúp / Tự động (chốt chặn,
   latch theo lượt, ẩn), `Tools.Core/Packs` (câu từ chối), `Chat/Views` (ẩn), `Addin/ProjectHost.cs`, `DeviceHost.cs`.
4. Test add-in: từng dòng bảng 3.1; phong bì giả chữ ký, sai máy, thiếu trường, sai kiểu; tắt / bật giữa lượt; lệnh
   gọi thẳng khi khoá; gói vẽ shop và `run_steps`; không file nào bị ghi khi khoá; ô "Tự động". Test tĩnh: quyền chỉ
   đến từ `DeviceStatus`.
5. Test cũ dự kiến phải sửa: `sheet.test.js` bài "dungSheet: đủ sáu trang…" (thành bảy). Bài khác phải sửa thì liệt kê
   trong báo cáo.
6. `huong-dan-chu-du-an.md`: mục mới cho trang này, bước cập nhật máy chủ đã dựng (mục 13.5); checklist thử tay
   `docs/checklist-quyen-tinh-nang.md` (Revit 2024 trước).
7. Agent khác test trên `rvt/quyen-tinh-nang-test`; CI thường; một lần chạy đủ ở cuối sau khi hỏi luồng chính.
