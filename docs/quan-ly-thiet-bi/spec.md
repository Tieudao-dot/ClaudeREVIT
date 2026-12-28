# Quản lý thiết bị cho AIchatREVIT — bản mô tả

*Soạn 09/12/2026, thread nghiên cứu quản lý thiết bị, nhánh `rvt/quan-ly-thiet-bi`. Tên dự án trong tài liệu đổi sang
AIchatREVIT 09/12/2026 ở bước máy chủ quản lý thiết bị (nhánh `rvt/qltb-may-chu`).*

*Tình trạng (09/12/2026): chủ dự án đã duyệt **theo đề xuất** ("Làm theo đề xuất"): 17 điểm Đ1–Đ17 ở mục 7 của
`ke-hoach.md` chốt theo phương án đề xuất, **trừ Đ4** (quản lý thiết bị làm sau cả chuỗi giai đoạn; riêng phần máy chủ
A và hướng dẫn E làm song song); 24 con số ở mục 6 dùng cột "Đề xuất". Phạm vi đang làm là **mức 1**. Chỗ nào dưới đây
còn ghi "đề xuất", "chờ duyệt", "cần chủ dự án chốt" thì hiểu là đã chốt theo đề xuất. Định dạng dữ liệu chính xác
(phong bì, mã máy, key, mã ngoại tuyến) ở `giao-thuc.md`; chỗ nào khác minh họa ở mục 10 thì theo `giao-thuc.md`.*

*Mẫu về chức năng: bản mẫu do chủ dự án đưa ngày 09/12/2026 (bản mô tả hệ thống quản lý thiết bị của một plugin khác
của chủ dự án). Chỉ dùng phần chức năng của bản mẫu; không dùng mã, tên file, số phiên bản hay tài nguyên của dự án
kia. AIchatREVIT có Sheet, máy chủ, khóa và trang phát hành riêng.*

Cách đọc mỗi mục: **Giữ** = làm như bản mẫu; **Đổi** = khác bản mẫu vì Revit hoặc vì AIchatREVIT, kèm lý do;
**Chốt** = cần chủ dự án quyết (số thứ tự trỏ tới danh sách Đ1, Đ2… trong `ke-hoach.md`).

---

## 1. Tổng quan

| Thành phần | Vai trò | Giữ / Đổi |
| --- | --- | --- |
| **Google Sheet "AIchatREVIT — Quản lý thiết bị"** của chủ dự án | Bảng điều khiển: mỗi máy cài add-in là một dòng, chủ dự án chỉ sửa ô | **Giữ.** Sheet riêng, không dùng chung với sản phẩm khác (quy tắc "Dự án riêng biệt"; Đ1) |
| **Apps Script gắn với Sheet** | Máy chủ kích hoạt, triển khai dạng ứng dụng web | **Giữ** vai trò. **Đổi** chỗ giữ bí mật: khóa riêng và chuỗi bí mật để trong *Script Properties* (mục 10), không trong một file mã riêng, để lần nâng cấp chỉ cần dán lại toàn bộ mã mà không sợ ghi đè bí mật |
| **Add-in trong Revit** | Hỏi máy chủ khi mở Revit và theo chu kỳ; chỉ tin dữ liệu có chữ ký số; hiện thẻ trong khung chat; khóa khung chat khi không được dùng | **Giữ**, kèm các điểm riêng của Revit ở mục 2, 9, 12 |
| **Bộ cài** | Báo dữ liệu thu thập, báo đã gỡ cài đặt | **Đổi:** gửi yêu cầu kích hoạt và nhập key chuyển sang khung chat (mục 13.4) |
| **Trang phát hành** | Nơi khách tải bản cài khi có bản mới | **Đổi:** repo AIchatREVIT riêng tư nên không tải công khai được (mục 4.5; Đ2) |

Các trang trong Sheet (hàm dựng Sheet tạo và sửa; dữ liệu đã có được giữ nguyên):

| Trang | Mục đích | Bản đầu (mức 1) hay sau (mức 2) — đề xuất, Đ3 |
| --- | --- | --- |
| **Thiết bị** | Danh sách máy (mục 2) | Mức 1 |
| **Nhật ký** | Lịch sử sửa ô và sự kiện máy chủ (mục 5.3) | Mức 1 |
| **Phiên bản** | Danh sách bản đã phát hành (mục 4.1) | Mức 1 |
| **Tổng quan** | Số liệu tự tính, ô Phiên bản tối thiểu (mục 5.1) | Mức 1 (ô Phiên bản tối thiểu, Bản mới nhất); bảng thống kê ở mức 2 |
| **Skill** | Thư viện skill để đẩy xuống máy (mục 7) | Mức 2 |
| **Gán skill** | Skill nào cho máy nào (mục 7) | Mức 2 |

---

## 2. Trang "Thiết bị"

### 2.1. "Một máy" là gì (Đổi, Đ5)

Bản mẫu coi mỗi máy tính là một dòng, mã máy tính từ phần cứng. AIchatREVIT khác ở ba điểm:

- **Ba bản build, bốn đời Revit trên một máy.** Một máy có thể cài Revit 2024 và 2026 cùng lúc; bộ cài chép add-in
  vào từng đời. Nếu mỗi đời là một "máy" thì chủ dự án phải duyệt một máy hai lần và thời hạn chạy lệch nhau. **Đề
  xuất:** mọi đời Revit trên cùng một máy dùng **chung một mã máy, một dòng, một trạng thái, một thời hạn**. Đời Revit
  ghi vào cột riêng (mục 2.2).
- **Cài theo từng người dùng Windows** (bộ cài không cần quyền admin). Hai người dùng Windows trên một máy là hai lần
  cài. **Đề xuất:** vẫn một dòng theo máy tính; cột User Windows ghi người dùng gần nhất, Nhật ký ghi khi người dùng đổi.
  Lý do: chủ dự án quản theo máy là dễ nhất, và trường hợp nhiều người dùng Windows dùng chung một máy cài Revit hiếm.
  Lựa chọn khác (mỗi cặp máy + người dùng một dòng) nêu ở Đ5.
