# Quyền tính năng theo máy: "Thư mục dự án" (kế hoạch, chặng 1)

Chủ dự án yêu cầu 26/12/2026: "Phần tính năng liên quan đến thư mục dự án tạo page riêng có thể bật tắt để cấp quyền
sử dụng tính năng đó cho từng thiết bị". **Chưa viết mã.** Mã nền: `rvt/tu-dong` @ `a6fecef` (bản 26.12.9).
Các điểm chờ duyệt ở `cho-duyet.md`.

## 0. Ba điều cần biết trước

1. **Khoá chỉ có tác dụng ở bản add-in đã nối máy chủ quản lý.** Trong repo, `DeviceServerSettings.cs` còn trống (chưa
   nối), và mọi bộ cài thử đã gửi (26.12.3 đến 26.12.9) không nối. Các bản đó dùng được Thư mục dự án, không hỏi ai.
2. **Vướng có sẵn, sẽ gặp ngay khi điền link và khoá công khai:** bộ cài thử "-thu" và bộ cài đầy đủ dùng chung một
   file add-in. `build.ps1` (khoảng dòng 373) dừng với lỗi nếu cấu hình máy chủ đã điền mà còn `-TrialInstaller`, và
   `ci.yml` luôn truyền cờ đó. Điền xong thì CI đỏ và không còn bản "-thu". Sửa chỗ này là đụng bộ cài và CI, không nằm
   trong việc này; cần chủ dự án chọn (`cho-duyet.md`, C7).
3. **Vẽ shop đi theo khoá**, vì 19 lệnh vẽ shop chỉ bật khi file đang mở thuộc một dự án (`cho-duyet.md`, C3).

## 1. Phạm vi khoá (đề xuất)