- **Nhiều phiên Revit mở cùng lúc** (hai đời, hoặc hai cửa sổ cùng đời) trên một máy: các phiên dùng chung một file
  trạng thái trong `%LocalAppData%\AIchatREVIT\thiet-bi\` của người dùng đó. Phiên nào vừa hỏi máy chủ thì phiên khác
  đọc lại kết quả, không hỏi trùng (khóa file khi ghi, đọc lại khi file đổi).

**Mã máy** (Đổi): đề xuất tính từ giá trị `MachineGuid` mà Windows ghi trong registry
(`HKLM\SOFTWARE\Microsoft\Cryptography`), băm SHA-256 cùng một chuỗi cố định của AIchatREVIT, lấy 12 ký tự hex đầu, viết
dạng `RVT-XXXX-XXXX-XXXX`. Lý do không đọc phần cứng qua WMI: thư viện WMI (`System.Management`) có sẵn trên .NET
Framework 4.8 nhưng trên .NET 8 / .NET 10 trang tài liệu không liệt kê là có sẵn, nhiều khả năng phải thêm gói NuGet
(suy ra từ trang Microsoft, đọc 09/12/2026; chưa kiểm thật). Đọc registry thì có sẵn trên cả ba nền (trang
`Microsoft.Win32.Registry`, đọc 09/12/2026). Hạn chế, **chưa kiểm**:

- tài liệu chính thức của Microsoft về `MachineGuid` tớ chưa tìm được; việc người dùng thường đọc được khóa này không
  cần admin là theo hiểu biết chung, phải thử trên máy Windows thật;
- cài lại Windows thì `MachineGuid` đổi → máy thành dòng mới, phải duyệt lại;
- máy ảo hay máy nhân bản từ một ảnh đĩa chưa qua bước làm mới có thể trùng `MachineGuid` → hai máy một mã. Sheet vẫn
  thấy được nhờ cột Tên máy đổi qua lại; Nhật ký ghi "Mã máy có nhiều tên máy".

### 2.2. Các cột

Máy chủ **tìm cột theo tiêu đề** (Giữ): chủ dự án được đổi chỗ, chèn cột riêng; không đổi tên tiêu đề. Cột thiếu được
thêm vào cuối khi chạy hàm kiểm tra. Bắt buộc phải có: Mã máy, Trạng thái.

| # | Cột | Ai ghi | Giá trị | Ý nghĩa | Giữ / Đổi |
| --- | --- | --- | --- | --- | --- |
| 1 | **Mã máy** | Máy chủ | `RVT-XXXX-XXXX-XXXX` | Khóa chính của dòng (mục 2.1) | Giữ vai trò, đổi cách tính |
| 2 | **Tên máy** | Máy chủ | Chữ | Tên máy tính do máy tự khai. `(kích hoạt bằng key)` khi máy vào bằng key trước khi xin | Giữ |
| 3 | **User Windows** | Máy chủ | Chữ | Tên tài khoản Windows gần nhất, do máy tự khai | Giữ; dữ liệu cá nhân, xem mục 12 |
| 4 | **Ngày xin** | Máy chủ | `dd/MM/yyyy HH:mm` | Lần đầu xin kích hoạt | Giữ |
| 5 | **Ngày kích hoạt** | Máy chủ | `dd/MM/yyyy HH:mm` | Lần đầu thành Active | Giữ |
| 6 | **Trạng thái** | **Chủ dự án** | ▾ `Chờ duyệt` / `Active` / `Disabled` | Máy có được dùng không (mục 3) | Giữ |
| 7 | **Lần cuối dùng** | Máy chủ | Ngày giờ | Lần cuối máy hỏi máy chủ; ghi tối đa mỗi 30 phút một lần mỗi máy | Giữ |
| 8 | **Phiên bản add-in** | Máy chủ | Chữ, vd `0.1.0` | Bản add-in máy đang chạy. Ba bản build cùng một số phiên bản (một file cài), nên một máy chỉ có một số | Đổi tên cột cho rõ |
| 9 | **Đời Revit** | Máy chủ | Chữ, vd `2024, 2026` | Các đời Revit trên máy đã có add-in (add-in tự dò thư mục add-in của từng đời) | **Mới** |
| 10 | **Đời Revit gần nhất** | Máy chủ | Chữ, vd `2026` | Đời Revit của lần hỏi gần nhất. Giúp biết khách đang dùng nền nào khi báo lỗi | **Mới** |
| 11 | **Bản Claude Code** | Máy chủ | Chữ | Số phiên bản `claude` trên máy, không gồm tài khoản hay gói. Giúp tìm lỗi khi Claude Code đổi cờ hay định dạng (rủi ro dòng 8, mục 2.1 của kế hoạch) | **Mới**, Đ6 |
| 12 | **Ghi chú** | Chủ dự án | Tự do | Máy chủ không đọc | Giữ |
| 13 | **Cập nhật lên bản** | **Chủ dự án** | ▾ danh sách từ trang Phiên bản | Bản muốn máy này cài, kể cả bản thử. Trống = theo bản mới nhất chung | Giữ (bản thử ở mức 2) |
| 14 | **Kiểu thông báo** | **Chủ dự án** | ▾ `Không báo` / `Chỉ báo` / `Báo + nút Tải về` | Cách báo phiên bản cho máy này (mục 4.3) | Giữ |
| 15 | **Thông báo** | **Chủ dự án** | Chữ, tối đa 500 ký tự | Tin nhắn hiện một lần trong khung chat (mục 6) | Giữ |
| 16 | **Thông báo đã gửi lúc** | Máy chủ | `dd/MM/yyyy HH:mm` | Lúc máy nhận tin ở cột 15 | Giữ |
| 17 | **Đã gỡ lúc** | Máy chủ | `dd/MM/yyyy HH:mm (bản)` | Bộ cài báo đã gỡ. Chỉ là ghi chú; tự xóa khi máy dùng lại | Giữ |
| 18 | **Thời hạn** | **Chủ dự án** | ▾ các mốc (mục 8) / `Vĩnh viễn` | Thời hạn sử dụng. Trống = Vĩnh viễn | Giữ cơ chế, đổi mốc (Đ11) |
| 19 | **Ngày bắt đầu** | Máy chủ (sửa tay được) | Chữ `dd/MM/yyyy HH:mm` | Tự ghi khi chọn hoặc đổi Thời hạn | Giữ |
| 20 | **Hết hạn** | Máy chủ | Chữ `dd/MM/yyyy HH:mm` | Ngày bắt đầu + số ngày. Không sửa tay | Giữ |
| 21 | **Còn lại (ngày)** | Công thức | Số hoặc `Hết hạn` | Làm tròn lên | Giữ |

Không có cột nào chứa tài khoản Claude, email của khách, gói Claude, nội dung chat, tên file dự án Revit hay dữ liệu
mô hình (mục 12, và mục 13.3 về quy định của Anthropic).

**Tô màu tự động** (Giữ cơ chế, mốc chờ duyệt):

| Điều kiện | Màu | Phạm vi |
| --- | --- | --- |
| Lần cuối dùng cách đây trên 7 ngày | Vàng nhạt | Cả dòng |
| Lần cuối dùng cách đây trên 30 ngày | Đỏ nhạt | Cả dòng |
| Còn lại ≤ 7 ngày (bản mẫu: 3; đổi vì mốc thời hạn của AIchatREVIT dài hơn, mục 8) | Cam | Ô Còn lại |
| Còn lại = `Hết hạn` | Đỏ | Ô Còn lại |

**Chống chèn công thức** (Giữ): tên máy, tên user, số phiên bản, đời Revit, bản Claude Code do máy gửi lên luôn ghi
dạng chữ thuần (đặt định dạng ô là văn bản và thêm dấu nháy đơn ở đầu nếu chuỗi bắt đầu bằng `=`, `+`, `-`, `@`), cắt
độ dài (vd 100 ký tự), bỏ ký tự điều khiển.

---

## 3. Trạng thái và vòng đời một máy (Giữ, kèm điểm riêng)

```
Cài add-in → mở Revit → khung chat hiện thẻ "Chờ duyệt", khách bấm "Gửi yêu cầu kích hoạt"
        → máy chủ thêm dòng "Chờ duyệt" + email cho chủ dự án (có key dự phòng)
             ├── Chủ dự án đổi Active  → máy mở khóa ở lần hỏi kế tiếp
             ├── Khách nhập key đúng    → Active ngay
             └── Chủ dự án đổi Disabled → máy khóa ở lần hỏi kế tiếp