| # | Phần trong mã | Khoá? | Vì sao |
| --- | --- | --- | --- |
| 1 | Nút thư mục và bảng "Dự án" (tạo, gắn, gỡ, đổi tên, khôi phục danh sách) | Có | Cửa vào của tính năng |
| 2 | Dòng "Dự án: …", công tắc "Áp dụng quy tắc dự án" | Có | Thuộc tính năng |
| 3 | Quy tắc dự án: xem, sửa, tắt, nhập từ thư mục, thẻ "Quy tắc trong thư mục đã đổi" | Có | Thuộc tính năng; khoá thì không ghi gì vào thư mục của khách |
| 4 | Áp quy tắc vào lượt chat (dòng mục lục kèm lời gửi; chặn lệnh vẽ tới khi trợ lý đọc quy tắc) | Có | Hệ quả: file thuộc dự án vẽ **không theo quy tắc**, nên có dòng báo (C4) |
| 5 | Bốn lệnh `list_project_files`, `read_project_files`, `propose_project_ideas`, `read_project_rules` | Có | Lõi của tính năng |
| 6 | Đọc Word, Excel, CSV, TXT, PDF, góp ý PDF, CAD, file Revit khác (chương trình phụ, mở ngầm) | Có, tự theo số 5 | Chỉ đi qua `read_project_files` |
| 7 | Thẻ "Các ý rút ra", thẻ hỏi "Lưu thành" gắn file mới | Có | Thuộc tính năng |
| 8 | Gói vẽ shop: 19 lệnh và bước `run_steps` của gói, gồm danh sách tờ, sổ trình duyệt (`projects\shop\`) | **Có (đề xuất)** | Điều kiện bật gói là "file thuộc dự án"; số liệu nằm theo dự án |
| 9 | Nâng cấp của vẽ shop vào lệnh lõi (`create_views`, `create_dimensions`, `tag_elements`) | Không | Là lệnh lõi, không cần dự án |
| 10 | Nút đính kèm file ở ô nhập (ảnh, Word) | Không | Đường đọc riêng, khách tự chọn từng file, không dùng thư mục dự án |
| 11 | Skill vẽ, lịch sử chat, thư mục xuất file, thư viện family | Không | Không liên quan thư mục dự án |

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

Bốn chỗ phải chặn riêng vì không đi qua hàm đó:

1. `ProjectPanelViewModel`: dùng thẳng `ProjectStore`. Khoá thì không tạo / gắn / sửa, không kiểm thư mục nền, không
   thẻ ý, thẻ lệch quy tắc, thẻ "Lưu thành".
2. Câu từ chối lệnh dự án và lệnh vẽ shop (tiếng Anh): nói rõ "chưa được cấp trên máy này", không bảo khách bấm nút
   "Dự án" như câu hiện nay.
3. Lời dặn server của gói (`PackInstructions.HowToEnable`) dựng một lần lúc mở Revit và luôn bảo "bấm nút Dự án". Khi
   máy bị khoá, `ProjectChatBackend` kèm một dòng "[Added by the add-in]" vào lời gửi để dặn ngược lại. Không đổi mô tả
   lệnh, không đụng ngân sách 110.000 ký tự.
4. Ô "Tự động": không cần sửa, lệnh bị chặn trước khi tới thẻ hỏi; chặng 2 có test.

### 3.3. Đổi quyền giữa chừng

- **Giữa lượt chat (như Đ10):** quyền chốt lúc lượt bắt đầu, giữ tới hết lượt, kể cả bật hay tắt. Lượt tự "làm tiếp"
  của cùng tin giữ theo lượt đầu. Ngoài lượt thì theo phong bì mới nhất; bảng "Dự án" nghe `DeviceService.Changed`.
- **Bao lâu có hiệu lực:** máy hỏi máy chủ mỗi 60 phút và khi mở Revit; gửi tin mà lần hỏi trước đã quá 15 phút thì
  hỏi nền, áp cho lượt sau. Nút "Kiểm tra lại" (nếu chọn kiểu có giải thích) hỏi ngay, tối đa 1 lần mỗi phút.
- **Mất mạng:** theo phong bì đã lưu, tối đa 7 ngày. Tắt quyền một máy đang offline thì máy đó còn dùng được tới khi
  hỏi lại được hoặc hết 7 ngày. Mã ngoại tuyến đã phát giữ quyền lúc tạo, tối đa 30 ngày.

### 3.4. Tắt quyền không xoá gì

Danh sách dự án (`projects.json`), quy tắc, dữ liệu shop, thư mục con `AIchatREVIT` của khách giữ nguyên; bật lại là
dùng tiếp. Không đổi định dạng file nào; bản cũ mở như cũ. Một hạn chế: khách "Lưu thành" file mới lúc đang khoá thì
không được hỏi gắn file; bật lại phải gắn tay.

### 3.5. Kiểu hiện khi bị khoá (điểm (b), một chỗ)

Một hằng `ProjectFeatureLock.Style` (`Explain` hoặc `Hide`) ở `Chat.Core`; giao diện đọc hằng này. Câu chữ ở một file
`ChatTexts.QuyenTinhNang.cs`. Mục Giới thiệu > Quản lý thiết bị thêm một dòng cho biết đã cấp hay chưa (để hỗ trợ từ
xa), hiện ở cả hai kiểu.

## 4. Giới hạn đã biết

- Đây là khoá quyền trong add-in, không phải chống sao chép: cài bản cũ hơn chưa biết trường này, hay bản "-thu", là
  dùng được. "Phiên bản tối thiểu" trên Sheet chỉ nhắc, không chặn.
- Chép đè file trạng thái cũ có chữ ký của chính máy mình giữ được quyền cũ tối đa phần còn lại của 7 ngày (giới hạn đã
  có của quản lý thiết bị).
- Chưa chạy trên Revit thật. Chưa chạy trên Google thật (ô tick, `insertCheckboxes`, trigger khi sửa ô).

## 5. Chặng 2 (chỉ làm khi luồng chính nhắn "làm")

1. `giao-thuc.md` mục 5.1 và mục 5.6 mới.
2. Máy chủ: `CauHinh.js`, `Sheet.js` (hoặc file mới `TinhNang.js` và thêm vào bảng ở README, hướng dẫn),
   `WebApp.js`, `ChayTay.js`, `NhatKy.js`, `ThuVien.js`; `mot-file/MayChu.js`.
   Test: file mới `test/tinh-nang.test.js`; `gia-lap.js` thêm ô tick.
3. Add-in: `AIchatREVIT.Device` (đọc, tính), `Chat.Core/Projects` và `ViewModels` (chốt chặn, latch theo lượt, giao
   diện), `Tools.Core/Packs` (câu từ chối), `Chat/Views` (ẩn hoặc giải thích), `Addin/ProjectHost.cs`, `DeviceHost.cs`.
4. Test add-in: từng dòng bảng 3.1; phong bì giả chữ ký, sai máy, thiếu trường, sai kiểu; tắt / bật giữa lượt; lệnh
   gọi thẳng khi khoá; gói vẽ shop và `run_steps`; không file nào bị ghi khi khoá; ô "Tự động". Test tĩnh: quyền chỉ
   đến từ `DeviceStatus`.
5. Test cũ dự kiến phải sửa: `sheet.test.js` bài "dungSheet: đủ sáu trang…" (thành bảy). Bài khác phải sửa thì liệt kê
   trong báo cáo.
6. `huong-dan-chu-du-an.md`: mục mới cho trang này, bước cập nhật máy chủ đã dựng (mục 13.5); checklist thử tay
   `docs/checklist-quyen-tinh-nang.md` (Revit 2024 trước).
7. Agent khác test trên `rvt/quyen-tinh-nang-test`; CI thường; một lần chạy đủ ở cuối sau khi hỏi luồng chính.