```

| Trạng thái | Khung chat dùng được? | Ghi chú |
| --- | --- | --- |
| `Chờ duyệt` | Không | Mặc định khi máy mới xin; gõ sai chính tả cũng tính là Chờ duyệt |
| `Active` | Có | Nhận thông báo, tin nhắn, skill, thời hạn |
| `Disabled` | Không | Nhập đúng key cũng bị từ chối; bấm Gửi yêu cầu không gửi thêm email |
| *(máy chủ tự tính)* hết hạn | Không | Active nhưng quá Thời hạn; ô Trạng thái không đổi; gia hạn là mở lại |
| *(xóa dòng)* | Không | Máy quay về Chờ duyệt ở lần hỏi kế tiếp; mất ngày xin, ngày kích hoạt cũ |

Điểm riêng của AIchatREVIT:

- **"Không dùng được" nghĩa là gì trong Revit:** add-in vẫn nạp, nút ribbon vẫn có, khung chat vẫn mở được và vẫn đọc
  được lịch sử chat; ô nhập bị khóa, add-in **không chạy `claude`**, MCP server không nhận lệnh ghi. Revit vẫn chạy bình
  thường, không có hộp thoại chặn. Nút Đăng xuất vẫn dùng được (khách luôn rút được phiên đăng nhập Claude Code của
  mình; Đ16).
- **Khóa giữa chừng:** trạng thái đổi sang khóa (Disabled, hết hạn) khi Claude đang chạy một lượt thì **cho lượt đó
  chạy xong**, khóa từ tin nhắn kế tiếp. Lý do: một lượt vẽ gồm nhiều lệnh, mỗi lệnh là một bước hoàn tác; cắt ngang để
  lại mô hình vẽ dở. Bản mẫu khóa đúng giờ; đổi ở đây (Đ10).
- **Một mã máy nhiều dòng** (Giữ): chỉ cần một dòng Disabled là khóa; Nhật ký ghi một lần.
- **Email xin kích hoạt** (Giữ): ghi tên máy, user, mã máy, các đời Revit, key. Tên máy và user do máy tự khai, chủ dự án
  nên xác nhận với người xin qua kênh liên lạc riêng trước khi duyệt.

---

## 4. Phiên bản và thông báo cập nhật

### 4.1. Trang "Phiên bản" (Giữ, đổi nguồn)

- Cột **Phiên bản** | **Ghi chú**; bản mới nhất ở trên.
- **Đổi nguồn:** bản mẫu đọc danh sách từ trang phát hành GitHub công khai của dự án. Repo AIchatREVIT riêng tư, nên
  máy chủ đọc từ nơi phát hành chọn ở mục 4.5. Với cách đề xuất (repo phát hành công khai riêng), máy chủ đọc một file
  `latest.json` trong bản phát hành mới nhất, tối đa mỗi 6 giờ một lần. Không gọi API GitHub không đăng nhập: giới hạn
  60 lần mỗi giờ tính theo địa chỉ IP (tài liệu GitHub, đọc 09/12/2026), mà máy chủ Apps Script dùng chung IP với rất
  nhiều script khác. Việc tải file qua đường `releases/latest/download/…` có bị tính vào giới hạn đó không thì tài liệu
  không nói (**chưa kiểm**).
- Bản thử (mức 2): chủ dự án gõ tay số bản thử vào cột A; ghi chú "bản thử" do chủ dự án gõ. Lý do: `latest` của GitHub
  có bỏ qua bản thử (pre-release) hay không, trang tài liệu tớ đọc không ghi (**chưa kiểm**); tự đọc danh sách bản thử
  lại phải gọi API.

### 4.2. Ô trên trang Tổng quan (Giữ)

| Ô | Ai ghi | Ý nghĩa |
| --- | --- | --- |
| **Phiên bản tối thiểu** | Chủ dự án | Máy chạy bản thấp hơn luôn được nhắc, kể cả khi Kiểu thông báo = Không báo. Trống = tắt |
| **Bản mới nhất** | Máy chủ | Đọc từ `latest.json` của bản phát hành chính thức |

### 4.3. Máy được báo gì (Giữ bảng quyết định, bỏ trường hợp cũ)

| Cập nhật lên bản | Kiểu thông báo | Khung chat thấy |
| --- | --- | --- |
| trống | trống hoặc `Báo + nút Tải về` | Thẻ "Có phiên bản X" có nút Tải về, khi có bản chính thức mới hơn |
| trống | `Chỉ báo` | Thẻ không nút |
| trống | `Không báo` | Không hiện gì |
| `X` khác bản đang chạy | trống hoặc `Báo + nút Tải về` | Thẻ "Có phiên bản X cho máy này" có nút |
| `X` | `Chỉ báo` | Thẻ không nút |
| `X` | `Không báo` | Không hiện gì |
| `X` = bản đang chạy | bất kỳ | Không hiện gì; không nhắc thêm bản mới nhất chung |
| bất kỳ, máy dưới Phiên bản tối thiểu | bất kỳ | Thẻ "Máy này cần cập nhật lên bản …", có nút trừ khi đặt `Chỉ báo` / `Không báo` |

**Đổi:** bản mẫu có một kiểu báo cũ bằng dòng chữ cho các máy chạy bản rất cũ. AIchatREVIT bắt đầu mới, không có bản
cũ, nên "trống" = `Báo + nút Tải về`.

- **Để sau** ẩn thẻ tới lần mở Revit sau (Giữ).
- **Nút Tải về** mở trình duyệt mặc định tới link bản cài; add-in không tự tải và tự chạy file cài (Giữ tinh thần: khách
  tự chạy bộ cài; bộ cài lo việc đóng Revit trước khi chép file).
- **Link do add-in tự ghép** từ số phiên bản (Giữ): máy chủ chỉ gửi số phiên bản, không gửi link. Mẫu link với cách đề
  xuất ở 4.5: `https://github.com/<chủ>/<repo-phát-hành>/releases/download/v<X>/AIchatREVIT-Setup-<X>.exe`, phần
  `<chủ>/<repo-phát-hành>` viết cứng trong add-in. Lý do giữ: máy chủ bị chiếm cũng không đẩy được link lạ xuống máy
  khách.
- Nút chỉ hiện khi file cài của bản đó có thật (add-in hỏi thử link, không tải). Không có thì thẻ ghi "Bản X chưa có trên
  trang phát hành, liên hệ chủ plugin".
- **Hỏi Claude "có bản mới không"** (mức 2, Đ3): một lệnh đọc riêng trong MCP server trả lời khớp với thẻ; `Không báo`
  thì không lộ số bản; không bao giờ trả link. Lệnh này không thuộc 13 lệnh vẽ; thêm thì phải sửa danh sách lệnh của
  giai đoạn 3.

### 4.4. Bản thử và mở rộng (mức 2, Giữ ý)

Đăng bản mới dạng bản thử; chủ dự án chọn bản đó ở cột Cập nhật lên bản cho máy thử; thử đạt thì chuyển thành bản mới
nhất mà không build lại. Bản lỗi không bao giờ được mở rộng. Ở AIchatREVIT việc phát hành phải có chủ dự án đồng ý
(`CLAUDE.md`), nên mỗi bước "đăng bản thử", "mở rộng" là một lần chủ dự án duyệt.

### 4.5. Bản cài tải từ đâu khi repo riêng tư (Đổi, Đ2)

Tài liệu GitHub (đọc 09/12/2026): người có quyền đọc repo mới xem được bản phát hành; lấy file đính kèm qua API cần
đăng nhập. Khách không có quyền vào repo riêng tư, nên link kiểu bản mẫu không dùng được. Các cách:

| Cách | Khách bấm Tải về thì sao | Hệ quả | Đánh giá |
| --- | --- | --- | --- |
| **A. Repo phát hành công khai riêng**, chỉ chứa file cài và `latest.json`, không có mã | Tải thẳng từ GitHub | Mã nguồn vẫn riêng tư. Add-in tự ghép link như bản mẫu. CI của repo riêng tư cần một token chỉ ghi được repo phát hành (chủ dự án tạo, để trong Secrets). Repo công khai làm lộ tên sản phẩm ra ngoài: dính tới việc chọn tên khi phát hành (mục 2.2 của kế hoạch) | **Đề xuất** |
| B. Thư mục Google Drive chia sẻ "ai có link" | Mở trang Drive, bấm tải | Link Drive là mã ngẫu nhiên nên add-in không tự ghép được; máy chủ phải gửi link (có ký số), bỏ mất lớp an toàn "máy chủ không gửi link". File lớn có thể gặp trang cảnh báo quét virus của Drive (**chưa kiểm**) | Dự phòng |
| C. Máy chủ Apps Script tải hộ từ repo riêng tư bằng token | Tải qua máy chủ | Token đọc repo nằm trên Apps Script; mỗi lần tải tốn hạn mức của máy chủ; giới hạn 50 MB mỗi lần lấy (tài liệu Google) | Không đề xuất |
| D. Chuyển repo AIchatREVIT sang công khai | Như bản mẫu | Lộ toàn bộ mã; trái với điểm đã chốt 08/12/2026 | Không đề xuất |
| E. Chủ dự án tự gửi file cài cho khách (Zalo, email) | Không có nút; thẻ chỉ báo | Không cần hạ tầng; tốn công chủ dự án | Tạm dùng tới khi có A |

Tạo repo công khai là việc hướng ra ngoài, chủ dự án làm (mục "Việc chỉ chủ dự án làm được" ở `ke-hoach.md`). Trước khi
có repo phát hành, mọi máy để Kiểu thông báo = `Chỉ báo`.

---

## 5. Tổng quan, Nhật ký, email tuần

### 5.1. Trang "Tổng quan" (Giữ, thêm một ô)

Công thức tự tính: số máy theo trạng thái và tổng; số máy theo phiên bản; máy Active chưa ở bản mới nhất; máy lâu không
dùng (≥ 7 ngày); máy sắp hết hoặc đã hết thời hạn (≤ 7 ngày). **Thêm:** số máy theo đời Revit (đếm theo cột Đời Revit),
để chủ dự án biết đời nào đáng thử tay nhiều nhất.

### 5.2. Email tóm tắt hằng tuần (Giữ, mức 2)

- Thứ Hai, khoảng 8 giờ sáng giờ Việt Nam. Bộ hẹn giờ của Apps Script có thể chọn một thời điểm ngẫu nhiên trong khung
  8–9 giờ rồi giữ cố định (tài liệu Google, đọc 09/12/2026), nên ghi "khoảng 8–9 giờ".
- Nội dung như bản mẫu: số máy theo trạng thái; bản mới nhất, bản tối thiểu; máy mới trong 7 ngày; máy lâu không dùng
  (≥ 30 ngày và 7–29 ngày); máy dưới bản tối thiểu; máy chưa ở bản mới nhất; máy gỡ cài đặt trong 7 ngày; máy sắp hết và
  đã hết thời hạn. **Thêm:** số máy theo đời Revit.

### 5.3. Trang "Nhật ký" (Giữ)

- Cột Lúc | Mã máy | Sự kiện | Chi tiết; giữ 5.000 dòng mới nhất.
- Ghi khi chủ dự án sửa: Trạng thái, Cập nhật lên bản, Kiểu thông báo, Thông báo, Thời hạn, Ngày bắt đầu (cũ → mới);
  sửa nhiều ô một lần thì ghi "Sửa nhiều ô".
- Sự kiện máy chủ: máy mới xin; đã gửi email xin; kích hoạt bằng key; báo phiên bản; đã gửi tin nhắn; hết thời hạn; đã
  gỡ cài đặt; mã máy có nhiều dòng; **thêm:** mã máy có nhiều tên máy (mục 2.1), user Windows đổi, đời Revit mới xuất
  hiện trên máy.
- Giới hạn của Google (đọc 09/12/2026): hàm bắt sự kiện sửa ô loại đơn giản chạy tối đa 30 giây, không gửi được email,
  không chạy khi chính script ghi vào ô, và chỉ xếp hàng tối đa 2 sự kiện; sửa dồn dập có thể sót dòng nhật ký. Tài
  khoản Gmail cá nhân không cho biết ai sửa ô.

---

## 6. Tin nhắn tới từng máy (Giữ)

- Gõ chữ vào ô Thông báo, tối đa 500 ký tự. Máy nhận ở lần hỏi kế tiếp, hiện thẻ "Tin nhắn từ chủ plugin" một lần; cột
  Thông báo đã gửi lúc được điền. Đổi nội dung = tin mới; xóa ô = không gửi gì. Chỉ máy Active nhận.
- **Đổi / làm rõ cho AIchatREVIT:** tin nhắn chỉ hiện cho khách; **không đưa vào lời nhắn gửi Claude** và không ghi vào
  ngữ cảnh cuộc trò chuyện. Lý do: chữ từ Sheet không được trở thành lệnh cho Claude (chống chèn lệnh qua máy chủ), và
  không làm tốn hạn mức gói Claude của khách.
- Tin nhắn hiện dạng chữ thường, không chạy markdown có link (tránh link lạ nếu máy chủ bị chiếm). Đề xuất: hiện đường
  link dạng chữ, khách tự chép.

---

## 7. Skill (mức 2)

### 7.1. Ba nhãn skill, khớp với thiết kế Skill vẽ của giai đoạn 5

Giai đoạn 5 đã có: skill là thư mục có `SKILL.md`; thư mục skill riêng của add-in theo từng người dùng Windows, dùng
chung cho mọi đời Revit; add-in đưa skill tới Claude qua MCP server nhúng (danh sách tên + mô tả, lệnh đọc nội dung);
skill chỉ là chữ; skill thêm từ ngoài vào thì người dùng xem trước khi bật. Ba nhãn của bản mẫu ghép vào như sau:

| Nhãn (chữ hiện trong khung chat) | Nguồn | Nơi lưu đề xuất | Sửa / xóa |
| --- | --- | --- | --- |
| **Đi kèm** | Skill mẫu của giai đoạn 5, chép theo bộ cài | thư mục cài add-in, `skills\` | Chỉ đọc. Bấm Sửa thì tạo bản sao nhãn "Của tôi". Cập nhật theo phiên bản add-in |
| **Chủ plugin** | Chủ dự án đẩy từ Sheet | `%AppData%\AIchatREVIT\skills-chu-plugin\` (chỉ add-in ghi) | Như Đi kèm. Chủ dự án ẩn / xóa từ Sheet. Khách tắt được |
| **Của tôi** | Khách thêm hoặc tạo, hoặc bản sao khi sửa hai nhãn trên | `%AppData%\AIchatREVIT\skills\` (đúng thư mục giai đoạn 5) | Khách toàn quyền |

- **Trùng tên giữa các nhãn:** Claude nhận danh sách kèm nhãn (vd `chu-plugin/nha-pho`, `cua-toi/nha-pho`) nên không lẫn;
  khung chat hiện nhãn cạnh tên. Không cần quy tắc hậu tố tên như bản mẫu.
- **Bật / tắt skill Chủ plugin** (Đ9): quy tắc hiện có ghi "skill thêm từ ngoài vào thì người dùng được xem nội dung trước
  khi bật". Đề xuất làm đúng quy tắc: skill mới từ chủ plugin hiện thẻ "Chủ plugin vừa thêm skill …" với nút Xem và Bật;
  chưa bật thì Claude không thấy. Skill đã bật mà chủ dự án sửa nội dung thì áp dụng ngay, thẻ báo "skill … vừa được cập
  nhật" kèm nút Xem. Lựa chọn khác (bật sẵn) phải sửa quy tắc trong `CLAUDE.md`.
- **Không nới giới hạn an toàn:** skill Chủ plugin vẫn chỉ là chữ: không chạy script hay file thực thi; không bỏ qua hộp
  xác nhận trước khi xóa, ngưỡng số phần tử, việc từ chối ghi; mọi giới hạn nằm trong mã add-in. Gói skill có chữ ký chỉ
  chứng minh "đúng là từ máy chủ của chủ dự án", không cho thêm quyền gì. Gói chỉ chứa file `SKILL.md` dạng chữ; add-in
  bỏ mọi file khác và chỉ ghi trong thư mục `skills-chu-plugin\`.
- Kiểm tên và nội dung theo cùng bộ kiểm của giai đoạn 5 (tên hợp lệ, có phần đầu `name` / `description`, không đường dẫn
  thoát ra ngoài thư mục).

### 7.2. Trang "Skill" (thư viện) — Giữ, bỏ Google Docs ở bản đầu

| Cột | Nội dung |
| --- | --- |
| **Tên** | Chữ thường không dấu, số, gạch nối, tối đa 58 ký tự; không dùng tên thiết bị dành riêng của Windows (con, nul, aux, prn, com1…, lpt1…) |
| **Phiên bản** | Tăng mỗi khi sửa nội dung |
| **Nội dung SKILL.md** | Toàn văn, có phần đầu `name` / `description` trùng Tên |
| **Ghi chú** | Máy chủ ghi lỗi |

**Đổi:** bản mẫu cho viết skill trong Google Docs. Đề xuất để sau: cần cấp cho script quyền đọc Drive / Docs của chủ
dự án (rộng hơn nhiều so với quyền Sheet), thêm độ trễ và thêm chỗ hỏng. Lý do khác: giới hạn ký tự mỗi ô. Trang hỗ
trợ của Google chỉ ghi "ô quá 50.000 ký tự bị bỏ khi chuyển từ Excel" (đọc 09/12/2026); giới hạn ô gõ trực tiếp **chưa
kiểm**, nên giới hạn độ dài skill đề xuất 40.000 ký tự để còn chỗ.

### 7.3. Trang "Gán skill" (Giữ)

Mã máy | Tên skill | Hành động (▾ `Thêm` / `Ẩn` / `Xóa`) | Ghi chú. Hai dòng trùng máy và skill thì dòng dưới thắng.

**Giới hạn đề xuất** (chờ duyệt): tối đa 20 skill Chủ plugin mỗi máy; mỗi skill tối đa 40.000 ký tự; cả gói tối đa
khoảng 400 KB. Các số này nên khớp với giới hạn skill của giai đoạn 5 (đang chờ chốt), để một skill chuyển giữa các
nhãn không vướng giới hạn khác nhau.

---

## 8. Thời hạn sử dụng (Giữ cơ chế, đổi mốc)

- Chọn mốc ở cột Thời hạn: Ngày bắt đầu = lúc chọn; chọn lại đúng mốc cũ = gia hạn từ hôm nay; đổi mốc thì tính lại từ
  hôm đổi; sửa tay Ngày bắt đầu được, Hết hạn và Còn lại tự tính lại. Trống = Vĩnh viễn.
- **Mốc đề xuất** (Đ11, chờ duyệt): `7 ngày` / `30 ngày` / `90 ngày` / `365 ngày` / `Vĩnh viễn`. Bản mẫu: 3 / 7 / 15 / 30
  ngày / Vĩnh viễn. Lý do đổi: một dự án Revit kéo dài nhiều tháng; 7 ngày đủ để dùng thử, các mốc tháng / quý / năm hợp
  với cách bán theo kỳ. Mốc là danh sách trong mã máy chủ, đổi dễ.
- **Báo trước** bằng thẻ "Sắp hết hạn", mỗi mốc một lần:

| Thời hạn | Báo khi còn |
| --- | --- |
| 365 ngày | 30, 7, 1 ngày |
| 90 ngày | 15, 7, 1 ngày |
| 30 ngày | 7, 3, 1 ngày |
| 7 ngày | 3, 1 ngày |

- **Hết hạn thì khóa khung chat** kể cả khi Revit đang mở hoặc máy mất mạng, vì ngày hết hạn đã có chữ ký và lưu trên
  máy. Khác bản mẫu: lượt đang chạy được chạy xong (mục 3).
- Nhập lại key đúng không gỡ được hạn; chỉ gia hạn trên Sheet mới mở lại.

---

## 9. Thời gian và chu kỳ

| Việc | Đề xuất cho AIchatREVIT | Bản mẫu | Giữ / Đổi |
| --- | --- | --- | --- |
| Lần hỏi đầu sau khi mở Revit | Chạy nền, sau một khoảng trễ ngẫu nhiên 5–60 giây | sau khoảng 2 giây | **Đổi:** không tranh tài nguyên lúc Revit đang khởi động; trải đều để không dồn quá 30 lượt chạy cùng lúc của máy chủ (mục 11) khi cả văn phòng mở Revit lúc 8 giờ |
| Hỏi định kỳ | Mỗi 60 phút khi Revit mở; thêm một lần khi khách gửi tin mà lần hỏi trước đã quá 15 phút | như vậy | Giữ |
| Kiểm tra ngay (nút trong khung chat) | Tối đa 1 lần mỗi phút | như vậy | Giữ |
| Dùng được khi không hỏi được máy chủ | Tối đa 7 ngày kể từ lần hỏi thành công cuối | 7 ngày | Giữ |
| Ghi Lần cuối dùng / Phiên bản | Tối đa 30 phút một lần mỗi máy | như vậy | Giữ |
| Đọc danh sách bản | Tối đa 6 giờ một lần | như vậy | Giữ, đổi nguồn (4.1) |
| Máy chủ nhớ ô Tổng quan | 5 phút | như vậy | Giữ |
| Gói skill của một máy | Tính lại tối đa 1 lần mỗi phút; máy đủ skill thì 10 phút | như vậy | Giữ |
| Email xin kích hoạt | Chống gửi trùng 30 phút mỗi máy; tối đa 10 email mỗi giờ, 40 mỗi ngày; tối đa 30 máy mới mỗi giờ | như vậy | Giữ; dưới hạn mức 100 người nhận mỗi ngày của Gmail cá nhân (mục 11) |
| Email tóm tắt | Thứ Hai khoảng 8–9 giờ | Thứ Hai 8:00 | Giữ, ghi đúng độ lệch của Google |
| Chờ máy chủ trả lời | 15 giây, quá thì coi như không hỏi được | không ghi | **Mới** (số kỹ thuật) |
| Múi giờ | `Asia/Ho_Chi_Minh` | như vậy | Giữ |

### 9.1. Không làm chậm hay treo Revit lúc khởi động (Mới, bắt buộc)

- Lúc Revit khởi động add-in chỉ: đọc file trạng thái đã lưu (vài KB), kiểm chữ ký (một phép kiểm RSA, rất nhanh), đặt
  trạng thái khung chat. Không gọi mạng, không đọc registry chậm, không chờ gì.
- Mọi lần hỏi máy chủ chạy ở luồng nền, có thời gian chờ; kết quả cập nhật giao diện qua luồng giao diện của khung chat
  (WPF), không qua Revit API nên không cần `ExternalEvent`. Lỗi mạng, lỗi máy chủ, dữ liệu hỏng chỉ ghi nhật ký của
  add-in và hiện thẻ; không ném lỗi ra Revit, không mở hộp thoại.
- Máy lần đầu cài, chưa có file trạng thái: khung chat ở trạng thái "Chờ duyệt" cho tới khi có trả lời.
- Việc khóa / mở được quyết **lúc khách bấm Gửi**, dựa trên trạng thái đã lưu và đồng hồ; không chờ mạng.

### 9.2. Không có mạng, đồng hồ bị chỉnh, máy chủ hỏng

| Tình huống | Add-in làm gì |
| --- | --- |
| Mất mạng, máy chủ hỏng, máy chủ trả lỗi | Dùng trạng thái đã lưu. Quá 7 ngày từ lần hỏi thành công cuối thì khóa, thẻ "Chưa kết nối được máy chủ quản lý từ ngày …, kiểm tra mạng rồi bấm Kiểm tra lại". Thời hạn sử dụng vẫn khóa đúng ngày vì đã có chữ ký. Thẻ phân biệt "không có mạng" và "máy chủ quản lý không trả lời" để khách biết gọi ai. Claude Code cũng cần mạng; mất mạng thì khung chat vốn không chat được, nên phần này chủ yếu quan trọng khi máy chủ quản lý hỏng mà mạng vẫn có |
| Đồng hồ máy bị chỉnh lùi | Add-in nhớ thời điểm lớn nhất từng thấy (giờ máy chủ có chữ ký và giờ máy). Giờ máy nhỏ hơn mốc đó quá 10 phút thì khóa, thẻ "Đồng hồ máy đang chậm hơn lần dùng trước". Hỏi được máy chủ thì giờ máy chủ có chữ ký là chuẩn |
| Đồng hồ bị chỉnh tới rồi chỉnh về | Mốc "lớn nhất từng thấy" bị đẩy tới tương lai, chỉnh về là bị khóa oan. Khi hỏi được máy chủ, add-in đặt lại mốc theo giờ máy chủ, nên chỉ cần có mạng và bấm Kiểm tra lại. (Bản mẫu không nêu trường hợp này) |
| File trạng thái bị sửa, xóa hay chép từ máy khác | Chữ ký sai hoặc mã máy khác → coi như chưa có trạng thái → Chờ duyệt. Link máy chủ nằm trong DLL, xóa file cấu hình không thoát được khóa |
| Máy chủ hỏng kéo dài | Máy khách chạy được tối đa 7 ngày; chủ dự án sửa máy chủ (dán lại mã, triển khai lại) trong thời gian đó. Hướng dẫn cho chủ dự án có mục "máy chủ hỏng thì làm gì" |
| Máy không bao giờ có mạng | Mã kích hoạt ngoại tuyến (mục 11): chủ dự án chạy một hàm, nhận qua email một mã dài có chữ ký gồm trạng thái và hạn; khách dán vào khung chat. Mã có hạn (đề xuất bằng thời hạn sử dụng, tối đa 30 ngày) |

---

## 10. Bảo mật

| Cơ chế | Mô tả | Giữ / Đổi |
| --- | --- | --- |
| **Key theo máy** | Key = HMAC-SHA256(chuỗi bí mật, mã máy), rút gọn dạng `XXXX-XXXX-XXXX-XXXX`. Chỉ máy chủ giữ chuỗi bí mật nên chỉ máy chủ kiểm key; add-in gửi key lên, nhận về trạng thái có chữ ký | Giữ |
| **Một phong bì có chữ ký cho mỗi lần hỏi** | Máy chủ trả về một khối dữ liệu JSON (trạng thái, giờ máy chủ, mã máy, hạn, thông báo phiên bản, tin nhắn, danh sách skill) kèm một chữ ký RSA-SHA256. Add-in kiểm chữ ký bằng khóa công khai viết sẵn trong DLL, kiểm mã máy trùng máy mình, rồi mới tin | **Đổi:** bản mẫu dùng nhiều dòng có chữ ký riêng cho từng loại; một phong bì gọn hơn, một chỗ kiểm |
| **Không tin file trên máy** | Sửa file trạng thái không có tác dụng; chép sang máy khác thì báo "dữ liệu của máy khác" | Giữ |
| **Disabled thắng key** | Như bản mẫu | Giữ |
| **Gỡ cài đặt chỉ là ghi chú** | Ai cũng gọi được, nên không đổi trạng thái, không khóa máy, không thêm dòng | Giữ |
| **Bí mật để trong Script Properties** | Khóa riêng RSA và chuỗi bí mật của key nhập qua trang Cài đặt dự án của Apps Script (Google cho nhập tay tối đa 50 thuộc tính, mỗi giá trị tối đa 9 KB; đọc 09/12/2026). Mã Apps Script trong repo không chứa bí mật | **Đổi** (mục 1) |
| **Mã ngoại tuyến** | Mục 9.2 | Giữ |
| **Không có thông tin tài khoản Claude** | Add-in không gửi lên máy chủ quản lý bất cứ gì về tài khoản, gói, email hay phiên đăng nhập Claude | **Mới** (mục 13.3) |
| **Dữ liệu gửi lên nằm trong thân POST** | Tên máy, user… không nằm trên đường link, để không lọt vào nhật ký trung gian | **Mới** |

**Ký và kiểm chữ ký trên cả hai đầu** (tra 09/12/2026):

- Apps Script có `Utilities.computeRsaSha256Signature(value, key)` (khóa dạng PEM; ví dụ của Google lấy khóa từ Script
  Properties), `computeHmacSha256Signature`, `computeDigest` với `DigestAlgorithm.SHA_256`, `base64Encode` /
  `base64EncodeWebSafe`. **Không có** hàm ký ECDSA / Ed25519 và **không có** hàm sinh cặp khóa. Nên dùng RSA (2048 bit),
  đệm PKCS#1 v1.5, băm SHA-256, và cặp khóa phải sinh ở máy khác (máy Mac của chủ dự án, bằng OpenSSL; mục "Việc chỉ chủ
  dự án làm được" ở `ke-hoach.md`). Khóa PEM loại nào (`BEGIN PRIVATE KEY` hay `BEGIN RSA PRIVATE KEY`) trang Google
  không ghi: **chưa kiểm**, thử khi dựng máy chủ.
- .NET: `RSA.Create()`, `RSA.ImportParameters`, `RSA.VerifyData(byte[], byte[], HashAlgorithmName, RSASignaturePadding)`,
  `RSASignaturePadding.Pkcs1`, `SHA256`, `HMACSHA256`, `HttpClient` đều có trên .NET Framework 4.8, .NET Standard 2.0,
  .NET 8, .NET 10 → không cần thư viện ngoài. Hai chỗ phải tránh: `ImportSubjectPublicKeyInfo` và `ImportFromPem` **không
  có** trên .NET Framework 4.8 / .NET Standard 2.0, nên khóa công khai viết sẵn trong mã dưới dạng hai số (modulus,
  exponent) rồi `ImportParameters`; `CryptographicOperations.FixedTimeEquals` cũng không có trên hai nền đó (không cần cho
  việc kiểm chữ ký). `ProtectedData` (mã hóa theo người dùng Windows) không có sẵn trên .NET 8 thường mà cần gói hoặc
  nền Windows desktop: không dùng, vì dữ liệu chỉ cần chữ ký, không cần giấu.
- Phần kiểm chữ ký, đọc phong bì, tính trạng thái khóa viết trong một project không dính Revit (theo quy tắc "Tách phần
  test được"); riêng việc đọc registry để lấy `MachineGuid` để trong project add-in, vì trên .NET Standard 2.0 lớp
  `Registry` phải thêm gói (tài liệu Microsoft, đọc 09/12/2026).

Minh họa phong bì (chỉ để hiểu, không phải định dạng chốt):

```json
{ "v": 1,
  "noiDung": "<base64 của JSON: maMay, lucMayChu, trangThai, hetHan, banMoi, kieuBao, tinNhan, skill>",
  "chuKy": "<base64 chữ ký RSA-SHA256 của chuỗi noiDung>" }
```

**Rủi ro còn lại** (Giữ, thêm điểm riêng):

- Tài khoản Google của chủ dự án là chìa khóa cả hệ thống: bật xác minh 2 bước.
- Người rành có thể dịch ngược DLL và gỡ phần khóa. Không làm rối mã ở bản này (thêm công cụ, dễ vướng Revit).
- Bộ cài và DLL chưa ký số thì khách gặp cảnh báo của Windows (mục 5 dòng 9 của kế hoạch).
- Sheet chưa sao lưu tự động; mất dòng = mất lịch sử. Đề xuất chủ dự án định kỳ tạo bản sao Sheet (mức 2: hàm tự sao
  lưu hằng tuần).
- Mất khóa riêng thì phải phát hành bản add-in mới với khóa công khai mới; lộ khóa riêng thì người khác ký được trạng
  thái "Active" giả. Khóa riêng chỉ nằm ở Script Properties và một bản sao ngoại tuyến của chủ dự án.

---

## 11. Máy chủ Apps Script: hàm chạy tay, triển khai, giới hạn

### 11.1. Hàm chạy tay (Giữ ý, tên riêng của AIchatREVIT)

| Hàm | Khi nào chạy |
| --- | --- |
| `kiemTraMayChu` | Sau mỗi lần dán mã mới: dựng hoặc sửa trang và cột, kiểm khóa trong Script Properties (ký thử rồi tự kiểm), gửi email thử, đọc phiên bản ngay |
| `dungSheet` | Dựng lại cấu trúc Sheet (`kiemTraMayChu` đã gọi) |
| `taoMaNgoaiTuyen` | Máy không có mạng: gõ mã máy vào ô dành sẵn trên trang Tổng quan rồi chạy; key và mã ngoại tuyến gửi vào email chủ dự án. **Đổi:** bản mẫu bắt sửa một hằng trong mã; ở đây gõ vào ô cho người không lập trình |
| `batEmailTuan` / `tatEmailTuan` | Bật / tắt email thứ Hai (mức 2) |

Nâng cấp máy chủ, theo thứ tự: dán mã mới → chạy `kiemTraMayChu` → Triển khai ▸ Quản lý triển khai ▸ sửa ▸ Phiên bản
mới ▸ Triển khai → mở `<link web app>?action=ping` thấy `"ready": true`. Tài liệu Google (đọc 09/12/2026) xác nhận: tạo
phiên bản mới rồi sửa bản triển khai trỏ tới nó thì **link giữ nguyên**; muốn đổi mã có hiệu lực phải tạo phiên bản mới.

### 11.2. Cách triển khai web app và ai gọi được

- Triển khai loại "Ứng dụng web", chạy **dưới tài khoản của chủ dự án** ("Execute as: Me") để script ghi được vào Sheet
  và gửi mail mà khách không cần tài khoản Google. Quyền truy cập: **"Bất kỳ ai"** (không cần đăng nhập Google). Tài liệu
  Google tớ đọc mô tả hai chế độ chạy và nói tới ứng dụng web ẩn danh, nhưng không liệt kê tên các lựa chọn "Who has
  access": **chưa kiểm**, thử khi dựng.
- Vì ai có link cũng gọi được, mọi lệnh làm thay đổi Sheet đều phải chịu được người lạ gọi: gửi yêu cầu kích hoạt bị
  giới hạn số lần (mục 9), gỡ cài đặt chỉ là ghi chú, key sai không lộ gì.
- Link `/dev` chỉ người sửa được script mới mở được, luôn chạy mã mới lưu: chỉ dùng để chủ dự án thử.
- Nội dung trả về qua dịch vụ Content bị Google chuyển hướng sang một link dùng một lần ở `script.googleusercontent.com`;
  phía gọi phải đi theo chuyển hướng (đọc 09/12/2026). `HttpClient` trên .NET Framework mặc định đi theo chuyển hướng
  (theo hiểu biết, **chưa kiểm**); yêu cầu POST bị chuyển thành GET ở bước chuyển hướng có làm mất câu trả lời không thì
  **chưa kiểm**, thử ngay ở bước dựng máy chủ.
- Khi nhiều máy hỏi cùng lúc, script dùng khóa của LockService để hai lượt không ghi đè cùng dòng; chờ khóa tối đa vài
  giây rồi trả lỗi "bận" để add-in thử lại sau. Trang tài liệu không ghi thời gian chờ khóa tối đa (**chưa kiểm**).

### 11.3. Giới hạn của Google (đọc 09/12/2026, trang Quotas của Apps Script)

| Giới hạn | Tài khoản Gmail cá nhân | Google Workspace | Ảnh hưởng tới AIchatREVIT |
| --- | --- | --- | --- |
| Người nhận email mỗi ngày | 100 | 1.500 | Email xin kích hoạt giới hạn 40/ngày; email tuần 1/tuần. Đủ |
| Thời gian chạy một lần | 6 phút | 6 phút | Mỗi lần hỏi chỉ vài giây. Đủ |
| Lượt chạy đồng thời mỗi người dùng | 30 | 30 | Web app chạy dưới tài khoản chủ dự án nên mọi máy khách tính chung 30. Lý do trễ ngẫu nhiên lúc mở Revit (mục 9) |
| Lượt chạy đồng thời mỗi script | 1.000 | 1.000 | — |
| Tổng thời gian chạy của bộ hẹn giờ mỗi ngày | 90 phút | 6 giờ | Email tuần, đọc phiên bản: vài giây. Đủ |
| Số lần lấy URL mỗi ngày | 20.000 | 100.000 | Đọc `latest.json` 4 lần/ngày. Đủ |
| Kích thước lấy một URL | 50 MB | 50 MB | Lý do không chọn cách C ở mục 4.5 |
| Script Properties | 9 KB mỗi giá trị, 500 KB tổng, 50.000 lần đọc ghi mỗi ngày | 500.000 lần | Khóa RSA 2048 khoảng 1,7 KB. Không dùng Properties để đếm số lần gọi (dễ chạm 50.000) |
| Số bộ hẹn giờ mỗi người mỗi script | 20 | 20 | Dùng 2–3 |
| Ô trong một bảng tính | 20 triệu ô hoặc 100 MB (trang hỗ trợ Drive) | | Vài nghìn máy vẫn xa |
| Số lần gọi web app mỗi ngày | trang không ghi | | **Chưa kiểm** |
| Số ký tự một ô | trang chỉ ghi 50.000 cho file chuyển từ Excel | | **Chưa kiểm** |

Ước lượng tải: một máy mở Revit 8 giờ mỗi ngày hỏi khoảng 10 lần; 200 máy ≈ 2.000 lượt mỗi ngày, mỗi lượt vài giây.
Giới hạn tớ thấy dễ chạm nhất là 30 lượt chạy đồng thời, không phải số lượt mỗi ngày.

---

## 12. Dữ liệu cá nhân (Mới)

**Sheet lưu gì về khách:** mã máy (băm, không đảo ngược được ra `MachineGuid`), tên máy, tên tài khoản Windows, các đời
Revit, phiên bản add-in, bản Claude Code, thời điểm dùng gần nhất, ngày xin, ngày gỡ. Tên máy và tên tài khoản Windows
thường chứa họ tên thật (vd `NGUYENVANA-PC`, `anguyen`), nên là dữ liệu cá nhân. Google không đưa địa chỉ IP của
người gọi vào dữ liệu web app nhận được (bảng tham số trong tài liệu Google không có trường IP; suy ra, đọc
09/12/2026), nên Sheet không có IP.

**Không lưu:** tài khoản / email / gói Claude, nội dung chat, tên file hay đường dẫn dự án Revit, dữ liệu mô hình.

**Khách được báo ở đâu:**

1. **Bộ cài** (giai đoạn 6): một trang trước khi cài, "Dữ liệu add-in gửi cho chủ plugin", liệt kê đúng các mục trên,
   gửi lúc nào (khi mở Revit và mỗi giờ), để làm gì (kích hoạt, thời hạn, báo bản mới), ai xem (chỉ chủ plugin, trên
   Google Sheet của chủ plugin), cách xin xóa.
2. **Màn hình lần chạy đầu** (giai đoạn 4): màn hình này vốn báo nội dung chat được gửi tới Anthropic qua Claude Code;
   thêm một đoạn ngắn về dữ liệu gửi cho chủ plugin, tách rõ hai nơi nhận (Anthropic nhận nội dung chat; chủ plugin
   nhận thông tin máy, không nhận nội dung chat).
3. **Trong khung chat**, mục Trợ giúp: "Xem dữ liệu gửi cho chủ plugin" hiện đúng nội dung lần gửi gần nhất.

**Rủi ro và đề xuất:**

- Việt Nam có quy định về bảo vệ dữ liệu cá nhân (theo trí nhớ: Nghị định 13/2023/NĐ-CP và luật về bảo vệ dữ liệu cá
  nhân năm 2025; **chưa kiểm**, không phải tư vấn pháp lý). Trước khi phát hành rộng nên hỏi người hiểu luật xem có phải
  xin đồng ý rõ ràng không; đề xuất làm sẵn ô đồng ý ở trang bộ cài để không phải làm lại.
- Tên user Windows: đề xuất ghi nguyên văn vì chủ dự án cần nhận ra máy; lựa chọn khác là chỉ ghi chữ cái đầu hoặc mã
  băm (Đ7).
- Sheet nằm trên Google Drive của chủ dự án: chia sẻ Sheet cho ai là chia sẻ cả dữ liệu khách. Hướng dẫn cho chủ dự án
  ghi rõ.
- Khách xin xóa: chủ dự án xóa dòng (máy về Chờ duyệt) và các dòng Nhật ký của mã máy đó.

---

## 13. Quan hệ với các giai đoạn của AIchatREVIT

### 13.1. Khung chat (giai đoạn 1, 2): các thẻ

Thẻ hiện ở đầu danh sách tin nhắn, ghim cho tới khi xử lý xong hoặc bấm Để sau; nhiều thẻ thì xếp theo mức nặng. Theo
quy tắc giao diện kiểu Revit: thẻ là một khung viền mảnh trên nền bảng, chữ cùng phông và cỡ với bảng Properties, biểu
tượng đơn sắc lấy từ file theme, đổi theo giao diện sáng / tối; không dùng emoji màu, không màu thương hiệu. Mức "cảnh
báo" chỉ khác ở màu viền và biểu tượng (lấy từ file theme). Nút trong thẻ dùng đúng kiểu nút của khung chat.

| Thẻ | Khi nào | Nội dung và nút | Ô nhập |
| --- | --- | --- | --- |
| Chờ duyệt | Máy chưa được duyệt | "Máy này chưa được kích hoạt." Nút: Gửi yêu cầu kích hoạt, Nhập key, Kiểm tra lại. Sau khi gửi: "Đã gửi yêu cầu lúc …, chờ chủ plugin duyệt" | Khóa |
| Bị khóa | Disabled | "Máy này đang bị tạm khóa. Liên hệ chủ plugin." Nút: Kiểm tra lại | Khóa |
| Hết hạn | Quá thời hạn | "Hết thời hạn sử dụng từ … Liên hệ chủ plugin để gia hạn." Nút: Kiểm tra lại | Khóa |
| Sắp hết hạn | Tới mốc báo trước | "Còn N ngày sử dụng (hết hạn …)." Nút: Đã hiểu | Mở |
| Có bản mới | Mục 4.3 | "Có phiên bản X." Nút: Tải về (nếu được), Để sau | Mở |
| Cần cập nhật | Dưới Phiên bản tối thiểu | "Máy này cần cập nhật lên bản X." Nút: Tải về (nếu được) | Mở (bản mẫu cũng không khóa) |
| Tin nhắn từ chủ plugin | Mục 6 | Nội dung tin, chữ thường. Nút: Đã đọc | Mở |
| Skill mới từ chủ plugin | Mục 7 | "Chủ plugin vừa thêm skill …" Nút: Xem, Bật | Mở |
| Mất kết nối quá lâu | Mục 9.2 | Nút: Kiểm tra lại | Khóa |
| Đồng hồ máy chậm | Mục 9.2 | Nút: Kiểm tra lại | Khóa |
| Dữ liệu của máy khác | File trạng thái chép từ máy khác | Như Chờ duyệt | Khóa |

- Giai đoạn 1 chừa vùng thẻ ở đầu khung chat; giai đoạn 2 kiểm trạng thái khóa trước khi chạy `claude`.
- Nút Kiểm tra lại và Kiểm tra cập nhật ở menu Trợ giúp của khung chat, giới hạn 1 lần mỗi phút.
- Nhãn "Chủ plugin" trên giao diện: giữ chữ "chủ plugin" như bản mẫu vì khách hiểu ngay; có thể đổi thành tên công ty
  của chủ dự án khi phát hành.

### 13.2. Đăng nhập tài khoản Claude (giai đoạn 2) khác kích hoạt thiết bị

| | Kích hoạt thiết bị | Đăng nhập Claude |
| --- | --- | --- |
| Của ai | Khóa của chính add-in AIchatREVIT, do chủ dự án cấp | Tài khoản Claude của khách, do Anthropic cấp |
| Ở đâu | Sheet + Apps Script của chủ dự án | Claude Code trên máy khách |
| Add-in giữ gì | File trạng thái có chữ ký | Không giữ gì (quy tắc hiện có) |
| Khi bị khóa | Khung chat khóa | Không đụng tới phiên đăng nhập; Đăng xuất vẫn dùng được |

Thứ tự trong khung chat: kiểm kích hoạt trước (không cần mạng), rồi mới kiểm đăng nhập Claude. Máy chưa kích hoạt thì
không gọi `claude` nào, kể cả `claude auth status`, để không tạo cảm giác add-in đang đọc tài khoản Claude.

### 13.3. Đối chiếu quy định của Anthropic (mục 2.2 của kế hoạch)

| Điều kiện (mục 2.2) | Khóa add-in theo thiết bị có đụng không |
| --- | --- |
| Không đưa màn hình đăng nhập Claude.ai vào app; không thu, giữ, đứng giữa thông tin đăng nhập | Không đụng, nếu giữ đúng: máy chủ quản lý không nhận gì về tài khoản Claude (mục 10). Không gửi cả trường "đăng nhập bằng gói hay API key" lên Sheet |
| Không sửa Claude Code | Không đụng |
| Không bỏ, tắt hay hạn chế phương thức đăng nhập nào của Claude Code | Khóa add-in chỉ chặn việc add-in gọi Claude Code; Claude Code trên máy khách vẫn đăng nhập và dùng được ngoài Revit bằng mọi cách. Tớ hiểu là không đụng, nhưng trang của Anthropic không nói trường hợp "sản phẩm tự khóa phần của mình": **cần hỏi Anthropic** |
| Không trả tiền hộ, không bán lại; mỗi người tự đăng nhập, tự trả | Nếu chủ dự án bán add-in theo thời hạn: khách trả chủ dự án tiền add-in, trả Anthropic tiền gói Claude riêng. Tớ hiểu là không phải "bán lại Claude", với điều kiện lời quảng cáo và trang bán không gói chung "dùng Claude" vào giá add-in. **Cần hỏi Anthropic** trước khi bán |
| Đồng ý Điều khoản thương mại | Không đổi so với mục 2.2; quản lý thiết bị làm việc bán theo kỳ rõ hơn, nên càng nên làm trước khi phát hành |
| Tên và logo | Thẻ và email không dùng logo Anthropic / Claude; câu "chạy Claude Code" theo quy định về tên |

Một điểm nữa, **chưa kiểm**: Sheet ghi "Bản Claude Code" (chỉ số phiên bản). Tớ không thấy quy định nào cấm, nhưng nên
nêu trong câu hỏi gửi Anthropic cho trọn.

### 13.4. Bộ cài (giai đoạn 6)

| Việc | Bản mẫu | Đề xuất AIchatREVIT | Lý do |
| --- | --- | --- | --- |
| Gửi yêu cầu kích hoạt | Bộ cài | **Trong khung chat** (thẻ Chờ duyệt) | Mã máy chỉ tính ở một chỗ (add-in, C#), không phải viết lại bằng Pascal Script của Inno Setup; bộ cài không có thư viện HTTP chung (chỉ có hàm tải file `DownloadTemporaryFile`; gọi `WinHttp` qua `CreateOleObject` thì **chưa kiểm**) |
| Nhập key | Bộ cài | **Trong khung chat** | Như trên; key cần máy chủ kiểm |
| Báo gỡ cài đặt | Bộ cài | **Giữ** ở bộ cài: lúc gỡ, đọc mã máy từ file add-in đã ghi trong `%LocalAppData%\AIchatREVIT\thiet-bi\`, gửi "đã gỡ" một lần, chờ tối đa 5 giây, lỗi thì bỏ qua, không bao giờ chặn việc gỡ | Inno Setup có sự kiện lúc gỡ (`CurUninstallStepChanged`) và hàm tải file; dùng `DownloadTemporaryFile` với yêu cầu GET được không thì **chưa kiểm** |
| Trang dữ liệu cá nhân | Không có | **Mới**, mục 12 | |
| Skill Đi kèm | Có | Cài vào thư mục cài add-in; cài đè thì thay; không đụng skill Chủ plugin và Của tôi | Khớp giai đoạn 5 |
| Gỡ cài đặt | | Xóa file add-in và skill Đi kèm; **giữ** file trạng thái thiết bị (cài lại không phải xin lại), skill Chủ plugin và Của tôi | Đề xuất; khớp đề xuất "không xóa skill người dùng" của giai đoạn 6 |
| Phát hành | | CI đóng gói, đăng file cài và `latest.json` lên repo phát hành (mục 4.5) khi chủ dự án đồng ý phát hành | |

Cài đè (nâng cấp) không chạy phần gỡ, nên không báo "đã gỡ" khi khách nâng cấp (theo cách Inno Setup cài đè; **chưa
kiểm** trên bộ cài thật).

---

## 14. Hạn chế đã biết

- Chưa có mã, chưa thử gì trên Windows hay trên Apps Script thật; mọi chỗ ghi "chưa kiểm" ở trên phải thử ở bước dựng.
- Đổi Sheet chưa có hiệu lực ngay: máy nhận ở lần hỏi kế tiếp (tối đa 60 phút, hoặc 15 phút nếu đang dùng); muốn nhanh
  thì khách bấm Kiểm tra lại hoặc mở lại Revit.
- Mất dòng = mất lịch sử.
- Tên máy, user do máy tự khai, không dùng để xác thực.
- `MachineGuid` đổi khi cài lại Windows; máy nhân bản có thể trùng mã.
- Bộ hẹn giờ của Google lệch tới một giờ; Nhật ký có thể sót khi sửa ô dồn dập.
- Không chống được người dịch ngược DLL.
